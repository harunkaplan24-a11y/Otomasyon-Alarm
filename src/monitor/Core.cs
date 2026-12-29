using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace AlarmMonitor {
public sealed class Box {
    public int X{get;set;} public int Y{get;set;} public int W{get;set;} public int H{get;set;}
    public static Box From(Rectangle r){return new Box{X=r.X,Y=r.Y,W=r.Width,H=r.Height};}
    public Rectangle Rect(){return new Rectangle(X,Y,W,H);}
    public bool Inside(Bitmap b){return X>=0&&Y>=0&&W>=3&&H>=3&&W<=b.Width&&H<=b.Height&&X<=b.Width-W&&Y<=b.Height-H;}
}
public sealed class Rule {
    public string Id{get;set;} public string Name{get;set;} public string Kind{get;set;}
    public Box Area{get;set;} public string AlarmWords{get;set;} public string NormalWords{get;set;}
    public decimal Threshold{get;set;} public bool Baseline{get;set;}
    public override string ToString(){return Name+" ("+(Kind=="tank"?"Depo":"Durum")+")";}
}
public sealed class Page {
    public string Id{get;set;} public string Name{get;set;} public string Title{get;set;}
    public int Width{get;set;} public int Height{get;set;} public string AnchorText{get;set;}
    public Box Anchor{get;set;} public List<Rule> Rules{get;set;}
    public Page(){Rules=new List<Rule>();}
    public override string ToString(){return Name+" — "+Rules.Count+" alan";}
}
public sealed class Config {
    public List<Page> Pages{get;set;} public int Interval{get;set;} public int StaleMinutes{get;set;}
    public bool Background{get;set;} public bool Startup{get;set;}
    public string FaultSound{get;set;} public string TankSound{get;set;} public string HealthSound{get;set;}
    public Config(){Pages=new List<Page>();Interval=15;StaleMinutes=10;Background=true;FaultSound=TankSound=HealthSound="";}
}
public sealed class SavedAlarm {
    public bool Known{get;set;} public bool Active{get;set;} public bool Pending{get;set;}
    public string LastAlarmDate{get;set;} public string LastChanged{get;set;}
}
public sealed class Memory {
    public Dictionary<string,SavedAlarm> Alarms{get;set;}
    public Memory(){Alarms=new Dictionary<string,SavedAlarm>();}
}
public static class Store {
    public static readonly string Dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OtomasyonAlarm");
    public static readonly string ConfigFile=Path.Combine(Dir,"ayarlar.json"), MemoryFile=Path.Combine(Dir,"alarm_hafiza.json"), HistoryFile=Path.Combine(Dir,"alarm_gecmisi.csv");
    static JavaScriptSerializer Serializer(){return new JavaScriptSerializer{MaxJsonLength=8*1024*1024};}
    public static T Load<T>(string path) where T:new(){
        if(!File.Exists(path))return new T();
        T v=Serializer().Deserialize<T>(File.ReadAllText(path,Encoding.UTF8));
        if(v==null)throw new IOException("Dosya okunamadı: "+Path.GetFileName(path)); return v;
    }
    public static T Copy<T>(T v){var s=Serializer();return s.Deserialize<T>(s.Serialize(v));}
    public static void Write<T>(string path,T v){
        Directory.CreateDirectory(Dir);
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllText(tmp,Serializer().Serialize(v),new UTF8Encoding(false));if(File.Exists(path))File.Replace(tmp,path,path+".bak",true);else File.Move(tmp,path);}
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    static string Csv(string v){return "\""+(v??"").Replace("\"","\"\"").Replace("\r"," ").Replace("\n"," ")+"\"";}
    public static void Log(string page,string name,string evt,string value){
        Directory.CreateDirectory(Dir);
        if(!File.Exists(HistoryFile))File.WriteAllText(HistoryFile,"Tarih;Sayfa;Ekipman;Olay;Değer\r\n",new UTF8Encoding(true));
        File.AppendAllText(HistoryFile,String.Join(";",new[]{Csv(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")),Csv(page),Csv(name),Csv(evt),Csv(value)})+"\r\n",new UTF8Encoding(false));
    }
}
internal sealed class Reading {
    public int State=-1; // -1 unreadable, 0 explicitly normal, 1 active
    public string Text="";
    public static Reading Unknown(){return new Reading();}
}
internal static class Logic {
    public static string Normalize(string v){
        if(String.IsNullOrWhiteSpace(v))return "";
        string x=v.Replace('ı','i').Replace('İ','I').Normalize(NormalizationForm.FormD);
        var b=new StringBuilder();foreach(char c in x)if(CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark)b.Append(c);
        return Regex.Replace(b.ToString().ToUpperInvariant(),@"\s+"," ").Trim();
    }
    static bool Matches(string value,string options){return (options??"").Split(new[]{';','\n'},StringSplitOptions.RemoveEmptyEntries).Any(x=>Normalize(x)==value);}
    public static Reading Parse(Rule r,string txt,double confidence){
        if(confidence<65||String.IsNullOrWhiteSpace(txt))return Reading.Unknown();
        string s=txt.Trim();
        if(r.Kind=="tank"){
            if(!Regex.IsMatch(s,@"^\s*%?\s*\d{1,3}(?:[.,]\d{1,2})?\s*%?\s*$"))return Reading.Unknown();
            decimal v;if(!Decimal.TryParse(s.Replace("%","").Trim().Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out v)||v<0||v>100)return Reading.Unknown();
            return new Reading{State=v>r.Threshold?1:0,Text=v.ToString("0.##",CultureInfo.GetCultureInfo("tr-TR"))+"%"};
        }
        string norm=Normalize(s);bool a=Matches(norm,r.AlarmWords),n=Matches(norm,r.NormalWords);
        if(a==n)return Reading.Unknown();return new Reading{State=a?1:0,Text=s};
    }
    public static string Transition(SavedAlarm a,Rule r,int state,DateTime now){
        if(state<0)return null;
        string day=now.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
        if(a.Known&&a.Active==(state==1))return null;
        bool first=!a.Known;a.Known=true;a.Active=state==1;a.LastChanged=now.ToString("o");
        if(!a.Active){a.Pending=false;return first?"İlk normal okuma":"Alarm kalktı";}
        bool suppress=(first&&r.Baseline)||a.LastAlarmDate==day;
        a.Pending=!suppress;a.LastAlarmDate=day;
        return suppress?(first?"Mevcut alarm hafızaya alındı":"Gün içi tekrar (sessiz)"):"Yeni alarm";
    }
    public static bool Tests(){
        var r=new Rule{Kind="tank",Threshold=92,Baseline=true};
        if(Parse(r,"% 92,0",99).State!=0||Parse(r,"97,1 %",99).State!=1||Parse(r,"192%",99).State!=-1||Parse(r,"95%",40).State!=-1)return false;
        var f=new Rule{Kind="fault",AlarmWords="ARIZA;ALARM;ARIZA VAR",NormalWords="ARIZA YOK;NORMAL",Baseline=true};
        if(Parse(f,"Arıza YOK",90).State!=0||Parse(f,"Arıza",90).State!=1||Parse(f,"ARIZA NORMAL",90).State!=-1)return false;
        DateTime d=new DateTime(2026,12,29,10,0,0);var a=new SavedAlarm();
        Transition(a,f,1,d);if(!a.Active||a.Pending)return false;
        Transition(a,f,-1,d);if(!a.Active)return false;
        Transition(a,f,0,d);Transition(a,f,1,d);if(a.Pending)return false;
        Transition(a,f,0,d);Transition(a,f,1,d.AddDays(1));if(!a.Pending)return false;
        a.Pending=false;Transition(a,f,1,d.AddDays(2));if(a.Pending)return false;
        return true;
    }
}
internal sealed class WindowItem {
    public IntPtr H;public string Title;public override string ToString(){return Title+" ["+H.ToInt64().ToString("X")+"]";}
}
internal static class Native {
    internal delegate bool EnumProc(IntPtr h,IntPtr data);
    [StructLayout(LayoutKind.Sequential)] internal struct Rect {public int L,T,R,B;}
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f,IntPtr p);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect r);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder b,int n);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
    [DllImport("user32.dll")] internal static extern bool SetProcessDPIAware();
    [DllImport("winmm.dll",CharSet=CharSet.Unicode)] internal static extern int mciSendString(string s,StringBuilder r,int n,IntPtr hwnd);
    public static string Title(IntPtr h){var b=new StringBuilder(500);GetWindowText(h,b,b.Capacity);return Regex.Replace(b.ToString(),@"(?i)(https?://\S+|[?&]?(?:sid|token|sessionid)\s*=\s*\S+)","[gizli]").Trim();}
    static bool Eligible(IntPtr h){
        try{uint pid;GetWindowThreadProcessId(h,out pid);using(var p=Process.GetProcessById((int)pid)){var s=p.ProcessName.ToLowerInvariant();return s=="iexplore"||s=="msedge"||s=="javaw"||s=="java"||s=="jp2launcher"||s=="javaws";}}
        catch{return false;}
    }
    public static List<WindowItem> Windows(){
        var list=new List<WindowItem>();
        EnumWindows(delegate(IntPtr h,IntPtr p){
            if(list.Count>=80)return false;
            if(IsWindowVisible(h)&&Eligible(h)){
                string t=Title(h);if(t.Length>0&&!Regex.IsMatch(t,@"(?i)login|sign in|password|parola|şifre|giriş"))list.Add(new WindowItem{H=h,Title=t});
            }return true;
        },IntPtr.Zero);return list;
    }
    public static int CaptureChild(IntPtr h,string dest,bool background){
        if(!IsWindow(h)||!Eligible(h)||!IsWindowVisible(h)||IsIconic(h))return 2;
        Rect r;if(!GetWindowRect(h,out r))return 3;
        int w=r.R-r.L,hg=r.B-r.T;if(w<40||hg<40||w>5000||hg>3500)return 4;
        using(var b=new Bitmap(w,hg,PixelFormat.Format24bppRgb)){
            using(var g=Graphics.FromImage(b)){
                g.Clear(Color.Black);
                if(GetForegroundWindow()==h){
                    Rectangle intersect=Rectangle.Intersect(new Rectangle(r.L,r.T,w,hg),SystemInformation.VirtualScreen);
                    if(intersect.IsEmpty)return 5;
                    g.CopyFromScreen(intersect.X,intersect.Y,intersect.X-r.L,intersect.Y-r.T,intersect.Size,CopyPixelOperation.SourceCopy);
                }else{
                    if(!background)return 6;
                    IntPtr dc=g.GetHdc();bool ok=false;try{ok=PrintWindow(h,dc,2);if(!ok)ok=PrintWindow(h,dc,0);}finally{g.ReleaseHdc(dc);}
                    if(!ok)return 7;
                }
            }
            int min=255,max=0;
            for(int y=0;y<hg;y+=Math.Max(1,hg/25))for(int x=0;x<w;x+=Math.Max(1,w/25)){var c=b.GetPixel(x,y);int v=(c.R+c.G+c.B)/3;min=Math.Min(min,v);max=Math.Max(max,v);}
            if(max-min<8)return 8;
            b.Save(dest,ImageFormat.Png);return 0;
        }
    }
    public static Bitmap Capture(IntPtr h,bool background){
        string path=Path.Combine(Path.GetTempPath(),"OA-"+Guid.NewGuid().ToString("N")+".png");
        try{
            var pi=new ProcessStartInfo(Application.ExecutablePath,"--capture "+h.ToInt64().ToString(CultureInfo.InvariantCulture)+" "+(background?"1":"0")+" \""+path+"\""){UseShellExecute=false,CreateNoWindow=true};
            using(var p=Process.Start(pi)){if(!p.WaitForExit(5000)){p.Kill();p.WaitForExit(1000);return null;}if(p.ExitCode!=0||!File.Exists(path))return null;}
            using(var image=new Bitmap(path))return new Bitmap(image);
        }catch{return null;}finally{try{File.Delete(path);}catch{}}
    }
}
internal sealed class OcrText {public string Text="";public double Confidence=-1;}
internal static class Ocr {
    public static readonly string Dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ocr");
    public static readonly string Exe=Path.Combine(Dir,"tesseract.exe");
    static string Quote(string s){return "\""+s+"\"";}
    public static bool Installed(){return File.Exists(Exe)&&File.Exists(Path.Combine(Dir,@"tessdata\eng.traineddata"))&&File.Exists(Path.Combine(Dir,@"tessdata\tur.traineddata"));}
    // One run for a page's isolated value fields. Coordinates from TSV map words back to crops.
    public static OcrText[] Read(Bitmap image,IList<Box> boxes,bool numeric=false,int scale=3,string language=null){
        var res=boxes.Select(x=>new OcrText()).ToArray();if(boxes.Count==0)return res;
        if(!Installed())throw new IOException("OCR klasörü eksik. ZIP dosyasını tüm klasörleriyle çıkarın.");
        const int gap=24;int width=20,height=gap;
        var positions=new List<Rectangle>();
        foreach(var b in boxes){
            if(b==null||!b.Inside(image))throw new IOException("Tanımlı alan ekran boyutuyla uyuşmuyor.");
            width=Math.Max(width,b.W*scale+2*gap);positions.Add(new Rectangle(gap,height,b.W*scale,b.H*scale));height+=b.H*scale+gap;
        }
        if((long)width*height>25000000L||width>12000||height>16000)throw new IOException("OCR alanları çok büyük; daha küçük değer kutuları seçin.");
        string path=Path.Combine(Path.GetTempPath(),"OA-OCR-"+Guid.NewGuid().ToString("N")+".png");
        try{
            using(var mosaic=new Bitmap(width,height,PixelFormat.Format24bppRgb)){
                using(var g=Graphics.FromImage(mosaic)){g.Clear(Color.White);g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    for(int i=0;i<boxes.Count;i++){
                        Rectangle rr=positions[i];g.DrawImage(image,rr,boxes[i].Rect(),GraphicsUnit.Pixel);

                    }
                }
                mosaic.Save(path,ImageFormat.Png);
            }
            string args=Quote(path)+" stdout --tessdata-dir "+Quote(Path.Combine(Dir,"tessdata"))+" -l "+(language??(numeric?"eng":"tur+eng"))+" --oem 1 --psm "+(boxes.Count==1?"7":"6")+(numeric?" -c tessedit_char_whitelist=0123456789,.%":"")+" -c tessedit_create_tsv=1";
            var psi=new ProcessStartInfo(Exe,args){WorkingDirectory=Dir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
            psi.EnvironmentVariables["OMP_THREAD_LIMIT"]="2";
            var sb=new StringBuilder();var err=new StringBuilder();
            using(var proc=new Process()){
                proc.StartInfo=psi;proc.OutputDataReceived+=delegate(object sender,DataReceivedEventArgs e){if(e.Data!=null)sb.AppendLine(e.Data);};proc.ErrorDataReceived+=delegate(object sender,DataReceivedEventArgs e){if(e.Data!=null)err.AppendLine(e.Data);};
                proc.Start();proc.BeginOutputReadLine();proc.BeginErrorReadLine();
                if(!proc.WaitForExit(18000)){proc.Kill();proc.WaitForExit(1000);throw new IOException("OCR zaman aşımı.");}proc.WaitForExit();
                if(proc.ExitCode!=0)throw new IOException("OCR çalıştırılamadı: "+err.ToString().Substring(0,Math.Min(160,err.Length)));
            }
            if(!sb.ToString().Contains("level\tpage_num"))throw new IOException("OCR konum tablosu üretilemedi.");
            foreach(string line in sb.ToString().Split('\n')){
                string[] f=line.TrimEnd('\r').Split(new[]{'\t'},12);int x,y,w,h;double conf;
                if(f.Length!=12||f[0]!="5"||!Int32.TryParse(f[6],out x)||!Int32.TryParse(f[7],out y)||!Int32.TryParse(f[8],out w)||!Int32.TryParse(f[9],out h)||!Double.TryParse(f[10],NumberStyles.Float,CultureInfo.InvariantCulture,out conf)||conf<0||String.IsNullOrWhiteSpace(f[11]))continue;
                for(int i=0;i<positions.Count;i++)if(positions[i].Contains(x+w/2,y+h/2)){
                    var t=res[i];t.Text=(t.Text+" "+f[11]).Trim();t.Confidence=t.Confidence<0?conf:Math.Min(t.Confidence,conf);break;
                }
            }return res;
        }finally{try{File.Delete(path);}catch{}}
    }
    public static OcrText[] ReadNumbers(Bitmap image,IList<Box> boxes){
        var result=Read(image,boxes,true,2,"eng");
        var rule=new Rule{Kind="tank",Threshold=92};
        for(int i=0;i<result.Length;i++){
            if(Logic.Parse(rule,result[i].Text,result[i].Confidence).State>=0)continue;
            var passes=new List<OcrText>{result[i],Read(image,new[]{boxes[i]},true,3,"eng")[0],Read(image,new[]{boxes[i]},true,4,"tur+eng")[0]};
            string diagnostic=Environment.GetEnvironmentVariable("OA_OCR_TEST_REPORT");
            if(!String.IsNullOrEmpty(diagnostic))File.AppendAllText(diagnostic,"Numeric passes: "+String.Join(" | ",passes.Select(q=>q.Text+" @ "+q.Confidence))+"\r\n",Encoding.UTF8);
            var votes=new Dictionary<string,List<OcrText>>();
            foreach(var q in passes){
                if(q.Confidence<0)continue;
                var v=Logic.Parse(rule,q.Text,100);
                if(v.State<0)continue;
                List<OcrText> matches;if(!votes.TryGetValue(v.Text,out matches)){matches=new List<OcrText>();votes[v.Text]=matches;}matches.Add(q);
            }
            var best=votes.OrderByDescending(x=>x.Value.Count).FirstOrDefault();
            // Independent rendering/model agreement, with at least one sufficiently
            // confident read; contradictory numeric candidates stay unknown.
            if(best.Value!=null&&best.Value.Count>=2&&votes.Count==1&&(best.Value.Any(q=>q.Confidence>=65)||best.Value.Count==3&&best.Value.All(q=>q.Confidence>=35)&&best.Value.Any(q=>q.Confidence>=45))){
                result[i]=new OcrText{Text=best.Key,Confidence=65};
            }else result[i]=new OcrText();
        }
        return result;
    }
    public static bool SelfTest(){
        using(var b=new Bitmap(460,160)){
            using(var g=Graphics.FromImage(b))using(var font=new Font("Arial",22,FontStyle.Bold)){g.Clear(Color.White);g.DrawString("ARIZA",font,Brushes.Black,5,5);g.DrawString("97,1 %",font,Brushes.Black,5,85);}
            var fault=Read(b,new[]{new Box{X=0,Y=0,W=220,H=58}})[0];
            var tank=ReadNumbers(b,new[]{new Box{X=0,Y=78,W=220,H=58}})[0];
            string report=Environment.GetEnvironmentVariable("OA_OCR_TEST_REPORT");
            if(!String.IsNullOrEmpty(report))File.AppendAllText(report,"Fault: "+fault.Text+" conf="+fault.Confidence+"\r\nTank: "+tank.Text+" conf="+tank.Confidence,Encoding.UTF8);
            return Logic.Parse(new Rule{Kind="fault",AlarmWords="ARIZA",NormalWords="NORMAL"},fault.Text,fault.Confidence).State==1&&Logic.Parse(new Rule{Kind="tank",Threshold=92},tank.Text,tank.Confidence).State==1;
        }
    }
}
internal sealed class PageResult {
    public Page Page;public string Error; public string Fingerprint;public Dictionary<string,Reading> Readings=new Dictionary<string,Reading>();
}
internal static class Sweep {
    static string Fingerprint(Bitmap b,Page p){
        var sb=new StringBuilder();
        // Fingerprint window pixels in memory: no image is stored or transmitted.
        for(int y=0;y<b.Height;y+=Math.Max(1,b.Height/60))for(int x=0;x<b.Width;x+=Math.Max(1,b.Width/80))sb.Append(b.GetPixel(x,y).ToArgb().ToString("X8"));
        foreach(Box a in new[]{p.Anchor}.Concat(p.Rules.Select(r=>r.Area))){
            if(!a.Inside(b))continue;for(int y=a.Y;y<a.Y+a.H;y+=Math.Max(1,a.H/12))for(int x=a.X;x<a.X+a.W;x+=Math.Max(1,a.W/16))sb.Append(b.GetPixel(x,y).ToArgb().ToString("X8"));
        }
        using(var h=SHA256.Create())return Convert.ToBase64String(h.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString())));
    }
    public static bool AnchorMatches(Bitmap b,Page p){
        if(p.Anchor==null||p.Width!=b.Width||p.Height!=b.Height||!p.Anchor.Inside(b))return false;
        var a=Ocr.Read(b,new[]{p.Anchor})[0];string expected=Logic.Normalize(p.AnchorText);
        return expected.Length>=3&&a.Confidence>=60&&Logic.Normalize(a.Text)==expected;
    }
    public static PageResult Evaluate(Bitmap b,Page p){
        var result=new PageResult{Page=p};
        if(!AnchorMatches(b,p)){result.Error="Sayfa doğrulama yazısı/boyutu eşleşmedi.";return result;}
        result.Fingerprint=Fingerprint(b,p);
        // Split very long page lists to avoid huge images.
        foreach(string kind in new[]{"fault","tank"}){
            var group=p.Rules.Where(r=>r.Kind==kind).ToList();
            for(int i=0;i<group.Count;i+=15){
                var rules=group.Skip(i).Take(15).ToList();var boxes=rules.Select(r=>r.Area).ToList();var data=kind=="tank"?Ocr.ReadNumbers(b,boxes):Ocr.Read(b,boxes);
                for(int n=0;n<rules.Count;n++)result.Readings[rules[n].Id]=Logic.Parse(rules[n],data[n].Text,data[n].Confidence);
            }
        }return result;
    }
    public static List<PageResult> Run(Config cfg){
        var windows=Native.Windows();var cache=new Dictionary<IntPtr,Bitmap>();var results=new List<PageResult>();
        try{
            foreach(Page p in cfg.Pages){
                var result=new PageResult{Page=p,Error="Sayfa bulunamadı / görünmüyor / oturum kapanmış olabilir."};int matched=0;
                foreach(var w in windows.Where(x=>x.Title==p.Title)){
                    try{
                        Bitmap b;if(!cache.TryGetValue(w.H,out b)){b=Native.Capture(w.H,cfg.Background);cache[w.H]=b;}
                        if(b==null)continue;
                        var candidate=Evaluate(b,p);if(candidate.Error!=null){if(matched==0)result.Error=candidate.Error;continue;}
                        matched++;result=candidate;
                        if(matched>1){result=new PageResult{Page=p,Error="Aynı sayfa birden fazla pencerede bulundu; tekini açık bırakın."};break;}
                    }catch(Exception ex){if(matched==0)result.Error=ex.Message;}
                }
                results.Add(result);
            }return results;
        }finally{foreach(var b in cache.Values)if(b!=null)b.Dispose();}
    }
}
}
