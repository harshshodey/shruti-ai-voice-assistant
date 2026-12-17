using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

internal sealed class ExamHistory {
    internal sealed class Result {
        public string Id,Topic,Subject;
        public int Status; // 1 correct, -1 incorrect, 0 blank
    }
    internal sealed class Attempt {
        public long End;
        public string Course;
        public decimal Score;
        public int Seconds;
        public bool Drill;
        public Result[] Items;
        internal int Max {get{return Course=="BCA"?10:Course=="NIMCET full"?1000:100;}}
    }
    readonly string path;
    readonly Func<DateTimeOffset> now;
    List<Attempt> log=new List<Attempt>();
    // 200 full papers can exceed the framework's default two million characters.
    readonly JavaScriptSerializer serializer=new JavaScriptSerializer{MaxJsonLength=12582912};
    bool blocked;
    const string Error="I couldn't read your exam history. The original file is unchanged.";
    const string Empty="No saved mocks yet. Say start a BCA mock exam or start a NIMCET mock exam.";
    internal ExamHistory(string file=null,Func<DateTimeOffset> clock=null){
        path=file;now=clock??(()=>DateTimeOffset.UtcNow);
        if(!File.Exists(path))return;
        try{
            var bytes=ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser);
            var saved=serializer.Deserialize<List<Attempt>>(Encoding.UTF8.GetString(bytes));
            if(saved==null||saved.Any(x=>x==null||x.End<=0||x.End>DateTime.MaxValue.Ticks||
                (x.Course!="BCA"&&x.Course!="NIMCET"&&x.Course!="NIMCET full")||x.Items==null||x.Items.Length==0||
                x.Items.Any(i=>i==null||i.Id==null||i.Subject==null||i.Topic==null)))throw new InvalidDataException();
            log=saved;
        }catch(Exception){blocked=true;}
    }
    internal string Save(Attempt entry){
        if(blocked)return " "+Error+" This result wasn't saved.";
        entry.End=now().UtcTicks;
        var updated=new[]{entry}.Concat(log).Take(200).ToList();
        if(path!=null){
            string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(path));
            var bytes=Encoding.UTF8.GetBytes(serializer.Serialize(updated));
                File.WriteAllBytes(tmp,ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser));
                if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
            }catch(Exception){return " I couldn't save this result. Previous scores are unchanged.";}
            finally{try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}}
        }
        log=updated;
        return "";
    }
    IEnumerable<Attempt> Mocks {get{return log.Where(x=>!x.Drill);}}
    internal IEnumerable<Result> Pending(){
        return log.SelectMany(x=>x.Items).GroupBy(i=>i.Id)
            .Where(g=>g.First().Status!=1)
            .OrderByDescending(g=>g.Count(i=>i.Status==-1)).Select(g=>g.First());
    }
    internal string Advice(){
        var names=Pending().Take(3).Select(i=>i.Topic).ToArray();
        return names.Length==0?"":"Start with "+string.Join(", then ",names)+". Say test me on my mistakes.";
    }
    static string Percent(decimal x){return Math.Round(x,1).ToString("0.#")+"%";}
    static string Accuracy(IEnumerable<Result> items){
        int count=items.Count(i=>i.Status!=0);
        return count==0?"no attempts":Percent(100m*items.Count(i=>i.Status==1)/count)+" accuracy";
    }
    static string Summary(Attempt x){
        return x.Course+" "+x.Score.ToString("0.#")+" out of "+x.Max+", "+Accuracy(x.Items)+", "+
            x.Seconds/60+" min "+x.Seconds%60+" sec.";
    }
    static string Weak(IEnumerable<Attempt> attempts){
        var groups=attempts.SelectMany(x=>x.Items).GroupBy(i=>i.Subject)
            .Where(g=>g.Any(i=>i.Status==-1)).OrderByDescending(g=>g.Count(i=>i.Status==-1)/(double)g.Count(i=>i.Status!=0))
            .ThenByDescending(g=>g.Count(i=>i.Status==-1));
        var first=groups.FirstOrDefault();
        return first==null?"No wrong answers recorded.":"Lowest accuracy among attempted subjects is "+first.Key+
            " with "+first.Count(i=>i.Status==-1)+" wrong out of "+first.Count(i=>i.Status!=0)+" attempted.";
    }
    static string Readiness(IEnumerable<Attempt> attempts){
        return string.Join(" ",attempts.GroupBy(x=>x.Course).Select(g=>{
            var recent=g.Take(5).ToArray();
            if(recent.Length<3)return g.Key+" needs "+(3-recent.Length)+" more mocks for an estimate.";
            decimal avg=recent.Average(x=>100*x.Score/x.Max);
            return g.Key+" averaged "+Percent(avg)+" over "+recent.Length+" mocks. "+
                (avg>=80?"Strong practice scores.":avg>=60?"Keep practising.":"Review the basics first.");
        }))+" Practice only, not an admission prediction.";
    }
    internal string Describe(string mode){
        if(blocked)return Error;
        if(!Mocks.Any())return Empty;
        var recent=Mocks.Take(5).ToArray();
        if(mode=="weekly"){
            long start=now().AddDays(-7).UtcTicks;
            var week=Mocks.Where(x=>x.End>=start).ToArray();
            if(week.Length==0)return "No mock exams in the last seven days.";
            return "Last seven days. "+week.Length+" mocks, "+week.Sum(x=>x.Seconds)/60+" minutes, "+
                Accuracy(week.SelectMany(x=>x.Items))+". "+Weak(week)+" "+Advice();
        }
        if(mode=="weak")return Weak(Mocks)+" "+Advice();
        if(mode=="ready")return Readiness(Mocks);
        if(mode=="compare"){
            return "Newest first. "+string.Join(" ",recent.Select(Summary))+" "+
                string.Join(" ",recent.GroupBy(x=>x.Course).Where(g=>g.Count()>1).Select(g=>{
                    decimal delta=g.First().Score-g.Last().Score;
                    return g.Key+(delta==0?" unchanged.":(delta>0?" up ":" down ")+Math.Abs(delta)+" marks.");
                }));
        }
        if(mode=="retry")return Pending().Any()?"Those questions are no longer available.":"No missed questions left to retry.";
        return "Latest mock. "+Summary(recent[0])+" "+Weak(Mocks)+" "+Advice();
    }
    internal string[] Rows(){
        if(!Mocks.Any())return new[]{"Getting started",Describe("progress")};
        return new[]{"Last seven days",Describe("weekly"),"Recent trend",Describe("compare"),
            "Practice readiness",Describe("ready"),"Revision",Describe("weak"),"Mock history",
            string.Join("\n",Mocks.Select(x=>new DateTime(x.End,DateTimeKind.Utc).ToLocalTime().ToString("dd MMM yyyy HH:mm")+"   "+Summary(x)))};
    }
}
