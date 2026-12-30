using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace AlarmMonitor {
public sealed class TourStep {
    public string PageId{get;set;}
    public bool ListNormal{get;set;}
    public string LinkText{get;set;}
    public Box Link{get;set;}
    public string NextId{get;set;}
    public string Signature{get;set;}
    public void ClearLink(){Link=null;LinkText=NextId=Signature=null;}
}
public sealed class TourPlan {
    public List<TourStep> Steps{get;set;}
    public int WaitSeconds{get;set;}
    public int RepeatMinutes{get;set;}
    public TourPlan(){Steps=new List<TourStep>();WaitSeconds=4;RepeatMinutes=0;}
    public Page Resolve(Config cfg,int index){
        var p=cfg.Pages.FirstOrDefault(a=>a.Id==Steps[index].PageId);
        if(p==null)throw new IOException((index+1)+". adımın sayfası kaldırılmış.");
        return p;
    }
    public bool NeedsLink(int i){return Steps.Count>1&&(i<Steps.Count-1||RepeatMinutes>0);}
    public void Validate(Config cfg){
        if(Steps.Count==0||WaitSeconds<2||WaitSeconds>120||RepeatMinutes<0||RepeatMinutes>1440)throw new IOException("Önce tur sayfalarını seçin.");
        for(int i=0;i<Steps.Count;i++){
            Page p=Resolve(cfg,i);TourStep s=Steps[i];
            if(p.Anchor==null||String.IsNullOrWhiteSpace(p.AnchorText)||p.AnchorText.Trim().Length<3)throw new IOException(p.Name+" başlığını tanımlayın.");
            if(!NeedsLink(i))continue;
            Page next=Resolve(cfg,(i+1)%Steps.Count);
            if(Logic.Normalize(p.AnchorText)==Logic.Normalize(next.AnchorText))throw new IOException("Ardışık iki sayfanın başlığı aynı olamaz. Sayfaya özgü başlık seçin.");
            if(s.NextId!=next.Id||s.Link==null||!TourWindow.Allowed(s.LinkText)||String.IsNullOrEmpty(s.Signature))throw new IOException((i+1)+". adım için "+next.Name+" bağlantısını tanıtın.");
            if(p.Width!=next.Width||p.Height!=next.Height)throw new IOException("Tur sayfaları aynı pencere boyutunda olmalı.");
            if(p.Rules.SelectMany(r=>r.Areas()).Concat(new[]{p.Anchor}).Any(b=>b.Rect().IntersectsWith(s.Link.Rect())))throw new IOException(p.Name+" bağlantısı veri alanı veya başlıkla çakışıyor.");
        }
        if(!Steps.Any(s=>cfg.Pages.Any(p=>p.Id==s.PageId&&p.Rules.Count!=0)))throw new IOException("En az bir ölçüm alanı ekleyin.");
    }
}
internal interface ITourSource {
    PageResult Sample(Page p);
    void Navigate(Page current,TourStep step,Page next);
    void Wait(int milliseconds);
}
internal sealed class TourRunner {
    public static TourReport Run(Config cfg,TourPlan plan,Memory memory,ITourSource source,Action<string> progress){
        plan.Validate(cfg);
        var report=new TourReport{Total=plan.Steps.Count};int i=0;
        try{
            for(;i<report.Total;i++){
                var s=plan.Steps[i];Page p=plan.Resolve(cfg,i);
                progress((i+1)+" / "+report.Total+"   •   "+p.Name+" okunuyor");
                var first=source.Sample(p);
                if(first.Error!=null)throw new IOException(first.Error);
                source.Wait(1100);
                var second=source.Sample(p);
                if(second.Error!=null)throw new IOException(second.Error);
                report.Collect(p,s.ListNormal,first,second,memory);
                if(plan.NeedsLink(i)){
                    Page next=plan.Resolve(cfg,(i+1)%report.Total);
                    progress(p.Name+" → "+next.Name+"   •   Bağlantı doğrulanıyor");
                    source.Navigate(p,s,next);
                    source.Wait(plan.WaitSeconds*1000);
                    if(i==report.Total-1){
                        var end=source.Sample(next);
                        if(end.Error!=null)throw new IOException("İlk sayfaya dönüş doğrulanamadı. "+end.Error);
                    }
                }
            }
        }catch(Exception e){
            report.Failure=e.Message;
            report.Issue(plan.Resolve(cfg,i).Name,e.Message);
            for(int k=i+1;k<report.Total;k++)report.Issue(plan.Resolve(cfg,k).Name,"Tur durdu. Sayfa taranmadı.");
        }
        report.End=DateTime.Now;return report;
    }
}
// Navigation is confined to the selected IE window, never the global cursor.
// A user-trained menu label, the source page and an unchanged image must agree.
internal sealed class TourWindow:ITourSource {
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Native.Rect r);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr h,ref Point p);
    [DllImport("user32.dll")] static extern IntPtr ChildWindowFromPointEx(IntPtr h,Point p,uint flags);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder text,int len);
    [DllImport("user32.dll",SetLastError=true)] static extern bool PostMessage(IntPtr h,uint msg,IntPtr wp,IntPtr lp);
    [DllImport("user32.dll")] static extern IntPtr GetLastActivePopup(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsChild(IntPtr parent,IntPtr child);
    readonly IntPtr window;
    readonly string title;
    readonly uint pid;
    readonly CancellationToken cancel;
    public TourWindow(WindowItem w,CancellationToken cancelToken){
        if(w==null||!IsIE(w.H))throw new IOException("Tur için ayrı bir Internet Explorer penceresi seçin.");
        window=w.H;title=w.Title;cancel=cancelToken;pid=ProcessId(window);
    }
    static uint ProcessId(IntPtr h){uint id;GetWindowThreadProcessId(h,out id);return id;}
    static string Class(IntPtr h){var text=new StringBuilder(200);GetClassName(h,text,200);return text.ToString();}
    public static bool IsIE(IntPtr h){
        try{using(var p=Process.GetProcessById((int)ProcessId(h)))return p.ProcessName.ToLowerInvariant()=="iexplore"&&Class(h)=="IEFrame";}catch{return false;}
    }
    public static bool Allowed(string value){
        string t=Logic.Normalize(value);
        // Positive list of page names, never command/state controls.
        return Regex.IsMatch(t,@"^(ANA SAYFA|KLIMA SANTRALLERI|FANLAR|EGZOZ FANLARI|ISITMA SISTEMI|SOGUTMA SISTEMI|SOGUTMA KULELERI|TRIJEN SISTEMI|DIGER SISTEMLER|ELEKTRIKLI ISITICILAR|ELEKTRIKLI ISITICI|ELK[.]? ISITICILAR|VAV|FCU|AMELIYATHANELER|[0-9]{1,3}[.]? KAT|(?:KS|EF|VAV|ELK|EI|EH|ISITICI|MH|T[0-9]|[A-Z][0-9]? BLOK)[ -](?:[A-Z]{1,2}[0-9]{0,2}[ -]){0,3}[0-9]{1,3}[A-Z]?|(?:MH|T[0-9]|[A-Z][0-9]? BLOK)[ -](?:K[0-9]{1,2}|ZK|[0-9]{1,2}[.]? KAT)|(?:KS|EF|VAV|T[0-9]|MH)[ -][A-Z]{1,2}[0-9]?)$")&&
            !Regex.IsMatch(t,@"\b(ON|OFF|AC|KAPA|SET|STOP|START|RESET|ALARM|ARIZA|DONMA|AUTO|MANUEL|KOMUT|DUR|FK|OK)\b");
    }
    public static string SignatureOf(Bitmap bmp,Box area){
        if(area==null||!area.Inside(bmp)||area.W<12||area.H<8||area.W>360||area.H>75)throw new IOException("Yalnızca menüdeki tek bağlantının yazısını çerçeveleyin.");
        var data=new byte[area.W*area.H*3];int i=0;
        for(int y=area.Y;y<area.Y+area.H;y++)for(int x=area.X;x<area.X+area.W;x++){
            var c=bmp.GetPixel(x,y);data[i++]=c.R;data[i++]=c.G;data[i++]=c.B;
        }
        using(var hash=System.Security.Cryptography.SHA256.Create())return Convert.ToBase64String(hash.ComputeHash(data));
    }
    public static void VerifyLink(Bitmap image,Page page,Box box,string label){
        if(!Allowed(label)||!Sweep.AnchorMatches(image,page))throw new IOException("İzin verilen menü adı veya kaynak sayfa başlığı eşleşmedi.");
        SignatureOf(image,box);
        var read=Ocr.Read(image,new[]{box})[0];
        if(read.Confidence<65||Logic.Normalize(read.Text)!=Logic.Normalize(label))
            throw new IOException("Bağlantı doğrulanamadı. Okunan metin: "+read.Text+" (güven "+read.Confidence.ToString("0")+")");
    }
    void Guard(){
        if(cancel.IsCancellationRequested)throw new OperationCanceledException("Operatör turu durdurdu.");
        if(!IsIE(window)||ProcessId(window)!=pid||Native.Title(window)!=title||!IsWindowVisible(window)||IsIconic(window)||!IsWindowEnabled(window)||
            Native.InForeground(window)||GetLastActivePopup(window)!=window)throw new IOException("Seçilen IE penceresi değişti, önde, küçültülmüş veya iletişim kutusu açık. Tur durdu.");
    }
    public Bitmap Frame(){
        Guard();var img=Native.Capture(window,true);
        if(img==null)throw new IOException("Java arka plan görüntüsü alınamadı.");
        try{Guard();return img;}catch{img.Dispose();throw;}
    }
    public PageResult Sample(Page p){
        using(var b=Frame()){
            var data=Sweep.Evaluate(b,p);Guard();return data;
        }
    }
    public void Wait(int ms){if(cancel.WaitHandle.WaitOne(ms))throw new OperationCanceledException("Operatör turu durdurdu.");}
    IntPtr Canvas(Point absolute,out Point client){
        IntPtr h=window;client=absolute;
        for(int j=0;j<24;j++){
            client=absolute;if(!ScreenToClient(h,ref client))break;
            IntPtr child=ChildWindowFromPointEx(h,client,1);
            if(child==h||child==IntPtr.Zero)break;
            h=child;
        }
        if(Class(h)!="SunAwtCanvas"||!IsChild(window,h)||!IsWindowVisible(h)||!IsWindowEnabled(h))throw new IOException("Java menü alanı doğrulanamadı. Tıklama iptal edildi.");
        using(var proc=Process.GetProcessById((int)ProcessId(h)))if(!String.Equals(proc.ProcessName,"jp2launcher",StringComparison.OrdinalIgnoreCase))throw new IOException("Java uygulama işlemi eşleşmedi.");
        client=absolute;if(!ScreenToClient(h,ref client)||client.X<0||client.Y<0||client.X>32767||client.Y>32767)throw new IOException("Pencere koordinatı doğrulanamadı.");
        return h;
    }
    public void Navigate(Page current,TourStep step,Page next){
        if(step.NextId!=next.Id)throw new IOException("Hedef bağlantısı değişti.");
        Box box=step.Link;
        string anchor;
        using(var first=Frame()){
            VerifyLink(first,current,box,step.LinkText);
            if(SignatureOf(first,box)!=step.Signature)throw new IOException("Menü görünümü değişmiş. Bağlantıyı yeniden tanıtın.");
            anchor=RegionDigest(first,current.Anchor);
            if(Sweep.AnchorMatches(first,next))throw new IOException("Hedef başlığı zaten görünür. Benzersiz başlık seçin.");
        }
        Native.Rect r;
        if(!GetWindowRect(window,out r))throw new IOException("IE konumu alınamadı.");
        var point=new Point(r.L+box.X+box.W/2,r.T+box.Y+box.H/2);
        Point local;var canvas=Canvas(point,out local);
        using(var last=Frame()){
            if(last.Width!=current.Width||last.Height!=current.Height||SignatureOf(last,box)!=step.Signature||RegionDigest(last,current.Anchor)!=anchor)
                throw new IOException("Görüntü değişti. Tıklama iptal edildi.");
        }
        Point check;Native.Rect after;Guard();
        if(!GetWindowRect(window,out after)||after.L!=r.L||after.T!=r.T||after.R!=r.R||after.B!=r.B||
            Canvas(point,out check)!=canvas||check!=local)throw new IOException("Java penceresi hareket etti.");
        var xy=new IntPtr(local.X|(local.Y<<16));
        Guard();
        if(!PostMessage(canvas,0x201,new IntPtr(1),xy)||!PostMessage(canvas,0x202,IntPtr.Zero,xy))
            throw new IOException("Menü tıklaması gönderilemedi. Tekrar denenmedi.");
    }
    static string RegionDigest(Bitmap b,Box a){
        using(var crop=b.Clone(a.Rect(),System.Drawing.Imaging.PixelFormat.Format24bppRgb))
        using(var stream=new MemoryStream())using(var sha=System.Security.Cryptography.SHA256.Create()){
            crop.Save(stream,System.Drawing.Imaging.ImageFormat.Png);return Convert.ToBase64String(sha.ComputeHash(stream.ToArray()));
        }
    }
}
}
