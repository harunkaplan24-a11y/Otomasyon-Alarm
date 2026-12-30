using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace AlarmMonitor {
internal static class BridgeTests {
    static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);}
    static BridgeProfile Sample(){
        var p=new BridgeProfile{Name="KS",Rows=2,Cols=1,Menu=new Box{X=0,Y=65,W=220,H=100},ListNormal=true};
        p.Template.Width=1000;p.Template.Height=200;p.Template.Anchor=new Box{X=250,Y=0,W=730,H=52};
        p.Template.Rules.Add(new Rule{Id="a",Name="ASP FK",Kind="fault",Area=new Box{X=280,Y=80,W=250,H=48},AlarmWords="ARIZA",NormalWords="NORMAL",Baseline=false,AlertUnexpected=false});
        p.Targets.Add(new BridgeTarget{Menu="KS-MH-01",Heading="KS-MH-01"});p.Targets.Add(new BridgeTarget{Menu="KS-MH-02",Heading="KS-MH-02"});return p;
    }
    public static int Run(){
        string log=Environment.GetEnvironmentVariable("OA_BRIDGE_LOG");
        try{
            var p=Store.Copy(Sample());p.Validate();
            Check(BridgeLogic.MenuKey("KS-MH01")=="KS-MH-01"&&BridgeLogic.MenuKey("KS-MH.07")=="KS-MH-07","menu punctuation");
            Check(BridgeLogic.HeadingMatches("KS-MH-01/EF-MH-02/EF-MH-03","KS-MH-01"),"compound title");
            Check(BridgeLogic.MenuKey("KS.MH.O2")=="KS-MH-02"&&BridgeLogic.MenuKey("KS-MHO5")=="KS-MH-05"&&BridgeLogic.MenuKey("KS-T2-01")=="KS-T2-01","bounded code corrections");
            Check(BridgeLogic.AgreeCode(new OcrText{Text="KS-MHO1",Confidence=35},new OcrText{Text="KS.MH.01",Confidence=25})=="KS-MH-01","two read agreement");
            Check(BridgeLogic.AgreeCode(new OcrText{Text="KS-MH-01",Confidence=99},new OcrText{Text="KS-MH-02",Confidence=99})==null&&BridgeLogic.AgreeCode(new OcrText{Text="RESET",Confidence=99},new OcrText{Text="RESET",Confidence=99})==null,"reject conflicting or command text");
            Check(!BridgeLogic.HeadingMatches("KS-MH-02/EF-MH-01","KS-MH-01")&&!BridgeLogic.HeadingMatches("KS-MH-01/RESET","KS-MH-01"),"wrong title");
            var cells=p.Cells();Check(cells.Count==2&&cells[0].Rect().Bottom<cells[1].Rect().Top,"menu geometry");
            p.Targets[1].Menu="RESET";try{p.Validate();return 2;}catch(IOException){}
            p=Sample();p.Template.Rules[0].Area=cells[0];try{p.Validate();return 3;}catch(IOException){}
            // Verify the installed MSHTML WebBrowser COM host without contacting a server.
            using(var f=new Form{Size=new Size(640,480),ShowInTaskbar=false})
            using(var web=new BridgeBrowser{Dock=DockStyle.Fill}){
                f.Controls.Add(web);f.Show();web.Navigate("about:blank");
                var timeout=DateTime.UtcNow.AddSeconds(10);
                while((web.ReadyState!=WebBrowserReadyState.Complete||web.Document==null)&&DateTime.UtcNow<timeout){Application.DoEvents();System.Threading.Thread.Sleep(50);}
                Check(web.Document!=null,"WebBrowser COM document");
                web.DocumentText="<html><body><h1 id='test'>Bridge test local</h1></body></html>";
                timeout=DateTime.UtcNow.AddSeconds(10);
                while((web.Document==null||web.Document.GetElementById("test")==null)&&DateTime.UtcNow<timeout){Application.DoEvents();System.Threading.Thread.Sleep(50);}
                Check(web.Document!=null&&web.Document.GetElementById("test")!=null,"WebBrowser HTML render");
                string zoomResult;
                try{web.SetZoom(80);web.SetZoom(100);zoomResult="Optical zoom command succeeded.";}
                catch(System.Runtime.InteropServices.COMException e){zoomResult="Optional optical zoom not supported by this host: 0x"+e.ErrorCode.ToString("X8");}
                if(!String.IsNullOrEmpty(log))File.WriteAllText(log,"Embedded IE "+web.Version+" • local HTML DOM verified. "+zoomResult+" Java not tested.");
            }
            return 0;
        }catch(Exception e){if(!String.IsNullOrEmpty(log))File.WriteAllText(log,e.ToString());return 1;}
    }
    static Bitmap Frame(string code,string value){
        var b=new Bitmap(1000,200);
        using(var g=Graphics.FromImage(b))using(var font=new Font("Arial",17,FontStyle.Bold)){
            g.Clear(Color.White);g.DrawString("KS-MH-01",font,Brushes.Black,10,76);g.DrawString("KS-MH-02",font,Brushes.Black,10,126);
            g.DrawString(code,font,Brushes.Black,265,8);g.DrawString(value,font,Brushes.Black,290,90);
        }return b;
    }
    public static int OcrRun(){
        string log=Environment.GetEnvironmentVariable("OA_BRIDGE_LOG");
        try{
            var p=Sample();
            using(var a=Frame("KS-MH-01/EF-MH-02/EF-MH-03","NORMAL"))using(var b=Frame("KS-MH-02","ARIZA")){
                var items=BridgeLogic.MenuItems(a,p);Check(items.Count==2,"bulk menu count "+String.Join(",",items.Select(item=>item.Label)));
                Check(BridgeLogic.Unique(items,"KS-MH-02").Area.Y>=115,"target cell");
                Check(BridgeLogic.Current(a,p)=="KS-MH-01"&&BridgeLogic.Current(b,p)=="KS-MH-02","source identity");
                var pageA=BridgeLogic.CreatePage(a,p,p.Targets[0]);var pageB=BridgeLogic.CreatePage(b,p,p.Targets[1]);var x=Sweep.Evaluate(a,pageA);var y=Sweep.Evaluate(b,pageB);
                Check(pageA.Rules[0].Id!=pageB.Rules[0].Id&&pageA.Rules[0].Id==BridgeLogic.CreatePage(a,p,p.Targets[0]).Rules[0].Id,"stable per-equipment alarm key");
                Check(x.Error==null&&x.Readings[pageA.Rules[0].Id].State==0&&y.Error==null&&y.Readings[pageB.Rules[0].Id].State==1,"reused field template");
                try{BridgeLogic.CreatePage(a,p,p.Targets[1]);return 4;}catch(IOException){}
                if(!String.IsNullOrEmpty(log))File.WriteAllText(log,"Bulk menu: "+String.Join(", ",items.Select(i=>i.Label))+"; two pages, same template, NORMAL and ARIZA verified.");
            }
            // Small centered codes, colored buttons, dark edges, and 19 rows.
            var nav=new BridgeProfile{Rows=19,Cols=1,Menu=new Box{X=0,Y=0,W=210,H=19*30}};
            using(var image=new Bitmap(210,19*30))
            using(var g=Graphics.FromImage(image))
            using(var font=new Font("Arial",12,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
                g.Clear(Color.White);
                for(int i=0;i<19;i++){
                    var rect=new Rectangle(4,i*30+2,202,26);
                    using(var brush=new SolidBrush(i==0?Color.LightGray:Color.PeachPuff))g.FillRectangle(brush,rect);
                    g.DrawRectangle(Pens.Gray,rect);
                    g.DrawString("KS-MH-"+(i+1).ToString("00"),font,Brushes.Black,rect,fmt);
                }
                var menu=BridgeLogic.MenuItems(image,nav);
                Check(menu.Count==19&&menu.Select((m,i)=>m.Label=="KS-MH-"+(i+1).ToString("00")).All(x=>x),"19 colored menu rows: "+String.Join(", ",menu.Select(i=>i.Label)));
                // Verify the specialized path directly, not only when ordinary OCR fails.
                var area=BridgeLogic.MenuTextArea(nav.Cells()[0]);
                var readA=Ocr.Read(image,new[]{area},false,3,"eng",false,true)[0];
                var readB=Ocr.Read(image,new[]{area},false,4,"eng",false,true)[0];
                Check(BridgeLogic.AgreeCode(readA,readB)=="KS-MH-01","border-free agreement: "+readA.Text+" / "+readB.Text);
                if(!String.IsNullOrEmpty(log))File.AppendAllText(log,"\n19 colored bordered rows recognized; isolated code agreement verified.");
            }
            return 0;
        }catch(Exception e){if(!String.IsNullOrEmpty(log))File.WriteAllText(log,e.ToString());return 1;}
    }
}
}
