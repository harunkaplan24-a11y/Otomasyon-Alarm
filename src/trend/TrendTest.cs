using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Automation;
using System.Windows.Forms;
using Accessibility;

[assembly:System.Reflection.AssemblyTitle("Otomasyon Alarm • Trend 963 Merkezi Liste Testi")]
[assembly:System.Reflection.AssemblyVersion("0.4.0.0")]
namespace TrendDiagnostic {
static class Safe {
    public static bool Sensitive(string text){return Regex.IsMatch(text??"",@"(?i)password|passwd|passcode|credential|user\s*name|login|log\s*in|sign\s*in|kullanıcı\s*adı|şifre|parola|session\s*token");}
    public static string Clean(string s){
        if(String.IsNullOrWhiteSpace(s))return "";
        s=Regex.Replace(s,@"(?i)(https?://[^\s]+|[?&]?(?:sid|session(?:id|token)?|token|password|passwd|pwd)\s*[:=]\s*[^\s,;]+)","[gizlendi]");
        s=Regex.Replace(s,@"[\u0000-\u001f]+"," ").Trim();
        return s.Length>300?s.Substring(0,300)+"…":s;
    }
    public static string EventKind(string s){
        if(Regex.IsMatch(s??"",@"\bCLEARED\b",RegexOptions.IgnoreCase))return "CLEARED";
        if(Regex.IsMatch(s??"",@"\bOCCURRED\b",RegexOptions.IgnoreCase))return "OCCURRED";
        return "OTHER";
    }
}
static class Native {
    internal delegate bool EnumProc(IntPtr h,IntPtr p);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc f,IntPtr p);
    [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr h,EnumProc f,IntPtr p);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsChild(IntPtr parent, IntPtr child);
    [DllImport("user32.dll")] public static extern IntPtr GetParent(IntPtr child);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [StructLayout(LayoutKind.Sequential)] internal struct Rect {public int L,T,R,B;}
    [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr h,out Rect r);
    [DllImport("user32.dll")] internal static extern bool PrintWindow(IntPtr w,IntPtr dc,uint flags);
    [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr wp,IntPtr lp,uint flags,uint timeout,out IntPtr result);
    // Standard-control, pointer-free read-only getters. Do not access or allocate memory in Trend.
    public static bool Query(IntPtr h,uint msg,out IntPtr result,out int error){
        bool ok=SendMessageTimeout(h,msg,IntPtr.Zero,IntPtr.Zero,2,1200,out result)!=IntPtr.Zero;
        error=ok?0:Marshal.GetLastWin32Error();return ok;
    }
    public static string ListCount(IntPtr h){
        if(!String.Equals(Class(h),"SysListView32",StringComparison.OrdinalIgnoreCase))return "standart SysListView32 değil";
        IntPtr result;int err;return Query(h,0x1004,out result,out err)?result.ToInt64().ToString(CultureInfo.InvariantCulture):"yanıt yok, Win32 hata="+err;
    }
    public static IntPtr ListHeader(IntPtr h){
        IntPtr header;int err;
        if(!String.Equals(Class(h),"SysListView32",StringComparison.OrdinalIgnoreCase)||!Query(h,0x101f,out header,out err)
            ||header==IntPtr.Zero||!IsChild(h,header)||!String.Equals(Class(header),"SysHeader32",StringComparison.OrdinalIgnoreCase))return IntPtr.Zero;
        return header;
    }
    public static int ColumnCount(IntPtr header){
        IntPtr count;int err;
        return header!=IntPtr.Zero&&Class(header)=="SysHeader32"&&Query(header,0x1200,out count,out err)?(int)count.ToInt64():-1;
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder s,int n);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("oleacc.dll")] public static extern int AccessibleObjectFromWindow(IntPtr w,uint objid,ref Guid iid,[MarshalAs(UnmanagedType.Interface)] out IAccessible obj);
    [DllImport("oleacc.dll")] public static extern int AccessibleChildren(IAccessible parent,int start,int count,[Out,MarshalAs(UnmanagedType.LPArray,ArraySubType=UnmanagedType.Struct,SizeParamIndex=2)] object[] children,out int obtained);
    public static string Title(IntPtr h){var s=new StringBuilder(500);GetWindowText(h,s,s.Capacity);return s.ToString();}
    public static string Class(IntPtr h){var s=new StringBuilder(180);GetClassName(h,s,s.Capacity);return s.ToString();}
    public static string Proc(IntPtr h){try {uint p;GetWindowThreadProcessId(h,out p);using(var proc=Process.GetProcessById((int)p))return proc.ProcessName;}catch{return "";}}
    public static bool AlarmWindow(IntPtr h){return Title(h).IndexOf("Alarm and Event Processing",StringComparison.OrdinalIgnoreCase)>=0;}
    public static bool Trend(IntPtr h){return Regex.IsMatch(Title(h)+" "+Proc(h),@"(?i)alarm and event processing|trend\s*963|963\s*supervisor|\b963\b|\btrend\b|alarmhistory|trend963|963server");}
}
sealed class Choice {
    public IntPtr H;public string Title;
    public override string ToString(){return Title;}
}
sealed class Scanner {
    readonly StringBuilder body=new StringBuilder();readonly Stopwatch clock=Stopwatch.StartNew();
    int uiNodes,msNodes,rows,occurred,cleared,errors;bool limit;readonly HashSet<string> events=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    bool Stop(){if(clock.ElapsedMilliseconds>14500||uiNodes+msNodes>=1200||body.Length>150000){limit=true;return true;}return false;}
    void Line(string text){
        if(String.IsNullOrWhiteSpace(text)||body.Length>150000)return;
        text=Safe.Clean(text);
        if(Safe.Sensitive(text))return;
        body.AppendLine(text);
        string kind=Safe.EventKind(text);
        if(kind!="OTHER"&&events.Add(text)){if(kind=="OCCURRED")occurred++;else cleared++;}
    }
    sealed class ListTarget {
        public IntPtr Window,Header;
        public int Columns,Width,Height;
        public bool IncomingParent,AlarmHeaders;
        public string HeaderNames="";
        public int Score {get{return (IncomingParent?10000:0)+(AlarmHeaders?5000:0)+(Columns==7?100:0);}}
    }
    bool IncomingParent(IntPtr node,IntPtr selected){
        var h=node;
        for(int i=0;i<20&&h!=IntPtr.Zero&&h!=selected;i++,h=Native.GetParent(h)){
            string title=Native.Title(h);
            if(String.Equals(title.Trim(),"Incoming Alarms",StringComparison.OrdinalIgnoreCase))return true;
        }
        // Walk only ancestors of this specific list; no traversal into other pages.
        try{
            AutomationElement e=AutomationElement.FromHandle(node);
            for(int i=0;i<20&&e!=null&&clock.ElapsedMilliseconds<6500;i++){
                if(String.Equals(Name(e).Trim(),"Incoming Alarms",StringComparison.OrdinalIgnoreCase))return true;
                if(e.Current.NativeWindowHandle==selected.ToInt64())break;
                e=TreeWalker.RawViewWalker.GetParent(e);
            }
        }catch{}
        return false;
    }
    string HeaderNames(IntPtr header){
        if(header==IntPtr.Zero)return "";
        var names=new List<string>();
        try{
            var root=AutomationElement.FromHandle(header);
            var walker=TreeWalker.RawViewWalker;
            var e=walker.GetFirstChild(root);
            while(e!=null&&names.Count<16&&clock.ElapsedMilliseconds<6500){
                string n=Name(e);if(!String.IsNullOrWhiteSpace(n)&&!Safe.Sensitive(n))names.Add(n);
                e=walker.GetNextSibling(e);
            }
        }catch{}
        if(names.Count<2){
            try{
                Guid iid=new Guid("618736E0-3C3D-11CF-810C-00AA00389B71");
                IAccessible acc;int hr=Native.AccessibleObjectFromWindow(header,0xFFFFFFFC,ref iid,out acc);
                if(hr>=0&&acc!=null){
                    int count=Math.Min(16,acc.accChildCount);
                    for(int i=1;i<=count&&clock.ElapsedMilliseconds<7500;i++){
                        try{
                            string n=acc.get_accName(i);
                            if(!String.IsNullOrWhiteSpace(n)&&!Safe.Sensitive(n))names.Add(n);
                        }catch{}
                    }
                }
            }catch{}
        }
        return String.Join(" | ",names);
    }
    ListTarget FindList(IntPtr selected){
        var candidates=new List<ListTarget>();
        int total=0;
        Native.EnumChildWindows(selected,delegate(IntPtr w,IntPtr p){
            if(!String.Equals(Native.Class(w),"SysListView32",StringComparison.OrdinalIgnoreCase))return true;
            total++;
            if(!Native.IsWindowVisible(w))return true;
            Native.Rect rect;
            if(!Native.GetWindowRect(w,out rect)||rect.R-rect.L<180||rect.B-rect.T<80)return true;
            candidates.Add(new ListTarget{Window=w,Width=rect.R-rect.L,Height=rect.B-rect.T});
            return candidates.Count<12;
        },IntPtr.Zero);
        Line("Win32 SysListView32 toplam: "+total+" | görünür, yeterli boyutta: "+candidates.Count);
        foreach(var candidate in candidates){
            if(clock.ElapsedMilliseconds>8500)break;
            candidate.Header=Native.ListHeader(candidate.Window);
            candidate.Columns=Native.ColumnCount(candidate.Header);
            candidate.IncomingParent=IncomingParent(candidate.Window,selected);
            candidate.HeaderNames=HeaderNames(candidate.Header);
            candidate.AlarmHeaders=Regex.IsMatch(candidate.HeaderNames,@"(?i)module\s*label")&&Regex.IsMatch(candidate.HeaderNames,@"(?i)description")&&
                (Regex.IsMatch(candidate.HeaderNames,@"(?i)site\s*name")||Regex.IsMatch(candidate.HeaderNames,@"(?i)os\s*name"));
            Line("Aday "+candidate.Width+"x"+candidate.Height+" | sütun="+candidate.Columns+" | Incoming Alarms üst bileşen="+candidate.IncomingParent+" | satır="+Native.ListCount(candidate.Window));
            Line("Başlıklar: "+(candidate.HeaderNames.Length==0?"okunamadı":candidate.HeaderNames));
        }
        var eligible=candidates.FindAll(x=>x.IncomingParent||x.AlarmHeaders);
        if(eligible.Count==1){Line("Hedef liste üst bileşen veya başlıklarla doğrulandı.");return eligible[0];}
        if(eligible.Count>1){Line("Birden fazla doğrulanmış aday var. Karışmayı önlemek için doğrudan satır okuması yapılmadı.");return null;}
        if(candidates.Count==1&&candidates[0].Columns==7){
            Line("Tek görünür 7 sütunlu aday seçildi; Incoming Alarms kimliği raporda ayrıca kontrol edilmeli.");return candidates[0];
        }
        Line("Incoming Alarms adayını kesin ayıramadık. Diğer sayfalardaki kayıtlar okunmadı.");return null;
    }
    public string Run(IntPtr selected,bool foreground){
        if(!Native.IsWindow(selected)||!Native.IsWindowVisible(selected)||!Native.AlarmWindow(selected))return "Alarm and Event Processing penceresi bulunamadı. Doğru pencereyi seçin.";
        if(Native.IsIconic(selected))return "Trend 963 küçültülmüş. Incoming Alarms sekmesini açık bırakıp tekrar deneyin.";
        if(foreground){
            body.AppendLine("ÖN PLAN OCR TESTİ — yalnızca kullanıcı seçilen alarm penceresini öne getirdiğinde ekran görüntüsü alınır.");
            System.Threading.Thread.Sleep(7000);
            if(Native.GetForegroundWindow()!=selected)Line("7 saniye sonunda seçili Trend alarm penceresi ön planda değildi. Ekrandan hiçbir görüntü alınmadı.");
            else TryOcr(selected,true);
            return Report(occurred+cleared>0);
        }
        body.AppendLine("WIN32 HEDEFLİ OKUMA: Incoming Alarms > SysListView32");
        var target=FindList(selected);
        if(target!=null){
            IntPtr h=target.Window;
            Line("Hedef standart liste | Win32 satır sayısı: "+Native.ListCount(h));
            // Start with the dedicated MSAA client, then UIA. The whole application tree is never traversed.
            try{
                Guid iid=new Guid("618736E0-3C3D-11CF-810C-00AA00389B71");
                IAccessible accessible;int hr=Native.AccessibleObjectFromWindow(h,0xFFFFFFFC,ref iid,out accessible);
                Line("MSAA OBJID_CLIENT sonucu: 0x"+hr.ToString("X8"));
                if(hr>=0&&accessible!=null)WalkMs(accessible,0,0,"LIST-MSAA");
            }catch(Exception ex){errors++;Line("MSAA erişim hatası: "+ex.GetType().Name);}
            if(!Stop()){
                try{var list=AutomationElement.FromHandle(h);if(list!=null){Line("UIA sınıfı: "+list.Current.ClassName);WalkUia(list,0,"LIST-UIA");}}
                catch(Exception ex){errors++;Line("UIA erişim hatası: "+ex.GetType().Name);}
            }
        }
        bool ocrFound=false;
        if(occurred+cleared==0){
            int previous=occurred+cleared;
            Line("Doğrudan metin yok. Seçili alarm penceresinin arka plan görüntüsü OCR denemesi (List1 bulunması şart değil).");
            // Capture the explicitly selected alarm window, not the desktop or other Trend modules.
            // A fresh visible list must be verified separately; PrintWindow can return stale or blank content.
            TryOcr(selected,false);
            ocrFound=occurred+cleared>previous;
        }
        return Report(ocrFound);
    }
    string Report(bool ocrFound){
        var title=new StringBuilder();title.AppendLine("TREND 963 — MERKEZİ LİSTE TESTİ 0.4");
        title.AppendLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        title.AppendLine("Windows düğümleri: "+uiNodes+" | MSAA düğümleri: "+msNodes+" | Grid satırları: "+rows+" | hata: "+errors);
        title.AppendLine("Metinde OCCURRED: "+occurred+" | CLEARED: "+cleared+" (test satırlarında görülen ifadeler, canlı alarm toplamı değildir)");
        if(ocrFound)title.AppendLine("SONUÇ: Görüntü OCR ile alarm kelimesi okundu; canlı veri, satır eşleşmesi ve arka plan güncelliği doğrulanmış değildir.");
        else if(occurred>0||cleared>0)title.AppendLine("SONUÇ: Doğrudan erişilebilir alarm durumu metinleri bulundu. Ekipman, açıklama, kontrolör ve zamanın aynı satıra ait olup olmadığı kontrol edilmeli.");
        else title.AppendLine("SONUÇ: OCCURRED/CLEARED metinleri bulunamadı. Açık alarm listesinin verilerinin Windows erişilebilirlik arayüzünden sunulup sunulmadığı kesinleşmedi.");
        if(limit)title.AppendLine("Tarama sınırlandırıldı. Bu sonuç tüm kayıtları okuduğumuz anlamına gelmez.");
        title.AppendLine("Salt okunur test. Alarm onaylama/müdahale/ekran değiştirme yok. Alarm özelliği etkin değil. Paylaşmadan önce raporu kontrol edin.");
        title.AppendLine();title.Append(body);
        return title.ToString();
    }
    void TryOcr(IntPtr h,bool foreground){
        string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ocr"), exe=Path.Combine(dir,"tesseract.exe");
        if(!File.Exists(exe)){Line("OCR paketi yok. ZIP dosyasını tamamıyla çıkarın.");return;}
        if(!Native.IsWindow(h)||!Native.AlarmWindow(h)||!Native.IsWindowVisible(h)||Native.IsIconic(h)){Line("Seçili alarm penceresi artık görünür değil.");return;}
        if(foreground&&Native.GetForegroundWindow()!=h){Line("Alarm penceresi artık ön planda değil. Görüntü alınmadı.");return;}
        Native.Rect r;if(!Native.GetWindowRect(h,out r)){Line("Liste boyutu okunamadı.");return;}
        int w=r.R-r.L,height=r.B-r.T;
        if(w<100||height<100||w>4000||height>2500){Line("Liste boyutu uygun değil.");return;}
        string file=Path.Combine(Path.GetTempPath(),"OA-Trend-OCR-"+Guid.NewGuid().ToString("N")+".png");
        try{
            using(var b=new Bitmap(w,height)){
                using(var g=Graphics.FromImage(b)){
                    g.Clear(Color.Black);
                    if(foreground){
                        var area=new Rectangle(r.L,r.T,w,height);var clip=Rectangle.Intersect(area,SystemInformation.VirtualScreen);
                        if(clip.Width<100||clip.Height<100||Native.GetForegroundWindow()!=h){Line("Seçili alarm penceresi ekran dışında veya önde değil.");return;}
                        g.CopyFromScreen(clip.X,clip.Y,clip.X-r.L,clip.Y-r.T,clip.Size,CopyPixelOperation.SourceCopy);
                        if(Native.GetForegroundWindow()!=h){Line("Görüntü alırken pencere değişti; görüntü atıldı.");return;}
                        Line("Görüntü kaynağı: ön plandaki seçili alarm penceresi.");
                    }else{
                        IntPtr dc=g.GetHdc();bool ok;
                        try{ok=Native.PrintWindow(h,dc,0);if(!ok)ok=Native.PrintWindow(h,dc,2);}finally{g.ReleaseHdc(dc);}
                        if(!ok){Line("PrintWindow alarm penceresinin görüntüsünü vermedi. Ön plan testi deneyin.");return;}
                        Line("Görüntü kaynağı: PrintWindow (arka plan; güncelliği doğrulanmalı).");
                    }
                }
                // Detect a blank capture before OCR; only the alarm-list HWND is rendered.
                int min=255,max=0;
                for(int y=0;y<height;y+=3)for(int x=0;x<w;x+=3){Color c=b.GetPixel(x,y);int v=(c.R+c.G+c.B)/3;min=Math.Min(min,v);max=Math.Max(max,v);}
                if(max-min<12){Line("Alarm penceresinin görüntüsü boş/tek renkli. Ön plan testi deneyin.");return;}
                // Retain full width; the right-hand scrollbar may vary by display.
                int width=w;
                using(var scaled=new Bitmap(width*2,height*2)){
                    using(var g=Graphics.FromImage(scaled)){g.Clear(Color.White);g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;g.DrawImage(b,new Rectangle(0,0,width*2,height*2),new Rectangle(0,0,width,height),GraphicsUnit.Pixel);}
                    scaled.Save(file,System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            string args="\""+file+"\" stdout --tessdata-dir \""+Path.Combine(dir,"tessdata")+"\" -l tur+eng --oem 1 --psm 6";
            var pi=new ProcessStartInfo(exe,args){WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8};
            pi.EnvironmentVariables["OMP_THREAD_LIMIT"]="2";
            var result=new StringBuilder();using(var proc=new Process()){
                proc.StartInfo=pi;proc.OutputDataReceived+=delegate(object sender,DataReceivedEventArgs e){if(e.Data!=null)result.AppendLine(e.Data);};proc.ErrorDataReceived+=delegate{};
                proc.Start();proc.BeginOutputReadLine();proc.BeginErrorReadLine();
                if(!proc.WaitForExit(14000)){proc.Kill();proc.WaitForExit(1000);Line("OCR zaman aşımı.");return;}
                proc.WaitForExit();if(proc.ExitCode!=0){Line("OCR çalıştırılamadı: "+proc.ExitCode);return;}
            }
            // Require alarm table header before accepting event words; a different view never counts.
            string ocr=result.ToString();
            bool header=Regex.IsMatch(ocr,@"(?i)module\s*label")&&Regex.IsMatch(ocr,@"(?i)description")&&Regex.IsMatch(ocr,@"(?i)priority");
            if(!header){Line("OCR tamamlandı fakat alarm tablosu başlıkları doğrulanmadı. Incoming Alarms sekmesini açın; sonuç alarm yok anlamına gelmez.");return;}
            body.AppendLine("OCR metni (deneme; görüntü eski veya eksik olabilir):");
            foreach(string line in ocr.Split('\n'))Line(line);
        }catch(Exception ex){errors++;Line("Görüntü okuma hatası: "+ex.GetType().Name);}
        finally{try{File.Delete(file);}catch{}}
    }
    static string Name(AutomationElement e){try{return e.Current.Name??"";}catch{return "";}}
    bool SkipUia(AutomationElement e){
        try{
            var c=e.Current;return c.IsPassword||c.ControlType==ControlType.Edit||c.ControlType==ControlType.ComboBox||Safe.Sensitive(c.Name);
        }catch{return true;}
    }
    string ReadUia(AutomationElement e){
        if(SkipUia(e))return "";
        var n=Name(e);string v="";
        try{
            object p;if(e.TryGetCurrentPattern(ValuePattern.Pattern,out p)){
                var vp=(ValuePattern)p;if(vp.Current.IsReadOnly)v=vp.Current.Value;
            }
        }catch{}
        if(Safe.Sensitive(n+" "+v))return "";
        return Safe.Clean(n+(String.IsNullOrWhiteSpace(v)||v==n?"":" | "+v));
    }
    void WalkUia(AutomationElement e,int depth,string path){
        if(Stop()||depth>18)return;uiNodes++;
        if(SkipUia(e))return;
        try{
            var c=e.Current;string role=c.ControlType.ProgrammaticName.Replace("ControlType.","");string n=ReadUia(e);
            if(!String.IsNullOrEmpty(n))Line(path+" ["+role+"] "+n);
            if(c.ControlType==ControlType.TabItem){
                object item;if(e.TryGetCurrentPattern(SelectionItemPattern.Pattern,out item)&&((SelectionItemPattern)item).Current.IsSelected)Line(path+" [selected tab] "+n);
            }
            object pat;
            if(e.TryGetCurrentPattern(GridPattern.Pattern,out pat)){
                var grid=(GridPattern)pat;int rc=grid.Current.RowCount,cc=grid.Current.ColumnCount;
                Line(path+" [Grid] satır="+rc+" sütun="+cc);
                for(int r=0;r<Math.Min(rc,75)&&!Stop();r++){
                    var vals=new List<string>();
                    for(int col=0;col<Math.Min(cc,12)&&!Stop();col++){
                        try{var cell=grid.GetItem(r,col);string v=ReadUia(cell);if(v.Length==0){
                            var child=TreeWalker.ControlViewWalker.GetFirstChild(cell);
                            if(child!=null)v=ReadUia(child);
                        }vals.Add(v);}catch{vals.Add("");errors++;}
                    }
                    if(vals.Exists(x=>x.Length>0)){rows++;Line("GRID "+r+" | "+String.Join(" || ",vals));}
                }
            }
        }catch{errors++;}
        try{
            var walker=TreeWalker.RawViewWalker;AutomationElement c=walker.GetFirstChild(e);int i=0;
            while(c!=null&&!Stop()&&i<500){WalkUia(c,depth+1,path+"."+i);i++;c=walker.GetNextSibling(c);}
        }catch{errors++;}
    }
    static int Int(object v){try{return Convert.ToInt32(v,CultureInfo.InvariantCulture);}catch{return 0;}}
    void WalkMs(IAccessible a,object child,int depth,string path){
        if(Stop()||depth>14)return;msNodes++;
        int role=0,state=0;string n="",v="";
        try{role=Int(a.get_accRole(child));state=Int(a.get_accState(child));n=a.get_accName(child)??"";}catch{errors++;}
        // Never read protected or editable text fields, credential controls, or combo edits.
        if((state&0x20000000)!=0||role==0x2e||(role==0x2a&&(state&0x40)==0)||Safe.Sensitive(n))return;
        try{v=a.get_accValue(child)??"";}catch{}
        string desc="";try{desc=a.get_accDescription(child)??"";}catch{}
        if(!Safe.Sensitive(n+" "+v+" "+desc)&&(!String.IsNullOrWhiteSpace(n)||!String.IsNullOrWhiteSpace(v)||!String.IsNullOrWhiteSpace(desc)))Line(path+" [rol "+role+"] "+n+(v==n?"":" | "+v)+(desc.Length==0||desc==n||desc==v?"":" | Açıklama: "+desc));
        if(!(child is int)||(int)child!=0)return;
        int count=0;try{count=a.accChildCount;}catch{return;}
        if(depth==0)Line(path+" [MSAA kök] rol="+role+" | çocuk="+count);
        count=Math.Min(count,250);if(count<=0)return;
        var arr=new object[count];
        try{
            int obtained;int hr=Native.AccessibleChildren(a,0,count,arr,out obtained);
            if(hr<0||obtained==0){
                if(depth==0)Line(path+" AccessibleChildren: 0x"+hr.ToString("X8")+"; doğrudan çocuk kimliği deneniyor.");
                for(int i=1;i<=count&&!Stop();i++){
                    object obj=null;try{obj=a.get_accChild(i);}catch{}
                    IAccessible ac=obj as IAccessible;if(ac!=null)WalkMs(ac,0,depth+1,path+"."+i);else WalkMs(a,i,depth+1,path+"."+i);
                }
                return;
            }
            for(int i=0;i<Math.Min(obtained,count)&&!Stop();i++){
                IAccessible ac=arr[i] as IAccessible;
                if(ac!=null)WalkMs(ac,0,depth+1,path+"."+i);
                else if(arr[i] is int)WalkMs(a,(int)arr[i],depth+1,path+"."+i);
            }
        }catch{errors++;}
    }
}
sealed class MainForm:Form {
    readonly ComboBox choices=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
    readonly CheckBox all=new CheckBox{Text="Tüm açık pencereleri göster",AutoSize=true};
    readonly Button refresh=new Button{Text="Yenile"},read=new Button{Text="Doğrudan liste testi"},foreground=new Button{Text="Ön plan görüntü testi"},save=new Button{Text="Raporu kaydet"};
    readonly TextBox report=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=false,Font=new Font("Consolas",10)};
    readonly Label status=new Label{AutoSize=true};
    readonly Timer timer=new Timer{Interval=250};Process worker;string temp;DateTime started;
    public MainForm(){
        Text="Trend 963 Merkezi Alarm Listesi Testi 0.4";StartPosition=FormStartPosition.CenterScreen;Size=new Size(1010,680);MinimumSize=new Size(700,450);Font=new Font("Segoe UI",10);
        var head=new Panel{Dock=DockStyle.Top,Height=155,Width=ClientSize.Width,BackColor=Color.FromArgb(231,240,249)};
        head.Controls.Add(new Label{Text="Merkezi alarm listesi • salt okunur test",Font=new Font("Segoe UI",18,FontStyle.Bold),AutoSize=true,Location=new Point(16,10)});
        head.Controls.Add(new Label{Text="Trend 963 içinde Incoming Alarms sekmesini aç; aşağıdan native pencereyi seç.",AutoSize=true,Location=new Point(18,52)});
        choices.SetBounds(18,82,ClientSize.Width-355,30);choices.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
        refresh.SetBounds(ClientSize.Width-325,80,100,34);refresh.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        read.SetBounds(ClientSize.Width-215,80,180,34);read.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        all.Location=new Point(18,123);foreground.SetBounds(ClientSize.Width-215,118,180,30);foreground.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        head.Controls.AddRange(new Control[]{choices,refresh,read,all,foreground});
        var bottom=new Panel{Dock=DockStyle.Bottom,Height=57,Width=ClientSize.Width};save.SetBounds(12,10,150,35);save.Enabled=false;
        status.Location=new Point(174,16);bottom.Controls.AddRange(new Control[]{save,status});
        report.Text="Alarm and Event Processing penceresini seçin. Test yalnızca erişilebilir listeyi okumayı dener.\r\nHerhangi bir komut göndermez, alarm onaylamaz ve tıklama yapmaz.";
        Controls.Add(report);Controls.Add(bottom);Controls.Add(head);
        refresh.Click+=delegate{RefreshList();};all.CheckedChanged+=delegate{RefreshList();};
        read.Click+=delegate{Start(false);};foreground.Click+=delegate{Start(true);};save.Click+=delegate{Save();};timer.Tick+=delegate{Poll();};Shown+=delegate{RefreshList();};FormClosing+=delegate{Stop();};
    }
    void RefreshList(){
        choices.Items.Clear();int preferred=-1;
        Native.EnumWindows(delegate(IntPtr h,IntPtr ignored){
            if(h==Handle||!Native.IsWindowVisible(h))return true;
            string t=Native.Title(h);if(String.IsNullOrWhiteSpace(t)||Safe.Sensitive(t)||(!all.Checked&&!Native.Trend(h)))return true;
            int ix=choices.Items.Add(new Choice{H=h,Title=Safe.Clean(t)+" ["+Safe.Clean(Native.Proc(h))+"]"});
            if(Native.AlarmWindow(h))preferred=ix;else if(preferred<0&&Native.Trend(h))preferred=ix;return true;
        },IntPtr.Zero);
        if(choices.Items.Count>0)choices.SelectedIndex=preferred>=0?preferred:0;
        read.Enabled=foreground.Enabled=choices.Items.Count>0;
        status.Text=choices.Items.Count==0?"Trend 963 penceresi bulunamadı. Tüm pencereleri göster'i deneyin.":"Hazır.";
    }
    void Start(bool front){
        var ch=choices.SelectedItem as Choice;if(ch==null||!Native.IsWindow(ch.H)){RefreshList();return;}
        if(!Native.AlarmWindow(ch.H)){MessageBox.Show("Alarm and Event Processing penceresini seçin.");return;}
        string instruction=front?"Tamam'a bastıktan sonra 7 saniye içinde Trend 963 Incoming Alarms ekranına geçin. Başka uygulamalar üstünde kalmasın. Yalnız seçili alarm penceresi öndeyse görüntü alınır.":"Incoming Alarms sekmesini açık bırakın. Yalnızca seçili alarm listesi ve alarm penceresi okunacaktır.";
        if(MessageBox.Show(this,instruction,"Salt okunur test",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
        try{
            temp=Path.Combine(Path.GetTempPath(),"OA-TrendTest-"+Guid.NewGuid().ToString("N")+".txt");
            var pi=new ProcessStartInfo(Application.ExecutablePath,"--worker "+ch.H.ToInt64().ToString(CultureInfo.InvariantCulture)+" \""+temp+"\" "+(front?"1":"0")){UseShellExecute=false,CreateNoWindow=true};
            worker=Process.Start(pi);started=DateTime.UtcNow;timer.Start();choices.Enabled=refresh.Enabled=read.Enabled=foreground.Enabled=all.Enabled=save.Enabled=false;
            status.Text="Alarm listesi okunuyor…";report.Text=front?"7 saniye içinde Trend alarm ekranına geçin.":"Doğrudan veri ve arka plan görüntüsü test ediliyor. En fazla 50 saniye.";
        }catch(Exception ex){Stop();report.Text="Başlatılamadı: "+ex.Message;all.Enabled=refresh.Enabled=choices.Enabled=true;read.Enabled=foreground.Enabled=choices.Items.Count>0;}
    }
    void Poll(){
        if(worker==null)return;bool timeout=(DateTime.UtcNow-started).TotalSeconds>50;
        if(!worker.HasExited&&!timeout)return;
        try{report.Text=File.Exists(temp)?File.ReadAllText(temp,Encoding.UTF8):"Okuma tamamlanamadı. Seçili pencere erişilebilirlik yanıtı vermedi. Bu sonuç alarm yok anlamına gelmez."; }
        catch(Exception ex){report.Text="Rapor okunamadı: "+ex.Message;}
        Stop();all.Enabled=refresh.Enabled=choices.Enabled=save.Enabled=true;read.Enabled=foreground.Enabled=choices.Items.Count>0;status.Text=timeout?"Zaman aşımı; sadece test işlemi kapatıldı.":"Test tamamlandı.";
    }
    void Stop(){timer.Stop();if(worker!=null){try{if(!worker.HasExited)worker.Kill();}catch{}worker.Dispose();worker=null;}if(temp!=null){try{File.Delete(temp);}catch{}temp=null;}}
    void Save(){using(var d=new SaveFileDialog{FileName="Trend963-Test-Raporu.txt",Filter="Metin dosyası (*.txt)|*.txt"})if(d.ShowDialog(this)==DialogResult.OK){try{File.WriteAllText(d.FileName,report.Text,new UTF8Encoding(true));status.Text="Rapor kaydedildi.";}catch(Exception ex){MessageBox.Show(this,ex.Message);}}}
}
static class Program {
    [STAThread] static int Main(string[] args){
        try{Native.SetProcessDPIAware();}catch{}
        if(args.Length==1&&args[0]=="--self-test")return Safe.EventKind("LOW VALUE CLEARED")=="CLEARED"&&Safe.EventKind("DIGIN ON OCCURRED")=="OCCURRED"&&Safe.EventKind("Automatic data recording OK")=="OTHER"&&Safe.Clean("SID=abc")=="[gizlendi]"?0:1;
        if(args.Length==4&&args[0]=="--worker"){
            try{long w=Int64.Parse(args[1],CultureInfo.InvariantCulture);File.WriteAllText(args[2],new Scanner().Run(new IntPtr(w),args[3]=="1"),new UTF8Encoding(true));return 0;}
            catch(Exception e){try{File.WriteAllText(args[2],"Test hatası: "+e.GetType().Name+" — "+Safe.Clean(e.Message),Encoding.UTF8);}catch{}return 1;}
        }
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new MainForm());return 0;
    }
}
}
