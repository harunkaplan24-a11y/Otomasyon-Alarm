using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Security.Principal;
using System.Windows.Automation;
using Accessibility;

namespace TrendAlarm {
internal static class NativeReader {
    internal delegate bool EnumProc(IntPtr h,IntPtr p);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f,IntPtr p);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h,EnumProc f,IntPtr p);
    [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsChild(IntPtr h,IntPtr child);
    [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder b,int n);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder b,int n);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);
    [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr wp,IntPtr lp,uint flags,uint timeout,out IntPtr result);
    [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr h,uint obj,ref Guid iid,[MarshalAs(UnmanagedType.Interface)] out IAccessible result);
    [DllImport("oleacc.dll")] static extern int AccessibleChildren(IAccessible parent,int start,int count,[Out,MarshalAs(UnmanagedType.LPArray,ArraySubType=UnmanagedType.Struct,SizeParamIndex=2)] object[] children,out int obtained);
    internal static string Title(IntPtr h){var b=new StringBuilder(500);GetWindowText(h,b,b.Capacity);return b.ToString();}
    static string Class(IntPtr h){var b=new StringBuilder(180);GetClassName(h,b,b.Capacity);return b.ToString();}
    static string Proc(IntPtr h){try{uint pid;GetWindowThreadProcessId(h,out pid);using(var p=Process.GetProcessById((int)pid))return p.ProcessName;}catch{return "";}}
    static bool TrendWindow(IntPtr h){return h!=IntPtr.Zero&&IsWindow(h)&&Proc(h).Equals("s2",StringComparison.OrdinalIgnoreCase);}
    static uint Pid(IntPtr h){uint p;GetWindowThreadProcessId(h,out p);return p;}
    static bool AlarmTitle(IntPtr h){return Title(h).IndexOf("Alarm and Event Processing",StringComparison.OrdinalIgnoreCase)>=0;}
    internal static uint WindowPid(IntPtr h){return TrendWindow(h)?Pid(h):0;}
    internal static bool Elevated(){
        try{using(var identity=WindowsIdentity.GetCurrent())return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);}catch{return false;}
    }
    internal static List<IntPtr> Windows(){
        // First connection must be to the real, visible alarm screen, not the generic alarm popup.
        var list=new List<IntPtr>();
        EnumWindows(delegate(IntPtr h,IntPtr p){
            if(IsWindowVisible(h)&&TrendWindow(h)&&AlarmTitle(h))list.Add(h);
            return true;
        },IntPtr.Zero);return list;
    }
    static IntPtr Query(IntPtr h,uint msg){
        IntPtr result;
        if(SendMessageTimeout(h,msg,IntPtr.Zero,IntPtr.Zero,2,1000,out result)==IntPtr.Zero){
            int error=Marshal.GetLastWin32Error();
            if(error==1460||error==0)throw new InvalidOperationException("Trend yavaş yanıt veriyor veya liste yanıt vermedi (Windows "+error+"); koruma amacıyla izleme durdurulmalı.");
            throw new InvalidOperationException("Doğrulanacak listeye Windows erişim hatası: "+error+". Okuyucu yönetici: "+(Elevated()?"evet":"hayır")+".");
        }
        return result;
    }
    static bool ParentIsIncoming(IntPtr h,IntPtr root){
        for(IntPtr x=h; x!=IntPtr.Zero&&x!=root; x=GetParent(x)){
            if(Title(x).Trim().Equals("Incoming Alarms",StringComparison.OrdinalIgnoreCase))return true;
        }
        try{
            var e=AutomationElement.FromHandle(h);
            for(int i=0;i<20&&e!=null;i++){
                if((e.Current.Name??"").Trim().Equals("Incoming Alarms",StringComparison.OrdinalIgnoreCase))return true;
                if(e.Current.NativeWindowHandle==root.ToInt64())break;
                e=TreeWalker.RawViewWalker.GetParent(e);
            }
        }catch{}
        return false;
    }
    static bool HeadersAreIncoming(IntPtr header){
        var names=new List<string>();
        try{
            var e=TreeWalker.RawViewWalker.GetFirstChild(AutomationElement.FromHandle(header));
            for(int i=0;e!=null&&i<12;i++,e=TreeWalker.RawViewWalker.GetNextSibling(e))names.Add((e.Current.Name??"").Trim());
        }catch{}
        var expected=new[]{"Time","Priority","Module label","Description","Site Name","LAN Name","OS Name"};
        if(names.SequenceEqual(expected,StringComparer.OrdinalIgnoreCase))return true;
        names.Clear();
        try{
            var a=Accessible(header);
            for(int i=1;i<=Math.Min(12,a.accChildCount);i++)names.Add((a.get_accName(i)??"").Trim());
        }catch{}
        return names.SequenceEqual(expected,StringComparer.OrdinalIgnoreCase);
    }
    static IntPtr FindList(IntPtr root,uint process){
        if(!TrendWindow(root)||Pid(root)!=process||!AlarmTitle(root)||!IsWindowVisible(root)){
            var roots=Windows().Where(x=>Pid(x)==process).ToList();
            if(roots.Count!=1)throw new InvalidOperationException("İlk bağlantı veya yeniden bağlantı için gerçek Incoming Alarms penceresi bulunamadı.");
            root=roots[0];
        }
        var candidates=new List<IntPtr>();
        EnumChildWindows(root,delegate(IntPtr h,IntPtr p){
            if(IsWindowVisible(h)&&Pid(h)==process&&Class(h)=="SysListView32")candidates.Add(h);
            return true;
        },IntPtr.Zero);
        // Only a visible list in the exact alarm window is eligible. Prefer its confirmed Incoming Alarms parent.
        var named=candidates.Where(x=>ParentIsIncoming(x,root)).ToList();
        if(named.Count>0)candidates=named;
        var valid=new List<IntPtr>();string targetError="";
        foreach(var h in candidates){
            try{
                IntPtr header=Query(h,0x101f);
                if(header==IntPtr.Zero||!IsChild(h,header)||Class(header)!="SysHeader32"||Query(header,0x1200).ToInt64()!=7)continue;
                if(named.Contains(h)||HeadersAreIncoming(header))valid.Add(h);
            }catch(Exception ex){if(named.Contains(h)||candidates.Count==1)targetError=ex.Message;}
        }
        if(valid.Count==1)return valid[0];
        if(valid.Count>1)throw new InvalidOperationException("Birden fazla Incoming Alarms listesi bulundu; güvenli seçim yapılamadı.");
        throw new InvalidOperationException(targetError.Length>0?targetError:"Görünür Incoming Alarms listesi doğrulanamadı. Trend'de Incoming Alarms sekmesini seçin.");
    }
    static bool SameControl(IntPtr h,IntPtr parent,IntPtr header,uint process){
        return process!=0&&h!=IntPtr.Zero&&parent!=IntPtr.Zero&&header!=IntPtr.Zero&&
            TrendWindow(h)&&Pid(h)==process&&Class(h)=="SysListView32"&&GetParent(h)==parent&&
            IsWindow(parent)&&Pid(parent)==process&&IsWindow(header)&&Pid(header)==process&&
            IsChild(h,header)&&Class(header)=="SysHeader32";
    }
    static IAccessible Accessible(IntPtr h){
        Guid iid=new Guid("618736E0-3C3D-11CF-810C-00AA00389B71");
        IAccessible a;int hr=AccessibleObjectFromWindow(h,0xFFFFFFFC,ref iid,out a);
        if(hr<0||a==null)throw new InvalidOperationException("MSAA erişim hatası: 0x"+hr.ToString("X8")+". BT onaylı eşdeğer yetki gerekebilir.");
        return a;
    }
    internal const int ReadBudgetSeconds=10, WorkerTimeoutSeconds=13, PollSeconds=45, RetrySeconds=90;
    internal sealed class ListChangedException : InvalidOperationException {
        internal ListChangedException(string message):base(message){}
    }
    // Only one short retry following a fast, proven in-flight list change.
    // Slow reads and Windows/access failures retain the existing protection.
    internal static bool CanRetryListChange(long elapsedMs,bool used){
        return !used&&elapsedMs>=0&&elapsedMs<2000;
    }
    static void Budget(Stopwatch watch){
        if(watch.Elapsed.TotalSeconds>=ReadBudgetSeconds)throw new InvalidOperationException("Trend yavaş yanıt veriyor; koruma amacıyla izleme durdurulmalı.");
    }
    static EventRow Row(IAccessible a,object item){
        IAccessible own=item as IAccessible;
        object child=own!=null?(object)0:item;IAccessible acc=own??a;
        if(!(child is int))throw new InvalidOperationException("Tanımsız liste öğesi.");
        int role=Convert.ToInt32(acc.get_accRole(child),CultureInfo.InvariantCulture);
        if(role!=34)return null;
        string time=acc.get_accName(child)??"",desc=acc.get_accDescription(child)??"";
        EventRow row;if(!Rules.Parse(time,desc,out row))throw new InvalidOperationException("Bir alarm satırında tarih veya sütun biçimi uyuşmadı; eksik veri işlenmedi.");
        return row;
    }
    static object[] AllChildren(IAccessible a,int count,Stopwatch watch){
        if(count==0)return new object[0];
        var values=new object[count];int found;
        int hr=AccessibleChildren(a,0,count,values,out found);Budget(watch);
        if(hr<0||found!=count)throw new InvalidOperationException("MSAA satırlarının tamamı alınamadı (HRESULT 0x"+hr.ToString("X8")+", "+found+"/"+count+").");
        return values;
    }
    // Production and self-test share this exact traversal. A single full row scan;
    // a second enumeration from zero verifies only head/tail, not all row contents.
    // The previous partial AccessibleChildren(start>0,count=1) path is not used.
    internal static List<EventRow> ReadRows(int count,int children,Func<object[]> enumerate,Func<object,EventRow> read,Func<int> childCount,Action guard,Action<string> stage){
        var result=new List<EventRow>();int first=-1,last=-1;
        if(children<count||children>count+4)throw new ListChangedException("Liste satır sayısı değişti ("+children+"/"+count+").");
        stage("MSAA tam liste");
        var values=enumerate();
        if(values.Length!=children)throw new ListChangedException("MSAA liste uzunluğu değişti.");
        for(int i=0;i<values.Length;i++){
            guard();stage("MSAA satır "+(i+1)+"/"+children);
            var row=read(values[i]);if(row==null)continue;
            if(first<0)first=i;last=i;result.Add(row);
        }
        if(result.Count!=count)throw new InvalidOperationException("Beklenen "+count+" satırın "+result.Count+" tanesi okundu; eksik veri işlenmedi.");
        stage("Liste tutarlılığı");guard();
        if(childCount()!=children)throw new ListChangedException("Okuma sırasında liste değişti.");
        if(count>0){
            // Some MSAA providers do not reliably support partial, nonzero-offset enumeration.
            // Repeat the previously working zero-offset enumeration, but fetch only two row texts.
            var fresh=enumerate();
            if(fresh.Length!=children)throw new ListChangedException("Liste doğrulama uzunluğu değişti.");
            foreach(int i in count==1?new[]{first}:new[]{first,last}){
                guard();var row=read(fresh[i]);var expected=i==first?result[0]:result[result.Count-1];
                if(row==null||row.Id!=expected.Id||row.Priority!=expected.Priority)
                    throw new ListChangedException("Okuma sırasında liste değişti; sonraki turda tekrar okunacak.");
            }
        }
        guard();return result;
    }
    static List<EventRow> Once(IntPtr h,int count,Stopwatch watch,Action<string> stage){
        stage("MSAA bağlantısı");
        var a=Accessible(h);Budget(watch);
        if(Convert.ToInt32(a.get_accRole(0),CultureInfo.InvariantCulture)!=33)throw new InvalidOperationException("Kaynak artık erişilebilir liste değil.");
        int children=a.accChildCount;Budget(watch);
        return ReadRows(count,children,()=>AllChildren(a,children,watch),item=>Row(a,item),()=>a.accChildCount,()=>Budget(watch),stage);
    }
    internal static Snapshot Read(IntPtr root,IntPtr cached,IntPtr cachedParent,IntPtr cachedHeader,uint process){
        var s=new Snapshot();var watch=Stopwatch.StartNew();
        Action<string> stage=value=>s.ReadStage=value;
        try{
            stage("Kaynak pencere");
            if(process==0)throw new InvalidOperationException("Trend kaynak süreci bulunamadı.");
            bool wasBound=cached!=IntPtr.Zero;
            bool same=SameControl(cached,cachedParent,cachedHeader,process);
            if(wasBound&&!same&&!Windows().Any(x=>Pid(x)==process))
                throw new InvalidOperationException("Önceden doğrulanan liste artık mevcut değil. Trend sayfa değişiminde listeyi kaldırmış olabilir; arka plan izleme kesildi.");
            if(root!=IntPtr.Zero&&IsWindow(root)&&IsHungAppWindow(root))throw new InvalidOperationException("Trend yavaş yanıt veriyor; koruma amacıyla izleme durdurulmalı.");
            stage(same?"Önceki liste":"İlk liste bağlantısı");
            var h=same?cached:FindList(root,process);
            Budget(watch);
            stage("Liste başlığı");
            var parent=GetParent(h);
            var header=Query(h,0x101f);
            if(!SameControl(h,parent,header,process)||(same&&header!=cachedHeader)||Query(header,0x1200).ToInt64()!=7)
                throw new InvalidOperationException("Alarm listesi kimliği artık doğrulanamıyor.");
            stage("Satır sayısı");
            int count=checked((int)Query(h,0x1004).ToInt64());
            if(count<0||count>100)throw new InvalidOperationException("Beklenmeyen Incoming Alarms satır sayısı: "+count);
            var rows=Once(h,count,watch,stage);
            stage("Son kaynak doğrulaması");
            if(!SameControl(h,parent,header,process))
                throw new InvalidOperationException("Okuma sırasında kaynak liste değişti.");
            if(Query(h,0x1004).ToInt64()!=count)
                throw new ListChangedException("Okuma sırasında satır sayısı değişti.");
            Budget(watch);
            s.Rows=rows;s.NativeCount=count;s.HiddenSource=!IsWindowVisible(h);s.ReadAt=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            s.ListHandle=h.ToInt64();s.ParentHandle=parent.ToInt64();s.HeaderHandle=header.ToInt64();s.SourcePid=process;
            stage("Tamamlandı");return s;
        }catch(Exception ex){s.Error=ex.Message;s.ListChanged=ex is ListChangedException;s.Rows.Clear();return s;}
        finally{s.ReadMilliseconds=watch.ElapsedMilliseconds;}
    }
}
}
