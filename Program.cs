using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

public class Command
{
    public string Kind, Value;
    public Command(string kind, string value) { Kind = kind; Value = value; }
    public static Command Parse(string input)
    {
        string text = input.Trim();
        if (text.StartsWith("hey shruti ", StringComparison.OrdinalIgnoreCase) || text.StartsWith("hey shruti,", StringComparison.OrdinalIgnoreCase))
            text = text.Substring(10).TrimStart(' ', ',', ':');
        else if(text.StartsWith("shruti ",StringComparison.OrdinalIgnoreCase) || text.StartsWith("shruti,",StringComparison.OrdinalIgnoreCase))text=text.Substring(6).TrimStart(' ', ',', ':');
        string lower = text.ToLowerInvariant().TrimEnd('.', '!', '?');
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
    public static async Task<string> Execute(Command command,CancellationToken token) {
        token.ThrowIfCancellationRequested();
        if(command.Kind=="time")return "It is "+DateTime.Now.ToString("h:mm tt")+".";
        if(command.Kind=="date")return "Today is "+DateTime.Now.ToString("dddd, d MMMM yyyy")+".";
        if(command.Kind=="datetime")return "It is "+DateTime.Now.ToString("dddd, d MMMM yyyy, h:mm tt")+".";
        if(command.Kind=="help")return "Tap Left Alt and ask a question. I can open Calculator, Notepad or your browser, search Google, and tell the date and time. Tap Left Alt while listening to submit early, or while speaking to interrupt.";
        bool app=command.Kind=="app" && (command.Value=="calc.exe" || command.Value=="notepad.exe");
        Uri address;
        bool url=command.Kind=="url" && Uri.TryCreate(command.Value,UriKind.Absolute,out address) && address.Scheme=="https" &&
            (address.Host=="www.google.com" || address.Host=="www.youtube.com" || address.Host=="chatgpt.com");
        if(!app && !url)throw new InvalidOperationException("That desktop action is not supported.");
        string name=command.Value=="notepad.exe"?"Notepad":"Calculator";
        Process launched=null;
        try {
            launched=Process.Start(new ProcessStartInfo(app?System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),command.Value):command.Value) { UseShellExecute=true });
            if(app && launched!=null) {
                for(int attempt=0;attempt<20;attempt++) {
                    token.ThrowIfCancellationRequested();launched.Refresh();
                    if(launched.HasExited)break;
                    if(launched.MainWindowHandle!=IntPtr.Zero) {SessionLog.Write("action=app result=window_observed");return "I opened "+name+".";}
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
    readonly StreamingSpeech speech;
    readonly LocalBrain brain;
    readonly AssistantOrb orb=new AssistantOrb();
    readonly System.Windows.Forms.Timer frames=new System.Windows.Forms.Timer { Interval=50 };
    readonly SemaphoreSlim brainGate=new SemaphoreSlim(1,1);
    readonly SemaphoreSlim microphoneGate=new SemaphoreSlim(1,1);
    readonly NotifyIcon tray=new NotifyIcon();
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
    internal Shruti(Func<CancellationToken,Task<string>> diagnosticInput, Uri diagnosticSpeechEndpoint=null, Func<CancellationToken,byte[]> diagnosticAudio=null, string diagnosticProvider=null) {
        if(diagnosticProvider!=null && diagnosticInput==null)throw new ArgumentException("A test provider override requires diagnostic input.");
        brain=diagnosticProvider==null?new LocalBrain():new LocalBrain(diagnosticProvider);
        speech=diagnosticSpeechEndpoint==null?new StreamingSpeech():new StreamingSpeech(diagnosticSpeechEndpoint);
        this.diagnosticInput=diagnosticInput;this.diagnosticAudio=diagnosticAudio;
        orb.UseExternalClock();
        try { var parts=System.IO.File.ReadAllText(settings).Split(',');corner=Math.Max(0,Math.Min(3,int.Parse(parts[0])));monitor=Math.Max(0,int.Parse(parts[1])); } catch { }
        PositionOrb();
        var menu=new ContextMenuStrip();

        menu.Items.Add("Stop",null,delegate { CancelCurrent(); });
        var corners=new ToolStripMenuItem("Position");
        string[] labels={"Top left","Top right","Bottom left","Bottom right"};
        for(int i=0;i<4;i++) { int choice=i;corners.DropDownItems.Add(labels[i],null,delegate { corner=choice;PositionOrb();SavePosition(); }); }
        menu.Items.Add(corners);
        menu.Items.Add("Move to next screen",null,delegate { monitor=(monitor+1)%Screen.AllScreens.Length;PositionOrb();SavePosition(); });
        menu.Items.Add("Last error",null,delegate { MessageBox.Show(lastError,"Shruti",MessageBoxButtons.OK,MessageBoxIcon.Information); });
        // Explicit local inspection only: these values stay in RAM and are never logged.
        menu.Items.Add("Last heard",null,delegate { MessageBox.Show(DiagnosticLastRequest??"No completed request yet.","Shruti — last recognized request",MessageBoxButtons.OK,MessageBoxIcon.Information); });
        menu.Items.Add("Last answer",null,delegate { MessageBox.Show(DiagnosticLastAnswer??"No answer generated yet.","Shruti — last AI answer",MessageBoxButtons.OK,MessageBoxIcon.Information); });
        menu.Items.Add("Restart",null,delegate { Environment.ExitCode=42;Close(); });
        menu.Items.Add("Exit",null,delegate { Close(); });
        tray.Text="Shruti — tap Left Alt";tray.Icon=SystemIcons.Application;tray.ContextMenuStrip=menu;tray.Visible=true;
        frames.Tick+=delegate { DrawFrame(); };
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=DisplayChanged;
        Microsoft.Win32.SystemEvents.SessionSwitch+=SessionChanged;
        // Create a native handle for the hook/message loop, without ever showing the window.
        var nativeHandle=Handle;
        try { keyboard=new LeftAltHook();keyboard.Activated+=delegate { if(!closing) BeginInvoke(new Action(ActivateListening)); }; }
        catch(Exception ex) { RecordError(ex.Message); }
    }
    protected override void SetVisibleCore(bool value) { base.SetVisibleCore(value && interactionVisible); }
    void Transition(ConversationState next,string reason) {
        if(lifecycle!=next)SessionLog.Write("state="+lifecycle+"->"+next+" reason="+reason);
        lifecycle=next;
        if(next==ConversationState.HIDDEN) { brain.Reset();interactionVisible=false;frames.Stop();Hide(); }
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
    void SessionChanged(object sender,Microsoft.Win32.SessionSwitchEventArgs e) {
        if(closing || !IsHandleCreated)return;
        BeginInvoke(new Action(delegate {
            paused=e.Reason==Microsoft.Win32.SessionSwitchReason.SessionLock;
            if(paused) CancelCurrent(); else if(interactionVisible) frames.Start();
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
        lastError=error;tray.Text="Shruti — check Last error in tray menu";
        if(diagnosticInput==null && tray.Visible)tray.ShowBalloonTip(5000,"Shruti needs attention","Open Last error in Shruti's tray menu, then press Left Alt to retry. Stop or Exit is also available.",ToolTipIcon.Warning);
    }
    void CancelCurrent() {
        if(request!=null)request.Cancel();speech.Cancel("stop_or_exit");microphoneLevel=0;Transition(ConversationState.HIDDEN,"explicit_cancel");
    }
    void ActivateListening() {
        if(closing || paused)return;
        if(lifecycle==ConversationState.LISTENING && request!=null) { Interlocked.Exchange(ref finishRequested,1);SessionLog.Write("finish_requested=left_alt");return; }
        if(request!=null)request.Cancel();speech.Cancel("left_alt_activation");
        Interlocked.Exchange(ref finishRequested,0);var session=new CancellationTokenSource();request=session;
        Transition(ConversationState.LISTENING,"activation");tray.Text="Shruti — tap Left Alt";
        interactionVisible=true;DrawFrame();Show();frames.Start();
        pending=Conversation(session);
    }
    string CaptureTurn(Func<CancellationToken,byte[]> read,OfflineSpeech decoder,Stopwatch watch,bool followup,CancellationTokenSource session,AudioPreRoll.Frame[] seed=null,CancellationToken? captureToken=null,Func<byte[]> drainReady=null) {
        var token=captureToken??session.Token;var turn=new SpeechTurn();var vad=new SpeechActivity();bool announced=false,wasVoice=false;double nextStatus=watch.Elapsed.TotalSeconds+2;
        byte[] pendingFrame=null;bool manualPending=false;long processedBytes=0;int drained=0;string previousPartial="";
        double followupStart=watch.Elapsed.TotalSeconds;
        SessionLog.Write("listening_threshold_seconds="+turn.EndOfUtteranceSilenceSeconds);
        if(seed!=null && seed.Length>0) {
            foreach(var frame in seed){processedBytes+=frame.Data.Length;turn.Observe(frame.Time,false,decoder.Accept(frame.Data),decoder.Partial());}
            turn.Observe(watch.Elapsed.TotalSeconds,true,"","");
            SessionLog.Write("interruption_preroll_frames="+seed.Length+" replayed_to_vosk=true");
        }
        while(true) {
            token.ThrowIfCancellationRequested();var data=pendingFrame??read(token);pendingFrame=null;processedBytes+=data.Length;double now=watch.Elapsed.TotalSeconds;
            microphoneLevel=Math.Min(1,Microphone.Level(data)/35f);
            string segment=decoder.Accept(data);string partial=decoder.Partial();bool voice=vad.Observe(data);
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
                if(turn.TrySubmit(now,manual)) {SessionLog.Write("listening_end="+(manual?"explicit_finish":"silence_threshold")+" silence_seconds="+turn.Silence(now).ToString("F1",System.Globalization.CultureInfo.InvariantCulture));return captured;}
                // Empty final results never submit; keep listening with a clean recognizer.
                decoder.Reset();turn=new SpeechTurn();manualPending=false;announced=false;followupStart=now;SessionLog.Write("listening_end=empty_result_ignored");
                if(followup)BeginInvoke(new Action(delegate {if(!closing && request==session && !token.IsCancellationRequested)Transition(ConversationState.WAITING_FOR_FOLLOWUP,"empty_recognition_followup_rearmed");}));
            }
            // Follow-up deadline starts only after actual audio completed, and applies only before any user speech.
            if(followup && !vad.Candidate && !turn.Started && now-followupStart>=SpeechTurn.FollowupSeconds) {SessionLog.Write("listening_end=followup_expired");return null;}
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
    sealed class PlaybackListening { public int Interrupted,Finished; }
    async Task<string> SpeakAndCaptureNext(string answer,CancellationTokenSource session) {
        var token=session.Token;
        if(diagnosticInput!=null) {
            await speech.SpeakAsync(answer,token);SessionLog.Write("playback=completed");
            Transition(ConversationState.WAITING_FOR_FOLLOWUP,"playback_complete_followup_timer_started");
            return await Listen(true,session);
        }
        using(var playbackStop=CancellationTokenSource.CreateLinkedTokenSource(token))
        using(var captureStop=CancellationTokenSource.CreateLinkedTokenSource(token)) {
            var state=new PlaybackListening();
            var monitor=MonitorPlayback(answer,session,captureStop.Token,playbackStop,state);
            var playback=speech.SpeakAsync(answer,playbackStop.Token);
            string next=null;Exception failure=null;
            try {
                var first=await Task.WhenAny(playback,monitor);
                if(first==monitor && monitor.IsFaulted) {playbackStop.Cancel();await monitor;}
                try {await playback;SessionLog.Write("playback=completed");}
                catch(OperationCanceledException) {if(token.IsCancellationRequested || Volatile.Read(ref state.Interrupted)==0)throw;SessionLog.Write("playback=stopped reason=voice_interruption");}
                token.ThrowIfCancellationRequested();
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
                    while(true) {
                        monitorToken.ThrowIfCancellationRequested();byte[] data=read(monitorToken);double now=watch.Elapsed.TotalSeconds;
                        preRoll.Add(data,now);bool voice=vad.Observe(data);
                        if(voice){if(now-lastVoice>0.8)onset=now-0.25;lastVoice=now;}
                        string segment=decoder.Accept(data);string partial=decoder.Partial();recent=partial.Length>0?partial:segment.Length>0?segment:recent;
                        if(Volatile.Read(ref state.Finished)==1) {
                            bool pendingUser=now-lastVoice<0.8 && (string.IsNullOrWhiteSpace(recent) || !gate.IsEcho(recent));
                            decoder.Reset();
                            var seed=pendingUser?preRoll.SnapshotFrom(onset-0.25):null;
                            return CaptureTurn(read,decoder,watch,true,session,seed,monitorToken,microphone==null?null:(Func<byte[]>)microphone.TryReadReady);
                        }
                        if(speech.IsPlaying && gate.Observe(now,data.Length/32000.0,voice,vad.Rms,partial.Length>0?partial:segment)) {
                            Interlocked.Exchange(ref state.Interrupted,1);Interlocked.Increment(ref voiceInterruptions);SessionLog.Write("user_interruption=voice sustained_distinct_words=true recognized_characters="+(partial.Length>0?partial:segment).Length);
                            // Cancel this reply's scope only; a stale monitor must not stop a newer reply.
                            SessionLog.Write("speech_cancel_reason=confirmed_voice_interruption");playbackStop.Cancel();
                            BeginInvoke(new Action(delegate {if(!closing && request==session && !session.IsCancellationRequested)Transition(ConversationState.LISTENING,"voice_interruption");}));
                            decoder.Reset();return CaptureTurn(read,decoder,watch,false,session,preRoll.Snapshot(),monitorToken,microphone==null?null:(Func<byte[]>)microphone.TryReadReady);
                        }
                    }
                }}finally{microphoneOpen=false;SessionLog.Write("microphone=closed purpose=playback_monitor");}
            },monitorToken);
        }finally{microphoneGate.Release();}
    }

    async Task Conversation(CancellationTokenSource session) {
        var token=session.Token;bool followup=false;string carried=null;bool hasCarried=false;
        try {
            while(true) {
            if(!hasCarried)Transition(followup?ConversationState.WAITING_FOR_FOLLOWUP:ConversationState.LISTENING,followup?"playback_complete_followup_timer_started":"turn_open");
            string text=hasCarried?carried:await Listen(followup,session);hasCarried=false;token.ThrowIfCancellationRequested();microphoneLevel=0;
            if(text==null && followup) { Transition(ConversationState.HIDDEN,"followup_timeout");return; }
            if(string.IsNullOrWhiteSpace(text)) { await Task.Delay(50,token);continue; }
            followup=false;Interlocked.Exchange(ref finishRequested,0);
            Transition(ConversationState.THINKING,"request_complete");SessionLog.Write("request=submitted_once id="+Guid.NewGuid().ToString("N")+" characters="+text.Length);
            DiagnosticLastRequest=text;
            // Never show a previous provider's answer as the result of a newly failed request.
            DiagnosticLastAnswer=null;
            var command=Command.Parse(text);string answer;
            if(command.Kind!="unknown") {
                await brainGate.WaitAsync(token);
                try {answer=await DesktopActions.Execute(command,token);token.ThrowIfCancellationRequested();brain.Remember(text,answer);}finally{brainGate.Release();}
            }
            else {
                await brainGate.WaitAsync(token);
                try { DiagnosticAiRequests++;SessionLog.Write("ai=started");answer=await brain.Ask(text,token,DesktopActions.Execute);SessionLog.Write("ai=completed"); } finally { brainGate.Release(); }
            }
            token.ThrowIfCancellationRequested();
            if(string.IsNullOrWhiteSpace(answer))throw new InvalidOperationException("The assistant returned no answer. Press Left Alt to try again.");
            DiagnosticLastAnswer=answer;
            SessionLog.Write("answer=received characters="+answer.Length);SessionLog.Write("tts=request_started");carried=await SpeakAndCaptureNext(answer,session);
            if(carried==null){Transition(ConversationState.HIDDEN,"followup_timeout");return;}hasCarried=true;followup=false;
            token.ThrowIfCancellationRequested();
            }
        } catch(OperationCanceledException) {
            if(!closing && !token.IsCancellationRequested) {
                RecordError("The AI or speech service timed out. Press Left Alt to try again.");
                SessionLog.Write("service_timeout keeping_visible=true");Transition(ConversationState.RECOVERY,"service_timeout_retry");
            }
        }
        catch(Exception ex) { if(!closing && !token.IsCancellationRequested) { RecordError(ex.Message);SessionLog.Write("session_error="+ex.GetType().Name+" keeping_visible=true");Transition(ConversationState.RECOVERY,"error_press_alt_to_retry"); } }
        finally { if(request==session) { request=null;microphoneLevel=0; }session.Dispose(); }
    }
    internal void DiagnosticCancel() { CancelCurrent(); }
    internal int DiagnosticAiRequests { get; private set; }
    int voiceInterruptions;
    internal int DiagnosticVoiceInterruptions {get {return Volatile.Read(ref voiceInterruptions);}}
    internal string DiagnosticLastRequest {get;private set;}
    internal string DiagnosticLastAnswer {get;private set;}
    internal Task DiagnosticRequest() { ActivateListening();return pending; }
    internal AssistantState DiagnosticState { get { return speech.IsPlaying?AssistantState.SPEAKING:AnimationState; } }
    internal ConversationState DiagnosticConversationState { get { return lifecycle; } }
    internal float DiagnosticAmplitude { get { return speech.Amplitude; } }
    internal string DiagnosticError { get { return lastError; } }
    internal bool DiagnosticMicrophoneOpen { get { return microphoneOpen; } }
    internal int DiagnosticModelProcessId {get {return brain.DiagnosticServerPid;}}
    internal int DiagnosticHistoryCount {get {return brain.HistoryCount;}}
    internal string DiagnosticProvider {get {return brain.DiagnosticProvider;}}
    internal long DiagnosticDecodedAudioBytes {get {return speech.DiagnosticDecodedBytes;}}
    internal long DiagnosticDeliveredAudioBytes {get {return speech.DiagnosticDeliveredBytes;}}
    protected override void OnFormClosed(FormClosedEventArgs e) {
        ReleaseResources();base.OnFormClosed(e);
    }
    protected override void Dispose(bool disposing) {
        if(disposing)ReleaseResources();base.Dispose(disposing);
    }
    void ReleaseResources() {
        if(closing)return;
        closing=true;CancelCurrent();frames.Stop();frames.Dispose();if(keyboard!=null)keyboard.Dispose();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=DisplayChanged;Microsoft.Win32.SystemEvents.SessionSwitch-=SessionChanged;
        tray.Visible=false;tray.Dispose();orb.Dispose();speech.Dispose();
        // Finish cancellation continuations before disposing the shared model process.
        var deadline=Stopwatch.StartNew();while(!pending.IsCompleted && deadline.ElapsedMilliseconds<3000) { Application.DoEvents();Thread.Sleep(10); }
        brain.Dispose();
    }
    [STAThread] public static void Main(string[] args) {
        SessionLog.Write("desktop_inworld_key_present="+(!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("INWORLD_API_KEY"))));
        Environment.SetEnvironmentVariable("INWORLD_API_KEY",null,EnvironmentVariableTarget.Process);
        Environment.SetEnvironmentVariable("GEMINI_API_KEY",null,EnvironmentVariableTarget.Process);
        Environment.SetEnvironmentVariable("OPENROUTER_API_KEY",null,EnvironmentVariableTarget.Process);
        EnableDisplayScaling();
        try {
        if(args.Length>0) { Diagnostics.Run(args);return; }
        bool first;using(var single=new Mutex(true,"Local\\ShrutiFloatingOrb",out first)) {
            if(!first)return;
            // Load once before activation, so model loading cannot fill the microphone queue.
            // A failed warm-up is recorded; activation still provides the normal visible error.
            try {OfflineSpeech.PrepareModel();}catch(Exception ex){SessionLog.Write("vosk_warmup_error="+ex.GetType().Name);}
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new Shruti());
        }
        }finally{OfflineSpeech.ReleaseModelCache();}
    }
}




