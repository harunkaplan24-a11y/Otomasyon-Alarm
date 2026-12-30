using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml;

namespace AlarmMonitor {
internal sealed class TourRow {
    public string Time=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),PageName,Equipment,Status,Value,Note;
    public string[] Cells(){return new[]{Time,PageName,Equipment,Status,Value,Note};}
}
internal sealed class TourReport {
    public const string Alarm="Alarm", Info="Normal", Error="Kontrol gerekli", Ok="Kontrol edildi";
    public static readonly string[] Columns={"Okuma zamanı","Sayfa","Ekipman / mahal","Sonuç","Okunan değer","Açıklama"};
    public List<TourRow> Rows=new List<TourRow>();
    public DateTime Start=DateTime.Now, End;
    public int Total, Read, NewAlarms;
    public string Signal="",Failure="";
    public int Count(string kind){return Rows.Count(x=>x.Status==kind);}
    public string Summary(){
        return (Failure!=""||Count(Error)>0?"EKSİK TUR":"Tur tamamlandı")+"   •   "+Read+"/"+Total+" sayfa   •   "+
            Count(Alarm)+" alarm ("+NewAlarms+" yeni)   •   "+Count(Info)+" Normal   •   "+Count(Error)+" kontrol gerekli";
    }
    public void Issue(string page,string detail){
        Rows.Add(new TourRow{PageName=page,Equipment="Sayfa",Status=Error,Note=detail});
    }
    public void Collect(Page page,bool includeNormal,PageResult first,PageResult second,Memory memory){
        Read++;
        if(page.Rules.Count==0)Rows.Add(new TourRow{PageName=page.Name,Equipment="Menü",Status=Ok,Note="Geçiş sayfası"});
        foreach(var rule in page.Rules){
            Reading a,b;
            var row=new TourRow{PageName=page.Name,Equipment=rule.Name,Status=Error,Note="İki okuma uyuşmadı veya alan okunamadı"};
            Rows.Add(row);
            if(!first.Readings.TryGetValue(rule.Id,out a)||!second.Readings.TryGetValue(rule.Id,out b)||
                a.State<0||b.State<0||a.State!=b.State||a.Key!=b.Key||
                (rule.Kind=="fault"&&Logic.Normalize(a.Text)!=Logic.Normalize(b.Text)))continue;
            row.Value=b.Text;
            if(b.Confirmations>2){row.Note="Tanımsız durum, elle doğrulayın";continue;}
            SavedAlarm state;
            if(!memory.Alarms.TryGetValue(rule.Id,out state))memory.Alarms[rule.Id]=state=new SavedAlarm();
            var evt=Logic.Transition(state,rule,b,DateTime.Now);
            if(b.State==0){
                row.Status=includeNormal&&rule.Kind=="fault"&&String.IsNullOrWhiteSpace(rule.ExpectedCode)&&Logic.Normalize(b.Text)=="NORMAL"?Info:Ok;
                row.Note=row.Status==Info?"Seçilen Normal kaydı • bilgi":b.Label;
            }else{
                row.Status=Alarm;
                bool fresh=evt!=null&&state.Pending&&(evt.StartsWith("Yeni alarm:")||evt.StartsWith("Farklı yeni durum:"));
                row.Note=b.Label+" • "+(fresh?"Yeni":evt??"Devam ediyor");
                if(fresh){
                    NewAlarms++;
                    if(rule.Kind=="heater")Signal="heater";
                    else if(Signal=="")Signal=rule.Kind=="tank"?"tank":"fault";
                }
                state.Pending=false;
            }
        }
    }
    public IEnumerable<TourRow> Findings(){return Rows.Where(x=>x.Status!=Ok).OrderBy(x=>x.Status==Alarm?0:x.Status==Error?1:2);}
    public void Save(string path){
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var f=File.Create(temp))using(var zip=new ZipArchive(f,ZipArchiveMode.Create)){
                const string rel="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
                const string pkg="http://schemas.openxmlformats.org/package/2006/relationships";
                const string sheet="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
                Part(zip,"[Content_Types].xml","<Types xmlns='http://schemas.openxmlformats.org/package/2006/content-types'><Default Extension='rels' ContentType='application/vnd.openxmlformats-package.relationships+xml'/><Default Extension='xml' ContentType='application/xml'/><Override PartName='/xl/workbook.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml'/><Override PartName='/xl/worksheets/sheet1.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml'/><Override PartName='/xl/worksheets/sheet2.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml'/></Types>");
                Part(zip,"_rels/.rels","<Relationships xmlns='"+pkg+"'><Relationship Id='rId1' Type='"+rel+"/officeDocument' Target='xl/workbook.xml'/></Relationships>");
                Part(zip,"xl/workbook.xml","<workbook xmlns='"+sheet+"' xmlns:r='"+rel+"'><sheets><sheet name='Tur raporu' sheetId='1' r:id='rId1'/><sheet name='Tüm kontroller' sheetId='2' r:id='rId2'/></sheets></workbook>");
                Part(zip,"xl/_rels/workbook.xml.rels","<Relationships xmlns='"+pkg+"'><Relationship Id='rId1' Type='"+rel+"/worksheet' Target='worksheets/sheet1.xml'/><Relationship Id='rId2' Type='"+rel+"/worksheet' Target='worksheets/sheet2.xml'/></Relationships>");
                Sheet(zip,1,Findings(),sheet);Sheet(zip,2,Rows,sheet);
            }
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    static void Part(ZipArchive z,string name,string s){using(var writer=new StreamWriter(z.CreateEntry(name).Open(),new UTF8Encoding(false)))writer.Write(s);}
    void Sheet(ZipArchive z,int n,IEnumerable<TourRow> source,string ns){
        using(var stream=z.CreateEntry("xl/worksheets/sheet"+n+".xml").Open())
        using(var x=XmlWriter.Create(stream,new XmlWriterSettings{Encoding=new UTF8Encoding(false)})){
            x.WriteStartElement("worksheet",ns);
            x.WriteRaw("<sheetViews><sheetView workbookViewId='0'><pane ySplit='3' topLeftCell='A4' activePane='bottomLeft' state='frozen'/></sheetView></sheetViews><cols>");
            int i=0;foreach(int w in new[]{24,28,40,24,60,68}){i++;x.WriteRaw("<col min='"+i+"' max='"+i+"' width='"+w+"' customWidth='1'/>");}
            x.WriteRaw("</cols>");x.WriteStartElement("sheetData",ns);
            int line=0;
            Action<string[]> append=values=>{
                line++;x.WriteStartElement("row",ns);x.WriteAttributeString("r",line.ToString());
                for(int c=0;c<values.Length;c++){
                    x.WriteStartElement("c",ns);x.WriteAttributeString("r",((char)('A'+c)).ToString()+line);
                    x.WriteAttributeString("t","inlineStr");x.WriteStartElement("is",ns);
                    x.WriteElementString("t",ns,new string((values[c]??"").Where(ch=>XmlConvert.IsXmlChar(ch)).Take(32767).ToArray()));
                    x.WriteEndElement();x.WriteEndElement();
                }x.WriteEndElement();
            };
            append(new[]{"TMS • Explorer turu",Summary()});
            append(new[]{"Başlangıç",Start.ToString("yyyy-MM-dd HH:mm:ss"),"Bitiş",End.ToString("yyyy-MM-dd HH:mm:ss"),Failure});
            append(Columns);foreach(var r in source)append(r.Cells());
            x.WriteEndElement();x.WriteRaw("<autoFilter ref='A3:F"+line+"'/><mergeCells count='1'><mergeCell ref='B1:F1'/></mergeCells>");
            x.WriteEndElement();
        }
    }
}
}
