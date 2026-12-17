using System;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Linq;

// Count up on a monotonic clock, independent of Windows time changes and countdowns.
internal sealed class VoiceStopwatch {
    readonly Func<TimeSpan> now;
    TimeSpan started, saved, split;
    bool running, initialized;
    int laps;
    readonly Queue<string> recent=new Queue<string>();
    internal VoiceStopwatch(Func<TimeSpan> clock=null) {
        var watch=System.Diagnostics.Stopwatch.StartNew();
        now=clock??(()=>watch.Elapsed);
    }
    internal static Command Parse(string input) {
        string s=Regex.Replace(input.ToLowerInvariant().TrimEnd('.','?','!'),@"[, ]+please$","").Replace("stop watch","stopwatch");
        var m=Regex.Match(s,@"^(start|pause|stop|resume|continue|reset|clear|check|read|show) (?:a |the |my )?stopwatch$");
        if(m.Success)return new Command("stopwatch",m.Groups[1].Value);
        if(Regex.IsMatch(s,@"^(?:lap|(?:mark|record|take) (?:a |another |the )?lap)(?: on (?:my |the )?stopwatch)?$"))return new Command("stopwatch","lap");
        if(Regex.IsMatch(s,@"^(?:(?:list|show|read|what are) (?:my |the )?(?:stopwatch )?laps|(?:what was |read )?(?:my |the )?last lap)(?: time)?$"))
            return new Command("stopwatch",s.Contains("last")?"last":"laps");
        if(Regex.IsMatch(s,@"^(?:stopwatch(?: status| time)?|(?:what(?:'s| is) (?:the )?time|how much time(?: is)?|what(?:'s| is)) on (?:my |the )?stopwatch|how long has (?:my |the )?stopwatch been running)$"))
            return new Command("stopwatch","check");
        return null;
    }
    static string Duration(TimeSpan elapsed) {
        var parts=new List<string>();
        int hours=(int)elapsed.TotalHours;
        if(hours>0)parts.Add(hours+(hours==1?" hour":" hours"));
        if(elapsed.Minutes>0)parts.Add(elapsed.Minutes+(elapsed.Minutes==1?" minute":" minutes"));
        int tenths=elapsed.Seconds*10+elapsed.Milliseconds/100;
        if(tenths>0||parts.Count==0)parts.Add((tenths/10.0).ToString("0.#",CultureInfo.InvariantCulture)+(tenths==10?" second":" seconds"));
        return string.Join(", ",parts);
    }
    internal string Execute(Command c) {
        var timestamp=now();
        var total=saved+(running?timestamp-started:TimeSpan.Zero);
        switch(c.Value) {
            case "start":case "resume":case "continue":
                if(running)return "The stopwatch is already running at "+Duration(total)+".";
                if(!initialized && c.Value!="start")return "No stopwatch to resume. Say start a stopwatch.";
                started=timestamp;running=true;
                if(initialized)return "Stopwatch resumed at "+Duration(saved)+".";
                initialized=true;return "Stopwatch started.";
            case "pause":case "stop":
                if(!running)return initialized?"The stopwatch is already paused at "+Duration(saved)+".":"No stopwatch is running.";
                saved=total;running=false;return "Stopwatch paused at "+Duration(total)+".";
            case "clear":case "reset":
                running=initialized=false;saved=split=TimeSpan.Zero;laps=0;recent.Clear();
                return "Stopwatch and laps reset.";
            case "lap":
                if(!running)return "Start or resume the stopwatch before marking a lap.";
                string lap="Lap "+(++laps)+" took "+Duration(total-split)+".";
                split=total;recent.Enqueue(lap);
                if(recent.Count>5)recent.Dequeue();
                return lap+" Total time, "+Duration(total)+".";
            case "last":case "laps":
                if(recent.Count==0)return "No laps recorded yet.";
                return c.Value=="last"?recent.Last():string.Join(" ",recent);
            default:
                if(!initialized)return "No stopwatch started yet.";
                return "Stopwatch "+(running?"running":"paused")+" at "+Duration(total)+".";
        }
    }
}

