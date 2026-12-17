using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// Fixed public synthetic test input is not a microphone recording or a substitute Chloe voice.
public static class WakeDiagnostics {
    static void Check(bool condition,string message) {if(!condition)throw new Exception(message);}
    static void PumpUntil(Func<bool> done,double seconds,string message) {
        var watch=Stopwatch.StartNew();while(!done() && watch.Elapsed.TotalSeconds<seconds){Application.DoEvents();Thread.Sleep(10);}Check(done(),message);
    }
    public static byte[] Synthetic(string text) {
        using(var stream=new MemoryStream())using(var voice=new SpeechSynthesizer()) {
            voice.SetOutputToAudioStream(stream,new SpeechAudioFormatInfo(16000,AudioBitsPerSample.Sixteen,AudioChannel.Mono));
            voice.Speak(text);voice.SetOutputToNull();stream.Write(new byte[64000],0,64000);return stream.ToArray();
        }
    }
    sealed class PacedInput {
        readonly byte[] audio;public bool Paced;
        public int Position,Reads;
        public PacedInput(byte[] audio,bool paced=true) {this.audio=audio;this.Paced=paced;}
        public byte[] Read(CancellationToken token) {
            if(Paced && token.WaitHandle.WaitOne(100))token.ThrowIfCancellationRequested();token.ThrowIfCancellationRequested();Interlocked.Increment(ref Reads);
            var frame=new byte[3200];int size=Math.Min(frame.Length,audio.Length-Position);
            if(size>0){Array.Copy(audio,Position,frame,0,size);Position+=size;}return frame;
        }
    }
    static byte[] Join(params byte[][] parts) {return parts.SelectMany(p=>p).ToArray();}
    static string DecodeAfterWake(PacedInput input,WakeDetection wake,int audioLength) {
        input.Paced=false;
        using(var decoder=new OfflineSpeech()) {
            var text=new StringBuilder();
            foreach(var frame in wake.Tail)text.Append(decoder.Accept(frame.Data)).Append(' ');
            while(input.Position<audioLength)text.Append(decoder.Accept(input.Read(CancellationToken.None))).Append(' ');
            text.Append(decoder.Finish());return text.ToString().Trim();
        }
    }
    public static string Run(string mode) {
        var output=new StringBuilder();var settings=new WakeSettings();
        if(mode=="--wake-whisper-phrase-probe") {
            foreach(string phrase in new[]{"Hey Shruti","Hello Shruti","Okay Shruti","Hey Shirley","Hello there"}) {
                byte[] wave=Synthetic(phrase);
                // The fixture contains trailing silence; only the utterance-sized
                // prefix is passed to the same local GPU recognizer as user turns.
                byte[] pcm=wave.Take(Math.Min(wave.Length,96000)).ToArray();
                string heard=FinalSpeech.WakeText(pcm,CancellationToken.None);
                output.AppendLine(phrase+" => "+heard);
            }
            return output.ToString();
        }
        if(mode=="--wake-false-activation-test") {
            settings=WakeSettings.Load();
            byte[] audio=Join(Synthetic("Please set a timer for one minute."),Synthetic("Hello there, how are you today?"),Synthetic("Hey Shirley, I am speaking to my friend."),Synthetic("I am just talking about watering my plants on Thursday."));
            var input=new PacedInput(audio,false);
            bool detected=false;
            using(var stop=new CancellationTokenSource(TimeSpan.FromSeconds(9)))using(var detector=new WakeDetector(settings,input.Read,stop.Token)) {
                try {detector.Wait();detected=true;}catch(OperationCanceledException){}
            }
            Check(!detected,"Ordinary speech and a similar name must remain hidden");
            return "Ordinary conversation, a timer request without wake phrase and Hey Shirley did not activate the wake detector. Synthesized input only; real room false activation remains unverified.";
        }
        if(mode=="--wake-policy-test") {
            Check(WakePolicy.Confirms("okay shruti","OK, Shruti!"),"Equivalent greeting");
            Check(WakePolicy.Confirms("hello shruti","Hello, Shruthi.") && WakePolicy.Confirms("hey shruti","Hey Shru Ti!"),"Name spelling variations");
            for(int i=0;i<3;i++)Check(!WakePolicy.Confirms("hey shruti","hey shirley"),"Repeated wrong names stay rejected");
            foreach(string noise in new[]{"","Hey Shirley","Hi Shruti","Shruti","Hello there","Hello Shruti","I said hey Shruti","[Music]"})
                Check(!WakePolicy.Confirms("hey shruti",noise),"Unconfirmed noise or wrong greeting");
            var tuned=new WakeSettings {Confidence=0.72,WordConfidence=0.65};
            Check(WakePolicy.Matches(tuned,"hey shruti",0.75,new[]{0.8f,0.65f}),"Float word confidence at configured threshold is accepted");
            Check(!WakePolicy.Matches(tuned,"hey shruti",0.68,new[]{0.8f,0.51f}),"Observed weak candidate remains rejected");
            foreach(var installed in System.Speech.Recognition.SpeechRecognitionEngine.InstalledRecognizers().Where(r=>r.Culture.Name.StartsWith("en-"))) {
                using(var engine=new System.Speech.Recognition.SpeechRecognitionEngine(installed))engine.LoadGrammar(WakeDetector.CreateGrammar(settings,installed.Culture));
            }
            foreach(string phrase in settings.Phrases)Check(WakePolicy.Matches(settings,phrase.ToUpperInvariant()+"!",0.9,new[]{0.9f,0.9f}),"Configured normalized phrase accepted");
            foreach(string phrase in new[]{"hey","shruti","hey shirley","hey shrutish","they shruti","please say hey shruti","hey shruti what time is it"})Check(!WakePolicy.Matches(settings,phrase,0.99,new[]{0.99f,0.99f}),"Nonexact/embedded phrase rejected");
            Check(!WakePolicy.Matches(settings,"hey shruti",0.79,new[]{0.99f,0.99f}),"Low aggregate confidence rejected");
            Check(!WakePolicy.Matches(settings,"hey shruti",0.99,new[]{0.99f,0.6f}),"Low name confidence rejected");
            Check(!WakePolicy.Matches(settings,"hey shruti",double.NaN,new[]{0.9f,0.9f}) && !WakePolicy.Matches(settings,"hey shruti",0.99,new float[0]),"Invalid confidence/missing words rejected");
            foreach(ConversationState state in Enum.GetValues(typeof(ConversationState)))Check(WakePolicy.CanMonitor(true,state,false,false,false,2,1)==(state==ConversationState.HIDDEN),"Only hidden standby may monitor");
            Check(!WakePolicy.CanMonitor(false,ConversationState.HIDDEN,false,false,false,2,1),"Disabled monitoring stays off");
            Check(!WakePolicy.CanMonitor(true,ConversationState.HIDDEN,true,false,false,2,1),"Session lock suppresses wake");
            Check(!WakePolicy.CanMonitor(true,ConversationState.HIDDEN,false,true,false,2,1),"Playing audio suppresses wake");
            Check(!WakePolicy.CanMonitor(true,ConversationState.HIDDEN,false,false,true,2,1),"Duplicate monitor/request suppressed");
            Check(!WakePolicy.CanMonitor(true,ConversationState.HIDDEN,false,false,false,0.9,1),"Cooldown suppresses self wake");
            var buffer=new WakePcmBuffer(6400);var a=Enumerable.Range(0,12800).Select(n=>(byte)(n%251)).ToArray();buffer.Add(a);
            Check(buffer.Retained==6400 && buffer.Total==12800,"Strict PCM memory bound");
            var tail=buffer.From(7000).SelectMany(f=>f.Data).ToArray();Check(tail.SequenceEqual(a.Skip(7000)),"PCM handoff preserves every following byte across wrap");
            a[7000]=0;Check(buffer.From(7000)[0].Data[0]==(byte)(7000%251),"PCM buffer owns its data");
            bool rejected=false;try{buffer.From(0);}catch(InvalidOperationException){rejected=true;}Check(rejected,"Expired PCM never silently truncates question");
            rejected=false;try{buffer.Add(new byte[3]);}catch(InvalidDataException){rejected=true;}Check(rejected,"Incomplete PCM rejected");
            int inputReads=0;
            using(var source=new WakeInputStream(t=>{inputReads++;return new byte[3200];},CancellationToken.None)) {
                var block=new byte[6000];Check(source.Read(block,0,3040)==3040 && source.Read(block,0,1920)==1920 && inputReads==2,"SAPI read spanning PCM frames never falsely signals EOF");
                Check(source.Seek(0,SeekOrigin.Current)==4960,"SAPI position-query contract");
            }
            using(var entered=new ManualResetEventSlim())using(var source=new WakeInputStream(t=>{entered.Set();t.WaitHandle.WaitOne();t.ThrowIfCancellationRequested();return new byte[0];},CancellationToken.None)) {
                var read=Task.Run(()=>source.Read(new byte[3200],0,3200));Check(entered.Wait(2000),"Concurrent native read begins");
                Check(source.TailFrom(0).Length==0 && read.Wait(2000) && read.Result==0,"Snapshot stops native read before transfer without deadlock");
            }
            using(var source=new WakeInputStream(t=>{throw new IOException("Synthetic input-device fault");},CancellationToken.None))Check(source.Read(new byte[3200],0,3200)==0 && source.SourceFailure is IOException,"Input fault reaches the owner without a native callback exception");
            var keys=new LeftAltGesture();Check(!keys.Feed(0xA4,true) && keys.Feed(0xA4,false),"Existing manual Left Alt gesture works");
            output.AppendLine("Wake normalization/exact matching, confidence, state/cooldown/duplicate/privacy gates, bounded lossless PCM replay, invalid input and existing Left Alt gesture passed. No microphone, cloud or audio output used.");
        } else if(mode=="--wake-recognition-test" || mode=="--wake-activation-test") {
            settings=WakeSettings.Load();
            foreach(string phrase in settings.Phrases) {
                byte[] audio=Synthetic(phrase+", what is the capital of Japan?");var input=new PacedInput(audio);
                WakeDetection result;try {using(var stop=new CancellationTokenSource(TimeSpan.FromSeconds(20)))using(var detector=new WakeDetector(settings,input.Read,stop.Token))result=detector.Wait();}catch(OperationCanceledException){throw new Exception("Synthetic wake failed for "+phrase);}
                Check(input.Position-result.Tail.Sum(frame=>frame.Data.Length)<audio.Length-64000,"Wake phrase ends before the request ends even with verification delay");
                int consumed=input.Position;string question=DecodeAfterWake(input,result,audio.Length);
                Check(question.StartsWith("what",StringComparison.Ordinal) && question.Contains("capital") && question.Contains("japan"),"Immediate question, including its first word, survives actual wake-to-Vosk PCM handoff");
                output.AppendLine(phrase+": real offline grammar -> actual Vosk immediate question passed; consumed PCM at wake="+consumed+"; confidence="+result.Confidence.ToString("F2")+".");
            }
            if(mode=="--wake-activation-test")return output.ToString();
            byte[] negativePrefix=Synthetic("Hey Shirley. Ordinary speech about programming.");byte[] negative=Join(negativePrefix,Synthetic("Hello Shruti, what is the capital of Japan?"));var negativeInput=new PacedInput(negative);
            using(var stop=new CancellationTokenSource(TimeSpan.FromSeconds(25)))using(var detector=new WakeDetector(settings,negativeInput.Read,stop.Token)) {
                var detected=detector.Wait();Check(negativeInput.Position>=negativePrefix.Length,"Negative speech does not activate before the actual phrase");
                string question=DecodeAfterWake(negativeInput,detected,negative.Length);Check(question.StartsWith("what",StringComparison.Ordinal) && question.Contains("japan") && !question.Contains("programming"),"Rejected idle speech never enters the activated question");
            }
            var longCases=new[]{Join(Synthetic("Hey Shruti."),new byte[256000],Synthetic("Please explain a variable.")),Synthetic("Hello Shruti. Please explain a variable. Please explain a variable. Please explain a variable. Please explain a variable. Finish by telling me the capital of Japan.")};
            for(int caseIndex=0;caseIndex<longCases.Length;caseIndex++) {byte[] audio=longCases[caseIndex];
                var input=new PacedInput(audio);WakeDetection result;
                using(var stop=new CancellationTokenSource(TimeSpan.FromSeconds(20)))using(var detector=new WakeDetector(settings,input.Read,stop.Token))result=detector.Wait();
                Check(input.Position<256000,"Wake handoff occurs before the bounded history expires");string question=DecodeAfterWake(input,result,audio.Length);
                Check(question.Contains("variable"),"Long pause/long request retains the question");
                if(caseIndex==1)Check(question.Contains("japan"),"Long request's final words preserved");
            }
            output.AppendLine("Long pause after activation and long question PCM handoff passed; no fixed request-length truncation.");
            output.AppendLine("Synthetic acoustic negative/control sequence passed. These are generated fixtures through real Windows recognition and Vosk, not a human microphone/accent test; homophones remain a limitation.");
        } else if(mode=="--wake-controls-test") {
            int standbyReads=0,conversationReads=0;Func<CancellationToken,byte[]> quiet=t=>{if(t.WaitHandle.WaitOne(100))t.ThrowIfCancellationRequested();return new byte[3200];};
            using(var form=new Shruti(null,null,t=>{Interlocked.Increment(ref conversationReads);return quiet(t);},null,t=>{Interlocked.Increment(ref standbyReads);return quiet(t);})) {
                form.DiagnosticWakeEnabled(false);var idle=Stopwatch.StartNew();PumpUntil(()=>idle.Elapsed.TotalSeconds>=1.2,2,"Idle elapsed");Check(!form.Visible && standbyReads==0,"Disabled wake leaves orb hidden and does not read microphone");
                form.DiagnosticWakeEnabled(true);
                try {PumpUntil(()=>form.DiagnosticWakeMonitoring && standbyReads>=3,15,"Wake standby starts");}catch(Exception){throw new Exception("Wake standby failed; reads="+standbyReads+"; "+form.DiagnosticError);}
                Check(!form.Visible,"Enabled standby orb hidden");
                form.DiagnosticWakeEnabled(false);PumpUntil(()=>!form.DiagnosticWakeMonitoring && !form.DiagnosticMicrophoneOpen,5,"Privacy toggle stops and releases standby capture");
                int stoppedReads=standbyReads;idle.Restart();PumpUntil(()=>idle.Elapsed.TotalSeconds>=1,2,"Disabled elapsed");Check(standbyReads==stoppedReads,"No background reads after privacy off");
                form.DiagnosticWakeEnabled(true);PumpUntil(()=>form.DiagnosticWakeMonitoring,10,"Wake reenabled");
                form.DiagnosticRequest();PumpUntil(()=>conversationReads>=3,5,"Manual activation obtains existing microphone gate");
                Check(form.Visible && form.DiagnosticConversationState==ConversationState.LISTENING && !form.DiagnosticWakeMonitoring,"Left Alt path cancels wake and enters listening without duplicate activation");
                stoppedReads=standbyReads;idle.Restart();PumpUntil(()=>idle.Elapsed.TotalSeconds>=1,2,"Active elapsed");Check(standbyReads==stoppedReads,"Standby does not run during active conversation");
                form.DiagnosticCancel();PumpUntil(()=>!form.DiagnosticMicrophoneOpen,5,"Stop releases active capture");form.Close();
            }
            int failedReads=0;
            using(var form=new Shruti(null,null,null,null,t=>{
                if(Interlocked.Increment(ref failedReads)==1)throw new IOException("Synthetic disconnected device");
                t.ThrowIfCancellationRequested();Thread.Sleep(20);return new byte[640];
            })) {
                form.DiagnosticWakeEnabled(true);PumpUntil(()=>form.DiagnosticWakeFailures>0 && !form.DiagnosticMicrophoneOpen,10,"Failed wake capture releases ownership");
                Check(form.DiagnosticAiRequests==0 && !form.Visible && form.DiagnosticError.Contains("microphone"),"Capture fault stays hidden, clear and local");
                int reads=failedReads;var watch=Stopwatch.StartNew();PumpUntil(()=>watch.Elapsed.TotalSeconds>=1.5,3,"Retry backoff elapsed");Check(failedReads==reads && form.DiagnosticWakeFailures==1,"Failure retry is delayed rather than a busy loop");
                PumpUntil(()=>failedReads>reads && form.DiagnosticError=="No errors." && form.DiagnosticWakeMonitoring,16,"Automatic retry clears the old error only after capture resumes");form.Close();
            }
            output.AppendLine("Actual form/tray-control paths passed: hidden startup, off/no reads, on/off/re-enable, cancellation/resource release, manual activation handoff, no standby reads during conversation and Stop. Synthetic silence, not hardware or audible playback.");
            output.AppendLine("Injected microphone failure also released ownership, produced a useful tray error, made no AI request and observed retry backoff.");
        } else if(mode=="--wake-standby-rearm-test") {
            byte[] silence=new byte[32*32000];byte[] audio=Join(silence,Synthetic("Hello Shruti, what is the capital of Japan?"));var input=new PacedInput(audio);WakeDetection result;
            using(var stop=new CancellationTokenSource(TimeSpan.FromSeconds(45)))using(var detector=new WakeDetector(settings,input.Read,stop.Token))result=detector.Wait();
            Check(input.Position>silence.Length,"Wake after more than 30 seconds of continuous standby");
            string question=DecodeAfterWake(input,result,audio.Length);Check(question.StartsWith("what",StringComparison.Ordinal) && question.Contains("japan"),"Absolute PCM boundary remains correct after standby rearming/ring wrap");
            output.AppendLine("32 seconds of paced idle -> continuous offline wake -> actual Vosk question passed. Ring buffer wrapped repeatedly without changing absolute audio boundaries. Synthetic input only.");
        } else if(mode=="--wake-microphone-test") {
            long bytes=0;bool detected=false;
            using(var microphone=new Microphone())using(var stop=new CancellationTokenSource(TimeSpan.FromSeconds(6))) {
                using(var detector=new WakeDetector(settings,t=>{var frame=microphone.Read(t);bytes+=frame.Length;return frame;},stop.Token)) {
                    try {detector.Wait();detected=true;}catch(OperationCanceledException){}
                }
            }
            Check(bytes>=32000,"Actual microphone delivers PCM to local wake recognizer");
            // Reopening proves the first handle was released rather than merely canceling its task.
            using(var reopened=new Microphone())using(var stop=new CancellationTokenSource(TimeSpan.FromSeconds(3)))Check(reopened.Read(stop.Token).Length>0,"Actual microphone reopened after wake cancellation");
            output.AppendLine("Actual hardware microphone -> installed offline wake recognizer -> timed cancel/dispose -> reopen PASSED. PCM bytes="+bytes+"; wake heard during sample="+detected+". No recording saved, no AI or TTS called. A person saying the wake phrase was not controlled or certified by this test.");
        } else if(mode=="--wake-empty-turn-test") {
            var input=new PacedInput(Synthetic("Hey Shruti."));
            using(var form=new Shruti(null,null,null,null,input.Read)) {
                form.DiagnosticWakeEnabled(true);
                PumpUntil(()=>form.Visible && form.DiagnosticConversationState==ConversationState.LISTENING,8,"Wake phrase opens the orb");
                PumpUntil(()=>form.DiagnosticWakeMonitoring && !form.Visible,20,"Unused activation hides and resumes local wake listening");
                Check(form.DiagnosticAiRequests==0 && form.DiagnosticLastRequest==null,"Wake phrase alone or silence must not submit a request");
                form.DiagnosticWakeEnabled(false);form.Close();
            }
            output.AppendLine("Synthetic Hey Shruti alone opened the orb, timed out with no AI request, and returned to wake standby.");
        } else if(mode=="--wake-pipeline-live-test") {
            byte[] audio=Synthetic("Hey Shruti, explain a variable in programming in two clear sentences.");var input=new PacedInput(audio);
            using(var form=new Shruti(async t=>{await Task.Delay(TimeSpan.FromSeconds(SpeechTurn.FollowupSeconds),t);return "";},null,null,null,input.Read)) {
                form.DiagnosticWakeEnabled(true);bool speaking=false,thinking=false;float peak=0;bool suspended=true;
                var watch=Stopwatch.StartNew();
                PumpUntil(()=>{thinking|=form.DiagnosticState==AssistantState.THINKING;speaking|=form.DiagnosticState==AssistantState.SPEAKING;peak=Math.Max(peak,form.DiagnosticAmplitude);if(form.DiagnosticState==AssistantState.SPEAKING)suspended&=!form.DiagnosticWakeMonitoring;return form.DiagnosticAiRequests>0 && form.DiagnosticConversationState==ConversationState.HIDDEN;},150,"Wake -> real AI/Chloe -> hidden pipeline completes");
                Check(form.DiagnosticLastRequest!=null && form.DiagnosticLastRequest.Contains("variable"),"Question reached production conversation without wake text or keypress");
                Check(form.DiagnosticAiRequests==1 && !string.IsNullOrWhiteSpace(form.DiagnosticLastAnswer) && form.DiagnosticError=="No errors.","Exactly one real answer and no service error");
                Check(thinking && speaking && peak>0.01 && suspended,"Existing audio-reactive lifecycle; wake detection suppressed during Chloe");
                Check(form.DiagnosticDecodedAudioBytes>0 && form.DiagnosticDecodedAudioBytes==form.DiagnosticDeliveredAudioBytes,"All fresh Chloe PCM delivered");
                PumpUntil(()=>form.DiagnosticWakeMonitoring,10,"Wake monitoring resumes after hidden/cooldown");Check(!form.Visible,"Resumed standby stays hidden");
                form.DiagnosticWakeEnabled(false);PumpUntil(()=>!form.DiagnosticMicrophoneOpen,5,"Test cleanup releases wake capture");form.Close();
                output.AppendLine("Synthetic wake PCM -> installed Windows offline wake grammar -> actual Vosk -> automatic silence submit -> configured AI -> fresh Inworld Chloe -> complete Windows output -> reactive orb -> hidden -> resumed wake monitoring PASSED. No activation keypress. Seconds="+watch.Elapsed.TotalSeconds.ToString("F2")+"; peak="+peak.ToString("F3")+".");
                output.AppendLine("This is not physical microphone recognition, a human accent/room test, or subjective audibility. Windows synthesis generated only the fixed test INPUT in memory; Chloe generated the actual assistant ANSWER.");
            }
        } else throw new ArgumentException("Unknown wake diagnostic mode.");
        return output.ToString();
    }
}
