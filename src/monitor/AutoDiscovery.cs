using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace AlarmMonitor {
public sealed class AutoEntry {
    public string Id{get;set;} public string Name{get;set;} public string Group{get;set;}
    public List<string> Route{get;set;} public bool Selected{get;set;}
    public string Status{get;set;} public string Last{get;set;}
    public AutoEntry(){Route=new List<string>();Selected=true;Status="Keşfedildi";Last="";}
}
public sealed class AutoSettings {
    public List<AutoEntry> Entries{get;set;} public List<string> Times{get;set;} public int Interval{get;set;}
    public bool ByClock{get;set;} public bool DirectMode{get;set;} public string Origin{get;set;} public string DiscoveryNote{get;set;}
    public AutoSettings(){Entries=new List<AutoEntry>();Times=new List<string>();Interval=60;ByClock=true;Origin="";DiscoveryNote="";}
}
internal static class AutoClock {
    public static bool Valid(string value){DateTime t;return DateTime.TryParseExact(value,"HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out t);}
    public static DateTime Next(DateTime now,AutoSettings s){
        if(!s.ByClock)return now.AddMinutes(Math.Max(1,Math.Min(1440,s.Interval)));
        if(s.Times==null||s.Times.Count==0||s.Times.Any(x=>!Valid(x)))throw new IOException("Geçerli en az bir tarama saati ekleyin.");
        return s.Times.Select(x=>now.Date.Add(TimeSpan.ParseExact(x,@"hh\:mm",CultureInfo.InvariantCulture))).Select(x=>x>now?x:x.AddDays(1)).Min();
    }
}
internal sealed class AutoText {
    public string Text;public Box Box;public double Confidence;public string Line;
    public int X{get{return Box.X;}} public int Y{get{return Box.Y;}} public int Right{get{return Box.X+Box.W;}} public int CY{get{return Box.Y+Box.H/2;}}
}
internal sealed class AutoLink {public string Key;public Box Box;public string Digest;public bool Top;public bool Blue;}
internal sealed class AutoObservation {public Rule Rule;public Reading Reading;}
internal sealed class AutoScreen {
    public List<AutoLink> Links=new List<AutoLink>();public List<AutoObservation> Observations=new List<AutoObservation>();
    public HashSet<string> Titles=new HashSet<string>();public string Signature;public string TopDiagnostic="";public string BlueReadDetails="";public Size Size;public bool HeaterHeader;public int HeaterRows;public int UnreadLabels;
}
internal static class AutoVision {
    static readonly string[] Groups={"KLIMA SANTRALLERI","FANLAR","FCU","AMELIYATHANELER","VAV","ISITMA SISTEMI","SOGUTMA SISTEMI","DIGER SISTEMLER","ELEKTRIKLI ISITICILAR","EGZOZ FANLARI","SOGUTMA KULELERI","TRIJEN SISTEMI","JET SOGUTMA CHILLER"};
    public const string Home="ANA SAYFA";
    public static string Key(string text){
        string t=Logic.Normalize(text).Replace("’","'");
        if(Regex.IsMatch(t,@"^VAV\s*'?\s*L[EA]R$"))return "VAV";
        if(t=="KLIMA SANTRAL")return "KLIMA SANTRALLERI";
        if(t=="ELK ISITICILAR"||t=="ELK. ISITICILAR"||t=="ELK ISITICI"||t=="ELK. ISITICI"||t=="ELEKTRIKLI ISITICI")return "ELEKTRIKLI ISITICILAR";
        // Join/split whitespace only for exactly known navigation labels.
        string compressed=Regex.Replace(t,@"\s+","");
        // Verified OCR confusion on the Turkish cooling tab only; never general fuzzy matching.
        if(CoolingAlias(t))return "SOGUTMA SISTEMI";
        foreach(var known in Groups.Concat(new[]{Home}))if(compressed==known.Replace(" ",""))return known;
        var match=Regex.Match(t,@"^AHU\s+LISTE\s*[-.]?\s*([1-9][0-9]?)$");
        if(match.Success)return "AHU LISTE-"+match.Groups[1].Value;
        return BridgeLogic.MenuKey(t);
    }
    static bool CoolingAlias(string text){return Regex.Replace(Logic.Normalize(text),@"\s+","")=="SOAUTMASISTEMI";}
    public static bool Category(string key){return Groups.Contains(key);}
    public static bool Code(string text){
        string t=Key(text);
        return Regex.IsMatch(t,@"^(KS|EF|VAV|FCU|ELK|EH|EI)-[A-Z0-9]{1,5}(?:-[A-Z0-9]{1,5}){1,3}$")&&!Regex.IsMatch(t,@"\b(RESET|START|STOP|SET|ON|OFF|ARIZA|ALARM|DONMA|FK)\b");
    }
    public static bool SafeKey(string key){return key==Home||Category(key)||Regex.IsMatch(key,@"^AHU LISTE-[1-9][0-9]?$")||Regex.IsMatch(key,@"^[0-9]{1,2}[.]? KAT$")||Code(key);}
    static bool Orange(Color c){return c.R>=155&&c.G>=75&&c.R>c.G+10&&c.G>c.B+7;}
    static bool Blue(Color c){return c.R>=125&&c.B>=190&&c.G>=c.R+4&&c.B>=c.R+12;}
    static bool Gray(Color c){return c.R>=105&&c.R<=225&&Math.Abs(c.R-c.G)<12&&Math.Abs(c.R-c.B)<12;}
    static bool Tone(Color c){return Orange(c)||Gray(c)||Blue(c);}
    static bool Painted(Bitmap b,Box a,bool orange){
        int x1=Math.Max(0,a.X-8),x2=Math.Min(b.Width,a.X+a.W+8),y1=Math.Max(0,a.Y-4),y2=Math.Min(b.Height,a.Y+a.H+4);
        int count=0,yes=0;for(int y=y1;y<y2;y+=2)for(int x=x1;x<x2;x+=2){count++;Color c=b.GetPixel(x,y);if(orange?(Orange(c)||Blue(c)):Tone(c))yes++;}
        return count>0&&yes*100/count>=22;
    }
    static bool BlueFill(Bitmap b,Box a){
        int count=0,yes=0;for(int y=Math.Max(0,a.Y-3);y<Math.Min(b.Height,a.Y+a.H+3);y+=2)
            for(int x=Math.Max(0,a.X-5);x<Math.Min(b.Width,a.X+a.W+5);x+=2){count++;if(Blue(b.GetPixel(x,y)))yes++;}
        return count>0&&yes*100/count>=22;
    }
    public static int TopGroups(AutoScreen s){return s.Links.Where(x=>x.Top&&Category(x.Key)).Select(x=>x.Key).Distinct().Count();}
    public static bool MenuReady(AutoScreen s){
        var links=s.Links.Where(x=>x.Top&&Category(x.Key)).ToList();
        return links.Any(a=>links.Where(b=>Math.Abs((a.Box.Y+a.Box.H/2)-(b.Box.Y+b.Box.H/2))<=Math.Max(22,a.Box.H*2)).Select(b=>b.Key).Distinct().Count()>=3);
    }
    public static bool BlueHome(AutoScreen s){return MenuReady(s)&&s.Links.Where(x=>x.Top&&x.Blue&&Category(x.Key)).Select(x=>x.Key).Distinct().Count()>=3;}
    static string Quote(string s){return "\""+s+"\"";}
    internal static List<AutoText> Read(Bitmap image,CancellationToken token){
        token.ThrowIfCancellationRequested();int scale=image.Width<=2050&&image.Height<=1600?2:1;
        string path=Path.Combine(Path.GetTempPath(),"OA-map-"+Guid.NewGuid().ToString("N")+".png");
        try{
            using(var scaled=new Bitmap(image.Width*scale,image.Height*scale,PixelFormat.Format24bppRgb)){
                using(var g=Graphics.FromImage(scaled)){g.Clear(Color.White);g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;g.DrawImage(image,0,0,scaled.Width,scaled.Height);}
                scaled.Save(path,ImageFormat.Png);
            }
            var psi=new ProcessStartInfo(Ocr.Exe,Quote(path)+" stdout --tessdata-dir "+Quote(Path.Combine(Ocr.Dir,"tessdata"))+" -l tur+eng --oem 1 --psm 11 tsv"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
            psi.EnvironmentVariables["OMP_THREAD_LIMIT"]="2";var output=new StringBuilder();
            using(var p=new Process{StartInfo=psi}){
                p.OutputDataReceived+=delegate(object s,DataReceivedEventArgs e){if(e.Data!=null)output.AppendLine(e.Data);};
                p.ErrorDataReceived+=delegate{};p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();
                var start=DateTime.UtcNow;
                while(!p.WaitForExit(150)){if(token.IsCancellationRequested||(DateTime.UtcNow-start).TotalSeconds>30){try{p.Kill();p.WaitForExit(1000);}catch{}token.ThrowIfCancellationRequested();throw new IOException("Sayfa OCR zaman aşımı.");}}
                p.WaitForExit();if(p.ExitCode!=0)throw new IOException("Sayfa OCR çalışmadı.");
            }
            var words=new List<AutoText>();
            foreach(string line in output.ToString().Split('\n')){
                var f=line.TrimEnd('\r').Split(new[]{'\t'},12);int x,y,w,h;double conf;
                if(f.Length!=12||f[0]!="5"||!Int32.TryParse(f[6],out x)||!Int32.TryParse(f[7],out y)||!Int32.TryParse(f[8],out w)||!Int32.TryParse(f[9],out h)||!Double.TryParse(f[10],NumberStyles.Float,CultureInfo.InvariantCulture,out conf)||conf<35||String.IsNullOrWhiteSpace(f[11]))continue;
                words.Add(new AutoText{Text=f[11],Box=new Box{X=x/scale,Y=y/scale,W=Math.Max(3,(w+scale-1)/scale),H=Math.Max(3,(h+scale-1)/scale)},Confidence=conf,Line=String.Join("/",f.Skip(1).Take(4))});
            }
            return words;
        }finally{try{File.Delete(path);}catch{}}
    }
    static AutoText Merge(IEnumerable<AutoText> words){
        var a=words.OrderBy(x=>x.X).ToList();int l=a.Min(x=>x.X),t=a.Min(x=>x.Y),r=a.Max(x=>x.Right),b=a.Max(x=>x.Y+x.Box.H);
        return new AutoText{Text=String.Join(" ",a.Select(x=>x.Text)),Confidence=a.Min(x=>x.Confidence),Box=new Box{X=l,Y=t,W=r-l,H=b-t},Line=a[0].Line};
    }
    internal static List<AutoText> Phrases(List<AutoText> words){
        var result=new List<AutoText>(words);
        foreach(var row in words.GroupBy(x=>x.Line)){
            var a=row.OrderBy(x=>x.X).ToList();
            for(int i=0;i<a.Count;i++)for(int j=i+1;j<Math.Min(i+5,a.Count);j++){
                if(a[j].X-a[j-1].Right>Math.Max(18,a[j].Box.H*2))break;
                result.Add(Merge(a.Skip(i).Take(j-i+1)));
            }
        }
        return result;
    }
    static void AddLink(Bitmap b,AutoScreen screen,string key,Box box,bool top){
        if(!SafeKey(key)||!box.Inside(b))return;
        if(screen.Links.Any(x=>x.Key==key&&x.Box.Rect().IntersectsWith(box.Rect())))return;
        screen.Links.Add(new AutoLink{Key=key,Box=box,Digest=BridgeLogic.Digest(b,box),Top=top,Blue=top&&BlueFill(b,box)});
    }
    // If sparse OCR missed the light-blue root bar, isolate its colored buttons
    // from the background and OCR each independently. Never invent button names.
    static OcrText BlueContrastRead(Bitmap b,Box box,int scale,string lang){
        using(var crop=new Bitmap(box.W,box.H,PixelFormat.Format24bppRgb)){
            int min=255,max=0;var values=new int[box.W*box.H];int i=0;
            for(int y=0;y<box.H;y++)for(int x=0;x<box.W;x++){var c=b.GetPixel(box.X+x,box.Y+y);int v=(299*c.R+587*c.G+114*c.B)/1000;values[i++]=v;min=Math.Min(min,v);max=Math.Max(max,v);}
            i=0;for(int y=0;y<box.H;y++)for(int x=0;x<box.W;x++){int v=values[i++];v=max>min?(v-min)*255/(max-min):v;crop.SetPixel(x,y,Color.FromArgb(v,v,v));}
            return Ocr.Read(crop,new[]{new Box{X=0,Y=0,W=crop.Width,H=crop.Height}},false,scale,lang)[0];
        }
    }
    static void BlueBar(Bitmap b,AutoScreen s,CancellationToken token){
        // A partly recognized bar is not enough: retry all visible blue buttons.
        if(s.Links.Where(x=>x.Top&&x.Blue&&Category(x.Key)).Select(x=>x.Key).Distinct().Count()>=9)return;
        var best=new List<Rectangle>();int bestY=0,bestWidth=0;
        for(int y=3;y<Math.Min(b.Height/3,330);y+=2){
            var runs=new List<Rectangle>();int start=-1;
            for(int x=0;x<=b.Width;x++){
                bool on=x<b.Width&&Blue(b.GetPixel(x,y));
                if(on&&start<0)start=x;
                if(!on&&start>=0){
                    int w=x-start;
                    if(w>=45&&w<=b.Width/3)runs.Add(new Rectangle(start,y,w,1));
                    start=-1;
                }
            }
            int coverage=runs.Sum(x=>x.Width);
            if(runs.Count>=3&&runs.Count<=18&&(coverage>bestWidth||(coverage==bestWidth&&runs.Count>best.Count))){
                best=runs;bestY=y;bestWidth=coverage;
            }
        }
        if(best.Count<3)return;
        var found=new List<KeyValuePair<string,Box>>();
        foreach(var r in best){
            token.ThrowIfCancellationRequested();int t=bestY,bot=bestY;
            Func<int,bool> fill=y=>{
                int yes=0,n=0;for(int x=r.X+2;x<r.Right-2;x+=3){n++;if(Blue(b.GetPixel(x,y)))yes++;}
                return n>0&&yes*100/n>=35;
            };
            while(t>0&&fill(t-1)&&bestY-t<65)t--;
            while(bot+1<b.Height&&fill(bot+1)&&bot-bestY<65)bot++;
            if(bot-t<8||bot-t>65)continue;
            var box=new Box{X=r.X+1,Y=t,W=r.Width-2,H=bot-t+1};if(!box.Inside(b))continue;
            // English OCR keeps the Latin navigation names and spacing intact;
            // Turkish model is an independent retry for accented names.
            var o=Ocr.Read(b,new[]{box},false,3,"eng")[0];string key=Key(o.Text);
            var reads=new List<OcrText>{o};
            if(o.Confidence<65||!(Category(key)||key==Home)||CoolingAlias(o.Text)){
                reads.Add(Ocr.Read(b,new[]{box},false,4,"tur+eng")[0]);
                reads.Add(BlueContrastRead(b,box,2,"eng"));
                reads.Add(BlueContrastRead(b,box,4,"eng"));
                var accepted=reads.Where(x=>x.Confidence>=45&&(Category(Key(x.Text))||Key(x.Text)==Home))
                    .GroupBy(x=>Key(x.Text)).Where(x=>x.Any(z=>z.Confidence>=65&&!CoolingAlias(z.Text))||x.Count()>=2).ToList();
                if(accepted.Count==1){key=accepted[0].Key;o=accepted[0].OrderByDescending(x=>x.Confidence).First();o.Confidence=Math.Max(65,o.Confidence);}
                else o.Confidence=-1;
            }
            s.BlueReadDetails+=box.X+": "+String.Join(" / ",reads.Select(x=>x.Text+" ("+x.Confidence.ToString("0")+")"))+"; ";
            if(o.Confidence>=65&&(Category(key)||key==Home))found.Add(new KeyValuePair<string,Box>(key,box));
        }
        if(found.Where(x=>Category(x.Key)).Select(x=>x.Key).Distinct().Count()<3)return;
        foreach(var f in found)AddLink(b,s,f.Key,f.Value,true);
    }
    static void Navigator(Bitmap b,AutoScreen s,List<AutoText> phrases,CancellationToken token){
        var head=phrases.Where(x=>Key(x.Text)=="NAVIGATOR"&&x.X<b.Width/4&&x.Y<b.Height/2&&x.Confidence>=50).OrderBy(x=>x.Y).FirstOrDefault();
        var leftCodes=phrases.Where(x=>x.X<b.Width/5&&x.Y>b.Height/10&&x.Confidence>=55&&Code(x.Text)&&Painted(b,x.Box,false)).OrderBy(x=>x.Y).ToList();
        int cx,probe,top,minWidth;
        if(head!=null){cx=head.X+head.Box.W/2;probe=Math.Max(2,head.X-8);top=head.Y+head.Box.H+3;minWidth=Math.Max(55,head.Box.W);}
        else{
            var aligned=leftCodes.Where(x=>leftCodes.Count(z=>Math.Abs(z.X-x.X)<28&&Math.Abs(z.CY-x.CY)>12)>=2).ToList();
            if(aligned.Count<3)return;
            foreach(var x in aligned)AddLink(b,s,Key(x.Text),x.Box,false);
            cx=aligned[0].X+aligned[0].Box.W/2;probe=Math.Max(2,aligned[0].X-15);
            top=Math.Max(0,aligned[0].Y-45);minWidth=Math.Max(55,aligned[0].Box.W);
        }
        int bottom=b.Height-2,first=-1;var buttons=new List<Box>();
        for(int y=top;y<=bottom;y++){
            bool yes=y<bottom&&Tone(b.GetPixel(probe,y));
            if(yes&&first<0)first=y;
            if(!yes&&first>=0){
                int h=y-first,mid=(first+y)/2;
                if(h>=9&&h<=80){
                    int l=probe,r=probe;
                    while(l>0&&Tone(b.GetPixel(l-1,mid)))l--;
                    while(r+1<Math.Min(b.Width/3,b.Width)&&Tone(b.GetPixel(r+1,mid)))r++;
                    if(r-l>=minWidth&&cx>l&&cx<r)buttons.Add(new Box{X=l+2,Y=first,W=r-l-3,H=h});
                }first=-1;
            }
        }
        foreach(var box in buttons.Take(100)){
            token.ThrowIfCancellationRequested();
            var candidate=phrases.Where(x=>x.Confidence>=65&&Code(x.Text)&&box.Rect().Contains(x.X+x.Box.W/2,x.CY)).OrderByDescending(x=>x.Confidence).FirstOrDefault();
            if(candidate!=null)AddLink(b,s,Key(candidate.Text),box,false);
            else {var reread=BridgeLogic.ReadCell(b,box);if(reread!=null&&Code(reread.Label))AddLink(b,s,reread.Label,box,false);}
        }
    }
    static bool FaultValue(string text){
        string k=Logic.Normalize(text);
        return Logic.DefaultNormal.Split(';').Any(x=>Logic.Normalize(x)==k)||Logic.Critical.Split(';').Any(x=>Logic.Normalize(x)==k);
    }
    static bool FaultLabel(string text){return Regex.IsMatch(Logic.Normalize(text),@"^(ELEKTRIK ARIZA(SI)?|FK ARIZA(SI)?|FK ALARM(I)?|DONMA( ALARMI| TERMOSTATI)?|ARIZA|ALARM|TIMEOUT|ASP(\.? [12])? ARIZA|VANT(\.? [12])? ARIZA)$");}
    static bool Excluded(string text){return Regex.IsMatch(Logic.Normalize(text),@"FILTRE|KIRLILIK|IGK|HEPA|RESET|SET|POMPA");}
    static bool SameRow(AutoText a,AutoText b){return Math.Abs(a.CY-b.CY)<=Math.Max(5,Math.Min(a.Box.H,b.Box.H)*2/3);}
    static AutoText RightValue(AutoText label,List<AutoText> phrases,int maxGap,Func<string,bool> match){
        return phrases.Where(x=>x.X>=label.Right-2&&x.X-label.Right<maxGap&&SameRow(x,label)&&match(x.Text)).OrderBy(x=>x.X).ThenByDescending(x=>x.Box.W).FirstOrDefault();
    }
    static void Put(AutoScreen s,string name,string condition,Rule rule,Reading reading){
        rule.Id=name+"|"+condition;rule.Name=name+" / "+condition;
        if(!s.Observations.Any(x=>x.Rule.Id==rule.Id))s.Observations.Add(new AutoObservation{Rule=rule,Reading=reading});
    }
    static Rule FaultRule(){return new Rule{Kind="fault",AlarmWords=Logic.Critical,NormalWords=Logic.DefaultNormal,AlertUnexpected=false,Baseline=true};}
    static string NearCode(AutoText label,List<AutoText> phrases,string fallback){
        var code=phrases.Where(x=>Code(x.Text)&&x.Confidence>=60&&((SameRow(x,label)&&x.X<label.X)||(x.Y<label.Y&&label.Y-x.Y<260&&Math.Abs(x.X-label.X)<240))).OrderBy(x=>SameRow(x,label)?0:1).ThenBy(x=>Math.Abs(x.CY-label.CY)+Math.Abs(x.X-label.X)/2).FirstOrDefault();
        return code==null?fallback:Key(code.Text);
    }
    static bool Temp(string text){decimal x;return Logic.TryNumber(Regex.Replace(text,@"\s*°?\s*C$","",RegexOptions.IgnoreCase),out x)&&x>=-100&&x<=300&&!text.Contains("%");}
    static void ReadObservations(AutoScreen s,List<AutoText> phrases,List<AutoText> words,int width,int height){
        string fallback=s.Titles.FirstOrDefault()??"Sayfa";
        var labels=phrases.Where(a=>a.Confidence>=60&&FaultLabel(a.Text)&&!phrases.Any(p=>p!=a&&p.Box.Rect().Contains(a.Box.Rect())&&Excluded(p.Text))).OrderBy(x=>x.Y).ThenBy(x=>x.X).ThenByDescending(x=>x.Box.W).ToList();
        var used=new List<Box>();var counts=new Dictionary<string,int>();
        foreach(var a in labels){
            if(used.Any(x=>x.Rect().IntersectsWith(a.Box.Rect())))continue;
            var v=RightValue(a,phrases,Math.Max(100,width/7),FaultValue);
            if(v==null){
                if(Logic.Normalize(a.Text)!="ARIZA"&&Logic.Normalize(a.Text)!="ALARM")s.UnreadLabels++;
                continue;
            }used.Add(a.Box);
            string name=NearCode(a,phrases,fallback),condition=Logic.Normalize(a.Text),k=name+"|"+condition;int n;counts.TryGetValue(k,out n);counts[k]=++n;
            var rule=FaultRule();Put(s,name,condition+(n>1?" #"+n:""),rule,Logic.Parse(rule,v.Text,v.Confidence));
        }
        // Heater table: locate the column headers, then associate values on the same row.
        bool heater=phrases.Any(x=>Logic.Normalize(x.Text).Contains("ISITICI"))&&phrases.Any(x=>Regex.IsMatch(Logic.Normalize(x.Text),@"START[- ]STOP"))&&phrases.Any(x=>Logic.Normalize(x.Text)=="DURUM")&&phrases.Any(x=>Logic.Normalize(x.Text).Contains("SICAKLIGI"));
        s.HeaterHeader=heater;
        if(heater){
            var header=phrases.Where(x=>Regex.IsMatch(Logic.Normalize(x.Text),@"START[- ]STOP")).OrderBy(x=>x.Y).FirstOrDefault();
            if(header!=null){
                var heads=phrases.Where(x=>Math.Abs(x.CY-header.CY)<Math.Max(35,header.Box.H*3)).ToList();
                var state=heads.Where(x=>Logic.Normalize(x.Text)=="DURUM"&&x.X>header.X).OrderBy(x=>x.X).FirstOrDefault();
                var fault=heads.Where(x=>Logic.Normalize(x.Text)=="ARIZA"&&state!=null&&x.X>state.X).OrderBy(x=>x.X).FirstOrDefault();
                var temp=heads.Where(x=>Logic.Normalize(x.Text).Contains("SICAKLIGI")&&fault!=null&&x.X>fault.X).OrderBy(x=>x.X).FirstOrDefault();
                if(state!=null&&fault!=null&&temp!=null){
                    foreach(var code in words.Where(x=>x.Y>header.Y+header.Box.H&&x.X<width/3&&Regex.IsMatch(Logic.Normalize(x.Text),@"^[A-Z][A-Z0-9]*-[A-Z0-9]+-[A-Z0-9]+$")).OrderBy(x=>x.Y)){
                        string name=Logic.Normalize(code.Text);var row=phrases.Where(x=>SameRow(x,code)).ToList();
                        Func<AutoText,Func<string,bool>,AutoText> near=(h,match)=>row.Where(x=>Math.Abs((x.X+x.Box.W/2)-(h.X+h.Box.W/2))<Math.Max(22,width/22)&&match(x.Text)).OrderBy(x=>Math.Abs((x.X+x.Box.W/2)-(h.X+h.Box.W/2))).ThenByDescending(x=>x.Box.W).FirstOrDefault();
                        var cmd=near(header,x=>Regex.IsMatch(Logic.Normalize(x),@"^(START|STOP|ON|OFF)$"));
                        var st=near(state,x=>Regex.IsMatch(Logic.Normalize(x),@"^(NORMAL|DEVREDE|DEVREDE DEGIL|DURUYOR|STOP)$"));
                        var f=near(fault,FaultValue);var t=near(temp,Temp);
                        var hr=new Rule{Kind="heater",HeaterThreshold=25,HeaterCommandArea=new Box(),HeaterStatusArea=new Box(),Baseline=false,AlertUnexpected=false};
                        Func<AutoText,OcrText> ot=x=>x==null?null:new OcrText{Text=Regex.Replace(x.Text,@"\s*°?\s*C$","",RegexOptions.IgnoreCase),Confidence=x.Confidence};
                        Put(s,name,"Isıtıcı kapalı / sıcak",hr,Logic.ParseHeater(hr,ot(t),ot(cmd),ot(st)));
                        var fr=FaultRule();Put(s,name,"Isıtıcı arızası",fr,f==null?Reading.Unknown():Logic.Parse(fr,f.Text,f.Confidence));s.HeaterRows++;
                    }
                }
            }
        }else{
            foreach(var code in phrases.Where(x=>x.Confidence>=60&&x.X<width/3&&(Code(x.Text)||Regex.IsMatch(Logic.Normalize(x.Text),@"^(KAZAN|CHILLER|GEN|KULE|ABS CH)[ -][A-Z0-9 -]{1,18}$"))).OrderBy(x=>x.Y)){
                var values=phrases.Where(x=>x.X>code.Right+3&&SameRow(x,code)&&FaultValue(x.Text)&&!Excluded(x.Text)).OrderBy(x=>x.X).ThenByDescending(x=>x.Box.W).ToList();
                var accepted=new List<Box>();int i=0;
                foreach(var v in values){if(accepted.Any(x=>x.Rect().IntersectsWith(v.Box.Rect())))continue;accepted.Add(v.Box);var rule=FaultRule();Put(s,Key(code.Text),"Durum "+(++i),rule,Logic.Parse(rule,v.Text,v.Confidence));}
            }
        }
        foreach(var a in phrases.Where(x=>x.Confidence>=60&&Regex.IsMatch(Logic.Normalize(x.Text),@"^(KULLANIM SUYU|HAM SU|SOGUTMA KULE SU|YANGIN SU|SU) DEPOSU$")).OrderByDescending(x=>x.Box.W)){
            var v=RightValue(a,phrases,width/3,x=>x.Contains("%")&&Regex.IsMatch(x,@"\d"));
            var rule=new Rule{Kind="tank",Threshold=92,Baseline=true,AlertUnexpected=false};
            Put(s,Logic.Normalize(a.Text),"Seviye",rule,v==null?Reading.Unknown():Logic.Parse(rule,v.Text,v.Confidence));
        }
    }
    public static AutoScreen Analyze(Bitmap b,List<AutoText> words,CancellationToken token,bool readFields=true,bool navigator=true){
        var s=new AutoScreen{Size=b.Size};var p=Phrases(words);
        var menuContext=p.Any(x=>x.Y<b.Height/4&&Key(x.Text)==Home&&Painted(b,x.Box,true))||p.Where(x=>x.Y<b.Height/4&&Category(Key(x.Text))&&Painted(b,x.Box,true)).Select(x=>Key(x.Text)).Distinct().Count()>=3;
        foreach(var a in p.Where(x=>x.Confidence>=55).OrderByDescending(x=>x.Box.W)){
            string key=Key(a.Text);
            if(!CoolingAlias(a.Text)&&a.Y<b.Height/4&&(key==Home||Category(key))&&Painted(b,a.Box,true))AddLink(b,s,key,a.Box,true);
            else if(!CoolingAlias(a.Text)&&menuContext&&a.Y<b.Height/3&&(Category(key)||Regex.IsMatch(key,@"^AHU LISTE-[1-9][0-9]?$")||Regex.IsMatch(key,@"^[0-9]{1,2}[.]? KAT$"))&&Painted(b,a.Box,false))AddLink(b,s,key,a.Box,false);
            if(a.Y<b.Height/6&&a.X>b.Width/3&&a.Confidence>=60)
                foreach(var piece in Logic.Normalize(a.Text).Split('/'))if(Code(piece.Trim()))s.Titles.Add(Key(piece.Trim()));
        }
        if(navigator){BlueBar(b,s,token);Navigator(b,s,p,token);}
        s.TopDiagnostic=String.Join(", ",s.Links.Where(x=>x.Top).Select(x=>x.Key).Distinct());
        if(String.IsNullOrEmpty(s.TopDiagnostic))s.TopDiagnostic="tanınan bağlantı yok";
        bool listContext=p.Any(x=>x.Y<b.Height/3&&Regex.IsMatch(Logic.Normalize(x.Text),@"^(SANTRAL ADI|FAN ADI|CIHAZ ADI|EKIPMAN ADI)$"));
        if(menuContext&&listContext)foreach(var a in p.Where(x=>x.X<b.Width/2&&x.Y>b.Height/10&&x.Confidence>=65&&Code(x.Text)&&Painted(b,x.Box,false)))AddLink(b,s,Key(a.Text),a.Box,false);
        if(readFields)ReadObservations(s,p,words,b.Width,b.Height);
        var ids=p.Where(x=>x.Confidence>=55&&(Code(x.Text)||FaultLabel(x.Text)||Regex.IsMatch(Logic.Normalize(x.Text),@"^(MAHAL KODU|SANTRAL ADI|FAN ADI|CIHAZ ADI|SU DEPOLARI|TRIJEN|SOGUTMA KULELERI|ISITMA GRUBU|SOGUTMA GRUBU)$"))).Select(x=>Key(x.Text)).Distinct().OrderBy(x=>x);
        s.Signature=String.Join("|",s.Links.Select(x=>x.Key).Concat(s.Titles).Concat(ids).Distinct().OrderBy(x=>x));
        return s;
    }
}
internal sealed class AutoNavigator {
    readonly BridgeSession session;readonly CancellationToken token;readonly int delay;readonly Action<string> trace;List<string> currentPath;
    readonly Func<string[]> directKeys;readonly Func<string,bool> directNavigate;readonly Func<bool> directCurrent;
    public AutoNavigator(BridgeSession session,CancellationToken token,int delay,Action<string> trace=null,Func<string[]> directKeys=null,Func<string,bool> directNavigate=null,Func<bool> directCurrent=null){this.session=session;this.token=token;this.delay=delay;this.trace=trace??delegate{};this.directKeys=directKeys;this.directNavigate=directNavigate;this.directCurrent=directCurrent;}
    static string Describe(AutoScreen s){return "Üst menü: "+s.TopDiagnostic+" | Alt menü: "+s.Links.Count(x=>!x.Top)+" | Başlık: "+String.Join(", ",s.Titles.Take(12))+" | Görüntü: "+s.Size.Width+"x"+s.Size.Height;}
    // An empty/partially painted page is not evidence of navigation. For non-code
    // links, require a recognizable destination and matching structural identity twice.
    internal static bool Transition(AutoScreen old,AutoScreen next,string key){
        if(AutoVision.Code(key))return next.Titles.Contains(key);
        if(key==AutoVision.Home)return AutoVision.MenuReady(next)&&!String.IsNullOrEmpty(next.Signature);
        if(AutoVision.BlueHome(old)&&AutoVision.BlueHome(next)&&key!=AutoVision.Home&&
            !next.Links.Any(x=>!x.Top&&!old.Links.Any(z=>z.Key==x.Key))&&!next.Titles.Except(old.Titles).Any())return false;
        return !String.IsNullOrEmpty(next.Signature)&&next.Signature!=old.Signature&&
            (AutoVision.MenuReady(next)||next.Links.Any(x=>!x.Top)||next.Titles.Count>0);
    }
    AutoScreen Screen(bool fields=false){token.ThrowIfCancellationRequested();using(var b=session.Frame()){var w=AutoVision.Read(b,token);return AutoVision.Analyze(b,w,token,fields);}}
    AutoLink Find(AutoScreen s,string key){
        var matches=s.Links.Where(x=>x.Key==key).ToList();
        if(matches.Count!=1)throw new IOException(key+" bağlantısı tekil ve güvenli biçimde bulunamadı.");
        return matches[0];
    }
    AutoScreen Follow(AutoScreen old,string key){
        if(!AutoVision.SafeKey(key))throw new IOException("Geçersiz gezinme etiketi.");
        bool already=false;
        if(directNavigate!=null){
            trace("Doğrudan TSS hedefi: "+key+" | "+Describe(old));
            already=directNavigate(key);
            trace("Doğrudan izinli sayfa isteği gönderildi. Fare veya Java tıklaması yok.");
        }else{
            if(AutoVision.Code(key)&&old.Titles.Contains(key))return old;
            var l=Find(old,key);trace("Hedef: "+key+" | "+Describe(old)+" | Bağlantı: "+l.Box.X+","+l.Box.Y+" / "+l.Box.W+"x"+l.Box.H);
            session.ClickVerified(l.Box,l.Digest,old.Size);trace("Doğrulanmış Java tuvaline hareket + tıklama gönderildi: "+key);
        }
        session.Wait(delay*1000);
        AutoScreen previous=null;string lastError="";
        // Do not click twice. AWT can render the next schematic asynchronously.
        // Retry only reading, not activating a different target or a control.
        for(int read=1;read<=4;read++){
            token.ThrowIfCancellationRequested();
            try{
                var next=Screen();bool location=directCurrent==null||directCurrent();bool valid=location&&(Transition(old,next,key)||(already&&!AutoVision.Code(key)&&!String.IsNullOrEmpty(next.Signature)&&(AutoVision.MenuReady(next)||next.Links.Any(x=>!x.Top)||next.Titles.Count>0)));
                trace("Geçiş okuma "+read+"/4: "+key+" | "+Describe(next)+" | Kimlik değişti: "+(next.Signature!=old.Signature)+" | Adres doğrulandı: "+location+" | Hedef adayı: "+valid);
                if(valid&&previous!=null&&previous.Signature==next.Signature)return next;
                previous=valid?next:null;
            }catch(OperationCanceledException){throw;}catch(Exception e){lastError=e.Message;trace("Geçiş görüntüsü alınamadı: "+e.Message);previous=null;}
            if(read<4)session.Wait(1800);
        }
        throw new IOException(key+" sayfa geçişi iki okumada doğrulanamadı. "+lastError);
    }
    AutoScreen Root(){
        var s=Screen();trace("Üst menü denetimi: "+Describe(s));
        if(directKeys!=null){
            var keys=directKeys();
            if(keys.Any(x=>AutoVision.Category(x)||AutoVision.Code(x)))return s;
            if(keys.Contains(AutoVision.Home)){s=Follow(s,AutoVision.Home);if(directKeys().Any(x=>AutoVision.Category(x)||AutoVision.Code(x)))return s;}
            throw new IOException("İzinli HTML/TSS üst menü bağlantısı bulunamadı. Java tıklamasına dönülmedi.");
        }
        // Real TMS landing page has a light-blue category bar and NO home link.
        if(AutoVision.BlueHome(s))return s;
        int homes=s.Links.Count(x=>x.Key==AutoVision.Home);
        if(homes==1){
            s=Follow(s,AutoVision.Home);
            if(AutoVision.MenuReady(s))return s;
        }else if(AutoVision.MenuReady(s))return s;
        throw new IOException("Üst ekipman menüsü doğrulanamadı. Tanınan menüler: "+s.TopDiagnostic+". Ana sayfanın üst kısmını kontrol edin.");
    }
    AutoScreen Open(List<string> route){
        if(directKeys!=null&&(route.Count==1||AutoVision.Code(route.Last()))&&directKeys().Contains(route.Last())){
            var page=Follow(Screen(),route.Last());currentPath=new List<string>(route);return page;
        }
        // Adjacent verified equipment pages often share the Navigator. Avoid a full
        // trip back to the home page for each sibling, but re-read the link live.
        if(currentPath!=null&&route.Count>1&&currentPath.Count>1&&route[0]==currentPath[0]&&AutoVision.Code(route.Last())){
            var here=Screen();if(here.Titles.Contains(currentPath.Last())&&(directKeys!=null?directKeys().Contains(route.Last()):here.Links.Count(x=>x.Key==route.Last())==1)){
                var direct=Follow(here,route.Last());currentPath=new List<string>(route);return direct;
            }
        }
        currentPath=null;var s=Root();foreach(var key in route){token.ThrowIfCancellationRequested();s=Follow(s,key);}currentPath=new List<string>(route);return s;
    }
    static string EntryKey(List<string> route){return String.Join(" / ",route);}
    public List<AutoEntry> Discover(Action<AutoEntry> found,Action<string> progress,List<string> issues){
        progress("Ana menü okunuyor…");var result=new List<AutoEntry>();var root=Root();trace("Başlangıç menüsü: "+Describe(root));progress("Tanınan üst menüler: "+root.TopDiagnostic);var pending=new Queue<List<string>>();
        var first=directKeys!=null?directKeys().Where(x=>AutoVision.Category(x)||AutoVision.Code(x)):root.Links.Where(x=>x.Top&&AutoVision.Category(x.Key)).Select(x=>x.Key).Distinct();
        foreach(var l in first)pending.Enqueue(new List<string>{l});
        var seen=new HashSet<string>();int tried=0;
        while(pending.Count>0&&tried<250){
            token.ThrowIfCancellationRequested();var path=pending.Dequeue();string visit=directKeys!=null&&AutoVision.Code(path.Last())?path.Last():path[0]+"|"+path.Last();if(!seen.Add(visit))continue;tried++;
            string id=EntryKey(path);progress("Keşif "+tried+" • "+id);
            try{
                var page=Open(path);trace("Sayfa geçişi doğrulandı: "+id+" | "+Describe(page));
                var e=new AutoEntry{Id=id,Name=path.Last(),Group=directKeys!=null&&path.Count==1&&AutoVision.Code(path[0])?"Doğrudan ekipman":path[0],Route=path,Status="Keşfedildi"};result.Add(e);found(e);
                if(path.Count<4){
                    var actual=directKeys==null?null:new HashSet<string>(directKeys());
                    if(actual!=null&&page.Links.Any(x=>!x.Top&&!path.Contains(x.Key)&&!actual.Contains(x.Key)))issues.Add(id+": bazı görünen alt menülerin doğrudan adresi yok; kapsam eksik.");
                    foreach(var key in page.Links.Where(x=>!x.Top&&!path.Contains(x.Key)&&(actual==null||actual.Contains(x.Key))).Select(x=>x.Key).Distinct()){var child=new List<string>(path);child.Add(key);pending.Enqueue(child);}
                    foreach(var key in page.Links.Where(x=>x.Top&&AutoVision.Category(x.Key)&&!path.Contains(x.Key)&&!root.Links.Any(z=>z.Key==x.Key)&&(actual==null||actual.Contains(x.Key))).Select(x=>x.Key).Distinct()){var child=new List<string>(path);child.Add(key);pending.Enqueue(child);}
                }else if(page.Links.Any(x=>!x.Top&&!path.Contains(x.Key)))issues.Add(id+": daha derin bağlantılar keşif sınırında.");
            }catch(OperationCanceledException){throw;}catch(Exception e){
                issues.Add(id+": "+e.Message);trace("Geçiş hatası: "+id+" | "+e.Message);
                // If the browser lost its navigation menu, do not repeat the same
                // failure against all remaining categories or click unverified pixels.
                try{Root();}catch(OperationCanceledException){throw;}catch(Exception lost){
                    string why="Keşif durdu: üst menü geri doğrulanamadı. "+lost.Message;
                    issues.Add(why);trace(why);return result;
                }
            }
        }
        if(pending.Count>0)issues.Add("250 sayfa güvenlik sınırına ulaşıldı; keşif eksik.");
        return result;
    }
    public TourReport Run(List<AutoEntry> entries,Memory memory,Action<AutoEntry,string> mark,Action<string> progress,Action checkpoint,string origin){
        var report=new TourReport{Total=entries.Count};int i=0;
        for(;i<entries.Count;i++){
            var e=entries[i];try{
                token.ThrowIfCancellationRequested();progress("Tarama "+(i+1)+"/"+entries.Count+" • "+e.Id);mark(e,"Taranıyor");
                var target=Open(e.Route);var a=Screen(true);if(directCurrent!=null&&!directCurrent())throw new IOException("Doğrudan sayfa adresi ilk okumada doğrulanmadı.");
                session.Wait(1200);var b=Screen(true);if(directCurrent!=null&&!directCurrent())throw new IOException("Doğrudan sayfa adresi ikinci okumada doğrulanmadı.");
                if(a.Signature!=target.Signature||b.Signature!=a.Signature)throw new IOException("Sayfa kimliği iki okumada uyuşmadı.");
                if(a.Observations.Count==0||b.Observations.Count==0)throw new IOException("Otomatik tanınan kontrol alanı yok; sayfa normal kabul edilmedi.");
                var page=new Page{Name=e.Id};var ar=new PageResult{Page=page};var br=new PageResult{Page=page};
                var second=b.Observations.ToDictionary(x=>x.Rule.Id);
                foreach(var o in a.Observations){
                    var rule=o.Rule;string local=rule.Id;rule.Id="auto|"+origin+"|"+e.Id+"|"+local;page.Rules.Add(rule);ar.Readings[rule.Id]=o.Reading;
                    AutoObservation other;if(second.TryGetValue(local,out other))br.Readings[rule.Id]=other.Reading;
                }
                int start=report.Rows.Count;report.Collect(page,false,ar,br,memory);
                if(a.UnreadLabels>0||b.UnreadLabels>0)report.Issue(e.Id,"Bazı durum etiketlerinin karşısındaki değer okunamadı.");
                if(a.Observations.Count!=b.Observations.Count||a.HeaterHeader!=b.HeaterHeader||(a.HeaterHeader&&(a.HeaterRows==0||a.HeaterRows!=b.HeaterRows)))report.Issue(e.Id,"Algılanan kontrol satırları değişti veya ısıtıcı tablosu eksik.");
                var rows=report.Rows.Skip(start).ToList();mark(e,rows.Any(x=>x.Status==TourReport.Error)?"Eksik / kontrol gerekli":"✓ Tarandı"+(rows.Any(x=>x.Status==TourReport.Alarm)?" • Alarm":""));
                checkpoint();
            }catch(OperationCanceledException){report.Failure="Tarama durduruldu.";mark(e,"Durduruldu");break;}catch(Exception ex){report.Issue(e.Id,ex.Message);mark(e,"Okunamadı");}
        }
        if(i<entries.Count)for(int n=i;n<entries.Count;n++)report.Issue(entries[n].Id,"Tarama tamamlanmadı.");
        report.End=DateTime.Now;return report;
    }
}
}
