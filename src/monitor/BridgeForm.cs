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
internal sealed class BridgeEditor:Form {
    public BridgeProfile Profile;
    readonly RegionView view=new RegionView();
    readonly TextBox name=new TextBox{Width=265};
    readonly NumericUpDown rows=new NumericUpDown{Minimum=1,Maximum=120,Value=19},cols=new NumericUpDown{Minimum=1,Maximum=12,Value=1};
    readonly NumericUpDown heaterRows=new NumericUpDown{Minimum=1,Maximum=100,Value=8};
    readonly CheckBox normal=new CheckBox{Text="Normal yazanları da raporla",AutoSize=true};
    readonly DataGridView targets=new DataGridView{Dock=DockStyle.Top,Height=170,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
    readonly ListBox fields=new ListBox{Dock=DockStyle.Top,Height=95};
    readonly Label hint=new Label{AutoSize=true,MaximumSize=new Size(370,0),Padding=new Padding(4)};
    public BridgeEditor(Bitmap image,BridgeProfile original){
        Profile=original==null?new BridgeProfile():Store.Copy(original);
        if(original!=null&&(original.Template.Width!=image.Width||original.Template.Height!=image.Height))
            throw new IOException("Pencere boyutu şablondan farklı. Aynı boyutta açın veya yeni şablon oluşturun.");
        Profile.Template.Width=image.Width;Profile.Template.Height=image.Height;
        Text="Tek şablon ile ekipmanları tara";Font=new Font("Segoe UI",10);WindowState=FormWindowState.Maximized;MinimumSize=new Size(850,600);
        view.Page=Profile.Template;view.SetImage(new Bitmap(image));
        // Draw the menu and heater body as visual-only guide boxes on the preview.
        view.ExtraRegions=delegate{return new[]{Profile.Menu,Profile.HeaterBody}.Where(b=>b!=null);};
        var split=new SplitContainer{Dock=DockStyle.Fill,FixedPanel=FixedPanel.Panel2,Size=new Size(1250,720),Panel2MinSize=380,SplitterDistance=820};split.Panel1.Controls.Add(view);
        var panel=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(8)};
        var stack=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=1,Padding=new Padding(0,0,0,6)};
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));panel.Controls.Add(stack);split.Panel2.Controls.Add(panel);
        name.Text=Profile.Name;name.Dock=DockStyle.Top;rows.Value=Profile.Rows;cols.Value=Profile.Cols;
        heaterRows.Value=Math.Max(1,Math.Min(100,Profile.HeaterRows==0?8:Profile.HeaterRows));normal.Checked=Profile.ListNormal;
        stack.Controls.Add(Ui.Label("Şablon adı"));stack.Controls.Add(name);
        stack.Controls.Add(Ui.Label("1. Ekipman başlığını çerçeveleyin"));
        stack.Controls.Add(Ui.Button("Başlığı seç",delegate{try{Profile.Template.Anchor=Selection();view.Invalidate();Hint("Üstteki başlık satırının tamamını genişçe çerçeveleyin. KS kodu ardından /EF kodları gelse de tanınır.");}catch(Exception e){Error(e);}}));
        stack.Controls.Add(Ui.Label("2. Ekipman menüsünün tamamını seçin"));
        stack.Controls.Add(Ui.Buttons(Ui.Label("Satır"),rows,Ui.Label("Sütun"),cols));
        stack.Controls.Add(Ui.Button("Menüyü seç ve kodları oku",delegate{ReadMenu();}));
        targets.Columns.Add(new DataGridViewCheckBoxColumn{HeaderText="Tara",FillWeight=22});
        targets.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Menü kodu",ReadOnly=true,FillWeight=80});
        targets.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Sayfa başlığı",FillWeight=100});
        stack.Controls.Add(targets);stack.Controls.Add(Ui.Buttons(Ui.Button("Tümünü seç",delegate{foreach(DataGridViewRow r in targets.Rows)r.Cells[0].Value=true;}),Ui.Button("Seçimi kaldır",delegate{foreach(DataGridViewRow r in targets.Rows)r.Cells[0].Value=false;})));
        foreach(var t in Profile.Targets)targets.Rows.Add(true,t.Menu,t.Heading);
        stack.Controls.Add(Ui.Label("3. Ortak kontrol alanlarını bir kez seçin"));
        stack.Controls.Add(Ui.Buttons(Ui.Button("Durum / depo alanı ekle",delegate{AddField();}),Ui.Button("Alanı sil",delegate{if(fields.SelectedItem is Rule){Profile.Template.Rules.Remove((Rule)fields.SelectedItem);RefreshFields();}})));
        stack.Controls.Add(fields);stack.Controls.Add(normal);
        stack.Controls.Add(Ui.Label("Elektrikli ısıtıcılar (isteğe bağlı)"));
        stack.Controls.Add(Ui.Buttons(Ui.Label("Veri satırı"),heaterRows,Ui.Button("10 sütunlu tabloyu seç",delegate{try{Profile.HeaterBody=Selection();Profile.HeaterRows=(int)heaterRows.Value;view.Invalidate();Hint("Başlık hariç bütün 10 sütunlu tablo seçilmeli. Her mahal kodu tarama sırasında yeniden okunur.");}catch(Exception e){Error(e);}})));
        stack.Controls.Add(Ui.Button("Isıtıcı tablosunu kaldır",delegate{Profile.HeaterBody=null;view.Invalidate();}));
        stack.Controls.Add(hint);RefreshFields();
        var bottom=Ui.Buttons(Ui.Button("Şablonu test et",delegate{Test(false);}),Ui.Button("Test et ve kaydet",delegate{Test(true);}),Ui.Button("Vazgeç",delegate{Close();}));bottom.Dock=DockStyle.Fill;bottom.AutoSize=false;bottom.WrapContents=false;
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=new Padding(0),Padding=new Padding(0)};
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,56));
        layout.Controls.Add(split,0,0);layout.Controls.Add(bottom,0,1);Controls.Add(layout);
        Hint("Sol görüntüde fareyle çerçeve çizin, sonra sağdaki uygun düğmeye basın. Menünün yalnızca sayfa açan bağlantılarını seçin.");
    }
    Box Selection(){var r=view.Selection;if(r.Width<8||r.Height<8)throw new IOException("Önce sol görüntü üzerinde alanı çerçeveleyin.");return Box.From(r);}
    void Hint(string s){hint.Text=s;}
    void Error(Exception e){MessageBox.Show(this,e.Message,"Şablon kontrolü");}
    void RefreshFields(){fields.Items.Clear();foreach(var r in Profile.Template.Rules)fields.Items.Add(r);view.Invalidate();}
    void AddField(){
        try{
            var a=Selection();using(var d=new RuleEditor(null)){
                if(d.ShowDialog(this)!=DialogResult.OK)return;
                if(d.Result.Kind=="heater")throw new IOException("Isıtıcılar için '10 sütunlu tabloyu seç' düğmesini kullanın.");
                d.Result.Area=a;d.Result.AlertUnexpected=false;
                Profile.Template.Rules.Add(d.Result);RefreshFields();
            }
        }catch(Exception e){Error(e);}
    }
    void ReadMenu(){
        try{
            Profile.Menu=Selection();Profile.Rows=(int)rows.Value;Profile.Cols=(int)cols.Value;view.Invalidate();Hint("Menü yazıları okunuyor…");hint.Refresh();Cursor=Cursors.WaitCursor;
            var found=BridgeLogic.MenuItems(view.Image,Profile);
            var duplicates=found.GroupBy(x=>x.Label).Where(g=>g.Count()>1).Select(g=>g.Key).ToList();
            var old=Profile.Targets.ToDictionary(t=>Logic.Normalize(t.Menu),t=>t.Heading);
            targets.Rows.Clear();
            foreach(var item in found.Where(i=>!duplicates.Contains(i.Label))){
                string heading;targets.Rows.Add(true,item.Label,old.TryGetValue(item.Label,out heading)?heading:item.Label);
            }
            Hint(targets.Rows.Count+"/"+(Profile.Rows*Profile.Cols)+" bağlantı okundu. Kodları görseldeki sırayla karşılaştırın. KS başlığındaki /EF kodları için ayrı giriş gerekmez.");
            if(targets.Rows.Count<Profile.Rows*Profile.Cols){
                var cells=Profile.Cells();var missing=Enumerable.Range(0,cells.Count).Where(i=>!found.Any(f=>f.Area.X==cells[i].X&&f.Area.Y==cells[i].Y&&!duplicates.Contains(f.Label))).Select(i=>(i+1).ToString());
                MessageBox.Show(this,targets.Rows.Count+" bağlantı tanındı, "+(Profile.Rows*Profile.Cols-targets.Rows.Count)+" hücre listelenmedi. Okunamayan sıra: "+String.Join(", ",missing)+". Ekrandaki kodlarla karşılaştırın; eksik santral otomatik taranmaz.","Menü okuma sonucu");
            }
            else MessageBox.Show(this,"Bütün "+targets.Rows.Count+" bağlantı okundu. Sağdaki kodları sol menüyle karşılaştırın.","Menü okuma sonucu");
            if(targets.Rows.Count==0)throw new IOException("Menü kodu okunamadı. Sadece görünen bağlantıların çerçevesini ve gerçek satır/sütun sayısını kontrol edin.");
        }catch(Exception e){Error(e);}finally{Cursor=Cursors.Default;}
    }
    void Test(bool save){
        try{
            Hint("Şablon doğrulanıyor…");hint.Refresh();Cursor=Cursors.WaitCursor;
            targets.EndEdit();Profile.Name=name.Text.Trim();Profile.ListNormal=normal.Checked;
            Profile.Targets=new List<BridgeTarget>();
            foreach(DataGridViewRow row in targets.Rows)if(Convert.ToBoolean(row.Cells[0].Value))
                Profile.Targets.Add(new BridgeTarget{Menu=Convert.ToString(row.Cells[1].Value).Trim(),Heading=Convert.ToString(row.Cells[2].Value).Trim()});
            if(Profile.HeaterBody!=null)Profile.HeaterRows=(int)heaterRows.Value;
            Profile.Validate();var code=BridgeLogic.Current(view.Image,Profile);
            var target=Profile.Targets.First(t=>Logic.Normalize(t.Heading)==code);
            var menu=BridgeLogic.MenuItems(view.Image,Profile);
            foreach(var t in Profile.Targets)BridgeLogic.Unique(menu,t.Menu);
            Page p=BridgeLogic.CreatePage(view.Image,Profile,target);var data=Sweep.Evaluate(view.Image,p);
            if(data.Error!=null)throw new IOException(data.Error);
            var lines=p.Rules.Select(r=>r.Name+"   "+(data.Readings.ContainsKey(r.Id)&&data.Readings[r.Id].State>=0?data.Readings[r.Id].Text+" / "+data.Readings[r.Id].Label:"OKUNAMADI")).ToArray();
            bool bad=data.Readings.Count!=p.Rules.Count||data.Readings.Values.Any(r=>r.State<0);
            MessageBox.Show(this,String.Join("\r\n",lines.Take(35))+"\r\n\r\n"+(bad?"Bazı alanlar okunamadı. Şablonu düzeltin.":"Görüntü değerlerini kontrol edin. "+Profile.Targets.Count+" ekipman seçildi."),"Şablon testi");
            if(save&&!bad){
                if(MessageBox.Show(this,"Menü kodları ve seçilen kontrol alanları gerçek görüntüyle eşleşiyor mu?","Şablon onayı",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
                DialogResult=DialogResult.OK;Close();
            }
        }catch(Exception e){Error(e);}finally{Cursor=Cursors.Default;}
    }
}
internal sealed class BridgeBrowser:WebBrowser {
    public BridgeBrowser(){AllowWebBrowserDrop=false;}
    public void SetZoom(int percent){
        if(percent<50||percent>150)throw new ArgumentOutOfRangeException("percent");
        dynamic control=ActiveXInstance;object input=percent,output=null;
        control.ExecWB(63,2,ref input,ref output);
    }
}
internal sealed class BridgeForm:Form {
    readonly BridgeBrowser browser=MakeBrowser();
    readonly ComboBox zoom=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=75};
    readonly TextBox address=new TextBox{Width=390};
    readonly ComboBox profiles=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=250};
    readonly NumericUpDown wait=new NumericUpDown{Minimum=2,Maximum=120,Value=5,Width=48},repeat=new NumericUpDown{Minimum=0,Maximum=1440,Value=0,Width=55};
    readonly CheckBox viewer=new CheckBox{Text="Sadece görüntüleme yetkili oturum",AutoSize=true,Margin=new Padding(5,8,5,0)};
    readonly Label status=new Label{Dock=DockStyle.Bottom,Height=45,Padding=new Padding(8),BackColor=Color.FromArgb(225,240,249)};
    readonly FlowLayoutPanel nav,actions;
    readonly Button start,stop,reportButton;
    readonly Config cfg;
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=1000};
    readonly NotifyIcon tray=new NotifyIcon{Icon=SystemIcons.Information,Text="TMS Explorer Köprüsü"};
    readonly string file=Path.Combine(Store.Dir,"kopru_sablonlari.json"),memoryFile=Path.Combine(Store.Dir,"kopru_hafiza.json"),reportFile=Path.Combine(Store.Dir,"kopru_son_tur.xlsx");
    List<BridgeProfile> data;CancellationTokenSource cancel;bool working,active,closeRequested;BridgeProfile current;BridgeSession session;Memory memory;
    string authorizedOrigin="";DateTime next;TourReport last;
    static BridgeBrowser MakeBrowser(){
        // Only the hosting executable's document mode. Java/IE security is untouched.
        try{using(var key=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Internet Explorer\Main\FeatureControl\FEATURE_BROWSER_EMULATION")){
            string exe=Path.GetFileName(Application.ExecutablePath);if(key.GetValue(exe)==null)key.SetValue(exe,11001,RegistryValueKind.DWord);
        }}catch{}
        return new BridgeBrowser{Dock=DockStyle.Fill,ScriptErrorsSuppressed=false};
    }
    public BridgeForm(Config config){
        cfg=config;Text="TMS - Explorer Köprüsü";WindowState=FormWindowState.Maximized;MinimumSize=new Size(960,600);Font=new Font("Segoe UI",10);
        data=Store.Load<List<BridgeProfile>>(file);if(data==null)throw new IOException("Köprü şablon dosyası okunamadı.");
        zoom.Items.AddRange(new object[]{"50","67","75","80","90","100","125"});zoom.SelectedItem="100";
        nav=Ui.Buttons(Ui.Label("TMS adresi"),address,Ui.Button("Bağlan",delegate{Connect();}),Ui.Button("Geri",delegate{if(browser.CanGoBack)browser.GoBack();}),Ui.Button("Yenile",delegate{browser.Refresh();}),Ui.Label("Görünüm %"),zoom,Ui.Button("Uygula",delegate{ZoomPage();}));
        address.KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Connect();}};
        start=Ui.Button("Taramayı başlat",delegate{StartTour();});stop=Ui.Button("Durdur",delegate{Stop();});stop.Enabled=false;
        reportButton=Ui.Button("Son rapor / Excel",delegate{Report();});
        actions=Ui.Buttons(profiles,Ui.Button("Yeni şablon",delegate{Edit(null);}),Ui.Button("Düzenle",delegate{if(profiles.SelectedItem is BridgeProfile)Edit((BridgeProfile)profiles.SelectedItem);}),
            Ui.Label("Bekle (sn)"),wait,Ui.Label("Tekrar (dk)"),repeat,viewer,start,stop,reportButton);
        var tips=new Label{Dock=DockStyle.Bottom,Height=26,Text="Tekrar 0 = tek tur. Taramada bu pencereyi kullanmayın veya küçültmeyin. Kullanıcı adı ve şifre yalnızca sitenin giriş ekranına yazılır.",Padding=new Padding(5),ForeColor=Color.DimGray};
        Controls.Add(browser);Controls.Add(tips);Controls.Add(status);Controls.Add(actions);Controls.Add(nav);
        Populate(null);
        browser.Navigating+=delegate(object s,WebBrowserNavigatingEventArgs e){
            if(active&&Origin(e.Url)!=authorizedOrigin){e.Cancel=true;cancel.Cancel();status.Text="Oturum farklı bir adrese geçmek istedi. Tur durduruldu.";}
        };
        browser.NewWindow+=delegate(object s,CancelEventArgs e){e.Cancel=true;if(active)cancel.Cancel();status.Text="Yeni pencere isteği engellendi. Gerekirse giriş ekranını kontrol edin.";};
        browser.DocumentCompleted+=delegate{if(!active)status.Text="Sayfa yüklendi. TMS girişini ve Java şemasının gerçekten açıldığını kontrol edin.";};
        timer.Tick+=delegate{if(active&&!working&&DateTime.Now>=next){timer.Stop();Launch();}};
        FormClosing+=delegate(object s,FormClosingEventArgs e){if(working){closeRequested=true;Stop();e.Cancel=true;}else{Stop();timer.Dispose();tray.Dispose();Audio.Stop();}};
        Shown+=delegate{status.Text="TMS bağlantısını girip Bağlan'a basın. IE motoru "+browser.Version+" (x86).";};
        tray.Visible=true;tray.DoubleClick+=delegate{if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Maximized;Activate();};
    }
    static string Origin(Uri uri){return uri!=null&&(uri.Scheme=="http"||uri.Scheme=="https")?uri.GetLeftPart(UriPartial.Authority):"";}
    void ZoomPage(){
        try{browser.SetZoom(Convert.ToInt32(zoom.SelectedItem));status.Text="Tarayıcı görünümü %"+zoom.SelectedItem+". Java şemasının tamamını kontrol edin. Yeni şablonu bu ölçekte oluşturun.";}
        catch(Exception ex){MessageBox.Show(this,"IE yakınlaştırması uygulanamadı. "+ex.Message,"Görünüm");}
    }
    void Connect(){
        Uri uri;if(!Uri.TryCreate(address.Text.Trim(),UriKind.Absolute,out uri)){
            Uri.TryCreate("http://"+address.Text.Trim(),UriKind.Absolute,out uri);
        }
        if(uri==null||Origin(uri)==""||!String.IsNullOrEmpty(uri.UserInfo)){MessageBox.Show(this,"Geçerli http veya https TMS bağlantısını yazın. Kullanıcı bilgilerini adresin içine yazmayın.");return;}
        try{viewer.Checked=false;browser.Navigate(uri);status.Text="TMS açılıyor…";}catch(Exception e){MessageBox.Show(this,e.Message);}
    }
    void Populate(string select){profiles.Items.Clear();foreach(var p in data)profiles.Items.Add(p);var found=data.FirstOrDefault(p=>p.Id==select);if(found!=null)profiles.SelectedItem=found;else if(data.Count>0)profiles.SelectedIndex=0;}
    BridgeSession NewSession(CancellationToken t){return new BridgeSession(Handle,browser.Handle,t);}
    void Edit(BridgeProfile original){
        try{
            if(Origin(browser.Url)=="")throw new IOException("Önce TMS sayfasını açın.");
            if(!Ocr.Installed())throw new IOException("ZIP içindeki ocr klasörü eksik.");
            var source=NewSession(CancellationToken.None);
            using(var image=source.Frame())using(var editor=new BridgeEditor(image,original)){
                if(editor.ShowDialog(this)!=DialogResult.OK)return;
                var copy=Store.Copy(data);int i=copy.FindIndex(p=>p.Id==editor.Profile.Id);
                if(i<0)copy.Add(editor.Profile);else copy[i]=editor.Profile;
                Store.Write(file,copy);data=copy;Populate(editor.Profile.Id);status.Text="Şablon kaydedildi. İlk olarak seçilen ekipmanlardan birini açın.";
            }
        }catch(Exception e){MessageBox.Show(this,e.Message,"Şablon oluşturma");}
    }
    void Busy(bool b){
        active=b;nav.Enabled=!b;
        foreach(Control c in actions.Controls)if(c!=stop)c.Enabled=!b;
        stop.Enabled=b;
    }
    void StartTour(){
        try{
            current=Store.Copy(profiles.SelectedItem as BridgeProfile);
            if(current==null)throw new IOException("Önce Yeni şablon ile menü ve kontrol alanlarını seçin.");
            current.Validate();if(!viewer.Checked)throw new IOException("Ayrı köprü oturumu yalnızca izleme yetkili olmalıdır. Oturumun yetkisini uygulama doğrulayamaz.");
            authorizedOrigin=Origin(browser.Url);if(authorizedOrigin=="")throw new IOException("TMS bağlantısı açık değil.");
            memory=Store.Load<Memory>(memoryFile);if(memory.Alarms==null)throw new IOException("Alarm hafızası geçersiz.");
            cancel=new CancellationTokenSource();session=NewSession(cancel.Token);Busy(true);Launch();
        }catch(Exception e){Finish();MessageBox.Show(this,e.Message,"Tarama başlatılamadı");}
    }
    void Launch(){
        if(cancel.IsCancellationRequested){Finish();return;}working=true;
        int seconds=(int)wait.Value;
        var task=new BackgroundWorker{WorkerReportsProgress=true};
        task.DoWork+=delegate(object s,DoWorkEventArgs e){e.Result=session.Run(current,memory,seconds,msg=>task.ReportProgress(0,msg));};
        task.ProgressChanged+=delegate(object s,ProgressChangedEventArgs e){if(!cancel.IsCancellationRequested)status.Text=(string)e.UserState;};
        task.RunWorkerCompleted+=delegate(object s,RunWorkerCompletedEventArgs e){
            working=false;task.Dispose();
            if(e.Error!=null){Finish();status.Text=e.Error.Message;if(closeRequested)Close();return;}
            last=(TourReport)e.Result;
            try{
                Directory.CreateDirectory(Store.Dir);last.Save(reportFile);Store.Write(memoryFile,memory);
            }catch(Exception ex){last.Failure+=" Kayıt hatası: "+ex.Message;last.Issue("Dosya",last.Failure);}
            if(closeRequested){Finish();Close();return;}
            string summary=last.Summary();status.Text=summary+"  "+last.Failure;
            bool issue=last.Count(TourReport.Error)>0||last.Failure!="";
            if(last.NewAlarms>0||issue){
                var sound=last.Signal=="heater"&&!String.IsNullOrWhiteSpace(cfg.HeaterSound)?cfg.HeaterSound:last.Signal=="tank"?cfg.TankSound:last.Signal==""?cfg.HealthSound:cfg.FaultSound;
                Audio.Play(last.Signal==""?"health":last.Signal,sound);
            }
            if((int)repeat.Value>0&&!cancel.IsCancellationRequested&&!issue){
                next=DateTime.Now.AddMinutes((int)repeat.Value);status.Text+="   Sonraki tur "+next.ToString("HH:mm:ss");timer.Start();
                if(last.NewAlarms>0)tray.ShowBalloonTip(7000,"TMS tarama sonucu",summary,ToolTipIcon.Warning);
            }else{Finish();tray.ShowBalloonTip(7000,"TMS tarama sonucu",summary,issue?ToolTipIcon.Warning:ToolTipIcon.Info);Report();}
        };task.RunWorkerAsync();
    }
    void Stop(){timer.Stop();if(cancel==null)return;cancel.Cancel();if(!working){Finish();status.Text="Tarama durdu. Son rapor açılabilir.";}else status.Text="Mevcut okuma tamamlanınca duracak…";}
    void Finish(){timer.Stop();if(cancel!=null){cancel.Dispose();cancel=null;}session=null;Busy(false);}
    void Report(){
        if(last==null&&!File.Exists(reportFile)){MessageBox.Show(this,"Henüz tarama raporu yok.");return;}
        using(var d=new Form{Text="TMS • Tarama raporu",Size=new Size(1150,680),Font=Font,StartPosition=FormStartPosition.CenterParent}){
            var list=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,GridLines=true};
            int[] widths={150,175,210,135,260,330};for(int i=0;i<widths.Length;i++)list.Columns.Add(TourReport.Columns[i],widths[i]);
            if(last!=null)foreach(var row in last.Findings())list.Items.Add(new ListViewItem(row.Cells()){BackColor=row.Status==TourReport.Alarm?Color.MistyRose:row.Status==TourReport.Error?Color.PapayaWhip:Color.Honeydew});
            Action export=delegate{using(var save=new SaveFileDialog{Filter="Excel çalışma kitabı|*.xlsx",DefaultExt="xlsx",FileName="TMS-Kopru-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".xlsx"}){
                if(save.ShowDialog(d)!=DialogResult.OK)return;
                try{if(last!=null)last.Save(save.FileName);else File.Copy(reportFile,save.FileName,true);MessageBox.Show(d,"Excel kaydedildi.");}catch(Exception e){MessageBox.Show(d,e.Message);}
            }};
            var menu=new ContextMenuStrip();menu.Items.Add("Excel olarak kaydet",null,delegate{export();});list.ContextMenuStrip=menu;
            var bar=Ui.Buttons(Ui.Button("Excel olarak kaydet",delegate{export();}),Ui.Label(last!=null?last.Summary():"Önceki raporu Excel olarak açabilirsiniz."));
            d.Controls.Add(list);d.Controls.Add(bar);d.ShowDialog(this);
        }
    }
}
}
