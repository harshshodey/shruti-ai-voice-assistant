using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Web.Script.Serialization;

// Owned by the form's UI thread. Count only observed time between short ticks.
// Disk checkpoints are always resumable, never automatically running after a restart.
internal sealed class StudyCoach {
    sealed class Day {
        public long Focus {get;set;}
        public int Blocks {get;set;}
    }
    sealed class State {
        public Dictionary<string,Day> Days {get;set;}
        public int Reminder {get;set;}
        public string LastReminder {get;set;}
        public string LastReport {get;set;}
        public long Remaining {get;set;}
        public long Block {get;set;}
        public State(){Days=new Dictionary<string,Day>();Reminder=-1;}
    }
    const long Minute=TimeSpan.TicksPerMinute;
    const string Session=@"(?:focus(?: timer| session)?|study session|study coach)";
    readonly string path;
    readonly Func<DateTimeOffset> clock;
    State data;
    bool running,dirty;
    DateTimeOffset previous,checkpoint,breakEnd;
    string notice;
    internal StudyCoach(string file,Func<DateTimeOffset> now=null) {
        path=file;clock=now??(()=>DateTimeOffset.Now);
        previous=checkpoint=clock();
        try {
            data=!File.Exists(path)?new State():new JavaScriptSerializer().Deserialize<State>(
                Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser)));
            if(data==null||data.Days==null||data.Days.Values.Any(d=>d==null))data=null;
        }catch(Exception){data=null;}
    }
    internal static Command Parse(string input) {
        string s=Regex.Replace(input.ToLowerInvariant().TrimEnd('.','!','?'),@"[, ]+please$","");
        var m=Regex.Match(s,@"^(?:start|begin) (?:my |a |the )?"+Session+@"(?: for (.+))?$");
        if(m.Success)return new Command("coach_start",m.Groups[1].Value);
        m=Regex.Match(s,@"^(?:start|begin) (?:a |my )?(.+?)[ -](minutes?|hours?) (?:focus session|focus timer|study session)$");
        if(m.Success)return new Command("coach_start",m.Groups[1].Value+" "+m.Groups[2].Value);
        m=Regex.Match(s,@"^(pause|resume|continue|stop|end|cancel) (?:my |the )?"+Session+"$");
        if(m.Success)return new Command("coach_control",m.Groups[1].Value);
        if(Regex.IsMatch(s,@"^(?:how much time (?:is )?left (?:on|in) (?:my |the )?"+Session+@"|(?:check |show )?(?:my )?(?:focus|study session) status)$"))return new Command("coach_status","");
        if(Regex.IsMatch(s,@"^(?:take|start) (?:a |my )?(?:study |focus )?break$"))return new Command("coach_break","");
        if(Regex.IsMatch(s,@"^(?:skip|end|stop) (?:my |the )?(?:study |focus )?break$"))return new Command("coach_endbreak","");
        if(Regex.IsMatch(s,@"^(?:(?:show|read|give|tell)(?: me)? )?(?:my )?(?:(?:weekly|daily) study report|study report(?: for (?:this week|last week|today))?)$|^how (?:long|much)(?: time)? (?:did i study|have i studied|have i spent studying) (?:today|this week|last week)$"))
            return new Command("coach_report",s.Contains("last week")?"last":s.Contains("today")||s.Contains("daily")?"today":"week");
        m=Regex.Match(s,@"^(?:remind me to study (?:every day|daily) at (.+)|remind me to study at (.+?) (?:daily|every day)|set (?:my |a )?daily study reminder (?:for|at|to) (.+))$");
        if(m.Success)return new Command("coach_reminder",m.Groups[1].Value+m.Groups[2].Value+m.Groups[3].Value);
        if(Regex.IsMatch(s,@"^(?:(?:cancel|disable|turn off|stop|remove) (?:my |the )?(?:daily )?study reminders?|stop reminding me to study)$"))return new Command("coach_off","");
        if(Regex.IsMatch(s,@"^(?:show|check|what's|what is) (?:my )?(?:daily )?study reminder$"))return new Command("coach_when","");
        return null;
    }
    static string Key(DateTime day){return day.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);}
    static DateTime Monday(DateTime day){return day.Date.AddDays(-(((int)day.DayOfWeek+6)%7));}
    static string Time(long ticks) {
        var span=TimeSpan.FromTicks(Math.Max(0,ticks));
        int hours=(int)span.TotalHours;
        var parts=new List<string>();
        if(hours>0)parts.Add(hours+(hours==1?" hour":" hours"));
        if(span.Minutes>0)parts.Add(span.Minutes+(span.Minutes==1?" minute":" minutes"));
        if(hours==0 && (span.Seconds>0||parts.Count==0))parts.Add(span.Seconds+(span.Seconds==1?" second":" seconds"));
        return string.Join(" and ",parts);
    }
    Day Get(DateTime date) {
        string key=Key(date);Day d;
        if(!data.Days.TryGetValue(key,out d))data.Days[key]=d=new Day();
        return d;
    }
    internal int MinutesToday(){
        Day d;
        return data!=null && data.Days.TryGetValue(Key(clock().Date),out d)?(int)(d.Focus/Minute):0;
    }
    bool Save() {
        if(data==null)return false;
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            string cutoff=Key(clock().Date.AddDays(-90));
            foreach(var key in data.Days.Keys.Where(k=>string.CompareOrdinal(k,cutoff)<0).ToArray())data.Days.Remove(key);
            byte[] json=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(data));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(tmp,ProtectedData.Protect(json,null,DataProtectionScope.CurrentUser));
            if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
            checkpoint=clock();dirty=false;return true;
        }catch(Exception){checkpoint=clock();dirty=true;return false;}
        finally{try{if(File.Exists(tmp))File.Delete(tmp);}catch(Exception){}}
    }
    void BeginBlock(DateTimeOffset now){
        if(data.Block<=0)data.Block=Math.Min(data.Remaining,25*Minute);
        previous=now;running=true;breakEnd=default(DateTimeOffset);notice=null;
    }
    void Advance(DateTimeOffset now) {
        if(breakEnd!=default(DateTimeOffset) && now>=breakEnd){
            breakEnd=default(DateTimeOffset);
            notice="Break finished. "+(data.Remaining>0?"Say resume focus when you're ready.":"Your study session is complete.");
        }
        if(!running)return;
        long gap=(now-previous).Ticks;
        if(gap<0||gap>Minute){
            running=false;notice="Focus paused after a clock change or sleep. Say resume focus to continue.";
            Save();return;
        }
        long elapsed=Math.Min(gap,data.Block);
        if(elapsed<=0)return;
        var finish=previous.AddTicks(elapsed);
        long first=Math.Min(elapsed,(previous.Date.AddDays(1)-previous.DateTime).Ticks);
        Get(previous.Date).Focus+=first;
        if(first<elapsed)Get(finish.Date).Focus+=elapsed-first;
        previous=now;data.Block-=elapsed;data.Remaining-=elapsed;dirty=true;
        if(data.Block==0){
            Get(finish.AddTicks(-1).Date).Blocks++;
            running=false;
            breakEnd=now.AddMinutes(5);
            notice=(data.Remaining>0?"Focus block complete. ":"Study session complete. ")+"Take a five minute break.";
            Save();
        }
    }
    string Report(DateTime date,string period){
        if(period=="today"){
            Day d;
            return "Today's tracked focus time is "+Time(data.Days.TryGetValue(Key(date),out d)?d.Focus:0)+".";
        }
        var start=Monday(date).AddDays(period=="last"?-7:0);
        var days=Enumerable.Range(0,7).Select(i=>Key(start.AddDays(i))).Where(data.Days.ContainsKey).Select(k=>data.Days[k]).ToList();
        int blocks=days.Sum(d=>d.Blocks),count=days.Count(d=>d.Focus>0);
        long total=days.Sum(d=>d.Focus);
        long prior=Enumerable.Range(1,7).Select(i=>Key(start.AddDays(-i))).Where(data.Days.ContainsKey).Sum(k=>data.Days[k].Focus);
        string compare=prior==0?"":total==prior?" That matches the previous week.":" That's "+Time(Math.Abs(total-prior))+(total>prior?" more":" less")+" than the previous week.";
        return (period=="last"?"Last week":"This week so far")+", "+Time(total)+" of tracked focus across "+count+
            (count==1?" day. ":" days. ")+blocks+(blocks==1?" completed block.":" completed blocks.")+compare;
    }
    string Reminder(){
        return data.Reminder<0?"Daily study reminders are off.":"Daily study reminder at "+DateTime.Today.AddMinutes(data.Reminder).ToString("h:mm tt",CultureInfo.InvariantCulture)+".";
    }
    string Status(DateTimeOffset now){
        if(breakEnd>now)return Time((breakEnd-now).Ticks)+" left on your break. "+Time(data.Remaining)+" of focus left.";
        if(data.Remaining==0)return "No focus session is active.";
        return (running?"Focus running. ":"Focus paused. ")+Time(data.Remaining)+" left in this session. "+Time(data.Block)+" left in this block.";
    }
    internal string Run(Command c) {
        if(data==null)return "I couldn't read your coaching history. I left it unchanged.";
        var now=clock();Advance(now);
        string reply;
        switch(c.Kind){
            case "coach_report":return Report(now.Date,c.Value);
            case "coach_status":return Status(now);
            case "coach_when":return Reminder();
            case "coach_off":data.Reminder=-1;reply=Reminder();break;
            case "coach_reminder":
                TimeSpan time;
                if(!ScheduleTime.TryClock(c.Value,out time))return "Say remind me to study every day at 6 PM.";
                data.Reminder=(int)time.TotalMinutes;
                data.LastReminder=now.TimeOfDay>=time?Key(now.Date):null;
                reply=Reminder();break;
            case "coach_start":
                if(data.Remaining>0)return Status(now)+" Stop the existing session before starting another.";
                int seconds=1500;
                if(c.Value!="" && (!QuantityFacts.TryTimerSeconds(c.Value,out seconds)||seconds<60||seconds>8*3600||seconds%60!=0))
                    return "Choose a whole number of minutes from one minute to eight hours.";
                data.Remaining=TimeSpan.FromSeconds(seconds).Ticks;
                BeginBlock(now);
                reply="Focus started for "+Time(data.Remaining)+". Your first break is in "+Time(data.Block)+".";break;
            case "coach_break":
                if(!running)return Status(now);
                running=false;breakEnd=now.AddMinutes(5);notice=null;
                reply="Focus paused for a five minute break.";break;
            case "coach_endbreak":
                if(breakEnd<=now)return "No break is running.";
                breakEnd=default(DateTimeOffset);notice=null;
                reply=data.Remaining>0?"Break ended. Say resume focus to continue.":"Break ended.";break;
            case "coach_control":
                if(c.Value=="pause"){
                    if(!running)return Status(now);
                    running=false;reply=Status(now);
                }else if(c.Value=="resume"||c.Value=="continue"){
                    if(running||data.Remaining<=0)return Status(now);
                    BeginBlock(now);reply="Focus resumed. "+Time(data.Remaining)+" left.";
                }else{
                    if(data.Remaining<=0 && breakEnd<=now)return "No active focus session.";
                    running=false;data.Block=data.Remaining=0;notice=null;breakEnd=default(DateTimeOffset);
                    reply="Study session stopped. "+Report(now.Date,"today");
                }
                break;
            default:return "Say start a focus session.";
        }
        return Save()?reply:reply+" This change is in memory only. I couldn't save it.";
    }
    internal void Suspend(DateTimeOffset? at=null){
        if(data==null)return;
        Advance(at??clock());
        if(running){running=false;notice="Focus paused. Say resume focus to continue.";}
        if(dirty)Save();
    }
    internal void Check(bool idle,Action<string,bool> deliver){
        if(data==null)return;
        var now=clock();Advance(now);
        if(dirty && (now-checkpoint).TotalSeconds>=30 && !Save())deliver("I couldn't save your focus time.",false);
        if(data.Reminder>=0 && now.TimeOfDay.TotalMinutes>=data.Reminder && data.LastReminder!=Key(now.Date) &&
           (running || breakEnd>now)){
            data.LastReminder=Key(now.Date);Save();
        }
        if(!idle)return;
        if(notice!=null){string text=notice;notice=null;deliver(text,true);return;}
        if(running||breakEnd>now)return;
        string key=Key(now.Date);
        if(data.Reminder>=0 && data.LastReminder!=key && now.TimeOfDay.TotalMinutes>=data.Reminder &&
           now.TimeOfDay.TotalMinutes<data.Reminder+60){
            data.LastReminder=key;Save();
            deliver("Time to study. Say start a focus session when you're ready.",true);
            return;
        }
        var monday=Monday(now.Date);
        if(data.LastReport!=Key(monday)){
            data.LastReport=Key(monday);
            if(Enumerable.Range(1,7).Any(i=>data.Days.ContainsKey(Key(monday.AddDays(-i))))){
                Save();deliver(Report(now.Date,"last"),false);
            }
        }
    }
}
