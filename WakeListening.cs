using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Speech.AudioFormat;
using System.Speech.Recognition;
using System.Speech.Recognition.SrgsGrammar;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

// Windows' installed offline recognizer handles the custom name; Vosk still decodes questions.
// No wake model, microphone recording, credential or cloud request is created here.
public sealed class WakeSettings {
    public bool Enabled=true;
    public string[] Phrases={"hey shruti","hello shruti","okay shruti","ok shruti"};
    public string Culture="en-US";
    public double Confidence=0.80;
    public double WordConfidence=0.65;
    public double CooldownSeconds=1.5;
    internal static bool BackgroundAllowed=true;
    public static readonly string PreferencePath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Shruti","wake-settings.local.json");
    public void Validate() {
        if(Phrases==null || Phrases.Length<1 || Phrases.Length>8 || Phrases.Any(p=>string.IsNullOrWhiteSpace(p) || !Regex.IsMatch(p,@"^[a-zA-Z]+(?: [a-zA-Z]+){1,4}$")))throw new InvalidOperationException("Wake Phrases must contain one to eight phrases, each two to five English words.");
        if(double.IsNaN(Confidence) || Confidence<0.5 || Confidence>1 || double.IsNaN(WordConfidence) || WordConfidence<0.5 || WordConfidence>1 || double.IsNaN(CooldownSeconds) || CooldownSeconds<0.5 || CooldownSeconds>10)throw new InvalidOperationException("Wake confidence must be between 0.5 and 1; cooldown must be between 0.5 and 10 seconds.");
        if(string.IsNullOrWhiteSpace(Culture) || !Culture.StartsWith("en-",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Wake Culture must name an installed English recognizer, for example en-US.");
    }
    public static WakeSettings Load() {
        var json=new JavaScriptSerializer();var settings=new WakeSettings();
        string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"wake-settings.json");
        if(File.Exists(path))settings=json.Deserialize<WakeSettings>(File.ReadAllText(path));
        if(settings==null)throw new InvalidOperationException("wake-settings.json must contain wake settings.");
        settings.Validate();
        if(File.Exists(PreferencePath)) {
            var preference=json.Deserialize<Dictionary<string,bool>>(File.ReadAllText(PreferencePath));
            if(preference!=null && preference.ContainsKey("Enabled"))settings.Enabled=preference["Enabled"];
        }
        return settings;
    }
    public void SaveEnabled() {
        Directory.CreateDirectory(Path.GetDirectoryName(PreferencePath));
        File.WriteAllText(PreferencePath,new JavaScriptSerializer().Serialize(new Dictionary<string,bool>{{"Enabled",Enabled}}));
    }
}

public static class WakePolicy {
    internal static bool Confirms(string expected,string heard) {
        string actual=Normalize(heard);
        // Require the greeting and a complete name, allowing English transliterations.
        actual=Regex.Replace(actual,@"^(hey|hello|okay|ok) (?:shru ?thi|shru ?ti|shrooti|shruty|sruti|sruthi|shruti)(?: shruti)?$","$1 shruti");
        return Regex.Replace(actual,@"^ok ","okay ")==Regex.Replace(Normalize(expected),@"^ok ","okay ");
    }
    public static string Normalize(string text) {return Regex.Replace(Regex.Replace((text??"").ToLowerInvariant(),@"[^a-z ]"," "),@"\s+"," ").Trim();}
    public static bool Matches(WakeSettings settings,string phrase,double confidence,IEnumerable<float> wordConfidence) {
        if(wordConfidence==null)return false;
        var words=wordConfidence.ToArray();
        return !double.IsNaN(confidence) && confidence<=1 && confidence>=settings.Confidence && settings.Phrases.Any(p=>Normalize(p)==Normalize(phrase)) && words.Length==Normalize(phrase).Split(' ').Length && words.All(c=>!float.IsNaN(c) && c<=1 && c+0.000001>=settings.WordConfidence);
    }
    public static bool CanMonitor(bool enabled,ConversationState state,bool paused,bool playing,bool busy,double now,double notBefore) {
        return enabled && state==ConversationState.HIDDEN && !paused && !playing && !busy && now>=notBefore;
    }
}

// Absolute PCM positions make a lossless handoff possible, including bytes read ahead by SAPI.
// Eight seconds / 256 KiB is a strict memory bound, independent of standby duration.
public sealed class WakePcmBuffer {
    readonly byte[] bytes;
    long total;
    public WakePcmBuffer(int capacity=256000) {if(capacity<3200 || capacity%2!=0)throw new ArgumentOutOfRangeException("capacity");bytes=new byte[capacity];}
    public long Total {get {return total;}}
    public int Retained {get {return (int)Math.Min(total,bytes.Length);}}
    public void Add(byte[] data) {
        if(data==null || data.Length%2!=0)throw new InvalidDataException("Wake audio must contain complete 16-bit PCM samples.");
        int skip=Math.Max(0,data.Length-bytes.Length);long start=total+skip;
        for(int i=skip;i<data.Length;i++)bytes[(int)((start+i-skip)%bytes.Length)]=data[i];
        total+=data.Length;
    }
    public AudioPreRoll.Frame[] From(long offset) {
        if(offset<total-Retained || offset>total || offset%2!=0)throw new InvalidOperationException("Wake audio handoff exceeded its memory buffer. Please repeat your request or use Left Alt.");
        var frames=new List<AudioPreRoll.Frame>();
        for(long p=offset;p<total;) {
            int length=(int)Math.Min(3200,total-p);var frame=new byte[length];
            for(int i=0;i<length;i++)frame[i]=bytes[(int)((p+i)%bytes.Length)];
            p+=length;frames.Add(new AudioPreRoll.Frame {Data=frame,Time=(p-total)/32000.0});
        }
        return frames.ToArray();
    }
}

// SAPI reads this stream; it NEVER opens its own audio device. The caller owns one waveIn handle.
internal sealed class WakeInputStream : Stream {
    readonly Func<CancellationToken,byte[]> read;
    readonly CancellationTokenSource readStop;
    readonly object sync=new object();
    readonly WakePcmBuffer buffer=new WakePcmBuffer();
    byte[] current=new byte[0];int index,disposed;long position;bool ended;
    public Exception SourceFailure {get;private set;}
    public WakeInputStream(Func<CancellationToken,byte[]> read,CancellationToken token) {this.read=read;readStop=CancellationTokenSource.CreateLinkedTokenSource(token);}
    public override int Read(byte[] destination,int offset,int count) {
        lock(sync) {
            int copied=0;
            // Native SAPI treats a short IStream read as EOF. Fill across waveIn frames.
            while(copied<count && !ended && !readStop.IsCancellationRequested) {
                if(index==current.Length) {
                    try {current=read(readStop.Token);}catch(OperationCanceledException){break;}catch(Exception ex){SourceFailure=ex;ended=true;break;}
                    if(current==null || current.Length==0){ended=true;break;}
                    buffer.Add(current);index=0;
                }
                int length=Math.Min(count-copied,current.Length-index);Array.Copy(current,index,destination,offset+copied,length);index+=length;position+=length;copied+=length;
            }
            return copied;
        }
    }
    void Stop() {
        // Unblock an in-flight native read BEFORE taking its lock or snapshotting PCM.
        try {readStop.Cancel();}catch(ObjectDisposedException){}
        lock(sync)ended=true;
    }
    public AudioPreRoll.Frame[] TailFrom(long offset) {Stop();lock(sync)return buffer.From(offset);}
    public override bool CanRead {get {return !ended;}}
    public override bool CanSeek {get {return false;}}
    public override bool CanWrite {get {return false;}}
    // .NET Framework's SAPI wrapper queries Length even for non-seekable streams.
    // This is a continuous source; cancellation/EOF, rather than length, ends input.
    public override long Length {get {return 1L<<40;}}
    public override long Position {get {return position;}set {throw new NotSupportedException();}}
    public override void Flush() {}
    public override long Seek(long offset,SeekOrigin origin) {
        // SAPI uses IStream.Seek(0, Current) to query position, even on live input.
        if(offset==0 && origin==SeekOrigin.Current)return position;
        if(offset==position && origin==SeekOrigin.Begin)return position;
        throw new NotSupportedException("Live wake input cannot rewind.");
    }
    public override void SetLength(long value) {throw new NotSupportedException();}
    public override void Write(byte[] buffer,int offset,int count) {throw new NotSupportedException();}
    protected override void Dispose(bool disposing) {
        if(Interlocked.Exchange(ref disposed,1)==0){Stop();lock(sync)current=new byte[0];readStop.Dispose();}
        base.Dispose(disposing);
    }
}

public sealed class WakeDetection {
    public AudioPreRoll.Frame[] Tail;
    public double Confidence;
}

public sealed class WakeDetector : IDisposable {
    readonly SpeechRecognitionEngine recognizer;
    readonly WakeInputStream stream;
    readonly WakeSettings settings;
    readonly CancellationToken token;
    public WakeDetector(WakeSettings settings,Func<CancellationToken,byte[]> read,CancellationToken token) {
        settings.Validate();this.settings=settings;this.token=token;
        var installed=SpeechRecognitionEngine.InstalledRecognizers().FirstOrDefault(r=>r.Culture.Name.Equals(settings.Culture,StringComparison.OrdinalIgnoreCase));
        if(installed==null)throw new InvalidOperationException("Offline wake listening needs the Windows "+settings.Culture+" speech recognizer. Install the English Speech language feature in Windows Settings, then restart Shruti. Left Alt still works. No cloud listener is used.");
        try {
            recognizer=new SpeechRecognitionEngine(installed);
            var wakeGrammar=CreateGrammar(settings,installed.Culture);wakeGrammar.Name="shruti_wake";
            recognizer.LoadGrammar(wakeGrammar);
            recognizer.MaxAlternates=3;
            recognizer.InitialSilenceTimeout=TimeSpan.Zero;
            recognizer.BabbleTimeout=TimeSpan.Zero;
            recognizer.EndSilenceTimeout=TimeSpan.FromMilliseconds(150);
            recognizer.EndSilenceTimeoutAmbiguous=TimeSpan.FromMilliseconds(300);
            stream=new WakeInputStream(read,token);
            recognizer.SetInputToAudioStream(stream,new SpeechAudioFormatInfo(16000,AudioBitsPerSample.Sixteen,AudioChannel.Mono));
        }catch {Dispose();throw;}
    }
    internal static Grammar CreateGrammar(WakeSettings settings,System.Globalization.CultureInfo culture) {
        var alternatives=new SrgsOneOf();
        foreach(string phrase in settings.Phrases) {
            alternatives.Add(new SrgsItem(phrase));
            var words=phrase.Split(' ');
            if(culture.Name.Equals("en-US",StringComparison.OrdinalIgnoreCase) && words.Length==2 && words[1].Equals("shruti",StringComparison.OrdinalIgnoreCase)) {
                foreach(string phones in new[]{"sh r uw t iy","sh r uh t iy"}) {
                    var item=new SrgsItem();
                    item.Add(new SrgsToken(words[0]));
                    item.Add(new SrgsToken("shruti") {Pronunciation=phones});
                    alternatives.Add(item);
                }
            }
        }
        var rule=new SrgsRule("wake",alternatives);
        var document=new SrgsDocument {Culture=culture,PhoneticAlphabet=SrgsPhoneticAlphabet.Sapi};
        document.Rules.Add(rule);document.Root=rule;
        return new Grammar(document);
    }
    public WakeDetection Wait() {
        // Keep one recognition stream alive across rejected phrases and arbitrarily long silence.
        // Repeated synchronous Recognize() calls reset SAPI's audio time base and corrupt PCM offsets.
        var accepted=new TaskCompletionSource<RecognitionResult>();
        EventHandler<SpeechRecognizedEventArgs> heard=(sender,args)=> {
            var result=args.Result;
            if(result==null || result.Grammar==null || result.Grammar.Name!="shruti_wake")return;
            bool match=WakePolicy.Matches(settings,result.Text,result.Confidence,result.Words.Select(w=>w.Confidence)) && result.Audio!=null;
            if(match && !accepted.Task.IsCompleted) {
                match=false;
                try {
                    using(var audio=new MemoryStream()) {
                        result.Audio.WriteToAudioStream(audio);
                        if(audio.Length>=9600 && audio.Length<=96000) {
                            // Even consecutive high-confidence guesses must agree with Whisper.
                            audio.Write(new byte[16000],0,16000);
                            string heardText=FinalSpeech.WakeText(audio.ToArray(),token);
                            match=WakePolicy.Confirms(result.Text,heardText);
                        }
                    }
                    SessionLog.Write("wake=second_check confirmed="+match);
                } catch(OperationCanceledException){return;}
                catch(Exception ex){
                    SessionLog.Write("wake=verification_failed error_type="+ex.GetType().Name);
                    accepted.TrySetException(new InvalidOperationException("Wake verification failed. Check the local Whisper base.en model and runtime. Left Alt still works.",ex));
                    return;
                }
            }
            // Only a fixed configured phrase label is logged, never nearby speech.
            string phrase=WakePolicy.Normalize(result.Text);
            string label=settings.Phrases.Any(p=>WakePolicy.Normalize(p)==phrase)?phrase.Replace(' ','_'):"other";
            SessionLog.Write("wake=candidate phrase="+label+" accepted="+match+" confidence="+result.Confidence.ToString("F2",System.Globalization.CultureInfo.InvariantCulture)+" minimum_word_confidence="+(result.Words.Count==0?0:result.Words.Min(w=>w.Confidence)).ToString("F2",System.Globalization.CultureInfo.InvariantCulture));
            if(match)accepted.TrySetResult(result);
        };
        EventHandler<RecognizeCompletedEventArgs> completed=(sender,args)=>accepted.TrySetException(new InvalidOperationException("The offline wake recognizer stopped. Check the microphone and installed English speech engine, then toggle wake listening off and on.",args.Error));
        EventHandler<SpeechRecognitionRejectedEventArgs> rejected=(sender,args)=>SessionLog.Write("wake=rejected confidence="+(args.Result==null?0:args.Result.Confidence).ToString("F2",System.Globalization.CultureInfo.InvariantCulture));
        recognizer.SpeechRecognitionRejected+=rejected;
        recognizer.SpeechRecognized+=heard;recognizer.RecognizeCompleted+=completed;
        try {
            token.ThrowIfCancellationRequested();recognizer.RecognizeAsync(RecognizeMode.Multiple);
            while(!accepted.Task.IsCompleted){token.ThrowIfCancellationRequested();CheckCaptureFailure();Thread.Sleep(20);}
            token.ThrowIfCancellationRequested();CheckCaptureFailure();var result=accepted.Task.GetAwaiter().GetResult();
            long end=(long)Math.Round((result.Audio.AudioPosition+result.Audio.Duration).TotalSeconds*16000)*2;
            return new WakeDetection {Tail=stream.TailFrom(end),Confidence=result.Confidence};
        } finally {
            try {recognizer.RecognizeAsyncCancel();}catch(InvalidOperationException){}
            recognizer.SpeechRecognitionRejected-=rejected;
            recognizer.SpeechRecognized-=heard;recognizer.RecognizeCompleted-=completed;
        }
    }
    void CheckCaptureFailure() {
        if(stream.SourceFailure!=null)throw new InvalidOperationException("Wake audio capture failed. Check the microphone connection and Windows microphone permission, then toggle wake listening off and on. Left Alt remains available.",stream.SourceFailure);
    }
    public void Dispose() {if(stream!=null)stream.Dispose();if(recognizer!=null)recognizer.Dispose();}
}
