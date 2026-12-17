using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

// Date-only study plans use the laptop's local calendar. They never schedule alarms.
internal sealed class StudyPlanner {
    sealed class Exam {
        public long Day {get;set;}
        public Dictionary<string,string> Topics {get;set;}
        public Exam(){Topics=new Dictionary<string,string>();}
    }
    sealed class Profile {
        public Dictionary<string,Exam> Exams {get;set;}
        public int Daily {get;set;}
        public long Today {get;set;}
        public int Available {get;set;}
        public Profile(){Exams=new Dictionary<string,Exam>();}
    }
    sealed class Block {
        internal string Task;
        internal double Weight;
        internal int Minutes;
    }
    readonly string path;
    readonly QuizHistory reviews;
    readonly Func<DateTime> clock;
    const string Help="Tell me your exam date and study time. For example, my NIMCET exam is on 15 June 2027. Then say, I can study two hours daily. To prioritize a topic, say mark algebra as weak for NIMCET.";
    const string Course=@"(nimcet|bca)";
    const string Topic=@"([\p{L}\d][\p{L}\d +#'.-]{0,64}?)";
    internal StudyPlanner(string file,QuizHistory history,Func<DateTime> now=null){
        path=file;reviews=history;clock=now??(()=>DateTime.Now);
    }
    internal static Command Parse(string input) {
        var coach=StudyCoach.Parse(input);
        if(coach!=null)return coach;
        string s=Regex.Replace(input.ToLowerInvariant().TrimEnd('.','?','!'),@"[, ]+please$","");
        if(s.Length>240)return null;
        s=Regex.Replace(s,@"\bb[. ]*c[. ]*a\b\.?","bca");
        s=Regex.Replace(s,@"\bn[. ]*i[. ]*[mn][. ]*c[. ]*e[. ]*t\b\.?","nimcet");
        if(Regex.IsMatch(s,@"^(?:(?:make|create|show|read|give|update|generate|what is|what's)(?: me)? )?(?:a |my |the )?(?:daily |today's |tomorrow's )?study plan(?: for (?:today|tomorrow))?$|^what should i study(?: today| tomorrow)?$|^plan my study (?:day|session)(?: for (?:today|tomorrow))?$"))
            return new Command("plan_show",s.Contains("tomorrow")?"tomorrow":"today");
        if(Regex.IsMatch(s,@"^(?:show|list|read|check) (?:my )?(?:exam dates|study topics|study settings)$"))return new Command("plan_list","");
        if(s=="study plan help"||s=="help me plan my studies")return new Command("plan_help","");
        if(Regex.IsMatch(s,@"^(?:clear|reset|forget) (?:my )?study plan$"))return new Command("plan_clear","");
        if(s=="confirm clear study plan")return new Command("plan_expired","");
        var m=Regex.Match(s,@"^(?:set |change |update )?(?:my |the )?"+Course+@" exam(?: date)? (?:is |to |for )?(?:on )?(.+)$");
        if(m.Success)return new Command("plan_exam",m.Groups[1].Value+"\n"+m.Groups[2].Value);
        m=Regex.Match(s,@"^(?:i can study (?:for )?|i have (?:only )?|set (?:my )?(?:daily )?study time (?:to |for )?)(.+?)(?: to study)? (today|daily|every day|a day|per day)$");
        if(m.Success && (!s.StartsWith("i have ")||s.Contains(" to study ")))
            return new Command(m.Groups[2].Value=="today"?"plan_today":"plan_daily",m.Groups[1].Value);
        m=Regex.Match(s,@"^(?:set |change )(?:my )?(?:daily study time|study time per day) (?:to |for )?(.+)$");
        if(m.Success)return new Command("plan_daily",m.Groups[1].Value);
        m=Regex.Match(s,@"^(?:mark |set )"+Topic+@" (?:as )?(weak|done|complete|completed|pending|strong) (?:for|in) "+Course+"$");
        if(m.Success)return TopicCommand(m.Groups[3].Value,m.Groups[1].Value,m.Groups[2].Value);
        m=Regex.Match(s,@"^(i am weak in|i'm weak in|i completed|i finished|i have completed|add|remove) "+Topic+@" (?:to|for|in|from) (?:my )?"+Course+@"(?: study plan| topics)?$");
        if(m.Success){
            string verb=m.Groups[1].Value;
            return TopicCommand(m.Groups[3].Value,m.Groups[2].Value,verb=="remove"?"remove":verb=="add"?"add":verb.Contains("weak")?"weak":"done");
        }
        if(Regex.IsMatch(s,@"^(?:i can study |set my daily study time |(?:mark|add|remove) .+ (?:for|to|from) (?:bca|nimcet) study plan)"))return new Command("plan_help","");
        return null;
    }
    static Command TopicCommand(string course,string topic,string status) {
        if(status=="completed"||status=="complete")status="done";
        if(status=="strong")status="pending";
        return new Command("plan_topic",course+"\n"+topic.Trim()+"\n"+status);
    }
    static bool Date(string raw,DateTime today,out DateTime date) {
        date=today;
        string s=Regex.Replace(raw.Replace(",",""),@"(?<=\d)(st|nd|rd|th)\b","").Replace(" of "," ");
        if(s=="tomorrow"||s=="day after tomorrow"){date=today.AddDays(s=="tomorrow"?1:2);return true;}
        if(s=="today")return true;
        string[] formats={"d MMMM yyyy","MMMM d yyyy","d MMM yyyy","MMM d yyyy","yyyy-MM-dd","d/M/yyyy"};
        bool year=Regex.IsMatch(s,@"\b\d{4}\b");
        if(!year)s+=" "+today.Year;
        if(!DateTime.TryParseExact(s,formats,CultureInfo.InvariantCulture,DateTimeStyles.AllowWhiteSpaces,out date))return false;
        if(!year && date<today) return DateTime.TryParseExact(s.Substring(0,s.Length-4)+(today.Year+1),formats,CultureInfo.InvariantCulture,DateTimeStyles.AllowWhiteSpaces,out date);
        return date>=today;
    }
    Profile Load(){
        if(!File.Exists(path))return new Profile();
        var bytes=ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser);
        var profile=new JavaScriptSerializer().Deserialize<Profile>(Encoding.UTF8.GetString(bytes));
        if(profile==null||profile.Exams==null||profile.Exams.Values.Any(e=>e==null||e.Topics==null))throw new InvalidDataException();
        return profile;
    }
    internal Dictionary<string,string> RevisionTopics(string course){
        Exam exam;
        if(path==null||!Load().Exams.TryGetValue(course,out exam))return new Dictionary<string,string>();
        return exam.Topics;
    }
    void Save(Profile profile){
        var json=new JavaScriptSerializer().Serialize(profile);
        var bytes=ProtectedData.Protect(Encoding.UTF8.GetBytes(json),null,DataProtectionScope.CurrentUser);
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        try{
            File.WriteAllBytes(temp,bytes);
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    static string Day(long ticks){return new DateTime(ticks).ToString("d MMMM yyyy",CultureInfo.InvariantCulture);}
    static string Duration(int minutes){return minutes+(minutes==1?" minute":" minutes");}
    internal string Run(Command c,int studied=0){
        if(c.Kind=="plan_help")return Help;
        if(path==null)return "Study planning is disabled in this test session.";
        if(c.Kind=="plan_clear"){
            c.Saved=new TaskContext.Item("plan_clear");
            return "To remove your study dates, time and topics, wake me and say confirm clear study plan within thirty seconds.";
        }
        if(c.Kind=="plan_expired")return "Nothing changed. Say clear my study plan first.";
        if(c.Kind=="plan_confirmed"){
            try{File.Delete(path);return "Study plan cleared. Quiz history is unchanged.";}
            catch(Exception){return "I couldn't clear your study plan.";}
        }
        try{
            var p=Load();var today=clock().Date;
            if(c.Kind=="plan_show")return Plan(p,today,c.Value=="tomorrow",studied);
            if(c.Kind=="plan_list"){
                string status=p.Daily>0?Duration(p.Daily)+" daily. ":"No daily study time set. ";
                if(p.Today==today.Ticks)status+=Duration(p.Available)+" today. ";
                return status+(p.Exams.Count==0?"No exams yet.":string.Join(" ",p.Exams.Select(pair=>
                    pair.Key+", "+(pair.Value.Day==0?"date needed":Day(pair.Value.Day))+". "+
                    string.Join(" ",pair.Value.Topics.Select(t=>t.Key+", "+t.Value+".")))));
            }
            if(c.Kind=="plan_today"||c.Kind=="plan_daily"){
                int seconds;
                if(!QuantityFacts.TryTimerSeconds(c.Value,out seconds)||seconds<60||seconds%60!=0||seconds>24*3600)
                    return "Please give a study time in whole minutes or hours. For example, I can study ninety minutes daily.";
                if(c.Kind=="plan_today"){p.Available=seconds/60;p.Today=today.Ticks;}else p.Daily=seconds/60;
                Save(p);
                return "I saved "+Duration(seconds/60)+(c.Kind=="plan_today"?" for today only.":" per day.");
            }
            string[] parts=c.Value.Split('\n');
            string name=parts[0].ToUpperInvariant();
            Exam exam;
            if(!p.Exams.TryGetValue(name,out exam))p.Exams[name]=exam=new Exam();
            if(c.Kind=="plan_exam"){
                DateTime date;
                if(!Date(parts[1],today,out date))return "I couldn't save that date. Say a valid upcoming date with the day, month and year.";
                exam.Day=date.Ticks;Save(p);
                return name+" exam saved for "+Day(exam.Day)+".";
            }
            if(c.Kind!="plan_topic")return Help;
            string topic=parts[1],statusName=parts[2];
            if(statusName=="remove"){
                if(!exam.Topics.Remove(topic))return "I couldn't find that study topic.";
            }else{
                if(statusName=="add" && exam.Topics.ContainsKey(topic))return topic+" is already in your "+name+" plan.";
                if(!exam.Topics.ContainsKey(topic)&&exam.Topics.Count>=20)return "You have twenty topics for this exam. Remove a topic first.";
                exam.Topics[topic]=statusName=="add"?"pending":statusName;
            }
            Save(p);
            return statusName=="remove"?"Removed "+topic+" from "+name+".":name+", "+topic+" is "+exam.Topics[topic]+".";
        }catch(Exception){return "I couldn't access your saved study plan. I haven't reset it.";}
    }
    string Plan(Profile p,DateTime today,bool tomorrow,int studied){
        DateTime date=tomorrow?today.AddDays(1):today;
        int minutes=p.Today==date.Ticks?p.Available:p.Daily;
        var active=p.Exams.Where(e=>e.Value.Day>=date.Ticks).OrderBy(e=>e.Value.Day).ToList();
        if(active.Count==0)return "I need an upcoming exam date. "+Help;
        if(minutes==0)return "How much study time do you have? Say I can study ninety minutes daily, or I can study thirty minutes today.";
        if(!tomorrow && studied>0){
            minutes-=studied;
            if(minutes<=0)return "You've reached today's study goal with "+Duration(studied)+" of tracked focus.";
        }
        var blocks=new List<Block>();
        foreach(var pair in active){
            var e=pair.Value;
            int days=(new DateTime(e.Day)-date).Days;
            double urgency=1+21.0/(days+3);
            var remaining=e.Topics.Where(t=>t.Value!="done").ToList();
            if(remaining.Count==0){
                blocks.Add(new Block{Task=pair.Key+(e.Topics.Count==0?" practice questions":" mixed revision"),Weight=urgency});
                continue;
            }
            int dayNumber=(int)(date.Ticks/TimeSpan.TicksPerDay);
            var weak=remaining.Where(t=>t.Value=="weak").ToList();
            var normal=remaining.Where(t=>t.Value!="weak").ToList();
            int count=minutes>=90?Math.Min(2,remaining.Count):1;
            var ordered=new List<KeyValuePair<string,string>>();
            if(weak.Count==0 || normal.Count==0){
                for(int i=0;i<count;i++)ordered.Add(remaining[(dayNumber+i)%remaining.Count]);
            }else{
                // When only one topic fits, give weak topics two days out of three.
                if(count==2 || dayNumber%3!=2)ordered.Add(weak[(count==2?dayNumber:dayNumber-dayNumber/3)%weak.Count]);
                if(count==2 || dayNumber%3==2)ordered.Add(normal[(count==2?dayNumber:dayNumber/3)%normal.Count]);
            }
            foreach(var t in ordered)
                blocks.Add(new Block{Task=pair.Key+", "+(t.Value=="weak"?"focus on ":"practice ")+t.Key,Weight=urgency*(t.Value=="weak"?1.6:1)/count});
        }
        int due=reviews==null?0:reviews.DueCount;
        int review=due>0 && minutes>=15?Math.Min(Math.Min(15,minutes/5),due*3):0;
        int available=minutes-review;
        // Reserve a block for each upcoming exam before adding extra topics.
        if(available<active.Count*10)blocks=blocks.OrderByDescending(b=>b.Weight).Take(1).ToList();
        double total=blocks.Sum(b=>b.Weight);
        foreach(var block in blocks)block.Minutes=(int)Math.Floor(available*block.Weight/total);
        var ranked=blocks.OrderByDescending(b=>b.Weight).ToList();
        int extra=available-blocks.Sum(b=>b.Minutes);
        for(int i=0;i<extra;i++)ranked[i%ranked.Count].Minutes++;
        if(review>0)ranked.Add(new Block{Task="reviewing missed PDF quiz questions",Minutes=review});
        string message=(tomorrow?"Tomorrow":studied>0?"Remaining today":"Today")+", "+Duration(minutes)+". "+
            string.Join(" ",ranked.Select(b=>Duration(b.Minutes)+" for "+b.Task+"."));
        if(p.Exams.Any(e=>e.Value.Day==0))message+=" Add a date for "+string.Join(" and ",p.Exams.Where(e=>e.Value.Day==0).Select(e=>e.Key))+" to include it.";
        return message;
    }
}
