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
        IntPtr result;if(SendMessageTimeout(h,msg,IntPtr.Zero,IntPtr.Zero,2,1000,out result)==IntPtr.Zero)throw new InvalidOperationException("Doğrulanacak listeye Windows erişim hatası: "+Marshal.GetLastWin32Error()+". Okuyucu yönetici: "+(Elevated()?"evet":"hayır")+".");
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
    static List<EventRow> Once(IntPtr h,int count){
        var result=new List<EventRow>();
        var a=Accessible(h);
        if(Convert.ToInt32(a.get_accRole(0),CultureInfo.InvariantCulture)!=33)throw new InvalidOperationException("Kaynak artık erişilebilir liste değil.");
        int children=a.accChildCount;if(children< count||children>count+4)throw new InvalidOperationException("Liste satır sayısı değişti.");
        if(children==0&&count==0)return result;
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
    internal static Snapshot Read(IntPtr root,IntPtr cached,IntPtr cachedParent,IntPtr cachedHeader,uint process){
        var s=new Snapshot();
        try{
            if(process==0)throw new InvalidOperationException("Trend kaynak süreci bulunamadı.");
            bool wasBound=cached!=IntPtr.Zero;
            bool same=SameControl(cached,cachedParent,cachedHeader,process);
            if(wasBound&&!same&&!Windows().Any(x=>Pid(x)==process))
                throw new InvalidOperationException("Önceden doğrulanan liste artık mevcut değil. Trend sayfa değişiminde listeyi kaldırmış olabilir; arka plan izleme kesildi.");
            var h=same?cached:FindList(root,process);
            var parent=GetParent(h);
            var header=Query(h,0x101f);
            if(!SameControl(h,parent,header,process)||(same&&header!=cachedHeader)||Query(header,0x1200).ToInt64()!=7)
                throw new InvalidOperationException("Alarm listesi kimliği artık doğrulanamıyor.");
            Exception error=null;
            // Read the exact same rolling list twice, even if Trend has hidden it.
            for(int attempt=0;attempt<3;attempt++){
                try{
                    int count=checked((int)Query(h,0x1004).ToInt64());
                    if(count<0||count>100)throw new InvalidOperationException("Beklenmeyen Incoming Alarms satır sayısı: "+count);
                    var first=Once(h,count);
                    if(Query(h,0x1004).ToInt64()!=count)throw new InvalidOperationException("Okuma sırasında liste değişti.");
                    var second=Once(h,count);
                    if(Query(h,0x1004).ToInt64()!=count||!Same(first,second))throw new InvalidOperationException("Okuma sırasında yeni alarm geldi; tekrar okunmalı.");
                    if(!SameControl(h,parent,header,process))throw new InvalidOperationException("Kaynak liste değişti.");
                    s.Rows=second;s.NativeCount=count;s.HiddenSource=!IsWindowVisible(h);s.ReadAt=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    s.ListHandle=h.ToInt64();s.ParentHandle=parent.ToInt64();s.HeaderHandle=header.ToInt64();s.SourcePid=process;
                    return s;
                }catch(Exception ex){error=ex;Thread.Sleep(150);}
            }
            throw error??new InvalidOperationException("Liste okunamadı.");
        }catch(Exception ex){s.Error=ex.Message;s.Rows.Clear();return s;}
    }
}
}
