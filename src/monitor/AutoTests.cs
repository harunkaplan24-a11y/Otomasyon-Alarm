using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;

namespace AlarmMonitor {
internal static class AutoTests {
    static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
    public static int OcrRun(){
        string log=Environment.GetEnvironmentVariable("OA_AUTO_LOG");
        try{
            string[] labels={"Klima Santralleri","Fanlar","FCU","Ameliyathaneler","Vav'ler","Isitma Sistemi","Sogutma Sistemi","Diger Sistemler","Trijen Sistemi"};
            using(var image=new Bitmap(1588,892))
            using(var g=Graphics.FromImage(image))
            using(var font=new Font("Arial",14,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var brush=new SolidBrush(Color.FromArgb(203,236,254)))
            using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
                g.Clear(Color.White);g.FillRectangle(Brushes.Gray,15,133,1550,52);
                for(int n=0;n<labels.Length;n++){
                    var r=new Rectangle(122+n*150,151,148,22);g.FillRectangle(brush,r);g.DrawRectangle(Pens.Gray,r);
                    g.DrawString(labels[n],font,Brushes.Black,r,fmt);
                }
                var words=AutoVision.Read(image,CancellationToken.None);
                var s=AutoVision.Analyze(image,words,CancellationToken.None,false,true);
                Check(AutoVision.BlueHome(s)&&AutoVision.TopGroups(s)==9,"nine blue tabs OCR: "+s.TopDiagnostic+" | "+s.BlueReadDetails);
                if(!String.IsNullOrEmpty(log))File.WriteAllText(log,"Nine blue navigation tabs recognized with no home button: "+s.TopDiagnostic);
            }return 0;
        }catch(Exception e){if(!String.IsNullOrEmpty(log))File.WriteAllText(log,e.ToString());return 1;}
    }
    static AutoText Word(string s,int x,int y,int w,string line){return new AutoText{Text=s,Box=new Box{X=x,Y=y,W=w,H=15},Confidence=95,Line=line};}
    public static int Run(){
        string log=Environment.GetEnvironmentVariable("OA_AUTO_LOG");
        try{
            DirectPagesTests.Run();
            var origin="http://tms.example";var current=new Uri(origin+"/schematics");
            Check(AutoForm.AllowedNavigation(new Uri(origin+"/next"),current,origin),"same origin allowed");
            Check(AutoForm.AllowedNavigation(new Uri("javascript:void(0)"),current,origin)&&AutoForm.AllowedNavigation(new Uri("about:blank"),current,origin),"trusted document internal navigation");
            Check(!AutoForm.AllowedNavigation(new Uri("https://other.example/"),current,origin)&&!AutoForm.AllowedNavigation(new Uri("file:///C:/test"),current,origin)&&!AutoForm.AllowedNavigation(new Uri("javascript:void(0)"),new Uri("about:blank"),origin),"block unrelated and untrusted navigation");
            var root=new AutoScreen{Signature="root"};var blank=new AutoScreen{Signature=""};var page=new AutoScreen{Signature="target"};
            page.Titles.Add("KS-MH-01");
            Check(!AutoNavigator.Transition(root,blank,"KLIMA SANTRALLERI")&&!AutoNavigator.Transition(root,root,"KLIMA SANTRALLERI")&&AutoNavigator.Transition(root,page,"KS-MH-01")&&!AutoNavigator.Transition(root,page,"KS-MH-02"),"blank/stale/wrong heading rejected");
            var a=new AutoSettings{ByClock=true,Times=new List<string>{"08:30","17:45"}};
            Check(AutoClock.Next(new DateTime(2026,12,30,8,0,0),a)==new DateTime(2026,12,30,8,30,0),"today plan");
            Check(AutoClock.Next(new DateTime(2026,12,30,17,45,0),a)==new DateTime(2026,12,31,8,30,0),"next day plan");
            a.ByClock=false;a.Interval=20;Check(AutoClock.Next(new DateTime(2026,12,30,8,0,0),a).Minute==20,"interval");
            Check(!AutoVision.SafeKey("RESET")&&!AutoVision.SafeKey("START")&&!AutoVision.SafeKey("KS-MH-01 RESET")&&AutoVision.SafeKey("KS-MH-01")&&AutoVision.Key("VAV'LER")=="VAV","navigation whitelist");
            using(var b=new Bitmap(1200,700)){
                using(var g=Graphics.FromImage(b)){g.Clear(Color.White);g.FillRectangle(Brushes.Orange,260,20,650,40);}
                var words=new List<AutoText>{Word("Ana",280,30,30,"a"),Word("Sayfa",316,30,45,"a"),Word("Klima",430,30,45,"b"),Word("Santralleri",481,30,75,"b"),Word("VAV'ler",650,30,68,"c"),
                    Word("RESET",800,30,54,"d"),Word("KS-MH-01",510,82,100,"e"),
                    Word("Elektrik",450,190,65,"f"),Word("Arıza",521,190,42,"f"),Word("Arıza",650,190,42,"g"),
                    Word("FK",450,226,25,"h"),Word("Arıza",478,226,42,"h"),Word("Normal",650,226,60,"i"),
                    Word("Filtre",450,260,45,"j"),Word("Arıza",501,260,42,"j"),Word("Arıza",650,260,42,"k"),
                    Word("Ham",350,500,35,"l"),Word("Su",392,500,22,"l"),Word("Deposu",420,500,65,"l"),Word("93,2",560,500,40,"m"),Word("%",607,500,15,"m")};
                var scr=AutoVision.Analyze(b,words,CancellationToken.None,true,false);
                Check(scr.Links.Count==3&&scr.Links.Any(x=>x.Key==AutoVision.Home)&&scr.Links.Any(x=>x.Key=="VAV"),"known orange navigation only: "+String.Join(", ",scr.Links.Select(x=>x.Key)));
                Check(scr.Titles.Contains("KS-MH-01"),"equipment heading");
                Check(scr.Observations.Any(x=>x.Rule.Kind=="fault"&&x.Reading.State==1)&&scr.Observations.Any(x=>x.Rule.Kind=="fault"&&x.Reading.State==0),"fault value not label");
                Check(scr.Observations.Any(x=>x.Rule.Kind=="tank"&&x.Reading.State==1),"tank > 92");
                Check(!scr.Observations.Any(x=>x.Rule.Name.Contains("FILTRE")),"ignore filter");
            }
            using(var b=new Bitmap(1300,600)){
                using(var g=Graphics.FromImage(b))g.Clear(Color.White);
                var words=new List<AutoText>{Word("ELK",760,80,30,"a"),Word("ISITICI",795,80,50,"a"),Word("START-STOP",760,102,108,"b"),Word("DURUM",900,102,65,"c"),Word("ARIZA",1010,102,55,"d"),Word("SICAKLIGI",1130,102,90,"e"),
                    Word("T1-K1-55",40,150,90,"f"),Word("Stop",795,150,38,"g"),Word("Normal",900,150,65,"h"),Word("Normal",1010,150,55,"i"),Word("26,4",1150,150,40,"j"),
                    Word("T1-K1-56",40,185,90,"k"),Word("Start",795,185,38,"l"),Word("Devrede",900,185,65,"m"),Word("Normal",1010,185,55,"n"),Word("32,4",1150,185,40,"o")};
                var scr=AutoVision.Analyze(b,words,CancellationToken.None,true,false);
                Check(scr.HeaterRows==2&&scr.Observations.Any(x=>x.Rule.Name.StartsWith("T1-K1-55")&&x.Rule.Kind=="heater"&&x.Reading.State==1)&&scr.Observations.Any(x=>x.Rule.Name.StartsWith("T1-K1-56")&&x.Rule.Kind=="heater"&&x.Reading.State==0),"heater same row");
            }
            var choice=new AutoSettings();choice.Entries.Add(new AutoEntry{Id="KLIMA SANTRALLERI / KS-MH-01",Name="KS-MH-01",Group="KLIMA SANTRALLERI",Route=new List<string>{"KLIMA SANTRALLERI","KS-MH-01"}});
            using(var dialog=new AutoChoiceForm(choice)){dialog.Show();System.Windows.Forms.Application.DoEvents();dialog.Size=new Size(880,500);System.Windows.Forms.Application.DoEvents();dialog.Close();}
            using(var b=new Bitmap(1200,700)){
                using(var g=Graphics.FromImage(b)){g.Clear(Color.White);g.FillRectangle(new SolidBrush(Color.FromArgb(203,236,254)),50,20,1100,45);}
                var words=new List<AutoText>{Word("Klima",100,34,45,"a"),Word("Santralleri",151,34,75,"a"),Word("Fanlar",320,34,65,"b"),Word("FCU",490,34,35,"c"),Word("Vav'ler",650,34,68,"d")};
                var scr=AutoVision.Analyze(b,words,CancellationToken.None,false,false);
                Check(AutoVision.BlueHome(scr)&&AutoVision.MenuReady(scr)&&AutoVision.TopGroups(scr)==4&&!scr.Links.Any(x=>x.Key==AutoVision.Home),"blue landing menu without Ana Sayfa");
            }
            if(!String.IsNullOrEmpty(log))File.WriteAllText(log,"Direct TSS guard, session/query, explicit list, duplicate/privacy tests; origin guard and blank/stale transition checks; blue home menu with no Ana Sayfa, selection/splitter window tested; Auto navigation whitelist, explicit fault/tank/heat values, schedule rollover, interval: passed. Synthetic, no live connection.");
            return 0;
        }catch(Exception e){if(!String.IsNullOrEmpty(log))File.WriteAllText(log,e.ToString());return 1;}
    }
}
}