// Owned by the WinForms message loop. No model, network, or conversation lifetime dependency.
internal sealed class VoiceTimer
{
    readonly Func<DateTimeOffset> utcNow;
    sealed class Entry {internal string Name;internal DateTimeOffset? Deadline;internal TimeSpan Remaining;}
    readonly Dictionary<string,Entry> timers=new Dictionary<string,Entry>(StringComparer.OrdinalIgnoreCase);
    internal string LastExpiredName {get;private set;}
    internal VoiceTimer(Func<DateTimeOffset> utcNow) { this.utcNow=utcNow; }
    Entry focus;
    DateTimeOffset focusUntil;
    internal void ClearFocus(){focus=null;}
    void Focus(Entry entry){focus=entry;focusUntil=utcNow().AddMinutes(2);}
    static Command Duration(string kind,string text,string name="") {
        int seconds;
        string duration=Regex.Replace(text,@"(?<=\w)[-‑–](?=(?:second|minute|hour)s?\b)"," ");
        return QuantityFacts.TryTimerSeconds(duration,out seconds)
            ?new Command(kind,seconds.ToString(CultureInfo.InvariantCulture)+(name==""?"":"\n"+name))
            :new Command("timer_invalid","");
    }
    internal static Command Countdown(string input) {
        string text=input.ToLowerInvariant().TrimEnd('.','!','?');
        var m=Regex.Match(text,@"^(?:(?:give me|set|start) (?:a |an )?(?<d>.+?) count ?down|(?:start )?count(?:ing)? down (?:from|for) (?<d>.+)|(?:set|start) (?:a )?countdown for (?<d>.+)|remind me when (?<d>.+?) (?:is|are) (?:up|over))$");
        return m.Success?Duration("timer_start",m.Groups["d"].Value):null;
    }

