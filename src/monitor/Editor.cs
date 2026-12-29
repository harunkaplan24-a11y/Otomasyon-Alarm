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
            foreach(var r in Page.Rules)if(r.Area!=null)using(var p=new Pen(r.Kind=="tank"?Color.Lime:Color.Orange,2))e.Graphics.DrawRectangle(p,ToScreenRect(r.Area.Rect()));
        }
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
    readonly TextBox name=new TextBox(), active=new TextBox(),normal=new TextBox();
    readonly ComboBox kind=new ComboBox();readonly NumericUpDown threshold=new NumericUpDown{Minimum=0,Maximum=100,DecimalPlaces=1,Value=92};
    readonly CheckBox baseline=new CheckBox{Text="İlk doğrulanan mevcut alarmı sessiz kaydet",AutoSize=true,Checked=true};
    public Rule Result;
    public RuleEditor(Rule input){
        Text="Ekipman kuralı";Size=new Size(610,350);StartPosition=FormStartPosition.CenterParent;MinimizeBox=MaximizeBox=false;Font=new Font("Segoe UI",10);
        Result=input==null?new Rule{Id=Guid.NewGuid().ToString("N"),Name="",Kind="fault",AlarmWords="ARIZA; ALARM; ARIZA VAR; ALARM VAR",NormalWords="NORMAL; ARIZA YOK; ALARM YOK; YOK; OK",Threshold=92,Baseline=true}:Store.Copy(input);
        name.Text=Result.Name;active.Text=Result.AlarmWords;normal.Text=Result.NormalWords;threshold.Value=Math.Max(0,Math.Min(100,Result.Threshold));baseline.Checked=Result.Baseline;
        kind.DropDownStyle=ComboBoxStyle.DropDownList;kind.Items.AddRange(new object[]{"Arıza / alarm durumu","Su deposu yüzdesi"});kind.SelectedIndex=Result.Kind=="tank"?1:0;
        var f=Ui.Fields(2);Ui.Field(f,"Ekipman adı",name);Ui.Field(f,"Tür",kind);Ui.Field(f,"Alarm durumları (;)",active);Ui.Field(f,"Normal durumlar (;)",normal);Ui.Field(f,"Depo eşik (%)",threshold);Ui.Field(f,"İlk kayıt",baseline);
        var save=Ui.Button("Kaydet",delegate{if(String.IsNullOrWhiteSpace(name.Text)){MessageBox.Show("Ekipman adı girin.");return;}if(kind.SelectedIndex==0&&(String.IsNullOrWhiteSpace(active.Text)||String.IsNullOrWhiteSpace(normal.Text))){MessageBox.Show("Alarm ve normal yazılarını girin.");return;}
            Result.Name=name.Text.Trim();Result.Kind=kind.SelectedIndex==0?"fault":"tank";Result.AlarmWords=active.Text;Result.NormalWords=normal.Text;Result.Threshold=threshold.Value;Result.Baseline=baseline.Checked;DialogResult=DialogResult.OK;Close();});
        var b=Ui.Button("Vazgeç",delegate{DialogResult=DialogResult.Cancel;Close();});
        var buttons=Ui.Buttons(save,b);buttons.Dock=DockStyle.Bottom;
        kind.SelectedIndexChanged+=delegate{active.Enabled=normal.Enabled=kind.SelectedIndex==0;threshold.Enabled=kind.SelectedIndex==1;};active.Enabled=normal.Enabled=kind.SelectedIndex==0;threshold.Enabled=kind.SelectedIndex==1;
        Controls.Add(f);Controls.Add(buttons);
    }
}
internal sealed class PageEditor:Form {
    public Page Page;
    readonly RegionView view=new RegionView();readonly ComboBox windows=new ComboBox();readonly TextBox name=new TextBox(),anchorText=new TextBox();
    readonly ListBox rules=new ListBox{Dock=DockStyle.Fill};readonly Label info=new Label{AutoSize=true,MaximumSize=new Size(340,0)};
    readonly Button capture,anchor,add,edit,remove,save,test,relocate;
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
        var right=new Panel{Dock=DockStyle.Fill,Padding=new Padding(8)};
        var fields=new TableLayoutPanel{Dock=DockStyle.Top,ColumnCount=1,AutoSize=true,Padding=new Padding(3)};fields.Controls.Add(Ui.Label("Sayfa adı (örn. Isıtma / KS-MH-12)"));name.Width=300;name.Dock=DockStyle.Top;fields.Controls.Add(name);
        fields.Controls.Add(Ui.Label("Sayfada değişmeyen benzersiz başlık"));anchorText.Dock=DockStyle.Top;fields.Controls.Add(anchorText);
        anchor=Ui.Button("Seçimi sayfa başlığı yap",delegate{if(!HasSelection())return;if(!MatchSize())return;Page.Anchor=Box.From(view.Selection);Page.AnchorText=anchorText.Text.Trim();view.Invalidate();UpdateInfo();});
        fields.Controls.Add(anchor);
        fields.Controls.Add(Ui.Label("Değer alanını fareyle çerçeveleyin"));
        add=Ui.Button("Ekipman / depo alanı ekle",delegate{if(!HasSelection()||!MatchSize())return;using(var d=new RuleEditor(null)){if(d.ShowDialog(this)==DialogResult.OK){d.Result.Area=Box.From(view.Selection);Page.Rules.Add(d.Result);RefreshRules();}}});
        edit=Ui.Button("Seçili kuralı düzenle",delegate{var r=rules.SelectedItem as Rule;if(r==null)return;using(var d=new RuleEditor(r)){if(d.ShowDialog(this)==DialogResult.OK){int i=Page.Rules.IndexOf(r);Page.Rules[i]=d.Result;RefreshRules();rules.SelectedIndex=i;}}});
        relocate=Ui.Button("Seçili kuralın konumunu güncelle",delegate{var r=rules.SelectedItem as Rule;if(r==null||!HasSelection()||!MatchSize())return;r.Area=Box.From(view.Selection);view.Invalidate();});
        remove=Ui.Button("Seçili kuralı kaldır",delegate{var r=rules.SelectedItem as Rule;if(r!=null&&MessageBox.Show(this,"Bu izleme alanı kaldırılsın mı?","Kaldır",MessageBoxButtons.YesNo)==DialogResult.Yes){Page.Rules.Remove(r);RefreshRules();}});
        var fieldButtons=Ui.Buttons(add,edit,relocate,remove);fields.Controls.Add(fieldButtons);fields.Controls.Add(info);
        var bottom=Ui.Buttons();bottom.Dock=DockStyle.Bottom;
        test=Ui.Button("Alanları OCR ile test et",delegate{Test();});
        save=Ui.Button("Sayfayı kaydet",delegate{Save();});
        bottom.Controls.AddRange(new Control[]{test,save,Ui.Button("Vazgeç",delegate{Close();})});
        right.Controls.Add(rules);right.Controls.Add(fields);right.Controls.Add(bottom);split.Panel2.Controls.Add(right);
        Controls.Add(split);Controls.Add(top);
        RefreshRules();RefreshWindows();UpdateInfo();
        FormClosing+=delegate(object sender,FormClosingEventArgs e){if(busy){e.Cancel=true;}};
    }
    void RefreshWindows(){windows.Items.Clear();int selected=-1;foreach(var w in Native.Windows()){int i=windows.Items.Add(w);if(w.Title==Page.Title&&selected<0)selected=i;}if(windows.Items.Count>0)windows.SelectedIndex=selected>=0?selected:0;}
    bool MatchSize(){if(view.Image==null)return false;if(Page.Width!=view.Image.Width||Page.Height!=view.Image.Height){MessageBox.Show("Görüntü boyutu değişti. Yeni sayfa profili oluşturun veya tüm alanları yeniden tanımlayın.");return false;}return true;}
    bool HasSelection(){if(view.Image==null||view.Selection.Width<5||view.Selection.Height<5){MessageBox.Show("Önce görüntü üzerinde küçük bir alanı fareyle çerçeveleyin.");return false;}return true;}
    void SetBusy(bool b){busy=b;capture.Enabled=anchor.Enabled=add.Enabled=edit.Enabled=remove.Enabled=save.Enabled=test.Enabled=relocate.Enabled=!b;}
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
                Page.Anchor=null;Page.Rules.Clear();RefreshRules();
            }
            Page.Title=w.Title;Page.Width=image.Width;Page.Height=image.Height;view.SetImage(image);UpdateInfo();
        };worker.RunWorkerAsync();
    }
    void RefreshRules(){rules.Items.Clear();foreach(var r in Page.Rules)rules.Items.Add(r);view.Invalidate();UpdateInfo();}
    void UpdateInfo(){info.Text="Mavi: sayfa başlığı · Turuncu: arıza · Yeşil: depo\r\n"+(Page.Width>0?Page.Width+" × "+Page.Height+" | ":"")+Page.Rules.Count+" ekipman alanı";}
    bool Valid(bool needsImage){
        Page.Name=name.Text.Trim();Page.AnchorText=anchorText.Text.Trim();
        if(Page.Name.Length==0||Page.AnchorText.Length<3||Page.Anchor==null||Page.Rules.Count==0||String.IsNullOrWhiteSpace(Page.Title)){MessageBox.Show("Sayfa adı, benzersiz başlık alanı ve en az bir ekipman alanı gerekir.");return false;}
        if(needsImage&&view.Image==null){MessageBox.Show("Test için önce yeni görüntü alın.");return false;}
        return true;
    }
    void Test(){
        if(!Valid(true))return;SetBusy(true);info.Text="OCR kontrol ediliyor…";
        Page snapshot=Store.Copy(Page);Bitmap b=new Bitmap(view.Image);
        var worker=new BackgroundWorker();worker.DoWork+=delegate(object s,DoWorkEventArgs e){using(b)e.Result=Sweep.Evaluate(b,snapshot);};
        worker.RunWorkerCompleted+=delegate(object s,RunWorkerCompletedEventArgs e){
            SetBusy(false);UpdateInfo();if(e.Error!=null){MessageBox.Show(this,e.Error.Message,"Test hatası");return;}
            var r=e.Result as PageResult;if(r.Error!=null){MessageBox.Show(this,r.Error+" Başlık metnini ve seçimi kontrol edin.","Test");return;}
            var lines=snapshot.Rules.Select(rule=>{Reading v;return rule.Name+": "+(r.Readings.TryGetValue(rule.Id,out v)&&v.State>=0?v.Text+" — "+(v.State==1?"ALARM":"Normal"):"OKUNAMADI");});
            MessageBox.Show(this,"Sayfa başlığı eşleşti.\r\n\r\n"+String.Join("\r\n",lines),"OCR test sonucu");
        };worker.RunWorkerAsync();
    }
    void Save(){if(!Valid(false))return;DialogResult=DialogResult.OK;Close();}
}
}
