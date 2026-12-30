using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AlarmMonitor {
internal sealed class AutoChoiceForm:Form {
    readonly AutoSettings data;
    readonly ListView list=new ListView{Dock=DockStyle.Fill,View=View.Details,CheckBoxes=true,FullRowSelect=true,GridLines=true,HideSelection=false};
    readonly ComboBox groups=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=220};
    readonly ListBox times=new ListBox{Dock=DockStyle.Fill};
    readonly DateTimePicker clock=new DateTimePicker{Format=DateTimePickerFormat.Custom,CustomFormat="HH:mm",ShowUpDown=true,Width=90};
    readonly NumericUpDown interval=new NumericUpDown{Minimum=1,Maximum=1440,Width=75};
    readonly RadioButton byClock=new RadioButton{Text="Belirli saatlerde",AutoSize=true},byInterval=new RadioButton{Text="Dakika aralığı",AutoSize=true};
    bool refreshing;
    public AutoSettings Result{get{return data;}}
    public AutoChoiceForm(AutoSettings input){
        data=Store.Copy(input);Text="Ekipman seçimi ve günlük tarama planı";Size=new Size(1150,690);MinimumSize=new Size(880,500);StartPosition=FormStartPosition.CenterParent;Font=new Font("Segoe UI",10);
        list.Columns.Add("Grup / sayfa",240);list.Columns.Add("Ekipman / alt sayfa",330);list.Columns.Add("Son tarama",180);list.Columns.Add("Okuma durumu",225);
        list.ItemChecked+=delegate(object o,ItemCheckedEventArgs e){if(!refreshing&&e.Item.Tag is AutoEntry)((AutoEntry)e.Item.Tag).Selected=e.Item.Checked;};
        groups.Items.Add("Tüm gruplar");foreach(var g in data.Entries.Select(x=>x.Group).Distinct().OrderBy(x=>x))groups.Items.Add(g);
        groups.SelectedIndex=0;groups.SelectedIndexChanged+=delegate{Render();};
        var selectionBar=Ui.Buttons(Ui.Label("Ekipman grubu"),groups,Ui.Button("Görünenleri seç",delegate{foreach(ListViewItem x in list.Items)x.Checked=true;}),Ui.Button("Görünen seçimi kaldır",delegate{foreach(ListViewItem x in list.Items)x.Checked=false;}));
        var left=new Panel{Dock=DockStyle.Fill};left.Controls.Add(list);left.Controls.Add(selectionBar);
        byClock.Checked=data.ByClock;byInterval.Checked=!data.ByClock;interval.Value=Math.Max(1,Math.Min(1440,data.Interval));clock.Value=DateTime.Today.AddHours(8);
        var schedule=new Panel{Dock=DockStyle.Fill,Padding=new Padding(8)};
        var top=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,FlowDirection=FlowDirection.TopDown,WrapContents=false};
        top.Controls.Add(new Label{Text="Günlük tarama saatleri",AutoSize=true,Font=new Font("Segoe UI",12,FontStyle.Bold)});
        top.Controls.Add(byClock);top.Controls.Add(Ui.Buttons(clock,Ui.Button("Saat ekle",delegate{var t=clock.Value.ToString("HH:mm");if(!data.Times.Contains(t)){data.Times.Add(t);RefreshTimes();}})));
        top.Controls.Add(Ui.Buttons(Ui.Button("Seçili saati sil",delegate{if(times.SelectedItem!=null){data.Times.Remove(times.SelectedItem.ToString());RefreshTimes();}})));
        top.Controls.Add(byInterval);top.Controls.Add(Ui.Buttons(interval,Ui.Label("dakikada bir")));
        var note=new Label{Dock=DockStyle.Bottom,Height=54,Text="Saatler Windows yerel saatine göre her gün tekrarlanır. Uygulama kapalıyken tarama yapılmaz.",ForeColor=Color.DimGray};
        schedule.Controls.Add(times);schedule.Controls.Add(note);schedule.Controls.Add(top);
        var split=new SplitContainer{Dock=DockStyle.Fill,Size=new Size(1100,580),FixedPanel=FixedPanel.Panel2};split.Panel1MinSize=100;split.Panel2MinSize=240;split.SplitterDistance=Math.Max(split.Panel1MinSize,Math.Min(790,split.Width-split.Panel2MinSize-split.SplitterWidth));split.Panel1.Controls.Add(left);split.Panel2.Controls.Add(schedule);
        var bar=Ui.Buttons(Ui.Button("Kaydet",delegate{data.ByClock=byClock.Checked;data.Interval=(int)interval.Value;DialogResult=DialogResult.OK;Close();}),Ui.Button("Vazgeç",delegate{Close();}),Ui.Label("Yeşil ✓ = tanınan alanlar iki okumada doğrulandı; alarm olmadığı anlamına gelmez."));
        bar.Dock=DockStyle.Bottom;Controls.Add(split);Controls.Add(bar);Render();RefreshTimes();
    }
    void RefreshTimes(){times.Items.Clear();foreach(string t in data.Times.OrderBy(x=>x))times.Items.Add(t);}
    void Render(){
        refreshing=true;list.BeginUpdate();list.Items.Clear();string group=Convert.ToString(groups.SelectedItem);
        foreach(var e in data.Entries.Where(x=>group=="Tüm gruplar"||x.Group==group)){
            var item=new ListViewItem(new[]{e.Group,e.Id,e.Last,e.Status}){Tag=e,Checked=e.Selected};
            item.ForeColor=e.Status.StartsWith("✓")?Color.DarkGreen:e.Status.Contains("Okunamadı")||e.Status.Contains("Eksik")?Color.DarkRed:Color.Black;
            list.Items.Add(item);
        }list.EndUpdate();refreshing=false;
    }
}
internal sealed class AutoProgress {public AutoEntry Entry;public string Status;public string Message;}
internal sealed class AutoForm:Form {
    readonly Config cfg;readonly BridgeBrowser browser=CreateBrowser();
    readonly TextBox address=new TextBox{Width=420};
    readonly CheckBox viewer=new CheckBox{Text="Sadece görüntüleme yetkili oturum",AutoSize=true};
    readonly NumericUpDown wait=new NumericUpDown{Minimum=2,Maximum=60,Value=5,Width=50};
    readonly Label status=new Label{Dock=DockStyle.Bottom,Height=55,Padding=new Padding(8),BackColor=Color.FromArgb(224,240,249)};
    readonly Label summary=new Label{Dock=DockStyle.Bottom,Height=32,Padding=new Padding(6),ForeColor=Color.DarkSlateGray};
    readonly FlowLayoutPanel nav,bar;readonly Button discover,select,start,arm,stop,export,issuesButton,jabButton;
    JabDiagnosticForm jabForm;
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=1000};
    readonly string settingsPath=Path.Combine(Store.Dir,"otomatik_kesif.json"),memoryPath=Path.Combine(Store.Dir,"otomatik_hafiza.json"),reportPath=Path.Combine(Store.Dir,"otomatik_son_rapor.xlsx");
    AutoSettings data;Memory memory;CancellationTokenSource cancel;BackgroundWorker worker;bool armed,closing,storageError,discovering;DateTime next;
    string authorizedOrigin="";volatile string stopReason="";TourReport last;List<string> issues=new List<string>();
    readonly string tracePath=Path.Combine(Store.Dir,"otomatik_tani.txt");
    readonly object traceLock=new object();readonly List<string> traceLines=new List<string>();
    void Trace(string message){
        lock(traceLock){
            string line=DateTime.Now.ToString("HH:mm:ss.fff")+" | "+message;
            traceLines.Add(line);if(traceLines.Count>400)traceLines.RemoveAt(0);
            try{Directory.CreateDirectory(Store.Dir);if(File.Exists(tracePath)&&new FileInfo(tracePath).Length>512000)File.WriteAllLines(tracePath,traceLines.ToArray());else File.AppendAllText(tracePath,line+Environment.NewLine);}catch{}
        }
    }
    void ResetTrace(string operation){lock(traceLock){traceLines.Clear();try{Directory.CreateDirectory(Store.Dir);File.WriteAllText(tracePath,"");}catch{}}Trace("0.8.2 | "+operation+" başladı. Görüntüleme oturumu doğrulandı; parola ve URL kayda alınmaz.");}
    void ScriptError(object sender,HtmlElementErrorEventArgs e){
        if(worker==null&&!armed)return;
        bool focus=(e.Description??"").IndexOf("focus",StringComparison.OrdinalIgnoreCase)>=0;
        Trace("IE komut dizisi hatası: "+(focus?"focus / odak":"diğer komut dizisi hatası")+" | satır "+e.LineNumber);
        e.Handled=true;
    }
    void SuppressScriptDialog(bool enabled){try{browser.ScriptErrorsSuppressed=enabled;}catch(Exception){Trace("IE komut dizisi iletişim kutusu ayarı uygulanamadı.");}}
    static BridgeBrowser CreateBrowser(){
        try{using(var k=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Internet Explorer\Main\FeatureControl\FEATURE_BROWSER_EMULATION")){string exe=Path.GetFileName(Application.ExecutablePath);if(k.GetValue(exe)==null)k.SetValue(exe,11001,RegistryValueKind.DWord);}}catch{}
        return new BridgeBrowser{Dock=DockStyle.Fill,ScriptErrorsSuppressed=false};
    }
    public AutoForm(Config config){
        cfg=config;Text="TMS - Explorer Köprüsü • Otomatik keşif ve tarama";Font=new Font("Segoe UI",10);WindowState=FormWindowState.Maximized;MinimumSize=new Size(960,600);
        try{data=Store.Load<AutoSettings>(settingsPath);memory=Store.Load<Memory>(memoryPath);if(data.Entries==null||data.Times==null||memory.Alarms==null)throw new IOException("Otomatik hafıza geçersiz.");}
        catch(Exception ex){data=new AutoSettings();memory=new Memory();storageError=true;MessageBox.Show(ex.Message+" Eski kayıtlar korunacak.");}
        nav=Ui.Buttons(Ui.Label("TMS adresi"),address,Ui.Button("Bağlan",delegate{Connect();}),viewer,Ui.Label("Sayfa bekleme (sn)"),wait);
        discover=Ui.Button("1. Ekipmanları keşfet",delegate{Discover();});select=Ui.Button("2. Ekipman / saat listesi",delegate{Choose();});
        start=Ui.Button("3. Şimdi tara",delegate{StartScan();});arm=Ui.Button("Planı etkinleştir",delegate{Arm();});stop=Ui.Button("Durdur",delegate{Stop();});
        export=Ui.Button("Son rapor / XLSX",delegate{Report();});issuesButton=Ui.Button("Keşif hataları / Tanılama",delegate{ShowIssues();});
        jabButton=Ui.Button("Java uyumluluk testi",delegate{
            if(worker!=null||armed||jabForm!=null)return;
            jabForm=new JabDiagnosticForm(Handle);jabForm.FormClosed+=delegate{jabForm=null;if(!closing)Render();};jabForm.Show(this);Render();
        });
        bar=Ui.Buttons(discover,select,start,arm,stop,export,issuesButton,jabButton);
        Controls.Add(browser);Controls.Add(summary);Controls.Add(status);Controls.Add(bar);Controls.Add(nav);
        address.KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Connect();}};
        browser.DocumentCompleted+=delegate{
            try{var d=browser.Document;if(d!=null&&d.Window!=null){d.Window.Error-=ScriptError;d.Window.Error+=ScriptError;}}catch{}
            if(worker!=null||armed)Trace("IE belge yüklemesi tamamlandı.");
            else status.Text="TMS girişi tamamlanınca görüntüleme oturumunu doğrulayıp Ekipmanları keşfet'e basın.";
        };
        browser.Navigating+=delegate(object s,WebBrowserNavigatingEventArgs e){
            if(worker==null&&!armed)return;
            Uri current=null;try{current=browser.Url;}catch{}
            if(!AllowedNavigation(e.Url,current,authorizedOrigin)){e.Cancel=true;Stop("Oturum izinli TMS adresinden ayrılmaya çalıştı. Tarama durdu.");}
            else Trace("IE gezinme isteği: "+(e.Url==null?"bilinmiyor":e.Url.Scheme)+" (izinli oturum).");
        };
        browser.NewWindow+=delegate(object s,CancelEventArgs e){e.Cancel=true;if(worker!=null||armed)Stop("TMS ayrı bir tarayıcı penceresi açmayı istedi. Bu işlem doğrulanamadı; tarama durdu.");};
        timer.Tick+=delegate{if(armed&&worker==null&&DateTime.Now>=next)StartScan();};timer.Start();
        FormClosing+=delegate(object s,FormClosingEventArgs e){
            closing=true;if(jabForm!=null)jabForm.Close();armed=false;timer.Stop();if(worker!=null){e.Cancel=true;cancel.Cancel();status.Text="Tarama sonlandırılıyor; hafıza korunuyor…";return;}
            timer.Dispose();Audio.Stop();SaveSettings();
        };
        Shown+=delegate{status.Text=storageError?"Hafıza hatası. Mevcut dosyalar değiştirilmeyecek.":"TMS adresini girip Bağlan'a basın; yalnızca görüntüleme yetkili oturum kullanın.";};
        Render();
    }
    static string Origin(Uri u){return u!=null&&(u.Scheme=="http"||u.Scheme=="https")?u.GetLeftPart(UriPartial.Authority):"";}
    internal static bool AllowedNavigation(Uri target,Uri current,string approved){
        if(target==null||String.IsNullOrEmpty(approved))return false;
        if(String.Equals(Origin(target),approved,StringComparison.OrdinalIgnoreCase)&&String.IsNullOrEmpty(target.UserInfo))return true;
        // IE may navigate an internal applet script or a blank frame as part of
        // an already authorized document. A later HTTP(S) navigation still has to pass the origin guard.
        return String.Equals(Origin(current),approved,StringComparison.OrdinalIgnoreCase)&&
            (target.Scheme=="javascript"||String.Equals(target.AbsoluteUri,"about:blank",StringComparison.OrdinalIgnoreCase));
    }
    string CurrentOrigin(){return Origin(browser.Url);}
    void Connect(){
        if(worker!=null||armed)return;Uri u;if(!Uri.TryCreate(address.Text.Trim(),UriKind.Absolute,out u))Uri.TryCreate("http://"+address.Text.Trim(),UriKind.Absolute,out u);
        if(u==null||Origin(u)==""||!String.IsNullOrEmpty(u.UserInfo)){MessageBox.Show(this,"Geçerli TMS adresi girin. Kullanıcı adı ve şifreyi sitede yazın.");return;}
        viewer.Checked=false;browser.Navigate(u);
    }
    bool SaveSettings(){
        if(storageError)return false;try{Store.Write(settingsPath,data);return true;}
        catch(Exception ex){storageError=true;armed=false;if(cancel!=null)cancel.Cancel();status.Text="Hafıza kayıt hatası: "+ex.Message;return false;}
    }
    void Render(){
        bool busy=worker!=null||armed;nav.Enabled=!busy&&jabForm==null;jabButton.Enabled=!busy&&jabForm==null;discover.Enabled=!busy&&jabForm==null&&!storageError;select.Enabled=!busy&&jabForm==null&&!storageError;start.Enabled=!busy&&jabForm==null&&!storageError&&data.Entries.Any(x=>x.Selected);arm.Enabled=start.Enabled;
        stop.Enabled=busy;export.Enabled=worker==null&&!armed&&File.Exists(reportPath);issuesButton.Enabled=worker==null&&!armed;
        summary.Text="Keşfedilen: "+data.Entries.Count+"  |  Seçilen: "+data.Entries.Count(x=>x.Selected)+"  |  ✓ Okunan: "+data.Entries.Count(x=>x.Status.StartsWith("✓"))+"  |  "+(armed?"Sonraki tarama: "+next.ToString("dd.MM HH:mm"):"Plan pasif");
    }
    void ValidateConnection(){
        if(storageError)throw new IOException("Hafıza hatası.");if(!viewer.Checked)throw new IOException("Otomatik gezinmede yalnızca görüntüleme yetkili TMS oturumu kullanılmalı.");
        authorizedOrigin=CurrentOrigin();if(authorizedOrigin==""||!Ocr.Installed())throw new IOException("TMS bağlantısı veya OCR eksik.");
    }
    AutoNavigator BeginWorker(){
        stopReason="";ResetTrace(discovering?"Keşif":"Tarama");
        cancel=new CancellationTokenSource();SuppressScriptDialog(true);
        var session=new BridgeSession(Handle,browser.Handle,cancel.Token);return new AutoNavigator(session,cancel.Token,(int)wait.Value,Trace);
    }
    void CreateWorker(){
        worker=new BackgroundWorker{WorkerReportsProgress=true};
        worker.ProgressChanged+=delegate(object s,ProgressChangedEventArgs e){
            var p=(AutoProgress)e.UserState;if(p.Message!=null)status.Text=p.Message;
            if(p.Entry!=null){
                var current=data.Entries.FirstOrDefault(x=>x.Id==p.Entry.Id);
                if(current==null){current=Store.Copy(p.Entry);data.Entries.Add(current);}
                if(p.Status!=null){current.Status=p.Status;if(p.Status.StartsWith("✓"))current.Last=DateTime.Now.ToString("yyyy-MM-dd HH:mm");}
                SaveSettings();Render();
            }
        };
        worker.RunWorkerCompleted+=delegate(object s,RunWorkerCompletedEventArgs e){
            bool wasDiscovery=discovering;worker.Dispose();worker=null;cancel.Dispose();cancel=null;SuppressScriptDialog(false);
            if(e.Error!=null){issues.Add(e.Error.Message);Trace("İşlem hatası: "+e.Error.Message);status.Text=e.Error.Message;armed=false;}
            else if(wasDiscovery){
                int verified=data.Entries.Count(x=>x.Status=="Keşfedildi");
                status.Text="Keşif sona erdi • "+verified+" doğrulanmış kayıt; "+issues.Count+" hata. "+(issues.Count>0?issues[0]:"Ekipman listesini kontrol edin.");
                Trace("Keşif bitti: "+verified+" doğrulanmış kayıt, "+issues.Count+" hata.");
            }else if(e.Result is TourReport){
                last=(TourReport)e.Result;
                try{Directory.CreateDirectory(Store.Dir);last.Save(reportPath);string dir=Path.Combine(Store.Dir,"otomatik_raporlar");Directory.CreateDirectory(dir);last.Save(Path.Combine(dir,DateTime.Now.ToString("yyyyMMdd-HHmmss")+".xlsx"));Store.Write(memoryPath,memory);}
                catch(Exception ex){last.Failure="Rapor/hafıza kayıt hatası: "+ex.Message;storageError=true;armed=false;}
                status.Text=last.Summary()+" "+last.Failure;Trace("Tarama sonucu: "+status.Text);
                if(!closing&&(last.NewAlarms>0||last.Count(TourReport.Error)>0)){
                    string signal=last.Signal==""?"health":last.Signal;
                    Audio.Play(signal,signal=="heater"&&!String.IsNullOrWhiteSpace(cfg.HeaterSound)?cfg.HeaterSound:signal=="tank"?cfg.TankSound:signal=="health"?cfg.HealthSound:cfg.FaultSound);
                }
            }
            if(!String.IsNullOrEmpty(stopReason)){Trace("Durdurma nedeni: "+stopReason);if(!issues.Contains(stopReason))issues.Insert(0,stopReason);status.Text=stopReason;}
            if(wasDiscovery)data.DiscoveryNote=issues.Count==0?"Görünen, tanınan bağlantılar keşfedildi. Kapalı/gizli sayfaların tamamı garanti değildir.":String.Join("\r\n",issues.Take(250));
            SaveSettings();
            if(closing){Close();return;}
            if(armed&&!storageError){try{next=AutoClock.Next(DateTime.Now,data);}catch{armed=false;}}Render();
            if(wasDiscovery&&data.Entries.Any(x=>x.Status=="Keşfedildi")&&!storageError)Choose();else if(!wasDiscovery&&!armed&&!storageError&&last!=null)Report();
        };
    }
    void Discover(){
        try{
            ValidateConnection();
            if(!String.Equals(data.Origin,authorizedOrigin,StringComparison.OrdinalIgnoreCase)){
                if(data.Entries.Count>0&&MessageBox.Show(this,"Farklı TMS adresi. Önceki keşif listesi saklanıp yeni liste oluşturulsun mu?","Keşif",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
                if(data.Entries.Count>0)Store.Write(Path.Combine(Store.Dir,"kesif_yedek_"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".json"),data);
                data.Entries.Clear();data.Origin=authorizedOrigin;
            }
            // Keep existing choices and mark unvisited old entries as stale, never silently scanned.
            var old=data.Entries.ToDictionary(x=>x.Id,x=>x.Selected);
            foreach(var row in data.Entries){row.Status="Önceki keşif / doğrulanmadı";row.Selected=false;}
            status.Text="Ana menü okunuyor… Keşif otomatik başlayacak.";discovering=true;issues=new List<string>();var navigator=BeginWorker();CreateWorker();var w=worker;var token=cancel.Token;
            w.DoWork+=delegate(object s,DoWorkEventArgs e){
                try{navigator.Discover(entry=>{if(old.ContainsKey(entry.Id))entry.Selected=old[entry.Id];w.ReportProgress(0,new AutoProgress{Entry=entry,Status="Keşfedildi"});},msg=>w.ReportProgress(0,new AutoProgress{Message=msg}),issues);}
                catch(OperationCanceledException){issues.Add(String.IsNullOrEmpty(stopReason)?"Keşif durduruldu; liste eksik.":stopReason);Trace("Keşif tamamlanmadan sonlandı.");}
            };
            // Existing entry update should restore saved selection on rediscovery.
            w.ProgressChanged+=delegate(object s,ProgressChangedEventArgs e){var p=e.UserState as AutoProgress;if(p!=null&&p.Entry!=null){var item=data.Entries.FirstOrDefault(x=>x.Id==p.Entry.Id);if(item!=null){item.Selected=p.Entry.Selected;SaveSettings();Render();}}};
            w.RunWorkerAsync();Render();
        }catch(Exception ex){Trace("Keşif başlatma hatası: "+ex.Message);if(worker==null)SuppressScriptDialog(false);MessageBox.Show(this,ex.Message,"Keşif");}
    }
    void Choose(){
        if(worker!=null||armed)return;using(var d=new AutoChoiceForm(data)){if(d.ShowDialog(this)==DialogResult.OK){data=d.Result;SaveSettings();Render();}}
    }
    void Arm(){
        try{ValidateConnection();if(data.Origin!=authorizedOrigin||!data.Entries.Any(x=>x.Selected))throw new IOException("Bu oturum için ekipman keşfedip seçin.");next=AutoClock.Next(DateTime.Now,data);armed=true;status.Text="Plan etkin. İlk tarama "+next.ToString("dd.MM.yyyy HH:mm");Render();}
        catch(Exception e){MessageBox.Show(this,e.Message,"Tarama planı");}
    }
    void StartScan(){
        if(worker!=null)return;
        try{
            ValidateConnection();if(data.Origin!=authorizedOrigin)throw new IOException("Bu bağlantı için yeniden keşif yapın.");
            var entries=Store.Copy(data.Entries.Where(x=>x.Selected&&!x.Status.StartsWith("Önceki keşif")).ToList());
            if(entries.Count==0)throw new IOException("Önce doğrulanmış ekipmanları seçin.");
            discovering=false;foreach(var en in data.Entries.Where(x=>x.Selected))en.Status="Bekliyor";
            var navigator=BeginWorker();CreateWorker();var w=worker;
            w.DoWork+=delegate(object s,DoWorkEventArgs e){e.Result=navigator.Run(entries,memory,(entry,mark)=>w.ReportProgress(0,new AutoProgress{Entry=entry,Status=mark}),msg=>w.ReportProgress(0,new AutoProgress{Message=msg}),()=>Store.Write(memoryPath,memory),authorizedOrigin);};
            w.RunWorkerAsync();Render();
        }catch(Exception ex){armed=false;Trace("Tarama başlatma hatası: "+ex.Message);if(worker==null)SuppressScriptDialog(false);Render();MessageBox.Show(this,ex.Message,"Tarama");}
    }
    void Stop(string reason=null){armed=false;stopReason=reason??"Kullanıcı işlemi durdurdu.";Trace(stopReason);if(cancel!=null)cancel.Cancel();status.Text=reason??(worker==null?"Plan durduruldu.":"Mevcut işlem sonlandırılıyor…");Render();}
    void ShowIssues(){
        string detail;lock(traceLock){
            detail=String.Join(Environment.NewLine,traceLines.ToArray());
            if(traceLines.Count==0&&File.Exists(tracePath))try{detail=File.ReadAllText(tracePath);}catch{}
        }
        string notes=issues.Count>0?String.Join(Environment.NewLine,issues.Take(250)):data.DiscoveryNote;
        if(String.IsNullOrWhiteSpace(detail))detail="Henüz bir işlem tanı kaydı yok. Önce keşfi başlatın.";
        using(var d=new Form{Text="Keşif / tarama tanı kaydı",Size=new Size(1050,650),MinimumSize=new Size(600,400),StartPosition=FormStartPosition.CenterParent,Font=Font}){
            var output=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=false,Font=new Font("Consolas",10),Text=(notes??"")+Environment.NewLine+Environment.NewLine+detail};
            var controls=Ui.Buttons(Ui.Button("Kopyala",delegate{try{Clipboard.SetText(output.Text);}catch(Exception ex){MessageBox.Show(d,ex.Message);}}),Ui.Button("Kapat",delegate{d.Close();}));controls.Dock=DockStyle.Bottom;
            d.Controls.Add(output);d.Controls.Add(controls);d.ShowDialog(this);
        }
    }
    void Report(){
        if(!File.Exists(reportPath))return;
        using(var d=new Form{Text="Son tarama • sorunlu ekipmanlar",Size=new Size(1100,650),StartPosition=FormStartPosition.CenterParent,Font=Font}){
            var list=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,GridLines=true};
            int[] widths={160,230,200,130,220,260};for(int i=0;i<TourReport.Columns.Length;i++)list.Columns.Add(TourReport.Columns[i],widths[i]);
            if(last!=null)foreach(var row in last.Findings())list.Items.Add(new ListViewItem(row.Cells()){BackColor=row.Status==TourReport.Alarm?Color.MistyRose:Color.LemonChiffon});
            Action save=delegate{using(var file=new SaveFileDialog{Filter="Excel çalışma kitabı (*.xlsx)|*.xlsx",DefaultExt="xlsx",FileName="TMS-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".xlsx"})if(file.ShowDialog(d)==DialogResult.OK){try{File.Copy(reportPath,file.FileName,true);MessageBox.Show(d,"Excel kaydedildi.");}catch(Exception e){MessageBox.Show(d,e.Message);}}};
            var menu=new ContextMenuStrip();menu.Items.Add("XLSX olarak kaydet",null,delegate{save();});list.ContextMenuStrip=menu;
            d.Controls.Add(list);d.Controls.Add(Ui.Buttons(Ui.Button("XLSX indir / kaydet",delegate{save();}),Ui.Button("Rapor arşivini aç",delegate{try{System.Diagnostics.Process.Start(Path.Combine(Store.Dir,"otomatik_raporlar"));}catch(Exception e){MessageBox.Show(e.Message);}}),Ui.Label(last!=null?last.Summary():"Önceki rapor XLSX olarak kayıtlı.")));d.ShowDialog(this);
        }
    }
}
}
