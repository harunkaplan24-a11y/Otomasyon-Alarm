using System;
using System.ComponentModel;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace AlarmMonitor {
internal sealed class MenuPicker:Form {
    readonly RegionView view=new RegionView();
    readonly TextBox label=new TextBox{Width=215};
    public Box Area;public string Caption,Signature;
    public MenuPicker(Page source,Page target,Bitmap image){
        Text=source.Name+" → "+target.Name+"  |  Menü bağlantısını tanıt";Font=new Font("Segoe UI",10);
        Size=new Size(1190,760);MinimumSize=new Size(780,500);StartPosition=FormStartPosition.CenterParent;
        view.Page=source;view.SetImage(new Bitmap(image));
        var guide=new Label{Dock=DockStyle.Top,Height=56,Padding=new Padding(8),Text="Yalnızca "+target.Name+" sayfasını açan menü yazısını çerçeveleyin. Etiketin tam ortası tıklanır.\r\nBaşlık, değer, ayar veya kumanda seçmeyin. Bağlantının üzerinde fare bırakmayın."};
        if(TourWindow.Allowed(target.Name))label.Text=target.Name;
        var bar=Ui.Buttons(Ui.Label("Menüdeki tam yazı"),label,Ui.Button("Doğrula ve ekle",delegate{
            try{
                var a=Box.From(view.Selection);
                if(a.W<12||a.H<8)throw new IOException("Önce menü yazısını seçin.");
                if(source.Rules.SelectMany(r=>r.Areas()).Concat(new[]{source.Anchor}).Any(b=>b.Rect().IntersectsWith(a.Rect())))throw new IOException("Seçim bir ölçüm veya başlıkla kesişiyor.");
                if(!TourWindow.Allowed(label.Text))throw new IOException("Bu yazı gezinme listesinde yok. Örnekler: KS-MH-01, T1-K1, Klima Santralleri, Fanlar, Ana Sayfa.");
                if(Sweep.AnchorMatches(view.Image,target))throw new IOException("Hedef başlığı bu sayfada da okunuyor. Sayfaya özgü başka bir başlık seçin.");
                TourWindow.VerifyLink(view.Image,source,a,label.Text);
                Area=a;Signature=TourWindow.SignatureOf(view.Image,a);Caption=label.Text.Trim();
                DialogResult=DialogResult.OK;
            }catch(Exception e){MessageBox.Show(this,e.Message,"Menü kontrolü");}
        }),Ui.Button("Vazgeç",delegate{Close();}));bar.Dock=DockStyle.Bottom;
        Controls.Add(view);Controls.Add(guide);Controls.Add(bar);
    }
}
internal sealed class TourForm:Form {
    readonly Config cfg;
    readonly ComboBox windows=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=390};
    readonly ComboBox pages=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=300};
    readonly NumericUpDown delay=new NumericUpDown{Minimum=2,Maximum=120,Width=60};
    readonly NumericUpDown repeat=new NumericUpDown{Minimum=0,Maximum=1440,Width=65};
    readonly CheckBox normal=new CheckBox{Text="Normal yazanları da listele",AutoSize=true,Margin=new Padding(6,9,6,0)};
    readonly CheckBox viewer=new CheckBox{Text="Ayrı IE oturumu yalnızca görüntüleme yetkisine sahip",AutoSize=true,Margin=new Padding(6,9,6,0)};
    readonly ListView route=Grid(),report=Grid();
    readonly Label progress=new Label{AutoSize=true,MaximumSize=new Size(1080,0),ForeColor=Color.FromArgb(15,65,106),Padding=new Padding(6)};
    readonly TabControl tabs=new TabControl{Dock=DockStyle.Fill};
    readonly TabPage setup=new TabPage("1   Tur sırası"),result=new TabPage("2   Tur raporu");
    readonly Button run,stop,save,preview;
    readonly FlowLayoutPanel top;
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=1000};
    readonly string planFile=Path.Combine(Store.Dir,"tur.json"),memoryFile=Path.Combine(Store.Dir,"tur_hafiza.json"),lastFile=Path.Combine(Store.Dir,"son_tur.xlsx");
    TourPlan plan;TourReport last;Memory memory;CancellationTokenSource cancel;TourWindow session;
    DateTime next;bool working,updating;
    static ListView Grid(){return new ListView{View=View.Details,Dock=DockStyle.Fill,FullRowSelect=true,MultiSelect=false,GridLines=true,HideSelection=false};}
    public TourForm(Config config){
        cfg=config;plan=Store.Load<TourPlan>(planFile);
        if(plan.Steps==null||plan.Steps.Any(s=>s==null))throw new IOException("Tur kaydı açılamadı.");
        Text="Explorer turu • Otomasyon Alarm 0.6";Size=new Size(1220,750);MinimumSize=new Size(860,580);
        Font=new Font("Segoe UI",10);StartPosition=FormStartPosition.CenterParent;
        foreach(var p in cfg.Pages)pages.Items.Add(p);if(pages.Items.Count>0)pages.SelectedIndex=0;
        delay.Value=plan.WaitSeconds;repeat.Value=plan.RepeatMinutes;
        top=Ui.Buttons(Ui.Label("Tarama penceresi"),windows,Ui.Button("Yenile",delegate{RefreshIE();}),viewer);
        windows.SelectedIndexChanged+=delegate{viewer.Checked=false;};RefreshIE();
        var guide=new Label{Text="Önce ana ekrandan sayfaları ve ölçüm alanlarını kaydedin. Burada sırayla ekleyin. Bir satırı seçip o sayfadan sonraki sayfaya giden menü bağlantısını tanıtın.",Dock=DockStyle.Top,Padding=new Padding(6),Height=54};
        var edit=Ui.Buttons(pages,Ui.Button("Sıraya ekle",delegate{Add();}),Ui.Button("Yukarı",delegate{MoveStep(-1);}),Ui.Button("Aşağı",delegate{MoveStep(1);}),Ui.Button("Kaldır",delegate{int i=Index();if(i>=0){plan.Steps.RemoveAt(i);DrawPlan(i);}}),normal);
        var links=Ui.Buttons(Ui.Button("Sonraki bağlantıyı tanıt",delegate{PickLink();}),Ui.Button("Bağlantıyı kaldır",delegate{int i=Index();if(i>=0){plan.Steps[i].ClearLink();DrawPlan(i);}}),
            Ui.Label("Yükleme (sn)"),delay,Ui.Label("Turlar arası (dk, 0 = tek tur)"),repeat);
        route.Columns.Add("Sıra",60);route.Columns.Add("Kaynak sayfa",235);route.Columns.Add("Normal kayıtları",135);route.Columns.Add("Sonraki sayfa",230);route.Columns.Add("Tıklanacak menü yazısı",330);
        route.SelectedIndexChanged+=delegate{if(!updating)Sync();};
        normal.CheckedChanged+=delegate{int i=Index();if(!updating&&i>=0){plan.Steps[i].ListNormal=normal.Checked;route.Items[i].SubItems[2].Text=normal.Checked?"Listele":"—";}};
        repeat.ValueChanged+=delegate{plan.RepeatMinutes=(int)repeat.Value;DrawPlan(Index());};
        delay.ValueChanged+=delegate{plan.WaitSeconds=(int)delay.Value;};
        setup.Controls.Add(route);setup.Controls.Add(links);setup.Controls.Add(edit);setup.Controls.Add(guide);
        int[] widths={156,160,225,145,300,330};
        for(int i=0;i<widths.Length;i++)report.Columns.Add(TourReport.Columns[i],widths[i]);
        var menu=new ContextMenuStrip();menu.Items.Add("Excel olarak kaydet (.xlsx)",null,delegate{Export();});report.ContextMenuStrip=menu;
        var export=Ui.Buttons(Ui.Button("Excel olarak kaydet",delegate{Export();}),Ui.Label("Rapor üzerinde sağ tık ile de kaydedebilirsiniz. Excel'in ikinci sayfasında tüm okumalar bulunur."));
        result.Controls.Add(report);result.Controls.Add(export);tabs.TabPages.Add(setup);tabs.TabPages.Add(result);
        save=Ui.Button("Turu kaydet",delegate{TrySave();});
        preview=Ui.Button("Seçili sayfayı dene (tıklamaz)",delegate{Preview();});
        run=Ui.Button("Turu başlat",delegate{StartTour();});stop=Ui.Button("Durdur",delegate{StopTour();});stop.Enabled=false;
        var footer=Ui.Buttons(save,preview,run,stop,Ui.Button("Kapat",delegate{Close();}));footer.Dock=DockStyle.Bottom;
        var info=new Panel{Dock=DockStyle.Bottom,Height=66,BackColor=Color.FromArgb(233,243,250)};info.Controls.Add(progress);
        Controls.Add(tabs);Controls.Add(info);Controls.Add(footer);Controls.Add(top);
        DrawPlan(0);
        progress.Text="İlk adımı ayrı IE penceresinde açın. Pencereyi küçültmeden arkada bırakın. Tur sırasında bu pencereye dokunmayın.";
        timer.Tick+=delegate{if(DateTime.Now>=next){timer.Stop();Launch();}};
        FormClosing+=delegate(object sender,FormClosingEventArgs e){if(working){StopTour();e.Cancel=true;}else{StopTour();timer.Dispose();}};
    }
    void RefreshIE(){
        windows.Items.Clear();foreach(var w in Native.Windows().Where(x=>TourWindow.IsIE(x.H)))windows.Items.Add(w);
        windows.SelectedIndex=-1;viewer.Checked=false;
    }
    int Index(){return route.SelectedIndices.Count==0?-1:route.SelectedIndices[0];}
    void Sync(){
        updating=true;int i=Index();normal.Enabled=i>=0;normal.Checked=i>=0&&plan.Steps[i].ListNormal;updating=false;
    }
    string NameOf(int i){var found=cfg.Pages.FirstOrDefault(p=>p.Id==plan.Steps[i].PageId);return found==null?"(Kaldırılmış sayfa)":found.Name;}
    void DrawPlan(int selected){
        updating=true;route.BeginUpdate();route.Items.Clear();
        int n=plan.Steps.Count;
        for(int i=0;i<n;i++){
            var s=plan.Steps[i];int j=(i+1)%n;bool needs=plan.NeedsLink(i);
            bool ready=s.Link!=null&&s.NextId==plan.Steps[j].PageId;
            var row=new ListViewItem(new[]{(i+1).ToString(),NameOf(i),s.ListNormal?"Listele":"—",needs?NameOf(j):"Tur sonu",needs?(ready?s.LinkText:"Bağlantı tanıtın"):"—"});
            if(needs&&!ready)row.BackColor=Color.FromArgb(255,239,202);route.Items.Add(row);
        }
        if(n>0){var row=route.Items[Math.Min(n-1,Math.Max(0,selected))];row.Selected=true;row.EnsureVisible();}
        route.EndUpdate();updating=false;Sync();
    }
    void Add(){
        var p=pages.SelectedItem as Page;if(p==null){MessageBox.Show(this,"Önce ana ekranda bir sayfa ekleyin.");return;}
        var name=Logic.Normalize(p.Name+" "+p.AnchorText);
        plan.Steps.Add(new TourStep{PageId=p.Id,ListNormal=!p.Rules.Any(r=>r.Kind=="heater")&&(name.Contains("KS-")||name.Contains("KLIMA SANTRAL"))});
        DrawPlan(plan.Steps.Count-1);
    }
    void MoveStep(int d){int i=Index(),j=i+d;if(i<0||j<0||j>=plan.Steps.Count)return;var s=plan.Steps[i];plan.Steps.RemoveAt(i);plan.Steps.Insert(j,s);DrawPlan(j);}
    WindowItem SelectedIE(){
        var w=windows.SelectedItem as WindowItem;if(w==null)throw new IOException("Yenile'ye basıp taramaya ayırdığınız IE penceresini seçin.");return w;
    }
    void PickLink(){
        try{
            int i=Index();if(i<0||!plan.NeedsLink(i))throw new IOException("Sonraki sayfası olan bir kaynak satırı seçin.");
            var p=plan.Resolve(cfg,i);var dest=plan.Resolve(cfg,(i+1)%plan.Steps.Count);
            var src=new TourWindow(SelectedIE(),CancellationToken.None);
            if(MessageBox.Show(this,"Seçilen Explorer penceresinde "+p.Name+" sayfasını açıp buraya dönün. Pencereyi küçültmeyin. Ardından Tamam'a basın.","Kaynak sayfa",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
            using(var b=src.Frame()){
                if(!Sweep.AnchorMatches(b,p))throw new IOException(p.Name+" başlığı arka planda doğrulanamadı. Boyutu, oturumu ve görüntüyü kontrol edin.");
                using(var d=new MenuPicker(p,dest,b)){
                    if(d.ShowDialog(this)!=DialogResult.OK)return;
                    var s=plan.Steps[i];s.Link=d.Area;s.LinkText=d.Caption;s.NextId=dest.Id;s.Signature=d.Signature;DrawPlan(i);
                }
            }
        }catch(Exception e){MessageBox.Show(this,e.Message,"Bağlantı tanıtımı");}
    }
    bool TrySave(){
        try{Store.Write(planFile,plan);progress.Text="Tur kaydedildi. Sarı bağlantıları tanıttıktan sonra başlatabilirsiniz.";return true;}
        catch(Exception e){MessageBox.Show(this,e.Message);return false;}
    }
    void Busy(bool on){top.Enabled=setup.Enabled=save.Enabled=run.Enabled=preview.Enabled=!on;stop.Enabled=on;}
    void Preview(){
        try{
            int i=Index();if(i<0)throw new IOException("Önce turdan bir satır seçin.");
            var p=plan.Resolve(cfg,i);cancel=new CancellationTokenSource();var src=new TourWindow(SelectedIE(),cancel.Token);
            Busy(true);working=true;progress.Text="Arka plan okuması deneniyor. Hiçbir tıklama gönderilmiyor.";
            var task=new BackgroundWorker();
            task.DoWork+=delegate(object sender,DoWorkEventArgs e){
                var a=src.Sample(p);if(a.Error!=null)throw new IOException(a.Error);
                src.Wait(1100);var b=src.Sample(p);if(b.Error!=null)throw new IOException(b.Error);
                var demo=new TourReport{Total=1};demo.Collect(p,plan.Steps[i].ListNormal,a,b,new Memory());demo.End=DateTime.Now;e.Result=demo;
            };
            task.RunWorkerCompleted+=delegate(object sender,RunWorkerCompletedEventArgs e){
                working=false;Busy(false);task.Dispose();EndSession();
                if(e.Error!=null){progress.Text="Deneme başarısız. "+e.Error.Message;return;}
                var demo=(TourReport)e.Result;
                MessageBox.Show(this,String.Join("\r\n",demo.Rows.Select(row=>row.Equipment+" • "+row.Value+" • "+row.Status)),"Ön izleme • Tur raporuna eklenmez");
                progress.Text="Deneme bitti. Değerleri Explorer ile karşılaştırın. Sabit görüntü güncelliği kanıtlamaz.";
            };task.RunWorkerAsync();
        }catch(Exception e){EndSession();MessageBox.Show(this,e.Message);}
    }
    void StartTour(){
        try{
            plan.Validate(cfg);var w=SelectedIE();
            if(!viewer.Checked&&plan.Steps.Count>1)throw new IOException("Otomatik gezinme için yalnızca görüntüleme yetkili ayrı bir oturum kullanın. Uygulama yetkiyi kendisi kontrol edemez.");
            if(!Ocr.Installed())throw new IOException("ZIP'teki ocr klasörü eksik.");
            if(!TrySave())return;
            memory=Store.Load<Memory>(memoryFile);if(memory.Alarms==null)throw new IOException("Tur hafızası geçersiz.");
            cancel=new CancellationTokenSource();session=new TourWindow(w,cancel.Token);
            Busy(true);tabs.SelectedTab=result;Launch();
        }catch(Exception e){EndSession();MessageBox.Show(this,e.Message,"Tur başlatılamadı");}
    }
    void EndSession(){timer.Stop();session=null;if(cancel!=null){cancel.Dispose();cancel=null;}Busy(false);}
    void StopTour(){
        timer.Stop();if(cancel==null)return;cancel.Cancel();
        if(!working){EndSession();progress.Text="Otomatik tekrar durduruldu.";}else progress.Text="Durduruluyor. Mevcut okumanın bitmesi bekleniyor.";
    }
    void Launch(){
        working=true;progress.Text="Tur başladı. Listeye tur tamamlanınca yeni sonuçlar gelecek.";
        var task=new BackgroundWorker{WorkerReportsProgress=true};
        task.DoWork+=delegate(object sender,DoWorkEventArgs e){e.Result=TourRunner.Run(cfg,plan,memory,session,msg=>task.ReportProgress(0,msg));};
        task.ProgressChanged+=delegate(object sender,ProgressChangedEventArgs e){if(working&&cancel!=null&&!cancel.IsCancellationRequested)progress.Text=(string)e.UserState;};
        task.RunWorkerCompleted+=delegate(object sender,RunWorkerCompletedEventArgs e){
            working=false;task.Dispose();
            if(e.Error!=null){EndSession();progress.Text="Tur hatası. "+e.Error.Message;Audio.Play("health",cfg.HealthSound);MessageBox.Show(this,progress.Text);return;}
            last=(TourReport)e.Result;
            if(cancel.IsCancellationRequested&&last.Failure=="")last.Failure="Operatör turu durdurdu.";
            try{Directory.CreateDirectory(Store.Dir);last.Save(lastFile);Store.Write(memoryFile,memory);}
            catch(Exception ex){last.Failure+=" Rapor veya hafıza kaydedilemedi. "+ex.Message;last.Issue("Kayıt",last.Failure);}
            report.BeginUpdate();report.Items.Clear();
            foreach(var r in last.Findings()){
                var row=new ListViewItem(r.Cells());
                row.BackColor=r.Status==TourReport.Alarm?Color.MistyRose:r.Status==TourReport.Error?Color.PapayaWhip:Color.Honeydew;
                report.Items.Add(row);
            }report.EndUpdate();
            string summary=last.Summary();progress.Text=summary+"\r\n"+last.Failure;
            bool again=plan.RepeatMinutes>0&&!cancel.IsCancellationRequested&&last.Failure=="";
            if(again){next=DateTime.Now.AddMinutes(plan.RepeatMinutes);progress.Text+="Sonraki tur "+next.ToString("HH:mm:ss");timer.Start();}
            else EndSession();
            bool issue=last.Count(TourReport.Error)>0||last.Failure!="";
            if(last.NewAlarms>0||issue){
                string sound=last.Signal=="heater"&&!String.IsNullOrWhiteSpace(cfg.HeaterSound)?cfg.HeaterSound:last.Signal=="tank"?cfg.TankSound:last.Signal==""?cfg.HealthSound:cfg.FaultSound;
                Audio.Play(last.Signal==""?"health":last.Signal,sound);
            }
            if(!again||last.NewAlarms>0||issue)Notice(summary);
        };task.RunWorkerAsync();
    }
    Form notice;
    void Notice(string summary){
        if(notice!=null&&!notice.IsDisposed)notice.Close();
        var f=new Form{Text="Explorer • Tur sonucu",Size=new Size(610,300),StartPosition=FormStartPosition.CenterScreen,Font=Font,TopMost=true};
        var body=new TextBox{Dock=DockStyle.Fill,ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Text=summary+"\r\n"+last.Failure+"\r\n"+String.Join("\r\n",last.Findings().Take(20).Select(r=>r.PageName+" • "+r.Equipment+" • "+r.Status+" "+r.Value))};
        var close=Ui.Button("Kapat",delegate{f.Close();});close.Dock=DockStyle.Bottom;
        f.Controls.Add(body);f.Controls.Add(close);notice=f;f.Show(this);
    }
    void Export(){
        if(last==null&&!File.Exists(lastFile)){MessageBox.Show(this,"Henüz tur raporu yok.");return;}
        using(var d=new SaveFileDialog{FileName="TMS-Tur-"+(last==null?File.GetLastWriteTime(lastFile):last.End).ToString("yyyyMMdd-HHmmss")+".xlsx",Filter="Excel çalışma kitabı|*.xlsx",DefaultExt="xlsx"}){
            if(d.ShowDialog(this)!=DialogResult.OK)return;
            try{if(last!=null)last.Save(d.FileName);else File.Copy(lastFile,d.FileName,true);progress.Text="Excel kaydedildi • "+d.FileName;}
            catch(Exception e){MessageBox.Show(this,e.Message,"Excel kaydedilemedi");}
        }
    }
}
}
