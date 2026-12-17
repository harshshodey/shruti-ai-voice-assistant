using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Text;
using System.Text.RegularExpressions;

internal static class Organizer {
    public sealed class Entry {
        public string Group {get;set;}
        public string Title {get;set;}
        public long Ticks {get;set;}
    }
    static readonly object Gate=new object();
    static string Group(string value) {
        return value.StartsWith("shopping",StringComparison.OrdinalIgnoreCase)?"shopping list":"to-do list";
    }
    internal static Command Parse(string text) {
        const RegexOptions I=RegexOptions.IgnoreCase;
        var m=Regex.Match(text,@"^(?:what(?:'s| is) on|show|list|read|check) (?:my |the )?(?:calendar|agenda|events|calendar events)(?: (?:for )?(today|tomorrow|day after tomorrow))?$",I);
        if(m.Success)return new Command("calendar_list",m.Groups[1].Value.ToLowerInvariant());
        m=Regex.Match(text,@"^(?:am i free|am i available|is my calendar free|do i have anything scheduled|check my availability) (.+)$",I);
        if(m.Success)return new Command("calendar_free",m.Groups[1].Value);
        if(Regex.IsMatch(text,@"^(?:what(?:'s| is) (?:my )?next (?:event|appointment|meeting)|what(?:'s| is) next on my calendar)$",I))
            return new Command("calendar_next","");
        m=Regex.Match(text,@"^(?:move|reschedule|shift) (?:my |the )?(?:(?:calendar event|event|appointment) (?:called )?)?(.+) to (.+)$",I);
        if(m.Success && !Regex.IsMatch(m.Groups[1].Value,@"\b(?:timer|alarm|reminder|file|folder|song|playlist)\b",I))
            return new Command("calendar_move",m.Groups[1].Value+"\n"+m.Groups[2].Value);
        m=Regex.Match(text,@"^rename (?:my |the )?(?:calendar event|appointment|event) (.+?) to (.+)$",I);
        if(m.Success)return new Command("calendar_rename",m.Groups[1].Value+"\n"+m.Groups[2].Value);
        m=Regex.Match(text,@"^(?:cancel|remove|delete) (?:my |the )?(?:calendar event|appointment|event|meeting) (.+)$",I);
        if(!m.Success)m=Regex.Match(text,@"^(?:cancel|remove|delete) (.+?) from (?:my |the )?calendar$",I);
        if(m.Success)return new Command("calendar_remove",m.Groups[1].Value);
        m=Regex.Match(text,@"^(?:take|save|write|make|add) (?:a )?note(?: that| saying)?[ ,:]+(.+)$",I);
        if(m.Success)return new Command("local_add","notes\n"+m.Groups[1].Value);
        m=Regex.Match(text,@"^(?:delete|remove) (?:my |the )?note (.+)$",I);
        if(m.Success)return new Command("local_remove","notes\n"+m.Groups[1].Value);
        const string list=@"(shopping list|to[ -]?do list|task list)";
        m=Regex.Match(text,@"^add (.+?) to (?:my |the )?"+list+"$",I);
        if(m.Success)return new Command("local_add",Group(m.Groups[2].Value)+"\n"+m.Groups[1].Value);
        m=Regex.Match(text,@"^(?:remove|delete|check off) (.+?) from (?:my |the )?"+list+"$",I);
        if(m.Success)return new Command("local_remove",Group(m.Groups[2].Value)+"\n"+m.Groups[1].Value);
        m=Regex.Match(text,@"^(?:show|read|list|what(?:'s| is) on) (?:me )?(?:my |the )?(?:notes|"+list+")$",I);
        if(m.Success)return new Command("local_list",m.Groups[1].Success?Group(m.Groups[1].Value):"notes");
        return null;
    }
    internal static string Run(Command cmd,string root,DateTime now) {
        lock(Gate) {
            try {return Apply(cmd,root,now);}
            catch(Exception e) {
                if(!(e is IOException || e is UnauthorizedAccessException || e is CryptographicException || e is ArgumentException || e is InvalidOperationException))throw;
                return "I couldn't access your saved organizer. Please check your Windows account and storage.";
            }
        }
    }
    static List<Entry> Load(string path) {
        return File.Exists(path)?new JavaScriptSerializer().Deserialize<List<Entry>>(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser))):new List<Entry>();
    }
    internal static List<Entry> Calendar(string root) {
        lock(Gate)return Load(Path.Combine(root,"organizer.bin")).Where(e=>e.Group=="calendar").ToList();
    }
    static string Apply(Command cmd,string root,DateTime now) {
        string path=Path.Combine(root,"organizer.bin");
        var json=new JavaScriptSerializer();
        var items=Load(path);
        bool calendar=cmd.Kind.StartsWith("calendar_");
        var parts=cmd.Value.Split(new[]{'\n'},2);
        string group=calendar?"calendar":parts[0];
        var all=items.Where(x=>x.Group==group);
        if(calendar)all=all.Where(x=>x.Ticks>now.Ticks-TimeSpan.TicksPerHour).OrderBy(x=>x.Ticks);
        if(cmd.Kind=="calendar_next") {
            var next=all.FirstOrDefault(x=>x.Ticks>=now.Ticks);
            return next==null?"No upcoming events on your Shruti calendar.":"Next on your Shruti calendar: "+next.Title+" on "+Format(next.Ticks)+".";
        }
        if(cmd.Kind=="calendar_free") {
            DateTime start;string repeat,error;
            if(!ScheduleTime.TryResolve(cmd.Value,now,out start,out repeat,out error) || repeat!="")
                return "Please give a future day and time, like tomorrow at 4 PM.";
            var busy=all.FirstOrDefault(x=>Overlaps(x,start.Ticks));
            return busy==null?"Your Shruti calendar is free for one hour starting "+Format(start.Ticks)+".":
                "That hour overlaps "+busy.Title+" on your Shruti calendar at "+Format(busy.Ticks)+".";
        }
        if(cmd.Kind.EndsWith("_list")) {
            if(calendar && cmd.Value!="") {
                var date=now.Date.AddDays(cmd.Value=="today"?0:cmd.Value=="tomorrow"?1:2);
                all=all.Where(x=>new DateTime(x.Ticks).Date==date);
            }
            var selected=all.ToList();
            if(selected.Count==0)return "Your Shruti "+group+" is empty"+(calendar && cmd.Value!=""?" for "+cmd.Value:"")+".";
            return "Your Shruti "+group+". "+string.Join(". ",selected.Select(x=>x.Title+(calendar?" on "+Format(x.Ticks):"")))+".";
        }
        string title=(calendar?parts[0]:parts[1]).Trim();
        if(title.Length<1 || title.Length>200 || Regex.IsMatch(title,@"[\x00-\x1f]"))return "Please use a shorter name, up to 200 characters.";
        var matches=all.Where(x=>string.Equals(x.Title,title,StringComparison.OrdinalIgnoreCase)).ToList();
        string result;
        Entry saved=null;
        bool edit=cmd.Kind=="calendar_move" || cmd.Kind=="calendar_rename";
        if(edit || cmd.Kind.EndsWith("_remove")) {
            if(cmd.Expected!=null) {
                if(cmd.Kind!="calendar_move" || cmd.Expected.Kind!="calendar" || cmd.Expected.At<=now)return "That event is no longer available. Nothing changed.";
                matches=matches.Where(x=>x.Ticks==cmd.Expected.At.Ticks).ToList();
            } else if(calendar && matches.Count==0) {
                var timed=Regex.Match(title,@"^(.+?) (?:from )?(today|tomorrow|day after tomorrow|monday|tuesday|wednesday|thursday|friday|saturday|sunday) at (.+)$",RegexOptions.IgnoreCase);
                DateTime target;string repeat,error;
                if(timed.Success && ScheduleTime.TryResolve(timed.Groups[2].Value+" at "+timed.Groups[3].Value,now,out target,out repeat,out error))
                    matches=all.Where(x=>x.Ticks==target.Ticks && string.Equals(x.Title,timed.Groups[1].Value,StringComparison.OrdinalIgnoreCase)).ToList();
            }
            string unchanged=edit?" Nothing changed.":" Nothing removed.";
            if(matches.Count==0)return "I couldn't find that exact name in your "+group+"."+unchanged;
            if(matches.Count>1)return "Several events have that name. Say the name followed by the day and time."+unchanged;
            var item=matches[0];
            if(edit)saved=item;
            if(!edit) {
                items.Remove(item);
                result="Removed "+title+" from your Shruti "+group+".";
            } else if(cmd.Kind=="calendar_rename") {
                string replacement=parts[1].Trim();
                if(replacement.Length<1 || replacement.Length>200 || Regex.IsMatch(replacement,@"[\p{Cc}]"))
                    return "Please use a shorter event title."+unchanged;
                if(all.Any(x=>x!=item && x.Ticks==item.Ticks && string.Equals(x.Title,replacement,StringComparison.OrdinalIgnoreCase)))
                    return "That title is already used at this time."+unchanged;
                item.Title=replacement;
                result="Renamed your Shruti event to "+replacement+" on "+Format(item.Ticks)+".";
            } else {
                DateTime due;string repeat,error;TimeSpan clock;
                if(ScheduleTime.TryClock(Regex.Replace(parts[1].ToLowerInvariant(),@"^at ",""),out clock))
                    due=new DateTime(item.Ticks).Date.Add(clock);
                else if(!ScheduleTime.TryResolve(parts[1],now,out due,out repeat,out error) || repeat!="")
                    return "Please give a single future time, like tomorrow at 4 PM."+unchanged;
                if(due<=now || TimeZoneInfo.Local.IsInvalidTime(due))return "That time isn't available. Choose a future time."+unchanged;
                if(item.Ticks==due.Ticks)return "That event is already scheduled for "+Format(item.Ticks)+".";
                var conflict=all.FirstOrDefault(x=>x!=item && Overlaps(x,due.Ticks));
                if(conflict!=null)return "That overlaps "+conflict.Title+" on "+Format(conflict.Ticks)+"."+unchanged;
                item.Ticks=due.Ticks;
                result="Moved "+item.Title+" to "+Format(item.Ticks)+" on your Shruti calendar.";
            }
        } else {
            long ticks=0;
            if(calendar) {
                DateTime due;string repeat,error;
                if(!ScheduleTime.TryResolve(parts[1],now,out due,out repeat,out error))return error;
                if(repeat.Length>0)return "Repeating events aren't supported. Try a recurring reminder.";
                ticks=due.Ticks;
            }
            if(matches.Any(x=>x.Ticks==ticks))return "That's already in your Shruti "+group+".";
            if(all.Count()>=100)return "Your "+group+" is full. Remove an item first.";
            saved=new Entry{Group=group,Title=title,Ticks=ticks};
            items.Add(saved);
            result=calendar?"Added "+title+" to your Shruti calendar for "+Format(ticks)+", for one hour.":"Saved "+title+" in your "+group+".";
        }
        Directory.CreateDirectory(root);
        string temp=path+"."+Guid.NewGuid().ToString("N");
        try {
            File.WriteAllBytes(temp,ProtectedData.Protect(Encoding.UTF8.GetBytes(json.Serialize(items)),null,DataProtectionScope.CurrentUser));
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        } finally {if(File.Exists(temp))File.Delete(temp);}
        if(saved!=null)cmd.Saved=calendar?new TaskContext.Item("calendar",saved.Title,new DateTime(saved.Ticks,DateTimeKind.Local)):new TaskContext.Item("list",group);
        return result;
    }
    static bool Overlaps(Entry item,long start) {return Math.Abs(item.Ticks-start)<TimeSpan.TicksPerHour;}
    static string Format(long ticks) {return new DateTime(ticks).ToString("dddd, d MMMM yyyy 'at' h:mm tt",CultureInfo.InvariantCulture);}
}
