using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Media;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly:System.Reflection.AssemblyTitle("Otomasyon Alarm • Ekran Takip")]
[assembly:System.Reflection.AssemblyVersion("0.8.4.0")]
namespace AlarmMonitor {
internal sealed class SettingsForm:Form {
    readonly NumericUpDown interval=new NumericUpDown{Minimum=10,Maximum=300},stale=new NumericUpDown{Minimum=0,Maximum=120};
    readonly CheckBox background=new CheckBox{Text="Kapalı olmayan arka plan penceresinin görüntüsünü dene (doğrulanmalı)",AutoSize=true},startup=new CheckBox{Text="Windows oturumu açıldığında izle",AutoSize=true};
    readonly TextBox fault=new TextBox(),tank=new TextBox(),health=new TextBox(),heater=new TextBox();
    public Config Config;
    public SettingsForm(Config cfg){
        Config=Store.Copy(cfg);Text="Ayarlar";Size=new Size(760,490);MinimumSize=new Size(680,440);Font=new Font("Segoe UI",10);StartPosition=FormStartPosition.CenterParent;
        interval.Value=Math.Max(10,Math.Min(300,cfg.Interval));stale.Value=Math.Max(0,Math.Min(120,cfg.StaleMinutes));background.Checked=cfg.Background;startup.Checked=cfg.Startup;
        fault.Text=cfg.FaultSound;tank.Text=cfg.TankSound;health.Text=cfg.HealthSound;heater.Text=cfg.HeaterSound;
        var f=Ui.Fields(2);Ui.Field(f,"Tarama aralığı (sn)",interval);Ui.Field(f,"Değişmeyen ekran (dk; 0 kapalı)",stale);Ui.Field(f,"Arka plan görüntüsü",background);Ui.Field(f,"Otomatik başlat",startup);
        Ui.Field(f,"Ekipman sesi",SoundRow(fault,"fault"));Ui.Field(f,"Isıtıcı sıcaklık alarmı",SoundRow(heater,"heater"));Ui.Field(f,"Depo sesi",SoundRow(tank,"tank"));Ui.Field(f,"İzleme hatası sesi",SoundRow(health,"health"));
        var buttons=Ui.Buttons(Ui.Button("Kaydet",delegate{Config.Interval=(int)interval.Value;Config.StaleMinutes=(int)stale.Value;Config.Background=background.Checked;Config.Startup=startup.Checked;Config.FaultSound=fault.Text;Config.TankSound=tank.Text;Config.HealthSound=health.Text;Config.HeaterSound=heater.Text;DialogResult=DialogResult.OK;Close();}),Ui.Button("Vazgeç",delegate{Close();}));buttons.Dock=DockStyle.Bottom;
        Controls.Add(f);Controls.Add(buttons);
    }
    Control SoundRow(TextBox box,string kind){
        var p=new TableLayoutPanel{Dock=DockStyle.Top,ColumnCount=3,AutoSize=true};p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));p.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));p.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        box.Dock=DockStyle.Fill;p.Controls.Add(box,0,0);p.Controls.Add(Ui.Button("Seç",delegate{using(var d=new OpenFileDialog{Filter="Ses (*.wav;*.mp3)|*.wav;*.mp3"})if(d.ShowDialog(this)==DialogResult.OK)box.Text=d.FileName;}),1,0);
        p.Controls.Add(Ui.Button("Dinle",delegate{Audio.Play(kind,box.Text);}),2,0);return p;
    }
}
internal static class Audio {
    public static void Stop(){Native.mciSendString("close OAalarm",null,0,IntPtr.Zero);}
    public static void Play(string kind,string file){
        Stop();
        if(!String.IsNullOrWhiteSpace(file)&&File.Exists(file)&&(Path.GetExtension(file).Equals(".wav",StringComparison.OrdinalIgnoreCase)||Path.GetExtension(file).Equals(".mp3",StringComparison.OrdinalIgnoreCase))){
            if(Native.mciSendString("open \""+file+"\" alias OAalarm",null,0,IntPtr.Zero)==0&&Native.mciSendString("play OAalarm",null,0,IntPtr.Zero)==0)return;
        }
        if(kind=="tank")SystemSounds.Exclamation.Play();else if(kind=="health")SystemSounds.Asterisk.Play();else SystemSounds.Hand.Play();
    }
}
internal sealed class LiveRule {
    public string Candidate="";public int Count;public string Current="Henüz okunmadı";public string Text="";public string Last="";public bool Quality;
}
internal sealed class LivePage {
    public string Fingerprint;public DateTime Changed;public string Issue="Henüz taranmadı";public bool HealthPending;public string Last="";
}
internal sealed class RowKey {public string PageId;public string RuleId;}
internal sealed class MainForm:Form {
    Config config;Memory memory;
    readonly Dictionary<string,LiveRule> live=new Dictionary<string,LiveRule>();
    readonly Dictionary<string,LivePage> pages=new Dictionary<string,LivePage>();
    readonly ListView list=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,GridLines=true,HideSelection=false,MultiSelect=false};
    readonly Label title=new Label{AutoSize=true,Font=new Font("Segoe UI",19,FontStyle.Bold)};
    readonly Label status=new Label{AutoSize=true,MaximumSize=new Size(1120,0)};
    readonly ComboBox pageChoice=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=255};
    readonly Button start,stop,add,edit,copy,remove,settings,tour,bridge;
    readonly System.Windows.Forms.Timer tick=new System.Windows.Forms.Timer{Interval=1000},sound=new System.Windows.Forms.Timer{Interval=4000};
    readonly NotifyIcon tray=new NotifyIcon{Icon=SystemIcons.Information,Text="Otomasyon Alarm",Visible=true};
    BackgroundWorker scanning;bool running,exit,storageOK=true,storageFault;int generation;DateTime next,scanStarted;bool scanStalled;
    readonly Queue<string> pendingSounds=new Queue<string>();
    public MainForm(bool auto){
        Text="Otomasyon Alarm • Doğrudan Şema Takip 0.8.4";Size=new Size(1200,700);MinimumSize=new Size(780,480);Font=new Font("Segoe UI",10);StartPosition=FormStartPosition.CenterScreen;
        try{config=Store.Load<Config>(Store.ConfigFile);memory=Store.Load<Memory>(Store.MemoryFile);if(config.Pages==null||memory.Alarms==null)throw new IOException("Ayar veya hafıza biçimi geçersiz.");}
        catch(Exception ex){config=new Config();memory=new Memory();storageOK=false;MessageBox.Show("Ayar/hafıza açılamadı. Kayıtlar ezilmeyecek.\r\n"+ex.Message,"Otomasyon Alarm",MessageBoxButtons.OK,MessageBoxIcon.Error);}
        title.Text="TMS • Doğrudan ekipman şeması izleme";
        var header=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(10),BackColor=Color.FromArgb(228,238,247)};
        header.Controls.Add(title);header.Controls.Add(status);
        start=Ui.Button("İzlemeyi başlat",delegate{StartMonitoring();});stop=Ui.Button("Duraklat",delegate{Pause();});
        add=Ui.Button("Sayfa ekle",delegate{EditPage(null);});edit=Ui.Button("Sayfayı düzenle",delegate{var p=pageChoice.SelectedItem as Page;if(p!=null)EditPage(p);});
        copy=Ui.Button("Sayfayı kopyala",delegate{CopyPage();});
        remove=Ui.Button("Sayfayı kaldır",delegate{RemovePage();});
        settings=Ui.Button("Ayarlar",delegate{EditSettings();});
        tour=Ui.Button("Explorer turu",delegate{
            try{using(var d=new TourForm(Store.Copy(config)))d.ShowDialog(this);}catch(Exception ex){MessageBox.Show(this,ex.Message,"Tur açılamadı");}
        });
        tour.BackColor=Color.FromArgb(203,233,248);tour.UseVisualStyleBackColor=false;
        bridge=Ui.Button("Otomatik keşif • Explorer",delegate{
            try{using(var d=new AutoForm(Store.Copy(config)))d.ShowDialog(this);Close();}catch(Exception ex){MessageBox.Show(this,ex.Message,"Otomatik Explorer");}
        });
        bridge.BackColor=Color.FromArgb(203,233,248);bridge.UseVisualStyleBackColor=false;
        var toolbar=Ui.Buttons(Ui.Button("Java uyumluluk testi",delegate{if(running||scanning!=null){MessageBox.Show(this,"Tanılama için önce izlemeyi duraklatın.");return;}using(var d=new JabDiagnosticForm(IntPtr.Zero))d.ShowDialog(this);}),bridge,Ui.Button("Elle şablon",delegate{if(running||scanning!=null)return;try{using(var d=new BridgeForm(Store.Copy(config)))d.ShowDialog(this);Close();}catch(Exception ex){MessageBox.Show(this,ex.Message,"Explorer Köprüsü");}}),tour,start,stop,Ui.Button("Seçili alarmı onayla",delegate{Acknowledge(false);}),Ui.Button("Tümünü onayla",delegate{Acknowledge(true);}),settings,Ui.Button("Geçmiş",delegate{OpenHistory();}),Ui.Button("Gizle",delegate{HideToTray();}));
        var profileBar=Ui.Buttons(Ui.Label("Sayfalar"),pageChoice,add,edit,copy,remove); 
        list.Columns.Add("Sayfa",180);list.Columns.Add("Ekipman / izleme",230);list.Columns.Add("Son değer",145);list.Columns.Add("Anlık okuma",155);list.Columns.Add("Alarm hafızası",185);list.Columns.Add("Son geçerli okuma",160);
        var foot=new Label{Dock=DockStyle.Bottom,AutoSize=true,Text="Yardımcı izleme: Ana otomasyon ve personel kontrolleri devam etmeli. Okunamayan sayfa/alan normal değildir.",ForeColor=Color.DarkSlateGray,Padding=new Padding(8)};
        Controls.Add(list);Controls.Add(foot);Controls.Add(profileBar);Controls.Add(toolbar);Controls.Add(header);
        var menu=new ContextMenuStrip();menu.Items.Add("Göster",null,delegate{ShowFromTray();});menu.Items.Add("İzlemeyi başlat",null,delegate{ShowFromTray();StartMonitoring();});menu.Items.Add("Duraklat",null,delegate{Pause();});menu.Items.Add("Çıkış",null,delegate{exit=true;Close();});tray.ContextMenuStrip=menu;tray.DoubleClick+=delegate{ShowFromTray();};
        tick.Tick+=delegate{
            if(running&&scanning==null&&DateTime.UtcNow>=next)LaunchSweep();
            else if(running&&scanning!=null&&!scanStalled&&(DateTime.UtcNow-scanStarted).TotalSeconds>Math.Max(60,config.Interval*4)){
                scanStalled=true;
                foreach(var p in config.Pages){
                    SetHealth(p,"TARAMA GECİKMESİ: Güncellik doğrulanamıyor");
                    foreach(var r in p.Rules){var l=L(r.Id);l.Quality=false;l.Current="Tarama gecikti";}
                }
                Render();SoundTick();
            }
        };tick.Start();
        sound.Tick+=delegate{SoundTick();};sound.Start();
        // Normal minimize retains the taskbar. Explicit Hide is also recoverable from tray.
        FormClosing+=delegate(object sender,FormClosingEventArgs e){running=false;generation++;tick.Stop();sound.Stop();Audio.Stop();tray.Visible=false;tray.Dispose();};
        Shown+=delegate{if(auto){StartMonitoring();if(running)HideToTray();}};
        ReloadProfiles();Render();
    }
    LiveRule L(string id){LiveRule v;if(!live.TryGetValue(id,out v)){v=new LiveRule();live.Add(id,v);}return v;}
    LivePage P(string id){LivePage v;if(!pages.TryGetValue(id,out v)){v=new LivePage();pages.Add(id,v);}return v;}
    void ReloadProfiles(){pageChoice.Items.Clear();foreach(Page p in config.Pages)pageChoice.Items.Add(p);if(pageChoice.Items.Count>0)pageChoice.SelectedIndex=0;Render();}
    void Render(){
        string selected=null;if(list.SelectedItems.Count>0){var k=list.SelectedItems[0].Tag as RowKey;if(k!=null)selected=k.PageId+"/"+k.RuleId;}
        list.BeginUpdate();list.Items.Clear();int alarms=0,pending=0,unread=0;
        foreach(Page p in config.Pages){
            var lp=P(p.Id);
            if(!String.IsNullOrEmpty(lp.Issue)){unread++;AddRow(p.Id,null,p.Name,"Sayfa izleme","",lp.Issue,lp.HealthPending?"İzleme uyarısı":"—",lp.Last,Color.FromArgb(255,236,198),selected);}
            foreach(Rule r in p.Rules){
                var l=L(r.Id);SavedAlarm a;memory.Alarms.TryGetValue(r.Id,out a);
                string memo="Henüz doğrulanmadı";Color bg=Color.White;
                if(a!=null&&a.Known){if(a.Active){alarms++;if(a.Pending)pending++;memo=a.Pending?"ALARM • onay bekliyor":"ALARM • hafızada";bg=Color.FromArgb(255,222,222);}else memo="Son doğrulama: normal";}
                if(!l.Quality){if(bg==Color.White)bg=Color.FromArgb(255,246,222);}
                AddRow(p.Id,r.Id,p.Name,r.Name,l.Text,l.Current,memo,l.Last,bg,selected);
            }
        }
        list.EndUpdate();string mode=storageFault||!storageOK?"HAFIZA HATASI — İZLEME DURDU":running?(scanning!=null?"Taranıyor…":"Arka planda izleniyor"):"İzleme duraklatıldı";
        status.Text=mode+"   |   Sayfa: "+config.Pages.Count+"   |   Aktif: "+alarms+"   |   Onay bekleyen: "+pending+"   |   Okunamayan/bekleyen sayfa: "+unread;
        bool canEdit=!running&&scanning==null&&storageOK&&!storageFault;
        bridge.Enabled=tour.Enabled=canEdit;start.Enabled=canEdit&&config.Pages.Count>0;stop.Enabled=running;add.Enabled=edit.Enabled=copy.Enabled=remove.Enabled=settings.Enabled=canEdit;
        if(config.Pages.Count==0&&!storageFault&&storageOK)status.Text="İlk adım: Sayfa ekle → ekipman alanlarını seç → OCR ile test et.";
        tray.Text=("Otomasyon Alarm | "+alarms+" aktif | "+unread+" izleme uyarısı").Substring(0,Math.Min(63,("Otomasyon Alarm | "+alarms+" aktif | "+unread+" izleme uyarısı").Length));
    }
    void AddRow(string pid,string rid,string p,string n,string value,string state,string memo,string last,Color bg,string selected){
        var row=new ListViewItem(new[]{p,n,value,state,memo,last}){BackColor=bg,Tag=new RowKey{PageId=pid,RuleId=rid}};list.Items.Add(row);if(selected==pid+"/"+rid)row.Selected=true;
    }
    bool PersistConfig(Config nextConfig){try{Store.Write(Store.ConfigFile,nextConfig);config=nextConfig;return true;}catch(Exception e){MessageBox.Show(this,"Ayar kaydedilemedi: "+e.Message);return false;}}
    void EditPage(Page original){
        using(var d=new PageEditor(original)){
            if(d.ShowDialog(this)!=DialogResult.OK)return;
            var n=Store.Copy(config);int idx=n.Pages.FindIndex(x=>x.Id==d.Page.Id);
            if(idx<0)n.Pages.Add(d.Page);else n.Pages[idx]=d.Page;
            if(PersistConfig(n)){pages.Remove(d.Page.Id);foreach(var r in d.Page.Rules)live.Remove(r.Id);ReloadProfiles();}
        }
    }
    void CopyPage(){
        var p=pageChoice.SelectedItem as Page;if(p==null)return;
        var n=Store.Copy(p);n.Id=Guid.NewGuid().ToString("N");n.Name=p.Name+" (kopya)";n.AnchorText="";
        foreach(var r in n.Rules)r.Id=Guid.NewGuid().ToString("N");
        MessageBox.Show(this,"Aynı yerleşimli diğer ekipman sayfasında alanlar aynıysa kopyalayabilirsiniz. Farklı pencereyi seçin, yeni görüntü alın, sayfa adını ve benzersiz başlık metnini değiştirip tüm alanları test edin.","Sayfa şablonu");
        EditPage(n);
    }
    void RemovePage(){var p=pageChoice.SelectedItem as Page;if(p==null)return;if(MessageBox.Show(this,p.Name+" izleme listesi kaldırılsın mı? Eski alarm geçmişi ve hafıza korunacak.","Sayfa kaldır",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;var n=Store.Copy(config);n.Pages.RemoveAll(x=>x.Id==p.Id);if(PersistConfig(n))ReloadProfiles();}
    void EditSettings(){
        using(var d=new SettingsForm(config)){if(d.ShowDialog(this)!=DialogResult.OK)return;
            try{
                using(var k=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")){
                    if(d.Config.Startup)k.SetValue("OtomasyonAlarm","\""+Application.ExecutablePath+"\" --start");else k.DeleteValue("OtomasyonAlarm",false);
                }
                PersistConfig(d.Config);Audio.Stop();
            }catch(Exception ex){MessageBox.Show(this,"Ayar uygulanamadı: "+ex.Message);}
        }Render();
    }
    void StartMonitoring(){
        if(running||scanning!=null||!storageOK||storageFault||config.Pages.Count==0)return;
        if(!Ocr.Installed()){MessageBox.Show(this,"OCR klasörü eksik. GitHub'daki ZIP'i tamamıyla çıkartıp EXE'yi o klasörden açın.");return;}
        running=true;generation++;next=DateTime.UtcNow;
        foreach(var p in config.Pages){var lp=P(p.Id);lp.Fingerprint=null;lp.Issue="İlk tarama bekleniyor";lp.HealthPending=false;foreach(var r in p.Rules){var lr=L(r.Id);lr.Candidate="";lr.Count=0;lr.Quality=false;lr.Current="İlk tarama bekleniyor";}}
        LaunchSweep();Render();
    }
    void Pause(){running=false;generation++;Audio.Stop();pendingSounds.Clear();foreach(var p in config.Pages){var lp=P(p.Id);lp.Issue="Duraklatıldı";lp.HealthPending=false;foreach(var r in p.Rules){var lr=L(r.Id);lr.Quality=false;lr.Current="Duraklatıldı";lr.Candidate="";lr.Count=0;}}Render();}
    void LaunchSweep(){
        if(scanning!=null||!running)return;int g=generation;var cfg=Store.Copy(config);
        scanning=new BackgroundWorker();scanStarted=DateTime.UtcNow;scanStalled=false;
        scanning.DoWork+=delegate(object s,DoWorkEventArgs e){e.Result=Sweep.Run(cfg);};
        scanning.RunWorkerCompleted+=delegate(object sender,RunWorkerCompletedEventArgs e){
            scanning.Dispose();scanning=null;
            if(running&&g==generation){if(e.Error!=null){foreach(Page p in config.Pages)SetHealth(p,"Tarama hatası");}else Apply((List<PageResult>)e.Result);next=DateTime.UtcNow.AddSeconds(Math.Max(10,config.Interval));}
            Render();SoundTick();
        };
        scanning.RunWorkerAsync();Render();
    }
    void SetHealth(Page p,string issue){
        var lp=P(p.Id);string previous=lp.Issue??"";issue=issue??"";
        if(issue==previous)return;
        lp.Issue=issue;lp.HealthPending=issue.Length>0;
        if(lp.HealthPending&&previous.Length==0&&running)QueueSound("health");
        else if(lp.HealthPending&&previous=="İlk tarama bekleniyor"&&running)QueueSound("health");
        try{Store.Log(p.Name,"İzleme",issue.Length==0?"İzleme yeniden okunuyor":"İzleme kesintisi",issue);}
        catch(Exception ex){StorageFailure(ex);}
    }
    void Apply(List<PageResult> results){
        if(storageFault)return;DateTime now=DateTime.Now;Memory nextMemory=Store.Copy(memory);var events=new List<string[]>();var notifications=new List<string[]>();bool changed=false;
        try{
            foreach(var result in results){
                Page p=result.Page;var lp=P(p.Id);
                string error=result.Error;
                if(error==null){
                    if(lp.Fingerprint!=result.Fingerprint){lp.Fingerprint=result.Fingerprint;lp.Changed=DateTime.UtcNow;}
                    else if(config.StaleMinutes>0&&(DateTime.UtcNow-lp.Changed).TotalMinutes>=config.StaleMinutes)error=p.Heartbeat!=null?"GÜNCELLİK UYARISI: Seçili canlı alan değişmiyor":"EKRAN DONMUŞ OLABİLİR: Görüntü değişmiyor";
                }
                int unknown=0;
                foreach(var r in p.Rules){
                    Reading reading;var v=L(r.Id);
                    if(error!=null||!result.Readings.TryGetValue(r.Id,out reading)||reading.State<0){
                        v.Quality=false;v.Current="OKUNAMADI";v.Count=0;v.Candidate="";unknown++;continue;
                    }
                    v.Quality=true;v.Text=reading.Text;v.Last=now.ToString("dd.MM HH:mm:ss");
                    if(v.Candidate!=reading.Key){v.Candidate=reading.Key;v.Count=1;}else v.Count=Math.Min(v.Count+1,reading.Confirmations);
                    v.Current=v.Count<reading.Confirmations?"Doğrulanıyor ("+v.Count+"/"+reading.Confirmations+")":reading.Label;
                    if(v.Count<reading.Confirmations)continue;
                    SavedAlarm a;if(!nextMemory.Alarms.TryGetValue(r.Id,out a)){a=new SavedAlarm();nextMemory.Alarms[r.Id]=a;}
                    string evt=Logic.Transition(a,r,reading,now);
                    if(evt!=null){
                        changed=true;events.Add(new[]{p.Name,r.Name,evt,reading.Text});
                        if(a.Active&&a.Pending&&(evt.StartsWith("Yeni alarm:")||evt.StartsWith("Farklı yeni durum:")))
                            notifications.Add(new[]{r.Kind=="heater"?"heater":r.Kind=="tank"?"tank":"fault",p.Name+" / "+r.Name,reading.Text});
                    }
                }
                if(error==null&&unknown==0)lp.Last=now.ToString("dd.MM HH:mm:ss");
                string issue=error??(unknown>0?unknown+" ekipman alanı okunamadı":"");SetHealth(p,issue);
                if(storageFault)return;
            }
            if(changed){Store.Write(Store.MemoryFile,nextMemory);memory=nextMemory;foreach(var e in events)Store.Log(e[0],e[1],e[2],e[3]);}
            if(notifications.Count>0){
                foreach(string kind in notifications.Select(x=>x[0]).Distinct())QueueSound(kind);
                ShowEquipmentNotice(notifications);
            }
        }catch(Exception e){StorageFailure(e);}
    }
    void StorageFailure(Exception e){storageFault=true;running=false;generation++;QueueSound("health");status.Text="Hafıza hatası, izleme durdu: "+e.Message;tray.ShowBalloonTip(8000,"Otomasyon Alarm","Hafıza hatası. İzleme durduruldu.",ToolTipIcon.Error);Render();}
    void Acknowledge(bool all){
        if(!storageOK||storageFault)return;RowKey key=list.SelectedItems.Count==0?null:list.SelectedItems[0].Tag as RowKey;
        if(!all&&key==null){MessageBox.Show("Önce ilgili alarm satırını seçin.");return;}
        var m=Store.Copy(memory);bool modified=false;var events=new List<string[]>();
        foreach(Page p in config.Pages){
            if(all||(key.PageId==p.Id&&key.RuleId==null)){
                var lp=P(p.Id);if(lp.HealthPending){lp.HealthPending=false;events.Add(new[]{p.Name,"İzleme","Uyarı onaylandı",lp.Issue});}
            }
            foreach(var r in p.Rules){
                if(!all&&(key.PageId!=p.Id||key.RuleId!=r.Id))continue;
                SavedAlarm a;if(m.Alarms.TryGetValue(r.Id,out a)&&a.Pending){a.Pending=false;modified=true;events.Add(new[]{p.Name,r.Name,"Alarm onaylandı",""});}
            }
        }
        try{if(modified){Store.Write(Store.MemoryFile,m);memory=m;}foreach(var e in events)Store.Log(e[0],e[1],e[2],e[3]);Audio.Stop();Render();}
        catch(Exception ex){StorageFailure(ex);}
    }
    // Sound once for a newly persisted transition, not for every polling/ack cycle.
    void QueueSound(string kind){if(!pendingSounds.Contains(kind))pendingSounds.Enqueue(kind);}
    void SoundTick(){
        if(!running&&!storageFault)return;
        if(pendingSounds.Count==0)return;
        string kind=pendingSounds.Dequeue();
        string path=kind=="heater"?(String.IsNullOrWhiteSpace(config.HeaterSound)?config.FaultSound:config.HeaterSound):kind=="fault"?config.FaultSound:kind=="tank"?config.TankSound:config.HealthSound;
        Audio.Play(kind,path);
        if(kind=="health")tray.ShowBalloonTip(5000,"Otomasyon Alarm","İzleme kesintisi var; kaynak sayfaları kontrol edin.",ToolTipIcon.Warning);
    }
    void ShowEquipmentNotice(List<string[]> alerts){
        var text=String.Join("\r\n\r\n",alerts.Select(a=>a[1]+"\r\n"+(a[0]=="heater"?"ISITICI KAPALI • ÜFLEME SICAKLIĞI YÜKSEK\r\n":"")+a[2]));
        var notice=new Form{Text="Otomasyon Alarm — "+alerts.Count+" yeni uyarı",Size=new Size(540,360),StartPosition=FormStartPosition.Manual,TopMost=true,ShowInTaskbar=true,Font=Font};
        var area=Screen.PrimaryScreen.WorkingArea;notice.Location=new Point(area.Right-notice.Width-12,area.Top+12);
        var content=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,Text=text};
        var close=Ui.Button("Bildirimi kapat",delegate{notice.Close();});close.Dock=DockStyle.Bottom;
        notice.Controls.Add(content);notice.Controls.Add(close);notice.Show();
    }
    void OpenHistory(){try{Directory.CreateDirectory(Store.Dir);Process.Start(new ProcessStartInfo(File.Exists(Store.HistoryFile)?Store.HistoryFile:Store.Dir){UseShellExecute=true});}catch(Exception e){MessageBox.Show(this,e.Message);}}
    void HideToTray(){Hide();tray.Visible=true;}
    void ShowFromTray(){Show();WindowState=FormWindowState.Normal;Activate();}
}
internal static class Program {
    [STAThread] static int Main(string[] args){
        try{Native.SetProcessDPIAware();}catch{}
        if(args.Length==4&&(args[0]=="--capture"||args[0]=="--bridge-capture")){
            try{return Native.CaptureChild(new IntPtr(Int64.Parse(args[1],System.Globalization.CultureInfo.InvariantCulture)),args[3],args[2]=="1",args[0]=="--bridge-capture");}catch{return 9;}
        }
        if(args.Length==4&&args[0]=="--jab-worker"){
            try{return JabReadOnly.Worker(new IntPtr(Int64.Parse(args[1],System.Globalization.CultureInfo.InvariantCulture)),UInt32.Parse(args[2],System.Globalization.CultureInfo.InvariantCulture),args[3]);}catch{return 1;}
        }
        if(args.Length==1&&args[0]=="--jab-test")return JabTests.Run();
        if(args.Length==1&&args[0]=="--auto-ocr-test")return AutoTests.OcrRun();
        if(args.Length==1&&args[0]=="--auto-test")return AutoTests.Run();
        if(args.Length==1&&args[0]=="--bridge-test")return BridgeTests.Run();
        if(args.Length==1&&args[0]=="--bridge-ocr-test")return BridgeTests.OcrRun();
        if(args.Length==1&&args[0]=="--tour-test")return TourTests.Run();
        if(args.Length==1&&args[0]=="--self-test")return Logic.Tests()?0:1;
        if(args.Length==1&&args[0]=="--ocr-test"){try{return Ocr.SelfTest()?0:1;}catch{return 2;}}
        bool created=false;using(var mutex=new Mutex(true,@"Local\OtomasyonAlarmMonitor03",out created)){
            if(!created){MessageBox.Show("Otomasyon Alarm zaten çalışıyor. Görev çubuğundaki simgeyi kontrol edin.");return 0;}
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new MainForm(args.Contains("--start")));
        }return 0;
    }
}
}
