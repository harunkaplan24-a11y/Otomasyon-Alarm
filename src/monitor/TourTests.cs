using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml;

namespace AlarmMonitor {
internal sealed class TourTests:ITourSource {
    int position;
    bool fail;
    int clicks;
    public void Wait(int ms){}
    public PageResult Sample(Page p){
        if(fail&&position==1)return new PageResult{Error="Başlık hatası"};
        if(position.ToString()!=p.Id)throw new IOException("Yanlış sayfa");
        var result=new PageResult{Page=p};
        if(position==0)result.Readings["s"]=Logic.Parse(p.Rules[0],"Normal",95);
        else result.Readings["h"]=Logic.ParseHeater(p.Rules[0],Text("27,1"),Text("Start"),Text("Normal"));
        return result;
    }
    static OcrText Text(string s){return new OcrText{Text=s,Confidence=98};}
    public void Navigate(Page current,TourStep s,Page next){position=1-position;clicks++;}
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);}
    public static int Run(){
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xlsx");
        try{
            Check(TourWindow.Allowed("KS-MH-01")&&TourWindow.Allowed("T1-K1")&&TourWindow.Allowed("Klima Santralleri"),"navigation");
            foreach(var s in new[]{"RESET","KS-MH-01 STOP","ARIZA","ON","START","VAV ON","T1-K1 START","25,5","AYAR","Alarm"})Check(!TourWindow.Allowed(s),s);
            var cfg=new Config();
            var a=new Page{Id="0",Name="KS-MH-01",AnchorText="KS-MH-01",Anchor=new Box{W=60,H=20}};
            var b=new Page{Id="1",Name="T1-K1",AnchorText="T1-K1",Anchor=a.Anchor};
            a.Rules.Add(new Rule{Id="s",Name="=1+2",Kind="fault",Area=a.Anchor,NormalWords="Normal"});
            b.Rules.Add(new Rule{Id="h",Name="Mahal & üfleme",Kind="heater",Area=b.Anchor,HeaterCommandArea=b.Anchor,HeaterStatusArea=b.Anchor});
            cfg.Pages.Add(a);cfg.Pages.Add(b);
            var plan=new TourPlan{RepeatMinutes=1};
            var box=new Box{X=250,Y=50,W=120,H=30};
            plan.Steps.Add(new TourStep{PageId="0",ListNormal=true,LinkText="T1-K1",NextId="1",Link=box,Signature="test"});
            plan.Steps.Add(new TourStep{PageId="1",LinkText="KS-MH-01",NextId="0",Link=box,Signature="test"});
            plan=Store.Copy(plan);
            var mem=new Memory();var src=new TourTests();
            var report=TourRunner.Run(cfg,plan,mem,src,x=>{});
            Check(src.clicks==2&&report.Read==2&&report.NewAlarms==1&&report.Count(TourReport.Info)==1&&report.Count(TourReport.Alarm)==1&&report.Failure=="","route result");
            report.Save(path);report.Save(path);
            using(var f=File.OpenRead(path))using(var z=new ZipArchive(f,ZipArchiveMode.Read)){
                Check(z.Entries.Count==6,"parts");
                foreach(var part in z.Entries)using(var stream=part.Open()){
                    var doc=new XmlDocument();doc.Load(stream);
                    if(part.FullName.Contains("sheet1.xml"))Check(doc.InnerText.Contains("Mahal & üfleme")&&doc.InnerText.Contains("=1+2")&&!doc.OuterXml.Contains("<f>"),"xlsx cells");
                }
            }
            var copy=Environment.GetEnvironmentVariable("OA_TOUR_SAMPLE");if(!String.IsNullOrEmpty(copy))File.Copy(path,copy,true);
            plan.Steps[0].ListNormal=false;
            report=TourRunner.Run(cfg,plan,Store.Copy(mem),src,x=>{});
            Check(report.NewAlarms==0&&report.Count(TourReport.Info)==0&&report.Count(TourReport.Alarm)==1,"dedup");
            src=new TourTests{fail=true};
            report=TourRunner.Run(cfg,plan,mem,src,x=>{});
            Check(report.Read==1&&src.clicks==1&&report.Count(TourReport.Error)==1&&report.Failure!="","wrong destination must stop");
            plan.Steps[0].LinkText="RESET";
            try{plan.Validate(cfg);return 3;}catch(IOException){}
            return 0;
        }catch(Exception ex){
            var diag=Environment.GetEnvironmentVariable("OA_TOUR_LOG");if(!String.IsNullOrEmpty(diag))File.WriteAllText(diag,ex.ToString());return 2;
        }finally{if(File.Exists(path))File.Delete(path);}
    }
}
}
