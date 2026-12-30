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
    public bool AlertUnexpected{get;set;} public decimal Low{get;set;} public decimal High{get;set;} public string Unit{get;set;}
    public Box HeaterCommandArea{get;set;} public Box HeaterStatusArea{get;set;}
    public Box CodeArea{get;set;} public string ExpectedCode{get;set;}
    public decimal HeaterThreshold{get;set;}
    public IEnumerable<Box> Areas(){return new[]{Area,HeaterCommandArea,HeaterStatusArea,CodeArea}.Where(x=>x!=null);}
    public Rule(){AlertUnexpected=true;Low=0;High=100;HeaterThreshold=25;Unit="";}
    public override string ToString(){return Name+" ("+(Kind=="tank"?"Depo":Kind=="range"?"Aralık":Kind=="heater"?"Isıtıcı kapalı / sıcak":"Durum")+")";}
}
public sealed class Page {
    public string Id{get;set;} public string Name{get;set;} public string Title{get;set;}
    public int Width{get;set;} public int Height{get;set;} public string AnchorText{get;set;}
    public Box Anchor{get;set;} public Box Heartbeat{get;set;} public List<Rule> Rules{get;set;}
    public Page(){Rules=new List<Rule>();}
    public override string ToString(){return Name+" — "+Rules.Count+" alan";}
}
public sealed class Config {
    public List<Page> Pages{get;set;} public int Interval{get;set;} public int StaleMinutes{get;set;}
    public bool Background{get;set;} public bool Startup{get;set;}
    public string FaultSound{get;set;} public string TankSound{get;set;} public string HealthSound{get;set;} public string HeaterSound{get;set;}
    public Config(){Pages=new List<Page>();Interval=15;StaleMinutes=10;Background=true;FaultSound=TankSound=HealthSound=HeaterSound="";}
}
public sealed class SavedAlarm {
    public bool Known{get;set;} public bool Active{get;set;} public bool Pending{get;set;}
    public string LastAlarmDate{get;set;} public string LastChanged{get;set;}
    public string ActiveKey{get;set;} public Dictionary<string,string> LastDates{get;set;}
    public SavedAlarm(){LastDates=new Dictionary<string,string>();}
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
    public string Text="",Key="",Label="";
    public int Confirmations=2;
    public static Reading Unknown(){return new Reading();}
}
internal static class Logic {
    public const string Critical="ARIZA; ARIZA VAR; ALARM; ALARM VAR; DONMA; DONMA VAR; DONMA ALARMI; DONMA RİSKİ; DONMA TERMOSTATI ARIZASI; TIMEOUT; TIME OUT; FK ALARM; HATA; HATA VAR; HABERLEŞME YOK; HABERLEŞME HATASI; BAĞLANTI YOK; BAĞLANTI HATASI";
    public const string DefaultNormal="NORMAL; ARIZA YOK; ALARM YOK; DONMA YOK; DONMA ALARMI YOK; HATA YOK; YOK; OK";
    public static string Normalize(string v){
        if(String.IsNullOrWhiteSpace(v))return "";
        string x=v.Replace('ı','i').Replace('İ','I').Normalize(NormalizationForm.FormD);
        var b=new StringBuilder();foreach(char c in x)if(CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark)b.Append(c);
        return Regex.Replace(b.ToString().ToUpperInvariant(),@"\s+"," ").Trim();
    }
    static bool Matches(string value,string options){return (options??"").Split(new[]{';','\n'},StringSplitOptions.RemoveEmptyEntries).Any(x=>Normalize(x)==value);}
    public static bool TryNumber(string txt,out decimal v){
        v=0;if(String.IsNullOrWhiteSpace(txt)||!Regex.IsMatch(txt,@"^\s*%?\s*[-+]?\d{1,6}(?:[.,]\d{1,3})?\s*%?\s*$"))return false;
        return Decimal.TryParse(txt.Replace("%","").Trim().Replace(',','.'),NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out v);
    }
    static Reading Normal(string text){return new Reading{State=0,Key="normal",Text=text,Label="Normal"};}
    static Reading Alarm(string key,string text,string label,int confirmations=2){return new Reading{State=1,Key=key,Text=text,Label=label,Confirmations=confirmations};}
    public static Reading Parse(Rule r,string txt,double confidence){
        if(confidence<65||String.IsNullOrWhiteSpace(txt))return Reading.Unknown();
        string s=txt.Trim();
        if(r.Kind=="tank"||r.Kind=="range"){
            decimal v;if(!TryNumber(s,out v))return Reading.Unknown();
            string t=v.ToString("0.###",CultureInfo.GetCultureInfo("tr-TR"));
            if(r.Kind=="tank"){
                if(v<0||v>100)return Reading.Unknown();
                return v>r.Threshold?Alarm("tank-high",t+"%","YÜKSEK SEVİYE"):Normal(t+"%");
            }
            if(r.Low>r.High)return Reading.Unknown();
            t+=(String.IsNullOrWhiteSpace(r.Unit)?"":" "+r.Unit);
            if(v<r.Low)return Alarm("range-low",t,"DÜŞÜK DEĞER");
            if(v>r.High)return Alarm("range-high",t,"YÜKSEK DEĞER");
            return Normal(t);
        }
        string norm=Normalize(s);
        bool n=Matches(norm,r.NormalWords)||Matches(norm,"ARIZA YOK; ALARM YOK; DONMA YOK; DONMA ALARMI YOK; DONMA RİSKİ YOK; HATA YOK"),a=Matches(norm,r.AlarmWords)||Matches(norm,Critical);
        // Explicit configured normal values are never inferred from a substring.
        // If an alarm and normal definition conflict, treat it as unreadable.
        if(n&&a)return Reading.Unknown();
        if(n)return Normal(s);
        if(a)return Alarm("status:"+norm,s,norm.Contains("DONMA")?"DONMA":"ARIZA / ALARM");
        // No arbitrary "normal" for novel strings. Repeated identical, high confidence
        // nonempty state selected by the operator is a separate routine-deviation alert.
        if(r.AlertUnexpected&&confidence>=85&&norm.Length>=2&&norm.Length<=80&&Regex.IsMatch(norm,@"[A-Z]")&&!Regex.IsMatch(norm,@"HTTPS?://|PASSWORD|OTURUM|KULLANICI|SIFRE|PAROLA")){
            return Alarm("unexpected:"+norm,s,"RUTİN DIŞI DURUM",3);
        }
        return Reading.Unknown();
    }
    static int HeaterSignal(OcrText text,bool status){
        if(text==null||text.Confidence<65)return -1;
        string t=Normalize(text.Text);
        if(Matches(t,"STOP; OFF; KAPALI; DUR; DURDU; DURUYOR; DEVREDE DEGIL; DEVRE DISI")||(status&&t=="NORMAL"))return 0;
        if(Matches(t,"START; ON; ACIK; CALIS; CALISIYOR; DEVREDE; RUN; AKTIF"))return 1;
        return -1;
    }
    // Both state inputs and the supply temperature come from the same captured row.
    // STOP command OR NORMAL/non-running status is sufficient for the special alarm.
    public static Reading ParseHeater(Rule r,OcrText temperature,OcrText command,OcrText status){
        decimal value;
        if(temperature==null||temperature.Confidence<65||temperature.Text.Contains("%")||
            !TryNumber(temperature.Text,out value)||value< -100||value>300)return Reading.Unknown();
        bool useCommand=r.HeaterCommandArea!=null,useStatus=r.HeaterStatusArea!=null;
        if(!useCommand&&!useStatus)return Reading.Unknown();
        int a=useCommand?HeaterSignal(command,false):-1;
        int b=useStatus?HeaterSignal(status,true):-1;
        bool off=a==0||b==0;
        bool allRunning=(!useCommand||a==1)&&(!useStatus||b==1);
        string text=(useCommand?"Komut: "+(a<0?"?":command.Text)+" | ":"")+
            (useStatus?"Durum: "+(b<0?"?":status.Text)+" | ":"")+value.ToString("0.###",CultureInfo.GetCultureInfo("tr-TR"))+" °C";
        if(off&&value>r.HeaterThreshold)return Alarm("heater-hot-while-off",text,"ISITICI KAPALI • ÜFLEME SICAKLIĞI YÜKSEK");
        if(allRunning||((a>=0||b>=0)&&value<=r.HeaterThreshold))return Normal(text);
        return Reading.Unknown();
    }
    public static bool CodeMatches(string expected,OcrText actual){
        return !String.IsNullOrWhiteSpace(expected)&&actual!=null&&actual.Confidence>=65&&
            Normalize(expected)==Normalize(actual.Text);
    }
    public static string Transition(SavedAlarm a,Rule r,Reading reading,DateTime now){
        if(reading.State<0)return null;
        string day=now.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
        if(a.LastDates==null)a.LastDates=new Dictionary<string,string>();
        bool first=!a.Known;
        // Preserve legacy acknowledged continuous alarms after upgrading from 0.3.
        if(a.Known&&a.Active&&reading.State==1&&String.IsNullOrEmpty(a.ActiveKey)){
            a.ActiveKey=reading.Key;a.LastDates[reading.Key]=a.LastAlarmDate??day;
            return "Önceki aktif alarm hafızası korundu";
        }
        if(a.Known&&!a.Active&&reading.State==0)return null;
        if(a.Known&&a.Active&&reading.State==1&&a.ActiveKey==reading.Key)return null;
        bool different=a.Known&&a.Active&&reading.State==1&&a.ActiveKey!=reading.Key;
        a.Known=true;a.Active=reading.State==1;a.LastChanged=now.ToString("o");
        if(!a.Active){a.Pending=false;a.ActiveKey="";return first?"İlk normal okuma":"Alarm kalktı";}
        string oldDate;bool knownType=a.LastDates.TryGetValue(reading.Key,out oldDate);
        bool legacySameDay=!knownType&&a.LastDates.Count==0&&a.LastAlarmDate==day;
        bool suppress=(first&&r.Baseline)||(knownType&&oldDate==day)||legacySameDay;
        a.Pending=!suppress;a.ActiveKey=reading.Key;a.LastDates[reading.Key]=day;a.LastAlarmDate=day;
        return suppress?(first?"Mevcut alarm hafızaya alındı":"Gün içi aynı durum tekrar (sessiz)"):(different?"Farklı yeni durum: ":"Yeni alarm: ")+reading.Label;
    }
    public static bool Tests(){
        var r=new Rule{Kind="tank",Threshold=92,Baseline=true};
        if(Parse(r,"% 92,0",99).State!=0||Parse(r,"97,1 %",99).State!=1||Parse(r,"192%",99).State!=-1||Parse(r,"95%",40).State!=-1)return false;
        var f=new Rule{Kind="fault",AlarmWords="ARIZA;ALARM;ARIZA VAR",NormalWords="ARIZA YOK;NORMAL;DONMA YOK",Baseline=true};
        var ar=Parse(f,"Arıza",90);var no=Parse(f,"Arıza YOK",90);var ice=Parse(f,"DONMA",95);
        if(no.State!=0||ar.State!=1||ice.State!=1||ice.Key==ar.Key||Parse(f,"DONMA YOK",96).State!=0)return false;
        var odd=Parse(f,"MANUEL",96);if(odd.State!=1||odd.Confirmations!=3||Parse(f,"MANUEL",75).State!=-1)return false;
        f.AlertUnexpected=false;if(Parse(f,"MANUEL",99).State!=-1)return false;
        var range=new Rule{Kind="range",Low=-5,High=24.5m,Unit="°C"};
        if(Parse(range,"-6,3",90).Key!="range-low"||Parse(range,"24.50",90).State!=0||Parse(range,"25.1",95).Key!="range-high"||Parse(range,"1200",95).State!=1)return false;
        DateTime d=new DateTime(2026,12,29,10,0,0);var a=new SavedAlarm();
        Transition(a,f,ar,d);if(!a.Active||a.Pending)return false;
        Transition(a,f,Reading.Unknown(),d);if(!a.Active)return false;
        Transition(a,f,ice,d);if(!a.Pending||a.ActiveKey!=ice.Key)return false;
        a.Pending=false;Transition(a,f,ar,d);if(a.Pending)return false;
        Transition(a,f,no,d);Transition(a,f,ar,d);if(a.Pending)return false;
        Transition(a,f,no,d);Transition(a,f,ar,d.AddDays(1));if(!a.Pending)return false;
        a.Pending=false;Transition(a,f,ar,d.AddDays(2));if(a.Pending)return false;
        var legacy=new SavedAlarm{Known=true,Active=true,Pending=false,LastAlarmDate=d.ToString("yyyy-MM-dd")};
        Transition(legacy,f,ar,d);if(legacy.Pending||legacy.ActiveKey!=ar.Key)return false;
        var heater=new Rule{Kind="heater",HeaterThreshold=25,HeaterCommandArea=new Box(),HeaterStatusArea=new Box(),Baseline=false};
        Func<string,OcrText> txt=x=>new OcrText{Text=x,Confidence=95};
        if(ParseHeater(heater,txt("25,1"),txt("Stop"),txt("Normal")).Key!="heater-hot-while-off")return false;
        if(ParseHeater(heater,txt("26"),txt("Start"),txt("Normal")).State!=1)return false;
        if(ParseHeater(heater,txt("26"),txt("Stop"),txt("Devrede")).State!=1)return false;
        if(ParseHeater(heater,txt("25,0"),txt("Stop"),txt("Normal")).State!=0)return false;
        if(ParseHeater(heater,txt("36,3"),txt("Start"),txt("Devrede")).State!=0)return false;
        if(ParseHeater(heater,txt("29"),txt("Start"),new OcrText()).State!=-1)return false;
        if(ParseHeater(heater,txt("29"),new OcrText(),txt("Normal")).State!=1)return false;
        if(ParseHeater(heater,new OcrText{Text="26",Confidence=20},txt("Stop"),txt("Normal")).State!=-1)return false;
        if(ParseHeater(heater,txt("26%"),txt("Stop"),txt("Normal")).State!=-1)return false;
        if(!CodeMatches("T1-K1-62",txt("T1-K1-62"))||CodeMatches("T1-K1-62",txt("T1-K1-63")))return false;
        var hm=new SavedAlarm();var hot=ParseHeater(heater,txt("25,1"),txt("Start"),txt("Normal"));
        Transition(hm,heater,hot,d);if(!hm.Pending||!hm.Active)return false;
        hm.Pending=false;Transition(hm,heater,ParseHeater(heater,txt("29"),txt("Stop"),txt("Normal")),d);if(hm.Pending)return false;
        Transition(hm,heater,ParseHeater(heater,txt("24,9"),txt("Stop"),txt("Normal")),d);
        Transition(hm,heater,hot,d);if(hm.Pending)return false;
        Transition(hm,heater,ParseHeater(heater,txt("24"),txt("Stop"),txt("Normal")),d);
        Transition(hm,heater,hot,d.AddDays(1));if(!hm.Pending)return false;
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
    internal static bool InForeground(IntPtr h){return GetForegroundWindow()==h;}
    static bool BridgeHost(IntPtr h){
        try{
            uint pid;GetWindowThreadProcessId(h,out pid);
            using(var p=Process.GetProcessById((int)pid))
                return String.Equals(p.MainModule.FileName,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase)&&Title(h).StartsWith("TMS - Explorer Köprüsü",StringComparison.Ordinal);
        }catch{return false;}
    }
    public static int CaptureChild(IntPtr h,string dest,bool background,bool bridge=false){
        if(!IsWindow(h)||!(bridge?BridgeHost(h):Eligible(h))||!IsWindowVisible(h)||IsIconic(h))return 2;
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
    public static Bitmap Capture(IntPtr h,bool background,bool bridge=false){
        string path=Path.Combine(Path.GetTempPath(),"OA-"+Guid.NewGuid().ToString("N")+".png");
        try{
            var pi=new ProcessStartInfo(Application.ExecutablePath,(bridge?"--bridge-capture ":"--capture ")+h.ToInt64().ToString(CultureInfo.InvariantCulture)+" "+(background?"1":"0")+" \""+path+"\""){UseShellExecute=false,CreateNoWindow=true};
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
    public static OcrText[] Read(Bitmap image,IList<Box> boxes,bool numeric=false,int scale=3,string language=null,bool signed=false,bool menuCode=false){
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
                if(menuCode){
                    // Normalize each isolated glyph region separately. Colored button fills and
                    // their shadows must not affect the OCR contrast or word dictionary.
                    foreach(var rr in positions){
                        int min=255,max=0;var gray=new byte[rr.Width*rr.Height];int k=0;
                        for(int y=rr.Top;y<rr.Bottom;y++)for(int x=rr.Left;x<rr.Right;x++){
                            var c=mosaic.GetPixel(x,y);int v=(299*c.R+587*c.G+114*c.B)/1000;
                            gray[k++]=(byte)v;min=Math.Min(min,v);max=Math.Max(max,v);
                        }
                        if(max>min){
                            k=0;for(int y=rr.Top;y<rr.Bottom;y++)for(int x=rr.Left;x<rr.Right;x++){
                                int v=(gray[k++]-min)*255/(max-min);mosaic.SetPixel(x,y,Color.FromArgb(v,v,v));
                            }
                        }
                    }
                }
                mosaic.Save(path,ImageFormat.Png);
            }
            string args=Quote(path)+" stdout --tessdata-dir "+Quote(Path.Combine(Dir,"tessdata"))+" -l "+(language??(numeric?"eng":"tur+eng"))+" --oem 1 --psm "+(boxes.Count==1?"7":"6")+(numeric?" -c tessedit_char_whitelist=0123456789,.%"+(signed?"+-":""):"")+(menuCode?" -c tessedit_char_whitelist=ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-. -c load_system_dawg=0 -c load_freq_dawg=0":"")+" -c tessedit_create_tsv=1";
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
    public static OcrText[] ReadNumbers(Bitmap image,IList<Box> boxes,bool signed=false){
        var result=Read(image,boxes,true,2,"eng",signed);
        for(int i=0;i<result.Length;i++){
            decimal rawValue;
            if(result[i].Confidence>=65&&Logic.TryNumber(result[i].Text,out rawValue))continue;
            var passes=new List<OcrText>{result[i],Read(image,new[]{boxes[i]},true,3,"eng",signed)[0],Read(image,new[]{boxes[i]},true,4,"tur+eng",signed)[0]};
            string diagnostic=Environment.GetEnvironmentVariable("OA_OCR_TEST_REPORT");
            if(!String.IsNullOrEmpty(diagnostic))File.AppendAllText(diagnostic,"Numeric passes: "+String.Join(" | ",passes.Select(q=>q.Text+" @ "+q.Confidence))+"\r\n",Encoding.UTF8);
            var votes=new Dictionary<string,List<OcrText>>();
            foreach(var q in passes){
                if(q.Confidence<0)continue;
                decimal v;if(!Logic.TryNumber(q.Text,out v))continue;string key=v.ToString("0.###",CultureInfo.InvariantCulture);
                List<OcrText> matches;if(!votes.TryGetValue(key,out matches)){matches=new List<OcrText>();votes[key]=matches;}matches.Add(q);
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
            if(!(Logic.Parse(new Rule{Kind="fault",AlarmWords="ARIZA",NormalWords="NORMAL"},fault.Text,fault.Confidence).State==1&&Logic.Parse(new Rule{Kind="tank",Threshold=92},tank.Text,tank.Confidence).State==1))return false;
            return HeaterTable.OcrTest(report);
        }
    }
}
internal sealed class PageResult {
    public Page Page;public string Error; public string Fingerprint;public Dictionary<string,Reading> Readings=new Dictionary<string,Reading>();
}
internal static class HeaterTable {
    // Ten columns in the supplied TMS heater list. User selects BODY only, and
    // confirms the number of data rows. These ratios are deliberately not inferred
    // for other layouts; per-row equipment identity is verified on every read.
    static readonly int[] Edges={0,118,410,528,646,762,879,997,1113,1230,1347};
    internal static Box Cell(Box body,int rows,int row,int column){
        int left=body.X+(int)Math.Round(body.W*Edges[column]/1347.0);
        int right=body.X+(int)Math.Round(body.W*Edges[column+1]/1347.0);
        int top=body.Y+(int)Math.Round(body.H*row/(double)rows),bottom=body.Y+(int)Math.Round(body.H*(row+1)/(double)rows);
        int insetX=Math.Max(2,(right-left)/20),insetY=Math.Max(2,(bottom-top)/10);
        return new Box{X=left+insetX,Y=top+insetY,W=right-left-2*insetX,H=bottom-top-2*insetY};
    }
    internal static bool OcrTest(string report){
        using(var b=new Bitmap(1347,165)){
            var body=new Box{X=0,Y=45,W=1347,H=110};
            using(var g=Graphics.FromImage(b))using(var font=new Font("Arial",17,FontStyle.Bold)){
                g.Clear(Color.White);g.DrawString("ISITICI",font,Brushes.Black,10,5);
                string[][] vals={new[]{"T1-K1-62","Start","Normal","Normal","27,1"},new[]{"T1-K1-63","Start","Devrede","Normal","35,9"}};
                int[] cols={0,5,6,7,8};
                for(int row=0;row<2;row++)for(int j=0;j<cols.Length;j++){
                    var cell=Cell(body,2,row,cols[j]);
                    g.DrawString(vals[row][j],font,Brushes.Black,cell.X,cell.Y+2);
                }
            }
            var page=new Page{Name="Test",Width=b.Width,Height=b.Height,Anchor=new Box{X=0,Y=0,W=230,H=42},AnchorText="ISITICI",Rules=Build(b,body,2,25)};
            var result=Sweep.Evaluate(b,page);
            if(!String.IsNullOrEmpty(report))File.AppendAllText(report,"\r\nHeater table: "+(result.Error??String.Join(" | ",page.Rules.Select(r=>r.Name+": "+(result.Readings.ContainsKey(r.Id)?result.Readings[r.Id].Text+" / "+result.Readings[r.Id].State:"missing"))))+"\r\n",Encoding.UTF8);
            return result.Error==null&&page.Rules.Count==4&&
                result.Readings[page.Rules[0].Id].State==1&&result.Readings[page.Rules[1].Id].State==0&&
                result.Readings[page.Rules[2].Id].State==0&&result.Readings[page.Rules[3].Id].State==0;
        }
    }
    internal static List<Rule> Build(Bitmap image,Box body,int rows,decimal threshold){
        if(rows<1||rows>100||!body.Inside(image)||body.W<650||body.H/rows<14)throw new IOException("Tablo alanı/satır sayısı geçersiz. Başlık hariç bütün veri satırlarını ve on sütunu seçin.");
        var codeBoxes=Enumerable.Range(0,rows).Select(i=>Cell(body,rows,i,0)).ToList();
        var codes=new List<OcrText>();
        for(int i=0;i<rows;i+=15)codes.AddRange(Ocr.Read(image,codeBoxes.Skip(i).Take(15).ToList()));
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var rules=new List<Rule>();
        for(int i=0;i<rows;i++){
            string code=Logic.Normalize(codes[i].Text);
            if(codes[i].Confidence<65||!Regex.IsMatch(code,@"^[A-Z0-9]+(?:-[A-Z0-9]+){1,5}$")||!seen.Add(code))
                throw new IOException((i+1)+" numaralı mahal kodu güvenilir okunmadı veya tekrar ediyor. Tablo seçimini ve satır sayısını kontrol edin; eşleşmeyen satırlar kaydedilmedi.");
            rules.Add(new Rule{Id=Guid.NewGuid().ToString("N"),Name=code+" | Isıtıcı kapalı/sıcak",Kind="heater",
                Area=Cell(body,rows,i,8),HeaterCommandArea=Cell(body,rows,i,5),HeaterStatusArea=Cell(body,rows,i,6),
                CodeArea=codeBoxes[i],ExpectedCode=code,HeaterThreshold=threshold,Baseline=false,AlertUnexpected=false});
            rules.Add(new Rule{Id=Guid.NewGuid().ToString("N"),Name=code+" | Isıtıcı arızası",Kind="fault",Area=Cell(body,rows,i,7),
                CodeArea=codeBoxes[i],ExpectedCode=code,AlarmWords="ARIZA; ARIZA VAR; ALARM; ALARM VAR; TIMEOUT; TIME OUT",
                NormalWords="NORMAL; ARIZA YOK; ALARM YOK; YOK; OK",Baseline=true,AlertUnexpected=false});
        }
        return rules;
    }
}
internal static class Sweep {
    static string Fingerprint(Bitmap b,Page p){
        var sb=new StringBuilder();
        // If configured, monitor the changing reference (e.g. displayed clock) only.
        if(p.Heartbeat!=null){
            if(!p.Heartbeat.Inside(b))throw new IOException("Güncellik alanı ekranla uyuşmuyor.");
            Box a=p.Heartbeat;
            for(int y=a.Y;y<a.Y+a.H;y+=Math.Max(1,a.H/25))for(int x=a.X;x<a.X+a.W;x+=Math.Max(1,a.W/80))sb.Append(b.GetPixel(x,y).ToArgb().ToString("X8"));
            using(var hash=SHA256.Create())return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString())));
        }
        // Fingerprint window pixels in memory: no image is stored or transmitted.
        // Sample only live field regions, not browser chrome or fixed title/ID labels.
        foreach(Box a in p.Rules.SelectMany(r=>new[]{r.Area,r.HeaterCommandArea,r.HeaterStatusArea}).Where(a=>a!=null)){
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
        foreach(string kind in new[]{"fault","tank","range"}){
            var group=p.Rules.Where(r=>r.Kind==kind).ToList();
            for(int i=0;i<group.Count;i+=15){
                var rules=group.Skip(i).Take(15).ToList();var boxes=rules.Select(r=>r.Area).ToList();var data=kind=="fault"?Ocr.Read(b,boxes):Ocr.ReadNumbers(b,boxes,kind=="range");
                for(int n=0;n<rules.Count;n++)result.Readings[rules[n].Id]=Logic.Parse(rules[n],data[n].Text,data[n].Confidence);
            }
        }
        var heaters=p.Rules.Where(r=>r.Kind=="heater").ToList();
        for(int i=0;i<heaters.Count;i+=8){
            var batch=heaters.Skip(i).Take(8).ToList();
            var temps=Ocr.ReadNumbers(b,batch.Select(r=>r.Area).ToList(),true);
            var commandBoxes=batch.Where(r=>r.HeaterCommandArea!=null).Select(r=>r.HeaterCommandArea).ToList();
            var statusBoxes=batch.Where(r=>r.HeaterStatusArea!=null).Select(r=>r.HeaterStatusArea).ToList();
            var commands=Ocr.Read(b,commandBoxes);var states=Ocr.Read(b,statusBoxes);
            int c=0,z=0;
            for(int n=0;n<batch.Count;n++){
                var r=batch[n];var cmd=r.HeaterCommandArea==null?null:commands[c++];var state=r.HeaterStatusArea==null?null:states[z++];
                result.Readings[r.Id]=Logic.ParseHeater(r,temps[n],cmd,state);
            }
        }
        // Re-read the equipment ID on every scan for tables: a shifted/scrolling row
        // may never be silently assigned to a different heater.
        var coded=p.Rules.Where(r=>r.CodeArea!=null).GroupBy(r=>BoxKey(r.CodeArea)).ToList();
        for(int i=0;i<coded.Count;i+=15){
            var batch=coded.Skip(i).Take(15).ToList();
            var code=Ocr.Read(b,batch.Select(g=>g.First().CodeArea).ToList());
            for(int n=0;n<batch.Count;n++)foreach(var r in batch[n])
                if(!Logic.CodeMatches(r.ExpectedCode,code[n]))result.Readings[r.Id]=Reading.Unknown();
        }
        return result;
    }
    static string BoxKey(Box b){return b.X+":"+b.Y+":"+b.W+":"+b.H;}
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
