using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

// Explicit clock commands only. No model output is interpreted as a schedule.
internal static class ScheduleTime {
    internal const string Days="monday|tuesday|wednesday|thursday|friday|saturday|sunday";
    const string Months="january|february|march|april|may|june|july|august|september|october|november|december";
    internal static bool TryClock(string input,out TimeSpan clock) {
        string text=Regex.Replace(input.Trim().ToLowerInvariant(),@"\s+(?:at night|in the evening)$","");
        text=Regex.Replace(text,@"\s*([ap])\.?\s*m\.?$"," $1m");
        string[] words={"zero","one","two","three","four","five","six","seven","eight","nine","ten","eleven","twelve"};
        for(int i=0;i<words.Length;i++)text=Regex.Replace(text,@"\b"+words[i]+@"\b",i.ToString(CultureInfo.InvariantCulture));
        text=Regex.Replace(text,@"\s+","");
        // Some recognizers emit both 24-hour digits and a matching AM/PM suffix.
        // Accept only consistent combinations; never reinterpret 15:26 AM.
        var mixed=Regex.Match(text,@"^(?<hour>\d{1,2}):(?<minute>\d{2})(?<period>am|pm)$");
        if(mixed.Success) {
            int hour=int.Parse(mixed.Groups["hour"].Value,CultureInfo.InvariantCulture);
            if((hour>=13 && hour<=23 && mixed.Groups["period"].Value=="pm") || (hour==0 && mixed.Groups["period"].Value=="am"))text=text.Substring(0,text.Length-2);
        }
        DateTime parsed;
        bool valid=DateTime.TryParseExact(text,new[]{"htt","hhtt","h:mmtt","hh:mmtt","H:mm","HH:mm"},CultureInfo.InvariantCulture,DateTimeStyles.None,out parsed);
        clock=valid?parsed.TimeOfDay:TimeSpan.Zero;return valid;
    }
    // A single microphone turn may contain the correction. Validate both clocks,
    // retain the original day and recurrence, and commit only once.
    internal static string CorrectAlarmClock(string input) {
        var correction=Regex.Match(input,@"^(.+?)[,;.\s]+(?:(?:actually|no|sorry)[, ]+)?(?:change (?:it|that) to|make (?:it|that))\s+(.+)$",RegexOptions.IgnoreCase);
        if(!correction.Success)return input;
        TimeSpan clock,original;
        if(!TryClock(correction.Groups[2].Value,out clock))return input;
        string value=correction.Groups[1].Value;
        string replacement=clock.ToString(@"hh\:mm",CultureInfo.InvariantCulture);
        if(TryClock(value,out original))return replacement;
        // Only substitute a clock at an edge. The regular parser validates the
        // remaining date, including past dates and clock changes.
        for(int i=0;i<value.Length;i++) {
            if(value[i]!=' ')continue;
            if(TryClock(value.Substring(i+1),out original))return value.Substring(0,i+1)+replacement;
            if(TryClock(value.Substring(0,i),out original))return replacement+value.Substring(i);
        }
        return input;
    }
    internal static bool TryResolve(string input,DateTime current,out DateTime due,out string repeat,out string error) {
        due=current;repeat="";error="Use a time with AM or PM, for example tomorrow at 7 AM or every Monday at 6:30 PM.";
        string text=Regex.Replace(input.Trim().ToLowerInvariant(),@"\s+"," ");
        string datePattern=@"(?:the )?\d{1,2}(?:st|nd|rd|th)? (?:of )?(?:"+Months+@")(?: \d{4})?";
        string dayPattern=@"(?:day after tomorrow|today|tomorrow|yesterday|every day|daily|(?:every |next )?(?:"+Days+@")|"+datePattern+@")";
        if(Regex.IsMatch(text,"^(?:for |on )?"+dayPattern+"$")) {
            error="I have not set an alarm yet. What time do you want? Please repeat the full request, for example set an alarm tomorrow at 7 AM.";
            return false;
        }
        text=Regex.Replace(text,@"^(?:at )?(?<clock>.+?) (?:for |on )?(?<day>"+dayPattern+@")$","${day} at ${clock}");
        var match=Regex.Match(text,@"^(?:(?:for |on )?(?<day>"+dayPattern+@")\s+)?(?:at |for )?(?<clock>.+)$");
        TimeSpan clock;
        if(!match.Success || !TryClock(match.Groups["clock"].Value,out clock))return false;
        string day=match.Groups["day"].Value;
        due=current.Date.Add(clock);
        if(day=="yesterday"){error="That date has already passed. Please choose a future date.";return false;}
        if(day=="tomorrow")due=due.AddDays(1);
        else if(day=="day after tomorrow")due=due.AddDays(2);
        else if(day=="every day" || day=="daily") {repeat="daily";if(due<=current)due=due.AddDays(1);}
        else if(Regex.IsMatch(day,"^"+datePattern+"$")) {
            string clean=Regex.Replace(day,@"^(?:the )","");
            clean=Regex.Replace(clean,@"(?<=\d)(?:st|nd|rd|th)\b","").Replace(" of "," ");
            string[] pieces=clean.Split(' ');int number=int.Parse(pieces[0],CultureInfo.InvariantCulture);
            int month=Array.IndexOf(Months.Split('|'),pieces[1])+1;
            bool explicitYear=pieces.Length==3;int year=explicitYear?int.Parse(pieces[2],CultureInfo.InvariantCulture):current.Year;
            if(year<1 || year>9999 || number<1 || number>31){error="That is not a valid calendar date.";return false;}
            bool found=false;
            for(int candidate=year;candidate<=Math.Min(9999,explicitYear?year:year+8);candidate++) {
                if(number>DateTime.DaysInMonth(candidate,month))continue;
                DateTime scheduled=new DateTime(candidate,month,number).Add(clock);
                if(scheduled<=current) {if(explicitYear){error="That date and time have already passed.";return false;}continue;}
                due=scheduled;found=true;break;
            }
            if(!found){error="That is not a valid future calendar date. Please check the day, month and year.";return false;}
        }
        else if(day!="" && day!="today") {
            if(day.StartsWith("every ")){repeat="weekly";day=day.Substring(6);}
            if(day.StartsWith("next "))day=day.Substring(5);
            DayOfWeek weekday=(DayOfWeek)Enum.Parse(typeof(DayOfWeek),day,true);
            due=due.AddDays(((int)weekday-(int)current.DayOfWeek+7)%7);
            if(due<=current)due=due.AddDays(7);
        } else if(day=="" && due<=current)due=due.AddDays(1);
        if(due<=current){error="That time has already passed. Please choose a future time.";return false;}
        due=DateTime.SpecifyKind(due,DateTimeKind.Local);
        if(TimeZoneInfo.Local.IsInvalidTime(due) || TimeZoneInfo.Local.IsAmbiguousTime(due)){error="That time overlaps a clock change. Choose another time.";return false;}
        return true;
    }
    internal static DateTime Next(DateTime previous,DateTime current,string repeat) {
        int step=repeat=="weekly"?7:1;
        int jumps=Math.Max(1,(int)((current.Date-previous.Date).TotalDays/step));
        DateTime next=previous.AddDays(jumps*step);
        if(next<=current)next=next.AddDays(step);
        while(TimeZoneInfo.Local.IsInvalidTime(next) || TimeZoneInfo.Local.IsAmbiguousTime(next))next=next.AddDays(step);
        return next;
    }
}

