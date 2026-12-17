using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

// Only offer actions supported by the original words. Neither command names nor
// arguments are copied from generated text. No browser, contacts or shell access.
internal sealed class LocalIntent {
    readonly Dictionary<string,Command> choices=new Dictionary<string,Command>(StringComparer.Ordinal);
    readonly string text,example;
    LocalIntent(string text,string example){this.text=text;this.example=example;}
    internal static bool Candidate(Command parsed) {
        return parsed.Kind=="unknown" || parsed.Kind=="alarm_help" || parsed.Kind=="timer_clarify";
    }
    internal static LocalIntent Prepare(string input) {
        string t=Regex.Replace(Command.Clean(input).ToLowerInvariant().TrimEnd('.','!','?'),@"[, ]+please$","");
        if(t.Length>160 || Regex.IsMatch(t,@"[;""\r\n]|\b(?:how (?:do|can|would|should|to)|explain|teach|example|suppose|imagine|if|instead of|unless|ignore|pretend|quote|message|email|whatsapp|call|send|say|write|translate|search|google)\b"))return null;
        if(Regex.IsMatch(t,@"^(?:why|what (?:is|are) (?:a |an )?|what does|how (?:does|is|are)|define)\b") &&
           !Regex.IsMatch(t,@"^what (?:is|are) (?:my|the|on my)\b"))return null;
        LocalIntent plan;
        if(Regex.IsMatch(t,@"\balarms?\b")) {
            plan=new LocalIntent(t,"list my alarms, or cancel all my alarms");
            // Scope must be universal and unqualified. An exception, date, person,
            // second instruction or transcription error disqualifies a bulk change.
            const string all=@"(?:all (?:of )?(?:my |the )?(?:saved |scheduled |active )?alarms|(?:each and every|every) (?:single )?alarm|(?:my |the )?(?:whole|entire) alarm list)";
            if(Regex.IsMatch(t,@"^(?:get rid of|wipe|empty|clear|remove|delete|cancel|erase) "+all+@"(?: (?:that |which )?i(?:'ve| have)? (?:created|set|saved|scheduled))?$") ||
               Regex.IsMatch(t,@"^i (?:don't|do not) (?:need|want) (?:any|my|any of my) alarms (?:anymore|any more|any longer)$|^i no longer (?:need|want) (?:my|any) alarms$"))
                plan.choices.Add("clear",new Command("alarm_clear",""));
            else if(!Regex.IsMatch(t,@"\b(?:cancel|remove|delete|clear|erase|stop|except|change|set up|create|disable|turn off|wake me|not|don't)\b"))
                plan.choices.Add("list",new Command("alarm_list",""));
            return plan;
        }
        if(Regex.IsMatch(t,@"\b(?:never|don't|do not|not|except|without|delete|cancel|remove|clear|forget)\b"))return null;
        var duration=Regex.Match(t,@"^(?:give me|put|start|begin|run|set|i need|i want) (?:a |an )?(?:timer (?:lasting |of |for )?)?(.+?)(?: on (?:the |my )?clock| on (?:the |my |a )?timer| timer| countdown| worth of time)$");
        if(duration.Success) {
            int seconds;
            plan=new LocalIntent(t,"set a timer for five minutes");
            string time=Regex.Replace(duration.Groups[1].Value,@"(?<=\w)-(?=\w)"," ");
            if(QuantityFacts.TryTimerSeconds(time,out seconds) && seconds>=1 && seconds<=86400)
                plan.choices.Add("start",new Command("timer_start",seconds.ToString(CultureInfo.InvariantCulture)));
            return plan;
        }
        if(Regex.IsMatch(t,@"^(?:what|which|when|how many|how much|is|are|do i|have i|read|check|give me|show|list|tell|let me|any|remind me what)\b")) {
            if(Regex.IsMatch(t,@"\b(?:calendar|appointments?|events?|meetings?|agenda|schedule)\b")) {
                plan=new LocalIntent(t,"show my calendar tomorrow");
                var date=Regex.Matches(t,@"\b(?:day after tomorrow|today|tomorrow)\b");
                if(date.Count>1 || Regex.IsMatch(t,@"\b(?:week|month|year|yesterday|"+ScheduleTime.Days+@"|move|change|schedule a|add|free|available)\b"))return plan;
                if(Regex.IsMatch(t,@"\b(?:next|upcoming|soonest|first)\b") && date.Count==0)
                    plan.choices.Add("next",new Command("calendar_next",""));
                plan.choices.Add("list",new Command("calendar_list",date.Count==0?"":date[0].Value));
                return plan;
            }
            if(Regex.IsMatch(t,@"\b(?:timers?|countdowns?)\b"))return Read(t,"list my timers","timer_list");
            if(Regex.IsMatch(t,@"\breminders?\b"))return Read(t,"list my reminders","reminder_list");
            if(Regex.IsMatch(t,@"\b(?:battery|charge)\b") && !Regex.IsMatch(t,@"\b(?:phone|tablet|watch|car|cost|fee)\b"))return Read(t,"check my battery","daily_battery");
            if(Regex.IsMatch(t,@"\b(?:shopping list|grocery list|groceries)\b"))return Read(t,"read my shopping list","local_list","shopping list");
            if(Regex.IsMatch(t,@"\b(?:to-do list|to do list|todo list)\b"))return Read(t,"read my to-do list","local_list","to-do list");
            if(Regex.IsMatch(t,@"\bmy notes\b"))return Read(t,"read my notes","local_list","notes");
        }
        return null;
    }
    static LocalIntent Read(string text,string example,string kind,string value="") {
        var plan=new LocalIntent(text,example);
        plan.choices.Add("list",new Command(kind,value));return plan;
    }
    internal async Task<Command> Resolve(Func<string,string,CancellationToken,Task<string>> classify,CancellationToken token) {
        token.ThrowIfCancellationRequested();
        if(choices.Count>0) {
            try {
                string label=await classify(text,string.Join(", ",choices.Keys)+", none",token);
                token.ThrowIfCancellationRequested();
                Command action;
                if(label!=null && choices.TryGetValue(label,out action))return action;
            } catch(OperationCanceledException){token.ThrowIfCancellationRequested();}
              catch(HttpRequestException){SessionLog.Write("intent=local_unavailable");}
              catch(InvalidOperationException){SessionLog.Write("intent=local_invalid");}
              catch(System.ComponentModel.Win32Exception){SessionLog.Write("intent=local_start_failed");}
        }
        token.ThrowIfCancellationRequested();
        return new Command("context_help","I couldn't verify that request. Nothing changed. Try saying "+example+".");
    }
}
