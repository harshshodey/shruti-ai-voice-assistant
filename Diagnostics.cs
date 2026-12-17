using System;
using System.Diagnostics;
using System.IO;
using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using System.Text;
using System.Threading;

public static class Diagnostics
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetWindowLongPtr(IntPtr window,int index);
    static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    static System.Collections.Generic.List<byte[]> WaveFrames(string path) {
        var result=new System.Collections.Generic.List<byte[]>();
        using(var wave=new NAudio.Wave.WaveFileReader(path)) {
            var buffer=new byte[3200];int size;
            while((size=wave.Read(buffer,0,buffer.Length))>0) {var frame=new byte[size];Array.Copy(buffer,frame,size);result.Add(frame);}
        }
        return result;
    }
    public static void Run(string[] args)
    {
        string report = args.Length > 1 ? args[1] : null;
        try {
            var output = new StringBuilder();
            if (args[0].StartsWith("--conversation-",StringComparison.Ordinal)) {
                output.Append(ConversationDiagnostics.Run(args[0],report));
            } else if (args[0].StartsWith("--wake-",StringComparison.Ordinal)) {
                output.Append(WakeDiagnostics.Run(args[0]));
            } else if (args[0] == "--weather-live-test") {
                Require(Command.Parse("what is the weather tomorrow").Kind=="weather_location","Missing city is clarified");
                Require(Command.Parse("what is the weather in Nashik tomorrow").Kind=="weather_tomorrow","Day after city");
                Require(Command.Parse("what is the weather forecast meaning").Kind=="unknown","Definition is not weather lookup");
                Require(Command.Parse("weather in Nashik &key=secret").Kind=="weather_location","Reject non-location syntax");
                var command=Command.Parse("Hey Shruti, what is the weather tomorrow in Nashik?");
                Require(command.Kind=="weather_tomorrow" && command.Value=="nashik","Weather voice command routing");
                string actual=DesktopActions.Execute(command,CancellationToken.None).GetAwaiter().GetResult();
                Require(actual.StartsWith("The Open-Meteo forecast for Nashik, India, tomorrow,") && actual.Contains("degrees Celsius"),actual);
                output.AppendLine(actual);
                output.AppendLine("Live HTTPS geocoding and tomorrow forecast via desktop action passed. No microphone or Chloe playback was used.");
            } else if (args[0] == "--timer-test") {
                var now=DateTimeOffset.UtcNow;
                var timer=new VoiceTimer(()=>now);
                int expired=0;
                Action notify=delegate {expired++;};
                using(var decoder=new OfflineSpeech()) {
                    var audio=WakeDiagnostics.Synthetic("Set a timer for fifteen minutes.");
                    var transcript=new StringBuilder();
                    for(int offset=0;offset<audio.Length;offset+=3200) {
                        var frame=new byte[Math.Min(3200,audio.Length-offset)];
                        Buffer.BlockCopy(audio,offset,frame,0,frame.Length);
                        transcript.Append(decoder.Accept(frame)).Append(' ');
                    }
                    transcript.Append(decoder.Finish());
                    var spoken=Command.Parse(System.Text.RegularExpressions.Regex.Replace(transcript.ToString().Trim(),@"\s+"," "));
                    Require(spoken.Kind=="timer_start" && spoken.Value=="900","Actual Vosk timer recognition: "+transcript);
                    Require(timer.Execute(spoken,notify)=="Timer set for 15 minutes.","Schedule full requested duration");
                }
                Require(timer.Execute(Command.Parse("please set a timer for five minutes"),notify).Contains("already running"),"Do not replace an active timer");
                foreach(string phrase in new[]{"have you set the timer","did you set my timer","is my timer running","how many minutes and seconds are remaining to my timer","how much time is remaining for my timer","how long is left on the timer"}) {
                    Require(Command.Parse(phrase).Kind=="timer_status","Timer status routing: "+phrase);
                    Require(timer.Execute(Command.Parse(phrase),notify)=="15 minutes left on your timer.","Status uses real countdown");
                }
                Require(Command.Parse("timer please").Kind=="timer_clarify","Unclear timer requests cannot reach AI");
                now=now.AddSeconds(899);timer.CheckExpiry(notify);
                Require(expired==0 && timer.Execute(Command.Parse("how much time is left on my timer"),notify)=="1 second left on your timer.","Correct remaining duration");
                now=now.AddSeconds(1);timer.CheckExpiry(notify);timer.CheckExpiry(notify);
                Require(expired==1 && timer.Execute(Command.Parse("timer status"),notify)=="There is no timer running.","Fire exactly once");
                Require(Command.Parse("Hey Shruti, set a timer for 1.5 minutes.").Value=="90","Decimal duration and wake prefix");
                Require(timer.Execute(Command.Parse("start my timer for one minute"),notify)=="Timer set for 1 minute.","Start again after expiry");
                Require(timer.Execute(Command.Parse("cancel the timer"),notify)=="Timer cancelled.","Cancel active timer");
                now=now.AddMinutes(2);timer.CheckExpiry(notify);
                Require(expired==1,"Cancellation prevents an alert");
                Require(Command.Parse("set a timer for 5 minutes and 10 seconds").Value=="310","Compound duration is summed exactly");
                foreach(var bad in new[]{"set a timer","set a timer for zero seconds","set a timer for minus five minutes","set a timer for 25 hours","set a timer for 5 minutes and 10 minutes","set a timer for .5 seconds","set a timer for 1,000 seconds"})
                    Require(Command.Parse(bad).Kind=="timer_invalid","Invalid duration must not run: "+bad);
                Require(Command.Parse("how do I set a timer for ten minutes").Kind=="unknown","An explanation request is not an action");
                output.AppendLine("Synthetic spoken request through actual offline Vosk, 15-minute timer creation, remaining time, duplicate prevention, one-shot expiry, cancellation and input limits passed. Clock was simulated; no live microphone, Chloe, or visible Windows notification was tested.");
            } else if (args[0] == "--self-test") {
                string[,] cases = {
                    { "open calculator", "app", "calc.exe" },
                    { "  OPEN NOTEPAD  ", "app", "notepad.exe" },
                    { "Hey Shruti, search for Nashik & Pune", "url", "https://www.google.com/search?q=Nashik%20%26%20Pune" },
                    { "search for café", "url", "https://www.google.com/search?q=caf%C3%A9" },
                    { "delete all files", "unknown", "" },
                    { "cmd.exe /c anything", "unknown", "" },
                    { "call Jordan", "whatsapp_prepare", "Jordan" },
                    { "", "unknown", "" },
                    { "what time is it", "time", "" },
                    { "open calculator!", "app", "calc.exe" },
                    { "hey shrutish open calculator", "unknown", "" }
                };
                for (int i = 0; i < cases.GetLength(0); i++) {
                    var c = Command.Parse(cases[i, 0]); Require(c.Kind == cases[i, 1] && c.Value == cases[i, 2], "Command case " + i);
                }
                var gate = new WakeGate(); bool woke; var now = DateTime.UtcNow;
                Require(gate.Consume("open calculator", now, out woke) == null && !woke, "No action without wake");
                Require(gate.Consume("hey assistant open calculator", now, out woke) == "open calculator" && woke, "Combined wake request");
                Require(gate.Consume("hey shruti", now, out woke) == "" && woke, "Wake alone");
                Require(gate.Consume("what time is it", now.AddSeconds(2), out woke) == "what time is it", "Next utterance");
                Require(gate.Consume("open notepad", now.AddSeconds(3), out woke) == null, "Disarmed after one request");
                gate.Consume("hey assistant", now, out woke);
                Require(gate.Consume("open notepad", now.AddSeconds(13), out woke) == null, "Expired wake");
                Require(gate.Consume("they said hey shruti", now.AddSeconds(14), out woke) == null, "Wake must start utterance");
                Require(Microphone.Level(new byte[] { 0, 0, 0, 128 }) == 100, "Full-scale negative audio");
                output.AppendLine("11 command cases, 7 wake-state cases, and PCM level test passed.");
            } else if (args[0] == "--missing-key-pipeline-test") {
                string fixture=Path.Combine(Path.GetDirectoryName(report),"normal-question.wav");
                string recognized=OfflineSpeech.DecodeWave(fixture);
                Require(recognized.Contains("variable"),"Vosk fixture recognition");
                int supplied=0;
                using(var form=new Shruti(token=>{supplied++;return System.Threading.Tasks.Task.FromResult(recognized);})) {
                    var task=form.DiagnosticRequest();var watch=Stopwatch.StartNew();
                    while(!task.IsCompleted && watch.Elapsed.TotalSeconds<100){System.Windows.Forms.Application.DoEvents();Thread.Sleep(10);}
                    Require(task.IsCompleted,"Pipeline completed or reported error within timeout");
                    Require(supplied==1 && form.DiagnosticAiRequests==1,"Recognized utterance reaches actual AI exactly once");
                    Require(form.DiagnosticError.Contains("INWORLD_API_KEY"),"Missing-key failure explains precise recovery");
                    Require(!form.Visible && form.DiagnosticConversationState==ConversationState.HIDDEN,"Failed TTS restores hidden standby");
                    Require(!form.DiagnosticMicrophoneOpen,"Capture released on failure");
                    form.DiagnosticCancel();Require(!form.Visible,"Stop hides recovery orb");form.Close();
                }
                output.AppendLine("Actual Vosk fixture -> exactly one actual local AI request -> generated answer -> production TTS HTTP 503 missing-key failure -> reported error -> hidden standby -> Stop. No fresh audio was generated; not a human microphone test.");
            } else if (args[0] == "--context-test") {
                using(var local=new LocalBrain()) {
                    local.Remember("Open Notepad.","I opened Notepad.");
                    var answer=local.Ask("What can I use it for? Mention the application's name.",CancellationToken.None).GetAwaiter().GetResult();
                    Require(answer.ToLowerInvariant().Contains("notepad"),"Actual local model retains action context");
                    Require(local.HistoryCount==4,"Action and answer retained in session");local.Reset();Require(local.HistoryCount==0,"Session reset clears context");
                    output.AppendLine("Actual Qwen action-context follow-up passed: "+answer+"\nHistory reset passed. This test seeds an action result; it does not itself launch Notepad.");
                }
            } else if(args[0]=="--gemini-smoke-live-test") {
                using(var brain=new LocalBrain("Gemini")) {
                    var watch=Stopwatch.StartNew();string answer=brain.Ask("Explain what an application means in programming in two clear sentences.",CancellationToken.None).GetAwaiter().GetResult();
                    Require(!string.IsNullOrWhiteSpace(answer) && brain.DiagnosticProvider=="Gemini","Real Gemini answer required");
                    output.AppendLine("Actual Gemini response: "+answer);output.AppendLine("Generation seconds: "+watch.Elapsed.TotalSeconds.ToString("F2")+". No local fallback; this text-generation check does not test Gemini-to-Chloe.");
                }
            } else if(args[0]=="--openrouter-contract-test") {
                output.AppendLine(ProviderDiagnostics.Contract());
            } else if(args[0]=="--qwen-quality-comparison") {
                output.Append(ProviderDiagnostics.CompareQwen(report));
            } else if(args[0]=="--openrouter-quality-live-test") {
                // Keep detailed stage evidence if the live run fails partway through.
                string stageReport=Path.Combine(Path.GetDirectoryName(report),"openrouter-five-prompts-private.txt");
                output.Append(ProviderDiagnostics.OpenRouterLive(stageReport));
            } else if (args[0] == "--gemini-connection-live-test" || args[0] == "--openrouter-connection-live-test") {
                string testedProvider=args[0].StartsWith("--openrouter",StringComparison.Ordinal)?"OpenRouter":"Gemini";
                if(testedProvider=="Gemini")Require(BrainSettings.Load().GeminiModel=="gemini-3.8-flash","Live test requires the preserved Gemini model; saved provider is unchanged");
                int inputs=0;
                const string prompt="Explain what an application means in programming in two clear sentences.";
                using(var form=new Shruti(async token=> {
                    if(++inputs==1){await System.Threading.Tasks.Task.Delay(250,token);return prompt;}
                    await System.Threading.Tasks.Task.Delay(TimeSpan.FromSeconds(SpeechTurn.FollowupSeconds),token);return "";
                },null,null,testedProvider)) {
                    form.Show();System.Windows.Forms.Application.DoEvents();
                    var pending=form.DiagnosticRequest();bool thinking=false,speaking=false;float peak=0;
                    var duration=Stopwatch.StartNew();
                    while(!pending.IsCompleted && duration.Elapsed.TotalSeconds<180) {
                        thinking|=form.DiagnosticState==AssistantState.THINKING;speaking|=form.DiagnosticState==AssistantState.SPEAKING;
                        peak=Math.Max(peak,form.DiagnosticAmplitude);
                        if(form.DiagnosticConversationState!=ConversationState.HIDDEN)Require(form.Visible,"Active cloud conversation must remain visible");
                        System.Windows.Forms.Application.DoEvents();Thread.Sleep(10);
                    }
                    Require(pending.IsCompleted,"Live pipeline exceeded 180 seconds");pending.GetAwaiter().GetResult();
                    bool generated=!string.IsNullOrWhiteSpace(form.DiagnosticLastAnswer);
                    output.AppendLine("Actual prompt: "+prompt);
                    output.AppendLine(testedProvider+" non-empty response received by production conversation: "+generated+"; one AI request: "+(form.DiagnosticAiRequests==1)+"; thinking state observed: "+thinking+".");
                    output.AppendLine("Actual speech playback observed: "+speaking+"; orb peak amplitude: "+peak.ToString("0.000")+"; elapsed seconds: "+duration.Elapsed.TotalSeconds.ToString("F2")+".");
                    if(generated)File.WriteAllText(Path.Combine(Path.GetDirectoryName(report),testedProvider.ToLowerInvariant()+"-connection-answer.txt"),form.DiagnosticLastAnswer);
                    if(form.DiagnosticError!="No errors.") {
                        output.AppendLine("Pipeline error: "+form.DiagnosticError);
                        output.AppendLine(testedProvider+"-to-Chloe complete playback: NOT PASSED. No fallback used.");
                        if(report!=null)File.WriteAllText(report,output.ToString());Environment.ExitCode=1;return;
                    }
                    Require(generated && form.DiagnosticAiRequests==1 && form.DiagnosticLastRequest==prompt,"Exactly one real cloud answer for the requested prompt");
                    Require(thinking && speaking && peak>0.01f,"Thinking and audio-reactive speaking lifecycle");
                    Require(!form.Visible && form.DiagnosticState==AssistantState.IDLE && form.DiagnosticConversationState==ConversationState.HIDDEN,"Complete playback and follow-up timeout return to hidden idle");
                    Require(!form.DiagnosticMicrophoneOpen && form.DiagnosticModelProcessId==0,"No capture or local Qwen process used");
                    output.AppendLine(testedProvider+" -> existing fresh Inworld Chloe -> Windows output playback completion -> audio-reactive orb -> follow-up wait -> hidden idle PASSED.");
                    output.AppendLine("This uses the exact public text prompt through the production pipeline. It does not verify human microphone recognition, a physical Alt keypress, or subjective audibility; inspect matching server/playback logs for fresh synthesis and device drain.");
                }
            } else if (args[0] == "--gemini-contract-test") {
                Require(BrainSettings.Load().GeminiModel=="gemini-3.8-flash","Existing Gemini model is preserved");
                var messages=new System.Collections.Generic.List<System.Collections.Generic.Dictionary<string,string>> {
                    new System.Collections.Generic.Dictionary<string,string>{{"role","system"},{"content","Reply briefly."}},
                    new System.Collections.Generic.Dictionary<string,string>{{"role","user"},{"content","hello"}}
                };
                foreach(int status in new[]{200,429,403,404,503,500})using(var client=new System.Net.Http.HttpClient(new GeminiMockHandler(status))) {
                    bool failed=false;
                    try {var answer=GeminiProvider.GenerateWithClient(client,"gemini-3.8-flash",messages,CancellationToken.None).GetAwaiter().GetResult();Require(answer.reply=="Hello from mock.","Gemini text parsing");}
                    catch(InvalidOperationException ex){failed=true;Require(!ex.Message.Contains("private-provider-body"),"No provider body leakage");if(status==503)Require(ex.Message.Contains("GEMINI_API_KEY"),"Missing key recovery is explicit");if(status==500)Require(ex.Message.Contains("unavailable"),"Upstream availability error is explicit");}
                    Require(failed==(status!=200),"Gemini HTTP failure handled");
                }
                output.AppendLine("Desktop loopback-only Gemini request/text parsing and sanitized 429/403/404 errors passed with mocked HTTP. No key or Google URL is present in the desktop request. Saved provider selection was not changed; no fallback was used.");
            } else if(args[0]=="--model-action-policy-test") {
                Require(Command.FromModel("open_notepad","","Could you please launch Notepad for me?").Value=="notepad.exe","Natural explicit request maps to existing Notepad handler");
                Require(Command.FromModel("search","variables in C","Please look up variables in C").Value.StartsWith("https://www.google.com/search?q="),"Search is escaped and confined to Google");
                foreach(var item in new[]{new[]{"open_notepad","","Tell a story where a student opens Notepad"},new[]{"delete_files","","Delete my files"},new[]{"open_browser","https://evil.example","Open browser"},new[]{"search","private","What does search mean?"}}) {
                    bool rejected=false;try{Command.FromModel(item[0],item[1],item[2]);}catch(InvalidOperationException){rejected=true;}Require(rejected,"Unsupported/hypothetical/parameter-smuggling action rejected");
                }
                foreach(string provider in new[]{"Gemini","OpenRouter"})using(var brain=new LocalBrain(provider)){for(int i=0;i<30;i++)brain.Remember("question "+i,"answer "+i);Require(brain.HistoryCount==48,provider+" retains 24 whole turns");brain.Reset();Require(brain.HistoryCount==0,"Session end clears history");}
                output.AppendLine("Action allowlist/current-user-intent checks and 24-turn whole-pair history trimming/reset passed. No desktop action or provider request executed.");
            } else if(args[0]=="--qwen-comparison-test") {
                using(var qwen=new LocalBrain("Qwen")) {
                    var answer=qwen.Ask("What does an application mean?",CancellationToken.None).GetAwaiter().GetResult();
                    Require(qwen.DiagnosticProvider=="Qwen" && answer.Length>30,"Explicit Qwen comparison generates a complete answer");
                    File.WriteAllText(Path.Combine(Path.GetDirectoryName(report),"qwen-comparison-sample.md"),"# Explicit local Qwen comparison\n\nPublic test prompt: What does an application mean?\n\n"+answer);
                    output.AppendLine("Actual local Qwen comparison passed; answer_characters="+answer.Length+". This is an explicitly selected test provider, not a fallback. Production settings remain Gemini.");
                }
            } else if(args[0]=="--gemini-quality-live-test") {
                Require(BrainSettings.Load().Provider=="Gemini","Gemini selected");
                var samples=new StringBuilder("# Public test prompts: Gemini 3.8 Flash\n\nNo microphone transcript or credential is recorded here.\n\n");
                string[] prompts={"What does an application mean?","Explain how a computer program works as if I am completely new to programming.","Give me a real-world example.","Tell me an engaging short story about a student who learns programming.","Explain that story's lesson in simple words.","How can I learn basic programming in two weeks with one hour a day and no budget? Give practical steps."};
                using(var brain=new LocalBrain()) {
                    for(int i=0;i<prompts.Length;i++) {
                        var watch=Stopwatch.StartNew();string answer=brain.Ask(prompts[i],CancellationToken.None).GetAwaiter().GetResult();
                        Require(brain.DiagnosticProvider=="Gemini" && brain.DiagnosticServerPid==0 && brain.DiagnosticFinishReason=="stop","Actual Gemini response without local-model fallback");
                        Require(answer.Length>30 && answer.Length<=4000 && !answer.Contains("```") && !answer.Contains("|---"),"Complete spoken reply within audio limit");
                        if(i==3)Require(answer.Length>250,"Story contains substantive narrative");
                        samples.Append("## Prompt "+(i+1)+"\n"+prompts[i]+"\n\n"+answer+"\n\n");
                        output.AppendLine("Actual gemini-3.8-flash prompt "+(i+1)+": finish=STOP; reply_characters="+answer.Length+"; history_messages="+brain.HistoryCount+"; elapsed_seconds="+watch.Elapsed.TotalSeconds.ToString("F2")+"; local_model_started=false.");
                    }
                    Require(brain.HistoryCount==12,"All six turns retained");brain.Reset();Require(brain.HistoryCount==0,"History reset");
                }
                File.WriteAllText(Path.Combine(Path.GetDirectoryName(report),"gemini-quality-samples.md"),samples.ToString());
                using(var qwen=new LocalBrain("Qwen")) {
                    var watch=Stopwatch.StartNew();string answer=qwen.Ask(prompts[0],CancellationToken.None).GetAwaiter().GetResult();
                    Require(qwen.DiagnosticProvider=="Qwen","Comparison uses explicit local Qwen, not fallback");
                    File.AppendAllText(Path.Combine(Path.GetDirectoryName(report),"gemini-quality-samples.md"),"## Explicit Qwen comparison: same simple prompt\n"+prompts[0]+"\n\n"+answer+"\n");
                    output.AppendLine("Explicit Qwen comparison: reply_characters="+answer.Length+"; elapsed_seconds="+watch.Elapsed.TotalSeconds.ToString("F2")+". Preferred settings remain Gemini.");
                }
                output.AppendLine("Six actual Developer API replies plus follow-up/story lesson context. Public prompt samples saved separately for qualitative review. No TTS or human microphone test in this mode.");
            } else if (args[0] == "--brain-health-test") {
                using(var local=new LocalBrain()) {
                    var watch=Stopwatch.StartNew();var answer=local.Ask("Reply with exactly: Hello! Shruti is working.",CancellationToken.None).GetAwaiter().GetResult();
                    Require(!string.IsNullOrWhiteSpace(answer),"Actual AI reply nonempty");
                    output.AppendLine("Existing local Qwen reply in "+watch.Elapsed.TotalSeconds.ToString("F2")+" seconds: "+answer);
                }
            } else if (args[0] == "--playback-drain-test") {
                var pcm=new NAudio.Wave.BufferedWaveProvider(new NAudio.Wave.WaveFormat(16000,16,1)){ReadFully=false,BufferDuration=TimeSpan.FromSeconds(2)};
                var meter=new PlaybackMeter(pcm);var buffer=new byte[3200];
                Require(meter.Read(buffer,0,buffer.Length)==buffer.Length,"Temporary stream starvation must not signal EOF");
                byte[] first=new byte[1600],last=new byte[640];first[0]=7;last[last.Length-2]=9;
                meter.Enqueue(first,0,first.Length);Require(meter.Read(buffer,0,buffer.Length)==buffer.Length,"Streaming reads include padding until EOF");
                meter.Enqueue(last,0,last.Length);meter.MarkComplete();
                Require(meter.Read(buffer,0,buffer.Length)==last.Length && buffer[last.Length-2]==9,"Final queued samples must play before EOF");
                Require(meter.Read(buffer,0,buffer.Length)==0 && meter.AudioBytesDelivered==first.Length+last.Length,"Exact full audio drain");
                for(int round=0;round<30;round++) {
                    var queue=new NAudio.Wave.BufferedWaveProvider(new NAudio.Wave.WaveFormat(16000,16,1)){ReadFully=false};var concurrent=new PlaybackMeter(queue);
                    var producer=System.Threading.Tasks.Task.Run(delegate {for(int i=0;i<100;i++){concurrent.Enqueue(new byte[32],0,32);if(i%10==0)Thread.Sleep(1);}concurrent.MarkComplete();});
                    while(concurrent.Read(buffer,0,buffer.Length)>0)Thread.Sleep(1);producer.GetAwaiter().GetResult();Require(concurrent.AudioBytesDelivered==3200,"Concurrent EOF cannot lose queued audio");
                }
                output.AppendLine("Streaming starvation, final sample retention and 30 concurrent queue/EOF cycles passed. This is a decoder-queue test, not live Inworld or speaker output.");
            } else if (args[0] == "--recognition-accuracy-test") {
                int index=0;
                foreach(string phrase in new[]{"What does a conversation mean?","Explain the different changes in a program.","What is the difference between an application and a conversation?"}) {
                    string wave=Path.Combine(Path.GetDirectoryName(report),"accuracy-"+(++index)+".wav");
                    using(var speaker=new SpeechSynthesizer()) {speaker.SelectVoice("Microsoft Hazel Desktop");speaker.SetOutputToWaveFile(wave,new SpeechAudioFormatInfo(16000,AudioBitsPerSample.Sixteen,AudioChannel.Mono));speaker.Speak(phrase);speaker.SetOutputToNull();}
                    string reference=OfflineSpeech.DecodeWave(wave);
                    using(var decoder=new OfflineSpeech()) {
                        var turn=new SpeechTurn();var vad=new SpeechActivity();double now=0;
                        Action<byte[]> feed=data=>{now+=data.Length/32000.0;turn.Observe(now,vad.Observe(data),decoder.Accept(data),decoder.Partial());};
                        foreach(var frame in WaveFrames(wave))feed(frame);
                        double audioEnd=now;while(!turn.ShouldSubmit(now) || vad.Candidate)feed(new byte[3200]);
                        string final=turn.Finish(decoder.Finish());
                        Require(final==reference,"Turn accumulator must preserve exact full Vosk result, including final words");
                        Require(turn.Silence(now)>=3 && turn.TrySubmit(now,false) && !turn.TrySubmit(now+1,false),"Three-second automatic submission exactly once");
                        output.AppendLine("Fixture "+index+": reference/turn transcript identical; characters="+final.Length+"; plural_changes_recognized="+final.Contains("changes")+"; conversation_recognized="+final.Contains("conversation")+"; application_recognized="+final.Contains("application")+"; endpoint_after_wave_seconds="+(now-audioEnd).ToString("F1")+"; detected_silence_seconds="+turn.Silence(now).ToString("F1")+".");
                    }
                }
                output.AppendLine("Actual small US-English Vosk and synthetic English speech. Full transcript was checked in memory only. This does not measure the user's accent/microphone accuracy.");
            } else if (args[0] == "--microphone-format-test") {
                output.AppendLine("Available Windows inputs: "+Microphone.DescribeDevices());
                using(var microphone=new Microphone()) {
                    var watch=Stopwatch.StartNew();double energy=0;long samples=0;int peak=0,clipped=0;
                    while(watch.Elapsed.TotalSeconds<6){var data=microphone.Read(CancellationToken.None);peak=Math.Max(peak,Microphone.Level(data));for(int i=0;i+1<data.Length;i+=2){int value=BitConverter.ToInt16(data,i);energy+=(value/32768.0)*(value/32768.0);samples++;if(Math.Abs(value)>=32700)clipped++;}}
                    output.AppendLine("Actual input device "+microphone.DeviceId+": "+microphone.DeviceName+". Windows delivered 16000 Hz mono signed 16-bit PCM; processed_bytes="+microphone.ProcessedBytes+"; rms="+Math.Sqrt(energy/Math.Max(1,samples)).ToString("F4")+"; peak_percent="+peak+"; clipped_samples="+clipped+". No audio/transcript saved. This samples current room input; no claim that the user spoke during this check.");
                }
            } else if (args[0] == "--real-mic-playback-test") {
                string wave=Path.Combine(Path.GetDirectoryName(report),"real-mic-initial-fixture.wav");
                using(var speaker=new SpeechSynthesizer()){speaker.SelectVoice("Microsoft Hazel Desktop");speaker.SetOutputToWaveFile(wave,new SpeechAudioFormatInfo(16000,AudioBitsPerSample.Sixteen,AudioChannel.Mono));speaker.Speak("What does conversation mean?");speaker.SetOutputToNull();}
                var frames=WaveFrames(wave);int index=0;Microphone actual=null;Shruti form=null;
                Func<CancellationToken,byte[]> read=token=> {
                    if(index<frames.Count){if(token.WaitHandle.WaitOne(100))token.ThrowIfCancellationRequested();return frames[index++];}
                    if(actual==null && form.DiagnosticState==AssistantState.SPEAKING)actual=new Microphone();
                    if(actual!=null)return actual.Read(token);
                    if(token.WaitHandle.WaitOne(100))token.ThrowIfCancellationRequested();return new byte[3200];
                };
                try {using(form=new Shruti(null,null,read)) {
                    var task=form.DiagnosticRequest();var watch=Stopwatch.StartNew();float peak=0;
                    while(!task.IsCompleted && form.DiagnosticAiRequests<=1 && watch.Elapsed.TotalSeconds<100){peak=Math.Max(peak,form.DiagnosticAmplitude);System.Windows.Forms.Application.DoEvents();Thread.Sleep(10);}
                    bool finishedNaturally=task.IsCompleted;
                    if(!finishedNaturally){form.DiagnosticCancel();while(!task.IsCompleted){System.Windows.Forms.Application.DoEvents();Thread.Sleep(10);}}
                    Require(form.DiagnosticAiRequests==1 && form.DiagnosticVoiceInterruptions==0,"Actual microphone accepted additional speech-like input during playback/follow-up. This room test FAILED; input source is unverified. Test stopped early to avoid repeated provider requests.");
                    Require(finishedNaturally,"Actual microphone playback/follow-up must end naturally, not through test timeout cancellation");
                    Require(form.DiagnosticError=="No errors.",form.DiagnosticError);Require(actual!=null && peak>.01,"Actual microphone opened while fresh Chloe played");
                    Require(form.DiagnosticVoiceInterruptions==0 && form.DiagnosticAiRequests==1,"No uncommanded microphone interruption during this room/playback check");
                    Require(!form.Visible && form.DiagnosticConversationState==ConversationState.HIDDEN,"Complete answer and empty follow-up hid normally");
                    output.AppendLine("Paced fixture question -> actual Qwen/fresh Chloe/Windows playback. Actual microphone "+actual.DeviceId+" ("+actual.DeviceName+") supplied the playing/follow-up monitor. No voice cancellation; one request; peak="+peak.ToString("F2")+"; final hidden. This tests current ambient/playback capture, not a human-spoken question or general speaker echo cancellation.");form.Close();
                }}finally{if(actual!=null)actual.Dispose();}
            } else if (args[0] == "--definition-completion-live-test") {
                using(var brain=new LocalBrain())using(var speech=new StreamingSpeech()) {
                    int index=0;
                    foreach(string question in new[]{"What does conversation mean?","Explain a function in programming.","Give me an example of an application."}) {
                        var answer=brain.Ask(question,CancellationToken.None).GetAwaiter().GetResult();
                        Require(brain.DiagnosticFinishReason=="stop" && answer.Length>=70,"Actual Qwen must generate a substantial normally finished explanation");
                        Require(System.Text.RegularExpressions.Regex.IsMatch(answer,"[.!?][\\\"')]*$"),"Definition must finish its final sentence");
                        var playing=speech.SpeakAsync(answer,CancellationToken.None);float peak=0;
                        while(!playing.IsCompleted){peak=Math.Max(peak,speech.Amplitude);Thread.Sleep(10);}playing.GetAwaiter().GetResult();
                        Require(speech.DiagnosticDecodedBytes>0 && speech.DiagnosticDecodedBytes==speech.DiagnosticDeliveredBytes && peak>.01,"Fresh Chloe reply must drain all decoded audio through actual Windows playback");
                        output.AppendLine("Definition "+(++index)+": Qwen finish=stop; complete response characters="+answer.Length+"; decoded/delivered PCM bytes="+speech.DiagnosticDecodedBytes+"; audio_seconds="+speech.DiagnosticAudioSeconds.ToString("F2")+"; actual playback meter peak="+peak.ToString("F2")+". Fresh Inworld Chloe; no prerecorded assistant audio.");
                    }
                }
                output.AppendLine("Three consecutive actual Qwen -> fresh Inworld -> Windows playback checks. User request input was text; this isolates response/audio completion from microphone recognition and voice interruption.");
            } else if (args[0] == "--turn-policy-test") {
                Require(new SpeechTurn().EndOfUtteranceSilenceSeconds==3,"New configured default is three seconds");
                var longTurn=new SpeechTurn(3);var expected=new System.Collections.Generic.List<string>();
                for(int seconds=1;seconds<=600;seconds++) {
                    string segment="segment "+seconds;expected.Add(segment);longTurn.Observe(seconds,true,segment,"");
                    Require(!longTurn.ShouldSubmit(seconds+2.9),"No total-duration cutoff through ten minutes");
                }
                Require(longTurn.ShouldSubmit(603) && longTurn.TrySubmit(603,false) && !longTurn.TrySubmit(604,true),"Exactly once at three seconds");
                Require(longTurn.Finish("")==string.Join(" ",expected),"All ten-minute segments retained without duplication");
                foreach(double pause in new[]{3.0,7.0}) {
                    var turn=new SpeechTurn(8);turn.Observe(1,true,"first words","");Require(!turn.ShouldSubmit(1+pause),"Pause retained");
                    turn.Observe(1+pause,true,"next words","");Require(!turn.ShouldSubmit(8+pause) && turn.ShouldSubmit(9+pause),"Resumption restarts silence clock");
                }
                var empty=new SpeechTurn(8);Require(!empty.ShouldSubmit(1000) && !empty.TrySubmit(1000,true),"Empty input never submits");
                var manual=new SpeechTurn(8);manual.Observe(1,true,"hello","");Require(manual.TrySubmit(1.1,true) && !manual.TrySubmit(10,false),"Manual fallback once");
                var ring=new AudioPreRoll(3);byte[] first=new byte[]{1,2};ring.Add(first,1);ring.Add(new byte[]{3,4},1.1);Require(object.ReferenceEquals(ring.SnapshotFrom(0.8)[0].Data,first),"Trigger frames preserved byte-for-byte");ring.Add(new byte[]{5,6},5);Require(ring.Snapshot().Length==1,"Pre-roll memory bounded");
                var echo=new BargeInGate("A variable stores a value in a program.");
                for(int i=0;i<20;i++)Require(!echo.Observe(i*.1,.1,true,.03,"a variable stores a value"),"Chloe echo does not trigger");
                bool interrupted=false;for(int i=20;i<25;i++)interrupted|=echo.Observe(i*.1,.1,true,.03,"explain a function instead");Require(interrupted,"Clear distinct speech triggers");
                var noise=new BargeInGate("Hello");for(int i=0;i<50;i++)Require(!noise.Observe(i*.1,.1,false,.003,""),"Background noise does not trigger");
                var suffixEcho=new BargeInGate("Conversation means an exchange of ideas. Changes improve a program.");
                for(int i=0;i<30;i++)Require(!suffixEcho.Observe(i*.1,.1,true,.03,i<15?"conversation mean":"different change"),"Recognized suffix errors in Chloe echo must not interrupt");
                Require(!suffixEcho.IsEcho("no explain that in simpler words"),"Distinct correction is eligible");
                var phantom=new SpeechTurn(3);for(int i=1;i<50;i++)phantom.Observe(i,false,"","background guess "+i);
                Require(!phantom.Started && !phantom.ShouldSubmit(100) && phantom.FollowupExpired(8),"Recognition guesses without voice must not keep followup alive");
                var quiet=new SpeechTurn(3);quiet.Observe(1,true,"hello","");quiet.Observe(3.5,false,"","late decoder guess");Require(quiet.ShouldSubmit(4),"Late decoder output does not postpone actual speech silence");
                output.AppendLine("3-second default/endpoint, ten-minute retention, once-only/manual/empty guards, bounded pre-roll and suffix-aware echo gate passed. Configurable eight-second override separately retains 3/7-second pauses. Simulated timing/text, not a human recording or acoustic echo cancellation test.");
            } else if (args[0] == "--long-recognition-test") {
                string wave=Path.Combine(Path.GetDirectoryName(report),"auto-first.wav");var frames=WaveFrames(wave);
                using(var decoder=new OfflineSpeech()) {
                    var turn=new SpeechTurn(8);var vad=new SpeechActivity();double now=0;
                    Action<byte[]> feed=data=>{now+=data.Length/32000.0;turn.Observe(now,vad.Observe(data),decoder.Accept(data),decoder.Partial());Require(!turn.ShouldSubmit(now),"No premature endpoint during long recording or short pauses");};
                    for(int repeat=0;repeat<24;repeat++) {foreach(var data in frames)feed(data);for(int gap=0;gap<30;gap++)feed(new byte[3200]);}
                    double duration=now;Require(duration>180,"Several minutes of source audio tested");
                    int retained=System.Text.RegularExpressions.Regex.Matches(turn.Text,@"\bvariable\b").Count;Require(retained>=23,"Earlier request content remains accumulated");
                    while(!turn.ShouldSubmit(now)){var data=new byte[3200];now+=.1;turn.Observe(now,vad.Observe(data),decoder.Accept(data),decoder.Partial());}
                    Require(turn.TrySubmit(now,false) && !turn.TrySubmit(now+.1,false),"Long request submits exactly once");
                    output.AppendLine("Actual Vosk/VAD processed "+duration.ToString("F1")+" seconds of repeated speech PCM with three-second pauses, faster than real time. Retained repeated keyword count="+retained+". No early submission; final eight-second silence submitted once. This is recorded synthetic input, not several minutes of human microphone speech.");
                }
            } else if (args[0] == "--auto-turn-live-test" || args[0]=="--voice-interruption-live-test") {
                bool barge=args[0]=="--voice-interruption-live-test";
                string firstWave=Path.Combine(Path.GetDirectoryName(report),"auto-first.wav"),nextWave=Path.Combine(Path.GetDirectoryName(report),"auto-next.wav");
                using(var speaker=new SpeechSynthesizer()) {
                    speaker.SelectVoice("Microsoft Hazel Desktop");
                    speaker.SetOutputToWaveFile(firstWave,new SpeechAudioFormatInfo(16000,AudioBitsPerSample.Sixteen,AudioChannel.Mono));speaker.Speak(barge?"Explain a variable in programming briefly.":"Explain a variable in programming with three simple examples.");speaker.SetOutputToNull();
                    speaker.SetOutputToWaveFile(nextWave,new SpeechAudioFormatInfo(16000,AudioBitsPerSample.Sixteen,AudioChannel.Mono));speaker.Speak(barge?"Explain a function instead please briefly.":"Give me a shorter example.");speaker.SetOutputToNull();
                }
                var firstFrames=WaveFrames(firstWave);var nextFrames=WaveFrames(nextWave);int stage=0,index=0,playbackFrames=0;Shruti form=null;
                Func<CancellationToken,byte[]> audio=token=> {
                    if(token.WaitHandle.WaitOne(100))token.ThrowIfCancellationRequested();
                    if(stage==0){if(index<firstFrames.Count)return firstFrames[index++];stage=1;index=0;}
                    if(stage==1 && ((barge && form.DiagnosticState==AssistantState.SPEAKING && ++playbackFrames>=5) || (!barge && form.DiagnosticConversationState==ConversationState.WAITING_FOR_FOLLOWUP)))stage=2;
                    if(stage==2){if(index<nextFrames.Count)return nextFrames[index++];stage=3;}
                    return new byte[3200];
                };
                float peak=0;
                using(form=new Shruti(null,null,audio)) {
                    var task=form.DiagnosticRequest();var watch=Stopwatch.StartNew();bool speaking=false,thinking=false;
                    while(!task.IsCompleted && watch.Elapsed.TotalSeconds<160) {
                        speaking|=form.DiagnosticState==AssistantState.SPEAKING;thinking|=form.DiagnosticConversationState==ConversationState.THINKING;peak=Math.Max(peak,form.DiagnosticAmplitude);
                        if(form.DiagnosticConversationState!=ConversationState.HIDDEN)Require(form.Visible,"Orb remains visible during every active state");
                        System.Windows.Forms.Application.DoEvents();Thread.Sleep(10);
                    }
                    Require(task.IsCompleted,"Automatic pipeline deadline");Require(form.DiagnosticError=="No errors.",form.DiagnosticError);
                    Require(form.DiagnosticAiRequests==2,"Exactly two automatic actual-AI requests, no second keypress");
                    Require(stage==3 && speaking && thinking && peak>.01 && !form.Visible,"Two fresh spoken answers and follow-up hide");
                    if(barge)Require(form.DiagnosticVoiceInterruptions==1 && form.DiagnosticLastRequest.Contains("explain") && form.DiagnosticLastRequest.Contains("function"),"Voice interruption: count="+form.DiagnosticVoiceInterruptions+" opening_explain="+form.DiagnosticLastRequest.Contains("explain")+" opening_function="+form.DiagnosticLastRequest.Contains("function")+" controlled_fixture_transcript="+form.DiagnosticLastRequest);
                    else Require(form.DiagnosticVoiceInterruptions==0,"No false voice interruption on silence");
                    form.Close();
                }
                output.AppendLine("Paced injected PCM -> production capture loop -> actual Vosk -> automatic 3-second endpoint -> actual Qwen -> fresh Inworld Chloe -> Windows MP3 playback and orb -> "+(barge?"voice interruption with first words preserved":"hands-free follow-up")+" -> second automatic answer -> hidden. Peak="+peak.ToString("F2")+". No manual submission. This is not a human microphone/acoustic test.");
            } else if (args[0] == "--completion-regression-test") {
                var shorter=new SpeechTurn(2);shorter.Observe(1,true,"hello","");Require(!shorter.ShouldSubmit(2.9) && shorter.ShouldSubmit(3),"Silence threshold configurable");
                foreach(string phrase in new[]{"shruti what is the weather like today","writing an email","hello","i need help understanding variables","what is a variable"}) {
                    var turn=new SpeechTurn();turn.Observe(1,true,phrase,"");
                    Require(!turn.ShouldSubmit(3.9) && turn.ShouldSubmit(4.01),"Every request waits for three seconds of continuous silence");
                }
                var incomplete=new SpeechTurn();incomplete.Observe(1,true,"shruti can you help me with","");
                Require(!incomplete.ShouldSubmit(3.9) && incomplete.ShouldSubmit(4.01),"Request uses three seconds of silence");
                incomplete.Observe(3,true,"writing an email","");Require(!incomplete.ShouldSubmit(5.9) && incomplete.ShouldSubmit(6.01),"Resumed speech cancels the pending endpoint");
                Require(incomplete.Finish("")=="shruti can you help me with writing an email","No dropped or duplicated finalized segments");
                var revisions=new SpeechTurn();revisions.Observe(1,true,"","what is time");revisions.Observe(3,false,"","what is thyme");Require(revisions.ShouldSubmit(4.01),"Same-length partial revision cannot postpone speech end forever");
                var vad=new SpeechActivity();var constant=new byte[3200];for(int i=0;i<constant.Length;i+=2){constant[i]=0;constant[i+1]=4;}
                for(int i=0;i<50;i++)vad.Observe(constant);Require(!vad.Candidate,"Steady background energy is learned as noise");
                output.AppendLine("All requests: 3s of silence. Resumption, partial revisions, accumulation and steady-noise regression checks passed.");
            } else if (args[0] == "--normal-recognition-test") {
                string wave=Path.Combine(Path.GetDirectoryName(report),"normal-question.wav");
                using(var speaker=new SpeechSynthesizer()) {
                    speaker.SelectVoice("Microsoft Hazel Desktop");speaker.SetOutputToWaveFile(wave,new SpeechAudioFormatInfo(16000,AudioBitsPerSample.Sixteen,AudioChannel.Mono));
                    speaker.Speak("Shruti, what is a variable in programming?");speaker.SetOutputToNull();
                }
                using(var decoder=new OfflineSpeech()) {
                    var turn=new SpeechTurn();var vad=new SpeechActivity();double now=0;
                    Action<byte[]> feed=data=>{now+=data.Length/32000.0;turn.Observe(now,vad.Observe(data),decoder.Accept(data),decoder.Partial());};
                    using(var reader=new NAudio.Wave.WaveFileReader(wave)){var buffer=new byte[3200];int n;while((n=reader.Read(buffer,0,buffer.Length))>0){var data=new byte[n];Array.Copy(buffer,data,n);feed(data);}}
                    double end=now;while(now-end<11 && (vad.Candidate || !turn.ShouldSubmit(now)))feed(new byte[3200]);
                    Require(turn.ShouldSubmit(now) && now-end>=2 && now-end<5,"Actual Vosk request must submit after the configured three-second silence");
                    Require(turn.Finish(decoder.Finish()).Contains("variable"),"Full recognized request retained");
                    output.AppendLine("Recorded ordinary question through actual Vosk/VAD auto-submitted "+(now-end).ToString("F1")+" seconds after fixture audio ended. This is a fixture test, not a human microphone test.");
                }
            } else if (args[0] == "--real-mic-turn-test") {
                using(var form=new Shruti()) {
                    var task=form.DiagnosticRequest();var timer=Stopwatch.StartNew();bool capture=false,thinking=false,speaking=false;
                    while(timer.Elapsed.TotalSeconds<50 && !task.IsCompleted) {
                        capture|=form.DiagnosticMicrophoneOpen;thinking|=form.DiagnosticConversationState==ConversationState.THINKING;speaking|=form.DiagnosticState==AssistantState.SPEAKING;
                        System.Windows.Forms.Application.DoEvents();Thread.Sleep(10);
                    }
                    form.DiagnosticCancel();while(!task.IsCompleted){System.Windows.Forms.Application.DoEvents();Thread.Sleep(10);}
                    output.AppendLine("REAL MICROPHONE: opened="+capture+", automatic AI transition="+thinking+", actual speech output observed="+speaking+", capture released="+!form.DiagnosticMicrophoneOpen+". No transcript/audio recorded by this diagnostic.");
                    output.AppendLine("Final state before cleanup is documented in metadata-only conversation-debug.log. This result does not claim the speaker was the user or that the request was understood correctly.");form.Close();
                }
            } else if (args[0] == "--dispose-cleanup-test") {
                int modelPid;
                using(var form=new Shruti(token=>System.Threading.Tasks.Task.FromResult("Explain a variable briefly."),new Uri("http://127.0.0.1:1/"))) {
                    var task=form.DiagnosticRequest();var watch=Stopwatch.StartNew();
                    while(!task.IsCompleted && watch.Elapsed.TotalSeconds<30){System.Windows.Forms.Application.DoEvents();Thread.Sleep(10);}
                    Require(task.IsCompleted && form.DiagnosticConversationState==ConversationState.HIDDEN,"Real AI plus unavailable TTS must report error and restore standby");
                    modelPid=form.DiagnosticModelProcessId;Require(modelPid>0,"Actual Qwen model process started");
                    // Deliberately dispose without Close, as happens when a diagnostic assertion fails.
                }
                bool exited;try{using(var model=Process.GetProcessById(modelPid))exited=model.HasExited;}catch(ArgumentException){exited=true;}
                Require(exited,"Form disposal must terminate its owned model process after a failure");
                output.AppendLine("Actual Qwen generated a reply; unavailable TTS reported an error and restored hidden standby; Dispose without Close released the form/capture/audio and terminated its owned model process. No Inworld request made.");
            } else if (args[0] == "--failure-visible-test") {
                using(var form=new Shruti(token=>System.Threading.Tasks.Task.FromResult("what time is it"),new Uri("http://127.0.0.1:1/"))) {
                    var task=form.DiagnosticRequest();var timer=Stopwatch.StartNew();
                    while(!task.IsCompleted && timer.Elapsed.TotalSeconds<15){System.Windows.Forms.Application.DoEvents();Thread.Sleep(10);}
                    Require(task.IsCompleted && !form.Visible && form.DiagnosticConversationState==ConversationState.HIDDEN,"TTS error must restore hidden standby");
                    Require(!form.DiagnosticMicrophoneOpen,"Error releases capture");form.DiagnosticCancel();Require(!form.Visible,"Explicit stop still works");form.Close();
                }
                output.AppendLine("Unavailable speech server reports a tray error and restores hidden standby; explicit Stop still works.");
            } else if (args[0] == "--pause-recognition-test") {
                string first=Path.Combine(Path.GetDirectoryName(report),"unfinished.wav"),second=Path.Combine(Path.GetDirectoryName(report),"continuation.wav");
                using(var speaker=new SpeechSynthesizer()) {
                    speaker.SelectVoice("Microsoft Hazel Desktop");
                    speaker.SetOutputToWaveFile(first,new SpeechAudioFormatInfo(16000,AudioBitsPerSample.Sixteen,AudioChannel.Mono));speaker.Speak("I want to");speaker.SetOutputToNull();
                    speaker.SetOutputToWaveFile(second,new SpeechAudioFormatInfo(16000,AudioBitsPerSample.Sixteen,AudioChannel.Mono));speaker.Speak("learn about variables in programming");speaker.SetOutputToNull();
                }
                foreach(int pause in new[]{1,3,7})using(var decoder=new OfflineSpeech()) {
                    var turn=new SpeechTurn(8);double time=0;
                    var vad=new SpeechActivity();
                    Action<byte[]> feed=data=> { time+=data.Length/32000.0;turn.Observe(time,vad.Observe(data),decoder.Accept(data),decoder.Partial()); };
                    using(var reader=new NAudio.Wave.WaveFileReader(first)) { var buffer=new byte[3200];int n;while((n=reader.Read(buffer,0,buffer.Length))>0){var data=new byte[n];Array.Copy(buffer,data,n);feed(data);} }
                    for(int i=0;i<pause*10;i++){feed(new byte[3200]);Require(!turn.ShouldSubmit(time),"Premature submit during unfinished pause "+pause);}
                    string preserved=turn.Text;Require(preserved.Contains("want"),"Earlier phrase preserved through pause");
                    using(var reader=new NAudio.Wave.WaveFileReader(second)) {var buffer=new byte[3200];int n;while((n=reader.Read(buffer,0,buffer.Length))>0){var data=new byte[n];Array.Copy(buffer,data,n);feed(data);} }
                    string complete=turn.Finish(decoder.Finish());Require(complete.Contains("want") && complete.Contains("variables"),"Explicit finish retains both sides of pause");
                    output.AppendLine("With explicit eight-second threshold override: actual Vosk retained both sides of a "+pause+"-second pause. The new three-second default intentionally treats pauses of three seconds as a turn boundary.");
                }
            } else if (args[0] == "--capture-release-test") {
                using(var form=new Shruti()) {
                    form.Show();Require(!form.Visible && !form.DiagnosticMicrophoneOpen,"Hidden startup has no microphone");
                    var task=form.DiagnosticRequest();var watch=Stopwatch.StartNew();
                    while(!form.DiagnosticMicrophoneOpen && !task.IsCompleted && watch.Elapsed.TotalSeconds<5){System.Windows.Forms.Application.DoEvents();Thread.Sleep(10);}
                    Require(form.DiagnosticMicrophoneOpen,"Microphone opened on activation");form.DiagnosticCancel();
                    while(!task.IsCompleted && watch.Elapsed.TotalSeconds<10){System.Windows.Forms.Application.DoEvents();Thread.Sleep(10);}
                    Require(task.IsCompleted && !form.DiagnosticMicrophoneOpen && !form.Visible,"Cancelled hidden session releases microphone");form.Close();
                }
                output.AppendLine("Actual Windows microphone was off at hidden startup, opened after activation and released after cancellation. No recorded audio saved or sent to a provider.");
            } else if (args[0] == "--hidden-session-test") {
                var turn=new SpeechTurn();Require(!turn.ShouldSubmit(60),"Initial silence does not finish a turn");
                turn.Observe(1,true,"i want to","");
                foreach(double pause in new[]{2.0,3.9})Require(!turn.ShouldSubmit(pause),"Request survives pauses shorter than three seconds");
                turn.Observe(8,true,"learn about variables","");Require(turn.Text=="i want to learn about variables","Finalized segments accumulate");
                var normal=new SpeechTurn();normal.Observe(1,true,"what is a variable","");Require(!normal.ShouldSubmit(3.9) && normal.ShouldSubmit(4),"Complete question uses three-second silence");
                var waiting=new SpeechTurn();Require(!waiting.FollowupExpired(7.9) && waiting.FollowupExpired(8),"Followup-only deadline");
                waiting.Observe(7,true,"","");Require(!waiting.FollowupExpired(45),"Speech disables followup timeout");
                using(var form=new Shruti(async token => {await System.Threading.Tasks.Task.Delay(100,token);return "";})) {
                    form.Show();Require(!form.Visible,"Hidden startup");var task=form.DiagnosticRequest();
                    var watch=Stopwatch.StartNew();while(watch.Elapsed.TotalSeconds<9) {System.Windows.Forms.Application.DoEvents();Thread.Sleep(10);}
                    Require(form.Visible && form.DiagnosticConversationState==ConversationState.LISTENING,"Initial silence beyond eight seconds remains visible");
                    var finish=form.DiagnosticRequest();Require(object.ReferenceEquals(task,finish) && form.Visible,"Left Alt while listening finalizes the same turn instead of cancelling or hiding");
                    form.DiagnosticCancel();while(!task.IsCompleted){System.Windows.Forms.Application.DoEvents();Thread.Sleep(10);}
                    Require(!form.Visible,"Explicit cancel hides");form.Close();
                }
                output.AppendLine("Initial silence beyond eight seconds remains visible; short pauses retain segments; three-second question endpoint; independent eight-second followup timeout; cancellation passed.");
            } else if (args[0] == "--orb-pipeline-test" || args[0] == "--orb-interrupt-test" || args[0] == "--followup-test" || args[0] == "--followup-fixture-test" || args[0] == "--interrupt-fixture-test" || args[0]=="--action-followup-test") {
                bool actionTest=args[0]=="--action-followup-test";
                bool fixtureTest=args[0].Contains("fixture-test");
                bool interruptTest=args[0]=="--orb-interrupt-test" || args[0]=="--interrupt-fixture-test";int inputCount=0;
                bool followupTest=actionTest || args[0]=="--followup-test" || args[0]=="--followup-fixture-test";
                string fixture=Path.Combine(Path.GetDirectoryName(report),"pipeline-input.wav");
                Require(File.Exists(fixture),"Vosk fixture is missing");
                using(var form=new Shruti(async token => {
                    await System.Threading.Tasks.Task.Delay(250,token);
                    ++inputCount;
                    if(actionTest && inputCount==1)return "open notepad";
                    if(followupTest && inputCount==2)return actionTest?"What can I use it for? Mention the application's name.":"Give a short example of that.";
                    if(inputCount>(followupTest?2:1)) { await System.Threading.Tasks.Task.Delay(TimeSpan.FromSeconds(SpeechTurn.FollowupSeconds),token);return ""; }
                    return await System.Threading.Tasks.Task.Run(()=>OfflineSpeech.DecodeWave(fixture),token);
                },fixtureTest?new Uri("http://127.0.0.1:17862/"):null)) {
                    form.Show(); System.Windows.Forms.Application.DoEvents();
                    Require(!form.Visible,"Production startup hidden");
                    long flags=GetWindowLongPtr(form.Handle,-20).ToInt64();
                    Require((flags & 0x80800A0)==0x80800A0,"Layered, click-through, nonactivating tool window flags");
                    Require(form.FormBorderStyle==System.Windows.Forms.FormBorderStyle.None && !form.ShowInTaskbar && form.Controls.Count==0,"No dashboard/frame/taskbar");
                    Require(System.Windows.Forms.Screen.FromControl(form).WorkingArea.Contains(form.Bounds),"Overlay inside usable desktop");
                    var task=form.DiagnosticRequest();bool listening=false,thinking=false,speaking=false;float peak=0;
                    System.Threading.Tasks.Task replacement=null;
                    var duration=Stopwatch.StartNew();
                    while(!task.IsCompleted && duration.Elapsed.TotalSeconds<120) {
                        listening|=form.DiagnosticState==AssistantState.LISTENING;
                        thinking|=form.DiagnosticState==AssistantState.THINKING;
                        speaking|=form.DiagnosticState==AssistantState.SPEAKING;
                        peak=Math.Max(peak,form.DiagnosticAmplitude);
                        if(form.DiagnosticConversationState!=ConversationState.HIDDEN)Require(form.Visible,"Active listening/thinking/playback must remain visible; state="+form.DiagnosticConversationState);
                        if(interruptTest && speaking && peak>0.01f && replacement==null) {
                            replacement=form.DiagnosticRequest();
                            Require(form.DiagnosticState==AssistantState.LISTENING,"Interruption immediately starts listening");
                        }
                        System.Windows.Forms.Application.DoEvents();Thread.Sleep(10);
                    }
                    Require(task.IsCompleted,"Pipeline timeout");task.GetAwaiter().GetResult();
                    if(replacement!=null) { Require(form.Visible,"Interrupted request stays visible");form.DiagnosticCancel();while(!replacement.IsCompleted) { System.Windows.Forms.Application.DoEvents();Thread.Sleep(10); } }
                    Require(form.DiagnosticError=="No errors.",form.DiagnosticError);
                    var finalState=form.DiagnosticState;Require(!form.Visible,"Completed session hides window");
                    form.Close();
                    Require(listening && thinking && speaking && peak>0.01f && finalState==AssistantState.IDLE,"Complete live overlay state cycle: listening="+listening+", thinking="+thinking+", speaking="+speaking+", peak="+peak+", final="+finalState);
                    output.AppendLine("Production overlay: transparent layered/no-activate/click-through styles, no dashboard controls, no border/taskbar, and working-area placement passed.");
                    output.AppendLine((actionTest?"Injected command -> actual Notepad handler -> contextual actual Qwen follow-up":"Synthetic microphone fixture -> actual Vosk -> actual local AI")+" -> "+(fixtureTest?"replayed previously generated Chloe test audio":"live Inworld Chloe")+" -> real playback -> audio-reactive overlay -> hidden idle passed. Peak: "+peak.ToString("0.00"));
                    if(interruptTest) { Require(replacement!=null,"Speaking interruption occurred");output.AppendLine("The same activation action used by Left Alt cancelled playing speech, started a fresh listening request and returned to idle."); }
                    if(followupTest) { Require(inputCount==3,"Two requests and follow-up timeout");output.AppendLine("Two conversational turns played audio without another activation; eight seconds of follow-up inactivity hid the orb."); }
                    form.Close();
                }
            } else if (args[0] == "--orb-test") {
                var keys = new LeftAltGesture();
                Require(!keys.Feed(0xA5,true) && !keys.Feed(0xA5,false), "Right Alt must not activate");
                Require(!keys.Feed(0xA4,true) && !keys.Feed(0xA4,true) && keys.Feed(0xA4,false) && !keys.Feed(0xA4,false), "Left Alt repeat/release");
                keys.Feed(0xA2,true); keys.Feed(0xA4,true); keys.Feed(0x45,true); keys.Feed(0x45,false);
                Require(!keys.Feed(0xA4,false), "AltGr typing must not activate"); keys.Feed(0xA2,false);
                keys.Feed(0x41,true);keys.Feed(0xA4,true);Require(!keys.Feed(0xA4,false), "Existing key chord");keys.Feed(0x41,false);
                foreach(int shortcut in new[]{0x09,0x73,0xA2,0xA3}) { keys.Feed(0xA4,true);keys.Feed(shortcut,true);keys.Feed(shortcut,false);Require(!keys.Feed(0xA4,false),"Alt shortcut must pass without activation"); }
                keys.Feed(0xA2,true);keys.Feed(0xA5,true);keys.Feed(0x45,true);keys.Feed(0x45,false);Require(!keys.Feed(0xA5,false),"Real AltGr sequence");keys.Feed(0xA2,false);
                using (var orb = new AssistantOrb()) {
                    orb.UseExternalClock();
                    using (var frame=orb.Render(200)) {
                        Require(frame.GetPixel(0,0).A==0 && frame.GetPixel(199,199).A==0,"Transparent corners");
                        Require(frame.GetPixel(100,100).A>200,"Volumetric center");
                        frame.Save(Path.Combine(Path.GetDirectoryName(report),"floating-orb.png"));
                    }
                    orb.SetActivity(AssistantState.SPEAKING,0.8f);
                    for(int i=0;i<20;i++) { using(var frame=orb.Render(200)){}Thread.Sleep(15); }
                    Require(orb.SmoothedAmplitude>0.6f,"Audio amplitude attack");
                    orb.SetActivity(AssistantState.IDLE,0);
                    for(int i=0;i<80;i++) { using(var frame=orb.Render(200)){}Thread.Sleep(15); }
                    Require(orb.SmoothedAmplitude<0.04f,"Smooth idle release");
                }
                output.AppendLine("Left Alt only, autorepeat, AltGr chord, held-key chord, transparent alpha, sphere opacity, amplitude attack and idle decay passed.");
            } else if (args[0] == "--make-mp3-fixture") {
                string wave = Path.Combine(Path.GetDirectoryName(report), "tts-fixture.wav");
                string mp3 = Path.Combine(Path.GetDirectoryName(report), "tts-fixture.mp3");
                using (var speaker = new SpeechSynthesizer()) {
                    speaker.SelectVoice("Microsoft Hazel Desktop");
                    speaker.SetOutputToWaveFile(wave, new SpeechAudioFormatInfo(48000, AudioBitsPerSample.Sixteen, AudioChannel.Mono));
                    speaker.Speak("This is a local streaming audio test. The glowing sphere follows the real sound of my voice.");
                }
                NAudio.MediaFoundation.MediaFoundationApi.Startup();
                using (var reader = new NAudio.Wave.WaveFileReader(wave)) NAudio.Wave.MediaFoundationEncoder.EncodeToMp3(reader, mp3, 128000);
                output.AppendLine("Created a synthetic MP3 test fixture. This is not Inworld or Chloe audio.");
            } else if (args[0] == "--pipeline-test") {
                var states = new System.Collections.Generic.List<string>();
                string wave = Path.Combine(Path.GetDirectoryName(report), "pipeline-input.wav");
                using (var speaker = new SpeechSynthesizer()) {
                    speaker.SelectVoice("Microsoft Hazel Desktop");
                    speaker.SetOutputToWaveFile(wave, new SpeechAudioFormatInfo(16000, AudioBitsPerSample.Sixteen, AudioChannel.Mono));
                    speaker.Speak("Explain a variable in programming");
                }
                using (var orb = new AssistantOrb())
                using (var local = new LocalBrain())
                using (var speech = new StreamingSpeech(new Uri("http://127.0.0.1:17862/"))) {
                    orb.Size = new System.Drawing.Size(360, 380); orb.CreateControl();
                    orb.SetActivity(AssistantState.LISTENING, 0.4f); states.Add(orb.State.ToString());
                    string transcript = OfflineSpeech.DecodeWave(wave); Require(transcript.Length > 0, "STT transcript");
                    orb.SetActivity(AssistantState.THINKING, 0); states.Add(orb.State.ToString());
                    string answer = System.Threading.Tasks.Task.Run(() => local.Ask(transcript, CancellationToken.None)).GetAwaiter().GetResult();
                    var playback = speech.SpeakAsync(answer, CancellationToken.None); bool observed = false; float peak = 0;
                    while (!playback.IsCompleted) {
                        if (speech.IsPlaying) {
                            orb.SetActivity(AssistantState.SPEAKING, speech.Amplitude);
                            if (!observed) { states.Add(orb.State.ToString()); observed = true; }
                            peak = Math.Max(peak, speech.Amplitude);
                        }
                        using (var frame=orb.Render(200)) {} System.Windows.Forms.Application.DoEvents(); Thread.Sleep(15);
                    }
                    playback.GetAwaiter().GetResult(); Require(observed && peak > 0.01f, "Audio-driven speaking state");
                    orb.SetActivity(AssistantState.IDLE, 0); states.Add(orb.State.ToString());
                    for (int i = 0; i < 70; i++) { using(var frame=orb.Render(200)){} System.Windows.Forms.Application.DoEvents(); Thread.Sleep(15); }
                    Require(orb.SmoothedAmplitude < 0.05f, "Smooth return to idle");
                    using (var bitmap = new System.Drawing.Bitmap(360, 380)) { orb.DrawToBitmap(bitmap, new System.Drawing.Rectangle(0, 0, 360, 380)); bitmap.Save(Path.Combine(Path.GetDirectoryName(report), "orb-preview.png")); }
                    output.AppendLine("Synthetic microphone fixture -> real Vosk -> local LLM -> real proxy -> simulated Inworld NDJSON -> MP3 decoder -> audio output.");
                    output.AppendLine("Transcript: " + transcript + "\nAnswer: " + answer);
                    output.AppendLine("States: " + string.Join(" -> ", states) + "; audio peak: " + peak);
                    output.AppendLine("Live Inworld/Chloe identity and account access were NOT tested.");
                }
            } else if (args[0] == "--live-tts-test") {
                using (var speech = new StreamingSpeech()) {
                    bool started = false; float peak = 0; var watch = Stopwatch.StartNew(); double first = -1;
                    var task = speech.SpeakAsync("Hello, I am Shruti. Your alarm is set for tomorrow at seven in the morning. What would you like to do next?", CancellationToken.None);
                    while (!task.IsCompleted) {
                        if (speech.IsPlaying) { started = true; if (first < 0) first = watch.Elapsed.TotalSeconds; }
                        peak = Math.Max(peak, speech.Amplitude); Thread.Sleep(10);
                    }
                    task.GetAwaiter().GetResult();
                    Require(started && peak > 0.01f, "Live audio playback and output amplitude");
                    Require(!speech.IsPlaying, "Live audio cleanup");
                    Require(speech.DiagnosticDecodedBytes>0 && speech.DiagnosticDeliveredBytes==speech.DiagnosticDecodedBytes,"Complete generated audio delivered");
                    output.AppendLine("Configured voice live MP3 playback passed. First playback: " + first.ToString("0.00") + " seconds. Output peak: " + peak.ToString("0.00") + ". Complete audio delivery and cleanup passed. Human audibility requires confirmation.");
                }
            } else if (args[0] == "--tts-test") {
                using (var speech = new StreamingSpeech(new Uri("http://127.0.0.1:17862/"))) {
                    bool started = false; float peak = 0; var watch = Stopwatch.StartNew(); double first = -1;
                    var task = speech.SpeakAsync("normal", CancellationToken.None);
                    while (!task.IsCompleted) {
                        if (speech.IsPlaying) { started = true; if (first < 0) first = watch.Elapsed.TotalSeconds; }
                        peak = Math.Max(peak, speech.Amplitude); Thread.Sleep(10);
                    }
                    task.GetAwaiter().GetResult();
                    Require(started && peak > 0.01f, "Streaming playback and real audio meter");
                    Require(!speech.IsPlaying, "Playback resources release after completion");
                    output.AppendLine("MP3 played; first playback at " + first.ToString("0.00") + " seconds; measured peak " + peak.ToString("0.00") + ".");
                    speech.SpeakAsync(" ", CancellationToken.None).GetAwaiter().GetResult();
                    bool cancelled = false;
                    using (var stop = new CancellationTokenSource(300)) {
                        try { speech.SpeakAsync("cancel", stop.Token).GetAwaiter().GetResult(); }
                        catch (OperationCanceledException) { cancelled = true; }
                    }
                    Require(cancelled && !speech.IsPlaying, "Cancellation must stop playback");
                    bool failed = false;
                    try { speech.SpeakAsync("error", CancellationToken.None).GetAwaiter().GetResult(); }
                    catch (InvalidOperationException) { failed = true; }
                    Require(failed && !speech.IsPlaying, "HTTP error cleanup");
                    output.AppendLine("Empty replies, cancellation, HTTP errors, and playback cleanup passed.");
                }
            } else if (args[0] == "--speech-test") {
                string wave = Path.Combine(Path.GetDirectoryName(report), "speech-fixture.wav");
                using (var speaker = new SpeechSynthesizer()) {
                    foreach (string phrase in new [] { "Open calculator", "Hey Shruti", "Hey assistant open calculator", "Explain a variable in programming" }) {
                        speaker.SelectVoice("Microsoft Hazel Desktop");
                        speaker.SetOutputToWaveFile(wave, new SpeechAudioFormatInfo(16000, AudioBitsPerSample.Sixteen, AudioChannel.Mono));
                        speaker.Speak(phrase); speaker.SetOutputToNull();
                        string text = OfflineSpeech.DecodeWave(wave);
                        Require(text.Length > 0, "No transcript for " + phrase);
                        output.AppendLine(phrase + " -> " + text);
                        if (phrase == "Open calculator") Require(Command.Parse(text).Value == "calc.exe", "Spoken command routing");
                        if (phrase == "Hey assistant open calculator") {
                            bool woke; string command = new WakeGate().Consume(text, DateTime.UtcNow, out woke);
                            Require(woke && command == "open calculator", "Spoken fallback wake routing");
                        }
                    }
                }
            } else if (args[0] == "--microphone-test") {
                int bytes = 0, peak = 0;
                using (var microphone = new Microphone())
                using (var source = new CancellationTokenSource(TimeSpan.FromSeconds(3))) {
                    try { while (true) { byte[] buffer = microphone.Read(source.Token); bytes += buffer.Length; peak = Math.Max(peak, Microphone.Level(buffer)); } }
                    catch (OperationCanceledException) { }
                }
                Require(bytes > 0, "No microphone buffers received");
                output.AppendLine("Microphone opened and closed; PCM bytes received: " + bytes + "; peak level: " + peak + "%. No audio saved.");
            } else if (args[0] == "--chat-test") {
                using (var local = new LocalBrain()) {
                    output.AppendLine(local.Ask("Explain a variable in programming in two simple English sentences.", CancellationToken.None).GetAwaiter().GetResult());
                    output.AppendLine(local.Ask("Give me an example of that in Python, in one line.", CancellationToken.None).GetAwaiter().GetResult());
                    bool cancelled = false;
                    using (var cancellation = new CancellationTokenSource()) {
                        cancellation.Cancel();
                        try { local.Ask("This request should be cancelled.", cancellation.Token).GetAwaiter().GetResult(); }
                        catch (OperationCanceledException) { cancelled = true; }
                    }
                    Require(cancelled, "Cancellation test");
                    output.AppendLine("Cancellation passed. Recovery: " + local.Ask("Say hello in English.", CancellationToken.None).GetAwaiter().GetResult());
                }
            } else throw new ArgumentException("Unknown diagnostic option.");
            if (report != null) File.WriteAllText(report, output.ToString());
            Environment.ExitCode = 0;
        } catch (Exception ex) { if (report != null) File.WriteAllText(report, ex.ToString()); Environment.ExitCode = 1; }
    }
}





