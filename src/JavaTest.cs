using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Otomasyon Alarm - Java Okuma Testi")]
[assembly: System.Reflection.AssemblyVersion("0.2.0.0")]

static class Native {
    internal delegate bool EnumProc(IntPtr window, IntPtr data);
    [DllImport("user32.dll")] internal static extern bool EnumWindows(EnumProc f, IntPtr p);
    [DllImport("user32.dll")] internal static extern bool EnumChildWindows(IntPtr w, EnumProc f, IntPtr p);
    [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr w);
    [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr w);
    [DllImport("user32.dll")] internal static extern bool IsChild(IntPtr parent, IntPtr child);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int len);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int len);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w, out uint pid);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] internal static extern IntPtr LoadLibraryEx(string file, IntPtr reserved, uint flags);
    [DllImport("kernel32.dll", CharSet=CharSet.Ansi, ExactSpelling=true)] internal static extern IntPtr GetProcAddress(IntPtr module, string name);
    internal static string Title(IntPtr w) { var b = new StringBuilder(512); GetWindowText(w,b,b.Capacity); return b.ToString(); }
    internal static string Class(IntPtr w) { var b = new StringBuilder(256); GetClassName(w,b,b.Capacity); return b.ToString(); }
    internal static string ProcessName(IntPtr w) { try { uint p; GetWindowThreadProcessId(w,out p); using(var proc=Process.GetProcessById((int)p)) return proc.ProcessName; } catch { return ""; } }
    internal static uint ProcessId(IntPtr w) { uint p; GetWindowThreadProcessId(w,out p); return p; }
    internal static bool JavaFrame(IntPtr w) {
        string c=Class(w).ToLowerInvariant();
        return c.StartsWith("sunawt") || c.Contains("javaplugin") || c.Contains("jp2");
    }
    internal static bool JavaProcess(IntPtr w) {
        string p=ProcessName(w).ToLowerInvariant();
        return p=="java" || p=="javaw" || p=="jp2launcher" || p=="javaws";
    }
    internal static bool Candidate(IntPtr w) {
        string p=ProcessName(w).ToLowerInvariant(), c=Class(w).ToLowerInvariant();
        return p=="iexplore" || p=="msedge" || p=="java" || p=="javaw" || p=="jp2launcher" || c=="ieframe" || JavaFrame(w) || JavaProcess(w);
    }
}
static class Privacy {
    internal static string Clean(string s) {
        if (String.IsNullOrWhiteSpace(s)) return "";
        s=Regex.Replace(s, @"(?i)(https?://[^\s]+|[?&]?(?:sid|session(?:id|token)?|token|password|passwd|pwd)\s*[:=]\s*[^\s,;]+)", "[gizlendi]");
        s=Regex.Replace(s, @"[\u0000-\u001f]+", " ").Trim();
        return s.Length>240?s.Substring(0,240)+"…":s;
    }
    internal static bool Sensitive(string s) {
        return Regex.IsMatch(s??"", @"(?i)password|passwd|passcode|credential|user\s*name|login|log\s*in|sign\s*in|oturum|kullanıcı\s*adı|şifre|parola|session\s*token");
    }
}
sealed class Bridge {
    // Java 8 WindowsAccessBridge-32 uses 64-bit cookies on 64-bit Windows.
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    internal struct Info {
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=1024)] public string name;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=1024)] public string desc;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)] public string role;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)] public string roleEn;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)] public string states;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)] public string statesEn;
        public int index,count,x,y,width,height,component,action,selection,text,interfaces;
    }
    [StructLayout(LayoutKind.Sequential)] internal struct TextInfo { public int count,caret,index; }
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void Run();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int IsJava(IntPtr w);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int Root(IntPtr w,out int vm,out long context);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int Read(int vm,long context,out Info info);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate long Child(int vm,long context,int index);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate void Release(int vm,long context);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl,CharSet=CharSet.Unicode)] internal delegate int Value(int vm,long context,[Out] StringBuilder value,short length);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int TextDetails(int vm,long context,out TextInfo info,int x,int y);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl,CharSet=CharSet.Unicode)] internal delegate int TextRange(int vm,long context,int start,int end,[Out] StringBuilder value,short length);
    IntPtr module;
    internal string DllName;
    internal IsJava isJava;
    internal Root root;
    internal Read read;
    internal Child child;
    internal Release release;
    internal Value value;
    internal TextDetails textDetails;
    internal TextRange textRange;
    T Bind<T>(string name,bool optional) where T:class {
        var address=Native.GetProcAddress(module,name);
        if(address==IntPtr.Zero) { if(optional)return null; throw new InvalidOperationException("Eksik Java işlevi: "+name); }
        return Marshal.GetDelegateForFunctionPointer(address,typeof(T)) as T;
    }
    internal Bridge() {
        if(!Environment.Is64BitOperatingSystem) throw new InvalidOperationException("Bu test sürümü 64 bit Windows + 32 bit Java içindir. 32 bit Windows için farklı Java köprüsü gerekir.");
        var dirs=new List<string>();
        string pf=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        string java=Path.Combine(pf,"Java");
        dirs.Add(Path.Combine(java,@"jre1.8.0_451\bin"));
        dirs.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"SysWOW64"));
        try { if(Directory.Exists(java)) foreach(string d in Directory.GetDirectories(java,"jre*")) dirs.Add(Path.Combine(d,"bin")); } catch {}
        foreach(var d in dirs) {
            string file=Path.Combine(d,"WindowsAccessBridge-32.dll");
            if(!File.Exists(file)) continue;
            module=Native.LoadLibraryEx(file,IntPtr.Zero,8);
            if(module!=IntPtr.Zero) { DllName=Path.GetFileName(file)+" ("+Path.GetFileName(Path.GetDirectoryName(d))+")"; break; }
        }
        if(module==IntPtr.Zero) throw new InvalidOperationException("32 bit Java Access Bridge DLL yüklenemedi. Java 8 x86 kurulumunu ve jabswitch sonucunu kontrol edin. Java sürümünü değiştirmeyin.");
        isJava=Bind<IsJava>("isJavaWindow",false);
        root=Bind<Root>("getAccessibleContextFromHWND",false);
        read=Bind<Read>("getAccessibleContextInfo",false);
        child=Bind<Child>("getAccessibleChildFromContext",false);
        release=Bind<Release>("releaseJavaObject",false);
        value=Bind<Value>("getCurrentAccessibleValueFromContext",true);
        textDetails=Bind<TextDetails>("getAccessibleTextInfo",true);
        textRange=Bind<TextRange>("getAccessibleTextRange",true);
        Bind<Run>("Windows_run",false)();
    }
}
sealed class Scanner {
    readonly Bridge bridge;
    readonly StringBuilder report=new StringBuilder();
    readonly Stopwatch watch=new Stopwatch();
    int nodes,readable,errors,roots,javaWindows;
    bool truncated;
    internal Scanner(Bridge b) { bridge=b; }
    bool Limit() { if(nodes>=450 || watch.ElapsedMilliseconds>12000) { truncated=true; return true; } return false; }
    internal string Scan(IntPtr selected) {
        report.AppendLine("OTOMASYON ALARM — JAVA OKUMA TESTİ 0.2");
        report.AppendLine("Tarih: "+DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        report.AppendLine("Köprü: "+bridge.DllName+" | uygulama: x86");
        if(!Native.IsWindow(selected)||!Native.Candidate(selected)) return report.AppendLine("Seçilen pencere artık geçerli değil. Yenileyip yeniden seçin.").ToString();
        var handles=new List<IntPtr>(); handles.Add(selected);
        Native.EnumChildWindows(selected,delegate(IntPtr w,IntPtr unused) {
            if(handles.Count>=1500){truncated=true;return false;}
            // Java applet child HWND may be marked hidden. Query it without changing visibility.
            if(Native.IsWindow(w)) handles.Add(w);
            return true;
        },IntPtr.Zero);
        var prioritized=new List<IntPtr>(); var other=new List<IntPtr>();
        int hidden=0,javaCandidates=0;
        foreach(var w in handles){
            if(!Native.IsWindowVisible(w))hidden++;
            if(Native.JavaFrame(w)||Native.JavaProcess(w)){prioritized.Add(w);javaCandidates++;}
            else other.Add(w);
        }
        prioritized.AddRange(other);
        report.AppendLine("Seçilen pencere ve alt pencereler: "+handles.Count+" | gizli: "+hidden+" | Java adayı: "+javaCandidates);
        report.AppendLine("Java işlemleri (yalnızca işlem sayısı):");
        foreach(string p in new string[]{"java","javaw","jp2launcher","javaws"}) {
            try { var ps=Process.GetProcessesByName(p); report.AppendLine(p+": "+ps.Length); foreach(var a in ps)a.Dispose(); } catch {}
        }
        report.AppendLine("Alt pencere sınıfları (en fazla 25):");
        var displayed=new HashSet<string>();
        foreach(var h in prioritized) {
            string v=Privacy.Clean(Native.Class(h))+" / "+Privacy.Clean(Native.ProcessName(h));
            if(displayed.Add(v))report.AppendLine("  "+v);
            if(displayed.Count>=25)break;
        }
        var accepted=new List<IntPtr>();
        int attempts=0;
        watch.Start();
        foreach(var h in prioritized) {
            if(Limit())break;
            if(!Native.IsWindow(h))continue;
            bool covered=false;
            foreach(var a in accepted) if(Native.IsChild(a,h)) { covered=true;break; }
            if(covered)continue;
            // isJavaWindow is optimized for top-level windows. It is not a prerequisite
            // for asking the bridge for an embedded HWND's accessible context.
            attempts++;
            int vm; long context;
            int result=bridge.root(h,out vm,out context);
            if(result==0 || context==0) {
                if(Native.JavaFrame(h) && bridge.isJava(h)!=0){javaWindows++;errors++;}
                continue;
            }
            javaWindows++;
            roots++;
            report.AppendLine("\r\nJava bileşeni "+roots+" ("+Privacy.Clean(Native.Class(h))+")");
            int before=readable;
            try { Walk(vm,context,0,""+roots); }
            finally { bridge.release(vm,context); }
            if(readable>before)accepted.Add(h);
        }
        var summary=new StringBuilder();
        summary.AppendLine("SONUÇ");
        if(roots==0) summary.AppendLine("Java erişilebilirlik ağacı bulunamadı. 'Köprü testi' düğmesiyle Java'nın bağımsız örnek ekranda çalışıp çalışmadığını kontrol edin.");
        else if(readable==0) summary.AppendLine("Java bağlantısı var; okunabilir ad/değer bulunamadı. Grafik alanı özel çizim olabilir.");
        else summary.AppendLine("Java verileri okunabildi. Aşağıdaki satırlarda gerçek ekipman adı ve durumunun bulunup bulunmadığını kontrol edin.");
        summary.AppendLine("Java kökü: "+roots+" | Java adayı: "+javaCandidates+" | doğrudan sorgu: "+attempts+" | Java penceresi: "+javaWindows+" | düğüm: "+nodes+" | veri satırı: "+readable+" | hata: "+errors);
        if(truncated)summary.AppendLine("Sınır nedeniyle tarama kısmi. Eksik veri normal/alarm yok anlamına gelmez.");
        summary.AppendLine("Bu yalnızca testtir; alarm izlemesi yapılmamıştır. Raporu paylaşmadan önce özel bilgileri kontrol edin.");
        summary.AppendLine();summary.Append(report);
        return summary.ToString();
    }
    void Walk(int vm,long context,int depth,string path) {
        if(Limit())return;
        if(depth>20){truncated=true;return;}
        nodes++;
        Bridge.Info i;
        if(bridge.read(vm,context,out i)==0){errors++;return;}
        string role=(i.roleEn??i.role??"").ToLowerInvariant(),states=(i.statesEn??"").ToLowerInvariant();
        bool skip=Privacy.Sensitive(role+" "+i.name+" "+i.desc)||role.Contains("password")||Regex.IsMatch(states,@"\beditable\b")||role=="text field"||role=="password text"||role=="password"||role=="combo box";
        if(skip)return;
        string n=Privacy.Clean(i.name),d=Privacy.Clean(i.desc),v="";
        bool label=role=="label"||role=="static text"||role=="paragraph"||role=="text";
        if(label && i.text!=0 && bridge.textDetails!=null && bridge.textRange!=null) {
            Bridge.TextInfo t;
            if(bridge.textDetails(vm,context,out t,i.x,i.y)!=0 && t.count>0) {
                var b=new StringBuilder(257); int count=Math.Min(t.count,255);
                if(bridge.textRange(vm,context,0,count-1,b,(short)b.Capacity)!=0)
                    v=Privacy.Clean(b.ToString());
            }
        }
        if((i.interfaces&1)!=0 && bridge.value!=null && !role.Contains("field")&&!role.Contains("text")&&role!="button") {
            var b=new StringBuilder(257);
            if(bridge.value(vm,context,b,(short)b.Capacity)!=0) {
                string value=Privacy.Clean(b.ToString());
                if(value.Length!=0)v=(v.Length==0?value:v+" / "+value);
            }
        }
        if(Privacy.Sensitive(n+" "+d+" "+v)) return;
        if(n.Length>0||d.Length>0||v.Length>0) {
            readable++;
            report.AppendLine(path+" ["+Privacy.Clean(role)+"] x="+i.x+" y="+i.y+" | Ad: "+n+" | Açıklama: "+d+" | Değer: "+v);
        } else if(depth<3) report.AppendLine(path+" ["+Privacy.Clean(role)+"] çocuk: "+i.count);
        int children=Math.Min(Math.Max(i.count,0),450);
        if(i.count>children)truncated=true;
        for(int k=0;k<children&&!Limit();k++){
            long c=bridge.child(vm,context,k);
            if(c==0){errors++;continue;}
            try { Walk(vm,c,depth+1,path+"."+k); }
            finally { bridge.release(vm,c); }
        }
    }
}
sealed class Choice {
    internal IntPtr Window; internal string Name;
    public override string ToString(){return Name;}
}
sealed class MainForm:Form {
    readonly ComboBox choices=new ComboBox();
    readonly TextBox output=new TextBox();
    readonly Button refresh=new Button(),scan=new Button(),save=new Button(),probe=new Button();
    readonly Label status=new Label();
    readonly Timer poll=new Timer();
    Process worker; string temp; DateTime started;
    internal MainForm(){
        Text="Otomasyon Alarm • Java Okuma Testi 0.2"; MinimumSize=new Size(720,480); Size=new Size(980,680);
        StartPosition=FormStartPosition.CenterScreen; Font=new Font("Segoe UI",10);
        var top=new Panel{Dock=DockStyle.Top,Width=ClientSize.Width,Height=140,Padding=new Padding(16),BackColor=Color.FromArgb(233,240,248)};
        var heading=new Label{Text="Java veri okuma testi",Font=new Font("Segoe UI",18,FontStyle.Bold),AutoSize=true,Location=new Point(16,12)};
        var help=new Label{Text="Otomasyon şeması açıkken ilgili Explorer / Edge penceresini seçin.",AutoSize=true,Location=new Point(18,49)};
        choices.DropDownStyle=ComboBoxStyle.DropDownList;choices.SetBounds(18,82,ClientSize.Width-310,30);choices.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
        refresh.Text="Yenile";refresh.SetBounds(ClientSize.Width-282,80,105,33);refresh.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        scan.Text="Java verisini oku";scan.SetBounds(ClientSize.Width-165,80,145,33);scan.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        top.Controls.AddRange(new Control[]{heading,help,choices,refresh,scan});
        var bottom=new Panel{Dock=DockStyle.Bottom,Width=ClientSize.Width,Height=58,Padding=new Padding(12)};
        save.Text="Raporu kaydet";save.SetBounds(12,10,150,36);save.Enabled=false;
        probe.Text="Köprü testi";probe.SetBounds(172,10,135,36);
        status.Text="Hazır";status.SetBounds(320,18,ClientSize.Width-336,25);status.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
        bottom.Controls.AddRange(new Control[]{save,probe,status});
        output.Multiline=true;output.ReadOnly=true;output.ScrollBars=ScrollBars.Both;output.WordWrap=false;output.Font=new Font("Consolas",10);output.Dock=DockStyle.Fill;
        output.Text="Sadece seçilen pencere okunur. Herhangi bir otomasyon komutu gönderilmez.\r\nAlarm sistemi bu testte aktif değildir.";
        Controls.Add(output);Controls.Add(bottom);Controls.Add(top);
        refresh.Click+=delegate{RefreshChoices();}; scan.Click+=delegate{StartScan(false);}; probe.Click+=delegate{StartScan(true);}; save.Click+=delegate{Save();};
        poll.Interval=250;poll.Tick+=delegate{Poll();}; Shown+=delegate{RefreshChoices();}; FormClosing+=delegate{StopWorker();};
    }
    void RefreshChoices(){
        choices.Items.Clear();
        int preferred=-1;
        Native.EnumWindows(delegate(IntPtr w,IntPtr ignored){
            if(w==Handle||!Native.Candidate(w))return true;
            bool javaFrame=Native.JavaFrame(w);
            if(!Native.IsWindowVisible(w)&&!javaFrame)return true;
            var t=Native.Title(w); if(Privacy.Sensitive(t))return true;
            if(String.IsNullOrWhiteSpace(t)){if(!javaFrame)return true;t="Ayrı Java bileşeni: "+Native.Class(w);}
            int index=choices.Items.Add(new Choice{Window=w,Name=Privacy.Clean(t)+" ["+Native.ProcessName(w)+"]"});
            if(preferred<0&&Regex.IsMatch(t,@"(?i)trend|963|schematic|otomasyon"))preferred=index;
            return true;
        },IntPtr.Zero);
        if(choices.Items.Count>0)choices.SelectedIndex=preferred>=0?preferred:0;
        scan.Enabled=choices.Items.Count>0;
        status.Text=choices.Items.Count>0?"Pencereyi seçip Java verisini okuyun.":"Uygun pencere bulunamadı. Otomasyonu açın ve Yenile'ye basın.";
    }
    void StartScan(bool testBridge){
        var choice=choices.SelectedItem as Choice;
        if(!testBridge&&(choice==null||!Native.IsWindow(choice.Window))){RefreshChoices();return;}
        if(!testBridge&&MessageBox.Show(this,"Seçilen pencerede giriş ekranı değil açık otomasyon şeması bulunduğundan emin olun.\r\nTek seferlik salt okunur tarama başlatılsın mı?","Java testi",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
        try{
            temp=Path.Combine(Path.GetTempPath(),"OtomasyonJavaTest-"+Guid.NewGuid().ToString("N")+".txt");
            var start=new ProcessStartInfo(Application.ExecutablePath,"--worker "+(testBridge?"probe":choice.Window.ToInt64().ToString(CultureInfo.InvariantCulture))+" \""+temp+"\"");
            start.UseShellExecute=false;start.CreateNoWindow=true;
            worker=Process.Start(start);started=DateTime.UtcNow;poll.Start();
            choices.Enabled=refresh.Enabled=scan.Enabled=save.Enabled=probe.Enabled=false;
            status.Text="Java bağlantısı deneniyor…";output.Text="Tarama sürüyor. Birkaç saniye bekleyin.";
        }catch(Exception ex){StopWorker();output.Text="Test başlatılamadı: "+ex.Message;status.Text="Hata";choices.Enabled=refresh.Enabled=probe.Enabled=true;scan.Enabled=choices.Items.Count>0;}
    }
    void Poll(){
        if(worker==null)return;
        bool expired=(DateTime.UtcNow-started).TotalSeconds>35;
        if(!worker.HasExited&&!expired)return;
        if(expired&&!worker.HasExited)try{worker.Kill();}catch{}
        try{output.Text=File.Exists(temp)?File.ReadAllText(temp,Encoding.UTF8):"Java köprüsü yanıt vermedi veya test tamamlanamadı.\r\nBu sonuç alarm yok anlamına gelmez.\r\nOtomasyon penceresinde herhangi bir değişiklik yapılmadı.";}
        catch(Exception ex){output.Text="Rapor okunamadı: "+ex.Message;}
        StopWorker(); choices.Enabled=refresh.Enabled=save.Enabled=probe.Enabled=true;scan.Enabled=choices.Items.Count>0;
        status.Text=expired?"Zaman aşımı. Yalnızca test işlemi sonlandırıldı.":"Test tamamlandı. Sonuçları kontrol edin.";
    }
    void StopWorker(){
        poll.Stop();
        if(worker!=null){try{if(!worker.HasExited)worker.Kill();}catch{}worker.Dispose();worker=null;}
        if(temp!=null){try{File.Delete(temp);File.Delete(temp+".jar");}catch{}temp=null;}
    }
    void Save(){
        using(var d=new SaveFileDialog{FileName="JavaTest-Raporu.txt",Filter="Metin dosyası (*.txt)|*.txt"}){
            if(d.ShowDialog(this)==DialogResult.OK)try{File.WriteAllText(d.FileName,output.Text,new UTF8Encoding(true));status.Text="Rapor kaydedildi.";}catch(Exception ex){MessageBox.Show(this,ex.Message);}
        }
    }
}
static class Program {
    [STAThread] static void Main(string[] args){
        if(args.Length==1&&args[0]=="--self-test"){
            bool ok=IntPtr.Size==4&&Marshal.SizeOf(typeof(Bridge.Info))==6188
                &&Privacy.Clean("SID=123456")=="[gizlendi]"&&Privacy.Sensitive("password text")
                &&Privacy.Clean("Ham su deposu %97,1")=="Ham su deposu %97,1";
            Environment.ExitCode=ok?0:1;return;
        }
        if(args.Length==3&&args[0]=="--worker"){
            Process sample=null; string jar=args[2]+".jar";
            try {
                bool probe=args[1]=="probe";
                var bridge=new Bridge();
                if(probe){
                    string java=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),@"Java\jre1.8.0_451\bin\javaw.exe");
                    if(!File.Exists(java))throw new InvalidOperationException("Örnek test için Java 8u451 x86 javaw.exe bulunamadı.");
                    using(var resource=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("BridgeProbe.jar")){
                        if(resource==null)throw new InvalidOperationException("Örnek Java testi bu derlemede gömülü değil.");
                        using(var file=File.Create(jar))resource.CopyTo(file);
                    }
                    sample=Process.Start(new ProcessStartInfo(java,"-jar \""+jar+"\""){UseShellExecute=false,CreateNoWindow=true});
                }
                var ctx=new ApplicationContext();
                var t=new Timer{Interval=probe?5500:3000};
                var time=Stopwatch.StartNew();
                t.Tick+=delegate{
                    IntPtr hwnd=IntPtr.Zero;
                    if(probe){
                        Native.EnumWindows(delegate(IntPtr w,IntPtr ignored){
                            if(Native.ProcessId(w)==(uint)sample.Id&&Native.Title(w)=="JAB Bridge Probe"){
                                hwnd=w;return false;
                            }return true;
                        },IntPtr.Zero);
                        if(hwnd==IntPtr.Zero&&time.ElapsedMilliseconds<13000&&!sample.HasExited){t.Interval=1000;return;}
                    }else hwnd=new IntPtr(Int64.Parse(args[1],CultureInfo.InvariantCulture));
                    t.Stop();
                    try {
                        if(probe&&hwnd==IntPtr.Zero)throw new InvalidOperationException("Örnek Java penceresi açılmadı. Kurulu Java'nın çalışması ayrıca kontrol edilmeli.");
                        string result=new Scanner(bridge).Scan(hwnd);
                        if(probe){
                            string flag=result.Contains("Ad: JAB_PROBE_OK")||result.Contains("Değer: JAB_PROBE_OK")?
                                "KÖPRÜ TESTİ BAŞARILI: Java örnek etiketi okundu. Trend applet'inde veri yoksa sorun applet erişilebilirliği veya entegrasyonudur.":
                                "KÖPRÜ TESTİ BAŞARISIZ: Java örnek etiketi okunamadı. Önce gerçek Java sürecinin yeniden başlatılması ve JAB ayarı kontrol edilmeli.";
                            result="BAĞIMSIZ ÖRNEK TESTİ (canlı otomasyon verisi değildir)\r\n"+flag+"\r\n\r\n"+result;
                        }
                        File.WriteAllText(args[2],result,new UTF8Encoding(true));
                    }
                    catch(Exception ex){try{File.WriteAllText(args[2],"Java okuma hatası: "+ex.Message,Encoding.UTF8);}catch{}}
                    finally{ctx.ExitThread();}
                };
                t.Start();Application.Run(ctx);t.Dispose();
            }catch(Exception ex){try{File.WriteAllText(args[2],"Java bağlantı hatası: "+ex.Message,Encoding.UTF8);}catch{}}
            finally{
                if(sample!=null){try{if(!sample.HasExited)sample.Kill();sample.WaitForExit(2000);}catch{}sample.Dispose();}
                try{File.Delete(jar);}catch{}
            }
            return;
        }
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new MainForm());
    }
}
