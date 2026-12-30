using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace AlarmMonitor {
// Diagnostic only. No input injection, action, selection, focus, value setters,
// browser navigation, network connections, registry writes or Java activation.
internal static class JabWin {
    internal delegate bool EnumProc(IntPtr w,IntPtr p);
    [DllImport("user32.dll")] internal static extern bool EnumWindows(EnumProc callback,IntPtr p);
    [DllImport("user32.dll")] internal static extern bool EnumChildWindows(IntPtr h,EnumProc callback,IntPtr p);
    [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool IsChild(IntPtr h,IntPtr child);
    [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint flags);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder name,int length);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder name,int length);
    internal static uint Pid(IntPtr h){uint pid;GetWindowThreadProcessId(h,out pid);return pid;}
    internal static string Class(IntPtr h){var b=new StringBuilder(128);GetClassName(h,b,b.Capacity);return b.ToString();}
    internal static string Title(IntPtr h){var b=new StringBuilder(256);GetWindowText(h,b,b.Capacity);return b.ToString();}
    internal static string ProcessName(IntPtr h){try{using(var p=Process.GetProcessById((int)Pid(h)))return p.ProcessName.ToLowerInvariant();}catch{return "";}}
    internal static bool JavaProcess(IntPtr h){return new[]{"java","javaw","jp2launcher","javaws"}.Contains(ProcessName(h));}
    internal static bool Eligible(IntPtr h){
        if(!IsWindow(h)||!IsWindowVisible(h))return false;
        string p=ProcessName(h);
        if(p=="iexplore"||p=="msedge"||JavaProcess(h))return true;
        try{using(var proc=Process.GetProcessById((int)Pid(h)))return String.Equals(proc.MainModule.FileName,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase)&&Title(h).StartsWith("TMS - Explorer Köprüsü",StringComparison.Ordinal);}
        catch{return false;}
    }
    internal static bool Background(IntPtr h){var f=GetForegroundWindow();return f!=IntPtr.Zero&&GetAncestor(h,2)!=GetAncestor(f,2);}
}
[StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
internal struct JabInfo {
    [MarshalAs(UnmanagedType.ByValTStr,SizeConst=1024)] public string Name;
    [MarshalAs(UnmanagedType.ByValTStr,SizeConst=1024)] public string Description;
    [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)] public string Role;
    [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)] public string RoleEn;
    [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)] public string States;
    [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)] public string StatesEn;
    public int Index,Children,X,Y,Width,Height,Component,Action,Selection,Text,Interfaces;
}
[StructLayout(LayoutKind.Sequential)]
internal struct JabTextInfo {public int Count,Caret,Index;}
internal interface IJabRead {
    bool Info(int vm,long context,out JabInfo info);
    long Child(int vm,long context,int i);
    void Release(int vm,long context);
    string LabelText(int vm,long context,JabInfo info);
    string CurrentValue(int vm,long context,JabInfo info);
}
internal sealed class JabNative:IJabRead {
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr LoadLibraryEx(string path,IntPtr file,uint flags);
    [DllImport("kernel32.dll",CharSet=CharSet.Ansi,ExactSpelling=true)] static extern IntPtr GetProcAddress(IntPtr h,string name);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void Run();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int IsJava(IntPtr w);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Root(IntPtr w,out int vm,out long context);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Read(int vm,long context,out JabInfo info);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate long GetChild(int vm,long context,int index);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void Drop(int vm,long context);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int TextDetails(int vm,long context,out JabTextInfo info,int x,int y);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl,CharSet=CharSet.Unicode)] delegate int TextRange(int vm,long context,int start,int end,[Out] StringBuilder value,short length);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl,CharSet=CharSet.Unicode)] delegate int ReadValue(int vm,long context,[Out] StringBuilder value,short length);
    readonly IntPtr module;readonly IsJava isJava;readonly Root root;readonly Read read;readonly GetChild child;readonly Drop release;readonly TextDetails details;readonly TextRange range;readonly ReadValue value;
    internal readonly string Dll;
    static IEnumerable<string> Candidates(){
        // Only known installation directories; never load a DLL from the working directory or a user URL.
        var dirs=new List<string>();string system=Environment.GetFolderPath(Environment.SpecialFolder.SystemX86);
        if(!String.IsNullOrEmpty(system))dirs.Add(system);
        string pf=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        if(!String.IsNullOrEmpty(pf)){
            string java=Path.Combine(pf,"Java");
            try{if(Directory.Exists(java))foreach(var d in Directory.GetDirectories(java).OrderByDescending(x=>x))dirs.Add(Path.Combine(d,"bin"));}catch{}
        }
        return dirs.Distinct(StringComparer.OrdinalIgnoreCase).Select(d=>Path.Combine(d,"WindowsAccessBridge-32.dll"));
    }
    T Bind<T>(string name,bool optional=false) where T:class{
        var p=GetProcAddress(module,name);if(p==IntPtr.Zero){if(optional)return null;throw new IOException("Eksik JAB API: "+name);}
        return (T)(object)Marshal.GetDelegateForFunctionPointer(p,typeof(T));
    }
    internal JabNative(StringBuilder log){
        if(IntPtr.Size!=4)throw new IOException("Bu tanılama x86 JAB istemcisi gerektirir.");
        foreach(var file in Candidates()){
            if(!File.Exists(file))continue;
            log.AppendLine("Yerel x86 DLL adayı: "+Path.GetFileName(Path.GetDirectoryName(file)));
            // Restrict dependent DLL search to the installed DLL directory and Windows system directory.
            module=LoadLibraryEx(file,IntPtr.Zero,0x100|0x800);
            if(module==IntPtr.Zero){log.AppendLine("Yükleme başarısız: Windows kodu "+Marshal.GetLastWin32Error());continue;}
            Dll=Path.GetFileName(file);
            try{Dll+=" | dosya sürümü "+FileVersionInfo.GetVersionInfo(file).FileVersion;}catch{}
            break;
        }
        if(module==IntPtr.Zero)throw new IOException("WindowsAccessBridge-32.dll bulunamadı veya yüklenemedi. Kurulum ve ayarlar değiştirilmedi.");
        log.AppendLine("DLL yüklendi: "+Dll);
        isJava=Bind<IsJava>("isJavaWindow");root=Bind<Root>("getAccessibleContextFromHWND");read=Bind<Read>("getAccessibleContextInfo");child=Bind<GetChild>("getAccessibleChildFromContext");release=Bind<Drop>("releaseJavaObject");
        details=Bind<TextDetails>("getAccessibleTextInfo",true);range=Bind<TextRange>("getAccessibleTextRange",true);value=Bind<ReadValue>("getCurrentAccessibleValueFromContext",true);
        Bind<Run>("Windows_run")();
        log.AppendLine("JAB okuma işlevleri bağlandı. Metin API: "+(details!=null&&range!=null?"var":"yok")+" | Değer okuma API: "+(value!=null?"var":"yok"));
        // JAB uses Windows messages for its handshake. Pump only this isolated worker.
        Pump(1800);
    }
    internal static void Pump(int ms){var w=Stopwatch.StartNew();while(w.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(30);}}
    internal bool IsJavaWindow(IntPtr w){return isJava(w)!=0;}
    internal bool GetRoot(IntPtr w,out int vm,out long context){return root(w,out vm,out context)!=0&&context!=0;}
    public bool Info(int vm,long c,out JabInfo i){return read(vm,c,out i)!=0;}
    public long Child(int vm,long c,int i){return child(vm,c,i);}
    public void Release(int vm,long c){if(c!=0)release(vm,c);}
    public string LabelText(int vm,long c,JabInfo i){
        if(i.Text==0||details==null||range==null)return "";
        JabTextInfo t;if(details(vm,c,out t,i.X,i.Y)==0||t.Count<=0)return "";
        var b=new StringBuilder(257);return range(vm,c,0,Math.Min(255,t.Count)-1,b,(short)b.Capacity)!=0?b.ToString():"";
    }
    public string CurrentValue(int vm,long c,JabInfo i){
        // accessibleInterfaces bit 0 is AccessibleValue. Getter only; never bind a setter.
        if((i.Interfaces&1)==0||value==null)return "";
        var b=new StringBuilder(257);return value(vm,c,b,(short)b.Capacity)!=0?b.ToString():"";
    }
}
internal sealed class JabSample {
    internal int Candidates,JavaWindows,Roots,Nodes,Labels,TextLabels,EquipmentHints,StatusHints,Errors,Excluded;
    internal int JavaChildren,NamedNodes,TextCapable,TextRead,ValueCapable,ValueRead,NumericValues;
    internal int ButtonNodes,NamedButtons,ButtonActions,ButtonTexts,MenuButtons,CodeButtons,CommandButtons,OtherButtons;
    internal int OtherEquipmentHints,OtherStatusHints;
    internal readonly HashSet<string> MenuNames=new HashSet<string>(),MenuButtonNames=new HashSet<string>();
    internal readonly List<string> ButtonDetails=new List<string>(),RootDetails=new List<string>();
    internal bool Limited,BeforeBackground,AfterBackground;
    internal bool Background{get{return BeforeBackground&&AfterBackground;}}
    internal bool Readable{get{return Roots>0&&Nodes>0&&(Labels>0||TextLabels>0);}}
    internal bool Hints{get{return EquipmentHints>0&&StatusHints>0;}}
    internal readonly Dictionary<string,int> Roles=new Dictionary<string,int>();
    internal string Report(int index){
        return "OKUMA "+index+" | "+(Background?"Başlangıç ve bitişte hedef arka plandaydı":"Hedef ön plan / konum değişti")+"\r\n"+
        "Aday: "+Candidates+" | Java alt pencere: "+JavaChildren+" | isJavaWindow: "+JavaWindows+" | Kök: "+Roots+" | Düğüm: "+Nodes+" | Hata: "+Errors+" | Atlanan alan: "+Excluded+"\r\n"+
        "Adı/açıklaması olan güvenli etiket: "+Labels+" | JAB metni olan etiket: "+TextLabels+" | Ekipman ipucu: "+EquipmentHints+" | Durum ipucu: "+StatusHints+"\r\n"+
        "Roller: "+String.Join(", ",Roles.OrderBy(x=>x.Key).Select(x=>x.Key+"="+x.Value))+"\r\n"+
        "Tüm güvenli düğümlerde ad/açıklama: "+NamedNodes+" | Metin arayüzü: "+TextCapable+" | Okunan metin: "+TextRead+" | Değer arayüzü: "+ValueCapable+" | Okunan değer: "+ValueRead+" | Sayısal: "+NumericValues+"\r\n"+
        "Düğmeler: "+ButtonNodes+" | Adı/açıklaması olan: "+NamedButtons+" | Eylem arayüzü bayrağı: "+ButtonActions+" | Metni okunan: "+ButtonTexts+"\r\n"+
        "Menü adına benzeyen: "+MenuButtons+" | Ekipman koduna benzeyen: "+CodeButtons+" | Komut/generic düğme: "+CommandButtons+" | Diğer: "+OtherButtons+"\r\n"+
        "Tanınan sabit menü adları (tüm düğümler): "+(MenuNames.Count==0?"yok":String.Join(", ",MenuNames.OrderBy(x=>x)))+"\r\n"+
        "Tanınan sabit menü adları (butonlar): "+(MenuButtonNames.Count==0?"yok":String.Join(", ",MenuButtonNames.OrderBy(x=>x)))+"\r\n"+
        "Etiket dışı metindeki ekipman/durum ipuçları: "+OtherEquipmentHints+"/"+OtherStatusHints+" (aktif alarm kanıtı değildir)\r\n"+
        (RootDetails.Count>0?String.Join("\r\n",RootDetails)+"\r\n":"")+
        (ButtonDetails.Count>0?String.Join("\r\n",ButtonDetails)+"\r\n":"")+
        (Limited?"KISMİ: düğüm/süre/derinlik sınırı.\r\n":"");
    }
}
internal static class JabReadOnly {
    static readonly Regex sensitive=new Regex(@"password|passwd|credential|login|log.in|sign.in|user.name|parola|şifre|sifre|kullanıcı.adı|oturum|editable",RegexOptions.IgnoreCase);
    static readonly string[] labelRoles={"label","static text","text","paragraph","heading","table cell"};
    static readonly string[] buttonRoles={"push button","button","toggle button","radio button","check box","menu item","check box menu item","radio button menu item","hyperlink","link","page tab"};
    static readonly string[] knownRoles={"frame","window","panel","root pane","layered pane","canvas","label","static text","text","paragraph","heading","table","table cell","list","list item","scroll pane","scroll bar","viewport","filler","dialog","internal frame","menu","menu bar","page tab list","separator","progress bar","slider","split pane","tool bar","unknown"};
    static readonly string[] knownMenus={"ANA SAYFA","KLIMA SANTRALLERI","FANLAR","FCU","AMELIYATHANELER","VAV","ISITMA SISTEMI","SOGUTMA SISTEMI","DIGER SISTEMLER","TRIJEN SISTEMI","ELEKTRIKLI ISITICILAR","EGZOZ FANLARI","SOGUTMA KULELERI","JET SOGUTMA CHILLER"};
    static readonly string[] genericCommands={"OK","CANCEL","CLOSE","OPEN","YES","NO","BACK","NEXT","PREVIOUS","FORWARD","UP","DOWN","LEFT","RIGHT","SCROLL UP","SCROLL DOWN","SCROLL LEFT","SCROLL RIGHT","INCREASE","DECREASE","MINIMIZE","MAXIMIZE","RESTORE","HELP","LOG OUT","LOGOUT","TAMAM","IPTAL","KAPAT","AC","EVET","HAYIR","GERI","ILERI","YARDIM"};
    static string CleanKey(string text){try{return Logic.Normalize(text).Replace("’","'");}catch(ArgumentException){return "";}}
    // Exact, known public category labels only. Never use OCR fuzzy aliases here.
    static string MenuName(string text){
        string k=CleanKey(text);if(k=="VAV'LER"||k=="VAVLER")k="VAV";
        if(k=="ELK ISITICILAR"||k=="ELK. ISITICILAR")k="ELEKTRIKLI ISITICILAR";
        return knownMenus.Contains(k)?k:"";
    }
    static bool CodeName(string text){
        return Regex.IsMatch(CleanKey(text),@"^(KS|EF|FCU|VAV|ELK|EH|EI)-[A-Z0-9]{1,5}(?:-[A-Z0-9]{1,5}){1,3}$")&&!CommandName(text);
    }
    static bool CommandName(string text){
        string k=CleanKey(text);return genericCommands.Contains(k)||Regex.IsMatch(k,@"\b(RESET|START|STOP|ON|OFF|SET|ACKNOWLEDGE|ONAYLA|BASLAT|DURDUR|KUMANDA|COMMAND)\b");
    }
    static bool Equipment(string text){return Regex.IsMatch(CleanKey(text),@"\b(KS|EF|FCU|VAV|ELK|CH|KZ)-[A-Z0-9-]+\b|\b(KAZAN|CHILLER|ISITICI|DEPOSU|SANTRAL)\b");}
    static bool Status(string text){return Regex.IsMatch(CleanKey(text),@"\b(NORMAL|ARIZA|ALARM|DONMA|TIMEOUT|DEVREDE|STOP|START)\b");}
    internal static void Walk(IJabRead api,int vm,long context,int depth,JabSample s,Stopwatch time,string path="1"){
        if(s.Nodes>=140||depth>12||time.ElapsedMilliseconds>=10000){s.Limited=true;return;}
        JabInfo i;if(!api.Info(vm,context,out i)){s.Errors++;return;}
        s.Nodes++;
        string role=(i.RoleEn??"").ToLowerInvariant().Trim();
        if(role.Contains("password")||role=="text field"||role=="combo box"||role=="editable text"||sensitive.IsMatch((i.StatesEn??"")+" "+(i.Name??"")+" "+(i.Description??""))){s.Excluded++;return;}
        bool button=buttonRoles.Contains(role),label=labelRoles.Contains(role),named=!String.IsNullOrWhiteSpace(i.Name)||!String.IsNullOrWhiteSpace(i.Description);
        string safe=knownRoles.Contains(role)||button?role:"other";int count;s.Roles.TryGetValue(safe,out count);s.Roles[safe]=count+1;
        if(named)s.NamedNodes++;
        if(i.Text!=0)s.TextCapable++;
        if((i.Interfaces&1)!=0)s.ValueCapable++;
        // Read accessible text for non-sensitive nodes that advertise the interface, including buttons.
        // No raw strings or numeric values are logged.
        string t=i.Text!=0?api.LabelText(vm,context,i):"";
        if(sensitive.IsMatch(t??""))t="";
        bool textRead=!String.IsNullOrWhiteSpace(t);if(textRead)s.TextRead++;
        string v=(i.Interfaces&1)!=0?api.CurrentValue(vm,context,i):"";
        if(!String.IsNullOrWhiteSpace(v)&&!sensitive.IsMatch(v)){
            s.ValueRead++;decimal number;if(Logic.TryNumber(v,out number))s.NumericValues++;
        }
        var parts=new[]{i.Name??"",i.Description??"",t??""};
        var menus=parts.Select(MenuName).Where(x=>x!="").Distinct().ToList();
        foreach(var m in menus)s.MenuNames.Add(m);
        string data=String.Join(" ",parts);
        if(label){
            if(named)s.Labels++;if(textRead)s.TextLabels++;
            if(Equipment(data))s.EquipmentHints++;if(Status(data))s.StatusHints++;
        }else{
            if(Equipment(data))s.OtherEquipmentHints++;if(Status(data))s.OtherStatusHints++;
        }
        if(button){
            s.ButtonNodes++;if(named)s.NamedButtons++;if(textRead)s.ButtonTexts++;
            bool action=i.Action!=0||(i.Interfaces&2)!=0;
            if(action)s.ButtonActions++;
            string description;
            if(parts.Any(CommandName)){
                s.CommandButtons++;var known=parts.Select(CleanKey).Where(x=>genericCommands.Contains(x)).Distinct().ToList();
                description="komut/genel kontrol (çalıştırılmadı)"+(known.Count>0?" ["+String.Join(", ",known)+"]":"");
            }
            else if(menus.Count==1){s.MenuButtons++;s.MenuButtonNames.Add(menus[0]);description="sabit menü adı: "+menus[0];}
            else if(menus.Count>1){s.OtherButtons++;description="çelişen menü adları";}
            else if(parts.Any(CodeName)){s.CodeButtons++;description="ekipman kodu biçimi (kod gizlendi)";}
            else{s.OtherButtons++;description=named||textRead?"tanımlı olmayan ad (gizlendi)":"adsız";}
            if(s.ButtonDetails.Count<35)s.ButtonDetails.Add("Buton "+path+" | "+safe+" | "+description+" | eylem bayrağı: "+(action?"var":"yok")+
                " | etkin bayrağı: "+(Regex.IsMatch(i.StatesEn??"",@"\benabled\b",RegexOptions.IgnoreCase)?"var":"yok")+" | konum/boyut: "+i.X+","+i.Y+" / "+i.Width+"x"+i.Height);
        }
        int n=Math.Min(Math.Max(0,i.Children),140);if(i.Children>n)s.Limited=true;
        for(int j=0;j<n;j++){
            if(s.Nodes>=140||time.ElapsedMilliseconds>=10000){s.Limited=true;break;}
            long c=api.Child(vm,context,j);if(c==0){s.Errors++;continue;}
            try{Walk(api,vm,c,depth+1,s,time,path+"."+j);}finally{api.Release(vm,c);}
        }
    }
    internal static string Conclusion(JabSample a,JabSample b){
        if(a.Roots==0&&b.Roots==0)return "Java erişilebilirlik kökü bulunamadı. DLL bağlantısı, applet erişilebilirliği anlamına gelmez.";
        if(a.Roots==0||b.Roots==0||a.Nodes==0||b.Nodes==0)return "İki okumada erişilebilirlik ağacı doğrulanmadı.";
        string prefix=a.Background&&b.Background?"İki örnekte arka planda Java ağacı okundu. ":"Java ağacı okundu; arka plan koşulu iki örnekte doğrulanmadı. ";
        var common=a.MenuButtonNames.Intersect(b.MenuButtonNames).OrderBy(x=>x).ToList();
        if(common.Count>0)prefix+="İki okumada aynı sabit menü adları: "+String.Join(", ",common)+". ";
        else if(a.NamedButtons>0&&b.NamedButtons>0)prefix+="Düğme adları/açıklamaları var; ortak bilinen menü adı doğrulanmadı. ";
        else if(a.ButtonNodes>0&&b.ButtonNodes>0)prefix+="Düğme düğümleri var; adları iki okumada doğrulanmadı. ";
        if(a.Readable&&b.Readable&&a.Hints&&b.Hints)prefix+="Etiketlerde ekipman ve durum ipuçları var. ";
        else if(a.NumericValues>0&&b.NumericValues>0)prefix+="Sayısal değer arayüzü okundu; hangi ekipmana ait olduğu doğrulanmadı. ";
        else prefix+="Kullanılabilir ekipman durum etiketi iki okumada doğrulanmadı. ";
        return prefix+"Hiçbir eylem çağrılmadı. Canlı değer güncelliği, eşleşmesi, bütün sayfalar ve otomatik gezinme doğrulanmadı.";
    }
    static JabSample Sample(JabNative api,IntPtr target,uint pid){
        if(!JabWin.Eligible(target)||JabWin.Pid(target)!=pid)throw new IOException("Seçilen pencere değişti veya kapandı.");
        var s=new JabSample{BeforeBackground=JabWin.Background(target)};var time=Stopwatch.StartNew();
        var candidates=new List<IntPtr>{target};int enumerated=0;
        JabWin.EnumChildWindows(target,delegate(IntPtr h,IntPtr unused){
            if(++enumerated>1200||candidates.Count>=20){s.Limited=true;return false;}
            if(JabWin.Class(h).StartsWith("SunAwt",StringComparison.OrdinalIgnoreCase)&&JabWin.JavaProcess(h))candidates.Add(h);
            return true;
        },IntPtr.Zero);
        s.JavaChildren=candidates.Count-1;
        foreach(var h in candidates.Distinct()){
            if(time.ElapsedMilliseconds>=10000||s.Nodes>=140){s.Limited=true;break;}
            if(!JabWin.IsWindow(h)||(h!=target&&(!JabWin.IsChild(target,h)||!JabWin.JavaProcess(h))))continue;
            s.Candidates++;
            if(api.IsJavaWindow(h))s.JavaWindows++;
            // Direct context query as well: embedded AWT children may not pass isJavaWindow.
            int vm;long c;if(!api.GetRoot(h,out vm,out c))continue;
            s.Roots++;
            int before=s.Nodes,buttonBefore=s.ButtonNodes,labelBefore=s.Labels;
            string rootClass=h==target?"seçilen hedef":JabWin.Class(h);
            // Log only class identity, known safe menu labels and aggregate metadata; no VM cookies.
            if(rootClass!="seçilen hedef"&&!Regex.IsMatch(rootClass,@"^SunAwt[A-Za-z0-9_]{0,40}$"))rootClass="Java alt pencere";
            try{Walk(api,vm,c,0,s,time,s.Roots.ToString(CultureInfo.InvariantCulture));}finally{api.Release(vm,c);}
            s.RootDetails.Add("Kök "+s.Roots+" | "+rootClass+" | "+(s.Nodes-before)+" düğüm | "+(s.ButtonNodes-buttonBefore)+" buton | "+(s.Labels-labelBefore)+" adlandırılmış etiket");
            Application.DoEvents();
        }
        if(!JabWin.Eligible(target)||JabWin.Pid(target)!=pid)throw new IOException("Okuma sırasında hedef pencere değişti.");
        s.AfterBackground=JabWin.Background(target);return s;
    }
    internal static int Worker(IntPtr target,uint pid,string output){
        var log=new StringBuilder();log.AppendLine("OTOMASYON ALARM 0.8.4 — Java Access Bridge salt okunur tanılama");
        log.AppendLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+" | x86 istemci | Windows "+(Environment.Is64BitOperatingSystem?"x64":"x86"));
        log.AppendLine("Yalnız seçilen pencere ve Java çocukları. Alarm, gezinme, fare ve ayar değişikliği yok.");
        try{
            if(!JabWin.Eligible(target)||JabWin.Pid(target)!=pid)throw new IOException("Geçerli, seçilmiş IE/Java/TMS penceresi yok.");
            log.AppendLine("Hedef türü: "+JabWin.ProcessName(target)+" | başlangıçta küçültülmüş: "+JabWin.IsIconic(target));
            var api=new JabNative(log);File.WriteAllText(output,log.ToString());
            JabSample a=Sample(api,target,pid);log.AppendLine(a.Report(1));File.WriteAllText(output,log.ToString());
            JabNative.Pump(2500);
            JabSample b=Sample(api,target,pid);log.AppendLine(b.Report(2));
            log.AppendLine("SONUÇ: "+Conclusion(a,b));
            log.AppendLine("Aynı Java ağacı farklı HWND üzerinden tekrar görünebilir; sayılar benzersiz ekipman toplamı değildir.");
            log.AppendLine("Ham etiketler, değerler, URL, ekipman kodu ve kullanıcı bilgileri rapora yazılmaz. Sadece önceden bilinen sabit menü adları gösterilir.");
            log.AppendLine("Eylem bayrağı sadece erişilebilirlik meta verisidir; tıklama/yazma yeteneği test edilmedi. Alarm izleme etkin değildir.");
            File.WriteAllText(output,log.ToString());return 0;
        }catch(Exception ex){log.AppendLine("TANILAMA TAMAMLANAMADI: "+ex.GetType().Name+(ex is IOException?" — "+ex.Message:""));try{File.WriteAllText(output,log.ToString());}catch{}return 1;}
    }
}
internal sealed class JabChoice {
    internal IntPtr Handle;internal uint Pid;internal string Label;
    public override string ToString(){return Label;}
}
internal sealed class JabDiagnosticForm:Form {
    readonly IntPtr preferred;readonly ComboBox choices=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=550};
    readonly CheckBox confirm=new CheckBox{Text="Seçilen pencerede giriş ekranı değil, açık otomasyon şeması var.",AutoSize=true};
    readonly TextBox report=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=false,Font=new Font("Consolas",10)};
    readonly Label state=new Label{Dock=DockStyle.Bottom,Height=30};
    readonly Button start,refresh,stop,copy,save;readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=300};
    Process child;string temp;DateTime started;
    internal JabDiagnosticForm(IntPtr preferred){
        this.preferred=preferred;Text="Java Access Bridge • salt okunur tanılama";Size=new Size(990,650);MinimumSize=new Size(720,450);Font=new Font("Segoe UI",10);StartPosition=FormStartPosition.CenterParent;
        refresh=Ui.Button("Yenile",delegate{RefreshTargets();});start=Ui.Button("İki okumayı başlat",delegate{Start();});stop=Ui.Button("Durdur",delegate{Finish(true);});
        copy=Ui.Button("Kopyala",delegate{if(report.Text.Length>0)try{Clipboard.SetText(report.Text);}catch{}});save=Ui.Button("TXT kaydet",delegate{using(var d=new SaveFileDialog{Filter="Metin (*.txt)|*.txt",FileName="JAB-tanilama.txt"})if(d.ShowDialog(this)==DialogResult.OK)try{File.WriteAllText(d.FileName,report.Text);}catch(Exception e){MessageBox.Show(e.Message);}});
        var bar=Ui.Buttons(choices,refresh,start,stop,copy,save);
        var help=new Label{Dock=DockStyle.Top,Height=55,Text="Açık bir ekipman şeması seçin. Test sırasında diğer uygulamalarda çalışabilirsiniz. Hedefe tıklanmaz, odak verilmez; Java ayarı değişmez. Sonuç yalnız tanılamadır.",Padding=new Padding(8)};
        confirm.Dock=DockStyle.Top;Controls.Add(report);Controls.Add(state);Controls.Add(confirm);Controls.Add(bar);Controls.Add(help);
        confirm.CheckedChanged+=delegate{Render();};choices.SelectedIndexChanged+=delegate{confirm.Checked=false;Render();};
        timer.Tick+=delegate{if(child!=null&&(child.HasExited||(DateTime.UtcNow-started).TotalSeconds>45))Finish(!child.HasExited);};
        FormClosing+=delegate{if(child!=null)Finish(true);timer.Stop();timer.Dispose();};Shown+=delegate{RefreshTargets();};
        state.Text="Hazır";report.Text="Bu test otomatik gezinme veya canlı alarm izleme değildir.";Render();
    }
    void RefreshTargets(){
        choices.Items.Clear();int selected=-1;
        JabWin.EnumWindows(delegate(IntPtr h,IntPtr ignored){
            if(!JabWin.Eligible(h))return true;
            int i=choices.Items.Add(new JabChoice{Handle=h,Pid=JabWin.Pid(h),Label=(h==preferred?"[Bu Explorer köprüsü] ":"")+JabWin.Title(h)+" ["+JabWin.ProcessName(h)+"]"});
            if(h==preferred)selected=i;return true;
        },IntPtr.Zero);
        if(choices.Items.Count>0)choices.SelectedIndex=selected>=0?selected:0;
        confirm.Checked=false;Render();
    }
    void Render(){bool busy=child!=null;start.Enabled=!busy&&confirm.Checked&&choices.SelectedItem!=null;refresh.Enabled=choices.Enabled=confirm.Enabled=!busy;stop.Enabled=busy;copy.Enabled=save.Enabled=!busy;}
    void Start(){
        var c=choices.SelectedItem as JabChoice;if(c==null||!confirm.Checked||!JabWin.Eligible(c.Handle)||JabWin.Pid(c.Handle)!=c.Pid)return;
        try{
            temp=Path.Combine(Path.GetTempPath(),"OA-JAB-"+Guid.NewGuid().ToString("N")+".txt");
            var p=new ProcessStartInfo(Application.ExecutablePath,"--jab-worker "+c.Handle.ToInt64().ToString(CultureInfo.InvariantCulture)+" "+c.Pid.ToString(CultureInfo.InvariantCulture)+" \""+temp+"\""){UseShellExecute=false,CreateNoWindow=true};
            child=Process.Start(p);started=DateTime.UtcNow;report.Text="JAB bağlantısı ve iki okuma deneniyor. Hedef pencereye geçmeniz gerekmez.";state.Text="Tanılama sürüyor (en fazla 45 sn)";timer.Start();Render();
        }catch(Exception e){state.Text="Başlatılamadı: "+e.GetType().Name;Finish(true);}
    }
    void Finish(bool interrupted){
        timer.Stop();if(child!=null){try{if(!child.HasExited){child.Kill();child.WaitForExit(1000);}}catch{}child.Dispose();child=null;}
        try{if(temp!=null&&File.Exists(temp)){report.Text=File.ReadAllText(temp);File.Delete(temp);}}catch{}temp=null;
        if(interrupted)report.AppendText("\r\nTANILAMA YARIDA KALDI / ZAMAN AŞIMI. Sonuç tamamlanmış kabul edilmez.");
        else if(!report.Text.Contains("SONUÇ:")&&!report.Text.Contains("TANILAMA TAMAMLANAMADI:"))report.AppendText("\r\nEksik rapor. Tanılama başarılı kabul edilmez.");
        state.Text=interrupted?"Durduruldu / süre doldu":"Tanılama sona erdi; SONUÇ satırını inceleyin.";Render();
    }
}
internal static class JabTests {
    sealed class Fake:IJabRead {
        internal int Releases,TextCalls;
        public bool Info(int vm,long c,out JabInfo i){
            i=new JabInfo{RoleEn=c==1?"panel":c==3?"password text":"label",Name=c==2?"KS-MH-01 ARIZA":c==3?"secret-password":null,Children=c==1?2:0,Text=c==2||c==3?1:0};return true;
        }
        public long Child(int vm,long c,int idx){return idx+2;}
        public void Release(int vm,long c){Releases++;}
        public string LabelText(int vm,long c,JabInfo info){TextCalls++;return "NORMAL";}
        public string CurrentValue(int vm,long c,JabInfo info){return "";}
    }
    sealed class ButtonFake:IJabRead {
        internal int Releases,TextCalls,ValueCalls;
        public bool Info(int vm,long c,out JabInfo i){
            i=new JabInfo{RoleEn=c==1?"panel":c==7?"password text":c==6?"canvas":"push button",Children=c==1?6:0,
                Name=c==2?"Klima Santralleri":c==3?"KS-MH-12":c==4?"ASP RESET":c==5?"PRIVATE-UNLISTED-BUTTON":c==7?"user password":null,
                Action=c>=2&&c<=5?1:0,Text=c==6||c==7?1:0,Interfaces=c==6?1:0,Width=100,Height=30};
            return true;
        }
        public long Child(int vm,long c,int idx){return idx+2;}
        public void Release(int vm,long c){Releases++;}
        public string LabelText(int vm,long c,JabInfo info){TextCalls++;return "ARIZA";}
        public string CurrentValue(int vm,long c,JabInfo info){ValueCalls++;return "27.35";}
    }
    internal static int Run(){
        string path=Environment.GetEnvironmentVariable("OA_JAB_LOG");
        try{
            if(Marshal.SizeOf(typeof(JabInfo))!=6188||Marshal.SizeOf(typeof(JabTextInfo))!=12)throw new Exception("JAB ABI structure size");
            var a=new JabSample{Roots=1,BeforeBackground=true,AfterBackground=true};var f=new Fake();
            JabReadOnly.Walk(f,1,1,0,a,Stopwatch.StartNew());
            if(a.Nodes!=3||a.Excluded!=1||a.Labels!=1||a.EquipmentHints!=1||a.StatusHints!=1||f.Releases!=2||f.TextCalls!=1||a.Report(1).Contains("KS-MH-01")||a.Report(1).Contains("secret"))throw new Exception("Traversal/privacy/refcount");
            var b=new JabSample();if(!JabReadOnly.Conclusion(b,b).Contains("bulunamadı")||!JabReadOnly.Conclusion(a,b).Contains("doğrulanmadı")||!JabReadOnly.Conclusion(a,a).Contains("güncelliği"))throw new Exception("Conclusions");
            var x=new JabSample{Roots=1,BeforeBackground=true,AfterBackground=true};var bf=new ButtonFake();
            JabReadOnly.Walk(bf,1,1,0,x,Stopwatch.StartNew());
            string report=x.Report(1),conclusion=JabReadOnly.Conclusion(x,x);
            if(x.Nodes!=7||x.ButtonNodes!=4||x.NamedButtons!=4||x.ButtonActions!=4||x.MenuButtons!=1||x.CodeButtons!=1||x.CommandButtons!=1||x.OtherButtons!=1||
                x.Labels!=0||x.TextRead!=1||x.NumericValues!=1||x.OtherStatusHints<1||x.Excluded!=1||bf.Releases!=6||bf.TextCalls!=1||bf.ValueCalls!=1)throw new Exception("Button metadata, value count, scope or release");
            if(!report.Contains("KLIMA SANTRALLERI")||report.Contains("KS-MH-12")||report.Contains("ASP RESET")||report.Contains("PRIVATE-UNLISTED")||report.Contains("27.35")||report.Contains("user password"))throw new Exception("Report privacy");
            if(!conclusion.Contains("KLIMA SANTRALLERI")||!conclusion.Contains("otomatik gezinme doğrulanmadı")||!conclusion.Contains("Hiçbir eylem çağrılmadı"))throw new Exception("Menu conclusion");
            if(!String.IsNullOrEmpty(path))File.WriteAllText(path,"JAB ABI size, read-only mock traversal, reference release, button and menu metadata, numeric getter counts, password exclusion, report privacy and no false success passed. No live JAB/applet connection.");
            return 0;
        }catch(Exception e){if(!String.IsNullOrEmpty(path))File.WriteAllText(path,e.ToString());return 1;}
    }
}
}
