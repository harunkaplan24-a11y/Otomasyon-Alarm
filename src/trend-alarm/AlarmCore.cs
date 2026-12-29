using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace TrendAlarm {
public sealed class EventRow {
    public string Time {get;set;}
    public string Priority {get;set;}
    public string Module {get;set;}
    public string Description {get;set;}
    public string Site {get;set;}
    public string Lan {get;set;}
    public string Controller {get;set;}
    [ScriptIgnore] public string Id {get {return Rules.Hash(Rules.Normal(Time)+"|"+SourceKey+"|"+Rules.Normal(Description));}}
    [ScriptIgnore] public string SourceKey {get{return Rules.Normal(Site)+"|"+Rules.Normal(Lan)+"|"+Rules.Normal(Controller)+"|"+Rules.Normal(Module);}}
}
public sealed class Snapshot {
    public string Error {get;set;}
    public List<EventRow> Rows {get;set;}
    public int NativeCount {get;set;}
    public bool HiddenSource {get;set;}
    public long ListHandle {get;set;}
    public long ParentHandle {get;set;}
    public long HeaderHandle {get;set;}
    public uint SourcePid {get;set;}
    public string ReadAt {get;set;}
    public Snapshot(){Rows=new List<EventRow>();Error="";}
}
public sealed class Incident {
    public bool Active {get;set;}
    public string LastAudibleDay {get;set;}
    public string Module {get;set;}
    public string Controller {get;set;}
    public string Description {get;set;}
    public string LastTime {get;set;}
    public string Category {get;set;}
    public long LastSeen {get;set;}
}
public sealed class Entry {
    public string Time {get;set;}
    public string Module {get;set;}
    public string Description {get;set;}
    public string Controller {get;set;}
    public string Category {get;set;}
    public string Result {get;set;}
}
public sealed class Memory {
    public int Version {get;set;}
    public bool Initialized {get;set;}
    public bool DailyQuiet {get;set;}
    public bool ReviewSound {get;set;}
    public Dictionary<string,long> Seen {get;set;}
    public Dictionary<string,Incident> Incidents {get;set;}
    public List<string> LastSnapshot {get;set;}
    public List<Entry> Log {get;set;}
    public string LastRead {get;set;}
    public string LastNew {get;set;}
    public string SoundPath {get;set;}
    public Memory(){Version=1;DailyQuiet=true;ReviewSound=true;Seen=new Dictionary<string,long>();Incidents=new Dictionary<string,Incident>();LastSnapshot=new List<string>();Log=new List<Entry>();}
}
public sealed class Result {
    public bool Baseline, Gap, Changed;
    public int NewCount;
    public List<Entry> Alerts=new List<Entry>();
    public List<Entry> NewEntries=new List<Entry>();
}
internal static class Rules {
    static readonly Regex Fields=new Regex(@"^\s*Priority\s*:\s*(.*?)\s*;\s*Module label\s*:\s*(.*?)\s*;\s*Description\s*:\s*(.*?)\s*;\s*Site Name\s*:\s*(.*?)\s*;\s*LAN Name\s*:\s*(.*?)\s*;\s*OS Name\s*:\s*(.*?)\s*$",RegexOptions.IgnoreCase|RegexOptions.Singleline|RegexOptions.CultureInvariant);
    public static string Normal(string s){return Regex.Replace((s??"").Trim(),@"\s+"," ").ToUpperInvariant();}
    public static string Plain(string s){
        var b=new StringBuilder();
        foreach(char c in Normal(s).Normalize(NormalizationForm.FormD)){
            if(CharUnicodeInfo.GetUnicodeCategory(c)==UnicodeCategory.NonSpacingMark)continue;
            b.Append(c=='ı'||c=='İ'?'I':c);
        }
        return b.ToString().Normalize(NormalizationForm.FormC);
    }
    public static string Hash(string s){using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(s)));}
    public static bool TimeOf(string text,out DateTime time){
        time=default(DateTime);
        var m=Regex.Match(text??"", @"^\s*(\d{1,2}\s+\S+\s+\d{4})\s+\S+\s+(\d{1,2}:\d{2}:\d{2})\s*$");
        if(m.Success){
            string compact=m.Groups[1].Value+" "+m.Groups[2].Value;
            foreach(string culture in new[]{"tr-TR","en-US","en-GB"}){
                if(DateTime.TryParseExact(compact,"d MMMM yyyy H:mm:ss",CultureInfo.GetCultureInfo(culture),DateTimeStyles.AllowWhiteSpaces,out time))return true;
            }
        }
        return DateTime.TryParseExact(text,new[]{"yyyy-MM-dd HH:mm:ss","dd.MM.yyyy HH:mm:ss","d.M.yyyy H:mm:ss"},CultureInfo.InvariantCulture,DateTimeStyles.AllowWhiteSpaces,out time);
    }
    public static bool Parse(string time,string description,out EventRow row){
        row=null;DateTime parsed;
        if(!TimeOf(time,out parsed))return false;
        var m=Fields.Match(description??"");if(!m.Success)return false;
        var fields=new string[6];for(int i=0;i<6;i++)fields[i]=Regex.Replace(m.Groups[i+1].Value.Trim(),@"[\r\n\t]+"," ");
        if(fields[1].Length==0||fields[2].Length==0||fields[3].Length==0||fields[4].Length==0||fields[5].Length==0)return false;
        row=new EventRow{Time=parsed.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture),Priority=fields[0],Module=fields[1],Description=fields[2],Site=fields[3],Lan=fields[4],Controller=fields[5]};
        return true;
    }
    public static string Category(EventRow row){
        string d=Plain(row.Description),m=Plain(row.Module);
        if(Regex.IsMatch(d,@"\b(DEAF ETHERNET NODE|COMMUNICATION (FAILURE|FAULT|ERROR|LOST)|NETWORK (FAILURE|FAULT|ERROR)|HABERLESME (HATASI|ARIZASI|KESILDI))\b"))return "Haberleşme";
        if(Regex.IsMatch(m+" "+d,@"\b(DONMA|FROST|FREEZE|FREEZING|ANTIFROST|FREEZESTAT|DONMA TERMOSTATI)\b"))return "Donma";
        if(Regex.IsMatch(m+" "+d,@"\b(ARIZA|ARIZASI|FAULT|FAILURE|TRIP)\b"))return "Arıza";
        if(d.Contains("HIGH VALUE"))return "Yüksek değer";
        if(d.Contains("LOW VALUE"))return "Düşük değer";
        return "Alarm";
    }
    public static string Kind(EventRow row){
        string d=Plain(row.Description);
        if(Regex.IsMatch(d,@"\bCLEARED\b"))return "clear";
        if(Regex.IsMatch(d,@"\bOCCURRED\b"))return "on";
        if(d=="AUTOMATIC DATA RECORDING OK"||d.StartsWith("SCHEDULER COMMAND COMPLETED:"))return "routine";
        if(Category(row)=="Haberleşme")return "comm";
        // Other messages are recorded for review; never infer equipment faults from a label alone.
        return "review";
    }
    public static string Key(EventRow row){
        string d=Regex.Replace(Normal(row.Description),@"\b(OCCURRED|CLEARED)\b","").Trim();
        return Hash(row.SourceKey+"|"+Normal(d));
    }
    public static string Day(DateTime now){return now.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);}
    public static Result Apply(Memory mem,List<EventRow> rows,DateTime now){
        var result=new Result();
        var ids=rows.Select(x=>x.Id).ToList();
        var previous=new HashSet<string>(mem.LastSnapshot);
        var current=new HashSet<string>(ids);
        result.Baseline=!mem.Initialized;
        result.Changed=!ids.SequenceEqual(mem.LastSnapshot);
        result.Gap=mem.Initialized&&previous.Count>0&&!previous.Overlaps(current);
        mem.LastRead=now.ToString("yyyy-MM-dd HH:mm:ss");
        if(result.Changed||String.IsNullOrEmpty(mem.LastNew))mem.LastNew=mem.LastRead;
        string today=Day(now);
        // The list is arrival-ordered newest first, not strictly ordered by device timestamps.
        // Process oldest to newest in list order and never infer clearance from disappearance.
        for(int i=rows.Count-1;i>=0;i--){
            var row=rows[i];string id=ids[i];if(mem.Seen.ContainsKey(id)){mem.Seen[id]=now.Ticks;continue;}
            mem.Seen[id]=now.Ticks;result.NewCount++;
            string kind=Kind(row),cat=Category(row);
            if(kind=="routine")continue;
            var entry=new Entry{Time=row.Time,Module=row.Module,Description=row.Description,Controller=row.Controller,Category=cat};
            if(kind=="review"){
                entry.Category="İncelenecek olay";entry.Result=result.Baseline?"Başlangıç kaydı":"İncele";
                string reviewKey="review:"+Key(row);Incident item;
                if(!mem.Incidents.TryGetValue(reviewKey,out item)){item=new Incident();mem.Incidents[reviewKey]=item;}
                item.LastSeen=now.Ticks;item.Module=row.Module;item.Controller=row.Controller;item.Description=row.Description;item.Category=entry.Category;item.LastTime=row.Time;
                if(result.Baseline){DateTime t;if(TimeOf(row.Time,out t)&&Day(t)==today)item.LastAudibleDay=today;}
                else if(mem.ReviewSound&&item.LastAudibleDay!=today){item.LastAudibleDay=today;entry.Result="İnceleme uyarısı";result.Alerts.Add(entry);}
            }else{
                string key=Key(row);Incident incident;
                if(!mem.Incidents.TryGetValue(key,out incident)){
                    incident=new Incident();mem.Incidents[key]=incident;
                }
                incident.Module=row.Module;incident.Controller=row.Controller;incident.Description=row.Description;incident.Category=cat;incident.LastTime=row.Time;incident.LastSeen=now.Ticks;
                if(kind=="clear"){
                    incident.Active=false;
                    entry.Result="Düzeldi (CLEARED)";
                }else{
                    bool wasActive=incident.Active;incident.Active=true;
                    if(result.Baseline){
                        DateTime t;
                        if(TimeOf(row.Time,out t)&&Day(t)==today)incident.LastAudibleDay=today;
                        entry.Result="Başlangıç — sessiz";
                    }else if(wasActive)entry.Result="Devam ediyor — sessiz";
                    else if(mem.DailyQuiet&&incident.LastAudibleDay==today)entry.Result="Bugün bildirildi — sessiz";
                    else{
                        incident.LastAudibleDay=today;entry.Result=result.Gap?"Uyarı (izleme boşluğu)":"Yeni alarm";
                        result.Alerts.Add(entry);
                    }
                }
            }
            // Frequent communication duplicates are kept in incident memory, not in the visible event history.
            if(entry.Result!="Devam ediyor — sessiz"||kind!="comm"){
                mem.Log.Insert(0,entry);result.NewEntries.Add(entry);
            }
        }
        if(result.Gap){
            var e=new Entry{Time=mem.LastRead,Module="İzleme",Category="Veri boşluğu",Description="Önceki listeyle ortak kayıt kalmamış. Aradaki kayıtlar kaçmış olabilir.",Result="Kontrol gerekli"};
            mem.Log.Insert(0,e);result.NewEntries.Add(e);
        }
        mem.Initialized=true;mem.LastSnapshot=ids;
        if(mem.Log.Count>1000)mem.Log.RemoveRange(1000,mem.Log.Count-1000);
        long cutoff=now.AddDays(-14).Ticks;
        long seenCutoff=now.AddDays(-3).Ticks;
        foreach(string key in mem.Seen.Where(p=>p.Value<seenCutoff&&!current.Contains(p.Key)).Select(p=>p.Key).ToArray())mem.Seen.Remove(key);
        if(mem.Seen.Count>20000)foreach(string key in mem.Seen.Where(p=>!current.Contains(p.Key)).OrderBy(p=>p.Value).Take(mem.Seen.Count-20000).Select(p=>p.Key).ToArray())mem.Seen.Remove(key);
        foreach(string key in mem.Incidents.Where(p=>!p.Value.Active&&p.Value.LastSeen<cutoff).Select(p=>p.Key).ToArray())mem.Incidents.Remove(key);
        return result;
    }
}
internal static class Storage {
    static JavaScriptSerializer Serializer(){return new JavaScriptSerializer{MaxJsonLength=32000000,RecursionLimit=50};}
    public static string Serialize<T>(T value){return Serializer().Serialize(value);}
    public static T Deserialize<T>(string json){return Serializer().Deserialize<T>(json);}
    public static Memory Load(string file){
        if(!File.Exists(file)){
            if(File.Exists(file+".bak"))throw new IOException("Hafıza dosyası yok, ancak yedek var. Yetkili kişi dosyayı kontrol etmeli.");
            return new Memory();
        }
        var m=Deserialize<Memory>(File.ReadAllText(file,Encoding.UTF8));
        if(m==null||m.Version!=1||m.Seen==null||m.Incidents==null||m.LastSnapshot==null||m.Log==null)throw new IOException("Alarm hafızası geçersiz; otomatik sıfırlanmadı.");
        return m;
    }
    public static void Save(string file,Memory mem){
        Directory.CreateDirectory(Path.GetDirectoryName(file));string tmp=file+".tmp";
        try{
            using(var f=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None)){
                byte[] bytes=new UTF8Encoding(false).GetBytes(Serialize(mem));f.Write(bytes,0,bytes.Length);f.Flush(true);
            }
            if(File.Exists(file))File.Replace(tmp,file,file+".bak");
            else File.Move(tmp,file);
        }finally{try{if(File.Exists(tmp))File.Delete(tmp);}catch{}}
    }
}
}
