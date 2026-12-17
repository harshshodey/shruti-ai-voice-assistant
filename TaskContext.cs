using System;
using System.Globalization;
using System.Text.RegularExpressions;

// A single short-lived reference per window. No previous answer is ever parsed as an action.
internal sealed class TaskContext {
    internal sealed class Item {
        internal readonly string Kind, Name;
        internal readonly DateTime At;
        internal readonly bool Recurring;
        internal StudyQuiz Quiz;
        internal int Chapter;
        internal string DocumentDraft,DocumentFormat;
        internal Item(string kind,string name="",DateTime at=default(DateTime),bool recurring=false) {
            Kind=kind;Name=name;At=at;Recurring=recurring;
        }
    }
    readonly Func<DateTimeOffset> now;
    internal readonly ExamSimulator Exam=new ExamSimulator();
    internal readonly MathTutor Maths;
    internal readonly CodingTutor Coding;
    Item recent;
    DateTimeOffset until;
    internal TaskContext(Func<DateTimeOffset> clock){now=clock;Maths=new MathTutor(Exam,clock);Coding=new CodingTutor(clock);}
    void Remember(Item item){recent=item;until=now().AddSeconds(item!=null && item.Kind=="downloads"?60:item!=null && (item.Kind=="browser_close"||item.Kind=="radio_off"||item.Kind=="quiz_clear"||item.Kind=="plan_clear")?30:120);}
    internal void Announce(string text) {
        const string prefix="Here is your reminder: ";
        Remember(text.StartsWith(prefix,StringComparison.Ordinal) ? new Item("due",text.Substring(prefix.Length).TrimEnd('.')) : null);
    }
    internal void Complete(Command c,string answer) {
        if(c.Kind=="context_repeat")return;
        Item item=c.Saved;
        if(c.Kind=="daily_maps" && answer.StartsWith("I requested directions"))item=new Item("route",c.Value);
        if(((c.Kind=="daily_news" || c.Kind=="daily_morning") && answer.Contains("headlines from Google News")) || c.Kind=="daily_news_more")item=new Item("news");
        if((c.Kind=="music" || c.Kind=="daily_media") && Regex.IsMatch(answer,@"^(Playing|Paused)\b"))item=new Item("media");
        if(c.Kind=="weather_today" || c.Kind=="weather_tomorrow")item=new Item("weather",c.Value);
        if(c.Kind=="calendar_list" || c.Kind=="calendar_next")item=new Item("agenda");
        if(c.Kind=="local_list")item=new Item("list",c.Value);
        Remember(item);
    }
    static Command Help(string s){return new Command("context_help",s);}
    internal Command Resolve(string input,string previousAnswer=null) {
        var item=now()<until?recent:null;
        string raw=Command.Clean(input).TrimEnd('.','!','?');
        if(Exam.Active)return new Command("exam_answer",raw);
        string text=Regex.Replace(raw.ToLowerInvariant(),@"^(?:actually|instead)[, ]+|[, ]+please$","");
        if(item!=null && item.Quiz!=null)
            return new Command("pdf_answer",text){Expected=item};
        if(Regex.IsMatch(text,@"^(?:repeat (?:that|your (?:answer|last answer|last response))|say (?:it|that) again|what did you (?:just )?say)$"))
            return now()<until && !string.IsNullOrWhiteSpace(previousAnswer)
                ?new Command("context_repeat",previousAnswer):Help("I don't have a recent answer to repeat.");
        recent=null; // An unrelated, failed or interrupted command cannot leave a stale target.
        until=DateTimeOffset.MinValue;
        string kind=item==null?"":item.Kind;
        if(kind=="family_name"){
            var family=PersonalMemory.FollowUp(item.Name,raw);
            if(family!=null)return family;
        }
        var coding=Coding.Resolve(raw);
        if(coding!=null){Maths.End();return coding;}
        var maths=Maths.Resolve(raw);
        if(maths!=null)return maths;
        var exam=ExamSimulator.Parse(raw);
        if(exam!=null)return exam;
        var document=DocumentCreator.Parse(raw,item);
        if(document!=null)return document;
        var workspace=StudyWorkspace.Parse(raw);
        if(workspace!=null)return workspace;
        var screen=ScreenReader.Parse(raw);
        if(screen!=null)return screen;
        var browser=BrowserControls.Parse(raw);
        if(browser!=null){
            if(browser.Kind=="browser_confirm" && kind=="browser_close")browser.Expected=item;
            return browser;
        }
        var desktop=DesktopProductivity.Parse(text);
        if(desktop!=null){
            if(desktop.Kind=="desktop_confirm" && kind=="downloads")desktop.Expected=item;
            if(desktop.Kind=="desktop_pdfs" && kind=="download_folder")desktop.Expected=item;
            return desktop;
        }
        if(text=="confirm clear study plan" && kind=="plan_clear")return new Command("plan_confirmed","");
        var plan=StudyPlanner.Parse(text);
        if(plan!=null)return plan;
        if(text=="confirm clear quiz history" && kind=="quiz_clear")return new Command("pdf_clear_confirmed","");
        if(kind=="files"||kind=="pdf"){
            var study=PdfStudy.Parse(text,item);
            if(study!=null)return study;
            var pick=LocalFiles.Choose(text,item);
            if(pick!=null)return pick;
        }
        if(Regex.IsMatch(text,@"^confirm[, ]+(?:(?:wi[ ‐‑-]?fi|bluetooth) off|turn off (?:wi[ ‐‑-]?fi|bluetooth))$")) {
            string radio=text.Contains("bluetooth")?"Bluetooth":"WiFi";
            return kind=="radio_off" && item.Name==radio ? new Command("windows_off",radio)
                : Help("No matching switch request is waiting. Nothing changed.");
        }
        if(kind=="radio_off" && Regex.IsMatch(text,@"^(?:cancel|no|never mind|cancel it|yes|confirm|okay)$"))return Help("I left the connection unchanged.");
        if(kind=="alarm" || kind=="alarms") {
            if(Regex.IsMatch(text,@"^(?:cancel|delete|remove|clear) (?:them all|all of them)$"))
                return new Command(kind=="alarm"?"alarm_cancel":"alarm_clear",""){Expected=item};
            if(Regex.IsMatch(text,@"^(?:cancel|delete|remove) (?:it|that|that one|that alarm)$"))
                return kind=="alarm"?new Command("alarm_cancel",""){Expected=item}:Help("Please say which alarm to cancel, or say cancel all my alarms.");
        }
        if(kind=="news" && Regex.IsMatch(text,@"^(?:open|read|tell me more about) (?:the )?(?:first|second|third) one$"))
            return Everyday.Parse(text.Substring(0,text.Length-3)+"headline");
        if(kind=="route") {
            var mode=Regex.Match(text,@"^(?:what about |how about |go |take me |change (?:it|that) to )?(?:by |on )?(car|foot|walking|driving|bus|train|public transport|bicycle|cycling|scooter)(?: instead)?$");
            if(mode.Success) {
                var route=item.Name.Split('\n');
                return new Command("daily_maps",(route.Length==1?"\n"+route[0]:route[0]+"\n"+route[1])+"\n"+Everyday.TravelMode(mode.Groups[1].Value));
            }
        }
        if(Regex.IsMatch(text,@"^(?:play another(?: one| song| track)?|skip it|play the next one|another song)$"))
            return new Command("daily_media","next");
        if(kind=="media") {
            if(text=="pause it" || text=="stop it")return new Command("daily_media","pause");
            if(text=="resume it" || text=="continue it")return new Command("daily_media","play");
            if(text=="another one" || text=="next one")return new Command("daily_media","next");
            if(text=="previous one")return new Command("daily_media","previous");
        }
        var day=Regex.Match(text,@"^(?:and |what about |how about |show me |for )?(today|tomorrow|day after tomorrow)(?: instead)?$");
        if(day.Success) {
            string d=day.Groups[1].Value;
            if(kind=="weather")return d=="day after tomorrow"?Help("I can check today or tomorrow."):new Command("weather_"+d,item.Name);
            if(kind=="agenda" || kind=="calendar")return new Command("calendar_list",d);
        }
        if(kind=="list") {
            if(text=="read it back" || text=="read it" || text=="show it")return new Command("local_list",item.Name);
            var add=Regex.Match(raw,@"^(?:and |also )?add (.+?) (?:to (?:it|that list)|too|as well)$",RegexOptions.IgnoreCase);
            if(add.Success && !Regex.IsMatch(add.Groups[1].Value,@"\bto (my|the|a)\b",RegexOptions.IgnoreCase))
                return new Command("local_add",item.Name+"\n"+add.Groups[1].Value);
        }
        var again=Regex.Match(text,@"^(?:remind me (?:about (?:it|that) )?again|snooze (?:it|that)) (?:in |for )?(.+)$");
        if(again.Success) {
            if(kind!="reminder" && kind!="due")return Help("Which reminder? Please say the task and when to remind you.");
            if(text.StartsWith("snooze ") && kind!="due")return Help("You can snooze a reminder when it comes due. Nothing changed.");
            int seconds;
            if(!QuantityFacts.TryTimerSeconds(Regex.Replace(again.Groups[1].Value,@"^(?:an?|one) ","1 "),out seconds) || seconds<1 || seconds>86400)
                return Help("Please use a delay between one second and 24 hours.");
            return new Command("reminder_again",seconds.ToString(CultureInfo.InvariantCulture)){Expected=item};
        }
        var move=Regex.Match(text,@"^(?:change|move|reschedule|shift|make) (?:that|it) (?:to |for )?(.+?)(?: instead)?$");
        if(move.Success && Regex.IsMatch(move.Groups[1].Value,@"\b(?:hours?|minutes?|seconds?)\b") && Regex.IsMatch(text,@"^(move|shift|reschedule) "))
            return Help("Please give a day or clock time. Nothing changed.");
        if(move.Success && !Regex.IsMatch(move.Groups[1].Value,@"\b(?:hours?|minutes?|seconds?)\b")) {
            if(kind!="calendar" && kind!="reminder" && kind!="alarm") {
                if(Regex.IsMatch(text,@"^(change|move|reschedule|shift) ") || Regex.IsMatch(text,@"\b(?:today|tomorrow|am|pm)\b"))
                    return Help("Please name the alarm, reminder or event you want to change. Nothing changed.");
                return Command.Parse(input);
            }
            string when=move.Groups[1].Value;
            if(Regex.IsMatch(when,@"^(?:alarm|reminder|event) ") && !when.StartsWith((kind=="calendar"?"event":kind)+" "))
                return Help("That isn't the last item we discussed. Please name it. Nothing changed.");
            when=Regex.Replace(when,@"^(?:alarm|reminder|event) (?:to |for )?","");
            if(item.Recurring)return Help("That repeats. Please specify a new schedule explicitly. Nothing changed.");
            if(item.At<=now().LocalDateTime)return Help("That time has passed. Please set a new one.");
            if(Regex.IsMatch(when,@"^(?:today|tomorrow|day after tomorrow|(?:next )?(?:"+ScheduleTime.Days+@")|\d{1,2}(?:st|nd|rd|th)? (?:of )?[a-z]{3,}(?: \d{4})?)$"))
                when+=" at "+item.At.ToString("HH:mm",CultureInfo.InvariantCulture);
            TimeSpan clock;
            if(ScheduleTime.TryClock(Regex.Replace(when,@"^at ",""),out clock))
                when=item.At.ToString("d MMMM yyyy",CultureInfo.InvariantCulture)+" at "+when.Replace("at ","");
            return new Command(kind+"_move",kind=="calendar"?item.Name+"\n"+when:when){Expected=item};
        }
        return Command.Parse(input);
    }
}
