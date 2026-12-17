using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

internal sealed class LocalReminders
{
    public sealed class Entry {
        public string Text {get;set;}
        public long UtcTicks {get;set;}
        public string Repeat {get;set;}
        public int MonthDay {get;set;}
    }
    readonly string path;
    readonly Func<DateTimeOffset> now;
    internal LocalReminders(string path,Func<DateTimeOffset> now) {this.path=path;this.now=now;}
    internal static Command Parse(string text) {
        text=Regex.Replace(text.Trim(),@"^(?:hey[, ]+|just\s+|from now(?: on)?[, ]+)+","",RegexOptions.IgnoreCase);
        var remove=Regex.Match(text,@"^(?:stop reminding me(?: (?:to|that|about))?|(?:you )?(?:do not|don't|no longer|don\u2019t) (?:have|need) to remind me(?: (?:to|that|about))?|(?:delete|remove|cancel) (?:the |my )?reminder (?:to|that|about|for))\s+(?<task>.+)$",RegexOptions.IgnoreCase);
        if(remove.Success)return new Command("reminder_delete",remove.Groups["task"].Value);
        text=Regex.Replace(text,@"^(every (?:week on )?(?:monday|tuesday|wednesday|thursday|friday|saturday|sunday)) remind(?: me)?(?: that)?\s+","remind me $1 ",RegexOptions.IgnoreCase);
        text=Regex.Replace(text,@"^remind that\s+","remind me to ",RegexOptions.IgnoreCase);
        if(Regex.IsMatch(text,@"^(?:list|show)(?: my)? reminders$",RegexOptions.IgnoreCase))return new Command("reminder_list","");
        if(Regex.IsMatch(text,@"^(?:cancel|delete|clear) all(?: my)? reminders$",RegexOptions.IgnoreCase))return new Command("reminder_clear","");
        if(Regex.IsMatch(text,@"^(?:remind me|make me (?:a reminder|remind)|set (?:a )?reminder|(?:add|put|note|schedule).*\bcalendar\b)",RegexOptions.IgnoreCase))return new Command("reminder_add",text);
        return null;
    }
    internal static string TaskKey(string text) {
        string clean=Regex.Replace(text.ToLowerInvariant().Trim().TrimEnd('.', '!', '?'),@"^(?:here is your reminder: |that |i (?:have|need) to |to )+","");
        return Regex.Replace(clean,@"\s+"," ");
    }
    internal static bool MatchesTask(string stored,string requested) {return TaskKey(stored)==TaskKey(requested);}
    List<Entry> Load() {
        if(!File.Exists(path))return new List<Entry>();
        byte[] plain=ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser);
        return new JavaScriptSerializer().Deserialize<List<Entry>>(Encoding.UTF8.GetString(plain)) ?? new List<Entry>();
    }
    void Save(List<Entry> entries) {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        byte[] plain=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(entries));
        byte[] encrypted=ProtectedData.Protect(plain,null,DataProtectionScope.CurrentUser);
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            File.WriteAllBytes(temporary,encrypted);
            if(File.Exists(path))File.Replace(temporary,path,null);
            else File.Move(temporary,path);
        } finally {if(File.Exists(temporary))File.Delete(temporary);}
    }
    internal string Execute(Command command,Func<string,int> cancelQueued=null) {
        var entries=Load();
        if(command.Kind=="reminder_again" || command.Kind=="reminder_move")return Follow(command,entries);
        if(command.Kind=="reminder_today") {
            var instant=now();
            var upcoming=entries.Where(e=>e.UtcTicks>instant.UtcDateTime.Ticks && new DateTime(e.UtcTicks,DateTimeKind.Utc).ToLocalTime().Date==instant.LocalDateTime.Date).OrderBy(e=>e.UtcTicks).ToArray();
            return upcoming.Length==0?"No more reminders today.":"Today's reminders: "+string.Join(" ",upcoming.Select(e=>e.Text+" at "+new DateTime(e.UtcTicks,DateTimeKind.Utc).ToLocalTime().ToString("h:mm tt")+"."));
        }
        if(command.Kind=="reminder_clear") {Save(new List<Entry>());if(cancelQueued!=null)cancelQueued(null);return "Your local Shruti reminders are cleared.";}
        if(command.Kind=="reminder_delete") {
            string deletedTask=TaskKey(command.Value);
            if(deletedTask.Length<3)return "Please name the reminder to remove, for example stop reminding me to water my plants.";
            int count=entries.RemoveAll(e=>MatchesTask(e.Text,command.Value));
            if(count>0)Save(entries);
            if(cancelQueued!=null)count+=cancelQueued(command.Value);
            return count>0?"Okay, I removed the reminder to "+deletedTask+". I will no longer remind you about it.":"I could not find a saved reminder matching "+deletedTask+". Say list my reminders to check.";
        }
        if(command.Kind=="reminder_list")return entries.Count==0?"You have no local reminders.":string.Join(" ",entries.OrderBy(e=>e.UtcTicks).Select(e=>e.Text+" on "+new DateTime(e.UtcTicks,DateTimeKind.Utc).ToLocalTime().ToString("dddd, d MMMM, h:mm tt")+(string.IsNullOrEmpty(e.Repeat)?"":" repeating "+e.Repeat)+"."));
        string input=command.Value.ToLowerInvariant().Trim().TrimEnd('.', '!', '?');
        input=Regex.Replace(input,@"(?<=\d)\s*([ap])\.\s*m\.?(?= |$)"," $1m");
        const string days="today|tomorrow|monday|tuesday|wednesday|thursday|friday|saturday|sunday";
        string timePattern=@"(?: at (?<time>\d{1,2}(?::\d{2})?\s*(?:am|pm)))?";
        string prefix=@"(?:remind me|make me (?:a reminder|remind)|set (?:a )?reminder)";
        var match=Regex.Match(input,"^"+prefix+@" to (?<task>.+?) (?:on )?(?<repeat>every (?:week on )?)?(?<day>"+days+")"+timePattern+"$");
        if(!match.Success)match=Regex.Match(input,"^"+prefix+@" (?:for |at |on )?(?<repeat>every (?:week on )?)?(?<day>"+days+")"+timePattern+@" (?:that )?(?:i (?:have|need) to |to )?(?<task>.+)$");
        bool monthly=false;
        if(!match.Success) {
            match=Regex.Match(input,"^"+prefix+@" to (?<task>.+?) every month (?:on |of )(?:the )?(?<monthday>\d{1,2})(?:st|nd|rd|th)?"+timePattern+"$");
            monthly=match.Success;
        }
        if(!match.Success)return "Say remind me every Thursday to water my plants, or remind me to water my plants every month on the 15th. You can add a time such as 9 AM.";
        DateTime time;
        string clock=Regex.Replace(match.Groups["time"].Value,@"\s+","").ToUpperInvariant();
        bool hasTime=clock.Length>0;
        time=DateTime.Today;
        if(hasTime && !DateTime.TryParseExact(clock,new[]{"htt","h:mmtt","hhtt","hh:mmtt"},CultureInfo.InvariantCulture,DateTimeStyles.None,out time))return "Please use a time such as 9 AM or 6:30 PM.";
        DateTime current=now().LocalDateTime;
        string day=match.Groups["day"].Value.ToLowerInvariant();
        DateTime date=current.Date;
        string repeat=monthly?"monthly":match.Groups["repeat"].Success?"weekly":null;
        int monthDay=0;
        if(monthly) {
            monthDay=int.Parse(match.Groups["monthday"].Value,CultureInfo.InvariantCulture);
            if(monthDay<1 || monthDay>31)return "Choose a day from 1 to 31 for a monthly reminder.";
            date=new DateTime(current.Year,current.Month,Math.Min(monthDay,DateTime.DaysInMonth(current.Year,current.Month)));
            if(date.Add(time.TimeOfDay)<(hasTime?current:current.Date)) {
                date=current.Date.AddMonths(1);
                date=new DateTime(date.Year,date.Month,Math.Min(monthDay,DateTime.DaysInMonth(date.Year,date.Month)));
            }
        } else if(day=="tomorrow")date=date.AddDays(1);
        else if(day!="today") {
            DayOfWeek weekday=(DayOfWeek)Enum.Parse(typeof(DayOfWeek),day,true);
            date=date.AddDays(((int)weekday-(int)date.DayOfWeek+7)%7);
            if(hasTime && date.Add(time.TimeOfDay)<=current)date=date.AddDays(7);
        }
        DateTime due=DateTime.SpecifyKind(date.Add(time.TimeOfDay),DateTimeKind.Local);
        if(hasTime && due<=current)return "That time has already passed. Please choose a future time.";
        if(TimeZoneInfo.Local.IsInvalidTime(due) || TimeZoneInfo.Local.IsAmbiguousTime(due))return "That time overlaps a clock change. Please choose another time.";
        string task=match.Groups["task"].Value.Trim();
        if(task.Length>300 || task.Any(char.IsControl))return "Please keep the reminder under 300 characters.";
        if(entries.Count>=100)return "You have 100 reminders. Clear old reminders before adding more.";
        entries.Add(new Entry {Text=task,UtcTicks=due.ToUniversalTime().Ticks,Repeat=repeat,MonthDay=monthDay});Save(entries);
        command.Saved=new TaskContext.Item("reminder",task,due,!string.IsNullOrEmpty(repeat));
        return "Local reminder saved to "+task+" on "+due.ToString("dddd, d MMMM, h:mm tt")+(repeat==null?"":", repeating "+repeat)+". I will remind you when Shruti is running on that day or next opens after it.";
    }
    string Follow(Command c,List<Entry> entries) {
        const string unchanged="I couldn't verify that reminder. Nothing changed.";
        var target=c.Expected;
        if(target==null || (target.Kind!="reminder" && target.Kind!="due") || string.IsNullOrWhiteSpace(target.Name))return unchanged;
        var current=now();
        var matches=entries.Where(e=>e.Text==target.Name && e.UtcTicks==target.At.ToUniversalTime().Ticks).ToList();
        if(target.Kind=="reminder" && (matches.Count!=1 || target.At<=current.LocalDateTime))return unchanged;
        DateTime due;
        bool extra=c.Kind=="reminder_again";
        if(extra) {
            int seconds;
            if(!int.TryParse(c.Value,out seconds) || seconds<1 || seconds>86400 || entries.Count>=100)return "I couldn't add another reminder.";
            due=current.AddSeconds(seconds).LocalDateTime;
        } else {
            string repeat,error;
            if(target.Kind!="reminder" || !string.IsNullOrEmpty(matches[0].Repeat))return unchanged;
            if(!ScheduleTime.TryResolve(c.Value,current.LocalDateTime,out due,out repeat,out error) || repeat!="")
                return "Please give a future date and time. Nothing changed.";
        }
        if(entries.Any(e=>e.Text==target.Name && Math.Abs(e.UtcTicks-due.ToUniversalTime().Ticks)<TimeSpan.TicksPerSecond))
            return "That reminder is already scheduled for that time.";
        if(extra)entries.Add(new Entry{Text=target.Name,UtcTicks=due.ToUniversalTime().Ticks});
        else matches[0].UtcTicks=due.ToUniversalTime().Ticks;
        Save(entries);
        c.Saved=new TaskContext.Item("reminder",target.Name,due);
        return (extra?"Added another reminder to ":"Moved your reminder to ")+target.Name+" on "+due.ToString("dddd, d MMMM, h:mm tt",CultureInfo.InvariantCulture)+".";
    }
    internal List<Entry> Upcoming(DateTime afterUtc,DateTime throughUtc) {
        return Load().Where(e=>e.UtcTicks>afterUtc.Ticks && e.UtcTicks<=throughUtc.Ticks).OrderBy(e=>e.UtcTicks).ToList();
    }
    internal void CheckDue(Action<string> notify) {
        var entries=Load();
        var due=entries.Where(e=>e.UtcTicks<=now().UtcDateTime.Ticks).ToList();
        if(due.Count==0)return;
        foreach(var entry in due) {
            if(string.IsNullOrEmpty(entry.Repeat)) {entries.Remove(entry);continue;}
            DateTime previous=new DateTime(entry.UtcTicks,DateTimeKind.Utc).ToLocalTime();
            DateTime current=now().LocalDateTime;
            DateTime next=previous;
            if(entry.Repeat=="weekly") {
                int weeks=Math.Max(1,(int)((current.Date-previous.Date).TotalDays/7));
                next=previous.AddDays(weeks*7);
                if(next<=current)next=next.AddDays(7);
            } else {
                next=new DateTime(current.Year,current.Month,Math.Min(entry.MonthDay,DateTime.DaysInMonth(current.Year,current.Month))).Add(previous.TimeOfDay);
                if(next<=current) {
                    var month=current.AddMonths(1);
                    next=new DateTime(month.Year,month.Month,Math.Min(entry.MonthDay,DateTime.DaysInMonth(month.Year,month.Month))).Add(previous.TimeOfDay);
                }
            }
            entry.UtcTicks=next.ToUniversalTime().Ticks;
        }
        Save(entries);
        foreach(var entry in due)notify(entry.Text);
    }
}
