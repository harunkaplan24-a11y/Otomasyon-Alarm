using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace AlarmMonitor {
internal sealed class DirectPageLink {
    public string Key; public Uri Url; public bool Supplied;
}
internal sealed class DirectPageSnapshot {
    public readonly List<DirectPageLink> Links=new List<DirectPageLink>();
    public readonly HashSet<string> Sids=new HashSet<string>(StringComparer.Ordinal);
    public int Documents,Anchors,Tss,Rejected,Errors; public bool Limited;
    public string Summary(){
        return "HTML belge: "+Documents+" | bağlantı: "+Anchors+" | TSS adayı: "+Tss+
            " | güvenli sayfa: "+Keys().Length+
            " | reddedilen: "+Rejected+" | hata: "+Errors+(Limited?" | sınırlandı":"")+
            " | doğrulanmış menü etiketleri: "+String.Join(", ",Keys().OrderBy(x=>x).Take(60));
    }
    public string[] Keys(){return Links.GroupBy(x=>x.Key).Where(g=>g.Select(x=>x.Url.AbsoluteUri).Distinct(StringComparer.Ordinal).Count()==1).Select(g=>g.Key).ToArray();}
    public Uri Unique(string key){
        var matches=Links.Where(x=>x.Key==key).Select(x=>x.Url.AbsoluteUri).Distinct(StringComparer.Ordinal).ToList();
        if(matches.Count!=1)throw new IOException("Doğrudan sayfa bağlantısı tekil olarak bulunamadı: "+key+". Java tıklaması yapılmadı.");
        return new Uri(matches[0]);
    }
}
internal static class DirectPages {
    public static string Origin(Uri u){return u!=null&&(u.Scheme=="https"||u.Scheme=="http")&&String.IsNullOrEmpty(u.UserInfo)?u.GetLeftPart(UriPartial.Authority):"";}
    public static bool SameOrigin(Uri u,string origin){return !String.IsNullOrEmpty(origin)&&String.Equals(Origin(u),origin,StringComparison.OrdinalIgnoreCase);}
    static bool Token(string value){return value!=null&&Regex.IsMatch(value,@"^[A-Za-z0-9_-]{1,512}$");}
    internal static string SessionId(Uri u){
        if(u==null||u.Query.Length>4096)return null;
        var parts=u.Query.TrimStart('?').Split('&').Where(p=>p.StartsWith("SID=",StringComparison.OrdinalIgnoreCase)).ToArray();
        return parts.Length==1&&Token(parts[0].Substring(4))?parts[0].Substring(4):null;
    }
    // Only ordinary, explicit TSS schematic routes. No action URLs, form submit,
    // scripts, guessed addresses, redirects to external origins or new credentials.
    internal static bool TryTarget(string raw,Uri context,string origin,ICollection<string> sessions,out Uri target){
        target=null;Uri u;
        if(String.IsNullOrWhiteSpace(raw)||raw.Length>4096||raw.Any(c=>Char.IsControl(c))||
           raw.IndexOf('\\')>=0||raw.StartsWith("//",StringComparison.Ordinal)||!Uri.TryCreate(context,raw,out u)||
           !SameOrigin(u,origin)||!String.IsNullOrEmpty(u.Fragment))return false;
        string path=u.AbsolutePath;
        if(!path.StartsWith("/Pages/",StringComparison.OrdinalIgnoreCase)||!path.EndsWith(".tss",StringComparison.OrdinalIgnoreCase)||
           Regex.IsMatch(raw,@"(?i)%(?:2f|5c|25|3f|23|00|0a|0d)|(^|/)\.{1,2}(/|$)"))return false;
        string decoded;
        try{decoded=Uri.UnescapeDataString(path);}catch{return false;}
        if(decoded.Any(c=>Char.IsControl(c))||decoded.IndexOfAny(new[]{'\\','?','#','%'})>=0||
           decoded.Split('/').Skip(2).Any(x=>String.IsNullOrWhiteSpace(x)||x=="."||x==".."))return false;
        var query=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if(u.Query.Length>0){
            foreach(var p in u.Query.Substring(1).Split('&')){
                int eq=p.IndexOf('=');if(eq<=0)return false;
                string name=p.Substring(0,eq),value=p.Substring(eq+1);
                if(!query.Add(name))return false;
                if(name.Equals("SID",StringComparison.OrdinalIgnoreCase)){
                    if(!Token(value)||sessions==null||sessions.Count!=1||!sessions.Contains(value))return false;
                }else if(name.Equals("NOALARMS",StringComparison.OrdinalIgnoreCase)){
                    if(!value.Equals("true",StringComparison.OrdinalIgnoreCase)&&!value.Equals("false",StringComparison.OrdinalIgnoreCase))return false;
                }else return false;
            }
        }
        target=u;return true;
    }
    public static bool Current(Uri actual,Uri requested,string origin){
        return requested!=null&&SameOrigin(actual,origin)&&SameOrigin(requested,origin)&&
            String.Equals(actual.AbsolutePath,requested.AbsolutePath,StringComparison.Ordinal)&&
            (SessionId(requested)==null||String.Equals(SessionId(actual),SessionId(requested),StringComparison.Ordinal));
    }
    static void CollectDocs(HtmlDocument d,string origin,List<HtmlDocument> docs,DirectPageSnapshot result,int depth,Stopwatch watch){
        if(d==null)return;
        if(depth>4||docs.Count>=12||watch.ElapsedMilliseconds>1800){result.Limited=true;return;}
        try{
            if(!SameOrigin(d.Url,origin))return;
            docs.Add(d);var sid=SessionId(d.Url);if(sid!=null)result.Sids.Add(sid);
            if(d.Window==null)return;
            var frames=d.Window.Frames;
            for(int i=0;i<Math.Min(12,frames.Count);i++){
                if(docs.Count>=12||watch.ElapsedMilliseconds>1800){result.Limited=true;break;}
                try{CollectDocs(frames[i].Document,origin,docs,result,depth+1,watch);}catch{result.Errors++;}
            }
        }catch{result.Errors++;}
    }
    public static DirectPageSnapshot Inspect(WebBrowser browser,string origin,IEnumerable<DirectPageLink> supplied){
        var result=new DirectPageSnapshot();var watch=Stopwatch.StartNew();var docs=new List<HtmlDocument>();
        try{
            var sid=SameOrigin(browser.Url,origin)?SessionId(browser.Url):null;if(sid!=null)result.Sids.Add(sid);
            CollectDocs(browser.Document,origin,docs,result,0,watch);result.Documents=docs.Count;
            foreach(var d in docs){
                if(result.Anchors>=350||watch.ElapsedMilliseconds>2300){result.Limited=true;break;}
                try{
                    foreach(HtmlElement a in d.GetElementsByTagName("a")){
                        if(result.Anchors>=350||watch.ElapsedMilliseconds>2300){result.Limited=true;break;}
                        result.Anchors++;
                        var raw=a.GetAttribute("href");Uri maybe;
                        if(!Uri.TryCreate(d.Url,raw,out maybe)||!maybe.AbsolutePath.EndsWith(".tss",StringComparison.OrdinalIgnoreCase))continue;
                        result.Tss++;
                        string label=a.InnerText??"";if(label.Length>120){result.Rejected++;continue;}
                        string key=AutoVision.Key(label);
                        Uri target;
                        if(!AutoVision.SafeKey(key)||!TryTarget(raw,d.Url,origin,result.Sids,out target)){result.Rejected++;continue;}
                        result.Links.Add(new DirectPageLink{Key=key,Url=target});
                    }
                }catch{result.Errors++;}
            }
        }catch{result.Errors++;}
        AppendSupplied(result,browser.Url,origin,supplied);
        return result;
    }
    internal static void AppendSupplied(DirectPageSnapshot result,Uri context,string origin,IEnumerable<DirectPageLink> supplied){
        if(supplied!=null&&SameOrigin(context,origin)){
            foreach(var link in supplied.Take(500)){
                Uri accepted;
                if(AutoVision.SafeKey(link.Key)&&TryTarget(link.Url.AbsoluteUri,context,origin,result.Sids,out accepted))
                    result.Links.Add(new DirectPageLink{Key=link.Key,Url=accepted,Supplied=true});
                else result.Rejected++;
            }
        }
    }
    internal static List<DirectPageLink> ParseList(string input,Uri context,string origin,ICollection<string> sessions){
        var result=new List<DirectPageLink>();int row=0;
        foreach(var line in (input??"").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
            row++;if(row>250)throw new IOException("En fazla 250 adres eklenebilir.");
            if(String.IsNullOrWhiteSpace(line))continue;
            int sep=line.IndexOf('|');if(sep<1)throw new IOException("Satır "+row+": menü/ekipman adı | sayfa adresi biçimini kullanın.");
            string key=AutoVision.Key(line.Substring(0,sep));Uri target;
            if(!AutoVision.SafeKey(key)||!TryTarget(line.Substring(sep+1).Trim(),context,origin,sessions,out target))throw new IOException("Satır "+row+": doğrulanmış sayfa adı, aynı oturum ve TSS adresi gerekli.");
            result.Add(new DirectPageLink{Key=key,Url=target,Supplied=true});
        }
        if(result.GroupBy(x=>x.Key).Any(g=>g.Select(x=>x.Url.AbsoluteUri).Distinct(StringComparer.Ordinal).Count()!=1))throw new IOException("Aynı menü/ekipman adı için farklı adresler var.");
        return result;
    }
}
internal static class DirectPagesTests {
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    public static void Run(){
        string origin="https://example.invalid";
        var context=new Uri(origin+"/Pages/Example/Root.tss?SID=TEST_123&NOALARMS=true");
        var sessions=new HashSet<string>{DirectPages.SessionId(context)};Uri target;
        Check(DirectPages.TryTarget("/Pages/Example/Klima%20Santralleri.tss?SID=TEST_123&NOALARMS=true",context,origin,sessions,out target),"valid explicit TSS");
        Check(DirectPages.Current(target,target,origin),"current valid");
        Check(!DirectPages.Current(context,target,origin),"wrong page");
        Check(DirectPages.TryTarget("/Pages/Examples/%C4%B0stasyon.tss",context,origin,sessions,out target),"unicode page");
        foreach(string bad in new[]{
            "https://other.invalid/Pages/Example/Root.tss","http://example.invalid/Pages/Example/Root.tss",
            "https://user@example.invalid/Pages/Example/Root.tss","//example.invalid/Pages/Example/Root.tss",
            "javascript:void(0)","/cmd.tss","/Pages/Example/Root.tss?SET=ON",
            "/Pages/Example/Root.tss?SID=OTHER","/Pages/Example/Root.tss?SID=TEST_123&SID=TEST_123",
            "/Pages/Example/Root.tss?NOALARMS=1","/Pages/Example/Root.tss#action",
            "/Pages/Example/..%2fRoot.tss","/Pages/Example/../Root.tss","/Pages/Example/%255cRoot.tss",
            "/Pages/Example/%0dRoot.tss","/Pages/Example/Root.tss?SID=TEST_123&command=reset"
        })Check(!DirectPages.TryTarget(bad,context,origin,sessions,out target),"unsafe target admitted");
        Check(!DirectPages.TryTarget("/Pages/X.tss?SID=TEST_123",context,origin,new HashSet<string>(),out target),"unobserved session rejected");
        Check(!DirectPages.TryTarget("/Pages/X.tss?SID=TEST_123",context,origin,new HashSet<string>{"TEST_123","OTHER"},out target),"ambiguous session rejected");
        var sample=DirectPages.ParseList("KLIMA SANTRALLERI | /Pages/Example/Climate.tss\nKS-MH-01 | /Pages/Example/Ks01.tss",context,origin,sessions);
        Check(sample.Count==2&&sample[1].Supplied,"local explicit list");
        var snap=new DirectPageSnapshot();snap.Links.AddRange(sample);snap.Links.Add(sample[0]);
        Check(snap.Keys().Length==2&&snap.Unique("KLIMA SANTRALLERI")==sample[0].Url,"identical matches deduplicated");
        snap.Links.Add(new DirectPageLink{Key="KLIMA SANTRALLERI",Url=new Uri(origin+"/Pages/Other.tss")});
        Check(!snap.Keys().Contains("KLIMA SANTRALLERI"),"ambiguous links hidden");
        bool threw=false;try{snap.Unique("KLIMA SANTRALLERI");}catch(IOException){threw=true;}Check(threw,"ambiguous route rejected");
        Check(!snap.Summary().Contains("example.invalid")&&!snap.Summary().Contains("TEST_123"),"no URL/session log");
        bool rejected=false;try{DirectPages.ParseList("RESET | /Pages/Example/Reset.tss",context,origin,sessions);}catch(IOException){rejected=true;}Check(rejected,"unsafe menu rejected");
        LoopbackBrowserTest();
    }
    // Synthetic, local-only real MSHTML navigation. No external network, Java,
    // Trend session, real equipment or control command used.
    static void LoopbackBrowserTest(){
        var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
        string origin="http://127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port;
        var server=new Thread(delegate(){
            try{
                while(true){
                    using(var client=listener.AcceptTcpClient()){
                        client.ReceiveTimeout=2000;client.SendTimeout=2000;
                        try{
                            using(var stream=client.GetStream()){
                                string req;using(var reader=new StreamReader(stream,Encoding.ASCII,false,1024,true)){
                                    req=reader.ReadLine()??"";for(int i=0;i<60;i++){var line=reader.ReadLine();if(String.IsNullOrEmpty(line))break;}
                                }
                                string body=req.StartsWith("GET /Pages/Root.tss",StringComparison.Ordinal)?
                                    "<html><body><h1 id='root'>Synthetic root</h1><a href='/Pages/Target.tss?SID=TEST_123&amp;NOALARMS=true'>KLIMA SANTRALLERI</a><a href='/Pages/Other.tss?SID=OTHER'>FANLAR</a><a href='/Pages/Other.tss?command=1'>FCU</a><a href='/Pages/Other.tss'>RESET</a></body></html>":
                                    req.StartsWith("GET /Pages/Target.tss",StringComparison.Ordinal)?"<html><body><h1 id='target'>Synthetic destination</h1></body></html>":"<html><body>Not a test page</body></html>";
                                var bytes=Encoding.UTF8.GetBytes(body);
                                var head=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=UTF-8\r\nContent-Length: "+bytes.Length+"\r\nConnection: close\r\nCache-Control: no-store\r\n\r\n");
                                stream.Write(head,0,head.Length);stream.Write(bytes,0,bytes.Length);
                            }
                        }catch(IOException){}catch(SocketException){}
                    }
                }
            }catch(SocketException){}catch(ObjectDisposedException){}
        }){IsBackground=true};
        server.Start();
        try{
            using(var form=new Form{ShowInTaskbar=false,Width=640,Height=480})
            using(var web=new BridgeBrowser{Dock=DockStyle.Fill}){
                form.Controls.Add(web);form.Show();
                web.Navigate(origin+"/Pages/Root.tss?SID=TEST_123");
                WaitForElement(web,"root");
                var snap=DirectPages.Inspect(web,origin,null);
                Check(snap.Keys().SequenceEqual(new[]{"KLIMA SANTRALLERI"}),"actual embedded DOM accepted only known TSS href: "+snap.Summary());
                var target=snap.Unique("KLIMA SANTRALLERI");web.Navigate(target);
                WaitForElement(web,"target");
                Check(DirectPages.Current(web.Url,target,origin)&&DirectPages.Current(web.Document.Url,target,origin),"real local browser direct navigation");
                Check(DirectPages.Inspect(web,origin,null).Keys().Length==0,"no invented links on destination");
                form.Close();
            }
        }finally{listener.Stop();server.Join(3000);}
    }
    static void WaitForElement(WebBrowser web,string id){
        var until=DateTime.UtcNow.AddSeconds(15);
        while(DateTime.UtcNow<until){
            Application.DoEvents();
            if(!web.IsBusy&&web.ReadyState==WebBrowserReadyState.Complete&&web.Document!=null&&web.Document.GetElementById(id)!=null)return;
            Thread.Sleep(50);
        }
        throw new IOException("Yerel sentetik IE belge yükleme zaman aşımı.");
    }

}
}
