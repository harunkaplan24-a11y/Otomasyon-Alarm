using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly:System.Reflection.AssemblyTitle("Otomasyon Alarm - Trend 963 Merkezi İzleme")]
[assembly:System.Reflection.AssemblyVersion("0.5.5.0")]
namespace TrendAlarm {
sealed class MainForm:Form {
    static readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OtomasyonAlarm","Trend963");
    readonly string stateFile=Path.Combine(folder,"memory.json");
    Memory mem;
    readonly ComboBox window=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill};
    readonly Button start=new Button{Text="İzlemeyi başlat",AutoSize=true},stop=new Button{Text="Durdur",AutoSize=true},refresh=new Button{Text="Pencereyi yenile",AutoSize=true},soundTest=new Button{Text="Sesi dene",AutoSize=true},soundPick=new Button{Text="Ses seç (WAV/MP3)",AutoSize=true},soundDefault=new Button{Text="Varsayılan ses",AutoSize=true},openFolder=new Button{Text="Hafıza klasörü",AutoSize=true},filterSettings=new Button{Text="Önem filtreleri",AutoSize=true};
    readonly CheckBox daily=new CheckBox{Text="Aynı gün tekrarını sustur",AutoSize=true},showAll=new CheckBox{Text="Tüm kayıtları göster",AutoSize=true};
    readonly Label health=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Font=new Font("Segoe UI",13,FontStyle.Bold),ForeColor=Color.SlateGray,Text="İzleme başlatılmadı."};
    readonly Label summary=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
    readonly Label note=new Label{Dock=DockStyle.Fill,AutoEllipsis=true,Text="Pilot • Önce gerçek Incoming Alarms listesine bağlanır; aynı liste gizlenirse okumayı sürdürür • %92 depo takibi ayrı."};
    readonly ToolTip soundTip=new ToolTip();
    readonly Label audioStatus=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,ForeColor=Color.DimGray,Text="Ses: Windows varsayılanı"};
    readonly DataGridView log=Grid(),active=Grid();
    readonly NotifyIcon tray=new NotifyIcon{Icon=SystemIcons.Application,Text="Otomasyon Alarm - Trend 963",Visible=true};
    readonly System.Windows.Forms.Timer tick=new System.Windows.Forms.Timer{Interval=350};
    Process worker;string reportPath;DateTime workerStart,next=DateTime.MaxValue,lastGood=DateTime.MinValue,lastChanged=DateTime.MinValue;
    IntPtr target=IntPtr.Zero,cachedList=IntPtr.Zero,cachedParent=IntPtr.Zero,cachedHeader=IntPtr.Zero;uint sourcePid;bool monitoring,initializing,exit,hadFailure,staleSound;int fails;
    readonly EventWaitHandle activateEvent;
    long scans,successfulReads;
    bool lastSourceHidden,hiddenFresh;
    DateTime hiddenSince=DateTime.MinValue;
    readonly AlarmAudio audio=new AlarmAudio();
    AlertPopup popup;
    sealed class WindowChoice{public IntPtr H;public override string ToString(){return "Trend 963 [s2] • "+NativeReader.Title(H);}}
    static DataGridView Grid(){
        var g=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,ReadOnly=true,RowHeadersVisible=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,BackgroundColor=Color.White,BorderStyle=BorderStyle.None};
        foreach(var label in new[]{"Saat","Ekipman","Açıklama","Kontrolör","Tür","Durum"})g.Columns.Add(label,label);
        g.Columns[0].FillWeight=100;g.Columns[1].FillWeight=130;g.Columns[2].FillWeight=220;g.Columns[3].FillWeight=105;g.Columns[4].FillWeight=85;g.Columns[5].FillWeight=130;
        return g;
    }
    public MainForm(EventWaitHandle activation){
        activateEvent=activation;ShowInTaskbar=true;
        Text="Otomasyon Alarm • Trend 963 (Pilot 0.5.5)";Size=new Size(1280,740);MinimumSize=new Size(850,540);StartPosition=FormStartPosition.CenterScreen;Font=new Font("Segoe UI",10);
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(12),ColumnCount=1,RowCount=8};
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,42));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,40));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,40));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,38));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,28));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,29));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,26));
        var top=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=4,Padding=new Padding(0,3,0,3)};
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));for(int i=0;i<3;i++)top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.Controls.Add(window,0,0);top.Controls.Add(refresh,1,0);top.Controls.Add(start,2,0);top.Controls.Add(stop,3,0);
        var settings=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=true};
        settings.Controls.AddRange(new Control[]{soundTest,soundPick,soundDefault,openFolder,filterSettings,daily,showAll});
        var tabs=new TabControl{Dock=DockStyle.Fill};var t1=new TabPage("Alarm geçmişi");var t2=new TabPage("Bilinen devam eden alarmlar");
        t1.Controls.Add(log);t2.Controls.Add(active);tabs.TabPages.AddRange(new[]{t1,t2});
        var title=new Label{Text="Merkezi alarm izleme",Font=new Font("Segoe UI",20,FontStyle.Bold),Dock=DockStyle.Fill};
        layout.Controls.Add(title,0,0);layout.Controls.Add(top,0,1);layout.Controls.Add(settings,0,2);layout.Controls.Add(health,0,3);layout.Controls.Add(summary,0,4);layout.Controls.Add(audioStatus,0,5);layout.Controls.Add(tabs,0,6);layout.Controls.Add(note,0,7);Controls.Add(layout);
        var menu=new ContextMenuStrip();menu.Items.Add("İzleme ekranını aç",null,delegate{ShowPanel();});menu.Items.Add("Gerçekten çıkış yap",null,delegate{exit=true;Close();});tray.ContextMenuStrip=menu;tray.DoubleClick+=delegate{ShowPanel();};tray.MouseClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)ShowPanel();};
        tray.BalloonTipClicked+=delegate{ShowPanel();};
        start.Click+=delegate{Begin();};stop.Click+=delegate{Halt("İzleme durduruldu.",false);};refresh.Click+=delegate{RefreshWindows();};soundTest.Click+=delegate{Play("Deneme",true);};
        soundPick.Click+=delegate{PickSound();};soundDefault.Click+=delegate{if(mem==null)return;mem.SoundPath="";mem.SoundName="";if(SaveSettings()){UpdateNote();Play("Deneme",true);}};openFolder.Click+=delegate{try{Directory.CreateDirectory(folder);Process.Start("explorer.exe",folder);}catch(Exception ex){MessageBox.Show(ex.Message);}};
        daily.CheckedChanged+=delegate{if(!initializing&&mem!=null){mem.DailyQuiet=daily.Checked;SaveSettings();}};showAll.CheckedChanged+=delegate{Render();};filterSettings.Click+=delegate{EditFilters();};
        tick.Tick+=delegate{if(activateEvent.WaitOne(0))ShowPanel();Poll();};FormClosing+=OnClose;
        Shown+=delegate{LoadMemory();RefreshWindows();tick.Start();};
        stop.Enabled=false;
    }
    void ShowPanel(){ShowInTaskbar=true;if(!Visible)Show();if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;BringToFront();Activate();}
    void OnClose(object sender,FormClosingEventArgs e){
        if(!exit&&e.CloseReason==CloseReason.UserClosing&&monitoring){e.Cancel=true;WindowState=FormWindowState.Minimized;return;}
        monitoring=false;tick.Stop();ClearWorker();tray.Visible=false;tray.Dispose();if(popup!=null&&!popup.IsDisposed)popup.Close();audio.Dispose();soundTip.Dispose();
    }
    void LoadMemory(){
        try{mem=Storage.Load(stateFile);initializing=true;daily.Checked=mem.DailyQuiet;initializing=false;UpdateNote();Render();}
        catch(Exception ex){mem=null;SetHealth("Hafıza okunamadı: "+ex.Message,Color.Firebrick);start.Enabled=false;MessageBox.Show("İzleme başlamadı. Hafıza otomatik silinmedi. "+ex.Message,"Hafıza hatası",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    }
    void RefreshWindows(){
        if(monitoring)return;
        window.Items.Clear();
        foreach(var h in NativeReader.Windows())window.Items.Add(new WindowChoice{H=h});
        if(window.Items.Count==1)window.SelectedIndex=0;
        if(window.Items.Count>1)SetHealth("Birden fazla Trend alarm penceresi var. Tek kaynağı seçin.",Color.DarkOrange);
        else if(window.Items.Count==0)SetHealth("İlk bağlantı: Trend Incoming Alarms ekranını açın, sonra Pencereyi yenile.",Color.DarkOrange);
        else SetHealth("Incoming Alarms seçildi. Okuyucu yönetici: "+(NativeReader.Elevated()?"evet":"hayır")+".",Color.SlateGray);
        start.Enabled=mem!=null&&window.Items.Count>0;stop.Enabled=false;
    }
    bool SaveSettings(){
        try{Storage.Save(stateFile,mem);return true;}
        catch(Exception ex){Halt("Hafıza yazılamadı — izleme durdu: "+ex.Message,true);mem=null;start.Enabled=false;return false;}
    }
    string SelectedSound(){
        if(mem==null||String.IsNullOrWhiteSpace(mem.SoundPath))return "Windows varsayılanı";
        return String.IsNullOrWhiteSpace(mem.SoundName)?Path.GetFileName(mem.SoundPath):mem.SoundName;
    }
    void SetAudioStatus(string message,bool error=false){
        audioStatus.Text=message;audioStatus.ForeColor=error?Color.Firebrick:Color.DimGray;soundTip.SetToolTip(audioStatus,message);
    }
    void UpdateNote(){
        if(mem==null)return;
        note.Text="Öncelikli ekipman profili aktif • İzleme kesilmesi dahil tüm uygulama uyarıları seçili sesi kullanır • %92 depo takibi ayrı";
        note.ForeColor=Color.DimGray;
        if(!String.IsNullOrWhiteSpace(mem.SoundPath)&&!File.Exists(mem.SoundPath))
            SetAudioStatus("Seçili ses: "+SelectedSound()+" — dosya bulunamadı; yeniden ses seçin.",true);
        else SetAudioStatus("Seçili ses: "+SelectedSound()+" — Sesi dene ile kontrol edin.");
    }
    void EditFilters(){
        if(mem==null)return;
        using(var f=new Form{Text="Önemli alarm filtreleri",Size=new Size(620,420),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,Font=Font,ShowInTaskbar=false}){
            var panel=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(18),AutoScroll=true};
            var info=new Label{AutoSize=false,Width=540,Height=90,Text="Öncelikli: klima santrali arıza/donma/alarm, elektrikli ısıtıcı alarm/timeout/arıza, ana tesis ve egzoz fanı alarmları. Filtre kirliliği ve IGK pompa kayıtları hariç. Aşağıdakiler ek (isteğe bağlı) gruplardır."};
            var values=new CheckBox{AutoSize=true,Text="Diğer yüksek / düşük değer alarmları",Checked=mem.IncludeValues};
            var comm=new CheckBox{AutoSize=true,Text="Diğer haberleşme arızaları",Checked=mem.IncludeCommunication};
            var other=new CheckBox{AutoSize=true,Text="Diğer ekipman OCCURRED / CLEARED olayları",Checked=mem.IncludeOther};
            var review=new CheckBox{AutoSize=true,Text="Tanımlanamayan kayıtlar (inceleme uyarısı)",Checked=mem.ReviewSound};
            var warning=new Label{AutoSize=false,Width=540,Height=72,ForeColor=Color.DarkOrange,Text="Gizlenen kayıtlar hafızada kalır; Tüm kayıtları göster ile incelenebilir. Bir kuralın kapatılması gerçek arızaları da gizleyebilir. Ana Trend alarm sistemi açık kalmalıdır."};
            var buttons=new FlowLayoutPanel{AutoSize=true};
            var ok=new Button{Text="Kaydet",DialogResult=DialogResult.OK,AutoSize=true};var cancel=new Button{Text="Vazgeç",DialogResult=DialogResult.Cancel,AutoSize=true};
            buttons.Controls.AddRange(new Control[]{ok,cancel});panel.Controls.AddRange(new Control[]{info,values,comm,other,review,warning,buttons});f.Controls.Add(panel);f.AcceptButton=ok;f.CancelButton=cancel;
            if(f.ShowDialog(this)==DialogResult.OK&&mem!=null){mem.IncludeValues=values.Checked;mem.IncludeCommunication=comm.Checked;mem.IncludeOther=other.Checked;mem.ReviewSound=review.Checked;if(SaveSettings())Render();}
        }
    }
    void PickSound(){
        if(mem==null)return;
        using(var d=new OpenFileDialog{Filter="Ses dosyaları (*.wav;*.mp3)|*.wav;*.mp3|WAV (*.wav)|*.wav|MP3 (*.mp3)|*.mp3",Title="Alarm sesini seç",CheckFileExists=true,Multiselect=false}){
            string windowsSounds=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Media");
            if(Directory.Exists(windowsSounds))d.InitialDirectory=windowsSounds;
            if(d.ShowDialog(this)==DialogResult.OK&&mem!=null){
                string copied=null;
                try{
                    string ext=AlarmAudio.Extension(d.FileName);
                    Directory.CreateDirectory(folder);
                    copied=Path.Combine(folder,"alarm-sound-"+Guid.NewGuid().ToString("N")+ext);
                    File.Copy(d.FileName,copied);
                    // Use the exact same native playback method used by actual alarms.
                    // If playback cannot start, do not persist the invalid choice or play a deceptive default tone.
                    string backend=audio.Play(copied);
                    mem.SoundPath=copied;mem.SoundName=Path.GetFileName(d.FileName);
                    if(SaveSettings()){
                        copied=null;UpdateNote();
                        SetAudioStatus("Seçildi: "+SelectedSound()+" — oynatma başlatıldı ("+backend+").");
                    }else audio.Stop();
                }catch(Exception ex){
                    audio.Stop();
                    SetAudioStatus("Ses seçimi başarısız: "+ex.Message+" — önceki kayıtlı seçim: "+SelectedSound(),true);
                }finally{if(copied!=null){try{File.Delete(copied);}catch{}}}
            }
        }
    }
    void Begin(){
        var c=window.SelectedItem as WindowChoice;if(c==null){MessageBox.Show("Trend 963 penceresini seçin.");return;}
        if(mem==null)return;
        target=c.H;sourcePid=NativeReader.WindowPid(target);if(sourcePid==0){RefreshWindows();return;}
        cachedList=cachedParent=cachedHeader=IntPtr.Zero;monitoring=true;fails=0;hadFailure=false;staleSound=false;lastSourceHidden=false;hiddenFresh=false;hiddenSince=DateTime.MinValue;scans=successfulReads=0;lastChanged=DateTime.Now;lastGood=DateTime.MinValue;next=DateTime.Now;
        start.Enabled=refresh.Enabled=window.Enabled=false;stop.Enabled=true;
        SetHealth("İlk tam liste okunuyor…",Color.DarkOrange);
    }
    void Halt(string why,bool critical){
        monitoring=false;ClearWorker();start.Enabled=mem!=null&&window.Items.Count>0;refresh.Enabled=window.Enabled=true;stop.Enabled=false;
        SetHealth(why,critical?Color.Firebrick:Color.SlateGray);if(critical){Play("İzleme");ShowNotice("İzleme durdu",why,ToolTipIcon.Error);}
    }
    void SetHealth(string value,Color color){health.Text=value;health.ForeColor=color;tray.Text="Otomasyon Alarm - "+(monitoring?"İzleme açık":"İzleme kapalı");}
    void StartWorker(){
        scans++;UpdateSummary();
        try{
            reportPath=Path.Combine(Path.GetTempPath(),"Trend963Alarm-"+Guid.NewGuid().ToString("N")+".json");
            string args="--read "+target.ToInt64().ToString(CultureInfo.InvariantCulture)+" "+cachedList.ToInt64().ToString(CultureInfo.InvariantCulture)+" "+cachedParent.ToInt64().ToString(CultureInfo.InvariantCulture)+" "+cachedHeader.ToInt64().ToString(CultureInfo.InvariantCulture)+" "+sourcePid.ToString(CultureInfo.InvariantCulture)+" \""+reportPath+"\"";
            var pi=new ProcessStartInfo(Application.ExecutablePath,args){UseShellExecute=false,CreateNoWindow=true};
            worker=Process.Start(pi);workerStart=DateTime.Now;
        }catch(Exception ex){ClearWorker();Failed(ex.Message);}
    }
    void Poll(){
        if(!monitoring)return;
        if(worker==null){if(DateTime.Now>=next)StartWorker();return;}
        if(!worker.HasExited&&(DateTime.Now-workerStart).TotalSeconds<16)return;
        Snapshot snapshot=null;string error="";
        if(worker.HasExited&&File.Exists(reportPath)){
            try{snapshot=Storage.Deserialize<Snapshot>(File.ReadAllText(reportPath));if(snapshot==null)error="Boş okuma sonucu.";}
            catch(Exception ex){error="Okuma yanıtı geçersiz: "+ex.Message;}
        }else error="Liste okumada zaman aşımı.";
        ClearWorker();
        if(snapshot==null||!String.IsNullOrEmpty(snapshot.Error)||snapshot.Rows==null||snapshot.Rows.Count!=snapshot.NativeCount||snapshot.ListHandle==0||snapshot.ParentHandle==0||snapshot.HeaderHandle==0||snapshot.SourcePid!=sourcePid){Failed(snapshot==null?error:(!String.IsNullOrEmpty(snapshot.Error)?snapshot.Error:"Eksik veya doğrulanamayan liste."));return;}
        try{
            bool rebound=cachedList.ToInt64()!=snapshot.ListHandle||cachedParent.ToInt64()!=snapshot.ParentHandle||cachedHeader.ToInt64()!=snapshot.HeaderHandle;
            cachedList=new IntPtr(snapshot.ListHandle);cachedParent=new IntPtr(snapshot.ParentHandle);cachedHeader=new IntPtr(snapshot.HeaderHandle);
            if(rebound){lastSourceHidden=false;hiddenFresh=false;}
            var now=DateTime.Now;var result=Rules.Apply(mem,snapshot.Rows,now);
            if((result.Baseline||result.Changed||result.NewCount>0)&&!SaveSettings())return;
            fails=0;hadFailure=false;lastGood=now;successfulReads++;
            if(snapshot.HiddenSource&&!lastSourceHidden){hiddenSince=now;hiddenFresh=false;staleSound=false;}
            else if(snapshot.HiddenSource&&lastSourceHidden&&result.Changed){hiddenFresh=true;hiddenSince=now;}
            lastSourceHidden=snapshot.HiddenSource;
            if(result.Changed){lastChanged=now;staleSound=false;}

            next=now.AddSeconds(5);
            if(result.Gap){Play("İzleme");ShowNotice("Kayıt aralığı kaçmış olabilir","Önceki listeyle ortak kayıt yok. Alarm geçmişini elle kontrol edin.",ToolTipIcon.Warning);}
            if(snapshot.HiddenSource&&(!hiddenFresh||(now-lastChanged).TotalSeconds>=60)){
                SetHealth("Gizli liste okunuyor • güncellik henüz doğrulanmadı • "+now.ToString("HH:mm:ss"),Color.DarkOrange);
                if((now-hiddenSince).TotalSeconds>=60&&!staleSound){staleSound=true;Play("İzleme");ShowNotice("Gizli liste güncelliği belirsiz","Gizli listede yeni kayıt doğrulanamadı. Bu yöntem canlı alarm takibi olarak kabul edilmemeli.",ToolTipIcon.Warning);}
            }
            else if(snapshot.HiddenSource&&hiddenFresh)SetHealth("Gizli liste • yeni kayıt doğrulandı • Son okuma "+now.ToString("HH:mm:ss"),Color.SeaGreen);
            else if(result.Baseline)SetHealth("İlk "+snapshot.NativeCount+" kayıt sessizce hafızaya alındı. Takip açık.",Color.SeaGreen);
            else if((now-lastChanged).TotalMinutes>=5){
                SetHealth("5 dk yeni liste kaydı yok — kaynak akışını kontrol edin.",Color.DarkOrange);
                if(!staleSound){staleSound=true;Play("İzleme");ShowNotice("Kaynak akışı kontrolü","5 dakikadır yeni kayıt görünmedi. Bu tek başına donma kanıtı değildir.",ToolTipIcon.Warning);}
            }else SetHealth("İzleme açık • "+snapshot.NativeCount+" satır • Son başarılı okuma "+now.ToString("HH:mm:ss"),Color.SeaGreen);
            if(result.Alerts.Count>0){
                bool alarm=result.Alerts.Any(a=>a.Category!="Haberleşme"&&a.Category!="İncelenecek olay");
                var first=alarm?result.Alerts.First(a=>a.Category!="Haberleşme"&&a.Category!="İncelenecek olay"):result.Alerts[0];
                Play("Alarm");ShowNotice(result.Alerts.Count+" yeni uyarı",first.Module+" — "+first.Description+(result.Alerts.Count>1?" ve diğerleri":""),alarm?ToolTipIcon.Error:ToolTipIcon.Warning);
            }
            if(result.Changed||result.Baseline||result.NewCount>0)Render();else UpdateSummary();
        }catch(Exception ex){Halt("İzleme işleme hatası: "+ex.Message,true);}
    }
    void Failed(string why){
        fails++;next=DateTime.Now.AddSeconds(5);UpdateSummary();SetHealth("Veri okunamadı ("+fails+") — "+why,Color.Firebrick);
        if(fails>=2&&!hadFailure){hadFailure=true;Play("İzleme");ShowNotice("İzleme kesildi","Trend alarm listesi okunamıyor. Mevcut alarm sistemi kontrol edilmeli.",ToolTipIcon.Warning);}
    }
    void ClearWorker(){
        if(worker!=null){try{if(!worker.HasExited){worker.Kill();worker.WaitForExit(1000);}}catch{}worker.Dispose();worker=null;}
        if(reportPath!=null){try{File.Delete(reportPath);}catch{}reportPath=null;}
    }
    void Play(string category,bool preview=false){
        // Test, equipment alarm and monitor-health notifications all share this playback route.
        try{
            if(mem!=null&&!String.IsNullOrWhiteSpace(mem.SoundPath)){
                string backend=audio.Play(mem.SoundPath);
                SetAudioStatus("Seçili ses: "+SelectedSound()+" — "+category+" oynatma başlatıldı ("+backend+"), "+DateTime.Now.ToString("HH:mm:ss"));
            }else{
                audio.Stop();
                SystemSounds.Hand.Play();
                SetAudioStatus("Seçili ses: Windows varsayılanı — "+category+" (özel dosya seçilmedi).");
            }
        }catch(Exception ex){
            audio.Stop();
            if(preview){
                // Never disguise an invalid preview by playing the default tone.
                SetAudioStatus("Seçili ses çalınamadı: "+ex.Message+" — "+SelectedSound(),true);
            }else{
                // Keep a fallback for real alarms, but expose it explicitly in the UI.
                SystemSounds.Hand.Play();
                SetAudioStatus("Seçili ses çalınamadı; güvenlik için Windows varsayılanı çalındı: "+ex.Message,true);
            }
        }
    }
    void ShowNotice(string title,string message,ToolTipIcon icon){
        // No Windows balloon/toast sound: the visible custom popup is paired only with Play().
        try{
            if(popup!=null&&!popup.IsDisposed)popup.Close();
            popup=new AlertPopup(title,message,icon==ToolTipIcon.Error);popup.Show();
        }catch{}
    }
    void UpdateSummary(){
        if(mem==null)return;
        summary.Text="Tarama: "+scans+" | Başarılı: "+successfulReads+" | Son okuma: "+(lastGood==DateTime.MinValue?"Bu oturumda yok":lastGood.ToString("HH:mm:ss"))+" | Son değişiklik: "+(mem.LastNew??"—")+" | Bilinen açık: "+mem.Incidents.Values.Count(x=>Rules.Visible(mem,x,showAll.Checked))+" | Gizli açık: "+mem.Incidents.Values.Count(x=>x.Active&&!Rules.Visible(mem,x,showAll.Checked));
    }
    void Render(){
        if(mem==null)return;
        UpdateSummary();
        log.SuspendLayout();active.SuspendLayout();
        try{
            log.Rows.Clear();foreach(var e in mem.Log.Where(x=>Rules.Visible(mem,x,showAll.Checked)).Take(500)){
                int index=log.Rows.Add(e.Time,e.Module,e.Description,e.Controller,e.Category,e.Result);
                if((e.Result??"").StartsWith("Yeni alarm")|| (e.Result??"").StartsWith("Uyarı ("))log.Rows[index].DefaultCellStyle.ForeColor=Color.Firebrick;
                if((e.Result??"").StartsWith("Düzeldi"))log.Rows[index].DefaultCellStyle.ForeColor=Color.SeaGreen;
            }
            active.Rows.Clear();foreach(var i in mem.Incidents.Values.Where(x=>Rules.Visible(mem,x,showAll.Checked)).OrderByDescending(x=>x.LastSeen)){
                active.Rows.Add(i.LastTime,i.Module,i.Description,i.Controller,i.Category,i.Category=="Haberleşme"?"Son görülen / kesin kapanış yok":"Son görülen açık");
            }
        }finally{log.ResumeLayout();active.ResumeLayout();}
    }
}
internal sealed class AlarmAudio:IDisposable {
    const uint SndAsync=0x0001,SndNoDefault=0x0002,SndFilename=0x00020000;
    const string Alias="otomasyonalarmaudio";
    bool mciOpen;
    [DllImport("winmm.dll",CharSet=CharSet.Unicode,EntryPoint="PlaySoundW",ExactSpelling=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    static extern bool PlaySoundNative(string file,IntPtr module,uint flags);
    [DllImport("winmm.dll",CharSet=CharSet.Unicode,EntryPoint="mciSendStringW",ExactSpelling=true)]
    static extern uint MciSend(string command,StringBuilder result,int length,IntPtr callback);
    [DllImport("winmm.dll",CharSet=CharSet.Unicode,EntryPoint="mciGetErrorStringW",ExactSpelling=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    static extern bool MciError(uint error,StringBuilder text,int length);
    internal static string Extension(string path){
        string ext=Path.GetExtension(path).ToLowerInvariant();
        if(ext!=".wav"&&ext!=".mp3")throw new NotSupportedException("Yalnız WAV ve MP3 ses dosyaları desteklenir.");
        return ext;
    }
    static string QuotePath(string path){
        string full=Path.GetFullPath(path);
        if(full.IndexOf('"')>=0||full.IndexOf('\r')>=0||full.IndexOf('\n')>=0)throw new IOException("Geçersiz ses dosyası yolu.");
        return "\""+full+"\"";
    }
    static void CheckedMci(string command){
        uint error=MciSend(command,null,0,IntPtr.Zero);
        if(error!=0){
            var b=new StringBuilder(256);
            MciError(error,b,b.Capacity);
            throw new InvalidOperationException("Windows ses oynatıcısı: "+error+" "+b.ToString());
        }
    }
    public string Play(string path){
        Stop();
        if(!File.Exists(path))throw new FileNotFoundException("Ses dosyası bulunamadı.",path);
        string ext=Extension(path);
        // SND_NODEFAULT prevents the WinMM driver from playing the usual Windows tone in place of a failed file.
        if(ext==".wav"&&PlaySoundNative(Path.GetFullPath(path),IntPtr.Zero,SndAsync|SndNoDefault|SndFilename))return "WinMM WAV";
        string type=ext==".wav"?"waveaudio":"MPEGVideo";
        try{
            CheckedMci("open "+QuotePath(path)+" type "+type+" alias "+Alias);
            mciOpen=true;
            CheckedMci("play "+Alias+" from 0");
            return "Windows MCI "+ext.Substring(1).ToUpperInvariant();
        }catch{Stop();throw;}
    }
    public void Stop(){
        try{PlaySoundNative(null,IntPtr.Zero,0);}catch{}
        if(mciOpen){try{MciSend("stop "+Alias,null,0,IntPtr.Zero);MciSend("close "+Alias,null,0,IntPtr.Zero);}catch{}mciOpen=false;}
    }
    public void Dispose(){Stop();}
}
sealed class AlertPopup:Form {
    protected override bool ShowWithoutActivation {get{return true;}}
    public AlertPopup(string title,string text,bool severe){
        Text="Otomasyon Alarm";FormBorderStyle=FormBorderStyle.FixedToolWindow;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;Size=new Size(410,185);
        var area=Screen.PrimaryScreen.WorkingArea;Location=new Point(area.Right-Width-16,area.Top+16);
        BackColor=Color.White;
        var heading=new Label{Text=title,Font=new Font("Segoe UI",14,FontStyle.Bold),ForeColor=severe?Color.Firebrick:Color.DarkOrange,Dock=DockStyle.Top,Height=38,Padding=new Padding(12,8,8,0)};
        var body=new Label{Text=text,Dock=DockStyle.Fill,Font=new Font("Segoe UI",10),Padding=new Padding(12,6,12,6),AutoEllipsis=true};
        var close=new Button{Text="Kapat",Dock=DockStyle.Bottom,Height=35};close.Click+=delegate{Close();};
        Controls.Add(body);Controls.Add(close);Controls.Add(heading);
        var timer=new System.Windows.Forms.Timer{Interval=18000};timer.Tick+=delegate{timer.Stop();Close();};FormClosed+=delegate{timer.Dispose();};timer.Start();
    }
}
static class Program {
    static EventRow Sample(string time,string name,string desc){
        EventRow r;
        if(!Rules.Parse(time,"Priority: No priority; Module label: "+name+"; Description: "+desc+"; Site Name: Demo; LAN Name: Demo LAN; OS Name: Demo controller",out r))throw new Exception("Parser");
        return r;
    }
    static void Check(bool v,string msg){if(!v)throw new Exception(msg);}
    static int SelfTest(){
        string dir=Path.Combine(Path.GetTempPath(),"TrendAlarmSelfTest-"+Guid.NewGuid().ToString("N"));
        try{
            var t=new DateTime(2026,12,29,12,0,0);
            var old=Sample("29 Aralık 2026 Salı 11:59:00","KS-DEMO-01 Arıza","DIGIN ON OCCURRED");
            var cleared=Sample("29 Aralık 2026 Salı 12:00:00","KS-DEMO-01 Arıza","DIGIN ON CLEARED");
            var again=Sample("29 Aralık 2026 Salı 12:01:00","KS-DEMO-01 Arıza","DIGIN ON OCCURRED");
            var next=Sample("29 Aralık 2026 Salı 12:02:00","KS-DEMO-02 Donma","DIGIN ON OCCURRED");
            var normal=Sample("29 Aralık 2026 Salı 12:03:00","DEMO Ölçüm","Automatic data recording OK");
            var com=Sample("29 Aralık 2026 Salı 12:04:00","DEMO Supervisor","Internetwork DEMO Deaf Ethernet Node");
            var com2=Sample("29 Aralık 2026 Salı 12:05:00","DEMO Supervisor","Internetwork DEMO Deaf Ethernet Node");
            var m=new Memory();
            Check(Rules.Apply(m,new List<EventRow>{old},t).Alerts.Count==0,"baseline silence");
            Check(Rules.Apply(m,new List<EventRow>{cleared,old},t.AddMinutes(1)).Alerts.Count==0,"clear silence");
            Check(Rules.Apply(m,new List<EventRow>{again,cleared,old},t.AddMinutes(2)).Alerts.Count==0,"same day recurrence");
            var r=Rules.Apply(m,new List<EventRow>{normal,next,again,cleared,old},t.AddMinutes(3));Check(r.Alerts.Count==1&&r.Alerts[0].Category=="Donma","distinct fault");
            m.IncludeCommunication=true;
            Check(Rules.Apply(m,new List<EventRow>{com,normal,next,again,cleared,old},t.AddMinutes(4)).Alerts.Count==1,"opt-in communication");
            string file=Path.Combine(dir,"memory.json");Storage.Save(file,m);m=Storage.Load(file);
            Check(Rules.Apply(m,new List<EventRow>{com2,com,normal,next,again,cleared,old},t.AddMinutes(5)).Alerts.Count==0,"persistent duplicate");
            Check(Rules.Apply(m,new List<EventRow>{com2},t.AddMinutes(6)).Gap==false,"overlap");
            var gap=Sample("29 Aralık 2026 Salı 12:06:00","DEMO Yeni","HIGH VALUE OCCURRED");
            Check(Rules.Apply(m,new List<EventRow>{gap},t.AddMinutes(7)).Gap,"gap");
            var round=Storage.Deserialize<Snapshot>(Storage.Serialize(new Snapshot{Rows=new List<EventRow>{gap},NativeCount=1,ListHandle=123,ParentHandle=124,HeaderHandle=125,SourcePid=42}));
            Check(round.Rows[0].Id==gap.Id&&round.ListHandle==123&&round.ParentHandle==124&&round.HeaderHandle==125&&round.SourcePid==42,"worker JSON and source binding");
            var m2=new Memory();Rules.Apply(m2,new List<EventRow>{old},t);
            Rules.Apply(m2,new List<EventRow>{cleared,old},t.AddMinutes(1));
            Check(Rules.Apply(m2,new List<EventRow>{again,cleared,old},t.AddDays(1)).Alerts.Count==1,"next day occurrence");
            var m3=new Memory();Rules.Apply(m3,new List<EventRow>(),t);
            var testRows=new List<EventRow>{
                Sample("29 Aralık 2026 Salı 12:17:00","KS-DEMO-01 Filtre Kirlilik Arıza","DIGIN ON OCCURRED"),
                Sample("29 Aralık 2026 Salı 12:16:00","KS-DEMO-01 IGK Pompa Arıza","DIGIN ON OCCURRED"),
                Sample("29 Aralık 2026 Salı 12:15:00","KS-DEMO-02 IGK Çıkış Sıcaklığı","LOW VALUE OCCURRED"),
                Sample("29 Aralık 2026 Salı 12:14:00","KS-DEMO-02 Emis Basıncı","LOW VALUE OCCURRED"),
                Sample("29 Aralık 2026 Salı 12:13:00","KS-DEMO-03 Alarm","DIGIN ON OCCURRED"),
                Sample("29 Aralık 2026 Salı 12:12:00","VAV EH-DEMO Timeout","DIGIN ON OCCURRED"),
                Sample("29 Aralık 2026 Salı 12:11:00","DEMO ELK ISITICI Arıza","DIGIN ON OCCURRED"),
                Sample("29 Aralık 2026 Salı 12:10:00","DEMO Elektrikli Isıtıcı Start Stop","DIGIN ON OCCURRED"),
                Sample("29 Aralık 2026 Salı 12:09:00","EF-DEMO-01 Alarm","DIGIN ON OCCURRED"),
                Sample("29 Aralık 2026 Salı 12:08:00","KZ-TM-DEMO Kazan Arıza","DIGIN ON OCCURRED"),
                Sample("29 Aralık 2026 Salı 12:07:00","Ham Su Deposu","HIGH VALUE OCCURRED"),
                Sample("29 Aralık 2026 Salı 12:06:00","BJ-TM-DEMO Alarm","DIGIN ON OCCURRED"),
                Sample("29 Aralık 2026 Salı 12:05:00","DEMO Supervisor","Internetwork DEMO Deaf Ethernet Node"),
                Sample("29 Aralık 2026 Salı 12:04:00","DEMO Durum","DIGIN ON OCCURRED")
            };
            var important=Rules.Apply(m3,testRows,t.AddMinutes(17));
            Check(important.Alerts.Count==7,"focused alarm count: "+important.Alerts.Count);
            Check(important.Alerts.Any(x=>Rules.FocusGroup(x.Module,x.Description)=="Elektrikli ısıtıcı"),"electric heater timeout and fault");
            Check(important.Alerts.Any(x=>Rules.FocusGroup(x.Module,x.Description)=="Egzoz fanı"),"exhaust fan");
            Check(m3.Log.Count==14&&m3.Log.Count(x=>Rules.Visible(m3,x,false))==7&&m3.Log.Count(x=>Rules.Visible(m3,x,true))==14,"filtered records retained, all view");
            Check(m3.Incidents.Values.Count(x=>Rules.Visible(m3,x,false))==7,"active filtered");
            Check(!Rules.Important(m3,"Arıza","KS-DEMO-01 IGK Pompa Arıza","DIGIN ON OCCURRED"),"explicit pump exclusion");
            foreach(string label in new[]{"CH-TM-DEMO Chiller Arıza","KULE-1 FAN-1 Arıza","GEN-01 Arıza","ABS CH-DEMO Alarm","HEX-TM-DEMO Alarm","AKT-1 Alarm","ACT-TM-DEMO Alarm","YANGIN HATTI BASINCI","KULLANIM SUYU DEPOSU","BJ-TM-DEMO Buhar Jen Alarm"}){
                Check(Rules.FocusGroup(label,"HIGH VALUE OCCURRED")=="Ana tesis","main plant alias: "+label);
            }
            Check(Rules.FocusGroup("DEMO ELK ISITICI","TIMEOUT")=="Elektrikli ısıtıcı","unstructured explicit timeout");
            Check(Rules.FocusGroup("KS-DEMO-01 Arıza","Automatic data recording OK")=="","fault named point routine not inferred");
            Check(Rules.FocusGroup("KS-DEMO-01 Arıza Yok","DIGIN ON OCCURRED")=="","negative state");
            m3.IncludeOther=true;Check(!Rules.Important(m3,"Arıza","KS-DEMO-01 Filtre Arıza","DIGIN ON OCCURRED"),"filter exclusion even with opt-in");
            m3.IncludeOther=false;m3.IncludeValues=true;
            Check(Rules.Important(m3,"Yüksek değer","DEMO Ölçüm","HIGH VALUE OCCURRED"),"other value opt-in");
            m3.SoundPath="demo.wav";m3.SoundName="Demo.wav";
            Storage.Save(file,m3);var read=Storage.Load(file);
            Check(read.IncludeValues&&!read.IncludeCommunication&&!read.ReviewSound&&read.SoundName=="Demo.wav"&&read.SoundPath=="demo.wav","settings persistence");
            var legacy=Storage.Deserialize<Memory>("{\"Version\":1,\"FilterVersion\":1,\"IncludeValues\":true,\"IncludeCommunication\":true,\"ReviewSound\":true}");Rules.EnsureFilters(legacy);
            Check(legacy.FilterVersion==2&&!legacy.IncludeValues&&!legacy.IncludeCommunication&&!legacy.ReviewSound&&!legacy.IncludeOther,"legacy filter migration");
            Check(AlarmAudio.Extension("example.WAV")==".wav"&&AlarmAudio.Extension("example.MP3")==".mp3","audio format selection");
            bool unsupported=false;try{AlarmAudio.Extension("example.txt");}catch(NotSupportedException){unsupported=true;}
            Check(unsupported,"unsupported audio rejected");
            return 0;
        }catch(Exception ex){string path=Environment.GetEnvironmentVariable("TREND_TEST_LOG");if(!String.IsNullOrEmpty(path))File.WriteAllText(path,ex.ToString());return 2;}
        finally{try{Directory.Delete(dir,true);}catch{}}
    }
    [STAThread] static int Main(string[] args){
        if(args.Length==1&&args[0]=="--self-test")return SelfTest();
        if(args.Length==7&&args[0]=="--read"){
            try{
                var h=new IntPtr(Int64.Parse(args[1],CultureInfo.InvariantCulture));
                var list=new IntPtr(Int64.Parse(args[2],CultureInfo.InvariantCulture));
                var parent=new IntPtr(Int64.Parse(args[3],CultureInfo.InvariantCulture));
                var header=new IntPtr(Int64.Parse(args[4],CultureInfo.InvariantCulture));
                uint pid=UInt32.Parse(args[5],CultureInfo.InvariantCulture);
                var snap=NativeReader.Read(h,list,parent,header,pid);File.WriteAllText(args[6],Storage.Serialize(snap));return 0;
            }
            catch{return 1;}
        }
        bool unique;using(var mutex=new Mutex(true,"Local\\OtomasyonAlarm.Trend963.Pilot",out unique)){
            if(!unique){
                try{using(var signal=EventWaitHandle.OpenExisting("Local\\OtomasyonAlarm.Trend963.Restore"))signal.Set();}
                catch{MessageBox.Show("Önceki izleme açık. Sistem tepsisindeki simgeden açın veya önce eski sürümden çıkın.");}
                return 0;
            }
            using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,"Local\\OtomasyonAlarm.Trend963.Restore")){
                Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new MainForm(signal));return 0;
            }
        }
    }
}
}
