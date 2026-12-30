using System;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Text.RegularExpressions;
using System.Security.Cryptography;

namespace AlarmMonitor {
public sealed class BridgeTarget {
    public string Menu{get;set;}
    public string Heading{get;set;}
    public override string ToString(){return Menu+(Heading==Menu?"":" → "+Heading);}
}
public sealed class BridgeProfile {
    public string Id{get;set;} public string Name{get;set;}
    public Page Template{get;set;}
    public Box Menu{get;set;} public int Rows{get;set;} public int Cols{get;set;}
    public Box HeaterBody{get;set;}public int HeaterRows{get;set;}
    public decimal HeaterThreshold{get;set;}
    public bool ListNormal{get;set;}
    public List<BridgeTarget> Targets{get;set;}
    public BridgeProfile(){Id=Guid.NewGuid().ToString("N");Name="Klima santralleri";Template=new Page();Rows=19;Cols=1;HeaterThreshold=25;Targets=new List<BridgeTarget>();}
    public override string ToString(){return Name+" ("+Targets.Count+")";}
    public List<Box> Cells(){
        if(Menu==null||Rows<1||Cols<1||Rows*Cols>120||Menu.W/Cols<16||Menu.H/Rows<11)throw new IOException("Menü alanı veya satır/sütun sayısı geçersiz.");
        var cells=new List<Box>();
        for(int y=0;y<Rows;y++)for(int x=0;x<Cols;x++){
            int l=Menu.X+Menu.W*x/Cols,r=Menu.X+Menu.W*(x+1)/Cols,t=Menu.Y+Menu.H*y/Rows,b=Menu.Y+Menu.H*(y+1)/Rows;
            cells.Add(new Box{X=l+2,Y=t+1,W=r-l-4,H=b-t-2});
        }
        return cells;
    }
    public void Validate(){
        if(String.IsNullOrWhiteSpace(Name)||Template==null||Template.Anchor==null||Template.Width<100||Template.Height<100)throw new IOException("Şablon adı ve ekipman başlığı gerekli.");
        if(Template.Rules.Count==0&&HeaterBody==null)throw new IOException("En az bir kontrol alanı veya ısıtıcı tablosu seçin.");
        Cells();
        if(Targets==null||Targets.Count==0||Targets.Count>120||Targets.Any(t=>t==null||!TourWindow.Allowed(t.Menu)||String.IsNullOrWhiteSpace(t.Heading)))throw new IOException("Gezilecek geçerli menü kodlarını seçin.");
        if(Targets.Select(t=>Logic.Normalize(t.Menu)).Distinct().Count()!=Targets.Count||Targets.Select(t=>Logic.Normalize(t.Heading)).Distinct().Count()!=Targets.Count)throw new IOException("Menü kodu ve başlık benzersiz olmalı.");
        var areas=Template.Rules.SelectMany(r=>r.Areas()).Concat(new[]{Template.Anchor,HeaterBody}).Where(a=>a!=null);
        if(areas.Any(a=>a.Rect().IntersectsWith(Menu.Rect())))throw new IOException("Menü alanı başlık veya ölçüm alanıyla kesişiyor.");
        if(Template.Rules.Any(r=>r.Kind=="heater"&&(r.HeaterCommandArea==null||r.HeaterStatusArea==null)))throw new IOException("Isıtıcı için START/STOP ve DURUM alanları gerekli.");
        if(HeaterBody!=null&&(HeaterRows<1||HeaterRows>100))throw new IOException("Isıtıcı veri satırı sayısını girin.");
    }
}
internal sealed class BridgeMenuItem {
    public Box Area;public string Label;public string Fingerprint;
}
internal static class BridgeLogic {
    // Normalize only bounded equipment-code punctuation variations; never turn a command into a page name.
    public static string MenuKey(string label){
        string key=Logic.Normalize(label);
        var m=Regex.Match(key,@"^(KS|EF)[-.\s]*([A-Z]{1,3}[0-9]?)[-.\s]*([0-9O]{2,3})([A-Z]?)$");
        // O is a zero only within the strictly numeric suffix, not in the equipment prefix.
        return m.Success?m.Groups[1].Value+"-"+m.Groups[2].Value+"-"+m.Groups[3].Value.Replace('O','0')+m.Groups[4].Value:key;
    }
    public static bool HeadingMatches(string read,string expected){
        string s=Logic.Normalize(read), e=Logic.Normalize(expected);
        if(s==e)return true;
        var parts=s.Split('/');
        string first=MenuKey(parts[0]),wanted=MenuKey(e);
        if(!Regex.IsMatch(wanted,@"^KS-[A-Z]{1,3}[0-9]?-[0-9]{2,3}[A-Z]?$")||first!=wanted)return false;
        // TMS detail titles may append associated exhaust fan codes.
        return parts.Skip(1).All(x=>Regex.IsMatch(MenuKey(x),@"^EF-[A-Z]{1,3}[0-9]?-[0-9]{2,3}[A-Z]?$"));
    }
    static BridgeMenuItem FromWord(Bitmap b,Box cell,OcrText word){
        string label=MenuKey(word.Text);
        return word.Confidence>=65&&TourWindow.Allowed(label)?new BridgeMenuItem{Area=cell,Label=label,Fingerprint=Digest(b,cell)}:null;
    }
    static bool EquipmentCode(string value){return Regex.IsMatch(value,@"^(KS|EF)-[A-Z]{1,3}[0-9]?-[0-9]{2,3}[A-Z]?$")&&TourWindow.Allowed(value);}
    internal static Box MenuTextArea(Box box){
        // TMS Navigator: centered short code, grey border and orange/grey fill.
        int dx=box.W/5,dy=Math.Max(2,box.H/7);
        if(box.W-2*dx<12||box.H-2*dy<6)return box;
        return new Box{X=box.X+dx,Y=box.Y+dy,W=box.W-2*dx,H=box.H-2*dy};
    }
    internal static string AgreeCode(OcrText a,OcrText b){
        var x=MenuKey(a.Text);var y=MenuKey(b.Text);
        return a.Confidence>=15&&b.Confidence>=15&&x==y&&EquipmentCode(x)?x:null;
    }
    public static BridgeMenuItem ReadCell(Bitmap b,Box box){
        var plain=FromWord(b,box,Ocr.Read(b,new[]{box},false,3,"eng")[0]);
        if(plain!=null)return plain;
        // Two differently scaled, contrast-normalized reads without the visual border.
        // Do not accept a weak single read or guess a missing row from its position.
        var crop=MenuTextArea(box);
        var a=Ocr.Read(b,new[]{crop},false,3,"eng",false,true)[0];
        var c=Ocr.Read(b,new[]{crop},false,4,"eng",false,true)[0];
        var code=AgreeCode(a,c);
        if(code==null){
            // Third read at a slightly different scale only confirms an actual agreeing pair.
            var d=Ocr.Read(b,new[]{crop},false,5,"eng",false,true)[0];
            var ad=AgreeCode(a,d);var cd=AgreeCode(c,d);
            code=ad??cd;
        }
        if(code==null)return null;
        return new BridgeMenuItem{Area=box,Label=code,Fingerprint=Digest(b,box)};
    }
    public static List<BridgeMenuItem> MenuItems(Bitmap b,BridgeProfile p){
        var cells=p.Cells();var list=new List<BridgeMenuItem>();
        for(int i=0;i<cells.Count;i+=15){
            var batch=cells.Skip(i).Take(15).ToList();
            var words=Ocr.Read(b,batch,false,3,"eng");
            for(int n=0;n<batch.Count;n++){
                var item=FromWord(b,batch[n],words[n]);
                // Grey current row and orange navigation rows are easier to read individually.
                if(item==null)item=ReadCell(b,batch[n]);
                if(item!=null)list.Add(item);
            }
        }
        return list;
    }
    public static BridgeMenuItem Unique(List<BridgeMenuItem> items,string target){
        var matches=items.Where(i=>i.Label==MenuKey(target)).ToList();
        if(matches.Count!=1)throw new IOException(target+" menüde tek ve güvenilir bir kayıt olarak okunamadı.");
        return matches[0];
    }
    static OcrText TitleRead(Bitmap b,BridgeProfile p){
        if(b.Width!=p.Template.Width||b.Height!=p.Template.Height)throw new IOException("Tarayıcı alanı boyutu değişti. Şablonu aynı boyutta kullanın.");
        return Ocr.Read(b,new[]{p.Template.Anchor},false,3,"eng")[0];
    }
    public static string Current(Bitmap b,BridgeProfile p){
        var a=TitleRead(b,p);
        var candidates=p.Targets.Where(t=>HeadingMatches(a.Text,t.Heading)).ToList();
        if(a.Confidence<65||candidates.Count!=1)throw new IOException("Geçerli ekipman başlığı doğrulanamadı. İlk olarak kayıtlı ekipmanlardan birini açın. Okunan başlık: "+a.Text);
        return Logic.Normalize(candidates[0].Heading);
    }
    public static string Digest(Bitmap b,Box area){
        if(area==null||!area.Inside(b))throw new IOException("Alan görüntüye sığmıyor.");
        using(var crop=b.Clone(area.Rect(),System.Drawing.Imaging.PixelFormat.Format24bppRgb))
        using(var ms=new MemoryStream())using(var hash=SHA256.Create()){
            crop.Save(ms,System.Drawing.Imaging.ImageFormat.Png);return Convert.ToBase64String(hash.ComputeHash(ms.ToArray()));
        }
    }
    public static Page CreatePage(Bitmap b,BridgeProfile profile,BridgeTarget target){
        var p=Store.Copy(profile.Template);p.Name=profile.Name+" / "+target.Menu;var title=TitleRead(b,profile);
        if(title.Confidence<65||!HeadingMatches(title.Text,target.Heading))throw new IOException(target.Menu+" başlığı okunamadı: "+title.Text);
        // Sweep.Evaluate checks the whole OCR heading, including companion equipment. Use
        // the same multilingual engine as Sweep to retain exact snapshot verification.
        var complete=Ocr.Read(b,new[]{p.Anchor})[0];
        if(complete.Confidence<60||!HeadingMatches(complete.Text,target.Heading))throw new IOException("Tam ekipman başlığı doğrulanamadı.");
        p.AnchorText=complete.Text;
        if(profile.HeaterBody!=null)p.Rules.AddRange(HeaterTable.Build(b,profile.HeaterBody,profile.HeaterRows,profile.HeaterThreshold));
        foreach(var r in p.Rules){
            string type=r.CodeArea!=null?r.ExpectedCode+"|"+r.Kind:r.Id;
            r.Id=profile.Id+"|"+Logic.Normalize(target.Menu)+"|"+type;
            r.Name=r.CodeArea!=null?r.Name:target.Menu+" / "+r.Name;
        }
        if(p.Rules.Select(r=>r.Id).Distinct().Count()!=p.Rules.Count)throw new IOException("Ekipman kimlikleri çakışıyor.");
        return p;
    }
}
internal sealed class BridgeSession {
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Native.Rect r);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsChild(IntPtr h,IntPtr child);
    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr h,ref Point p);
    [DllImport("user32.dll")] static extern IntPtr ChildWindowFromPointEx(IntPtr h,Point p,uint flag);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder s,int n);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll")] static extern IntPtr GetLastActivePopup(IntPtr h);
    [DllImport("user32.dll",SetLastError=true)] static extern bool PostMessage(IntPtr h,uint msg,IntPtr wp,IntPtr lp);
    readonly IntPtr form,browser;readonly CancellationToken token;
    readonly Dictionary<string,Box> menuLocations=new Dictionary<string,Box>();
    public BridgeSession(IntPtr f,IntPtr b,CancellationToken c){form=f;browser=b;token=c;}
    public void Wait(int ms){if(token.WaitHandle.WaitOne(ms))throw new OperationCanceledException("Tur durduruldu.");}
    void Guard(){
        token.ThrowIfCancellationRequested();
        if(!Native.IsWindow(form)||!Native.IsWindow(browser)||!IsChild(form,browser)||!IsWindowVisible(form)||!IsWindowVisible(browser)||IsIconic(form)||!IsWindowEnabled(form)||GetLastActivePopup(form)!=form)
            throw new IOException("Köprü penceresi kapalı, küçültülmüş veya üzerinde iletişim kutusu var.");
    }
    Rectangle Bounds(IntPtr h){Native.Rect r;if(!GetWindowRect(h,out r))throw new IOException("Tarayıcı konumu okunamadı.");return Rectangle.FromLTRB(r.L,r.T,r.R,r.B);}
    public Bitmap Frame(){
        Guard();var f=Bounds(form);var b=Bounds(browser);
        using(var img=Native.Capture(form,true,true)){
            Guard();
            if(img==null||f!=Bounds(form)||b!=Bounds(browser)||img.Size!=f.Size||!f.Contains(b))throw new IOException("Explorer görüntüsü alınamadı veya pencere hareket etti.");
            return img.Clone(new Rectangle(b.X-f.X,b.Y-f.Y,b.Width,b.Height),System.Drawing.Imaging.PixelFormat.Format24bppRgb);
        }
    }
    IntPtr Canvas(Point absolute,out Point local){
        IntPtr h=browser;local=absolute;
        for(int i=0;i<24;i++){
            local=absolute;if(!ScreenToClient(h,ref local))throw new IOException("Java konumu okunamadı.");
            var next=ChildWindowFromPointEx(h,local,1);
            if(next==IntPtr.Zero||next==h)break;h=next;
        }
        var name=new StringBuilder(200);GetClassName(h,name,name.Capacity);
        if(name.ToString()!="SunAwtCanvas"||!IsChild(browser,h)||!IsWindowVisible(h)||!IsWindowEnabled(h))throw new IOException("Gömülü Java menüsü (SunAwtCanvas) bulunamadı. Güvenli tıklama yapılamıyor.");
        uint pid;GetWindowThreadProcessId(h,out pid);
        using(var proc=Process.GetProcessById((int)pid)){
            if(!new[]{"jp2launcher","java","javaw"}.Contains(proc.ProcessName.ToLowerInvariant()))throw new IOException("Java işlemi doğrulanmadı.");
        }
        local=absolute;if(!ScreenToClient(h,ref local)||local.X<0||local.Y<0||local.X>32767||local.Y>32767)throw new IOException("Java tıklama noktası doğrulanamadı.");
        return h;
    }
    public void ClickVerified(Box box,string fingerprint,Size size){
        Guard();var b=Bounds(browser);if(b.Size!=size)throw new IOException("Tarayıcı ölçüsü değişti.");
        using(var img=Frame()){
            if(img.Size!=size||BridgeLogic.Digest(img,box)!=fingerprint)throw new IOException("Gezinme bağlantısı değişti.");
        }
        var point=new Point(b.X+box.X+box.W/2,b.Y+box.Y+box.H/2);
        Point local,confirm;var child=Canvas(point,out local);Guard();
        if(Bounds(browser)!=b||Canvas(point,out confirm)!=child||confirm!=local)throw new IOException("Java bağlantısı hareket etti.");
        var xy=new IntPtr(local.X|(local.Y<<16));Guard();
        // AWT hover/target processing precedes its press/release. Keep all input
        // inside the verified Java child; never move the physical mouse or focus another window.
        if(!PostMessage(child,0x200,IntPtr.Zero,xy))throw new IOException("Java hareket iletisi gönderilemedi. Windows kodu: "+Marshal.GetLastWin32Error());
        if(!PostMessage(child,0x201,new IntPtr(1),xy))throw new IOException("Java basma iletisi gönderilemedi. Windows kodu: "+Marshal.GetLastWin32Error());
        if(!PostMessage(child,0x202,IntPtr.Zero,xy))throw new IOException("Java bırakma iletisi gönderilemedi. Windows kodu: "+Marshal.GetLastWin32Error());
    }
    public void Navigate(BridgeProfile profile,BridgeTarget target){
        BridgeMenuItem chosen;string current;string titleImage;
        using(var img=Frame()){
            current=BridgeLogic.Current(img,profile);
            if(current==Logic.Normalize(target.Heading))return;
            string targetKey=BridgeLogic.MenuKey(target.Menu);Box saved;
            chosen=null;
            if(menuLocations.TryGetValue(targetKey,out saved)){
                var actual=BridgeLogic.ReadCell(img,saved);
                if(actual!=null&&actual.Label==targetKey)chosen=actual;
            }
            if(chosen==null){
                var visible=BridgeLogic.MenuItems(img,profile);
                menuLocations.Clear();
                foreach(var group in visible.GroupBy(i=>i.Label).Where(g=>g.Count()==1))menuLocations[group.Key]=group.First().Area;
                chosen=BridgeLogic.Unique(visible,target.Menu);
            }
            titleImage=BridgeLogic.Digest(img,profile.Template.Anchor);
        }
        var b=Bounds(browser);var point=new Point(b.X+chosen.Area.X+chosen.Area.W/2,b.Y+chosen.Area.Y+chosen.Area.H/2);
        Point local;var child=Canvas(point,out local);
        using(var img=Frame()){
            if(img.Size!=b.Size||BridgeLogic.Digest(img,profile.Template.Anchor)!=titleImage||BridgeLogic.Digest(img,chosen.Area)!=chosen.Fingerprint)throw new IOException("Menü veya başlık değişti. Gezinme durduruldu.");
        }
        Point confirm;Guard();
        if(Bounds(browser)!=b||Canvas(point,out confirm)!=child||confirm!=local)throw new IOException("Java menüsü hareket etti.");
        var xy=new IntPtr(local.X|(local.Y<<16));Guard();
        if(!PostMessage(child,0x201,new IntPtr(1),xy)||!PostMessage(child,0x202,IntPtr.Zero,xy))throw new IOException("Java menü tıklaması başarısız.");
    }
    public TourReport Run(BridgeProfile profile,Memory memory,int delay,Action<string> progress){
        profile.Validate();menuLocations.Clear();var report=new TourReport{Total=profile.Targets.Count};int n=0;
        try{
            for(;n<profile.Targets.Count;n++){
                var t=profile.Targets[n];progress((n+1)+"/"+profile.Targets.Count+" • "+t.Menu);
                Navigate(profile,t);Wait(delay*1000);
                Page p;PageResult a,b;
                using(var frame=Frame()){p=BridgeLogic.CreatePage(frame,profile,t);a=Sweep.Evaluate(frame,p);}
                Wait(1200);using(var frame=Frame())b=Sweep.Evaluate(frame,p);
                if(a.Error!=null||b.Error!=null)throw new IOException("Hedef sayfa doğrulanmadı: "+t.Menu);
                report.Collect(p,profile.ListNormal,a,b,memory);
            }
        }catch(Exception e){
            report.Failure=e is OperationCanceledException?"Tur durduruldu.":e.Message;
            if(n<profile.Targets.Count)report.Issue(profile.Targets[n].Menu,report.Failure);
            for(int i=n+1;i<profile.Targets.Count;i++)report.Issue(profile.Targets[i].Menu,"Sayfa taranmadı.");
        }
        report.End=DateTime.Now;return report;
    }
}
}
