using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Shruti AI Voice Assistant")]
[assembly: System.Reflection.AssemblyProduct("Shruti AI Voice Assistant")]
[assembly: System.Reflection.AssemblyDescription("Shruti AI Voice Assistant")]
[assembly: System.Reflection.AssemblyInformationalVersion("1.0.0-rc.3")]

public class Command
{
    public string Kind, Value;
    internal string ScreenRegion,ScreenQuestion;
    internal int StudyChapter;
    internal int SourcePage;
    internal bool FamilyContact;
    internal TaskContext.Item Expected, Saved;
    public Command(string kind, string value) { Kind = kind; Value = value; }
    internal static string Clean(string input)
    {
        string text=System.Text.RegularExpressions.Regex.Replace(input.Trim(),"[\u2018\u2019]","'");
        text=System.Text.RegularExpressions.Regex.Replace(text,@"\s+"," ");
        // The buffered transcript can contain repeated greetings. Strip only the
        // leading sequence, never a negation or words inside the message.
        text=System.Text.RegularExpressions.Regex.Replace(text,@"^(?:(?:(?:hey|hello|hi|okay|ok)[,\s]+)?(?:shruti|salashruti|okishruti|okshruti|okayshruti)\b[ ,:;.!?-]*)+","",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        text=System.Text.RegularExpressions.Regex.Replace(text,@"^(?:(?:please|can you|could you|would you|will you|i want you to|i would like you to)[,\s]+)+","",System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
        return text;
    }
    public static Command Parse(string input) {
        string text=Clean(input);
        var coding=CodingTutor.Parse(text);
        if(coding!=null)return coding;
        var maths=MathTutor.Parse(text);
        if(maths!=null)return maths;
        var examRequest=ExamSimulator.Parse(text);
        if(examRequest!=null)return examRequest;
        var documentRequest=DocumentCreator.Parse(text);
        if(documentRequest!=null)return documentRequest;
        var workspaceRequest=StudyWorkspace.Parse(text);
        if(workspaceRequest!=null)return workspaceRequest;
        var screenRequest=ScreenReader.Parse(text);
        if(screenRequest!=null)return screenRequest;
        var browserRequest=BrowserControls.Parse(text);
        if(browserRequest!=null)return browserRequest;
        var desktopRequest=DesktopProductivity.Parse(text);
        if(desktopRequest!=null)return desktopRequest;
        var plannerRequest=StudyPlanner.Parse(text);
        if(plannerRequest!=null)return plannerRequest;
        var stopwatch=VoiceStopwatch.Parse(text);
        if(stopwatch!=null)return stopwatch;
        var inbox=Inbox.Parse(text);
        if(inbox!=null)return inbox;
        var pdf=PdfStudy.Parse(text);
        if(pdf!=null)return pdf;
        var fileRequest=LocalFiles.Parse(text);
        if(fileRequest!=null)return fileRequest;
        var web=WebResearch.Parse(text);
        if(web!=null)return web;
        var direct=Messaging.Parse(text) ?? Routines.Parse(text) ?? Organizer.Parse(text.TrimEnd('.', '!', '?')) ?? Everyday.Parse(text);
        if(direct!=null)return direct;
        var windows=WindowsControls.Parse(text);
        if(windows!=null)return windows;
        var alarm=LocalAlarms.Parse(text.TrimEnd('.', '!', '?'));
        if(alarm!=null)return alarm;
        var calendar=CalendarSkill.Parse(text.TrimEnd('.', '!', '?'));
        if(calendar!=null)return calendar;
        var countdown=VoiceTimer.Countdown(text);
        if(countdown!=null)return countdown;
        var reminder=LocalReminders.Parse(text.TrimEnd('.', '!', '?'));
        if(reminder!=null)return reminder;
        var memory=PersonalMemory.Parse(text);
        if(memory!=null)return memory;
        string lower=text.ToLowerInvariant().TrimEnd('.', '!', '?');
        if(System.Text.RegularExpressions.Regex.IsMatch(lower,@"^(?:(?:what's|what is|check|tell me|show) )?(?:(?:my|the) )?(?:laptop )?battery(?: level| status| percentage| charge)?$|^how much battery (?:do i have left|is left)$"))
            return new Command("daily_battery","");
        if(System.Text.RegularExpressions.Regex.IsMatch(lower,@"^(?:(?:stop|wait|pause|quiet)(?: shruti)?[ ,]*)+$"))return new Command("speech_stop","");
        if(lower=="confirm call")return new Command("whatsapp_confirm","");
        if(lower=="cancel call")return new Command("whatsapp_cancel","");
        var calling=WhatsAppCalling.Parse(text.TrimEnd('.', '!', '?'));
        if(calling!=null)return calling;
        var music=MusicSkill.Parse(lower);
        if(music!=null)return music;
        var weather=WeatherSkill.Parse(lower);
        if(weather!=null)return weather;
        var timer=VoiceTimer.Parse(lower);
        if(timer!=null)return timer;
        if (lower == "open calculator") return new Command("app", "calc.exe");
        if (lower == "open notepad") return new Command("app", "notepad.exe");
        if (lower == "open browser" || lower == "open google") return new Command("url", "https://www.google.com/");
        if (lower == "open youtube") return new Command("url", "https://www.youtube.com/");
        if (lower == "open chatgpt" || lower == "open chat gpt") return new Command("url", "https://chatgpt.com/");
        if (lower == "time" || lower == "what time is it") return new Command("time", "");
        if (lower == "date" || lower == "what is today's date" || lower == "what is the date" || lower == "what day is it") return new Command("date", "");
        if (lower == "date and time" || lower == "what is the date and time") return new Command("datetime", "");
        if (lower == "help") return new Command("help", "");
        foreach (string prefix in new [] { "search google for ", "search for ", "search " })
            if (lower.StartsWith(prefix) && text.Substring(prefix.Length).Trim().Length > 0)
                return new Command("url", "https://www.google.com/search?q=" + Uri.EscapeDataString(text.Substring(prefix.Length).Trim()));
        if(System.Text.RegularExpressions.Regex.IsMatch(lower,@"^(?:make (?:a )?call|call|send (?:an? )?(?:email|mail|message)|email|message|text)\b"))
            return new Command("unconnected_action","");
        return new Command("unknown", "");
    }
    public static Command FromModel(string action,string query,string request) {
        string clean=System.Text.RegularExpressions.Regex.Replace(request.ToLowerInvariant(),@"^(?:hey\s+)?shruti[, :]*\s*","").Trim();
        string start=@"^(?:(?:please|can you|could you|would you|will you|i want you to|i would like you to)\s+)*(?:please\s+)?";
        string target=null,command=null;
        switch(action) {
            case "open_notepad":target="notepad";command="open notepad";break;
            case "open_calculator":target="calculator";command="open calculator";break;
            case "open_browser":target="(?:browser|google)";command="open browser";break;
            case "open_youtube":target="youtube";command="open youtube";break;
            case "open_chatgpt":target="chat ?gpt";command="open chatgpt";break;
            case "search":
                if(!System.Text.RegularExpressions.Regex.IsMatch(clean,start+@"(?:search|look up|find)\b") || string.IsNullOrWhiteSpace(query) || query.Length>1000 || System.Text.RegularExpressions.Regex.IsMatch(query,@"[\x00-\x1f]"))throw new InvalidOperationException("The AI search proposal did not match a supported explicit search request. No action was performed.");
                return Parse("search for "+query);
            case "time":return new Command("time","");
            case "date":return new Command("date","");
            case "datetime":return new Command("datetime","");
            case "help":return new Command("help","");
            default:throw new InvalidOperationException("The AI proposed an unsupported desktop action. No action was performed.");
        }
        if(!System.Text.RegularExpressions.Regex.IsMatch(clean,start+@"(?:open|launch|start|bring up)\s+(?:the\s+|my\s+)?"+target+@"\b") || !string.IsNullOrEmpty(query))throw new InvalidOperationException("The AI action did not match an explicit request for that application. No action was performed.");
        return Parse(command);
    }
}

// Only parsed, explicitly supported actions run here. Model text never reaches a shell.
public static class DesktopActions {
    // calc.exe can hand off to a packaged app and exit before a window appears.
    static bool CalculatorVisible() {
        foreach(string processName in new[]{"CalculatorApp","ApplicationFrameHost"}) {
            foreach(var host in Process.GetProcessesByName(processName))using(host) {
                try {
                    if(host.MainWindowHandle!=IntPtr.Zero && host.MainWindowTitle=="Calculator")return true;
                } catch(InvalidOperationException) {}
            }
        }
        return false;
    }
    public static async Task<string> Execute(Command command,CancellationToken token) {
        token.ThrowIfCancellationRequested();
        if(command.Kind=="context_help" || command.Kind=="context_repeat")return command.Value;
        if(command.Kind.StartsWith("windows_",StringComparison.Ordinal))return await WindowsControls.Run(command,token);
        string root=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Shruti");
        if(command.Kind.StartsWith("daily_msg_"))return await Messaging.Run(command,root,token,urlToOpen=>{
            using(var launchedDraft=Process.Start(new ProcessStartInfo(urlToOpen){UseShellExecute=true})){}
        });
        if(command.Kind=="daily_battery")return ProactiveAlerts.Power.Describe(ProactiveAlerts.Power.Read());
        if(command.Kind.StartsWith("daily_"))return await Everyday.Run(command,root,token);
        if(command.Kind.StartsWith("local_") || command.Kind=="calendar_add" || command.Kind=="calendar_list" || command.Kind=="calendar_remove" ||
           command.Kind=="calendar_free" || command.Kind=="calendar_next" || command.Kind=="calendar_move" || command.Kind=="calendar_rename")
            return Organizer.Run(command,root,DateTime.Now);
        if(command.Kind.StartsWith("calendar_",StringComparison.Ordinal))return CalendarSkill.Execute(command,System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Shruti","CalendarDrafts"),DateTimeOffset.Now,path=>Process.Start(new ProcessStartInfo(path){UseShellExecute=true}));
        if(command.Kind=="unconnected_action")return "Say message followed by the contact name, or email followed by the address, then say saying and your message. Nothing was sent.";
        if(command.Kind=="music" || command.Kind=="music_invalid")return await MusicSkill.Run(command,token);
        if(command.Kind.StartsWith("weather_",StringComparison.Ordinal))return await WeatherSkill.Run(command,token);
        if(command.Kind=="time")return "It is "+DateTime.Now.ToString("h:mm tt")+".";
        if(command.Kind=="date")return "Today is "+DateTime.Now.ToString("dddd, d MMMM yyyy")+".";
        if(command.Kind=="datetime")return "It is "+DateTime.Now.ToString("dddd, d MMMM yyyy, h:mm tt")+".";
        if(command.Kind=="help")return "I can set timers, save alarms and recurring reminders, manage a local calendar, notes and lists, control music, read headlines, look up weather, open apps, prepare messages and emails, and call matching WhatsApp contacts in Chrome. Try set an alarm tomorrow at 7 AM, or add water my plants to my calendar tomorrow at 9 AM. Say morning briefing for your agenda and news. Tap Left Alt to interrupt.";
        bool app=command.Kind=="app" && (command.Value=="calc.exe" || command.Value=="notepad.exe");
        Uri address;
        bool url=command.Kind=="url" && Uri.TryCreate(command.Value,UriKind.Absolute,out address) && address.Scheme=="https" &&
            (address.Host=="www.google.com" || address.Host=="www.youtube.com" || address.Host=="chatgpt.com");
        if(!app && !url)throw new InvalidOperationException("That desktop action is not supported.");
        string name=command.Value=="notepad.exe"?"Notepad":"Calculator";
        Process launched=null;
        try {
            launched=Process.Start(new ProcessStartInfo(app?System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),command.Value):command.Value) { UseShellExecute=true });
            if(app && (launched!=null || command.Value=="calc.exe")) {
                for(int attempt=0;attempt<20;attempt++) {
                    token.ThrowIfCancellationRequested();
                    if(launched!=null)launched.Refresh();
                    if(command.Value=="calc.exe" && CalculatorVisible())return "Calculator is open.";
                    if(launched!=null && !launched.HasExited && launched.MainWindowHandle!=IntPtr.Zero) {SessionLog.Write("action=app result=window_observed");return "I opened "+name+".";}
                    await Task.Delay(100,token);
                }
            }
            SessionLog.Write("action="+(app?"app":"browser")+" result=launch_accepted_window_unverified");
            return app?"Windows accepted the request to open "+name+", but I could not confirm its window.":"Windows accepted the page-opening request for your default browser.";
        } catch(System.ComponentModel.Win32Exception) {SessionLog.Write("action=launch_failed");return "Windows could not open "+(app?name:"your browser")+". Please check that it is installed and available.";}
        finally {if(launched!=null)launched.Dispose();}
    }
}

public class Shruti : OrbOverlay
{
    MathBoard mathsBoard;
    CodingBoard codingBoard;
    internal bool DiagnosticCodingVisible {get{return codingBoard!=null&&!codingBoard.IsDisposed&&codingBoard.Visible;}}
    internal Func<EquationScan,Task<string>> DiagnosticScan;
    internal Func<PdfQuestion,Task<Command>> DiagnosticPdfQuestion;
    internal bool DiagnosticMathsVisible {get{return mathsBoard!=null&&!mathsBoard.IsDisposed&&mathsBoard.Visible;}}
    void ShowMaths(){
        if(mathsBoard==null||mathsBoard.IsDisposed)mathsBoard=new MathBoard(context.Maths);
        mathsBoard.RefreshLesson();
    }
    readonly StreamingSpeech speech;
    readonly LocalBrain brain;
    readonly AssistantOrb orb=new AssistantOrb();
    readonly System.Windows.Forms.Timer frames=new System.Windows.Forms.Timer { Interval=50 };
    readonly SemaphoreSlim brainGate=new SemaphoreSlim(1,1);
    readonly WebResearch research=new WebResearch();
    readonly Inbox mailbox=new Inbox();
    readonly LocalFiles files=new LocalFiles();
    readonly BrowserControls browserTools=new BrowserControls();
    readonly StudyWorkspace workspace;
    readonly DesktopProductivity desktopTools=new DesktopProductivity();
    readonly PdfStudy study;
    readonly StudyPlanner planner;
    StudyCoach coach;
    internal void DiagnosticCoach(StudyCoach testCoach){
        if(diagnosticInput==null)throw new InvalidOperationException();
        coach=testCoach;
    }
    DateTime nextCoachCheck;
    readonly VoiceStopwatch voiceStopwatch=new VoiceStopwatch();
    readonly SemaphoreSlim microphoneGate=new SemaphoreSlim(1,1);
    readonly NotifyIcon tray=new NotifyIcon();
    readonly PersonalMemory personalMemory=new PersonalMemory(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Shruti","personal-memory.bin"));
    readonly LocalReminders reminders=new LocalReminders(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Shruti","reminders.bin"),()=>DateTimeOffset.Now);
    readonly LocalAlarms alarms=new LocalAlarms(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Shruti","alarms.bin"),()=>DateTimeOffset.Now);
    readonly System.Collections.Generic.Queue<string> dueReminders=new System.Collections.Generic.Queue<string>();
    DateTime nextReminderCheck=DateTime.MinValue;
    readonly ProactiveAlerts proactive;
    readonly BriefPreferences briefingSettings;
    DateTime nextAlertCheck=DateTime.MinValue;
    readonly TimerAlarm timerAlarm=new TimerAlarm(()=>DateTimeOffset.UtcNow);
    bool dismissAlarmAlt;
    readonly VoiceTimer voiceTimer=new VoiceTimer(()=>DateTimeOffset.UtcNow);
    readonly TaskContext context=new TaskContext(()=>DateTimeOffset.Now);
    readonly System.Windows.Forms.Timer timerTick=new System.Windows.Forms.Timer {Interval=250};
    readonly System.Windows.Forms.Timer wakeTimer=new System.Windows.Forms.Timer {Interval=500};
    readonly Stopwatch wakeClock=Stopwatch.StartNew();
    readonly ToolStripMenuItem wakeMenu=new ToolStripMenuItem();
    WakeSettings wakeSettings;
    CancellationTokenSource wakeStop;
    Task wakePending=Task.FromResult(0);
    double wakeNotBefore;
    int wakeFailures;
    string wakeError;
    void ClearWakeError() {
        if(wakeError==null)return;
        if(lastError==wakeError)lastError="No errors.";
        wakeError=null;
        SessionLog.Write("wake=capture_recovered");
    }
    volatile bool wakeMonitoring;
    readonly Func<CancellationToken,byte[]> diagnosticWakeAudio;
    readonly Func<string,CancellationToken,Task<string>> diagnosticAnswer;
    readonly Func<CancellationToken,Task<string>> diagnosticInput;
    readonly Func<CancellationToken,byte[]> diagnosticAudio;
    LeftAltHook keyboard;
    CancellationTokenSource request;
    Task pending=Task.FromResult(0);
    ConversationState lifecycle=ConversationState.HIDDEN;
    int finishRequested;
    volatile float microphoneLevel;
    volatile bool microphoneOpen;
    bool closing, paused, interactionVisible;
    int corner=1, monitor;
    string lastError="No errors.";
    readonly string settings=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Shruti","orb-position.txt");
    public Shruti() : this(null) { }
    internal ContextMenuStrip PreviewMenu {get{return tray.ContextMenuStrip;}}
    internal Shruti(Func<CancellationToken,Task<string>> diagnosticInput, Uri diagnosticSpeechEndpoint=null, Func<CancellationToken,byte[]> diagnosticAudio=null, string diagnosticProvider=null, Func<CancellationToken,byte[]> diagnosticWakeAudio=null, Func<string,CancellationToken,Task<string>> diagnosticAnswer=null, LocalFiles diagnosticFiles=null,bool preview=false) {
        if(diagnosticInput!=null && diagnosticFiles!=null)files=diagnosticFiles;
        var studyRoot=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Shruti");
        workspace=new StudyWorkspace(diagnosticInput==null && diagnosticAudio==null && diagnosticWakeAudio==null?studyRoot:null,desktopTools);
        briefingSettings=new BriefPreferences(diagnosticInput==null && diagnosticAudio==null && diagnosticWakeAudio==null?studyRoot:null);
        var reviews=diagnosticInput==null && diagnosticAudio==null && diagnosticWakeAudio==null
            ?new QuizHistory(System.IO.Path.Combine(studyRoot,"quiz-history.bin")):null;
        study=new PdfStudy(reviews);
        if(reviews!=null)context.Exam.History=new ExamHistory(System.IO.Path.Combine(studyRoot,"exam-history.bin"));
        planner=new StudyPlanner(reviews==null?null:System.IO.Path.Combine(studyRoot,"study-plan.bin"),reviews);
        if(reviews!=null)coach=new StudyCoach(System.IO.Path.Combine(studyRoot,"study-coach.bin"));
        if(diagnosticProvider!=null && diagnosticInput==null)throw new ArgumentException("A test provider override requires diagnostic input.");
        brain=diagnosticProvider==null?new LocalBrain():new LocalBrain(diagnosticProvider);
        if(diagnosticProvider==null)brain.Profile=personalMemory;
        speech=diagnosticSpeechEndpoint==null?new StreamingSpeech():new StreamingSpeech(diagnosticSpeechEndpoint);
        this.diagnosticInput=diagnosticInput;this.diagnosticAudio=diagnosticAudio;
        this.diagnosticWakeAudio=diagnosticWakeAudio;
        this.diagnosticAnswer=diagnosticAnswer;
        orb.UseExternalClock();
        try { var parts=System.IO.File.ReadAllText(settings).Split(',');corner=Math.Max(0,Math.Min(3,int.Parse(parts[0])));monitor=Math.Max(0,int.Parse(parts[1])); } catch { }
        PositionOrb();
        var menu=new ContextMenuStrip();

        var open=menu.Items.Add("Open Shruti",null,delegate { ActivateListening(); });
        open.Name="open";open.Tag="\uE720";
        menu.Items.Add("Daily briefing",null,delegate { StartListening("daily briefing"); }).Tag="\uE706";
        tray.DoubleClick+=delegate {ActivateListening();};
        menu.Items.Add("Stop",null,delegate { timerAlarm.Stop();CancelCurrent(); }).Tag="\uE71A";
        menu.Items.Add(new ToolStripSeparator());
        var heardItem=menu.Items.Add("Last heard",null,delegate { ShowLastHeard(); });
        heardItem.Name="heard";heardItem.Tag="\uE81C";
        menu.Items.Add("Last answer",null,delegate { ShrutiSheet.Open("Last answer","Shruti",DiagnosticLastAnswer??"Your next answer will appear here."); }).Tag="\uE8BD";
        menu.Items.Add("Exam report",null,delegate { ShrutiSheet.Open("Exam report","Study",context.Exam.Report()); }).Tag="\uE9D9";
        menu.Items.Add("Exam progress",null,delegate { ShrutiSheet.Open("Exam progress",context.Exam.History.Rows()); }).Tag="\uE9D2";
        menu.Items.Add("Maths tutor",null,delegate { ShowMaths(); }).Tag="\uE8EF";
        menu.Items.Add("Scan equation",null,delegate { StartListening("scan handwritten equation"); }).Tag="\uE722";
        menu.Items.Add("Solve PDF question",null,delegate { StartListening("solve a question from my PDF"); }).Tag="\uE8A5";
        menu.Items.Add("Coding tutor",null,delegate { StartListening("open coding tutor"); }).Tag="\uE943";
        menu.Items.Add("Last error",null,delegate { ShrutiSheet.Open("Last error","Status",lastError); }).Tag="\uE946";
        var sources=research.Menu(RecordError);sources.Tag="\uE774";menu.Items.Add(sources);
        menu.Items.Add(new ToolStripSeparator());
        var preferences=new ToolStripMenuItem("Settings"){Tag="\uE713"};
        menu.Items.Add(preferences);
        wakeMenu.Click+=delegate { SetWakeEnabled(!wakeSettings.Enabled); };
        preferences.DropDownItems.Add(wakeMenu);
        preferences.DropDownItems.Add(briefingSettings.Menu());
        preferences.DropDownItems.Add(workspace.Menu());
        if(preview || (diagnosticInput==null && diagnosticAudio==null && diagnosticWakeAudio==null)) {
            proactive=new ProactiveAlerts(preview?System.IO.Path.Combine(System.IO.Path.GetTempPath(),"shruti-style-"+Guid.NewGuid().ToString("N")):System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Shruti"));
            var alertsMenu=proactive.Menu(RecordError);
            alertsMenu.DropDownItems.Add("Test notification",null,delegate {
                tray.ShowBalloonTip(8000,"Shruti","Test notification. "+ProactiveAlerts.Power.Describe(ProactiveAlerts.Power.Read()),ToolTipIcon.Info);
            });
            preferences.DropDownItems.Add(alertsMenu);
        }
        var corners=new ToolStripMenuItem("Position");
        string[] labels={"Top left","Top right","Bottom left","Bottom right"};
        for(int i=0;i<4;i++) { int choice=i;corners.DropDownItems.Add(labels[i],null,delegate { corner=choice;PositionOrb();SavePosition(); }); }
        preferences.DropDownItems.Add(corners);
        preferences.DropDownItems.Add("Move to next screen",null,delegate { monitor=(monitor+1)%Screen.AllScreens.Length;PositionOrb();SavePosition(); });
        menu.Items.Add("Getting started",null,delegate { ShrutiSheet.Walkthrough(false); }).Tag="\uE8A5";
        menu.Items.Add("Voice guide",null,delegate { ShrutiSheet.Guide(); }).Tag="\uE897";
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Restart",null,delegate { Environment.ExitCode=42;Close(); }).Tag="\uE72C";
        menu.Items.Add("Exit",null,delegate { Close(); }).Tag="\uE7E8";
        ShrutiStyle.Apply(menu);
        if(preview){tray.ContextMenuStrip=menu;wakeMenu.Text="Wake listening on";wakeMenu.Checked=true;return;}
        tray.Text="Shruti AI Voice Assistant — Left Alt";tray.Icon=Icon;tray.ContextMenuStrip=menu;tray.Visible=true;
        tray.BalloonTipClicked+=delegate {timerAlarm.Stop();};
        timerTick.Tick+=delegate {
            timerAlarm.CheckTimeout();
            string examNotice=context.Exam.Tick();
            if(examNotice!=null){
                if(examSession!=null && request==examSession)CancelCurrent();
                tray.ShowBalloonTip(10000,"Shruti exam",examNotice,ToolTipIcon.Info);
            }
            voiceTimer.CheckExpiry(NotifyTimerExpired);
            if(diagnosticInput==null && diagnosticAudio==null && diagnosticWakeAudio==null && DateTime.UtcNow>=nextReminderCheck) {
                nextReminderCheck=DateTime.UtcNow.AddSeconds(10);
                try {reminders.CheckDue(delegate(string message) {tray.ShowBalloonTip(10000,"Shruti reminder",message,ToolTipIcon.Info);dueReminders.Enqueue("Here is your reminder: "+message+".");});}
                catch(Exception) {SessionLog.Write("reminder_check=failed");nextReminderCheck=DateTime.UtcNow.AddMinutes(1);}
                try {alarms.CheckDue(delegate(string message) {tray.ShowBalloonTip(10000,"Shruti alarm",message+" Press any key to silence.",ToolTipIcon.Info);timerAlarm.Start();});}
                catch(Exception) {SessionLog.Write("alarm_check=failed");}
            }
            DeliverReminderWhenIdle();
            if(coach!=null && !closing && !paused && DateTime.UtcNow>=nextCoachCheck){
                nextCoachCheck=DateTime.UtcNow.AddSeconds(1);
                bool free=request==null && lifecycle==ConversationState.HIDDEN && pending.IsCompleted &&
                    !speech.IsPlaying && !timerAlarm.IsRinging && dueReminders.Count==0;
                try{coach.Check(free,DeliverCoaching);}
                catch(Exception){SessionLog.Write("coach_check=failed");nextCoachCheck=DateTime.UtcNow.AddSeconds(15);}
            }
            if(proactive!=null && DateTime.UtcNow>=nextAlertCheck) {
                nextAlertCheck=DateTime.UtcNow.AddSeconds(15);
                bool idle=!closing && !paused && request==null && lifecycle==ConversationState.HIDDEN &&
                    pending.IsCompleted && !speech.IsPlaying && !timerAlarm.IsRinging && dueReminders.Count==0;
                try {
                    proactive.Check(DateTimeOffset.Now,idle,ProactiveAlerts.Power.Read(),reminders,(title,message)=>{
                        tray.ShowBalloonTip(10000,title,message.Length>240?message.Substring(0,237)+"...":message,ToolTipIcon.Info);
                        if(proactive.Options.Speak) {
                            dueReminders.Enqueue(message);
                            DeliverReminderWhenIdle();
                        }
                    });
                } catch(Exception) {SessionLog.Write("proactive_check=failed");nextAlertCheck=DateTime.UtcNow.AddMinutes(1);}
            }
        };timerTick.Start();
        frames.Tick+=delegate { DrawFrame(); };
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=DisplayChanged;
        Microsoft.Win32.SystemEvents.SessionSwitch+=SessionChanged;
        if(coach!=null)Microsoft.Win32.SystemEvents.PowerModeChanged+=CoachPowerChanged;
        // Create a native handle for the hook/message loop, without ever showing the window.
        var nativeHandle=Handle;
        if(diagnosticInput==null && diagnosticAudio==null && diagnosticWakeAudio==null) {
            lastHeardHotkey=RegisterHotKey(nativeHandle,0x5348,0x4000|0x0002|0x0004,0x7B);
            SessionLog.Write("last_heard_hotkey_registered="+lastHeardHotkey);
        }
        try { keyboard=new LeftAltHook();keyboard.PhysicalKeyDown+=delegate(int key) {
                if(timerAlarm.Stop() && key==0xA4)dismissAlarmAlt=true;
            };
            keyboard.Activated+=delegate {if(dismissAlarmAlt){dismissAlarmAlt=false;return;} if(!closing) BeginInvoke(new Action(ActivateListening)); }; }
        catch(Exception ex) { RecordError(ex.Message); }
        try {wakeSettings=WakeSettings.Load();}
        catch(Exception ex) {wakeSettings=new WakeSettings {Enabled=false};RecordError("Wake listening is off: "+ex.Message);}
        UpdateWakeStatus();wakeTimer.Tick+=delegate {EnsureWakeMonitor();};
        if((WakeSettings.BackgroundAllowed && diagnosticInput==null && diagnosticAudio==null) || diagnosticWakeAudio!=null)wakeTimer.Start();
    }
    protected override void SetVisibleCore(bool value) { base.SetVisibleCore(value && interactionVisible); }
    bool lastHeardHotkey,showingLastHeard;
    string lastCallRequest,lastCallResult;
    [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window,int id);
    protected override void WndProc(ref Message message) {
        if(message.Msg==0x0312 && message.WParam.ToInt32()==0x5348) {
            if(!closing && !showingLastHeard)BeginInvoke(new Action(ShowLastHeard));
            return;
        }
        base.WndProc(ref message);
    }
    void ShowLastHeard() {
        if(closing || showingLastHeard)return;
        showingLastHeard=true;
        StopWakeMonitor();
        bool wasPaused=paused;paused=true;
        try {ShrutiSheet.Open("Last heard",ShrutiSheet.History(DiagnosticLastRequest,DiagnosticLastAnswer,lastError,lastCallRequest,lastCallResult));}
        finally {paused=wasPaused;showingLastHeard=false;}
    }
    void Transition(ConversationState next,string reason) {
        if(lifecycle!=next)SessionLog.Write("state="+lifecycle+"->"+next+" reason="+reason);
        lifecycle=next;
        if(next==ConversationState.HIDDEN) { brain.Reset();interactionVisible=false;frames.Stop();Hide();wakeNotBefore=wakeClock.Elapsed.TotalSeconds+(wakeSettings==null?1.5:wakeSettings.CooldownSeconds); }
    }
    AssistantState AnimationState { get { return lifecycle==ConversationState.HIDDEN?AssistantState.IDLE:(lifecycle==ConversationState.THINKING || lifecycle==ConversationState.RECOVERY)?AssistantState.THINKING:lifecycle==ConversationState.SPEAKING?AssistantState.SPEAKING:AssistantState.LISTENING; } }
    void SavePosition() { try { System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(settings));System.IO.File.WriteAllText(settings,corner+","+monitor); } catch { } }
    void PositionOrb() {
        var screens=Screen.AllScreens;monitor=Math.Min(monitor,screens.Length-1);var area=screens[monitor].WorkingArea;
        float scale=ScreenScale(screens[monitor]);
        int size=(int)(200*scale),padding=(int)(14*scale);Size=new Size(size,size);
        Location=new Point(corner%2==0?area.Left+padding:area.Right-size-padding,corner<2?area.Top+padding:area.Bottom-size-padding);
    }
    void DisplayChanged(object sender,EventArgs e) { if(!closing && IsHandleCreated) BeginInvoke(new Action(PositionOrb)); }
    void CoachPowerChanged(object sender,Microsoft.Win32.PowerModeChangedEventArgs e){
        if(e.Mode!=Microsoft.Win32.PowerModes.Suspend || closing || !IsHandleCreated)return;
        var at=DateTimeOffset.Now;
        try{BeginInvoke(new Action(delegate {if(!closing)coach.Suspend(at);}));}
        catch(InvalidOperationException){}
    }
    void SessionChanged(object sender,Microsoft.Win32.SessionSwitchEventArgs e) {
        if(closing || !IsHandleCreated)return;
        BeginInvoke(new Action(delegate {
            paused=e.Reason==Microsoft.Win32.SessionSwitchReason.SessionLock;
            if(paused) {if(coach!=null)coach.Suspend();StopWakeMonitor();CancelCurrent();} else if(interactionVisible) frames.Start();
        }));
    }
    void DrawFrame() {
        if(closing || paused || !interactionVisible)return;
        if(speech.IsPlaying && lifecycle==ConversationState.THINKING)Transition(ConversationState.SPEAKING,"playback_started");
        var state=speech.IsPlaying?AssistantState.SPEAKING:AnimationState;
        orb.SetActivity(state,state==AssistantState.SPEAKING?speech.Amplitude:state==AssistantState.LISTENING?microphoneLevel:0);
        frames.Interval=state==AssistantState.IDLE?50:33;
        using(var bitmap=orb.Render(Width)) Present(bitmap);
    }
    void RecordError(string error) {
        lastError=error;tray.Text="Shruti AI Voice Assistant — Last error";
        if(diagnosticInput==null && tray.Visible)tray.ShowBalloonTip(5000,"Shruti needs attention","Open Last error in Shruti's tray menu, then press Left Alt to retry. Stop or Exit is also available.",ToolTipIcon.Warning);
    }
    void CancelCurrent() {
        StopWakeMonitor();if(request!=null)request.Cancel();speech.Cancel("stop_or_exit");microphoneLevel=0;Transition(ConversationState.HIDDEN,"explicit_cancel");
    }
    void ActivateListening() { StartListening(null); }
    void StartListening(string direct) {
        if(closing || paused)return;
        StopWakeMonitor();
        if(direct==null && lifecycle==ConversationState.LISTENING && request!=null) { Interlocked.Exchange(ref finishRequested,1);SessionLog.Write("finish_requested=left_alt");return; }
        if(request!=null)request.Cancel();speech.Cancel("left_alt_activation");
        Interlocked.Exchange(ref finishRequested,0);var session=new CancellationTokenSource();request=session;
        Transition(ConversationState.LISTENING,"activation");tray.Text="Shruti AI Voice Assistant — Left Alt";
        interactionVisible=true;DrawFrame();Show();frames.Start();
        pending=Conversation(session,direct==null?null:Task.FromResult(direct));
    }
    int RemoveQueuedReminders(string task) {
        int removed=0,count=dueReminders.Count;
        for(int i=0;i<count;i++) {
            string message=dueReminders.Dequeue();
            if(task==null || LocalReminders.MatchesTask(message,task))removed++;
            else dueReminders.Enqueue(message);
        }
        return removed;
    }
    void DeliverCoaching(string message,bool speak) {
        tray.ShowBalloonTip(10000,"Shruti study coach",message,ToolTipIcon.Info);
        if(!speak)return;
        StopWakeMonitor();
        var session=new CancellationTokenSource();request=session;
        Transition(ConversationState.THINKING,"study_coach");
        interactionVisible=true;DrawFrame();Show();frames.Start();
        pending=Conversation(session,null,message,true);
    }
    void DeliverReminderWhenIdle() {
        if(closing || paused || request!=null || lifecycle!=ConversationState.HIDDEN || !pending.IsCompleted || dueReminders.Count==0)return;
        StopWakeMonitor();
        var session=new CancellationTokenSource();request=session;
        string message=dueReminders.Dequeue();
        voiceTimer.ClearFocus();
        context.Announce(message);
        Transition(ConversationState.THINKING,"scheduled_reminder");
        interactionVisible=true;DrawFrame();Show();frames.Start();
        pending=Conversation(session,null,message);
    }
    void StopWakeMonitor() {if(wakeStop!=null)wakeStop.Cancel();}
    void SetWakeEnabled(bool enabled,bool persist=true) {
        wakeSettings.Enabled=enabled;wakeFailures=0;
        if(!enabled)StopWakeMonitor();
        if(persist)try {wakeSettings.SaveEnabled();}catch(Exception ex){RecordError("The wake preference could not be saved: "+ex.Message);}
        UpdateWakeStatus();
    }
    void UpdateWakeStatus() {
        if(wakeSettings==null || closing)return;
        wakeMenu.Checked=wakeSettings.Enabled;
        wakeMenu.Text=!wakeSettings.Enabled?"Wake listening off":wakeFailures>=3?"Wake unavailable · retry":wakeMonitoring?"Wake listening on":"Wake listening · waiting";
        tray.Text=!wakeSettings.Enabled?"Shruti AI Voice Assistant — Wake off":wakeFailures>=3?"Shruti AI Voice Assistant — Wake unavailable":wakeMonitoring?"Shruti AI Voice Assistant — Listening locally":"Shruti AI Voice Assistant — Wake enabled";
    }
    void EnsureWakeMonitor() {
        UpdateWakeStatus();
        if(closing || wakeSettings==null || wakeFailures>=3 || !wakePending.IsCompleted)return;
        if(WakePolicy.CanMonitor(wakeSettings.Enabled,lifecycle,paused,speech.IsPlaying,request!=null,wakeClock.Elapsed.TotalSeconds,wakeNotBefore)) {
            var stop=new CancellationTokenSource();wakeStop=stop;wakePending=MonitorWake(stop);
        }
        UpdateWakeStatus();
    }
    async Task MonitorWake(CancellationTokenSource stop) {
        var token=stop.Token;Microphone microphone=null;bool acquired=false;
        try {
            await microphoneGate.WaitAsync(token);acquired=true;
            bool recovering=wakeError!=null;
            WakeDetection detection=await Task.Run(delegate {
                if(diagnosticWakeAudio==null)microphone=new Microphone();
                microphoneOpen=true;
                Func<CancellationToken,byte[]> read=diagnosticWakeAudio??microphone.Read;
                if(recovering) {
                    var source=read;
                    read=t=>{
                        byte[] frame=source(t);
                        if(frame!=null && frame.Length>0 && recovering) {
                            recovering=false;
                            BeginInvoke(new Action(delegate {if(wakeStop==stop && !token.IsCancellationRequested)ClearWakeError();}));
                        }
                        return frame;
                    };
                }
                using(var detector=new WakeDetector(wakeSettings,read,token)) {
                    wakeMonitoring=true;SessionLog.Write("wake=monitoring local_only=true");return detector.Wait();
                }
            },token);
            token.ThrowIfCancellationRequested();
            if(closing || !WakePolicy.CanMonitor(wakeSettings.Enabled,lifecycle,paused,speech.IsPlaying,request!=null,wakeClock.Elapsed.TotalSeconds,wakeNotBefore))return;
            wakeMonitoring=false;wakeFailures=0;ClearWakeError();
            var session=new CancellationTokenSource();request=session;Interlocked.Exchange(ref finishRequested,0);
            Transition(ConversationState.LISTENING,"wake_phrase");interactionVisible=true;DrawFrame();Show();frames.Start();
            SessionLog.Write("wake=activated confidence="+detection.Confidence.ToString("F2",System.Globalization.CultureInfo.InvariantCulture)+" buffered_frames="+detection.Tail.Length);
            // Keep the SAME waveIn handle until the first question has reached Vosk. No capture gap.
            var first=Task.Run(delegate {
                using(var decoder=new OfflineSpeech()) {
                    Func<CancellationToken,byte[]> read=diagnosticWakeAudio??microphone.Read;
                    return CaptureTurn(read,decoder,Stopwatch.StartNew(),false,session,detection.Tail,drainReady:microphone==null?null:(Func<byte[]>)microphone.TryReadReady);
                }
            },session.Token);
            pending=Conversation(session,first);
            try {await first;}catch(OperationCanceledException){}catch(Exception){/* Conversation reports capture errors. */}
        }catch(OperationCanceledException){}
        catch(Exception ex) {
            if(!token.IsCancellationRequested && !closing) {
                wakeFailures++;wakeNotBefore=wakeClock.Elapsed.TotalSeconds+(wakeFailures==1?10:30);
                SessionLog.Write("wake=unavailable error_type="+ex.GetType().Name+" cause="+ex.GetBaseException().GetType().Name+" attempt="+wakeFailures);
                wakeError="Wake listening paused. Check the microphone and Windows microphone permissions. Left Alt remains available. "+
                    (wakeFailures>=3?"Toggle Wake listening off and on to retry.":"Shruti will retry automatically.");
                RecordError(wakeError);
            }
        }finally {
            wakeMonitoring=false;if(microphone!=null)microphone.Dispose();if(acquired){microphoneOpen=false;microphoneGate.Release();}
            if(wakeStop==stop)wakeStop=null;stop.Dispose();UpdateWakeStatus();
        }
    }
    string CaptureTurn(Func<CancellationToken,byte[]> read,OfflineSpeech decoder,Stopwatch watch,bool followup,CancellationTokenSource session,AudioPreRoll.Frame[] seed=null,CancellationToken? captureToken=null,Func<byte[]> drainReady=null,string previousAnswer=null,string acceptedStart=null,double acceptedAt=0) {
        var token=captureToken??session.Token;var turn=new SpeechTurn();var vad=new SpeechActivity();bool announced=false,wasVoice=false;double nextStatus=watch.Elapsed.TotalSeconds+2;
        var finalFrames=new System.Collections.Generic.List<byte[]>();
        var filter=new SpeechFilter();
        long finalBytes=0;bool sawSpeechHypothesis=false;
        bool refineSpeech=FinalSpeech.Available && (diagnosticAudio==null || DiagnosticFinalSpeech) && string.IsNullOrWhiteSpace(acceptedStart);
        byte[] pendingFrame=null;bool manualPending=false;long processedBytes=0;int drained=0;string previousPartial="";
        if(!string.IsNullOrWhiteSpace(acceptedStart)){turn.Observe(acceptedAt,true,acceptedStart,"");SessionLog.Write("interruption_final_text=carried characters="+acceptedStart.Length);}
        double followupStart=watch.Elapsed.TotalSeconds;
        var echoText=previousAnswer==null?null:new BargeInGate(previousAnswer);
        SessionLog.Write("listening_threshold_seconds="+turn.EndOfUtteranceSilenceSeconds);
        if(seed!=null && seed.Length>0) {
            foreach(var frame in seed) {
                processedBytes+=frame.Data.Length;
                var bytes=filter.Process(previousAnswer!=null && speech.IsPlaybackEcho(frame.Data)?new byte[frame.Data.Length]:frame.Data);
                if(refineSpeech){finalFrames.Add(bytes);finalBytes+=bytes.Length;}
                turn.Observe(frame.Time,false,decoder.Accept(bytes),decoder.Partial());
                sawSpeechHypothesis|=turn.Text.Length>0;
            }
            turn.Observe(watch.Elapsed.TotalSeconds,true,"","");
            SessionLog.Write("interruption_preroll_frames="+seed.Length+" replayed_to_vosk=true");
        }
        while(true) {
            token.ThrowIfCancellationRequested();var data=pendingFrame??read(token);pendingFrame=null;processedBytes+=data.Length;double now=watch.Elapsed.TotalSeconds;
            if(previousAnswer!=null && speech.IsPlaybackEcho(data))data=new byte[data.Length];
            data=filter.Process(data);
            if(refineSpeech) {
                finalBytes+=data.Length;
                if(finalBytes<=19200000)finalFrames.Add(data);
                else {refineSpeech=false;finalFrames.Clear();SessionLog.Write("final_stt=skipped_long_request");}
            }
            microphoneLevel=Math.Min(1,Microphone.Level(data)/35f);
            string segment=decoder.Accept(data);string partial=decoder.Partial();bool voice=vad.Observe(data);
            if(!turn.Started && !followup && vad.ConfirmEarlyWord(segment,decoder.LastConfidence))voice=true;
            sawSpeechHypothesis|=segment.Length>0 || partial.Length>0;
            if(partial!=previousPartial){previousPartial=partial;SessionLog.Write("vosk=partial characters="+partial.Length);}
            double previous=turn.LastSpeechTime;turn.Observe(now,voice,segment,partial);
            if(voice!=wasVoice){SessionLog.Write("vad="+(voice?"speech":"quiet"));wasVoice=voice;}
            if(turn.LastSpeechTime!=previous && (!voice || now>=nextStatus))SessionLog.Write("silence_reset=true last_speech_monotonic_s="+turn.LastSpeechTime.ToString("F2",System.Globalization.CultureInfo.InvariantCulture));
            if(now>=nextStatus) {nextStatus=now+2;SessionLog.Write("capture=processing silence_s="+turn.Silence(now).ToString("F1",System.Globalization.CultureInfo.InvariantCulture)+" last_speech_monotonic_s="+turn.LastSpeechTime.ToString("F2",System.Globalization.CultureInfo.InvariantCulture)+" audio_candidate="+vad.Candidate+" has_text="+(turn.Text.Length>0));}
            if(turn.SegmentFinalized)SessionLog.Write("vosk=segment_finalized accumulated=true");
            if(turn.Started && !announced) {
                announced=true;
                BeginInvoke(new Action(delegate {if(!closing && request==session && !token.IsCancellationRequested && (lifecycle==ConversationState.WAITING_FOR_FOLLOWUP || lifecycle==ConversationState.LISTENING))Transition(ConversationState.LISTENING,"speech_detected");}));
            }
            manualPending|=Interlocked.Exchange(ref finishRequested,0)==1;bool manual=manualPending;
            if(manual || (!vad.Candidate && turn.Started && turn.Silence(now)>=turn.EndOfUtteranceSilenceSeconds)) {
                // Finalize only after every already-completed driver buffer has reached Vosk.
                // A resumed voice in those frames restarts the automatic silence deadline.
                if(drainReady!=null) {pendingFrame=drainReady();if(pendingFrame!=null){drained++;continue;}}
                string captured=turn.Finish(decoder.Finish());
                SessionLog.Write("vosk=utterance characters="+captured.Length+" words="+captured.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).Length+" processed_pcm_bytes="+processedBytes+" final_ready_frames_drained="+drained+" pending_ready_frames=false");
                if(DiagnosticRejectVoskFinal) {
                    double activity=turn.LastSpeechTime;bool started=turn.Started;
                    turn=new SpeechTurn(turn.EndOfUtteranceSilenceSeconds);
                    if(started)turn.Observe(activity,true,"","");
                    captured="";
                }
                if(refineSpeech && turn.Started && (captured.Length>0 || sawSpeechHypothesis)) {
                    bool rejected=captured.Length==0;
                    byte[] pcm=new byte[(int)finalBytes];int offset=0;
                    foreach(var frame in finalFrames){Buffer.BlockCopy(frame,0,pcm,offset,frame.Length);offset+=frame.Length;}
                    finalFrames.Clear();
                    var decodeClock=Stopwatch.StartNew();
                    captured=FinalSpeech.Transcribe(pcm,token);
                    SessionLog.Write("final_stt=whisper_local characters="+captured.Length+" elapsed_ms="+decodeClock.ElapsedMilliseconds+" vosk_empty="+rejected);
                    if(rejected)DiagnosticRecoveredVoskFinals++;
                    // Whisper transcribes the whole buffered utterance. Replace the Vosk segments.
                    double lastSpeech=turn.LastSpeechTime;
                    turn=new SpeechTurn(turn.EndOfUtteranceSilenceSeconds);
                    turn.Observe(lastSpeech,true,"","");turn.Finish(captured);
                }
                if(captured.Length>0 && (echoText==null || !echoText.IsEcho(captured)) && turn.TrySubmit(now,manual)) {
                    SessionLog.Write("listening_end="+(manual?"explicit_finish":"silence_threshold")+" silence_seconds="+turn.Silence(now).ToString("F1",System.Globalization.CultureInfo.InvariantCulture));return captured;
                }
                // Empty final results never submit; keep listening with a clean recognizer.
                decoder.Reset();turn=new SpeechTurn();finalFrames.Clear();finalBytes=0;sawSpeechHypothesis=false;manualPending=false;announced=false;SessionLog.Write("listening_end=unaccepted_or_echo_ignored");
                if(followup)BeginInvoke(new Action(delegate {if(!closing && request==session && !token.IsCancellationRequested)Transition(ConversationState.WAITING_FOR_FOLLOWUP,"empty_recognition_followup_rearmed");}));
            }
            // Follow-up deadline starts only after actual audio completed, and applies only before any user speech.
            if(!followup && turn.EmptyInitialTurnExpired(now-followupStart)) {SessionLog.Write("listening_end=no_initial_utterance");return null;}
            if(followup && !turn.Started && now-followupStart>=SpeechTurn.FollowupSeconds) {SessionLog.Write("listening_end=followup_expired");return null;}
        }
    }
    async Task<string> Listen(bool followup,CancellationTokenSource session) {
        var token=session.Token;
        if(diagnosticInput!=null) {var value=await diagnosticInput(token);return followup && string.IsNullOrWhiteSpace(value)?null:value;}
        await microphoneGate.WaitAsync(token);
        try {
            return await Task.Run(delegate {
                try {using(var microphone=diagnosticAudio==null?new Microphone():null)using(var decoder=new OfflineSpeech()) {
                    microphoneOpen=true;SessionLog.Write("microphone=open");
                    Func<CancellationToken,byte[]> read=diagnosticAudio??microphone.Read;
                    return CaptureTurn(read,decoder,Stopwatch.StartNew(),followup,session,drainReady:microphone==null?null:(Func<byte[]>)microphone.TryReadReady);
                }}finally{microphoneOpen=false;SessionLog.Write("microphone=closed");}
            },token);
        }finally{microphoneGate.Release();}
    }
    sealed class PlaybackListening { public int Interrupted,Finished; public bool MusicPending,MusicReady; }
    void RequireCurrent(CancellationTokenSource session) {session.Token.ThrowIfCancellationRequested();if(closing || request!=session)throw new OperationCanceledException();}
    async Task<string> SpeakAndCaptureNext(string answer,CancellationTokenSource session,PlaybackListening routinePlayback=null,bool localOnly=false) {
        var token=session.Token;
        if(diagnosticInput!=null) {
            await speech.SpeakAsync(answer,token,localOnly);SessionLog.Write("playback=completed");
            RequireCurrent(session);
            Transition(ConversationState.WAITING_FOR_FOLLOWUP,"playback_complete_followup_timer_started");
            return await Listen(true,session);
        }
        using(var playbackStop=CancellationTokenSource.CreateLinkedTokenSource(token))
        using(var captureStop=CancellationTokenSource.CreateLinkedTokenSource(token)) {
            var state=routinePlayback??new PlaybackListening();
            var monitor=MonitorPlayback(answer,session,captureStop.Token,playbackStop,state);
            var playback=speech.SpeakAsync(answer,playbackStop.Token,localOnly);
            string next=null;Exception failure=null;
            try {
                var first=await Task.WhenAny(playback,monitor);
                if(first==monitor && monitor.IsFaulted) {playbackStop.Cancel();await monitor;}
                try {await playback;SessionLog.Write("playback=completed");}
                catch(OperationCanceledException) {if(token.IsCancellationRequested || Volatile.Read(ref state.Interrupted)==0)throw;SessionLog.Write("playback=stopped reason=voice_interruption");}
                RequireCurrent(session);
                if(Volatile.Read(ref state.Interrupted)==0) {
                    // Transition on the UI thread before the capture worker begins its follow-up deadline.
                    Transition(ConversationState.WAITING_FOR_FOLLOWUP,"playback_complete_followup_timer_started");
                    Interlocked.Exchange(ref state.Finished,1);
                }
                next=await monitor;
            }catch(Exception ex){failure=ex;}
            captureStop.Cancel();playbackStop.Cancel();
            try {await monitor;}catch(Exception ex){if(failure==null && !(ex is OperationCanceledException))failure=ex;}
            try {await playback;}catch(Exception ex){if(failure==null && !(ex is OperationCanceledException))failure=ex;}
            if(failure!=null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
            return next;
        }
    }
    async Task<string> MonitorPlayback(string answer,CancellationTokenSource session,CancellationToken monitorToken,CancellationTokenSource playbackStop,PlaybackListening state) {
        await microphoneGate.WaitAsync(monitorToken);
        try {
            return await Task.Run(delegate {
                try {using(var microphone=diagnosticAudio==null?new Microphone():null)using(var decoder=new OfflineSpeech()) {
                    microphoneOpen=true;SessionLog.Write("microphone=open purpose=playback_monitor");
                    Func<CancellationToken,byte[]> read=diagnosticAudio??microphone.Read;
                    var watch=Stopwatch.StartNew();var vad=new SpeechActivity();var gate=new BargeInGate(answer);var preRoll=new AudioPreRoll();
                    string recent="";double lastVoice=double.NegativeInfinity;double onset=0;
                    var filter=new SpeechFilter();
                    while(true) {
                        monitorToken.ThrowIfCancellationRequested();byte[] data=read(monitorToken);double now=watch.Elapsed.TotalSeconds;
                        bool acousticEcho=speech.IsPlaybackEcho(data);if(acousticEcho)data=new byte[data.Length];
                        preRoll.Add(data,now);data=filter.Process(data);bool voice=vad.Observe(data);
                        if(voice){if(now-lastVoice>0.8)onset=now-0.25;lastVoice=now;}
                        string segment=decoder.Accept(data);string partial=decoder.Partial();recent=partial.Length>0?partial:segment.Length>0?segment:recent;
                        if(Volatile.Read(ref state.Finished)==1) {
                            bool pendingUser=now-lastVoice<0.8 && (string.IsNullOrWhiteSpace(recent) || !gate.IsEcho(recent));
                            decoder.Reset();
                            if(state.MusicPending && !pendingUser && Volatile.Read(ref state.Interrupted)==0) {
                                state.MusicReady=true;
                                return null;
                            }
                            var seed=pendingUser?preRoll.SnapshotFrom(onset-0.25):null;
                            return CaptureTurn(read,decoder,watch,true,session,seed,monitorToken,microphone==null?null:(Func<byte[]>)microphone.TryReadReady,answer);
                        }
                        bool playing=speech.IsPlaying;
                        bool interrupted=playing && gate.Observe(now,data.Length/32000.0,voice,vad.Rms,partial.Length>0?partial:segment,segment.Length>0 && decoder.LastConfidence>=0.78,acousticEcho);
                        if(segment.Length>0)SessionLog.Write("barge_final=true confidence="+decoder.LastConfidence.ToString("F2",System.Globalization.CultureInfo.InvariantCulture)+" playing="+playing+" acoustic_echo="+acousticEcho+" text_echo="+gate.IsEcho(segment)+" "+gate.Evidence(now)+" echo_frames="+speech.DiagnosticEchoFrames+" accepted="+interrupted);
                        if(interrupted) {
                            Interlocked.Exchange(ref state.Interrupted,1);Interlocked.Increment(ref voiceInterruptions);SessionLog.Write("user_interruption=voice sustained_distinct_words=true recognized_characters="+(partial.Length>0?partial:segment).Length);
                            // Cancel this reply's scope only; a stale monitor must not stop a newer reply.
                            SessionLog.Write("speech_cancel_reason=confirmed_voice_interruption");playbackStop.Cancel();
                            BeginInvoke(new Action(delegate {if(!closing && request==session && !session.IsCancellationRequested)Transition(ConversationState.LISTENING,"voice_interruption");}));
                                                        var seed=segment.Length==0?preRoll.SnapshotFrom(onset-0.25):null;
                            decoder.Reset();return CaptureTurn(read,decoder,watch,false,session,seed,monitorToken,microphone==null?null:(Func<byte[]>)microphone.TryReadReady,answer,segment,lastVoice);
                        }
                    }
                }}finally{microphoneOpen=false;SessionLog.Write("microphone=closed purpose=playback_monitor");}
            },monitorToken);
        }finally{microphoneGate.Release();}
    }

    CancellationTokenSource examSession;
    async Task Conversation(CancellationTokenSource session,Task<string> firstInput=null,string announcement=null,bool coachingNotice=false) {
        var visualTurn=new ScreenReader.VisualTurn();
        var token=session.Token;bool deferredCleanup=false;bool followup=false;string carried=null;bool hasCarried=false;

        try {
            if(announcement!=null) {
                if(coachingNotice){
                    try{await speech.SpeakAsync(announcement,token,true);}
                    catch(InvalidOperationException){RecordError("Study coach speech needs the local Heart voice.");}
                    RequireCurrent(session);Transition(ConversationState.HIDDEN,"coaching_complete");return;
                }
                DiagnosticLastAnswer=announcement;
                carried=await SpeakAndCaptureNext(announcement,session);
                RequireCurrent(session);
                if(carried==null){Transition(ConversationState.HIDDEN,"reminder_complete");return;}
                hasCarried=true;
            }
            while(true) {
            if(context.Exam.Active)examSession=session;
            if(!hasCarried)Transition(followup?ConversationState.WAITING_FOR_FOLLOWUP:ConversationState.LISTENING,followup?"playback_complete_followup_timer_started":"turn_open");
            string text;
            if(firstInput!=null){text=await firstInput;firstInput=null;}else text=hasCarried?carried:await Listen(followup,session);
            hasCarried=false;RequireCurrent(session);microphoneLevel=0;
            if(text==null) { Transition(ConversationState.HIDDEN,followup?"followup_timeout":"no_initial_utterance");return; }
            if(string.IsNullOrWhiteSpace(text)) { await Task.Delay(50,token);continue; }
            followup=false;Interlocked.Exchange(ref finishRequested,0);
            Transition(ConversationState.THINKING,"request_complete");SessionLog.Write("request=submitted_once id="+Guid.NewGuid().ToString("N")+" characters="+text.Length);
            DiagnosticLastRequest=text;
            var previousAnswer=DiagnosticLastAnswer;
            // Never show a previous provider's answer as the result of a newly failed request.
            DiagnosticLastAnswer=null;
            Command routineMusic=null;
            var parsed=context.Exam.Active?new Command("exam_answer",FinalSpeech.Unclear(text)?"":text):FinalSpeech.Unclear(text)
                ?new Command("context_help","I didn't catch that clearly. Could you repeat it?")
                :visualTurn.Resolve(context,text,previousAnswer);
            if(parsed.Kind!="screen_followup")visualTurn.Clear();
            if(parsed.Kind=="coding"){
                RequireCurrent(session);
                DiagnosticLastRequest="Coding lesson";
                if(mathsBoard!=null&&!mathsBoard.IsDisposed)mathsBoard.Hide();
                string feedback=context.Coding.Run(parsed.Value);
                DiagnosticLastAnswer=feedback;
                if(context.Coding.Active){
                    if(codingBoard==null||codingBoard.IsDisposed)codingBoard=new CodingBoard(context.Coding);
                    codingBoard.Present(parsed.Value=="review");
                }else if(codingBoard!=null&&!codingBoard.IsDisposed)codingBoard.Close();
                try{
                    if(context.Coding.Active){
                        carried=await SpeakAndCaptureNext(feedback,session,null,true);
                        RequireCurrent(session);
                        if(carried!=null){hasCarried=true;continue;}
                    }else await speech.SpeakAsync(feedback,token,true);
                }catch(InvalidOperationException){RecordError("Coding tutor speech needs local Heart. Read the lesson in the tutor window.");}
                RequireCurrent(session);
                Transition(ConversationState.HIDDEN,"coding_complete");return;
            }
            if(parsed.Kind=="math_pdf"){
                RequireCurrent(session);
                DiagnosticLastRequest="Private textbook question";
                if(mathsBoard!=null&&!mathsBoard.IsDisposed)mathsBoard.Hide();
                using(var picker=new PdfQuestion()){
                    parsed=diagnosticInput!=null&&DiagnosticPdfQuestion!=null?await DiagnosticPdfQuestion(picker):await picker.Review(parsed.Value,token);
                }
                RequireCurrent(session);
                if(parsed==null){Transition(ConversationState.HIDDEN,"question_cancelled");return;}
            }
            if(parsed.Kind=="math_scan"){
                RequireCurrent(session);
                DiagnosticLastRequest="Private equation scan";
                if(mathsBoard!=null&&!mathsBoard.IsDisposed)mathsBoard.Hide();
                string approved;
                using(var scan=new EquationScan()){
                    approved=diagnosticInput!=null&&DiagnosticScan!=null?await DiagnosticScan(scan):await scan.Review(parsed.Value,token);
                }
                RequireCurrent(session);
                if(approved==null){
                    Transition(ConversationState.HIDDEN,"scan_cancelled");return;
                }
                // Never route image text through general chat, desktop actions or command parsing.
                parsed=new Command("math_tutor","solve "+approved);
            }
            bool tutoring=parsed.Kind=="math_tutor";
            if(tutoring||parsed.Kind.StartsWith("exam_",StringComparison.Ordinal)){
                RequireCurrent(session);
                if(!tutoring)examSession=session;
                DiagnosticLastRequest=tutoring?"Private maths request":"Private exam request";
                string examAnswer=tutoring?context.Maths.Run(parsed):context.Exam.Run(parsed);
                if(tutoring){
                    if(parsed.Value.StartsWith("stop")){if(mathsBoard!=null&&!mathsBoard.IsDisposed)mathsBoard.Hide();}
                    else ShowMaths();
                }else if(context.Exam.Active&&mathsBoard!=null&&!mathsBoard.IsDisposed)mathsBoard.Hide();
                DiagnosticLastAnswer=examAnswer;
                try{
                    if(context.Exam.Active||(tutoring&&context.Maths.Listening)){
                        carried=await SpeakAndCaptureNext(examAnswer,session,null,true);
                        RequireCurrent(session);
                        if(carried!=null){hasCarried=true;continue;}
                    }else await speech.SpeakAsync(examAnswer,token,true);
                }catch(InvalidOperationException){RecordError(tutoring?"Open Maths tutor in the tray. Local speech was unavailable.":"Exam speech needs the local Heart voice. Open Exam report in the tray.");}
                RequireCurrent(session);
                Transition(ConversationState.HIDDEN,"exam_complete");return;
            }
            if(LocalIntent.Candidate(parsed)) {
                var intent=LocalIntent.Prepare(text);
                if(intent!=null) {
                    await brainGate.WaitAsync(token);
                    try {
                        RequireCurrent(session);
                        parsed=await intent.Resolve(brain.Classify,token);
                        RequireCurrent(session);
                    } finally {brainGate.Release();}
                }
            }
            var command=personalMemory.Resolve(parsed);
            if(command.Kind!="context_repeat" && !command.Kind.StartsWith("timer_",StringComparison.Ordinal))voiceTimer.ClearFocus();
            bool privateCommand=parsed.Kind=="weather_location" || parsed.Kind.StartsWith("memory_",StringComparison.Ordinal) || parsed.Kind.StartsWith("context_",StringComparison.Ordinal) || parsed.Kind.StartsWith("windows_",StringComparison.Ordinal);
            if(parsed.Kind=="memory_save" || parsed.Kind=="memory_forget")brain.Reset();
            SessionLog.Write("command_route="+command.Kind);string answer;bool endAfterCall=false;
            if(command.Kind=="timer_cancel" || command.Kind=="timer_cancel_all")timerAlarm.Stop();
            if(command.Kind=="speech_stop"){timerAlarm.Stop();followup=true;hasCarried=false;continue;}
            bool pdfAction=command.Kind.StartsWith("pdf_",StringComparison.Ordinal);
            bool fileAction=pdfAction||command.Kind.StartsWith("files_",StringComparison.Ordinal);
            bool coaching=command.Kind.StartsWith("coach_",StringComparison.Ordinal);
            bool planning=coaching||command.Kind.StartsWith("plan_",StringComparison.Ordinal);
            bool browserAction=command.Kind.StartsWith("browser_",StringComparison.Ordinal);
            bool screenAction=command.Kind.StartsWith("screen_",StringComparison.Ordinal);
            bool workspaceAction=command.Kind.StartsWith("workspace_",StringComparison.Ordinal);
            bool desktopAction=workspaceAction||browserAction||command.Kind.StartsWith("desktop_",StringComparison.Ordinal);
            bool briefing=command.Kind=="daily_morning";
            if(briefing || screenAction || desktopAction || planning || fileAction || command.Kind.StartsWith("inbox_",StringComparison.Ordinal)) {
                string label=briefing?"daily briefing":screenAction?"screen":desktopAction?"desktop":planning?"study plan":fileAction?"file":"Gmail";
                DiagnosticLastRequest="Private "+label+" request";
                if(briefing){
                    var sections=briefingSettings.ForRequest(command.Value);
                    string city=sections.HasFlag(BriefParts.Weather)?personalMemory.Get("city"):null;
                    answer=await DailyBriefing.Read(DateTime.Now,personalMemory.Get("nickname")??personalMemory.Get("name"),city,(step,ct)=>{
                        if(step.Kind=="reminder_today")return Task.FromResult(reminders.Execute(step));
                        if(step.Kind=="plan_show")return Task.FromResult(planner.Run(step,coach==null?0:coach.MinutesToday()));
                        return DesktopActions.Execute(step,ct);
                    },token,sections);
                }else if(screenAction){
                    var window=ScreenReader.Foreground();
                    await brainGate.WaitAsync(token);
                    try{RequireCurrent(session);answer=await ScreenReader.Run(command,window,brain,token,visualTurn);}
                    finally{brainGate.Release();}
                }
                else if(command.Kind.StartsWith("desktop_doc_")){
                    await brainGate.WaitAsync(token);
                    try{RequireCurrent(session);answer=await DocumentCreator.Run(command,brain,token,null,research);}
                    finally{brainGate.Release();}
                }
                else if(workspaceAction)answer=await workspace.Run(command,token);
                else if(browserAction)answer=await browserTools.Run(command,token);
                else if(desktopAction)answer=await desktopTools.Run(command,token);
                else if(coaching)answer=coach==null?"Study coaching is disabled in this test.":coach.Run(command);
                else if(planning){
                    answer=planner.Run(command,coach==null?0:coach.MinutesToday());
                    if(command.Kind=="plan_show"&&command.Value=="today")
                        answer=(answer+" "+context.Exam.History.Advice()).TrimEnd();
                }
                else if(pdfAction){
                    await brainGate.WaitAsync(token);
                    try{RequireCurrent(session);answer=await study.Run(command,files,brain,token,planner);}
                    finally{brainGate.Release();}
                }else answer=fileAction?await files.Run(command,token):await mailbox.Run(command,token);
                RequireCurrent(session);
                DiagnosticLastAnswer=desktopAction?answer:"Private "+label+" response";
                if(desktopAction && diagnosticInput==null && diagnosticAudio==null && diagnosticWakeAudio==null)
                    tray.ShowBalloonTip(7000,"Shruti",answer,ToolTipIcon.Info);
                context.Complete(command,briefing?answer:DiagnosticLastAnswer);
                try {
                    if(visualTurn.Image!=null || (command.Saved!=null && command.Saved.Quiz!=null)){
                        carried=await SpeakAndCaptureNext(answer,session,null,true);
                        RequireCurrent(session);
                        if(carried!=null){hasCarried=true;continue;}
                    }else await speech.SpeakAsync(answer,token,true);
                }
                catch(InvalidOperationException){RecordError("Private "+label+" speech needs the local Heart voice. Check the voice setting and restart Shruti.");}
                RequireCurrent(session);
                Transition(ConversationState.HIDDEN,desktopAction?"desktop_complete":planning?"plan_complete":fileAction?"files_complete":"inbox_complete");return;
            }
            if(command.Kind.StartsWith("whatsapp_",StringComparison.Ordinal)) {
                lastCallRequest=text;lastCallResult=null;
                if(command.Kind=="whatsapp_prepare") {
                    try {answer=await WhatsAppCalling.Run(command.Value,!DiagnosticCallsNavigateOnly,token,savedFamilyContact:command.FamilyContact);endAfterCall=true;}
                    catch(InvalidOperationException ex) {RecordError(ex.Message);answer="I could not place that WhatsApp call. "+ex.Message;}
                    catch(System.Windows.Automation.ElementNotAvailableException) {RecordError("WhatsApp refreshed its controls during the call action.");answer="WhatsApp changed while I was selecting the contact. Please keep Chrome open and ask again.";}
                }
                else if(command.Kind=="whatsapp_cancel")answer="There is no pending call. Use WhatsApp to end an active call.";
                else answer="Say call followed by the saved WhatsApp contact name.";
                lastCallResult=answer;
            }
            else if(command.Kind.StartsWith("research_",StringComparison.Ordinal)) {
                await brainGate.WaitAsync(token);
                try {RequireCurrent(session);answer=await research.Run(command,brain,token);}
                finally {brainGate.Release();}
            }
            else if(command.Kind.StartsWith("routine_",StringComparison.Ordinal)) {
                await brainGate.WaitAsync(token);
                try {
                    string root=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Shruti");
                    answer=await Routines.Run(command,root,step=>{
                        if(step.Kind=="timer_start")return voiceTimer.Execute(step,NotifyTimerExpired);
                        if(step.Kind=="reminder_today")return reminders.Execute(step);
                        if(step.Kind=="alarm_list")return alarms.Execute(step);
                        return Organizer.Run(step,root,DateTime.Now);
                    },DesktopActions.Execute,song=>routineMusic=song,token);
                    if(command.Kind=="routine_morning" && answer.StartsWith("Good morning!",StringComparison.Ordinal)) {
                        string preferred=personalMemory.Get("nickname")??personalMemory.Get("name");
                        if(preferred!=null)answer="Good morning, "+preferred+answer.Substring("Good morning".Length);
                    }
                } finally {brainGate.Release();}
            }
            else if(command.Kind=="stopwatch")answer=voiceStopwatch.Execute(command);
            else if(command.Kind!="unknown") {
                await brainGate.WaitAsync(token);
                try {token.ThrowIfCancellationRequested();answer=command.Kind=="alarm_stop"?(timerAlarm.Stop()?"Alarm silenced.":"No alarm is ringing."):command.Kind.StartsWith("alarm_",StringComparison.Ordinal)?alarms.Execute(command):command.Kind.StartsWith("reminder_",StringComparison.Ordinal)?reminders.Execute(command,RemoveQueuedReminders):command.Kind.StartsWith("memory_",StringComparison.Ordinal)?personalMemory.Execute(command):command.Kind.StartsWith("timer_",StringComparison.Ordinal)?voiceTimer.Execute(command,NotifyTimerExpired):await DesktopActions.Execute(command,token);token.ThrowIfCancellationRequested();if(!privateCommand && command.Kind!="unconnected_action" && !command.Kind.StartsWith("local_") && !command.Kind.StartsWith("calendar_") && !command.Kind.StartsWith("daily_") && !command.Kind.StartsWith("memory_",StringComparison.Ordinal) && !command.Kind.StartsWith("reminder_",StringComparison.Ordinal))brain.Remember(text,answer);}finally{brainGate.Release();}
            }
            else {
                await brainGate.WaitAsync(token);
                try { DiagnosticAiRequests++;SessionLog.Write("ai=started");answer=diagnosticAnswer==null?await brain.Ask(text,token,DesktopActions.Execute):await diagnosticAnswer(text,token);SessionLog.Write("ai=completed"); } finally { brainGate.Release(); }
            }
            RequireCurrent(session);
            if(string.IsNullOrWhiteSpace(answer))throw new InvalidOperationException("The assistant returned no answer. Press Left Alt to try again.");
            DiagnosticLastAnswer=answer;
            context.Complete(command,answer);
            if(diagnosticInput==null && diagnosticAudio==null && diagnosticWakeAudio==null && command.Kind!="unknown")
                tray.ShowBalloonTip(8000,"Shruti",answer.Length>240?answer.Substring(0,237)+"...":answer,ToolTipIcon.Info);
            // Do not treat music or an ad from the speakers as a follow-up command.
            bool musicStarted=command.Kind=="music" || (command.Kind=="daily_media" && command.Value!="pause");
            if(endAfterCall || musicStarted || command.Kind=="daily_msg_send") {
                await speech.SpeakAsync(answer,token);RequireCurrent(session);
                Transition(ConversationState.HIDDEN,endAfterCall?"call_action_complete":musicStarted?"music_action_complete":"message_action_complete");return;
            }
            SessionLog.Write("answer=received characters="+answer.Length);SessionLog.Write("tts=request_started");var routinePlayback=routineMusic==null?null:new PlaybackListening{MusicPending=true};
            carried=await SpeakAndCaptureNext(answer,session,routinePlayback);
            RequireCurrent(session);
            if(routinePlayback!=null && routinePlayback.MusicReady && carried==null) {
                string result=await DesktopActions.Execute(routineMusic,token);
                RequireCurrent(session);
                DiagnosticLastAnswer=answer+" "+result;
                context.Complete(routineMusic,result);
                tray.ShowBalloonTip(6000,"Shruti",result,ToolTipIcon.Info);
                Transition(ConversationState.HIDDEN,"routine_music_complete");return;
            }
            RequireCurrent(session);
            if(carried==null){Transition(ConversationState.HIDDEN,"followup_timeout");return;}hasCarried=true;followup=false;
            token.ThrowIfCancellationRequested();
            }
        } catch(OperationCanceledException) {
            if(!closing && !token.IsCancellationRequested) {
                if(request==session){speech.Cancel("failed_turn");RecordError("The AI or speech service timed out. Please try again.");Transition(ConversationState.HIDDEN,"service_timeout");}
            }
        }
        catch(Exception ex) { if(!closing && !token.IsCancellationRequested && request==session) {
            speech.Cancel("failed_turn");RecordError(ex.Message);SessionLog.Write("session_error="+ex.GetType().Name);
            Transition(ConversationState.RECOVERY,"failed_turn");
            deferredCleanup=true;pending=ReportFailure(session,ex.Message,DiagnosticLastAnswer==null);
        } }
        finally { if(examSession==session)examSession=null;visualTurn.Clear();if(!deferredCleanup) {if(request==session) { request=null;microphoneLevel=0; }session.Dispose();} }
    }
    async Task ReportFailure(CancellationTokenSource session,string message,bool speak) {
        var token=session.Token;
        try {
            try {if(speak)await speech.SpeakAsync("I could not finish that request. "+message,token);}
            catch(OperationCanceledException) {throw;}
            catch(Exception) {SessionLog.Write("spoken_error=unavailable");}
            await Task.Delay(6000,token);
            if(!closing && request==session)Transition(ConversationState.HIDDEN,"error_display_complete");
        } catch(OperationCanceledException) {}
        finally {if(request==session){request=null;microphoneLevel=0;}session.Dispose();}
    }
    internal void DiagnosticCancel() { CancelCurrent(); }
    internal bool DiagnosticRejectVoskFinal;
    internal int DiagnosticRecoveredVoskFinals;
    internal bool DiagnosticFinalSpeech;
    internal bool DiagnosticCallsNavigateOnly;
    internal int DiagnosticAiRequests { get; private set; }
    int voiceInterruptions;
    internal int DiagnosticVoiceInterruptions {get {return Volatile.Read(ref voiceInterruptions);}}
    internal string DiagnosticLastRequest {get;private set;}
    internal string DiagnosticLastAnswer {get;private set;}
    internal Task DiagnosticReminder(string text) {dueReminders.Enqueue(text);DeliverReminderWhenIdle();return pending;}
    internal Task DiagnosticRequest() { ActivateListening();return pending; }
    internal AssistantState DiagnosticState { get { return speech.IsPlaying?AssistantState.SPEAKING:AnimationState; } }
    internal ConversationState DiagnosticConversationState { get { return lifecycle; } }
    internal float DiagnosticAmplitude { get { return speech.Amplitude; } }
    internal string DiagnosticError { get { return lastError; } }
    internal bool DiagnosticMicrophoneOpen { get { return microphoneOpen; } }
    internal int DiagnosticModelProcessId {get {return brain.DiagnosticServerPid;}}
    internal int DiagnosticHistoryCount {get {return brain.HistoryCount;}}
    internal bool DiagnosticWakeMonitoring {get {return wakeMonitoring;}}
    internal int DiagnosticWakeFailures {get {return wakeFailures;}}
    internal void DiagnosticWakeEnabled(bool enabled) {SetWakeEnabled(enabled,false);}
    internal string DiagnosticProvider {get {return brain.DiagnosticProvider;}}
    internal long DiagnosticDecodedAudioBytes {get {return speech.DiagnosticDecodedBytes;}}
    internal long DiagnosticDeliveredAudioBytes {get {return speech.DiagnosticDeliveredBytes;}}
    internal string DiagnosticTtsText {get {return speech.DiagnosticSubmittedText;}}
    internal int DiagnosticEchoFrames {get {return speech.DiagnosticEchoFrames;}}
    internal void DiagnosticEchoInput(Action<byte[],NAudio.Wave.WaveFormat> sink) {speech.DiagnosticRenderedPcm=sink;}
    protected override void OnFormClosed(FormClosedEventArgs e) {
        ReleaseResources();base.OnFormClosed(e);
    }
    protected override void Dispose(bool disposing) {
        if(disposing)ReleaseResources();base.Dispose(disposing);
    }
    internal bool DiagnosticAlarmRinging {get {return timerAlarm.IsRinging;}}
    internal int DiagnosticTimerExpirations {get;private set;}
    void NotifyTimerExpired() {
        if(closing)return;
        DiagnosticTimerExpirations++;
        tray.ShowBalloonTip(10000,"Shruti timer","Your "+(string.IsNullOrEmpty(voiceTimer.LastExpiredName)?"":voiceTimer.LastExpiredName+" ")+"timer is done. Press any key to silence the alarm.",ToolTipIcon.Info);
        timerAlarm.Start();
    }
    void ReleaseResources() {
        if(closing)return;
        if(mathsBoard!=null)mathsBoard.Dispose();
        if(codingBoard!=null)codingBoard.Dispose();
        if(coach!=null){
            Microsoft.Win32.SystemEvents.PowerModeChanged-=CoachPowerChanged;
            coach.Suspend();
        }
        if(lastHeardHotkey){UnregisterHotKey(Handle,0x5348);lastHeardHotkey=false;}
        closing=true;timerAlarm.Dispose();timerTick.Stop();timerTick.Dispose();CancelCurrent();wakeTimer.Stop();wakeTimer.Dispose();frames.Stop();frames.Dispose();if(keyboard!=null)keyboard.Dispose();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=DisplayChanged;Microsoft.Win32.SystemEvents.SessionSwitch-=SessionChanged;
        tray.Visible=false;if(tray.ContextMenuStrip!=null)tray.ContextMenuStrip.Dispose();tray.Dispose();orb.Dispose();speech.Dispose();
        // Finish cancellation continuations before disposing the shared model process.
        var deadline=Stopwatch.StartNew();while((!pending.IsCompleted || !wakePending.IsCompleted) && deadline.ElapsedMilliseconds<3000) { Application.DoEvents();Thread.Sleep(10); }
        brain.Dispose();
    }
    [STAThread] public static void Main(string[] args) {
        SessionLog.Write("desktop_inworld_key_present="+(!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("INWORLD_API_KEY"))));
        Environment.SetEnvironmentVariable("INWORLD_API_KEY",null,EnvironmentVariableTarget.Process);
        Environment.SetEnvironmentVariable("GEMINI_API_KEY",null,EnvironmentVariableTarget.Process);
        Environment.SetEnvironmentVariable("OPENROUTER_API_KEY",null,EnvironmentVariableTarget.Process);
        // Explorer and pinned shortcuts start the companion through the same secure launcher.
        if(args.Length==0 && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SHRUTI_SESSION_TOKEN"))) {
            var script=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Start-Shruti.ps1");
            var shell=System.IO.Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
            try {
                if(!System.IO.File.Exists(script))throw new System.IO.FileNotFoundException();
                using(Process.Start(new ProcessStartInfo(shell,"-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File \""+script+"\""){
                    UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory
                })) {}
            } catch(Exception) { MessageBox.Show("Keep Shruti.exe in its installation folder and check Start-Shruti.ps1.","Shruti AI Voice Assistant"); }
            return;
        }
        EnableDisplayScaling();
        try {
        if(args.Length>0) { WakeSettings.BackgroundAllowed=false;Diagnostics.Run(args);return; }
        bool first;using(var single=new Mutex(true,"Local\\ShrutiFloatingOrb",out first)) {
            if(!first)return;
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            if(!ShrutiSheet.Walkthrough(true))return;
            // Load once before activation, so model loading cannot fill the microphone queue.
            // A failed warm-up is recorded; activation still provides the normal visible error.
            try {OfflineSpeech.PrepareModel();}catch(Exception ex){SessionLog.Write("vosk_warmup_error="+ex.GetType().Name);}
            Application.Run(new Shruti());
        }
        }finally{OfflineSpeech.ReleaseModelCache();}
    }
}




