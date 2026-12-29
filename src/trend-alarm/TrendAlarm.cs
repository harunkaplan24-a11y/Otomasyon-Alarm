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
[assembly:System.Reflection.AssemblyVersion("0.6.4.0")]
namespace TrendAlarm {
sealed class MainForm:Form {
    static readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OtomasyonAlarm","Trend963");
    readonly string stateFile=Path.Combine(folder,"memory.json");
    Memory mem;
    readonly ComboBox window=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill};
    readonly Button start=new Button{Text="İzlemeyi başlat",AutoSize=true},stop=new Button{Text="Durdur",AutoSize=true},refresh=new Button{Text="Pencereyi yenile",AutoSize=true},soundTest=new Button{Text="Alarmı dene",AutoSize=true},soundPick=new Button{Text="Dosyadan ses seç",AutoSize=true},openFolder=new Button{Text="Hafıza klasörü",AutoSize=true};
    readonly CheckBox daily=new CheckBox{Text="Aynı gün tekrarını sustur",AutoSize=true};
    readonly ComboBox sounds=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=210};
    readonly Label health=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Font=new Font("Segoe UI",13,FontStyle.Bold),ForeColor=Color.SlateGray,Text="İzleme başlatılmadı."};
    readonly Label summary=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
    readonly Label note=new Label{Dock=DockStyle.Fill,AutoEllipsis=true,Text="Pilot • Önce gerçek Incoming Alarms listesine bağlanır; aynı liste gizlenirse okumayı sürdürür • %92 depo takibi ayrı."};
    readonly ToolTip soundTip=new ToolTip();
    readonly ToolTip healthTip=new ToolTip();
    readonly Label audioStatus=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,ForeColor=Color.DimGray,Text="Ses: Windows varsayılanı"};
    readonly DataGridView log=Grid(),active=Grid(),current=Grid(),audit=Grid();
    readonly Label currentInfo=new Label{Dock=DockStyle.Top,Height=30,Text="Henüz başarılı okuma yok.",TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,Padding=new Padding(5,0,0,0)};
    readonly Label auditInfo=new Label{Dock=DockStyle.Top,Height=30,Text="Henüz başarılı okuma yok.",TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,Padding=new Padding(5,0,0,0)};
    string lastSourceTime="—";int lastSourceCount;
    readonly NotifyIcon tray=new NotifyIcon{Icon=SystemIcons.Application,Text="Otomasyon Alarm - Trend 963",Visible=true};
    readonly System.Windows.Forms.Timer tick=new System.Windows.Forms.Timer{Interval=350};
    Process worker;string reportPath;Stopwatch workerClock;DateTime next=DateTime.MaxValue,lastGood=DateTime.MinValue,lastChanged=DateTime.MinValue;
    IntPtr target=IntPtr.Zero,cachedList=IntPtr.Zero,cachedParent=IntPtr.Zero,cachedHeader=IntPtr.Zero;uint sourcePid;bool monitoring,initializing,exit,hadFailure,staleSound,quickRetryUsed;int fails;
    readonly EventWaitHandle activateEvent;
    long scans,successfulReads,matchedRows,newImportant,alertCount,readMs;
    DateTime lastNotice=DateTime.MinValue;
    bool lastSourceHidden,hiddenFresh;
    DateTime hiddenSince=DateTime.MinValue;
    readonly AlarmAudio audio=new AlarmAudio();
    AlertPopup popup,testPopup;
    sealed class SoundChoice{public string Name,Path;public override string ToString(){return Name;}}
    sealed class WindowChoice{public IntPtr H;public override string ToString(){return "Trend 963 [s2] • "+NativeReader.Title(H);}}
    static DataGridView Grid(){
        var g=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,ReadOnly=true,RowHeadersVisible=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,BackgroundColor=Color.White,BorderStyle=BorderStyle.None};
        foreach(var label in new[]{"Saat","Ekipman","Açıklama","Kontrolör","Tür","Durum"})g.Columns.Add(label,label);
        g.Columns[0].FillWeight=100;g.Columns[1].FillWeight=130;g.Columns[2].FillWeight=220;g.Columns[3].FillWeight=105;g.Columns[4].FillWeight=85;g.Columns[5].FillWeight=130;
        return g;
    }
    public MainForm(EventWaitHandle activation){
        activateEvent=activation;ShowInTaskbar=true;
        Text="Otomasyon Alarm • Trend 963 (Pilot 0.6.4)";Size=new Size(1280,740);MinimumSize=new Size(850,540);StartPosition=FormStartPosition.CenterScreen;Font=new Font("Segoe UI",10);
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(12),ColumnCount=1,RowCount=8};
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,42));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,40));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,40));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,38));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,28));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,29));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,26));
        var top=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=4,Padding=new Padding(0,3,0,3)};
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));for(int i=0;i<3;i++)top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.Controls.Add(window,0,0);top.Controls.Add(refresh,1,0);top.Controls.Add(start,2,0);top.Controls.Add(stop,3,0);
        var settings=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=true};
        settings.Controls.AddRange(new Control[]{soundTest,sounds,soundPick,openFolder,daily});
        var tabs=new TabControl{Dock=DockStyle.Fill};var t0=new TabPage("Son okunan önemli alarmlar");var t1=new TabPage("Alarm geçmişi");var t2=new TabPage("Bilinen devam eden alarmlar");var t3=new TabPage("Trend okuma denetimi (sessiz)");
        t0.Controls.Add(current);t0.Controls.Add(currentInfo);t1.Controls.Add(log);t2.Controls.Add(active);t3.Controls.Add(audit);t3.Controls.Add(auditInfo);
        tabs.TabPages.AddRange(new[]{t0,t1,t2,t3});
        var title=new Label{Text="Merkezi alarm izleme",Font=new Font("Segoe UI",20,FontStyle.Bold),Dock=DockStyle.Fill};
        layout.Controls.Add(title,0,0);layout.Controls.Add(top,0,1);layout.Controls.Add(settings,0,2);layout.Controls.Add(health,0,3);layout.Controls.Add(summary,0,4);layout.Controls.Add(audioStatus,0,5);layout.Controls.Add(tabs,0,6);layout.Controls.Add(note,0,7);Controls.Add(layout);
        var menu=new ContextMenuStrip();menu.Items.Add("İzleme ekranını aç",null,delegate{ShowPanel();});menu.Items.Add("Gerçekten çıkış yap",null,delegate{exit=true;Close();});tray.ContextMenuStrip=menu;tray.DoubleClick+=delegate{ShowPanel();};tray.MouseClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)ShowPanel();};
        tray.BalloonTipClicked+=delegate{ShowPanel();};
        start.Click+=delegate{Begin();};stop.Click+=delegate{Halt("İzleme durduruldu.",false);};refresh.Click+=delegate{RefreshWindows();};soundTest.Click+=delegate{TestNotice();};
        soundPick.Click+=delegate{PickSound();};openFolder.Click+=delegate{try{Directory.CreateDirectory(folder);Process.Start("explorer.exe",folder);}catch(Exception ex){MessageBox.Show(ex.Message);}};
        healthTip.SetToolTip(daily,"Aynı gün aynı alarmı susturur. ASP/VANT gerçek düzelme veya reset sonrası yeni OCCURRED istisnadır.");
        daily.CheckedChanged+=delegate{if(!initializing&&mem!=null){mem.DailyQuiet=daily.Checked;SaveSettings();}};
        sounds.SelectedIndexChanged+=delegate{if(!initializing&&mem!=null){var c=sounds.SelectedItem as SoundChoice;if(c!=null){SaveSound(c.Path,c.Name);}}};
        tick.Tick+=delegate{if(activateEvent.WaitOne(0))ShowPanel();Poll();};FormClosing+=OnClose;
        Shown+=delegate{LoadMemory();RefreshWindows();tick.Start();};
        stop.Enabled=false;
    }
    void ShowPanel(){ShowInTaskbar=true;if(!Visible)Show();if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;BringToFront();Activate();}
    void OnClose(object sender,FormClosingEventArgs e){
        if(!exit&&e.CloseReason==CloseReason.UserClosing&&monitoring){e.Cancel=true;WindowState=FormWindowState.Minimized;return;}
        monitoring=false;tick.Stop();ClearWorker();tray.Visible=false;tray.Dispose();if(popup!=null&&!popup.IsDisposed)popup.Close();if(testPopup!=null&&!testPopup.IsDisposed)testPopup.Close();audio.Dispose();soundTip.Dispose();healthTip.Dispose();
    }
    void LoadMemory(){
        try{mem=Storage.Load(stateFile);initializing=true;daily.Checked=mem.DailyQuiet;initializing=false;RefreshSounds();UpdateNote();Render();}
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
        if(mem==null||String.IsNullOrWhiteSpace(mem.SoundPath))return "Çift uyarı";
        return String.IsNullOrWhiteSpace(mem.SoundName)?Path.GetFileName(mem.SoundPath):mem.SoundName;
    }
    void SetAudioStatus(string message,bool error=false){
        audioStatus.Text=message;audioStatus.ForeColor=error?Color.Firebrick:Color.DimGray;soundTip.SetToolTip(audioStatus,message);
    }
    void UpdateNote(){
        if(mem==null)return;
        note.Text="45 sn salt okunur izleme • DONMA / ARIZA metin uyarısı • ASP/VANT yeniden alarm • %92 depo takibi ayrı";
        note.ForeColor=Color.DimGray;
        if(!String.IsNullOrWhiteSpace(mem.SoundPath)&&!File.Exists(mem.SoundPath))
            SetAudioStatus("Seçili ses: "+SelectedSound()+" — dosya bulunamadı; yeniden ses seçin.",true);
        else SetAudioStatus("Seçili ses: "+SelectedSound()+" — Alarmı dene ile ses ve ekranı kontrol edin.");
    }
    string DefaultSoundPath(){return AlarmAudio.Builtin(folder,0);}
    void RefreshSounds(){
        if(mem==null)return;
        initializing=true;
        try{
            sounds.Items.Clear();
            var names=new[]{"Çift uyarı","Kesik alarm","Uzun uyarı"};
            for(int i=0;i<names.Length;i++)sounds.Items.Add(new SoundChoice{Name=names[i],Path=AlarmAudio.Builtin(folder,i)});
            string path=String.IsNullOrWhiteSpace(mem.SoundPath)?DefaultSoundPath():mem.SoundPath;
            var found=sounds.Items.Cast<SoundChoice>().FirstOrDefault(c=>String.Equals(c.Path,path,StringComparison.OrdinalIgnoreCase));
            if(found==null){found=new SoundChoice{Name=SelectedSound(),Path=path};sounds.Items.Add(found);}
            sounds.SelectedItem=found;
        }catch(Exception ex){SetAudioStatus("Ses seçenekleri hazırlanamadı: "+ex.Message,true);}
        finally{initializing=false;}
    }
    void SaveSound(string path,string name){
        if(mem==null)return;
        mem.SoundPath=path;mem.SoundName=name;
        if(SaveSettings()){UpdateNote();Play("Ses denemesi",true);}
    }
    void PickSound(){
        if(mem==null)return;
        using(var d=new OpenFileDialog{Filter="Ses dosyaları (*.wav;*.mp3)|*.wav;*.mp3|WAV (*.wav)|*.wav|MP3 (*.mp3)|*.mp3",Title="Alarm sesini seç",CheckFileExists=true,Multiselect=false}){
            string windowsSounds=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Media");
            if(Directory.Exists(windowsSounds))d.InitialDirectory=windowsSounds;
            if(d.ShowDialog(this)==DialogResult.OK&&mem!=null){
                try{
                    string ext=AlarmAudio.Extension(d.FileName);
                    Directory.CreateDirectory(folder);
                    string copied=Path.Combine(folder,"alarm-sound-"+Guid.NewGuid().ToString("N")+ext);
                    File.Copy(d.FileName,copied);
                    SaveSound(copied,Path.GetFileName(d.FileName));
                    RefreshSounds();
                }catch(Exception ex){SetAudioStatus("Ses dosyası kaydedilemedi: "+ex.Message,true);}
            }
        }
    }
    void TestNotice(){
        var result=Rules.TestAlarm(DateTime.Now);
        if(result.Alerts.Count!=1){SetAudioStatus("Yerel alarm kuralı testi başarısız.",true);return;}
        bool ok=Play("Yerel alarm testi",true);
        if(testPopup!=null&&!testPopup.IsDisposed)testPopup.Close();
        testPopup=new AlertPopup("YEREL ALARM TESTİ", "ÖRNEK VERİ — gerçek ekipman alarmı değildir; saha hafızasına yazılmaz.\n\n"+AlarmText(result.Alerts)+"\n\n"+(ok?"Alarm kuralı ve seçili ses oynatma başlatma testi başarılı.":"Alarm kuralı geçti, ses başlatılamadı. Ses durumuna bakın."),false);
        testPopup.Show();
    }
    void Begin(){
        var c=window.SelectedItem as WindowChoice;if(c==null){MessageBox.Show("Trend 963 penceresini seçin.");return;}
        if(mem==null)return;
        target=c.H;sourcePid=NativeReader.WindowPid(target);if(sourcePid==0){RefreshWindows();return;}
        cachedList=cachedParent=cachedHeader=IntPtr.Zero;monitoring=true;fails=0;hadFailure=false;quickRetryUsed=false;staleSound=false;lastSourceHidden=false;hiddenFresh=false;hiddenSince=DateTime.MinValue;scans=successfulReads=matchedRows=newImportant=alertCount=readMs=0;lastNotice=DateTime.MinValue;lastChanged=DateTime.Now;lastGood=DateTime.MinValue;next=DateTime.Now;
        current.Rows.Clear();audit.Rows.Clear();lastSourceTime="—";lastSourceCount=0;
        currentInfo.Text=auditInfo.Text="Bu oturumda henüz başarılı okuma yok.";
        start.Enabled=refresh.Enabled=window.Enabled=false;stop.Enabled=true;
        UpdateSummary();
        SetHealth("İlk tam liste okunuyor…",Color.DarkOrange);
    }
    void Halt(string why,bool critical){
        monitoring=false;ClearWorker();start.Enabled=mem!=null&&window.Items.Count>0;refresh.Enabled=window.Enabled=true;stop.Enabled=false;
        MarkSourceStale("İzleme durdu");SetHealth(why,critical?Color.Firebrick:Color.SlateGray);if(critical){Play("İzleme");ShowNotice("İzleme durdu",why,ToolTipIcon.Error);}
    }
    void SetHealth(string value,Color color){health.Text=value;health.ForeColor=color;healthTip.SetToolTip(health,value);tray.Text="Otomasyon Alarm - "+(monitoring?"İzleme açık":"İzleme kapalı");}
    void StartWorker(){
        scans++;UpdateSummary();
        try{
            reportPath=Path.Combine(Path.GetTempPath(),"Trend963Alarm-"+Guid.NewGuid().ToString("N")+".json");
            string args="--read "+target.ToInt64().ToString(CultureInfo.InvariantCulture)+" "+cachedList.ToInt64().ToString(CultureInfo.InvariantCulture)+" "+cachedParent.ToInt64().ToString(CultureInfo.InvariantCulture)+" "+cachedHeader.ToInt64().ToString(CultureInfo.InvariantCulture)+" "+sourcePid.ToString(CultureInfo.InvariantCulture)+" \""+reportPath+"\"";
            var pi=new ProcessStartInfo(Application.ExecutablePath,args){UseShellExecute=false,CreateNoWindow=true};
            worker=Process.Start(pi);workerClock=Stopwatch.StartNew();
        }catch(Exception ex){ClearWorker();Failed(ex.Message);}
    }
    void Poll(){
        if(!monitoring)return;
        if(worker==null){if(DateTime.Now>=next)StartWorker();return;}
        if(!worker.HasExited&&workerClock.Elapsed.TotalSeconds<NativeReader.WorkerTimeoutSeconds)return;
        Snapshot snapshot=null;string error="";
        if(worker.HasExited&&File.Exists(reportPath)){
            try{snapshot=Storage.Deserialize<Snapshot>(File.ReadAllText(reportPath));if(snapshot==null)error="Boş okuma sonucu.";}
            catch(Exception ex){error="Okuma yanıtı geçersiz: "+ex.Message;}
        }else error=worker.HasExited?"Okuyucu yanıt dosyası üretmeden kapandı (çıkış kodu "+worker.ExitCode+").":"Trend yavaş yanıt veriyor; okuma zaman aşımı.";
        bool timedOut=!worker.HasExited;
        ClearWorker();
        if(snapshot!=null)readMs=snapshot.ReadMilliseconds;
        string detail=snapshot==null?error:(!String.IsNullOrEmpty(snapshot.Error)?snapshot.Error:"Eksik veya doğrulanamayan liste.");
        if(snapshot!=null)detail+=" ["+snapshot.ReadStage+"; "+snapshot.ReadMilliseconds+" ms]";
        if(timedOut||(snapshot!=null&&(snapshot.Error??"").StartsWith("Trend yavaş"))){Halt("Koruma: "+detail+" İzleme durduruldu; Trend kontrol edilmeli.",true);return;}
        if(snapshot!=null&&snapshot.ListChanged&&NativeReader.CanRetryListChange(snapshot.ReadMilliseconds,quickRetryUsed)){
            quickRetryUsed=true;
            MarkSourceStale("Liste okuma sırasında güncellendi");
            next=DateTime.Now.AddSeconds(5);
            UpdateSummary();SetHealth("Liste güncellendi — 5 saniye sonra tek tekrar okuma. "+detail,Color.DarkOrange);
            return;
        }
        if(snapshot==null||!String.IsNullOrEmpty(snapshot.Error)||snapshot.Rows==null||snapshot.Rows.Count!=snapshot.NativeCount||snapshot.ListHandle==0||snapshot.ParentHandle==0||snapshot.HeaderHandle==0||snapshot.SourcePid!=sourcePid){Failed(detail);return;}
        try{
            bool rebound=cachedList.ToInt64()!=snapshot.ListHandle||cachedParent.ToInt64()!=snapshot.ParentHandle||cachedHeader.ToInt64()!=snapshot.HeaderHandle;
            cachedList=new IntPtr(snapshot.ListHandle);cachedParent=new IntPtr(snapshot.ParentHandle);cachedHeader=new IntPtr(snapshot.HeaderHandle);
            if(rebound){lastSourceHidden=false;hiddenFresh=false;}
            var now=DateTime.Now;var result=Rules.Apply(mem,snapshot.Rows,now);
            matchedRows=snapshot.Rows.Count(x=>Rules.Kind(x)!="routine"&&Rules.Important(mem,Rules.Category(x),x.Module,x.Description));
            newImportant+=result.NewEntries.Count(x=>Rules.Visible(mem,x,false)&&x.Category!="Veri boşluğu");
            if((result.Baseline||result.Changed||result.NewCount>0)&&!SaveSettings())return;
            fails=0;hadFailure=false;quickRetryUsed=false;lastGood=now;successfulReads++;
            lastSourceCount=snapshot.NativeCount;
            lastSourceTime=snapshot.Rows.Count>0?snapshot.Rows[0].Time:"Liste boş";
            if(snapshot.HiddenSource&&!lastSourceHidden){hiddenSince=now;hiddenFresh=false;staleSound=false;}
            else if(snapshot.HiddenSource&&lastSourceHidden&&result.Changed){hiddenFresh=true;hiddenSince=now;}
            lastSourceHidden=snapshot.HiddenSource;
            if(result.Changed){lastChanged=now;staleSound=false;}

            next=now.AddSeconds(NativeReader.PollSeconds);
            if(result.Gap){Play("İzleme");ShowNotice("Kayıt aralığı kaçmış olabilir","Önceki listeyle ortak kayıt yok. Alarm geçmişini elle kontrol edin.",ToolTipIcon.Warning);}
            if(snapshot.HiddenSource&&(!hiddenFresh||(now-lastChanged).TotalSeconds>=135)){
                SetHealth("Gizli liste okunuyor • güncellik henüz doğrulanmadı • "+now.ToString("HH:mm:ss"),Color.DarkOrange);
                if((now-hiddenSince).TotalSeconds>=135&&!staleSound){staleSound=true;Play("İzleme");ShowNotice("Gizli liste güncelliği belirsiz","Gizli listede yeni kayıt doğrulanamadı. Bu yöntem canlı alarm takibi olarak kabul edilmemeli.",ToolTipIcon.Warning);}
            }
            else if(snapshot.HiddenSource&&hiddenFresh)SetHealth("Gizli liste • yeni kayıt doğrulandı • Son okuma "+now.ToString("HH:mm:ss"),Color.SeaGreen);
            else if(result.Baseline)SetHealth("İlk "+snapshot.NativeCount+" kayıt sessizce hafızaya alındı. Takip açık.",Color.SeaGreen);
            else if((now-lastChanged).TotalMinutes>=5){
                SetHealth("5 dk yeni liste kaydı yok — kaynak akışını kontrol edin.",Color.DarkOrange);
                if(!staleSound){staleSound=true;Play("İzleme");ShowNotice("Kaynak akışı kontrolü","5 dakikadır yeni kayıt görünmedi. Bu tek başına donma kanıtı değildir.",ToolTipIcon.Warning);}
            }else SetHealth("İzleme açık • "+snapshot.NativeCount+" satır • Son başarılı okuma "+now.ToString("HH:mm:ss"),Color.SeaGreen);
            if(result.Alerts.Count>0){
                bool alarm=result.Alerts.Any(a=>a.Category!="Haberleşme"&&a.Category!="İncelenecek olay"&&!a.Category.StartsWith("Kelime uyarısı:"));
                bool keywords=result.Alerts.Any(a=>a.Category.StartsWith("Kelime uyarısı:"));
                alertCount+=result.Alerts.Count;
                Play("Alarm");ShowNotice(result.Alerts.Count+(keywords?" yeni alarm / kelime uyarısı":" yeni ekipman alarmı"),AlarmText(result.Alerts),alarm?ToolTipIcon.Error:ToolTipIcon.Warning);
            }
            RenderObserved(snapshot,result,now);
            if(result.Changed||result.Baseline||result.NewCount>0)Render();else UpdateSummary();
        }catch(Exception ex){Halt("İzleme işleme hatası: "+ex.Message,true);}
    }
    void Failed(string why){
        MarkSourceStale("Son deneme başarısız");fails++;next=DateTime.Now.AddSeconds(NativeReader.RetrySeconds);UpdateSummary();SetHealth("Veri okunamadı ("+fails+") — "+why,Color.Firebrick);
        if(fails>=3){Halt("Koruma: 3 başarısız okuma sonrası izleme durduruldu. "+why,true);return;}
        if(fails>=2&&!hadFailure){hadFailure=true;Play("İzleme");ShowNotice("İzleme kesildi","Trend alarm listesi okunamıyor. Mevcut alarm sistemi kontrol edilmeli.\n\n"+why,ToolTipIcon.Warning);}
    }
    void ClearWorker(){
        if(worker!=null){try{if(!worker.HasExited){worker.Kill();worker.WaitForExit(1000);}}catch{}worker.Dispose();worker=null;}
        if(reportPath!=null){try{File.Delete(reportPath);}catch{}reportPath=null;}
    }
    bool Play(string category,bool preview=false){
        try{
            string path=mem==null||String.IsNullOrWhiteSpace(mem.SoundPath)?DefaultSoundPath():mem.SoundPath;
            string backend=audio.Play(path);
            SetAudioStatus("Seçili ses: "+SelectedSound()+" — "+category+" oynatma başlatıldı ("+backend+"), "+DateTime.Now.ToString("HH:mm:ss"));
            return true;
        }catch(Exception ex){
            audio.Stop();
            if(preview){SetAudioStatus("Seçili ses çalınamadı: "+ex.Message+" — "+SelectedSound(),true);return false;}
            try{audio.Play(DefaultSoundPath());SetAudioStatus("Seçilen ses çalınamadı; çift uyarı kullanıldı: "+ex.Message,true);}
            catch{try{SystemSounds.Hand.Play();}catch{}SetAudioStatus("Ses çıkışı doğrulanamadı; Windows uyarısı denendi: "+ex.Message,true);}
            return false;
        }
    }
    void ShowNotice(string title,string message,ToolTipIcon icon){
        // Preserve all live notifications in a visible, persistent, non-activating window.
        try{
            if(popup==null||popup.IsDisposed){popup=new AlertPopup(title,message,icon==ToolTipIcon.Error);popup.Show();}
            else popup.Append(title,message,icon==ToolTipIcon.Error);
            lastNotice=DateTime.Now;
        }catch(Exception ex){
            SetHealth("Bildirim penceresi açılamadı: "+ex.Message,Color.Firebrick);
            try{tray.ShowBalloonTip(7000,title,message.Length>200?message.Substring(0,200):message,icon);ShowPanel();}catch{}
        }
        UpdateSummary();
    }
    static string AlarmText(IEnumerable<Entry> alerts){return String.Join("\n\n",alerts.Select(x=>x.Time+"  "+x.Module+" — "+x.Description+(x.Category.StartsWith("Kelime uyarısı:")?"\n"+x.Category+" (arıza durumu doğrulanmadı)":"")));}
    void MarkSourceStale(string why){
        if(lastGood==DateTime.MinValue)currentInfo.Text=auditInfo.Text=why+" • Henüz hiç başarılı okuma yok.";
        else currentInfo.Text=auditInfo.Text=why+" • Ekrandaki veriler son başarılı okumaya ait: "+lastGood.ToString("HH:mm:ss");
    }
    static void FillObserved(DataGridView grid,List<Entry> entries){
        grid.SuspendLayout();
        try{
            grid.Rows.Clear();
            foreach(var e in entries){
                int i=grid.Rows.Add(e.Time,e.Module,e.Description,e.Controller,e.Category,e.Result);
                string d=Rules.Plain(e.Description);
                if(d.Contains("CLEARED"))grid.Rows[i].DefaultCellStyle.ForeColor=Color.SeaGreen;
                else if(d.Contains("OCCURRED")&&e.Category!="Kapsam dışı"&&!e.Category.StartsWith("Hariç:"))grid.Rows[i].DefaultCellStyle.ForeColor=Color.Firebrick;
            }
        }finally{grid.ResumeLayout();}
    }
    void RenderObserved(Snapshot snapshot,Result result,DateTime now){
        var selected=Rules.Observed(mem,snapshot.Rows,result,true);
        var all=Rules.Observed(mem,snapshot.Rows,result,false);
        FillObserved(current,selected);FillObserved(audit,all);
        string source=snapshot.HiddenSource?"Gizli kaynak":"Görünür kaynak";
        currentInfo.Text="Son başarılı okuma "+now.ToString("HH:mm:ss")+" • "+selected.Count+"/"+snapshot.NativeCount+" önemli kayıt • "+source+(selected.Count==0?" • Bu listede önemli kayıt yok.":"");
        auditInfo.Text="Son başarılı okuma "+now.ToString("HH:mm:ss")+" • Trend'den gelen "+snapshot.NativeCount+" kayıt • Bu sekme ses kurallarını değiştirmez.";
    }
    void UpdateSummary(){
        if(mem==null)return;
        summary.Text="Tarama: "+scans+" | Başarılı: "+successfulReads+" | Okunan: "+lastSourceCount+" | Önemli: "+matchedRows+" | Yeni önemli: "+newImportant+" | Bildirilen: "+alertCount+" | Son okuma: "+(lastGood==DateTime.MinValue?"—":lastGood.ToString("HH:mm:ss"))+" | Trend ilk satır: "+lastSourceTime+" | "+readMs+" ms";
        healthTip.SetToolTip(summary,summary.Text+" | Bilinen açık: "+mem.Incidents.Values.Count(x=>Rules.Visible(mem,x,false))+" | Son uyarı: "+(lastNotice==DateTime.MinValue?"—":lastNotice.ToString("HH:mm:ss")));
    }
    void Render(){
        if(mem==null)return;
        UpdateSummary();
        log.SuspendLayout();active.SuspendLayout();
        try{
            log.Rows.Clear();foreach(var e in mem.Log.Where(x=>Rules.Visible(mem,x,false)).Take(500)){
                int index=log.Rows.Add(e.Time,e.Module,e.Description,e.Controller,e.Category,e.Result);
                if((e.Result??"").StartsWith("Yeni alarm")||(e.Result??"").StartsWith("Uyarı (")||(e.Result??"").Contains("yeniden alarm"))log.Rows[index].DefaultCellStyle.ForeColor=Color.Firebrick;
                if((e.Result??"").StartsWith("Düzeldi"))log.Rows[index].DefaultCellStyle.ForeColor=Color.SeaGreen;
            }
            active.Rows.Clear();foreach(var i in mem.Incidents.Values.Where(x=>Rules.Visible(mem,x,false)).OrderByDescending(x=>x.LastSeen)){
                active.Rows.Add(i.LastTime,i.Module,i.Description,i.Controller,i.Category,i.Category=="Haberleşme"?"Son görülen / kesin kapanış yok":"Son görülen açık");
            }
        }finally{log.ResumeLayout();active.ResumeLayout();}
    }
}
internal sealed class AlarmAudio:IDisposable {
    const uint SndAsync=0x0001,SndNoDefault=0x0002,SndFilename=0x00020000;
    const string Alias="otomasyonalarmaudio";
    bool mciOpen,prepared;
    IntPtr wave=IntPtr.Zero,header=IntPtr.Zero,data=IntPtr.Zero;
    [StructLayout(LayoutKind.Sequential,Pack=2)]
    struct WaveFormat {
        public ushort tag,channels;
        public uint samples,bytesPerSecond;
        public ushort align,bits,extra;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct WaveHeader {
        public IntPtr data;public uint length,recorded;public UIntPtr user;
        public uint flags,loops;public IntPtr next;public UIntPtr reserved;
    }
    [DllImport("winmm.dll")] static extern uint waveOutOpen(out IntPtr h,uint device,ref WaveFormat f,IntPtr callback,IntPtr instance,uint flags);
    [DllImport("winmm.dll")] static extern uint waveOutPrepareHeader(IntPtr h,IntPtr hdr,uint length);
    [DllImport("winmm.dll")] static extern uint waveOutWrite(IntPtr h,IntPtr hdr,uint length);
    [DllImport("winmm.dll")] static extern uint waveOutReset(IntPtr h);
    [DllImport("winmm.dll")] static extern uint waveOutUnprepareHeader(IntPtr h,IntPtr hdr,uint length);
    [DllImport("winmm.dll")] static extern uint waveOutClose(IntPtr h);
    [DllImport("winmm.dll",CharSet=CharSet.Unicode,EntryPoint="waveOutGetErrorTextW",ExactSpelling=true)]
    static extern uint WaveError(uint error,StringBuilder text,uint length);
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
    internal static string Builtin(string folder,int kind){
        if(kind<0||kind>2)throw new ArgumentOutOfRangeException("kind");
        Directory.CreateDirectory(folder);string path=Path.Combine(folder,"built-in-alert-"+kind+"-v1.wav");
        if(File.Exists(path))return path;
        const int rate=44100;
        double[] pulseStarts=kind==0?new[]{0.0,0.46}:kind==1?new[]{0.0,0.30,0.60}:new[]{0.0};
        double pulseLength=kind==0?0.30:kind==1?0.18:0.90;
        double frequency=kind==0?880:kind==1?1100:660;
        int n=(int)((pulseStarts[pulseStarts.Length-1]+pulseLength+0.05)*rate);
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var w=new BinaryWriter(File.Create(tmp))){
                w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(36+n*2);w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16);w.Write((ushort)1);w.Write((ushort)1);w.Write(rate);w.Write(rate*2);w.Write((ushort)2);w.Write((ushort)16);
                w.Write(Encoding.ASCII.GetBytes("data"));w.Write(n*2);
                for(int i=0;i<n;i++){
                    double t=(double)i/rate,value=0;
                    foreach(double start in pulseStarts){double local=t-start;if(local>=0&&local<pulseLength){double env=Math.Min(1.0,Math.Min(local/0.015,(pulseLength-local)/0.025));value=0.34*env*Math.Sin(2*Math.PI*frequency*local);break;}}
                    w.Write((short)(value*32767));
                }
            }
            if(!File.Exists(path))File.Move(tmp,path);
        }finally{try{if(File.Exists(tmp))File.Delete(tmp);}catch{}}
        return path;
    }
    static bool ReadPcm(string path,out WaveFormat f,out byte[] pcm){
        f=new WaveFormat();pcm=null;
        try{
            using(var r=new BinaryReader(File.OpenRead(path))){
                if(r.BaseStream.Length<44||r.BaseStream.Length>64L*1024*1024)return false;
                if(r.ReadUInt32()!=0x46464952)return false;long end=Math.Min(r.BaseStream.Length,8L+r.ReadUInt32());
                if(r.ReadUInt32()!=0x45564157)return false;
                bool fmt=false;
                while(r.BaseStream.Position+8<=end){
                    uint tag=r.ReadUInt32(),len=r.ReadUInt32();
                    long next=r.BaseStream.Position+len+(len&1);
                    if(next>end+1||r.BaseStream.Position+len>end)return false;
                    if(tag==0x20746d66&&len>=16){
                        f.tag=r.ReadUInt16();f.channels=r.ReadUInt16();f.samples=r.ReadUInt32();f.bytesPerSecond=r.ReadUInt32();f.align=r.ReadUInt16();f.bits=r.ReadUInt16();f.extra=0;fmt=true;
                    }else if(tag==0x61746164&&len>0){pcm=r.ReadBytes((int)len);if(pcm.Length!=len)return false;}
                    if(fmt&&pcm!=null)break;
                    if(next>end)break;r.BaseStream.Position=next;
                }
                return fmt&&f.tag==1&&(f.channels==1||f.channels==2)&&f.samples>=8000&&f.samples<=192000&&
                    (f.bits==8||f.bits==16||f.bits==24||f.bits==32)&&f.align==f.channels*(f.bits/8)&&f.bytesPerSecond==f.samples*f.align&&pcm!=null&&pcm.Length%f.align==0;
            }
        }catch{return false;}
    }
    internal static bool IsPcm(string path){WaveFormat f;byte[] pcm;return ReadPcm(path,out f,out pcm);}
    static void CheckWave(uint error){
        if(error==0)return;
        var b=new StringBuilder(256);WaveError(error,b,(uint)b.Capacity);
        throw new InvalidOperationException("Ses çıkışı (waveOut): "+error+" "+b.ToString());
    }
    void PlayPcm(WaveFormat f,byte[] pcm){
        uint len=(uint)Marshal.SizeOf(typeof(WaveHeader));
        uint result=waveOutOpen(out wave,UInt32.MaxValue,ref f,IntPtr.Zero,IntPtr.Zero,0);
        if(result!=0){wave=IntPtr.Zero;CheckWave(result);}
        try{
            data=Marshal.AllocHGlobal(pcm.Length);Marshal.Copy(pcm,0,data,pcm.Length);
            header=Marshal.AllocHGlobal((int)len);
            var hdr=new WaveHeader{data=data,length=(uint)pcm.Length};
            Marshal.StructureToPtr(hdr,header,false);
            CheckWave(waveOutPrepareHeader(wave,header,len));prepared=true;
            CheckWave(waveOutWrite(wave,header,len));
        }catch{Stop();throw;}
    }
    void StopWave(){
        if(wave==IntPtr.Zero)return;
        try{
            if(waveOutReset(wave)!=0)return;
            if(prepared){
                if(waveOutUnprepareHeader(wave,header,(uint)Marshal.SizeOf(typeof(WaveHeader)))!=0)return;
                prepared=false;
            }
            if(waveOutClose(wave)!=0)return;wave=IntPtr.Zero;
            if(header!=IntPtr.Zero){Marshal.FreeHGlobal(header);header=IntPtr.Zero;}
            if(data!=IntPtr.Zero){Marshal.FreeHGlobal(data);data=IntPtr.Zero;}
        }catch{}
    }
    static string QuotePath(string path){
        string full=Path.GetFullPath(path);
        if(full.IndexOf('"')>=0||full.IndexOf('\r')>=0||full.IndexOf('\n')>=0)throw new IOException("Geçersiz ses dosyası yolu.");
        return "\""+full+"\"";
    }
    static void CheckedMci(string command){
        uint error=MciSend(command,null,0,IntPtr.Zero);
        if(error!=0){
            var b=new StringBuilder(256);MciError(error,b,b.Capacity);
            throw new InvalidOperationException("Windows ses oynatıcısı: "+error+" "+b.ToString());
        }
    }
    public string Play(string path){
        Stop();
        if(wave!=IntPtr.Zero)throw new InvalidOperationException("Önceki ses sürücüsü henüz kapanmadı.");
        if(!File.Exists(path))throw new FileNotFoundException("Ses dosyası bulunamadı.",path);
        string ext=Extension(path);string pcmError="";
        WaveFormat f;byte[] pcm;
        if(ext==".wav"&&ReadPcm(path,out f,out pcm)){
            try{PlayPcm(f,pcm);return "doğrudan waveOut";}catch(Exception ex){pcmError=ex.Message;if(wave!=IntPtr.Zero)throw;}
        }
        if(ext==".wav"&&PlaySoundNative(Path.GetFullPath(path),IntPtr.Zero,SndAsync|SndNoDefault|SndFilename))return "WinMM WAV";
        string type=ext==".wav"?"waveaudio":"MPEGVideo";
        try{
            CheckedMci("open "+QuotePath(path)+" type "+type+" alias "+Alias);mciOpen=true;
            CheckedMci("play "+Alias+" from 0");return "Windows MCI "+ext.Substring(1).ToUpperInvariant();
        }catch(Exception ex){Stop();throw new InvalidOperationException((pcmError.Length>0?pcmError+"; ":"")+ex.Message);}
    }
    public void Stop(){
        StopWave();
        try{PlaySoundNative(null,IntPtr.Zero,0);}catch{}
        if(mciOpen){try{MciSend("stop "+Alias,null,0,IntPtr.Zero);MciSend("close "+Alias,null,0,IntPtr.Zero);}catch{}mciOpen=false;}
    }
    public void Dispose(){Stop();}
}
sealed class AlertPopup:Form {
    readonly Label heading;
    readonly TextBox body;
    protected override bool ShowWithoutActivation {get{return true;}}
    public AlertPopup(string title,string text,bool severe){
        Text="Otomasyon Alarm";FormBorderStyle=FormBorderStyle.SizableToolWindow;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;Size=new Size(510,280);
        var area=Screen.PrimaryScreen.WorkingArea;Location=new Point(area.Right-Width-16,area.Top+16);BackColor=Color.White;
        heading=new Label{Text=title,Font=new Font("Segoe UI",14,FontStyle.Bold),ForeColor=severe?Color.Firebrick:Color.DarkOrange,Dock=DockStyle.Top,Height=42,Padding=new Padding(12,8,8,0)};
        body=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Text=text,Dock=DockStyle.Fill,Font=new Font("Segoe UI",10),BackColor=Color.White,BorderStyle=BorderStyle.None};
        var close=new Button{Text="Kapat (yalnızca bu bildirimi)",Dock=DockStyle.Bottom,Height=37};close.Click+=delegate{Close();};
        Controls.Add(body);Controls.Add(close);Controls.Add(heading);
    }
    public void Append(string title,string text,bool severe){
        heading.Text=title;if(severe)heading.ForeColor=Color.Firebrick;
        body.Text=text+"\n\n"+body.Text;
        if(body.Text.Length>45000)body.Text=body.Text.Substring(0,45000);
        body.SelectionStart=0;body.ScrollToCaret();TopMost=true;
        if(!Visible)Show();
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
            // Exact production reader traversal: non-row header, 100 newest-first rows,
            // only two anchor row texts on the second zero-offset enumeration.
            var full=new object[101];full[0]=null;
            for(int i=1;i<full.Length;i++)full[i]=i==1?next:i==100?old:com;
            int enumerations=0,rowReads=0;
            var parsed=NativeReader.ReadRows(100,101,()=>{enumerations++;return full;},item=>{rowReads++;return item as EventRow;},()=>101,()=>{},phase=>{});
            Check(parsed.Count==100&&parsed[0].Id==next.Id&&parsed[99].Id==old.Id&&enumerations==2&&rowReads==103,"single 100-row scan plus two anchors");
            bool raceRejected=false;enumerations=0;
            var shifted=(object[])full.Clone();shifted[1]=again;
            try{NativeReader.ReadRows(100,101,()=>++enumerations==1?full:shifted,item=>item as EventRow,()=>101,()=>{},phase=>{});}catch(NativeReader.ListChangedException){raceRejected=true;}
            Check(raceRejected,"same-size rolling list head change rejected");
            Check(NativeReader.CanRetryListChange(456,false)&&!NativeReader.CanRetryListChange(456,true)&&!NativeReader.CanRetryListChange(2000,false),"one fast retry only for list race");
            Check(Storage.Deserialize<Snapshot>(Storage.Serialize(new Snapshot{ListChanged=true,ReadMilliseconds=456})).ListChanged,"worker identifies list change");
            bool incompleteRejected=false;
            try{NativeReader.ReadRows(100,101,()=>full.Take(100).ToArray(),item=>item as EventRow,()=>101,()=>{},phase=>{});}catch(InvalidOperationException){incompleteRejected=true;}
            Check(incompleteRejected,"incomplete list rejected");
            bool changedCountRejected=false;
            try{NativeReader.ReadRows(100,101,()=>full,item=>item as EventRow,()=>100,()=>{},phase=>{});}catch(InvalidOperationException){changedCountRejected=true;}
            Check(changedCountRejected,"changing child count rejected");
            Check(NativeReader.ReadRows(0,0,()=>new object[0],item=>null,()=>0,()=>{},phase=>{}).Count==0,"empty list");
            Check(NativeReader.ReadBudgetSeconds<NativeReader.WorkerTimeoutSeconds&&NativeReader.PollSeconds>=45&&NativeReader.RetrySeconds>=90,"protective timings");
            var m=new Memory();
            Check(Rules.Apply(m,new List<EventRow>{old},t).Alerts.Count==0,"baseline silence");
            Check(Rules.Apply(m,new List<EventRow>{cleared,old},t.AddMinutes(1)).Alerts.Count==0,"clear silence");
            Check(Rules.Apply(m,new List<EventRow>{again,cleared,old},t.AddMinutes(2)).Alerts.Count==0,"same day recurrence");
            var r=Rules.Apply(m,new List<EventRow>{normal,next,again,cleared,old},t.AddMinutes(3));Check(r.Alerts.Count==1&&r.Alerts[0].Category=="Donma","distinct fault");
            Check(Rules.Apply(m,new List<EventRow>{com,normal,next,again,cleared,old},t.AddMinutes(4)).Alerts.Count==0,"out-of-scope communication muted");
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
            Check(important.Alerts.Count==6,"focused alarm count: "+important.Alerts.Count);
            Check(important.Alerts.Any(x=>Rules.FocusGroup(x.Module,x.Description)=="Elektrikli ısıtıcı"),"electric heater timeout and fault");
            Check(important.Alerts.Any(x=>Rules.FocusGroup(x.Module,x.Description)=="Egzoz fanı"),"exhaust fan");
            Check(m3.Log.Count==14&&m3.Log.Count(x=>Rules.Visible(m3,x,false))==6&&m3.Log.Count(x=>Rules.Visible(m3,x,true))==14,"filtered records retained, all view");
            Check(m3.Incidents.Values.Count(x=>Rules.Visible(m3,x,false))==6,"active filtered");
            Check(!Rules.Important(m3,"Arıza","KS-DEMO-01 IGK Pompa Arıza","DIGIN ON OCCURRED"),"explicit pump exclusion");
            foreach(string label in new[]{"CH-TM-DEMO Chiller Arıza","KULE-1 FAN-1 Arıza","GEN-01 Arıza","ABS CH-DEMO Alarm","HEX-TM-DEMO Alarm","AKT-1 Alarm","ACT-TM-DEMO Alarm","YANGIN HATTI BASINCI","KULLANIM SUYU DEPOSU","BJ-TM-DEMO Buhar Jen Alarm"}){
                Check(Rules.FocusGroup(label+" Arıza","DIGIN ON OCCURRED")=="Ana tesis","main plant alias: "+label);
            }
            Check(Rules.FocusGroup("DEMO ELK ISITICI","TIMEOUT")=="Kelime uyarısı","unstructured explicit heater timeout");
            Check(Rules.FocusGroup("KS-DEMO-01 Arıza","Automatic data recording OK")=="","fault named point routine not inferred");
            Check(Rules.FocusGroup("KS-DEMO-01 Arıza Yok","DIGIN ON OCCURRED")=="","negative state");
            m3.IncludeOther=true;Check(!Rules.Important(m3,"Arıza","KS-DEMO-01 Filtre Arıza","DIGIN ON OCCURRED"),"filter exclusion even with opt-in");
            m3.IncludeOther=false;m3.IncludeValues=true;
            Check(!Rules.Important(m3,"Yüksek değer","DEMO Ölçüm","HIGH VALUE OCCURRED"),"ordinary high value silent");
            Check(!Rules.Important(m3,"Düşük değer","DEMO Ölçüm","LOW VALUE OCCURRED"),"ordinary low value silent");
            Check(Rules.Important(m3,"Arıza","MH-K1-DEMO Neml-2 Arıza","DIGIN ON OCCURRED"),"explicit fault without equipment prefix");
            Check(!Rules.Important(m3,"Yüksek değer","KS-DEMO Filtre Kirlilik","HIGH VALUE OCCURRED"),"filter limit excluded");
            Check(!Rules.Important(m3,"Düşük değer","KS-DEMO IGK Pompa","LOW VALUE OCCURRED"),"IGK pump limit excluded");
            Check(Rules.Observed(m3,testRows,important,true).Count==6&&Rules.Observed(m3,testRows,important,false).Count==14,"current important and exact source view");
            var repeated=Rules.Apply(m3,testRows,t.AddMinutes(18));
            Check(repeated.Alerts.Count==0&&Rules.Observed(m3,testRows,repeated,true).Count==6&&Rules.Observed(m3,testRows,repeated,true).All(x=>x.Result.Contains("Önceden işlendi")),"already-known important records visible without repeat audio");
            var unknownFault=Sample("29 Aralık 2026 Salı 12:19:00","MH-K1-DEMO Neml-2 Arıza","DIGIN ON OCCURRED");
            var unknownHigh=Sample("29 Aralık 2026 Salı 12:19:01","DEMO Ölçüm","HIGH VALUE OCCURRED");
            var unknownLow=Sample("29 Aralık 2026 Salı 12:19:02","DEMO Ölçüm","LOW VALUE OCCURRED");
            var expandedRows=new[]{unknownLow,unknownHigh,unknownFault}.Concat(testRows).ToList();
            var expanded=Rules.Apply(m3,expandedRows,t.AddMinutes(19));
            Check(expanded.Alerts.Count==1&&Rules.Observed(m3,expandedRows,expanded,true).Count==7,"only explicit fault alerted, high/low silent");
            var m4=new Memory();Rules.Apply(m4,new List<EventRow>(),t);
            var wrong=Sample("29 Aralık 2026 Salı 15:42:00","MH-ZK-DEMO Üfleme V","HIGH VALUE OCCURRED");
            var reset=Sample("29 Aralık 2026 Salı 15:40:06","KS-DEMO ASP-2 ARIZA RESET","[Remote command by DEMO] W14 changed from Off to On");
            var asp=Sample("29 Aralık 2026 Salı 15:42:01","KS-DEMO ASP-2 Arıza","DIGIN ON OCCURRED");
            var bareAsp=Sample("29 Aralık 2026 Salı 15:42:02","KS-DEMO ASP-1","DIGIN ON OCCURRED");
            var normalAsp=Sample("29 Aralık 2026 Salı 15:42:03","KS-DEMO ASP-2 Start Stop","DIGIN ON OCCURRED");
            var limit=Sample("29 Aralık 2026 Salı 15:42:04","Ham Su Deposu","HIGH VALUE OCCURRED");
            var explicitAirflowFault=Sample("29 Aralık 2026 Salı 15:42:05","DEMO Üfleme V Arıza","HIGH VALUE OCCURRED");
            var airflowLow=Sample("29 Aralık 2026 Salı 15:42:06","MH-ZK-DEMO Emiş VA","LOW VALUE OCCURRED");
            var fixture=new List<EventRow>{airflowLow,explicitAirflowFault,limit,normalAsp,bareAsp,asp,wrong,reset};
            var actual=Rules.Apply(m4,fixture,t.AddHours(4));
            Check(actual.Alerts.Count==4,"aspirator and user-reported airflow exclusion: "+actual.Alerts.Count);
            Check(actual.Alerts.Any(e=>e.Module==asp.Module)&&actual.Alerts.Any(e=>e.Module==bareAsp.Module)&&!actual.Alerts.Any(e=>e.Module==wrong.Module||e.Module==normalAsp.Module||e.Module==airflowLow.Module),"exact rejected and expected alarm events");
            Check(Rules.Scope(wrong)=="Hariç: üfleme/emiş debisi"&&Rules.Kind(reset)=="keyword","read audit explains airflow and reset");
            Check(!Rules.Important(m4,"Yüksek değer","Ham Su Deposu","HIGH VALUE OCCURRED"),"ordinary tank threshold silent until dedicated percent rule");
            Check(!Rules.Important(m4,"Düşük değer","YANGIN HATTI BASINCI","LOW VALUE OCCURRED"),"plant label does not turn value into fault");
            Check(Rules.Important(m4,"Arıza","KS-DEMO ASP-2 Arıza","LOW VALUE OCCURRED"),"explicit fault point survives numeric encoding");
            Check(Rules.Scope(unknownLow)=="Sessiz: HIGH/LOW ölçümü","generic low value reason visible");
            Check(Rules.TestAlarm(t).Alerts.Count==1&&Rules.TestAlarm(t).Alerts[0].Module.Contains("ASP-2"),"isolated aspirator alarm pipeline test");
            var priorityRows=new List<EventRow>{
                Sample("29 Aralık 2026 Salı 15:46:00","KS-DEMO VANT-1 Alarm","DIGIN ON OCCURRED"),
                Sample("29 Aralık 2026 Salı 15:46:01","KS-DEMO ASP-2 FK Alarm","DIGIN ON OCCURRED"),
                Sample("29 Aralık 2026 Salı 15:46:02","KS-DEMO VANT1 FK","DIGIN ON OCCURRED"),
                Sample("29 Aralık 2026 Salı 15:46:03","KS-DEMO Donma-Donma Alarmı","DIGIN ON OCCURRED"),
                Sample("29 Aralık 2026 Salı 15:46:04","KS-DEMO ELK ISITICI Alarm","DIGIN ON OCCURRED"),
                Sample("29 Aralık 2026 Salı 15:46:05","KS-DEMO ASP-1 FK Feedback","HIGH VALUE OCCURRED"),
                Sample("29 Aralık 2026 Salı 15:46:06","KS-DEMO VANT-1 FK Hatası","DIGIN ON OCCURRED"),
                Sample("29 Aralık 2026 Salı 15:46:07","KS-DEMO EH1 Timeout","DIGIN ON OCCURRED")
            };
            var m5=new Memory();Rules.Apply(m5,new List<EventRow>(),t);
            var priorities=Rules.Apply(m5,priorityRows,t.AddHours(4));
            Check(priorities.Alerts.Count==7&&priorities.Alerts.All(x=>!x.Module.Contains("Feedback")),"ASP VANT FK frost heater priority and silent feedback");
            Check(Rules.FocusGroup(priorityRows[2].Module,priorityRows[2].Description)=="FK alarmı","bare fan FK digital alarm");
            Check(Rules.Scope(priorityRows[5])=="Hariç: FK geri besleme","FK feedback measurement excluded");
            // A fan reset has a separate word notice but never confirms or clears a fault.
            // Only a distinct real subsequent OCCURRED for the same fan bypasses daily silence.
            var m6=new Memory();Rules.Apply(m6,new List<EventRow>(),t);
            var feed=new List<EventRow>();int minute=0;
            Func<EventRow,Result> ingest=ev=>{feed.Insert(0,ev);return Rules.Apply(m6,feed,t.AddMinutes(++minute));};
            var firstAsp=Sample("2026-12-29 12:00:01","KS-DEMO ASP-2 Arıza","DIGIN ON OCCURRED");
            var firstVant=Sample("2026-12-29 12:00:02","KS-DEMO VANT-2 FK Alarm","DIGIN ON OCCURRED");
            var otherController=Sample("2026-12-29 12:00:03","KS-DEMO ASP-2 Arıza","DIGIN ON OCCURRED");otherController.Controller="Other demo controller";
            Check(ingest(firstAsp).Alerts.Count==1&&ingest(firstVant).Alerts.Count==1&&ingest(otherController).Alerts.Count==1,"initial distinct fan alerts");
            Check(ingest(Sample("2026-12-29 12:00:04","KS-DEMO ASP-2 Arıza","DIGIN ON OCCURRED")).Alerts.Count==0,"ongoing fan duplicate silent");
            var resetAsp=Sample("2026-12-29 12:00:05","KS-DEMO ASP-2 ARIZA RESET","[Remote command by DEMO] W14 changed from Off to On");
            var resetResult=ingest(resetAsp);
            Check(resetResult.Alerts.Count==1&&m6.Incidents[Rules.Key(firstAsp)].Active&&m6.FanResets.Count==1&&resetResult.Decisions[resetAsp.Id].Contains("yeni arıza bekleniyor"),"reset keyword alerts and rearms without clearing existing fault");
            Check(Rules.Apply(m6,feed,t.AddMinutes(++minute)).Alerts.Count==0,"historical alarm visible after reset does not re-alert");
            string rearmFile=Path.Combine(dir,"rearm.json");Storage.Save(rearmFile,m6);m6=Storage.Load(rearmFile);
            Check(ingest(Sample("2026-12-29 12:00:06","KS-DEMO VANT-2 FK Alarm","DIGIN ON OCCURRED")).Alerts.Count==0,"asp reset cannot rearm vant");
            var otherAgain=Sample("2026-12-29 12:00:07","KS-DEMO ASP-2 Arıza","DIGIN ON OCCURRED");otherAgain.Controller="Other demo controller";
            Check(ingest(otherAgain).Alerts.Count==0,"asp reset cannot rearm other controller");
            var reFault=ingest(Sample("2026-12-29 12:00:08","KS-DEMO ASP-2 Arıza","DIGIN ON OCCURRED"));
            Check(reFault.Alerts.Count==1&&reFault.Alerts[0].Result=="Reset sonrası yeniden alarm","same-day re-fault after persisted reset");
            Check(ingest(Sample("2026-12-29 12:00:09","KS-DEMO ASP-2 Arıza","DIGIN ON OCCURRED")).Alerts.Count==0,"one-shot reset consumed");
            Check(ingest(Sample("2026-12-29 12:00:10","KS-DEMO ASP-2 Arıza","DIGIN ON CLEARED")).Alerts.Count==0,"fan clearance silent");
            var afterClear=ingest(Sample("2026-12-29 12:00:11","KS-DEMO ASP-2 Arıza","DIGIN ON OCCURRED"));
            Check(afterClear.Alerts.Count==1&&afterClear.Alerts[0].Result=="Düzeldikten sonra yeniden alarm","same-day real clearance rearms fan");
            Check(ingest(Sample("2026-12-29 12:00:12","KS-DEMO VNT-2 ARIZA RESET","[Remote command by DEMO] W14 changed from Off to On")).Alerts.Count==1,"first vant reset keyword notice");
            Check(ingest(Sample("2026-12-29 12:00:13","KS-DEMO VANT-2 FK Alarm","DIGIN ON OCCURRED")).Alerts.Count==1,"VNT/VANT aliases and FK alarm rearmed");
            Check(ingest(Sample("2026-12-29 12:00:14","KS-DEMO VANT-2 FK Alarm","DIGIN ON OCCURRED")).Alerts.Count==0,"rearmed vant does not repeat");
            // The generic same-day rule is not relaxed for other equipment.
            Check(ingest(Sample("2026-12-29 12:00:15","KS-DEMO Donma","DIGIN ON OCCURRED")).Alerts.Count==1,"first nonfan fault");
            Check(ingest(Sample("2026-12-29 12:00:16","KS-DEMO Donma","DIGIN ON CLEARED")).Alerts.Count==0,"nonfan cleared");
            Check(ingest(Sample("2026-12-29 12:00:17","KS-DEMO Donma","DIGIN ON OCCURRED")).Alerts.Count==0,"nonfan same-day rule preserved");
            // Alternative real-world fan notation shares the reset identity, but remains a distinct FK fault point.
            Check(ingest(Sample("2026-12-29 12:00:18","KS-DEMO Asp. F2 FK Arıza","DIGIN ON OCCURRED")).Alerts.Count==1,"named FK fault initially alerted");
            Check(ingest(Sample("2026-12-29 12:00:19","KS-DEMO ASP-2 ARIZA RESET","[Remote command by DEMO] W14 changed from Off to On")).Alerts.Count==0,"second reset silent");
            Check(ingest(Sample("2026-12-29 12:00:20","KS-DEMO Asp. F2 FK Arıza","DIGIN ON OCCURRED")).Alerts.Count==1,"ASP. F2 and ASP-2 reset aliases");
            Check(ingest(Sample("2026-12-29 12:00:21","KS-DEMO Asp. F2 FK Arıza","DIGIN ON OCCURRED")).Alerts.Count==0,"second alias fault remains one-shot");
            // Regression: identical device-time and description can be separate arrival records.
            var m7=new Memory();
            var identicalOn=Sample("2026-12-29 12:00:00","KS-DEMO ASP-2 Arıza","DIGIN ON OCCURRED");
            var identicalClear=Sample("2026-12-29 12:00:00","KS-DEMO ASP-2 Arıza","DIGIN ON CLEARED");
            var identicalReset=Sample("2026-12-29 12:00:05","KS-DEMO ASP-2 ARIZA RESET","[Remote command by DEMO] W14 changed from Off to On");
            var rolling=new List<EventRow>{com2,com,normal};
            Rules.Apply(m7,rolling,t);
            Func<EventRow,Result> append=ev=>{rolling.Insert(0,ev);return Rules.Apply(m7,rolling,t.AddMinutes(30));};
            Check(append(identicalOn).Alerts.Count==1,"initial repeated-minute fixture alert");
            Check(append(identicalReset).Alerts.Count==1,"first reset keyword notice");
            Check(append(identicalOn).Alerts.Count==1,"identical timestamp after reset recognized as new arrival");
            Check(Rules.Apply(m7,rolling,t.AddMinutes(31)).Alerts.Count==0,"unchanged rolling list does not replay");
            Check(append(identicalOn).Alerts.Count==0,"new identical occurrence without reset stays silent");
            Check(append(identicalReset).Alerts.Count==0,"second identical reset command remains silent");
            var sameMinute=append(identicalOn);
            Check(sameMinute.Alerts.Count==1&&sameMinute.RowDecisions[0].Contains("Reset sonrası")&&sameMinute.RowDecisions[2].Contains("Önceden işlendi"),"same-minute reset generation is one shot, identifies exact new row");
            Check(append(identicalClear).Alerts.Count==0&&append(identicalOn).Alerts.Count==1,"identical event after clearance alerts");
            Check(append(identicalClear).Alerts.Count==0&&append(identicalOn).Alerts.Count==1,"second identical clearance re-arms");
            Check(Rules.Apply(m7,rolling,t.AddMinutes(32)).Alerts.Count==0,"repeated known minute never echoes");
            Check(Rules.ConfirmedNewPrefix(new List<string>{"a","b","c"},new List<string>{"x","b","y"})==0,"no trustworthy overlap never replays");
            Check(Rules.ConfirmedNewPrefix(new List<string>{"a","b","c","d"},new List<string>{"z","a","b","c"})==1,"full rolling window with head insertion");
            Check(Rules.ConfirmedNewPrefix(new List<string>{"a","b","c"},new List<string>{"a","b","c"})==0,"identical snapshot no arrivals");
            // 0.5.2 accepted source-confirmed OCCURRED even with an unfamiliar point name.
            // Regression: do not require an equipment prefix or a guessed suffix.
            var m8=new Memory();Rules.Apply(m8,new List<EventRow>(),t);
            var broadRows=new List<EventRow>{
                Sample("2026-12-29 12:20:01","KS-DEMO ASP-2 EL","DIGIN ON OCCURRED"),
                Sample("2026-12-29 12:20:02","KS-DEMO VANT-3 F2","DIGIN OFF OCCURRED"),
                Sample("2026-12-29 12:20:03","DEMO-POINT-44","DIGIN ON OCCURRED"),
                Sample("2026-12-29 12:20:04","DEMO-POINT-45","CUSTOM OCCURRED"),
                Sample("2026-12-29 12:20:05","EF-DEMO-03 X","DIGIN ON OCCURRED"),
                Sample("2026-12-29 12:20:06","KS-DEMO ASP-2 FK Feedback","DIGIN ON OCCURRED"),
                Sample("2026-12-29 12:20:07","KS-DEMO ASP-2 Start Stop","DIGIN ON OCCURRED"),
                Sample("2026-12-29 12:20:08","DEMO-POINT-46","HIGH VALUE OCCURRED"),
                Sample("2026-12-29 12:20:09","KS-DEMO Filtre Kirlilik","DIGIN ON OCCURRED"),
                Sample("2026-12-29 12:20:10","KS-DEMO IGK Pompa","DIGIN ON OCCURRED"),
                Sample("2026-12-29 12:20:11","963 Supervisor","Internetwork DEMO Deaf Ethernet Node OCCURRED")
            };
            var restored=Rules.Apply(m8,broadRows,t.AddMinutes(21));
            Check(restored.Alerts.Count==5&&restored.Alerts.All(x=>broadRows.Take(5).Any(y=>y.Module==x.Module)),"original confirmed alarm coverage, nuisance exceptions only");
            Check(Rules.Apply(m8,broadRows,t.AddMinutes(22)).Alerts.Count==0,"no historical replay after profile change");
            var priorFiltered=new Memory();Rules.Apply(priorFiltered,new List<EventRow>(),t);
            var earlier=Sample("2026-12-29 12:19:00","KS-DEMO ASP-9 EL","DIGIN ON OCCURRED");
            // Emulate a 0.6.1 saved incident that was made active without ever notifying.
            Rules.Apply(priorFiltered,new List<EventRow>{earlier},t.AddMinutes(19));
            priorFiltered.Incidents[Rules.Key(earlier)].LastAudibleDay=null;
            priorFiltered.Log[0].Result="Belirlenen kapsam dışı — sessiz";
            Check(Rules.Apply(priorFiltered,new List<EventRow>{earlier},t.AddMinutes(20)).Alerts.Count==0,"old filtered event remains silent");
            var fresh=Sample("2026-12-29 12:21:00","KS-DEMO ASP-9 EL","DIGIN ON OCCURRED");
            Check(Rules.Apply(priorFiltered,new List<EventRow>{fresh,earlier},t.AddMinutes(21)).Alerts.Count==1,"new arrival previously filtered can alert");
            Check(Rules.Apply(priorFiltered,new List<EventRow>{fresh,earlier},t.AddMinutes(22)).Alerts.Count==0,"recovered event alerts once");
            // Direct regression for the screenshot: DONMA RESET + remote command,
            // without OCCURRED, must produce a first-seen keyword notification.
            var kMem=new Memory();Rules.Apply(kMem,new List<EventRow>(),t);
            var frostReset=Sample("2026-12-29 17:03:48","KS-DEMO DONMA RESET","[Remote command by DEMO] W14 changed from Off to On");
            var reverseReset=Sample("2026-12-29 17:03:47","KS-DEMO DONMA RESET","[Remote command by DEMO] W14 changed from On to Off");
            Check(Rules.Apply(kMem,new List<EventRow>{reverseReset},t.AddHours(5)).Alerts.Count==0,"reverse transition stays silent before any positive transition");
            var k1=Rules.Apply(kMem,new List<EventRow>{frostReset,reverseReset},t.AddHours(5));
            Check(k1.Alerts.Count==1&&k1.Alerts[0].Category=="Kelime uyarısı: Donma"&&Rules.Observed(kMem,new List<EventRow>{frostReset},k1,true).Count==1,"screenshot reset alerts without OCCURRED");
            Check(kMem.Incidents.Values.All(x=>!x.Active),"keyword/reset is not a confirmed active fault");
            var kFile=Path.Combine(dir,"keyword.json");Storage.Save(kFile,kMem);kMem=Storage.Load(kFile);
            Check(Rules.Apply(kMem,new List<EventRow>{frostReset},t.AddHours(5).AddMinutes(1)).Alerts.Count==0,"same keyword row stays silent after restart");
            var frostAgain=Sample("2026-12-29 17:05:00","KS-DEMO DONMA RESET","[Remote command by DEMO] W14 changed from Off to On again");
            Check(Rules.Apply(kMem,new List<EventRow>{frostAgain,frostReset},t.AddHours(5).AddMinutes(2)).Alerts.Count==0,"same reset label same day quiet despite different command");
            var labelOnly=Sample("2026-12-29 17:05:01","KS-DEMO ASP-4 Arıza","Digital input status");
            var descOnly=Sample("2026-12-29 17:05:02","DEMO NOKTA","Donma alarmı");
            var notFault=Sample("2026-12-29 17:05:03","KS-DEMO ARIZA YOK","Digital input status");
            var filteredFault=Sample("2026-12-29 17:05:04","KS-DEMO Filtre Kirlilik Arıza","Digital input status");
            var justCleared=Sample("2026-12-29 17:05:05","KS-DEMO Donma","DIGIN ON CLEARED");
            var normalValue=Sample("2026-12-29 17:05:06","KS-DEMO Emiş Bası","LOW VALUE OCCURRED");
            var reverseNew=Sample("2026-12-29 17:05:07","KS-DEMO ASP-6 ARIZA RESET","[Remote command by DEMO] W14 changed from On to Off");
            var ambiguousCommand=Sample("2026-12-29 17:05:08","KS-DEMO DONMA RESET","[Remote command by DEMO] Write");
            var kRows=new[]{ambiguousCommand,reverseNew,normalValue,justCleared,filteredFault,notFault,descOnly,labelOnly,frostAgain,frostReset}.ToList();
            var k2=Rules.Apply(kMem,kRows,t.AddHours(5).AddMinutes(3));
            Check(k2.Alerts.Count==2&&k2.Alerts.Any(x=>x.Module==labelOnly.Module)&&k2.Alerts.Any(x=>x.Module==descOnly.Module),"keyword in name or description, no reverse/ambiguous command, clearance, ordinary limit or nuisance alert");
            var baselineKeyword=new Memory();
            Check(Rules.Apply(baselineKeyword,new List<EventRow>{frostReset},t.AddHours(5)).Alerts.Count==0,"initial keyword baseline silent");
            Check(Rules.Apply(baselineKeyword,new List<EventRow>{frostAgain,frostReset},t.AddHours(5).AddMinutes(1)).Alerts.Count==0,"initial keyword does not repeat same day");
            // Exact main-screen equipment families: a plain ARIZA word alone
            // is sufficient, including an OFF->ON source event. No DONMA required.
            var plantMem=new Memory();Rules.Apply(plantMem,new List<EventRow>(),t);
            var plantLabels=new[]{"KAZAN-1","CHILLER-1","KULE-1 FAN-1","GEN-01","GEN-02","ABS CH-THM-6","HEX-TM-3.1","AKT-1","HAM SU DEPOSU"};
            var plantRows=plantLabels.Select((label,i)=>Sample("2026-12-29 17:10:"+i.ToString("00"),label,"Arıza")).ToList();
            for(int i=0;i<plantLabels.Length;i++)plantRows.Add(Sample("2026-12-29 17:11:"+i.ToString("00"),plantLabels[i]+" Arıza Yok","DIGIN ON OCCURRED"));
            plantRows.Add(Sample("2026-12-29 17:12:00","GEN-03 Arıza","[Remote command by DEMO] W14 changed from Off to On"));
            plantRows.Add(Sample("2026-12-29 17:12:01","CHILLER-9 Arıza","[Remote command by DEMO] W14 changed from On to Off"));
            plantRows.Add(Sample("2026-12-29 17:12:02","KAZAN-9 Çıkış Sıcaklığı","LOW VALUE OCCURRED"));
            var plantResult=Rules.Apply(plantMem,plantRows,t.AddHours(5).AddMinutes(12));
            Check(plantResult.Alerts.Count==plantLabels.Length+1&&plantResult.Alerts.All(x=>x.Category=="Kelime uyarısı: Arıza"),"main plant ARIZA alone, no ARIZA YOK or reverse or ordinary low");
            Check(Rules.Apply(plantMem,plantRows,t.AddHours(5).AddMinutes(13)).Alerts.Count==0,"main plant keyword repeat stays silent");
            var heatMem=new Memory();Rules.Apply(heatMem,new List<EventRow>(),t);
            var heatRows=new List<EventRow>{
                Sample("2026-12-29 17:14:01","KS-DEMO ELK ISITICI ALARM","[Remote command by DEMO] W14 changed from Off to On"),
                Sample("2026-12-29 17:14:02","EH-01 TIMEOUT","[Remote command by DEMO] W14 changed from Off to On"),
                Sample("2026-12-29 17:14:03","ELEKTRİKLİ ISITICI-02 ARIZA","Digital input status"),
                Sample("2026-12-29 17:14:04","KS-DEMO ASP-1 ALARM","[Remote command by DEMO] W14 changed from Off to On"),
                Sample("2026-12-29 17:14:05","KS-DEMO VANT-2 FK","[Remote command by DEMO] W14 changed from Off to On"),
                Sample("2026-12-29 17:14:06","EF-DEMO-01 ALARM","Digital input status"),
                Sample("2026-12-29 17:14:07","EH-02 ALARM","[Remote command by DEMO] W14 changed from On to Off"),
                Sample("2026-12-29 17:14:08","EH-03 ALARM YOK","Digital input status"),
                Sample("2026-12-29 17:14:09","KS-DEMO FILTRE ALARM","[Remote command by DEMO] W14 changed from Off to On"),
                Sample("2026-12-29 17:14:10","KS-DEMO ASP-1 FK Feedback","[Remote command by DEMO] W14 changed from Off to On"),
                Sample("2026-12-29 17:14:11","EH-04 ALARM SET","[Remote command by DEMO] W14 changed from Off to On"),
                Sample("2026-12-29 17:14:12","KS-DEMO ELK ISITICI START STOP","[Remote command by DEMO] W14 changed from Off to On")
            };
            var heatResult=Rules.Apply(heatMem,heatRows,t.AddHours(5).AddMinutes(14));
            Check(heatResult.Alerts.Count==6&&heatResult.Alerts.All(x=>heatRows.Take(6).Any(y=>x.Module==y.Module)),"heater ALARM/TIMEOUT/ARIZA and selected fan/FK/exhaust words, routine excluded");
            Check(Rules.Apply(heatMem,heatRows,t.AddHours(5).AddMinutes(15)).Alerts.Count==0,"heater and fan keyword repeats muted");
            m3.SoundPath="demo.wav";m3.SoundName="Demo.wav";
            Storage.Save(file,m3);var read=Storage.Load(file);
            Check(read.IncludeValues&&!read.IncludeCommunication&&!read.ReviewSound&&read.SoundName=="Demo.wav"&&read.SoundPath=="demo.wav","settings persistence");
            var legacy=Storage.Deserialize<Memory>("{\"Version\":1,\"FilterVersion\":1,\"IncludeValues\":true,\"IncludeCommunication\":true,\"ReviewSound\":true}");Rules.EnsureFilters(legacy);
            Check(legacy.FilterVersion==3&&!legacy.IncludeValues&&!legacy.IncludeCommunication&&!legacy.ReviewSound&&!legacy.IncludeOther,"legacy filter migration");
            string built=AlarmAudio.Builtin(dir,0);
            Check(File.Exists(built)&&AlarmAudio.IsPcm(built),"built-in playable PCM WAV");
            Check(!Rules.Important(m3,"Haberleşme","DEMO Supervisor","Internetwork DEMO Deaf Ethernet Node"),"unrelated communication suppressed");
            Check(Rules.FocusGroup("EF-DEMO-03","DIGIN ON OCCURRED")=="Egzoz fanı","bare fan configured alarm");
            Check(Rules.FocusGroup("EF-DEMO-03 Start Stop","DIGIN ON OCCURRED")=="","routine fan signal excluded");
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
