using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace AlarmMonitor {
internal sealed class RegionView:Control {
    public Bitmap Image;
    public Rectangle Selection {get;private set;}
    public Page Page;
    public Func<IEnumerable<Box>> ExtraRegions;
    bool drawing;Point start;
    public RegionView(){DoubleBuffered=true;BackColor=Color.FromArgb(32,42,54);Dock=DockStyle.Fill;}
    Rectangle Display(){
        if(Image==null||ClientSize.Width<=0||ClientSize.Height<=0)return Rectangle.Empty;
        double scale=Math.Min(ClientSize.Width/(double)Image.Width,ClientSize.Height/(double)Image.Height);
        int w=(int)Math.Round(Image.Width*scale),h=(int)Math.Round(Image.Height*scale);return new Rectangle((ClientSize.Width-w)/2,(ClientSize.Height-h)/2,w,h);
    }
    Point ToImage(Point p){
        var r=Display();return new Point(Math.Max(0,Math.Min(Image.Width,(int)Math.Round((p.X-r.X)*Image.Width/(double)r.Width))),Math.Max(0,Math.Min(Image.Height,(int)Math.Round((p.Y-r.Y)*Image.Height/(double)r.Height))));
    }
    Rectangle ToScreenRect(Rectangle a){var r=Display();return Rectangle.FromLTRB(r.X+(int)(a.X*(double)r.Width/Image.Width),r.Y+(int)(a.Y*(double)r.Height/Image.Height),r.X+(int)(a.Right*(double)r.Width/Image.Width),r.Y+(int)(a.Bottom*(double)r.Height/Image.Height));}
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);if(Image==null){TextRenderer.DrawText(e.Graphics,"Otomasyon penceresini seçip görüntü alın.",Font,ClientRectangle,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);return;}
        e.Graphics.DrawImage(Image,Display());
        if(Page!=null&&Page.Width==Image.Width&&Page.Height==Image.Height){
            if(Page.Anchor!=null)using(var p=new Pen(Color.DeepSkyBlue,2))e.Graphics.DrawRectangle(p,ToScreenRect(Page.Anchor.Rect()));
            if(Page.Heartbeat!=null)using(var p=new Pen(Color.MediumPurple,2))e.Graphics.DrawRectangle(p,ToScreenRect(Page.Heartbeat.Rect()));
            foreach(var r in Page.Rules){
                if(r.Area!=null)using(var p=new Pen(r.Kind=="tank"?Color.Lime:r.Kind=="range"||r.Kind=="heater"?Color.HotPink:Color.Orange,2))e.Graphics.DrawRectangle(p,ToScreenRect(r.Area.Rect()));
                if(r.HeaterCommandArea!=null)using(var p=new Pen(Color.Cyan,2))e.Graphics.DrawRectangle(p,ToScreenRect(r.HeaterCommandArea.Rect()));
                if(r.HeaterStatusArea!=null)using(var p=new Pen(Color.Aquamarine,2))e.Graphics.DrawRectangle(p,ToScreenRect(r.HeaterStatusArea.Rect()));
                if(r.CodeArea!=null)using(var p=new Pen(Color.Gold,2))e.Graphics.DrawRectangle(p,ToScreenRect(r.CodeArea.Rect()));
            }
        }
        if(ExtraRegions!=null)foreach(var region in ExtraRegions())using(var p=new Pen(Color.LimeGreen,2))e.Graphics.DrawRectangle(p,ToScreenRect(region.Rect()));
        if(Selection.Width>0&&Selection.Height>0)using(var p=new Pen(Color.Yellow,2)){p.DashStyle=System.Drawing.Drawing2D.DashStyle.Dash;e.Graphics.DrawRectangle(p,ToScreenRect(Selection));}
    }
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(Image==null||!Display().Contains(e.Location)||e.Button!=MouseButtons.Left)return;drawing=true;Capture=true;start=ToImage(e.Location);Selection=Rectangle.Empty;Invalidate();}
    protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(!drawing)return;var p=ToImage(e.Location);Selection=Rectangle.FromLTRB(Math.Min(start.X,p.X),Math.Min(start.Y,p.Y),Math.Max(start.X,p.X),Math.Max(start.Y,p.Y));Invalidate();}
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);if(drawing){drawing=false;Capture=false;Invalidate();}}
    public void SetImage(Bitmap b){if(Image!=null)Image.Dispose();Image=b;Selection=Rectangle.Empty;Invalidate();}
    protected override void Dispose(bool disposing){if(disposing&&Image!=null)Image.Dispose();base.Dispose(disposing);}
}
internal static class Ui {
    public static Button Button(string title,EventHandler click){var b=new Button{Text=title,AutoSize=true,Height=34,Padding=new Padding(6,3,6,3),UseVisualStyleBackColor=true};b.Click+=click;return b;}
    public static Label Label(string title){return new Label{Text=title,AutoSize=true,Margin=new Padding(3,8,3,2)};}
    public static TableLayoutPanel Fields(int cols){var t=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=cols,AutoScroll=true,Padding=new Padding(8)};if(cols==2){t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,155));t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));}return t;}
    public static void Field(TableLayoutPanel t,string name,Control c){int i=t.RowCount++;t.RowStyles.Add(new RowStyle(SizeType.AutoSize));t.Controls.Add(Label(name),0,i);c.Dock=DockStyle.Top;t.Controls.Add(c,1,i);}
    public static FlowLayoutPanel Buttons(params Control[] c){var p=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,WrapContents=true,Padding=new Padding(4)};p.Controls.AddRange(c);return p;}
}
internal sealed class RuleEditor:Form {
    readonly TextBox name=new TextBox(), active=new TextBox(),normal=new TextBox(),unit=new TextBox();
    readonly ComboBox kind=new ComboBox();
    readonly NumericUpDown threshold=new NumericUpDown{Minimum=0,Maximum=100,DecimalPlaces=1,Value=92},heaterThreshold=new NumericUpDown{Minimum=0,Maximum=100,DecimalPlaces=1,Value=25};
    readonly NumericUpDown low=new NumericUpDown{Minimum=-999999,Maximum=999999,DecimalPlaces=3,Value=0};
    readonly NumericUpDown high=new NumericUpDown{Minimum=-999999,Maximum=999999,DecimalPlaces=3,Value=100};
    readonly CheckBox baseline=new CheckBox{Text="İlk doğrulanan mevcut alarmı sessiz kaydet",AutoSize=true,Checked=true};
    readonly CheckBox unexpected=new CheckBox{Text="Normal dışındaki yeni durumu uyar (3 aynı okuma)",AutoSize=true,Checked=false};
    public Rule Result;
    public RuleEditor(Rule input){
        Text="Ekipman ve normal çalışma kuralı";Size=new Size(730,540);MinimumSize=new Size(650,480);StartPosition=FormStartPosition.CenterParent;MinimizeBox=MaximizeBox=false;Font=new Font("Segoe UI",10);
        Result=input==null?new Rule{Id=Guid.NewGuid().ToString("N"),Name="",Kind="fault",AlarmWords=Logic.Critical,NormalWords=Logic.DefaultNormal,Threshold=92,Baseline=true,AlertUnexpected=false}:Store.Copy(input);
        name.Text=Result.Name;active.Text=Result.AlarmWords;normal.Text=Result.NormalWords;threshold.Value=Math.Max(0,Math.Min(100,Result.Threshold));baseline.Checked=Result.Baseline;unexpected.Checked=Result.AlertUnexpected;
        heaterThreshold.Value=Math.Max(0,Math.Min(100,Result.HeaterThreshold));low.Value=Math.Max(low.Minimum,Math.Min(low.Maximum,Result.Low));high.Value=Math.Max(high.Minimum,Math.Min(high.Maximum,Result.High));unit.Text=Result.Unit;
        kind.DropDownStyle=ComboBoxStyle.DropDownList;kind.Items.AddRange(new object[]{"Arıza / donma / rutin dışı durum","Su deposu yüzdesi","Sayısal normal aralık","Isıtıcı STOP/NORMAL + yüksek üfleme"});kind.SelectedIndex=Result.Kind=="tank"?1:Result.Kind=="range"?2:Result.Kind=="heater"?3:0;
        var f=Ui.Fields(2);Ui.Field(f,"Ekipman / ölçüm adı",name);Ui.Field(f,"Tür",kind);
        active.Multiline=true;active.Height=54;active.ScrollBars=ScrollBars.Vertical;
        normal.Multiline=true;normal.Height=54;normal.ScrollBars=ScrollBars.Vertical;
        Ui.Field(f,"Alarm durumları (;)",active);Ui.Field(f,"Normal durumlar (;)",normal);Ui.Field(f,"Yeni durum",unexpected);
        Ui.Field(f,"Depo eşik (%)",threshold);Ui.Field(f,"Isıtıcı üfleme eşiği (°C)",heaterThreshold);Ui.Field(f,"Normal alt sınır",low);Ui.Field(f,"Normal üst sınır",high);Ui.Field(f,"Birim (°C, Pa, %)",unit);Ui.Field(f,"İlk kayıt",baseline);
        var save=Ui.Button("Kaydet",delegate{
            if(String.IsNullOrWhiteSpace(name.Text)){MessageBox.Show("Ekipman adı girin.");return;}
            if(kind.SelectedIndex==0&&(String.IsNullOrWhiteSpace(active.Text)||String.IsNullOrWhiteSpace(normal.Text))){MessageBox.Show("Alarm ve normal durum yazılarını girin.");return;}
            if(kind.SelectedIndex==2&&low.Value>high.Value){MessageBox.Show("Alt sınır üst sınırdan büyük olamaz.");return;}
            Result.Name=name.Text.Trim();Result.Kind=kind.SelectedIndex==0?"fault":kind.SelectedIndex==1?"tank":kind.SelectedIndex==2?"range":"heater";
            Result.AlarmWords=active.Text;Result.NormalWords=normal.Text;Result.AlertUnexpected=unexpected.Checked;Result.Threshold=threshold.Value;
            Result.Low=low.Value;Result.High=high.Value;Result.Unit=unit.Text.Trim();Result.Baseline=baseline.Checked;Result.HeaterThreshold=heaterThreshold.Value;DialogResult=DialogResult.OK;Close();
        });
        var buttons=Ui.Buttons(save,Ui.Button("Vazgeç",delegate{DialogResult=DialogResult.Cancel;Close();}));buttons.Dock=DockStyle.Bottom;
        Action state=delegate{active.Enabled=normal.Enabled=unexpected.Enabled=kind.SelectedIndex==0;threshold.Enabled=kind.SelectedIndex==1;heaterThreshold.Enabled=kind.SelectedIndex==3;low.Enabled=high.Enabled=unit.Enabled=kind.SelectedIndex==2;};
        kind.SelectedIndexChanged+=delegate{state();if(input==null&&kind.SelectedIndex==3)baseline.Checked=false;};state();
        Controls.Add(f);Controls.Add(buttons);
    }
}
internal sealed class PageEditor:Form {
    public Page Page;
    readonly RegionView view=new RegionView();readonly ComboBox windows=new ComboBox();readonly TextBox name=new TextBox(),anchorText=new TextBox();
    readonly ListBox rules=new ListBox{Dock=DockStyle.Fill};readonly Label info=new Label{AutoSize=true,MaximumSize=new Size(340,0)};
    readonly Button capture,anchor,add,edit,remove,save,test,relocate,heartbeat,clearHeartbeat,heaterTable,heaterCommand,heaterStatus,backgroundTest;
    bool busy;
    public PageEditor(Page existing){
        Page=existing==null?new Page{Id=Guid.NewGuid().ToString("N"),Name="",AnchorText=""}:Store.Copy(existing);
        Text="Sayfa ve izleme alanları";Size=new Size(1220,760);MinimumSize=new Size(780,550);StartPosition=FormStartPosition.CenterParent;Font=new Font("Segoe UI",10);
        view.Page=Page;
        windows.DropDownStyle=ComboBoxStyle.DropDownList;windows.Width=340;
        name.Text=Page.Name;anchorText.Text=Page.AnchorText;
        var top=Ui.Buttons(Ui.Label("Otomasyon penceresi"),windows,Ui.Button("Listeyi yenile",delegate{RefreshWindows();}));
        capture=Ui.Button("4 sn sonra görüntü al",delegate{CaptureImage();});top.Controls.Add(capture);
        var split=new SplitContainer{Dock=DockStyle.Fill,Size=new Size(1200,660),FixedPanel=FixedPanel.Panel2,Panel2MinSize=350,SplitterDistance=830};
        split.Panel1.Controls.Add(view);
        var right=new Panel{Dock=DockStyle.Fill,Padding=new Padding(8),AutoScroll=true};
        var fields=new TableLayoutPanel{Dock=DockStyle.Top,ColumnCount=1,AutoSize=true,Padding=new Padding(3)};fields.Controls.Add(Ui.Label("Sayfa adı (örn. Isıtma / KS-MH-12)"));name.Width=300;name.Dock=DockStyle.Top;fields.Controls.Add(name);
        fields.Controls.Add(Ui.Label("Sayfada değişmeyen benzersiz başlık"));anchorText.Dock=DockStyle.Top;fields.Controls.Add(anchorText);
        anchor=Ui.Button("Seçimi sayfa başlığı yap",delegate{if(!HasSelection())return;if(!MatchSize())return;Page.Anchor=Box.From(view.Selection);Page.AnchorText=anchorText.Text.Trim();view.Invalidate();UpdateInfo();});
        fields.Controls.Add(anchor);
        heartbeat=Ui.Button("Seçimi güncellik alanı yap",delegate{if(!HasSelection()||!MatchSize())return;Page.Heartbeat=Box.From(view.Selection);view.Invalidate();UpdateInfo();});
        clearHeartbeat=Ui.Button("Güncellik alanını kaldır",delegate{Page.Heartbeat=null;view.Invalidate();UpdateInfo();});
        fields.Controls.Add(Ui.Buttons(heartbeat,clearHeartbeat));
        fields.Controls.Add(Ui.Label("Değer alanını fareyle çerçeveleyin"));
        add=Ui.Button("Ekipman / ölçüm alanı ekle",delegate{if(!HasSelection()||!MatchSize())return;using(var d=new RuleEditor(null)){if(d.ShowDialog(this)==DialogResult.OK){d.Result.Area=Box.From(view.Selection);Page.Rules.Add(d.Result);RefreshRules();}}});
        edit=Ui.Button("Seçili kuralı düzenle",delegate{var r=rules.SelectedItem as Rule;if(r==null)return;using(var d=new RuleEditor(r)){if(d.ShowDialog(this)==DialogResult.OK){int i=Page.Rules.IndexOf(r);Page.Rules[i]=d.Result;RefreshRules();rules.SelectedIndex=i;}}});
        relocate=Ui.Button("Seçili kuralın konumunu güncelle",delegate{var r=rules.SelectedItem as Rule;if(r==null||!HasSelection()||!MatchSize())return;r.Area=Box.From(view.Selection);view.Invalidate();});
        remove=Ui.Button("Seçili kuralı kaldır",delegate{var r=rules.SelectedItem as Rule;if(r!=null&&MessageBox.Show(this,"Bu izleme alanı kaldırılsın mı?","Kaldır",MessageBoxButtons.YesNo)==DialogResult.Yes){Page.Rules.Remove(r);RefreshRules();}});
        var fieldButtons=Ui.Buttons(add,edit,relocate,remove);fields.Controls.Add(fieldButtons);
        heaterCommand=Ui.Button("Isıtıcı START-STOP alanı",delegate{SetHeaterField(true);});
        heaterStatus=Ui.Button("Isıtıcı DURUM alanı",delegate{SetHeaterField(false);});
        heaterTable=Ui.Button("Isıtıcı tablosundan toplu ekle",delegate{AddHeaterTable();});
        fields.Controls.Add(Ui.Buttons(heaterTable,heaterCommand,heaterStatus));fields.Controls.Add(info);
        var bottom=Ui.Buttons();bottom.Dock=DockStyle.Bottom;
        test=Ui.Button("Alanları OCR ile test et",delegate{Test();});backgroundTest=Ui.Button("Arka plan testi",delegate{TestBackground();});
        save=Ui.Button("Sayfayı kaydet",delegate{Save();});
        bottom.Controls.AddRange(new Control[]{test,backgroundTest,save,Ui.Button("Vazgeç",delegate{Close();})});
        rules.Height=132;rules.Dock=DockStyle.Top;
        right.Controls.Add(rules);right.Controls.Add(fields);
        split.Panel2.Controls.Add(right);split.Panel2.Controls.Add(bottom);
        Controls.Add(split);Controls.Add(top);
        RefreshRules();RefreshWindows();UpdateInfo();
        FormClosing+=delegate(object sender,FormClosingEventArgs e){if(busy){e.Cancel=true;}};
    }
    void RefreshWindows(){windows.Items.Clear();int selected=-1;foreach(var w in Native.Windows()){int i=windows.Items.Add(w);if(w.Title==Page.Title&&selected<0)selected=i;}if(windows.Items.Count>0)windows.SelectedIndex=selected>=0?selected:0;}
    bool MatchSize(){if(view.Image==null)return false;if(Page.Width!=view.Image.Width||Page.Height!=view.Image.Height){MessageBox.Show("Görüntü boyutu değişti. Yeni sayfa profili oluşturun veya tüm alanları yeniden tanımlayın.");return false;}return true;}
    bool HasSelection(){if(view.Image==null||view.Selection.Width<5||view.Selection.Height<5){MessageBox.Show("Önce görüntü üzerinde küçük bir alanı fareyle çerçeveleyin.");return false;}return true;}
    void SetBusy(bool b){busy=b;capture.Enabled=anchor.Enabled=add.Enabled=edit.Enabled=remove.Enabled=save.Enabled=test.Enabled=relocate.Enabled=heartbeat.Enabled=clearHeartbeat.Enabled=heaterTable.Enabled=heaterCommand.Enabled=heaterStatus.Enabled=backgroundTest.Enabled=!b;}
    void CaptureImage(){
        var w=windows.SelectedItem as WindowItem;if(w==null){MessageBox.Show("Açık otomasyon penceresi seçin.");return;}
        SetBusy(true);info.Text="Dört saniye içinde seçtiğiniz otomasyon penceresini öne getirin.";
        WindowState=FormWindowState.Minimized;
        var worker=new BackgroundWorker();worker.DoWork+=delegate(object sender,DoWorkEventArgs e){Thread.Sleep(4000);e.Result=Native.Capture(w.H,true);};
        worker.RunWorkerCompleted+=delegate(object sender,RunWorkerCompletedEventArgs e){
            WindowState=FormWindowState.Normal;Activate();SetBusy(false);
            var image=e.Error==null?e.Result as Bitmap:null;if(image==null){info.Text="Görüntü alınamadı. Pencere küçültülmüş olmasın; yeniden deneyin.";return;}
            if(Page.Width>0&&(Page.Width!=image.Width||Page.Height!=image.Height)){
                if(MessageBox.Show(this,"Ekran boyutu değişmiş. Kayıtlı alanlar kaldırılıp yeniden tanımlansın mı?","Boyut değişti",MessageBoxButtons.YesNo)!=DialogResult.Yes){image.Dispose();UpdateInfo();return;}
                Page.Anchor=null;Page.Heartbeat=null;Page.Rules.Clear();RefreshRules();
            }
            Page.Title=w.Title;Page.Width=image.Width;Page.Height=image.Height;view.SetImage(image);UpdateInfo();
        };worker.RunWorkerAsync();
    }
    void RefreshRules(){rules.Items.Clear();foreach(var r in Page.Rules)rules.Items.Add(r);view.Invalidate();UpdateInfo();}
    void UpdateInfo(){info.Text="Mavi: başlık · Mor: güncellik · Turuncu: arıza · Yeşil: depo · Pembe: ölçüm · Camgöbeği: ısıtıcı durumu · Sarı: mahal kodu\r\n"+(Page.Width>0?Page.Width+" × "+Page.Height+" | ":"")+Page.Rules.Count+" ekipman alanı"+(Page.Heartbeat!=null?" | Güncellik alanı seçili":" | Güncellik: tüm pencere");}
    void SetHeaterField(bool command){
        var r=rules.SelectedItem as Rule;
        if(r==null||r.Kind!="heater"){MessageBox.Show("Listeden bir Isıtıcı STOP/NORMAL + yüksek üfleme kuralı seçin.");return;}
        if(!HasSelection()||!MatchSize())return;
        if(command)r.HeaterCommandArea=Box.From(view.Selection);else r.HeaterStatusArea=Box.From(view.Selection);
        view.Invalidate();UpdateInfo();
    }
    void AddHeaterTable(){
        if(!HasSelection()||!MatchSize())return;
        int count;decimal limit;
        using(var d=new Form{Text="Isıtıcı tablosu",Size=new Size(600,265),StartPosition=FormStartPosition.CenterParent,Font=Font,MinimizeBox=false,MaximizeBox=false}){
            var n=new NumericUpDown{Minimum=1,Maximum=100,Value=8};var t=new NumericUpDown{Minimum=0,Maximum=100,DecimalPlaces=1,Value=25};
            var f=Ui.Fields(2);
            Ui.Field(f,"Veri satırı sayısı",n);Ui.Field(f,"Üfleme eşiği (°C)",t);
            Ui.Field(f,"Seçim",new Label{Text="Başlığı hariç tutun. Mahal kodundan VAV feedback'e kadar on sütunun tüm veri satırlarını seçin. TMS ısıtıcı tablosu şablonu için.",AutoSize=true,MaximumSize=new Size(380,0)});
            var buttons=Ui.Buttons(Ui.Button("Satırları oku",delegate{d.DialogResult=DialogResult.OK;d.Close();}),Ui.Button("Vazgeç",delegate{d.Close();}));buttons.Dock=DockStyle.Bottom;
            d.Controls.Add(f);d.Controls.Add(buttons);if(d.ShowDialog(this)!=DialogResult.OK)return;count=(int)n.Value;limit=t.Value;
        }
        SetBusy(true);info.Text="Mahaller ve ısıtıcı tablo alanları okunuyor…";Box body=Box.From(view.Selection);Bitmap b=new Bitmap(view.Image);
        var worker=new BackgroundWorker();
        worker.DoWork+=delegate(object s,DoWorkEventArgs e){using(b)e.Result=HeaterTable.Build(b,body,count,limit);};
        worker.RunWorkerCompleted+=delegate(object s,RunWorkerCompletedEventArgs e){
            SetBusy(false);
            if(e.Error!=null){MessageBox.Show(this,e.Error.Message,"Isıtıcı tablosu");UpdateInfo();return;}
            var added=(List<Rule>)e.Result;
            var names=added.Where(r=>r.Kind=="heater").Select(r=>r.ExpectedCode).ToList();
            if(names.Any(k=>Page.Rules.Any(r=>r.ExpectedCode==k&&r.Kind=="heater"))){MessageBox.Show("Bu tablodaki mahal kodlarından biri zaten kayıtlı. Çift ekleme yapılmadı.");UpdateInfo();return;}
            if(MessageBox.Show(this,names.Count+" mahal ve "+added.Count+" kural hazırlanacak: "+String.Join(", ",names)+
                "\r\nMahal kodlarını ve çizilen bölgeleri mutlaka kontrol edin. Ekleyelim mi?","Isıtıcı tablosu",MessageBoxButtons.YesNo)!=DialogResult.Yes){UpdateInfo();return;}
            Page.Rules.AddRange(added);RefreshRules();
            MessageBox.Show(this,"Alanları OCR ile test et düğmesine basıp her satırın START/STOP, DURUM ve üfleme değerini doğrulayın. Sonra kaydedin.","Isıtıcı tablosu");
        };worker.RunWorkerAsync();
    }
    bool Valid(bool needsImage){
        Page.Name=name.Text.Trim();Page.AnchorText=anchorText.Text.Trim();
        if(Page.Name.Length==0||Page.AnchorText.Length<3||Page.Anchor==null||String.IsNullOrWhiteSpace(Page.Title)){MessageBox.Show("Sayfa adı, görüntü ve benzersiz başlık alanı gerekir.");return false;}
        if(Page.Rules.Any(r=>r.Kind=="heater"&&r.HeaterCommandArea==null&&r.HeaterStatusArea==null)){MessageBox.Show("Her ısıtıcı kuralında üfleme alanı ve en az START-STOP veya DURUM alanı bulunmalı.");return false;}
        if(needsImage&&view.Image==null){MessageBox.Show("Test için önce yeni görüntü alın.");return false;}
        return true;
    }
    void TestBackground(){
        if(!Valid(false))return;
        var w=windows.SelectedItem as WindowItem;if(w==null){MessageBox.Show("İzlenen Explorer penceresini seçin.");return;}
        if(MessageBox.Show(this,"Explorer simge durumuna küçültülmesin. Bu ayar penceresi önde kalacak. Yaklaşık 15 saniye boyunca iki arka plan görüntüsü alınacak; saha verilerini değiştirmeyin.","Arka plan testi",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
        Page snapshot=Store.Copy(Page);SetBusy(true);info.Text="Arka plan görüntüleri test ediliyor…";
        var worker=new BackgroundWorker();
        worker.DoWork+=delegate(object s,DoWorkEventArgs e){
            var values=new List<PageResult>();
            for(int i=0;i<2;i++){
                if(Native.InForeground(w.H))throw new InvalidOperationException("İzlenen Explorer ön planda. Arka planda yeniden deneyin.");
                using(var image=Native.Capture(w.H,true)){
                    if(image==null)throw new InvalidOperationException("Explorer arka plan görüntüsü alınamadı.");
                    values.Add(Sweep.Evaluate(image,snapshot));
                }
                if(i==0)Thread.Sleep(8000);
            }
            e.Result=values;
        };
        worker.RunWorkerCompleted+=delegate(object s,RunWorkerCompletedEventArgs e){
            SetBusy(false);UpdateInfo();
            if(e.Error!=null){MessageBox.Show(this,e.Error.Message,"Arka plan testi");return;}
            var pair=(List<PageResult>)e.Result;
            if(pair.Any(r=>r.Error!=null)){MessageBox.Show(this,"Arka plan sayfası doğrulanamadı: "+String.Join("; ",pair.Select(r=>r.Error??"OK")),"Arka plan testi");return;}
            int valid=pair[1].Readings.Values.Count(r=>r.State>=0);
            string freshness=pair[0].Fingerprint!=pair[1].Fingerprint?"Seçilen canlı alanlarda değişim görüldü.":"Seçilen canlı alanlar değişmedi; güncellik henüz kanıtlanmadı.";
            MessageBox.Show(this,"Arka planda iki görüntü alındı. "+valid+"/"+snapshot.Rules.Count+" alan okunabildi.\r\n"+freshness+"\r\nSon değerleri Trend ekranıyla karşılaştırın; sonuç canlı sistem garantisi değildir.","Arka plan testi");
        };worker.RunWorkerAsync();
    }
    void Test(){
        if(!Valid(true))return;SetBusy(true);info.Text="OCR kontrol ediliyor…";
        Page snapshot=Store.Copy(Page);Bitmap b=new Bitmap(view.Image);
        var worker=new BackgroundWorker();worker.DoWork+=delegate(object s,DoWorkEventArgs e){using(b)e.Result=Sweep.Evaluate(b,snapshot);};
        worker.RunWorkerCompleted+=delegate(object s,RunWorkerCompletedEventArgs e){
            SetBusy(false);UpdateInfo();if(e.Error!=null){MessageBox.Show(this,e.Error.Message,"Test hatası");return;}
            var r=e.Result as PageResult;if(r.Error!=null){MessageBox.Show(this,r.Error+" Başlık metnini ve seçimi kontrol edin.","Test");return;}
            var lines=snapshot.Rules.Select(rule=>{Reading v;return rule.Name+": "+(r.Readings.TryGetValue(rule.Id,out v)&&v.State>=0?v.Text+" — "+v.Label:"OKUNAMADI");});
            MessageBox.Show(this,"Sayfa başlığı eşleşti.\r\n\r\n"+String.Join("\r\n",lines),"OCR test sonucu");
        };worker.RunWorkerAsync();
    }
    void Save(){if(!Valid(false))return;if(Page.Rules.Count==0&&MessageBox.Show(this,"Bu sayfa ölçüm içermiyor. Turda sadece menü geçişi için kaydedilsin mi?","Geçiş sayfası",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;DialogResult=DialogResult.OK;Close();}
}
}