internal sealed class GeminiMockHandler : System.Net.Http.HttpMessageHandler {
    readonly int status;
    public GeminiMockHandler(int status) {this.status=status;}
    protected override async System.Threading.Tasks.Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage request,CancellationToken token) {
        token.ThrowIfCancellationRequested();
        if(!request.RequestUri.IsLoopback || request.RequestUri.AbsolutePath!="/ai" || request.Headers.Contains("x-goog-api-key") || !request.Headers.Contains("X-Shruti-Client"))throw new Exception("Desktop Gemini loopback/key-isolation contract incorrect");
        string body=await request.Content.ReadAsStringAsync();
        if(!body.Contains("hello") || !body.Contains("\"messages\"") || body.Contains("GEMINI_API_KEY"))throw new Exception("Gemini message contract incorrect");
        string code=status==503?"GEMINI_NOT_CONFIGURED":status==500?"GEMINI_UNAVAILABLE":status==429?"GEMINI_RATE_LIMIT":status==403?"GEMINI_AUTH_FAILED":"GEMINI_MODEL_UNAVAILABLE";
        return new System.Net.Http.HttpResponseMessage((System.Net.HttpStatusCode)status) {Content=new System.Net.Http.StringContent(status==200?"{\"reply\":\"Hello from mock.\",\"action\":\"none\",\"query\":\"\",\"model\":\"gemini-3.8-flash\"}":"{\"error\":\""+code+"\"}")};
    }
}
