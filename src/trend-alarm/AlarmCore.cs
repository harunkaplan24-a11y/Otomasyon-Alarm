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
    public string ReadStage {get;set;}
    public long ReadMilliseconds {get;set;}
    public Snapshot(){Rows=new List<EventRow>();Error="";}
}
public sealed class Incident {
    public bool Active {get;set;}
    public string LastAudibleDay {get;set;}
    public string Module {get;set;}
    public string Controller {get;set;}
    public string Description {get;set;}
    public string LastTime {get;set;}
    public string Priority {get;set;}
    public string Category {get;set;}
    public long LastSeen {get;set;}
    public bool FanClearedRearm {get;set;}
    public string FanResetUsed {get;set;}
}
public sealed class FanReset {
    public string EventId {get;set;}
    public long SeenAt {get;set;}
}
public sealed class Entry {
    public string SourceId {get;set;}
    public string Time {get;set;}
    public string Module {get;set;}
    public string Description {get;set;}
    public string Controller {get;set;}
    public string Priority {get;set;}
    public string Category {get;set;}
    public string Result {get;set;}
}
public sealed class Memory {
    public int Version {get;set;}
    public bool Initialized {get;set;}
    public bool DailyQuiet {get;set;}
    public bool ReviewSound {get;set;}
    public int FilterVersion {get;set;}
    public bool IncludeValues {get;set;}
    public bool IncludeCommunication {get;set;}
    public bool IncludeOther {get;set;}
    public string SoundName {get;set;}
    public Dictionary<string,long> Seen {get;set;}
    public Dictionary<string,Incident> Incidents {get;set;}
    public Dictionary<string,FanReset> FanResets {get;set;}
    public List<string> LastSnapshot {get;set;}
    public List<Entry> Log {get;set;}
    public string LastRead {get;set;}
    public string LastNew {get;set;}
    public string SoundPath {get;set;}
    public Memory(){Version=1;DailyQuiet=true;Seen=new Dictionary<string,long>();Incidents=new Dictionary<string,Incident>();FanResets=new Dictionary<string,FanReset>();LastSnapshot=new List<string>();Log=new List<Entry>();}
}
public sealed class Result {
    public bool Baseline, Gap, Changed;
    public int NewCount;
    public List<Entry> Alerts=new List<Entry>();
    public List<Entry> NewEntries=new List<Entry>();
    // Per-read decisions are transient, never persisted in the alarm memory.
    public Dictionary<string,string> Decisions=new Dictionary<string,string>();
    public Dictionary<int,string> RowDecisions=new Dictionary<int,string>();
    public void RecordDecision(int position,string id,string decision){
        Decisions[id]=decision;RowDecisions[position]=decision;
    }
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
        if(Regex.IsMatch(m+" "+d,@"\b(TIME\s*[- ]?\s*OUT|ZAMAN ASIMI)\b"))return "Timeout";
        if(Regex.IsMatch(m+" "+d,@"\b(YANGIN|DUMAN|FIRE|SMOKE|FLOOD|SU BASKINI|GAZ KACAGI|GAS LEAK|ACIL DURUM|EMERGENCY)\b"))return "Güvenlik";
        if(Regex.IsMatch(m+" "+d,@"\b(ISITICI|HEATER|HEATERS|ELEKTRIKLI ISITMA|ELECTRIC(AL)? HEATING)\b"))return "Isıtıcı";
        if(d.Contains("HIGH VALUE"))return "Yüksek değer";
        if(d.Contains("LOW VALUE"))return "Düşük değer";
        return "Alarm";
    }
    public static void EnsureFilters(Memory mem){
        if(mem.FanResets==null)mem.FanResets=new Dictionary<string,FanReset>();
        if(mem.FilterVersion>=3)return;
        // New focused profile. Keep every previously saved record and incident intact.
        mem.IncludeValues=false;mem.IncludeCommunication=false;mem.IncludeOther=false;
        mem.ReviewSound=false;mem.FilterVersion=3;
    }
    static bool Has(string text,string pattern){return Regex.IsMatch(text,pattern,RegexOptions.CultureInvariant);}
    static bool IsAhu(string m){
        return Has(m,@"\b(KS\b|KS\s*[-_ ]\s*[A-Z0-9]|KSMH\d|AHU\b|KLIMA SANTRAL\w*)");
    }
    static bool IsHeater(string m){
        return Has(m,@"\b(EH(?:\d+)?(?=\b|[-_])|ELK\.?\s*ISITICI\w*|ELEKTRIK(LI)?\s*ISITICI\w*|ISITICI\w*|HEATER\w*|ELEKTRIKLI ISITMA|ELECTRIC(AL)? HEATING)\b");
    }
    static bool IsExhaust(string m){
        return Has(m,@"\b(EF\s*[-_ ]\s*[A-Z0-9]|EG[ZS]O[ZS]\w*|EXHAUST\s*FAN\w*)");
    }
    static bool IsAspiratorOrFan(string m){
        return Has(m,@"\b(ASP(?:IRATOR)?|VNT|VANT(?:ILATOR)?|VENTILATOR|FAN)(?=\b|[-_]|\d)");
    }
    static bool IsFk(string m){
        return Has(m,@"\b(FK|F\.\s*K\.?|FREKANS KONVERTOR\w*|VFD|INVERTER)(?=\b|[-_]|\d)");
    }
    static bool IsFkFeedback(string m){
        return IsFk(m)&&Has(m,@"\b(FEEDBACK|FBACK|GERI BESLEME\w*)\b");
    }
    static bool IsBareFanPoint(string m){
        return Has(m,@"\b(ASP(?:IRATOR)?|VNT|VANT(?:ILATOR)?|VENTILATOR|FAN)\s*[-_ ]?\s*\d+\s*$");
    }
    static bool IsAhuFan(string m){
        return IsAhu(m)&&Has(m,@"\b(ASP(?:IRATOR)?|VNT|VANT(?:ILATOR)?|VENTILATOR)(?=\b|[-_]|\d)");
    }
    // Reset correlation requires the SAME site, LAN, controller, AHU prefix and numbered fan.
    // ASP. F2 and ASP-2 share a key; VANT-2 is deliberately a different key.
    static string FanKey(EventRow row){
        string m=Plain(row.Module);
        if(!IsAhuFan(m))return "";
        var match=Regex.Match(m,@"\b(ASP(?:IRATOR)?|VNT|VANT(?:ILATOR)?|VENTILATOR)\.?\s*[-_ ]?\s*(?:F\s*[-_ ]?\s*)?(\d+)\b",RegexOptions.CultureInvariant);
        if(!match.Success)return "";
        string prefix=Regex.Replace(m.Substring(0,match.Index).Trim(' ','-','_'),@"[\s_-]+","-");
        int index;
        if(prefix.Length==0||!Int32.TryParse(match.Groups[2].Value,NumberStyles.None,CultureInfo.InvariantCulture,out index))return "";
        string fan=match.Groups[1].Value.StartsWith("ASP")?"ASP":"VANT";
        return Hash(Normal(row.Site)+"|"+Normal(row.Lan)+"|"+Normal(row.Controller)+"|"+prefix+"|"+fan+"|"+index.ToString(CultureInfo.InvariantCulture));
    }
    static bool IsFanResetCommand(EventRow row){
        string m=Plain(row.Module),d=Plain(row.Description);
        return IsAhuFan(m)&&Has(m,@"\bRESET\b")&&
            (d.StartsWith("[REMOTE COMMAND")||d.StartsWith("REMOTE COMMAND"));
    }
    static bool IsRearmableFanAlarm(Memory mem,EventRow row){
        string m=Plain(row.Module),d=Plain(row.Description);
        return IsAhuFan(m)&&!IsHeater(m)&&Important(mem,Category(row),row.Module,row.Description)&&
            (Has(d,@"\b(DIGIN\s+(ON|OFF)|DIGITAL\s+(ON|OFF))\b")||ExplicitFault(m+" "+d)||
                (IsFk(m)&&Has(m+" "+d,@"\b(HATA\w*|ERROR\w*)\b")));
    }
    static bool IsAdministrative(string d){
        return d.StartsWith("[REMOTE COMMAND")||d.StartsWith("REMOTE COMMAND")||Has(d,@"^USER HAS LOGGED (IN|OUT)\b");
    }
    static bool IsAirflowMeasurement(string m){
        // Trend abbreviates terminal airflow values as "Üfleme V", "Üfleme VA".
        // Keep actual alarm/fault/donma/timeout points even if the label mentions airflow.
        return Has(m,@"\b(UFLEME|EMIS)\s+(V|VA|VAV|DEBI\w*|HAVA DEBI\w*)\b")||Has(m,@"\bVAV\b.*\b(DEBI\w*|AIRFLOW|FLOW)\b");
    }
    static bool IsPlant(string m){
        return Has(m,@"\b(KAZAN\w*|KZ\s*[-_]\s*TM\b|CHILLER\w*|CH\s*[-_]\s*TM\b|ABS\s*[-_ ]?\s*CH\b|JET\s*SOGUTMA|SOGUTMA\s*KULE\w*|KULE\s*[-_ ]\s*\d|GEN\s*[-_ ]\s*\d|TRIJEN\w*|TRIGEN\w*|JENERATOR\w*|GENERATOR\w*|HEX\b|AKT\b|ACT\s*[-_]\s*TM\b|BJ\s*[-_]\s*TM\b|BUHAR\s*JEN\w*|KULLANIM\s*SUYU|HAM\s*SU\b|SU\s*DEPO\w*|YANGIN\s*(SU\w*|HAT\w*|BASINC\w*)|GIDIS\s*KOL{1,2}EKTOR\w*|DONUS\s*KOL{1,2}EKTOR\w*)");
    }
    static bool ExplicitFault(string t){
        return Has(t,@"\b(ARIZA\w*|ARZ\b|FAULT\w*|FAILURE\w*|TRIP\w*|ALARM\w*|ALM\b|DONMA\w*|FROST\w*|FREEZE\w*|FREEZING|ANTIFROST|FREEZESTAT|TIME\s*[- ]?\s*OUT|T\.?\s*OUT\b|ZAMAN ASIMI|YANGIN|DUMAN|FIRE|SMOKE|EMERGENCY|ACIL DURUM)\b");
    }
    static bool ExplicitFaultPoint(string t){
        return Has(t,@"\b(ARIZA\w*|ARZ\b|FAULT\w*|FAILURE\w*|TRIP\w*|ALARM\w*|ALM\b|DONMA\w*|FROST\w*|FREEZE\w*|FREEZING|ANTIFROST|FREEZESTAT|TIME\s*[- ]?\s*OUT|T\.?\s*OUT\b|ZAMAN ASIMI)\b");
    }
    static bool NormalSignal(string t){
        return Has(t,@"\b(START\s*[-/]?\s*STOP|START|STOP|CALISMA\w*|CALISIYOR|DURUYOR|DEVREDE|DURUM\w*|KOMUT\w*|FEEDBACK|FBACK|SET|KAYIT\w*|NORMAL|ARIZA YOK|ALARM YOK|FAULT FREE|NO ALARM|NO FAULT)\b");
    }
    static bool Excluded(string m,string d){
        string t=m+" "+d;
        // These nuisance signals stay out of audible/important lists, even with optional filters enabled.
        if(Has(t,@"\b(FILTRE\w*|FILTER\w*|HEPA)\b")&&(IsAhu(m)||(!IsPlant(m)&&!IsHeater(m)&&!IsExhaust(m))))return true;
        if(Has(t,@"\b(IGK|ISI GERI KAZANIM\w*|HEAT RECOVERY)\b")&&Has(t,@"\b(POMPA\w*|PUMP\w*)\b"))return true;
        return false;
    }
    public static string FocusGroup(string module,string description){
        string m=Plain(module),d=Plain(description),t=m+" "+d;
        if(Excluded(m,d)||IsAdministrative(d))return "";
        bool heater=IsHeater(m),ahu=IsAhu(m),exhaust=IsExhaust(m),plant=IsPlant(m);
        bool onOrClear=Has(d,@"\b(OCCURRED|CLEARED)\b");
        // Without a structured occurrence, require an explicit abnormal description, not merely a fault-named point.
        bool namedFault=onOrClear&&ExplicitFault(t)&&!Has(t,@"\b(ARIZA YOK|ALARM YOK|NO ALARM|NO FAULT|FAULT FREE|ARIZA RESET|ALARM RESET)\b");
        bool describedFault=ExplicitFault(d)&&!NormalSignal(d)&&!Has(d,@"\b(RESET|RESOLVED|RESTORED|ACKNOWLEDGED|CLEARED)\b");
        bool negative=Has(t,@"\b(ARIZA YOK|ALARM YOK|NO ALARM|NO FAULT|FAULT FREE|ARIZA RESET|ALARM RESET)\b");
        bool fk=IsFk(m);
        bool fkError=fk&&onOrClear&&Has(t,@"\b(HATA\w*|ERROR\w*)\b");
        bool fault=(namedFault||describedFault||fkError)&&!negative;
        if(negative)return "";
        // No generic high/low measurement notifications. A specifically named
        // fault, frost, timeout or alarm point remains a fault even if encoded as a limit.
        bool limit=Has(d,@"\b(HIGH VALUE|LOW VALUE)\b");
        if(limit&&!(onOrClear&&(ExplicitFaultPoint(m)||ExplicitFaultPoint(d)||fkError)))return "";
        if(fk&&fault)return "FK alarmı";
        if(limit)return heater?"Elektrikli ısıtıcı":ahu&&!exhaust?"Klima santrali":exhaust?"Egzoz fanı":plant?"Ana tesis":"Açık arıza/alarm";
        // Some devices identify configured digital alarms only by equipment ID.
        // Ignore normal start/stop/command/feedback states.
        bool digital=onOrClear&&!negative&&Has(d,@"\b(DIGIN\s+(ON|OFF)|DIGITAL\s+(ON|OFF))\b")&&!NormalSignal(m);
        bool bareAhu=digital&&Has(m,@"^KS\s*[-_]\s*[A-Z0-9]+(?:\s*[-_]\s*[A-Z0-9]+)*$");
        if(heater)return fault||digital?"Elektrikli ısıtıcı":"";
        if(fk&&digital&&IsAspiratorOrFan(m)&&Has(m,@"\bFK\s*$"))return "FK alarmı";
        if(IsAspiratorOrFan(m)&&!exhaust&&!plant&&(fault||(digital&&IsBareFanPoint(m))))return "Aspiratör / fan";
        if(ahu&&!exhaust)return fault||bareAhu?"Klima santrali":"";
        if(exhaust)return fault||digital?"Egzoz fanı":"";
        if(plant&&(fault||digital))return "Ana tesis";
        // A clearly named fault/alarm/freeze/timeout must not disappear just because
        // the site uses a module label without our equipment prefix.
        return fault?"Açık arıza/alarm":"";
    }
    public static bool Important(Memory mem,string cat,string module,string description){
        if(cat=="Veri boşluğu")return true;
        string m=Plain(module),d=Plain(description);
        if(Excluded(m,d))return false;
        if(FocusGroup(module,description)!="")return true;
        // Fixed requested equipment profile: broad filters no longer control alerts.
        return false;
    }
    public static string Scope(EventRow row){
        if(Kind(row)=="routine")return "Rutin kayıt";
        string m=Plain(row.Module),d=Plain(row.Description);
        if(Excluded(m,d))return "Hariç: filtre / IGK pompa";
        if(Has(d,@"\b(HIGH VALUE|LOW VALUE)\b")&&FocusGroup(row.Module,row.Description)==""){
            if(IsAirflowMeasurement(m))return "Hariç: üfleme/emiş debisi";
            if(IsFkFeedback(m))return "Hariç: FK geri besleme";
            return "Sessiz: HIGH/LOW ölçümü";
        }
        string group=FocusGroup(row.Module,row.Description);
        return group.Length>0?group:"Kapsam dışı";
    }
    public static List<Entry> Observed(Memory mem,List<EventRow> rows,Result result,bool importantOnly){
        var list=new List<Entry>();
        for(int i=0;i<rows.Count;i++){
            var row=rows[i];
            string kind=Kind(row),category=Category(row);bool important=kind!="routine"&&Important(mem,category,row.Module,row.Description);
            if(importantOnly&&!important)continue;
            string decision;
            if(!result.RowDecisions.TryGetValue(i,out decision)&&!result.Decisions.TryGetValue(row.Id,out decision))decision="Okundu";
            string scope=Scope(row);
            list.Add(new Entry{Time=row.Time,Module=row.Module,Description=row.Description,Controller=row.Controller,Priority=row.Priority,
                Category=important?category:scope,Result=important?decision:scope+" — "+decision});
        }
        return list;
    }
    // The test runs the same classification and de-duplication using isolated memory.
    public static Result TestAlarm(DateTime now){
        var m=new Memory();
        Apply(m,new List<EventRow>(),now);
        var test=new EventRow{Time=now.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture),Module="KS-TEST ASP-2 Arıza",Description="DIGIN ON OCCURRED",Priority="Test",Site="TEST",Lan="TEST",Controller="TEST"};
        return Apply(m,new List<EventRow>{test},now);
    }
    public static bool Visible(Memory mem,Entry e,bool all){
        return all||(Important(mem,e.Category,e.Module,e.Description)&&e.Result!="Devam ediyor — sessiz");
    }
    public static bool Visible(Memory mem,Incident i,bool all){
        return i.Active&&(all||Important(mem,i.Category,i.Module,i.Description));
    }
    public static string Kind(EventRow row){
        string d=Plain(row.Description);
        if(IsAdministrative(d))return "routine";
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
    // Incoming Alarms is a rolling, newest-first arrival log. New rows are prepended.
    // Confirm overlap with the previous snapshot, choosing the largest overlap.
    // This distinguishes a newly inserted, IDENTICAL minute-resolution event from an old row.
    internal static int ConfirmedNewPrefix(List<string> previous,List<string> current){
        if(previous.Count==0||current.Count==0)return 0;
        int required=Math.Min(3,Math.Min(previous.Count,current.Count));
        for(int offset=0;offset<=current.Count-required;offset++){
            int overlap=Math.Min(previous.Count,current.Count-offset);
            if(overlap<required)continue;
            bool same=true;
            for(int i=0;i<overlap;i++)if(previous[i]!=current[offset+i]){same=false;break;}
            if(same)return offset;
        }
        return 0; // no reliable overlap: do not replay already-seen content
    }
    static string PreviousDecision(Memory mem,EventRow row,string id){
        var exact=mem.Log.Where(e=>e.SourceId==id).Take(2).ToList();
        if(exact.Count==1)return "Önceden işlendi — ses yok (ilk karar: "+exact[0].Result+")";
        if(exact.Count==0){
            var legacy=mem.Log.Where(e=>String.IsNullOrEmpty(e.SourceId)&&e.Time==row.Time&&e.Module==row.Module&&e.Description==row.Description&&e.Controller==row.Controller).Take(2).ToList();
            if(legacy.Count==1)return "Önceden işlendi — ses yok (ilk karar: "+legacy[0].Result+")";
        }
        return "Önceden işlendi — ses yok";
    }
    public static Result Apply(Memory mem,List<EventRow> rows,DateTime now){
        EnsureFilters(mem);
        var result=new Result();
        var ids=rows.Select(x=>x.Id).ToList();
        int newPrefix=ConfirmedNewPrefix(mem.LastSnapshot,ids);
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
            var row=rows[i];string id=ids[i];string kind=Kind(row),cat=Category(row);
            bool seen=mem.Seen.ContainsKey(id);
            // Only the newly prepended portion can be a new arrival. In particular,
            // Trend can show two indistinguishable OCCURRED/CLEARED rows in one minute.
            // Permit these through the same one-shot fan rearm logic; no blanket replay.
            bool verifiedNewFanEvent=seen&&i<newPrefix&&
                ((kind=="routine"&&IsFanResetCommand(row))||
                 ((kind=="on"||kind=="clear")&&IsRearmableFanAlarm(mem,row)));
            if(seen&&!verifiedNewFanEvent){
                mem.Seen[id]=now.Ticks;
                result.RecordDecision(i,id,PreviousDecision(mem,row,id));
                continue;
            }
            mem.Seen[id]=now.Ticks;result.NewCount++;
            if(kind=="routine"){
                string fanKey=IsFanResetCommand(row)?FanKey(row):"";
                if(fanKey.Length>0){
                    // Remember the command, but never declare that a reset succeeded or cleared a fault.
                    // Only a NEW alarm record for this exact fan may consume it.
                    mem.FanResets[fanKey]=new FanReset{EventId=id+"-"+Guid.NewGuid().ToString("N"),SeenAt=now.Ticks};
                    result.RecordDecision(i,id,"Fan reset kaydı — yeni arıza bekleniyor; ses yok");
                }else result.RecordDecision(i,id,"Rutin — ses yok");
                continue;
            }
            var entry=new Entry{SourceId=id,Time=row.Time,Module=row.Module,Description=row.Description,Controller=row.Controller,Category=cat,Priority=row.Priority};
            if(kind=="review"){
                entry.Category="İncelenecek olay";entry.Result=result.Baseline?"Başlangıç kaydı":"İncele";
                string reviewKey="review:"+Key(row);Incident item;
                if(!mem.Incidents.TryGetValue(reviewKey,out item)){item=new Incident();mem.Incidents[reviewKey]=item;}
                item.LastSeen=now.Ticks;item.Module=row.Module;item.Controller=row.Controller;item.Description=row.Description;item.Category=entry.Category;item.Priority=row.Priority;item.LastTime=row.Time;
                if(result.Baseline){DateTime t;if(TimeOf(row.Time,out t)&&Day(t)==today)item.LastAudibleDay=today;}
                else if(Important(mem,entry.Category,entry.Module,entry.Description)&&item.LastAudibleDay!=today){item.LastAudibleDay=today;entry.Result="İnceleme uyarısı";result.Alerts.Add(entry);}
                else entry.Result=Important(mem,entry.Category,entry.Module,entry.Description)?"Bugün bildirildi — sessiz":"Kapsam dışı — sessiz";
            }else{
                string key=Key(row);Incident incident;
                if(!mem.Incidents.TryGetValue(key,out incident)){
                    incident=new Incident();mem.Incidents[key]=incident;
                }
                incident.Module=row.Module;incident.Controller=row.Controller;incident.Description=row.Description;incident.Category=cat;incident.Priority=row.Priority;incident.LastTime=row.Time;incident.LastSeen=now.Ticks;
                bool rearmableFan=IsRearmableFanAlarm(mem,row);
                if(kind=="clear"){
                    incident.Active=false;
                    if(rearmableFan)incident.FanClearedRearm=true;
                    entry.Result="Düzeldi (CLEARED)";
                }else{
                    bool wasActive=incident.Active;incident.Active=true;
                    bool afterClear=rearmableFan&&incident.FanClearedRearm;
                    bool afterReset=false;
                    if(rearmableFan&&kind=="on"){
                        string fanKey=FanKey(row);FanReset marker;
                        if(fanKey.Length>0&&mem.FanResets.TryGetValue(fanKey,out marker)&&
                            marker!=null&&!String.IsNullOrEmpty(marker.EventId)&&marker.SeenAt>=now.AddDays(-14).Ticks&&
                            marker.EventId!=incident.FanResetUsed){
                            afterReset=true;
                            incident.FanResetUsed=marker.EventId;
                        }
                    }
                    // A clear/reset is a one-shot rearm for each distinct incident, not repeated polling.
                    incident.FanClearedRearm=false;
                    if(result.Baseline){
                        DateTime t;
                        if(TimeOf(row.Time,out t)&&Day(t)==today)incident.LastAudibleDay=today;
                        entry.Result="Başlangıç — sessiz";
                    }else if(rearmableFan&&(afterClear||afterReset)&&kind=="on"){
                        incident.LastAudibleDay=today;
                        entry.Result=afterReset?"Reset sonrası yeniden alarm":"Düzeldikten sonra yeniden alarm";
                        result.Alerts.Add(entry);
                    }else if(wasActive)entry.Result="Devam ediyor — sessiz";
                    else if(!Important(mem,cat,row.Module,row.Description))entry.Result="Belirlenen kapsam dışı — sessiz";
                    else if(mem.DailyQuiet&&incident.LastAudibleDay==today)entry.Result="Bugün bildirildi — sessiz";
                    else{
                        incident.LastAudibleDay=today;entry.Result=result.Gap?"Uyarı (izleme boşluğu)":"Yeni alarm";
                        result.Alerts.Add(entry);
                    }
                }
            }
            result.RecordDecision(i,id,entry.Result);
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
        foreach(string key in mem.FanResets.Where(p=>p.Value==null||p.Value.SeenAt<cutoff).Select(p=>p.Key).ToArray())mem.FanResets.Remove(key);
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
            var fresh=new Memory();Rules.EnsureFilters(fresh);return fresh;
        }
        var m=Deserialize<Memory>(File.ReadAllText(file,Encoding.UTF8));
        if(m==null||m.Version!=1||m.Seen==null||m.Incidents==null||m.LastSnapshot==null||m.Log==null)throw new IOException("Alarm hafızası geçersiz; otomatik sıfırlanmadı.");
        Rules.EnsureFilters(m);return m;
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
