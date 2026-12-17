using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Web.Script.Serialization;

// A closed vocabulary: saved text is never fed back to the general action parser.
internal static class Routines {
    const string Name=@"[\p{L}0-9][\p{L}0-9 '-]{0,39}";
    const string Help="Try create a routine called campus with weather in Pune then calendar then news. Use up to six steps.";
    internal static Command Parse(string input) {
        string s=input.TrimEnd('.','!','?').ToLowerInvariant();
        // Split only action-led requests. Never split dictated messages, saved
        // routines, song titles starting with "play", or the "and" in a duration.
        if(Regex.IsMatch(s,@"^(?:(?:set|start) (?:a |my |the )?(?:[\w-]+ ){0,5}timer\b|open (?:the )?(?:calculator|notepad)\b)") &&
            SplitActions(s).Length>1)return new Command("routine_actions",s);
        if(s=="list routines" || s=="list my routines" || s=="show my routines")return new Command("routine_list","");
        var m=Regex.Match(s,@"^(?:good morning|(?:start |run )?(?:my )?morning routine)(?: in ([\p{L} .'-]{2,50}?))?(?:,? (?:and|then) play (.{1,120}))?$");
        if(m.Success) {
            if(Regex.IsMatch(m.Groups[1].Value,@"\b(?:then|play|and)\b"))return new Command("routine_help","");
            return new Command("routine_morning",m.Groups[1].Value+"\n"+m.Groups[2].Value);
        }
        if(Regex.IsMatch(s,@"^(?:good ?night|(?:start |run )?(?:my )?(?:night|bedtime|good night) routine)$"))return new Command("routine_night","");
        if(Regex.IsMatch(s,@"^(?:(?:start|run|activate|turn on) )?(?:my )?study (?:mode|routine)$"))return new Command("routine_study","");
        m=Regex.Match(s,@"^(?:save|create|make) (?:a )?routine (?:called |named )?("+Name+@") with (.+)$");
        if(m.Success)return new Command("routine_save",m.Groups[1].Value.Trim()+"\n"+m.Groups[2].Value);
        m=Regex.Match(s,@"^(run|start|forget|remove|delete|show) (?:my |the )?routine (?:called |named )?("+Name+@")$");
        if(m.Success)return new Command("routine_"+m.Groups[1].Value,m.Groups[2].Value.Trim());
        return Regex.IsMatch(s,@"^(?:save|create|make|run|start) (?:a |my )?routine\b")?new Command("routine_help",""):null;
    }
    static string[] SplitActions(string text) {
        // Whisper sometimes omits both punctuation and "then" before open.
        return Regex.Split(text,@"(?:[,.;!]\s*|\s+)(?:(?:and then|and|then)\s+)?(?:please\s+)?(?=(?:open|play|set|start|send|call|email|delete|remove|install|run|close)\b)");
    }
    static Command[] PlanActions(string text) {
        string[] pieces=SplitActions(text);
        if(pieces.Length<2 || pieces.Length>4)return null;
        var plan=new List<Command>();
        foreach(string raw in pieces) {
            string step=raw.Trim();
            Command action=null;
            if(Regex.IsMatch(step,@"^open (?:the )?calculator$"))action=new Command("app","calc.exe");
            else if(Regex.IsMatch(step,@"^open (?:the )?notepad$"))action=new Command("app","notepad.exe");
            else if(Regex.IsMatch(step,@"^(?:set|start) (?:a |my |the )?(?:timer (?:for |of |to )?.+|.+ timer(?: for .+)?)$")) {
                action=VoiceTimer.Parse(step);
                if(action==null || action.Kind!="timer_start")return null;
            } else if(step.StartsWith("play ") && plan.Count==pieces.Length-1) {
                action=MusicSkill.Parse(step);
                if(action==null || (action.Kind!="music" && action.Kind!="daily_media"))return null;
            }
            if(action==null || plan.Any(a=>a.Kind==action.Kind && (a.Kind!="app" || a.Value==action.Value)))return null;
            plan.Add(action);
        }
        return plan.ToArray();
    }
    static async Task<string> RunActions(string text,Func<Command,string> local,
        Func<Command,CancellationToken,Task<string>> execute,Action<Command> queueMusic,CancellationToken token) {
        var plan=PlanActions(text);
        if(plan==null)return "I couldn't verify the whole request, so I didn't start it. Try one timer, Calculator or Notepad, and music last.";
        var results=new List<string>();
        foreach(var action in plan) {
            token.ThrowIfCancellationRequested();
            if(action.Kind=="timer_start")results.Add(local(action));
            else if(action.Kind=="app")results.Add(await execute(action,token));
            else {
                queueMusic(action);
                results.Add("I'll try the music next.");
            }
        }
        return string.Join(" ",results);
    }
    static string[] Steps(string text) {
        var steps=Regex.Split(text,@",? (?:and )?then ").Select(x=>x.Trim(' ','.',',')).ToArray();
        if(steps.Length>6 || steps.Distinct().Count()!=steps.Length)return null;
        for(int i=0;i<steps.Length;i++) {
            if(Regex.IsMatch(steps[i],@"^(?:date|time|news|headlines|calendar|agenda|tomorrow's calendar|reminders|alarms|to-do list|to do list|todo list|shopping list|study timer|weather(?: in [\p{L} .'-]{2,50})?)$"))continue;
            if(i==steps.Length-1 && Regex.IsMatch(steps[i],@"^play [^\p{Cc}]{1,120}$"))continue;
            return null;
        }
        return steps;
    }
    static Dictionary<string,string> Read(string path) {
        if(!File.Exists(path))return new Dictionary<string,string>();
        var bytes=ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser);
        return new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(Encoding.UTF8.GetString(bytes));
    }
    static void Write(string path,Dictionary<string,string> data) {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string tmp=path+"."+Guid.NewGuid().ToString("N");
        var bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(data));
        try {
            File.WriteAllBytes(tmp,ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser));
            if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
        } finally {if(File.Exists(tmp))File.Delete(tmp);}
    }
    internal static async Task<string> Run(Command c,string root,Func<Command,string> local,
        Func<Command,CancellationToken,Task<string>> online,Action<Command> queueMusic,CancellationToken token) {
        token.ThrowIfCancellationRequested();
        if(c.Kind=="routine_actions")return await RunActions(c.Value,local,online,queueMusic,token);
        string greeting="",plan;
        var parts=c.Value.Split('\n');
        string name=parts[0];
        switch(c.Kind) {
            case "routine_morning":
                greeting="Good morning!";
                plan="date then weather then calendar then reminders then news";
                if(parts[1]!="") {
                    if(Regex.IsMatch(parts[1],@"\bthen\b"))return Help;
                    plan+=" then play "+parts[1];
                }
                break;
            case "routine_night":greeting="Good night!";plan="alarms then tomorrow's calendar";break;
            case "routine_study":greeting="Study mode.";plan="study timer then to-do list";break;
            case "routine_help":return Help;
            default:
                string path=Path.Combine(root,"routines.bin");
                try {
                    var data=Read(path);
                    if(c.Kind=="routine_list")return "Built in: good morning, study mode and good night."+
                        (data.Count==0?"":" Saved routines: "+string.Join(", ",data.Keys)+".");
                    if(c.Kind=="routine_save") {
                        if(data.ContainsKey(name))return "That name is taken. Use a different name or forget the old routine first.";
                        if(data.Count>=30)return "You already have 30 saved routines.";
                        if(Steps(parts[1])==null)return Help;
                        data.Add(name,parts[1]);Write(path,data);
                        return "Saved "+name+". Say run routine "+name+" to start it.";
                    }
                    if(!data.TryGetValue(name,out plan))return "I couldn't find that routine. Say list my routines.";
                    if(c.Kind=="routine_show")return name+": "+plan+".";
                    if(c.Kind=="routine_forget" || c.Kind=="routine_delete" || c.Kind=="routine_remove") {
                        data.Remove(name);Write(path,data);return "Removed the routine "+name+".";
                    }
                    if(c.Kind!="routine_start" && c.Kind!="routine_run")return Help;
                } catch(Exception){return "I couldn't read or save your local routines.";}
                break;
        }
        var steps=Steps(plan);
        if(steps==null)return Help;
        var replies=new List<string>();
        if(greeting!="")replies.Add(greeting);
        foreach(string step in steps) {
            token.ThrowIfCancellationRequested();
            string reply;
            try {
                switch(step) {
                    case "date":reply="Today is "+DateTime.Now.ToString("dddd, d MMMM",System.Globalization.CultureInfo.InvariantCulture)+".";break;
                    case "time":reply="It's "+DateTime.Now.ToString("h:mm tt")+".";break;
                    case "calendar":case "agenda":case "tomorrow's calendar":
                        reply=local(new Command("calendar_list",step.StartsWith("tomorrow")?"tomorrow":"today"));break;
                    case "alarms":reply=local(new Command("alarm_list",""));break;
                    case "reminders":reply=local(new Command("reminder_today",""));break;
                    case "study timer":reply=local(new Command("timer_start","1500\nstudy"));break;
                    case "to do list":case "todo list":case "to-do list":case "shopping list":
                        reply=local(new Command("local_list",step=="shopping list"?step:"to-do list"));break;
                    case "news":case "headlines":reply=await online(new Command("daily_news",""),token);break;
                    default:
                        if(step.StartsWith("play ")) {
                            queueMusic(MusicSkill.Parse(step));
                            reply="I'll try the music after this briefing unless you interrupt.";
                        } else reply=await online(new Command("weather_today",step=="weather"?(c.Kind=="routine_morning" && name!=""?name:"nashik"):step.Substring(11)),token);
                        break;
                }
            } catch(OperationCanceledException){throw;}
            catch(Exception){reply="I couldn't complete the "+step+" step.";}
            replies.Add(reply.Length>480?reply.Substring(0,477)+"...":reply);
        }
        token.ThrowIfCancellationRequested();
        return string.Join(" ",replies);
    }
}