    internal static Command Parse(string text)
    {
        string request=Regex.Replace(text,@"^(?:(?:please|(?:can|could|would) you)\s+)+","");
        if(Regex.IsMatch(request,@"^(?:do not|don't|never)\b"))return null;
        request=Regex.Replace(request,@"\s+please$","");
        request=Regex.Replace(request,@"^(?:actually|instead|no)[, ]+","");
        var follow=Regex.Match(request,@"^(pause|resume|continue|cancel|stop) (?:it|that timer)$");
        if(follow.Success) {
            string verb=follow.Groups[1].Value;
            return new Command("timer_follow_"+(verb=="continue"?"resume":verb=="stop"?"cancel":verb),"");
        }
        if(Regex.IsMatch(request,@"^(?:how (?:much )?longer(?: on it)?|how much time (?:is )?(?:left|remaining)(?: on it)?|how long (?:is )?left(?: on it)?)$"))
            return new Command("timer_follow_status","");
        var change=Regex.Match(request,@"^(?:make|change|reset|set) (?:it|that timer) (?:to |for )?(.+?)(?: instead)?$");
        if(change.Success && Regex.IsMatch(change.Groups[1].Value,@"\b(?:hours?|minutes?|seconds?)\b"))
            return Duration("timer_follow_change",change.Groups[1].Value);
        change=Regex.Match(request,@"^(?:change|reset|make) (?:my |the )?(?:(.+?) )?timer (?:to |for )?(.+)$");
        if(change.Success && (!change.Groups[1].Success || ValidName(change.Groups[1].Value)))
            return Duration("timer_change",change.Groups[2].Value,change.Groups[1].Value);
        if(Regex.IsMatch(request,@"^(?:cancel|stop) all (?:my |the )?timers$"))return new Command("timer_cancel_all","");
        if(Regex.IsMatch(request,@"^(?:list|show) (?:my |the )?timers$"))return new Command("timer_list","");
        var control=Regex.Match(request,@"^(?<action>cancel|stop|pause|resume) (?:my |the )?(?:timer (?:called|named) (?<name>.+)|(?<name>.+) timer)$");
        if(control.Success && ValidName(control.Groups["name"].Value.Trim())) {
            string action=control.Groups["action"].Value=="stop"?"cancel":control.Groups["action"].Value;
            string name=control.Groups["name"].Value.Trim();
            return ValidName(name)?new Command("timer_"+action,name):new Command("timer_invalid","");
        }
        var paused=Regex.Match(request,@"^(?<action>pause|resume) (?:my |the )?timer$");
        if(paused.Success)return new Command("timer_"+paused.Groups["action"].Value,"");
        var namedStatus=Regex.Match(request,@"^(?:how much time (?:is )?(?:left|remaining) (?:on|for)|how long (?:is )?left on) (?:my |the )?(?<name>.+?) timer$");
        if(namedStatus.Success && ValidName(namedStatus.Groups["name"].Value))return new Command("timer_status",namedStatus.Groups["name"].Value);
        if(Regex.IsMatch(request,@"^(?:cancel|stop) (?:my |the )?timer$"))return new Command("timer_cancel","");
        if(Regex.IsMatch(request,@"^(?:how much time (?:is )?left on (?:my |the )?timer|timer status)$"))return new Command("timer_status","");
        bool mentionsTimer=Regex.IsMatch(request,@"\btimers?\b");
        bool remaining=Regex.IsMatch(request,@"\b(?:left|remaining|remain|remains)\b");
        bool asksTime=Regex.IsMatch(request,@"\b(?:how|what|tell)\b") && Regex.IsMatch(request,@"\b(?:time|minutes?|seconds?|hours?)\b");
        if((remaining && (mentionsTimer || asksTime)) ||
           (mentionsTimer && Regex.IsMatch(request,@"^(?:have|has|did|is|are|was|were|do|does)\b")))
            return new Command("timer_status","");
        var named=Regex.Match(request,@"^(?:set|start) (?:a |my |the )?timer (?:for |of |to )?(?<duration>.+?) (?:called|named) (?<name>.+)$");
        if(!named.Success)named=Regex.Match(request,@"^(?:set|start) (?:a |my |the )?(?<name>.+?) timer (?:for |of |to )?(?<duration>.+)$");
        if(named.Success && ValidName(named.Groups["name"].Value.Trim())) {
            int namedSeconds;string name=named.Groups["name"].Value.Trim();
            return ValidName(name) && QuantityFacts.TryTimerSeconds(named.Groups["duration"].Value,out namedSeconds)
                ?new Command("timer_start",namedSeconds.ToString(CultureInfo.InvariantCulture)+"\n"+name):new Command("timer_invalid","");
        }
        var start=Regex.Match(request,@"^(?:set|start) (?:a |my |the )?timer(?:\s+(?:(?:for|of|to)\s+)?(?<duration>.+))?$");
        if(!start.Success)start=Regex.Match(request,@"^(?:set|start) (?:a |my |the )?(?<duration>.+?) timer$");
        if(!start.Success && !Regex.IsMatch(request,@"^(?:how|why|what|explain)\b")) {
            start=Regex.Match(request,@"\b(?:set|start) (?:a |my |the )?timer (?:for |of |to )?(?<duration>(?:\w+[ -])*?(?:seconds?|minutes?|hours?))(?:\s+please)?(?:[.!?]|$)");
        }
        if(!start.Success && mentionsTimer && Regex.IsMatch(request,@"\b(?:set|start)\b") &&
           !Regex.IsMatch(request,@"^(?:how|why|what|explain)\b")) {
            start=Regex.Match(request,@"\b(?:set|start)\s+(?:a |an |the |my )?timer\s+(?:for |of |to )?(?<duration>(?:\d+(?:\.\d+)?|[a-z -]+?)\s+(?:seconds?|minutes?|hours?))\b");
        }
        if(!start.Success)return mentionsTimer && !Regex.IsMatch(request,@"^(?:how (?:do|can|to)|why|what (?:is|does)|explain)\b")
            ?new Command("timer_clarify",""):null;
        string duration=Regex.Replace(start.Groups["duration"].Value,@"(?<=\w)-(?=(?:second|minute|hour)s?\b)"," ");
        int seconds;
        return QuantityFacts.TryTimerSeconds(duration,out seconds)
            ? new Command("timer_start",seconds.ToString(CultureInfo.InvariantCulture))
            : new Command("timer_invalid","");
    }

