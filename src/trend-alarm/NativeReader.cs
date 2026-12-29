using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;
using Accessibility;

namespace TrendAlarm {
internal static class NativeReader {
    internal delegate bool EnumProc(IntPtr h,IntPtr p);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f,IntPtr p);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h,EnumProc f,IntPtr p);
    [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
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
    internal static List<IntPtr> Windows(){
        // One entry per visible Trend process, even if its active page has a different title.
        var list=new Dictionary<uint,IntPtr>();
        EnumWindows(delegate(IntPtr h,IntPtr p){
            if(!IsWindowVisible(h)||!TrendWindow(h)||String.IsNullOrWhiteSpace(Title(h)))return true;
            uint id=Pid(h);if(id==0)return true;
            IntPtr prior;if(!list.TryGetValue(id,out prior)||AlarmTitle(h)&&!AlarmTitle(prior))list[id]=h;
            return list.Count<12;
        },IntPtr.Zero);return list.Values.ToList();
    }
    static IntPtr Query(IntPtr h,uint msg){
        IntPtr result;if(SendMessageTimeout(h,msg,IntPtr.Zero,IntPtr.Zero,2,1000,out result)==IntPtr.Zero)throw new InvalidOperationException("Windows liste okuma hatası: "+Marshal.GetLastWin32Error()+". Yetkiyi ve Trend penceresini kontrol edin.");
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
    static IntPtr FindList(IntPtr root){
        if(!TrendWindow(root))throw new InvalidOperationException("Trend 963 (s2) penceresi açık değil.");
        uint process=Pid(root);
        var roots=new List<IntPtr>();
        EnumWindows(delegate(IntPtr h,IntPtr p){if(Pid(h)==process)roots.Add(h);return roots.Count<80;},IntPtr.Zero);
        // The already licensed Incoming Alarms control may be hidden when a different Trend page is selected.
        // Read only the existing matching control; do not open, force, modify or activate any Trend page.
        var candidates=new Dictionary<IntPtr,IntPtr>();
        foreach(var top in roots){
            EnumChildWindows(top,delegate(IntPtr h,IntPtr p){
                if(Pid(h)==process&&Class(h)=="SysListView32"&&!candidates.ContainsKey(h))candidates.Add(h,top);
                return candidates.Count<80;
            },IntPtr.Zero);
            if(candidates.Count>=80)break;
        }
        var ok=new List<IntPtr>();string lastError="";
        foreach(var pair in candidates){
            IntPtr h=pair.Key;
            try{
                IntPtr header=Query(h,0x101f);
                if(header==IntPtr.Zero||!IsChild(h,header)||Class(header)!="SysHeader32"||Query(header,0x1200).ToInt64()!=7)continue;
                if(ParentIsIncoming(h,pair.Value)||HeadersAreIncoming(header))ok.Add(h);
            }catch(Exception ex){lastError=ex.Message;}
        }
        if(ok.Count==1)return ok[0];
        // Multiple matching controls: only use the unique visible one; never guess among hidden controls.
        var visible=ok.Where(IsWindowVisible).ToList();if(visible.Count==1)return visible[0];
        throw new InvalidOperationException(lastError.Length>0?lastError:"Incoming Alarms bileşeni bulunamadı veya birden fazla aday var. Gizli liste Trend tarafından sunulmuyor olabilir.");
    }
    static IAccessible Accessible(IntPtr h){
        Guid iid=new Guid("618736E0-3C3D-11CF-810C-00AA00389B71");
        IAccessible a;int hr=AccessibleObjectFromWindow(h,0xFFFFFFFC,ref iid,out a);
        if(hr<0||a==null)throw new InvalidOperationException("MSAA erişim hatası: 0x"+hr.ToString("X8")+". BT onaylı eşdeğer yetki gerekebilir.");
        return a;
    }
    static List<EventRow> Once(IntPtr h,int count){
        var result=new List<EventRow>();if(count==0)return result;
        var a=Accessible(h);
        int children=a.accChildCount;if(children< count||children>count+4)throw new InvalidOperationException("Liste satır sayısı değişti.");
        var values=new object[children];int found;
        int hr=AccessibleChildren(a,0,children,values,out found);
        if(hr<0||found!=children)throw new InvalidOperationException("MSAA satırlarının tamamı alınamadı.");
        for(int i=0;i<found;i++){
            IAccessible own=values[i] as IAccessible;object child=own!=null?(object)0:values[i];IAccessible acc=own??a;
            if(!(child is int))throw new InvalidOperationException("Tanımsız liste öğesi.");
            int role=Convert.ToInt32(acc.get_accRole(child),CultureInfo.InvariantCulture);
            if(role!=34){continue;} // Only ROLE_SYSTEM_LISTITEM, not header/scrollbars.
            string time=acc.get_accName(child)??"",desc=acc.get_accDescription(child)??"";
            EventRow row;if(!Rules.Parse(time,desc,out row))throw new InvalidOperationException("Bir alarm satırında tarih veya sütun biçimi uyuşmadı; eksik veri işlenmedi.");
            result.Add(row);
        }
        if(result.Count!=count)throw new InvalidOperationException("Beklenen "+count+" satırın "+result.Count+" tanesi okundu; eksik veri işlenmedi.");
        return result;
    }
    static bool Same(List<EventRow> a,List<EventRow> b){
        if(a.Count!=b.Count)return false;
        for(int i=0;i<a.Count;i++)if(a[i].Id!=b[i].Id||a[i].Priority!=b[i].Priority)return false;
        return true;
    }
    internal static Snapshot Read(IntPtr root){
        var s=new Snapshot();
        try{
            var h=FindList(root);
            Exception error=null;
            // Read the same rolling list twice. Never process partial or shifted rows.
            for(int attempt=0;attempt<3;attempt++){
                try{
                    int count=checked((int)Query(h,0x1004).ToInt64());
                    if(count<0||count>100)throw new InvalidOperationException("Beklenmeyen Incoming Alarms satır sayısı: "+count);
                    var first=Once(h,count);
                    if(Query(h,0x1004).ToInt64()!=count)throw new InvalidOperationException("Okuma sırasında liste değişti.");
                    var second=Once(h,count);
                    if(Query(h,0x1004).ToInt64()!=count||!Same(first,second))throw new InvalidOperationException("Okuma sırasında yeni alarm geldi; tekrar okunmalı.");
                    if(!IsWindow(h)||!TrendWindow(root)||Pid(h)!=Pid(root))throw new InvalidOperationException("Kaynak pencere değişti.");
                    s.Rows=second;s.NativeCount=count;s.HiddenSource=!IsWindowVisible(h);s.ReadAt=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");return s;
                }catch(Exception ex){error=ex;Thread.Sleep(150);}
            }
            throw error??new InvalidOperationException("Liste okunamadı.");
        }catch(Exception ex){s.Error=ex.Message;s.Rows.Clear();return s;}
    }
}
}