internal sealed class LocalAlarms {
    public sealed class Entry {public long UtcTicks{get;set;} public string Repeat{get;set;}}
    readonly string path;readonly Func<DateTimeOffset> now;
    readonly long startedUtcTicks;
    internal LocalAlarms(string path,Func<DateTimeOffset> now){this.path=path;this.now=now;startedUtcTicks=now().UtcDateTime.Ticks;}
    internal static Command Parse(string input) {
        string text=input.ToLowerInvariant().Trim();
        text=Regex.Replace(text,@"[, ]+please$","");
        if(Regex.IsMatch(text,@"^(?:(?:list|show|read|tell|give|display|check)(?: me)?|what are|what is|what's|how many) (?:the list of |a list of |list of )?(?:all (?:of )?)?(?:(?:my|the) )?(?:saved |scheduled |active )?alarms?(?: list| (?:that |which )?i have(?: (?:set|saved|in my list))?| do i have)?$|^(?:my |the )?alarm list$"))
            return new Command("alarm_list","");
        if(Regex.IsMatch(text,@"^(?:stop|silence|dismiss)(?: my| the| this)? alarm$"))return new Command("alarm_stop","");
        if(Regex.IsMatch(text,@"^(?:cancel|delete|remove|clear) (?:all (?:of )?(?:(?:my|the) )?(?:saved )?alarms?|(?:each and every|every|each) (?:single )?(?:saved )?alarm)(?: (?:(?:which |that )?i have(?: (?:set|saved))?(?: in my list)?|(?:in|on|from) (?:my|the) (?:alarm )?list))?$"))
            return new Command("alarm_clear","");
        if(Regex.IsMatch(text,@"^(?:cancel|delete|remove) (?:my |the )?alarm$"))return new Command("alarm_cancel","");
        var cancel=Regex.Match(text,@"^(?:cancel|delete|remove)(?: my| the)? alarm(?: (?:at|for))? (?<time>.+)$");
        if(!cancel.Success)cancel=Regex.Match(text,@"^(?:cancel|delete|remove)(?: my| the)? (?<time>.+?) alarm$");
        if(cancel.Success)return new Command("alarm_cancel",cancel.Groups["time"].Value);
        if(Regex.IsMatch(text,@"^(?:cancel|delete|remove|clear|show|list|read|tell|give|what|how many)\b.*\balarms?\b"))
            return new Command("alarm_help","");
        var listSuffix=Regex.Match(text,@"^(?<add>.+?)(?:[.,;]\s*|\s+(?:and(?: then)?|then)\s+)(?:list|show)(?: my| the)? alarms?$");
        string addText=listSuffix.Success?listSuffix.Groups["add"].Value:text;
        var add=Regex.Match(addText,@"^(?:(?:set|create|add) (?:an? |my |the )?alarm|wake me up)(?: (?<when>.+))?$");
        return add.Success?new Command(listSuffix.Success?"alarm_add_list":"alarm_add",Regex.Replace(add.Groups["when"].Value,@"^(?:for|on)\s+","")):null;
    }
    List<Entry> Load(){if(!File.Exists(path))return new List<Entry>();return new JavaScriptSerializer().Deserialize<List<Entry>>(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser)))??new List<Entry>();}
    void Save(List<Entry> entries) {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        byte[] encrypted=ProtectedData.Protect(Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(entries)),null,DataProtectionScope.CurrentUser);
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {File.WriteAllBytes(temporary,encrypted);if(File.Exists(path))File.Replace(temporary,path,null);else File.Move(temporary,path);}
        finally {if(File.Exists(temporary))File.Delete(temporary);}
    }
    static string Describe(Entry e){return new DateTime(e.UtcTicks,DateTimeKind.Utc).ToLocalTime().ToString("dddd, d MMMM yyyy, h:mm tt",CultureInfo.InvariantCulture)+(string.IsNullOrEmpty(e.Repeat)?"":", repeating "+e.Repeat);}
    static string Snapshot(List<Entry> entries) {
        return string.Join("|",entries.Select(e=>e.UtcTicks.ToString(CultureInfo.InvariantCulture)+":"+e.Repeat).OrderBy(s=>s,StringComparer.Ordinal));
    }
    internal string Execute(Command command) {
        if(command.Kind=="alarm_add_list") {
            string added=Execute(new Command("alarm_add",command.Value));
            if(!added.StartsWith("Alarm saved for ",StringComparison.Ordinal) && added!="That alarm is already saved.")return added;
            var list=new Command("alarm_list","");
            string result=Execute(list);
            command.Saved=list.Saved;
            return added+" "+result;
        }
        var entries=Load();
        const string clarify="Nothing was cancelled. Say cancel my alarm at 9 AM, or cancel all my alarms.";
        if(command.Kind=="alarm_help")return "I didn't catch the alarm request. Say list my alarms. "+clarify;
        if(command.Kind=="alarm_list") {
            command.Saved=entries.Count==1
                ?new TaskContext.Item("alarm",entries[0].Repeat??"",new DateTime(entries[0].UtcTicks,DateTimeKind.Utc).ToLocalTime(),!string.IsNullOrEmpty(entries[0].Repeat))
                :new TaskContext.Item("alarms",Snapshot(entries));
            return entries.Count==0?"You have no saved alarms.":string.Join(" ",entries.OrderBy(e=>e.UtcTicks).Select(e=>"Alarm: "+Describe(e)+"."));
        }
        if(command.Kind=="alarm_clear"){
            if(command.Expected!=null && (command.Expected.Kind!="alarms" || command.Expected.Name!=Snapshot(entries)))
                return "Your alarm list changed. Nothing was cancelled. Please list your alarms again.";
            if(entries.Count==0)return "You have no saved alarms.";
            Save(new List<Entry>());
            return entries.Count==1?"Cancelled your only saved alarm.":"Cancelled all "+entries.Count+" saved alarms.";
        }
        if(command.Kind=="alarm_cancel") {
            TimeSpan clock;
            List<Entry> matches;
            if(command.Expected!=null) {
                var target=command.Expected;
                if(target.Kind!="alarm" || target.At<=now().LocalDateTime)return clarify;
                matches=entries.Where(e=>e.UtcTicks==target.At.ToUniversalTime().Ticks && (e.Repeat??"")==target.Name).ToList();
            } else if(command.Value=="")matches=entries.ToList();
            else if(ScheduleTime.TryClock(command.Value,out clock))
                matches=entries.Where(e=>new DateTime(e.UtcTicks,DateTimeKind.Utc).ToLocalTime().TimeOfDay==clock).ToList();
            else {
                DateTime at;string recurrence,reason;
                if(!ScheduleTime.TryResolve(command.Value,now().LocalDateTime,out at,out recurrence,out reason))return clarify;
                matches=entries.Where(e=>e.UtcTicks==at.ToUniversalTime().Ticks && (e.Repeat??"")==recurrence).ToList();
            }
            if(matches.Count==0)return "No saved alarm matches that time.";
            if(matches.Count>1)return "Several alarms match. Nothing was cancelled. Say the day and time, or cancel all my alarms.";
            entries.Remove(matches[0]);Save(entries);return "Alarm cancelled.";
        }
        if(command.Kind!="alarm_add" && command.Kind!="alarm_move")throw new InvalidOperationException("Unknown alarm action.");
        DateTime due;string repeat,error;
        string when=command.Kind=="alarm_add"?ScheduleTime.CorrectAlarmClock(command.Value):command.Value;
        if(!ScheduleTime.TryResolve(when,now().LocalDateTime,out due,out repeat,out error))return error;
        if(command.Kind=="alarm_move") {
            var target=command.Expected;
            if(target==null || target.Kind!="alarm" || target.At<=now().LocalDateTime || repeat!="")return "Please specify a future, one-time alarm. Nothing changed.";
            var hits=entries.Where(e=>e.UtcTicks==target.At.ToUniversalTime().Ticks && string.IsNullOrEmpty(e.Repeat)).ToList();
            if(hits.Count!=1 || entries.Any(e=>e!=hits[0] && e.UtcTicks==due.ToUniversalTime().Ticks))return "I couldn't safely move that alarm. Nothing changed.";
            hits[0].UtcTicks=due.ToUniversalTime().Ticks;
            Save(entries);
            command.Saved=new TaskContext.Item("alarm","",due);
            return "Alarm set for "+Describe(hits[0])+".";
        }
        if(entries.Any(e=>e.UtcTicks==due.ToUniversalTime().Ticks && e.Repeat==repeat))return "That alarm is already saved.";
        if(entries.Count>=100)return "You have 100 saved alarms. Cancel an old alarm first.";
        var entry=new Entry{UtcTicks=due.ToUniversalTime().Ticks,Repeat=repeat};entries.Add(entry);Save(entries);
        command.Saved=new TaskContext.Item("alarm",repeat,due,repeat!="");
        return "Alarm saved for "+Describe(entry)+". Keep Shruti running and your laptop awake for it to ring.";
    }
    internal void CheckDue(Action<string> notify) {
        var entries=Load();DateTimeOffset current=now();var due=entries.Where(e=>e.UtcTicks<=current.UtcTicks).ToList();if(due.Count==0)return;
        // Do not ring missed alarms at startup or after sleep. The short grace
        // period accommodates the existing ten-second Windows polling loop.
        var notices=due.Where(e=>e.UtcTicks>=startedUtcTicks && current.UtcTicks-e.UtcTicks<=TimeSpan.FromSeconds(30).Ticks)
            .Select(e=>"Your alarm for "+Describe(e)+" is due.").ToList();
        foreach(var e in due) {
            if(string.IsNullOrEmpty(e.Repeat))entries.Remove(e);
            else e.UtcTicks=ScheduleTime.Next(new DateTime(e.UtcTicks,DateTimeKind.Utc).ToLocalTime(),current.LocalDateTime,e.Repeat).ToUniversalTime().Ticks;
        }
        Save(entries);foreach(string notice in notices)notify(notice);
    }
}