    internal string Execute(Command command, Action expired)
    {
        if(command.Kind=="timer_invalid" || command.Kind=="timer_clarify")ClearFocus();
        if(command.Kind=="timer_invalid")return "Use a duration from one second to twenty-four hours. For example, set a tea timer for five minutes, or set a timer for one minute and thirty seconds.";
        if(command.Kind=="timer_clarify")return "I could not understand that timer request. Say set a timer for one minute, how much time is left on my timer, or cancel my timer.";
        CheckExpiry(expired);
        bool contextual=command.Kind.StartsWith("timer_follow_",StringComparison.Ordinal);
        if(contextual && (focus==null || utcNow()>=focusUntil)) {
            ClearFocus();
            if(command.Kind=="timer_follow_status" && timers.Count==1)command=new Command("timer_status","");
            else return "Which timer do you mean? Say the timer name or ask me to list my timers.";
            contextual=false;
        }
        Entry target=contextual?focus:null;
        ClearFocus();
        if(contextual)command=new Command("timer_"+command.Kind.Substring("timer_follow_".Length),command.Value);
        if(command.Kind=="timer_cancel_all") {int count=timers.Count;timers.Clear();return count==0?"There is no timer running.":"All timers cancelled.";}
        if(command.Kind=="timer_list" || (target==null && command.Kind=="timer_status" && command.Value.Length==0 && timers.Count>1))return timers.Count==0?"There is no timer running.":string.Join(" ",timers.Values.Select(Status));
        if(command.Kind=="timer_start") {
            string[] parts=command.Value.Split(new[]{'\n'},2);int seconds;
            if(!int.TryParse(parts[0],NumberStyles.None,CultureInfo.InvariantCulture,out seconds) || seconds<1 || seconds>86400 || (parts.Length==2 && !ValidName(parts[1])))throw new InvalidOperationException("Invalid timer duration or name.");
            string name=parts.Length==2?parts[1]:"";
            if(timers.ContainsKey(name))return "A timer is already running"+(name.Length==0?"":" named "+name)+". Cancel it first to replace it, or choose a different name.";
            if(timers.Count>=20)return "You have twenty timers. Cancel one before adding another.";
            timers.Add(name,new Entry{Name=name,Deadline=utcNow().AddSeconds(seconds)});
            Focus(timers[name]);
            return (name.Length==0?"Timer":name+" timer")+" set for "+Describe(seconds)+".";
        }
        Entry entry;
        int replacement=0;
        if(command.Kind=="timer_change") {
            var change=command.Value.Split('\n');
            if(!int.TryParse(change[0],out replacement) || replacement<1 || replacement>86400)return "Please give a valid timer duration.";
            command=new Command("timer_change",change.Length>1?change[1]:"");
        }
        if(target!=null)entry=target;
        else if(command.Value.Length==0) {
            if(timers.Count==0)return "There is no timer running.";
            if(timers.Count>1)return "You have several timers. Say the timer name, for example cancel my tea timer, or say list my timers.";
            entry=timers.Values.Single();
        } else if(!timers.TryGetValue(command.Value,out entry))return "There is no timer named "+command.Value+".";
        if(command.Kind!="timer_cancel")Focus(entry);
        switch(command.Kind)
        {
            case "timer_change":
                if(entry.Deadline.HasValue)entry.Deadline=utcNow().AddSeconds(replacement);
                else entry.Remaining=TimeSpan.FromSeconds(replacement);
                return "Updated. "+Status(entry);
            case "timer_status":
                return Status(entry);
            case "timer_cancel":
                timers.Remove(entry.Name);return entry.Name.Length==0?"Timer cancelled.":entry.Name+" timer cancelled.";
            case "timer_pause":
                if(!entry.Deadline.HasValue)return "That timer is already paused.";
                entry.Remaining=entry.Deadline.Value-utcNow();entry.Deadline=null;return "Timer paused. "+Status(entry);
            case "timer_resume":
                if(entry.Deadline.HasValue)return "That timer is already running.";
                entry.Deadline=utcNow().Add(entry.Remaining);return "Timer resumed. "+Status(entry);
            default: throw new InvalidOperationException("Unknown timer action.");
        }
    }

    internal void CheckExpiry(Action expired)
    {
        DateTimeOffset current=utcNow();
        var due=timers.Values.Where(e=>e.Deadline.HasValue && current>=e.Deadline.Value).ToList();
        foreach(var entry in due){if(entry==focus)ClearFocus();timers.Remove(entry.Name);}
        foreach(var entry in due){LastExpiredName=entry.Name;expired();}
    }

    static bool ValidName(string name){return name.Length>0 && name.Length<=40 && Regex.IsMatch(name,@"^[\p{L}][\p{L} '-]*$") && !Regex.IsMatch(name,@"^(?:all|my|the|a|an)$");}
    string Status(Entry entry) {
        int seconds=Math.Max(1,(int)Math.Ceiling((entry.Deadline.HasValue?entry.Deadline.Value-utcNow():entry.Remaining).TotalSeconds));
        return Describe(seconds)+" left on your "+(entry.Name.Length==0?"":entry.Name+" ")+"timer"+(entry.Deadline.HasValue?".":" (paused).");
    }

    static string Describe(int seconds)
    {
        var parts=new System.Collections.Generic.List<string>();
        if(seconds>=3600)parts.Add(Unit(seconds/3600,"hour"));
        if(seconds%3600>=60)parts.Add(Unit(seconds%3600/60,"minute"));
        if(seconds%60!=0)parts.Add(Unit(seconds%60,"second"));
        return string.Join(" and ",parts);
    }

    static string Unit(int amount,string unit) { return amount+" "+unit+(amount==1?"":"s"); }
}
