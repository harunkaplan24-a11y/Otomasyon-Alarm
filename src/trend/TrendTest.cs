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
[assembly:System.Reflection.AssemblyVersion("0.1.0.0")]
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
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder s,int n);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("oleacc.dll")] public static extern int AccessibleObjectFromWindow(IntPtr w,uint objid,ref Guid iid,[MarshalAs(UnmanagedType.Interface)] out IAccessible obj);
    [DllImport("oleacc.dll")] public static extern int AccessibleChildren(IAccessible parent,int start,int count,[Out,MarshalAs(UnmanagedType.LPArray,ArraySubType=UnmanagedType.Struct,SizeParamIndex=2)] object[] children,out int obtained);
    public static string Title(IntPtr h){var s=new StringBuilder(500);GetWindowText(h,s,s.Capacity);return s.ToString();}
    public static string Class(IntPtr h){var s=new StringBuilder(180);GetClassName(h,s,s.Capacity);return s.ToString();}
    public static string Proc(IntPtr h){try {uint p;GetWindowThreadProcessId(h,out p);using(var proc=Process.GetProcessById((int)p))return proc.ProcessName;}catch{return "";}}
    public static bool Trend(IntPtr h){return Regex.IsMatch(Title(h)+" "+Proc(h),@"(?i)alarm and event processing|trend\s*963|963\s*supervisor|\b963\b|\btrend\b|alarmhistory|trend963|963server");}
}
sealed class Choice {
    public IntPtr H;public string Title;
    public override string ToString(){return Title;}
}
sealed class Scanner {
    readonly StringBuilder body=new StringBuilder();readonly Stopwatch clock=Stopwatch.StartNew();
    int uiNodes,msNodes,rows,occurred,cleared,errors;bool limit;readonly HashSet<string> events=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    bool Stop(){if(clock.ElapsedMilliseconds>20000||uiNodes+msNodes>=1200||body.Length>150000){limit=true;return true;}return false;}
    void Line(string text){
        if(String.IsNullOrWhiteSpace(text)||body.Length>150000)return;
        text=Safe.Clean(text);
        if(Safe.Sensitive(text))return;
        body.AppendLine(text);
        string kind=Safe.EventKind(text);
        if(kind!="OTHER"&&events.Add(text)){if(kind=="OCCURRED")occurred++;else cleared++;}
    }
    public string Run(IntPtr selected){
        if(!Native.IsWindow(selected))return "Seçilen pencere artık açık değil. Yenileyip tekrar seçin.";
        body.AppendLine("Windows UI Automation verileri");
        try {var root=AutomationElement.FromHandle(selected);if(root!=null)WalkUia(root,0,"1");}catch(Exception ex){errors++;Line("UIA erişim hatası: "+ex.GetType().Name);}
        if(!Stop()){
            body.AppendLine();body.AppendLine("Microsoft Active Accessibility (MSAA) verileri");
            var handles=new List<IntPtr>{selected};
            Native.EnumChildWindows(selected,delegate(IntPtr w,IntPtr p){
                if(handles.Count>=35)return false;
                string c=Native.Class(w);
                if(Regex.IsMatch(c,@"(?i)list|grid|table|report|tree|dataview|datawindow|client"))handles.Add(w);
                return true;
            },IntPtr.Zero);
            foreach(IntPtr h in handles){
                if(Stop())break;
                try{
                    Guid iid=new Guid("618736E0-3C3D-11CF-810C-00AA00389B71");
                    IAccessible a;if(Native.AccessibleObjectFromWindow(h,0xFFFFFFFC,ref iid,out a)<0||a==null)continue;
                    body.AppendLine("Windows bileşeni: "+Safe.Clean(Native.Class(h)));
                    WalkMs(a,0,0,"M");
                }catch{errors++;}
            }
        }
        var title=new StringBuilder();title.AppendLine("TREND 963 — MERKEZİ ALARM LİSTESİ OKUMA TESTİ");
        title.AppendLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        title.AppendLine("Windows düğümleri: "+uiNodes+" | MSAA düğümleri: "+msNodes+" | Grid satırları: "+rows+" | hata: "+errors);
        title.AppendLine("Metinde OCCURRED: "+occurred+" | CLEARED: "+cleared+" (test satırlarında görülen ifadeler, canlı alarm toplamı değildir)");
        if(occurred>0||cleared>0)title.AppendLine("SONUÇ: Alarm durumu metinleri bulunabildi. Ekipman adı, açıklama, kontrolör ve zaman bilgisinin aynı satıra ait olup olmadığı kontrol edilmeli.");
        else title.AppendLine("SONUÇ: OCCURRED/CLEARED metinleri bulunamadı. Açık alarm listesinin verilerinin Windows erişilebilirlik arayüzünden sunulup sunulmadığı kesinleşmedi.");
        if(limit)title.AppendLine("Tarama sınırlandırıldı. Bu sonuç tüm kayıtları okuduğumuz anlamına gelmez.");
        title.AppendLine("Salt okunur test. Alarm onaylama/müdahale/ekran değiştirme yok. Alarm özelliği etkin değil. Paylaşmadan önce raporu kontrol edin.");
        title.AppendLine();title.Append(body);
        return title.ToString();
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
            var walker=TreeWalker.ControlViewWalker;AutomationElement c=walker.GetFirstChild(e);int i=0;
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
        if(!Safe.Sensitive(n+" "+v)&&(!String.IsNullOrWhiteSpace(n)||!String.IsNullOrWhiteSpace(v)))Line(path+" [rol "+role+"] "+n+(v==n?"":" | "+v));
        if(!(child is int)||(int)child!=0)return;
        int count=0;try{count=a.accChildCount;}catch{return;}
        count=Math.Min(count,250);if(count<=0)return;
        var arr=new object[count];
        try{
            int obtained;int hr=Native.AccessibleChildren(a,0,count,arr,out obtained);if(hr<0)return;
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
    readonly Button refresh=new Button{Text="Yenile"},read=new Button{Text="Alarm listesini oku"},save=new Button{Text="Raporu kaydet"};
    readonly TextBox report=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=false,Font=new Font("Consolas",10)};
    readonly Label status=new Label{AutoSize=true};
    readonly Timer timer=new Timer{Interval=250};Process worker;string temp;DateTime started;
    public MainForm(){
        Text="Trend 963 Merkezi Alarm Listesi Testi";StartPosition=FormStartPosition.CenterScreen;Size=new Size(1010,680);MinimumSize=new Size(700,450);Font=new Font("Segoe UI",10);
        var head=new Panel{Dock=DockStyle.Top,Height=155,Width=ClientSize.Width,BackColor=Color.FromArgb(231,240,249)};
        head.Controls.Add(new Label{Text="Merkezi alarm listesi • salt okunur test",Font=new Font("Segoe UI",18,FontStyle.Bold),AutoSize=true,Location=new Point(16,10)});
        head.Controls.Add(new Label{Text="Trend 963 içinde Incoming Alarms sekmesini aç; aşağıdan native pencereyi seç.",AutoSize=true,Location=new Point(18,52)});
        choices.SetBounds(18,82,ClientSize.Width-355,30);choices.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
        refresh.SetBounds(ClientSize.Width-325,80,100,34);refresh.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        read.SetBounds(ClientSize.Width-215,80,180,34);read.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        all.Location=new Point(18,123);head.Controls.AddRange(new Control[]{choices,refresh,read,all});
        var bottom=new Panel{Dock=DockStyle.Bottom,Height=57,Width=ClientSize.Width};save.SetBounds(12,10,150,35);save.Enabled=false;
        status.Location=new Point(174,16);bottom.Controls.AddRange(new Control[]{save,status});
        report.Text="Alarm and Event Processing penceresini seçin. Test yalnızca erişilebilir listeyi okumayı dener.\r\nHerhangi bir komut göndermez, alarm onaylamaz ve tıklama yapmaz.";
        Controls.Add(report);Controls.Add(bottom);Controls.Add(head);
        refresh.Click+=delegate{RefreshList();};all.CheckedChanged+=delegate{RefreshList();};
        read.Click+=delegate{Start();};save.Click+=delegate{Save();};timer.Tick+=delegate{Poll();};Shown+=delegate{RefreshList();};FormClosing+=delegate{Stop();};
    }
    void RefreshList(){
        choices.Items.Clear();int preferred=-1;
        Native.EnumWindows(delegate(IntPtr h,IntPtr ignored){
            if(h==Handle||!Native.IsWindowVisible(h))return true;
            string t=Native.Title(h);if(String.IsNullOrWhiteSpace(t)||Safe.Sensitive(t)||(!all.Checked&&!Native.Trend(h)))return true;
            int ix=choices.Items.Add(new Choice{H=h,Title=Safe.Clean(t)+" ["+Safe.Clean(Native.Proc(h))+"]"});
            if(preferred<0&&Native.Trend(h))preferred=ix;return true;
        },IntPtr.Zero);
        if(choices.Items.Count>0)choices.SelectedIndex=preferred>=0?preferred:0;
        read.Enabled=choices.Items.Count>0;
        status.Text=choices.Items.Count==0?"Trend 963 penceresi bulunamadı. Tüm pencereleri göster'i deneyin.":"Hazır.";
    }
    void Start(){
        var ch=choices.SelectedItem as Choice;if(ch==null||!Native.IsWindow(ch.H)){RefreshList();return;}
        if(MessageBox.Show(this,"Yalnızca Trend 963'ün açık alarm listesi seçili olmalı. Giriş/parola ekranında çalıştırmayın. Salt okunur testi başlatalım mı?","Test",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
        try{
            temp=Path.Combine(Path.GetTempPath(),"OA-TrendTest-"+Guid.NewGuid().ToString("N")+".txt");
            var pi=new ProcessStartInfo(Application.ExecutablePath,"--worker "+ch.H.ToInt64().ToString(CultureInfo.InvariantCulture)+" \""+temp+"\""){UseShellExecute=false,CreateNoWindow=true};
            worker=Process.Start(pi);started=DateTime.UtcNow;timer.Start();choices.Enabled=refresh.Enabled=read.Enabled=all.Enabled=save.Enabled=false;
            status.Text="Alarm listesi okunuyor…";report.Text="Windows erişilebilirliği test ediliyor. En fazla 35 saniye.";
        }catch(Exception ex){Stop();report.Text="Başlatılamadı: "+ex.Message;all.Enabled=refresh.Enabled=choices.Enabled=true;read.Enabled=choices.Items.Count>0;}
    }
    void Poll(){
        if(worker==null)return;bool timeout=(DateTime.UtcNow-started).TotalSeconds>35;
        if(!worker.HasExited&&!timeout)return;
        try{report.Text=File.Exists(temp)?File.ReadAllText(temp,Encoding.UTF8):"Okuma tamamlanamadı. Seçili pencere erişilebilirlik yanıtı vermedi. Bu sonuç alarm yok anlamına gelmez."; }
        catch(Exception ex){report.Text="Rapor okunamadı: "+ex.Message;}
        Stop();all.Enabled=refresh.Enabled=choices.Enabled=save.Enabled=true;read.Enabled=choices.Items.Count>0;status.Text=timeout?"Zaman aşımı; sadece test işlemi kapatıldı.":"Test tamamlandı.";
    }
    void Stop(){timer.Stop();if(worker!=null){try{if(!worker.HasExited)worker.Kill();}catch{}worker.Dispose();worker=null;}if(temp!=null){try{File.Delete(temp);}catch{}temp=null;}}
    void Save(){using(var d=new SaveFileDialog{FileName="Trend963-Test-Raporu.txt",Filter="Metin dosyası (*.txt)|*.txt"})if(d.ShowDialog(this)==DialogResult.OK){try{File.WriteAllText(d.FileName,report.Text,new UTF8Encoding(true));status.Text="Rapor kaydedildi.";}catch(Exception ex){MessageBox.Show(this,ex.Message);}}}
}
static class Program {
    [STAThread] static int Main(string[] args){
        if(args.Length==1&&args[0]=="--self-test")return Safe.EventKind("LOW VALUE CLEARED")=="CLEARED"&&Safe.EventKind("DIGIN ON OCCURRED")=="OCCURRED"&&Safe.EventKind("Automatic data recording OK")=="OTHER"&&Safe.Clean("SID=abc")=="[gizlendi]"?0:1;
        if(args.Length==3&&args[0]=="--worker"){
            try{long w=Int64.Parse(args[1],CultureInfo.InvariantCulture);File.WriteAllText(args[2],new Scanner().Run(new IntPtr(w)),new UTF8Encoding(true));return 0;}
            catch(Exception e){try{File.WriteAllText(args[2],"Test hatası: "+e.GetType().Name+" — "+Safe.Clean(e.Message),Encoding.UTF8);}catch{}return 1;}
        }
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new MainForm());return 0;
    }
}
}
