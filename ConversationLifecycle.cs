using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public enum ConversationState { HIDDEN, LISTENING, THINKING, SPEAKING, WAITING_FOR_FOLLOWUP, RECOVERY }

// Recognition segments are not turns. This policy accumulates them until completion is established.
public sealed class SpeechTurn
{
    public double EndOfUtteranceSilenceSeconds { get; private set; }
    public SpeechTurn(double? silenceSeconds=null) {
        double configured=3;
        string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"conversation-settings.json");
        if(!silenceSeconds.HasValue && File.Exists(path)) {
            try {
                var settings=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,double>>(File.ReadAllText(path));
                configured=settings["EndOfUtteranceSilenceSeconds"];
            } catch { throw new InvalidOperationException("Cannot read conversation-settings.json. Set EndOfUtteranceSilenceSeconds to a number between 1 and 300."); }
        }
        EndOfUtteranceSilenceSeconds=silenceSeconds??configured;
        if(double.IsNaN(EndOfUtteranceSilenceSeconds) || EndOfUtteranceSilenceSeconds<1 || EndOfUtteranceSilenceSeconds>300)
            throw new InvalidOperationException("EndOfUtteranceSilenceSeconds must be between 1 and 300.");
    }
    public const double FollowupSeconds=8;
    public const double InitialListenSeconds=12;
    public bool EmptyInitialTurnExpired(double elapsed) { return elapsed>=InitialListenSeconds && Text.Length==0; }
    readonly List<string> segments=new List<string>();
    string partial="";
    double lastActivity;
    public bool Started { get; private set; }
    public bool SegmentFinalized { get; private set; }
    public double LastSpeechTime { get { return lastActivity; } }
    bool submitted;
    bool finalAccepted;
    public string Text { get { return string.Join(" ",segments.Concat(string.IsNullOrWhiteSpace(partial)?new string[0]:new[]{partial})).Trim(); } }
    public void Observe(double now,bool voice,string segment,string nextPartial) {
        SegmentFinalized=!string.IsNullOrWhiteSpace(segment);
        if(SegmentFinalized) { segments.Add(segment.Trim());partial=""; }
        nextPartial=(nextPartial??"").Trim();
        // Keep recognition exactly, but decoder guesses during noise are not voice activity.
        // A transient empty partial is not permission to discard already recognized words.
        if(nextPartial.Length>0)partial=nextPartial;
        if(voice) { Started=true;lastActivity=now; }
    }
    public double Silence(double now) { return Math.Max(0,now-lastActivity); }
    public bool ShouldSubmit(double now) {
        if(submitted || !Started || Text.Length==0)return false;
        return Silence(now)>=EndOfUtteranceSilenceSeconds;
    }
    public bool TrySubmit(double now,bool manual) {
        if(submitted || Text.Length==0 || (segments.Count==0 && !finalAccepted) || (!manual && !ShouldSubmit(now)))return false;
        submitted=true;return true;
    }
    public bool FollowupExpired(double now) { return !Started && now>=FollowupSeconds; }
    public string Finish(string finalSegment) {
        // FinalResult replaces the live partial; previously finalized segments remain intact.
        // A rejected/empty final result invalidates the live hypothesis; it is not accepted speech.
        partial=(finalSegment??"").Trim();
        finalAccepted=partial.Length>0;
        return Text;
    }
}

// Stateful second-order Butterworth high-pass for 16 kHz mono input. Keep
// raw frames for playback echo comparison and the wake-to-command handoff.
internal sealed class SpeechFilter {
    static readonly double k=Math.Tan(Math.PI*100/16000);
    static readonly double b=1/(1+Math.Sqrt(2)*k+k*k);
    static readonly double a1=2*(k*k-1)*b,a2=(1-Math.Sqrt(2)*k+k*k)*b;
    double x1,x2,y1,y2;
    internal byte[] Process(byte[] input) {
        var output=new byte[input.Length];
        for(int i=0;i+1<input.Length;i+=2) {
            double x=BitConverter.ToInt16(input,i);
            double y=b*(x-2*x1+x2)-a1*y1-a2*y2;
            x2=x1;x1=x;y2=y1;y1=y;
            int s=(int)Math.Max(-32768,Math.Min(32767,Math.Round(y)));
            output[i]=(byte)s;output[i+1]=(byte)(s>>8);
        }
        return output;
    }
}

// Energy-based VAD with a quiet noise floor and sustained onset.
public sealed class SpeechActivity
{
    double floor=0.002, sustained, previousRms, stableSeconds,elapsed,initialPeak;
    bool initialized;
    public bool Candidate { get; private set; }
    public double Rms { get; private set; }
    // A short first word can end before the energy detector has calibrated.
    // Require a finalized high-confidence decoder result as independent evidence.
    internal bool ConfirmEarlyWord(string segment,double confidence) {
        return elapsed<=2 && initialPeak>=0.008 && !string.IsNullOrWhiteSpace(segment) && confidence>=0.85 && confidence<=1;
    }
    public bool Observe(byte[] pcm) {
        double sum=0;int samples=pcm.Length/2;
        for(int i=0;i+1<pcm.Length;i+=2) { double value=BitConverter.ToInt16(pcm,i)/32768.0;sum+=value*value; }
        double rms=Math.Sqrt(sum/Math.Max(1,samples));
        Rms=rms;
        if(elapsed<0.5)initialPeak=Math.Max(initialPeak,rms);
        // A first frame can already be speech. Adapt quickly down to a quieter
        // room, or use a changing envelope as evidence of immediate speech.
        if(!initialized) { initialized=true;floor=Math.Max(0.002,rms);previousRms=rms;Candidate=false;return false; }
        double duration=samples/16000.0;
        elapsed+=duration;
        // Steady fan/hum must become the noise floor rather than permanent speech.
        stableSeconds=Math.Abs(rms-previousRms)<Math.Max(0.001,previousRms*0.12)?stableSeconds+duration:0;
        if(rms<floor*0.55)floor=Math.Max(0.002,rms);
        else if(elapsed<=0.5 && rms>floor*1.8)floor=0.002;
        previousRms=rms;
        if(stableSeconds>0.7)floor=floor*0.8+rms*0.2;
        Candidate=rms>Math.Max(0.0045,floor*2.25);
        sustained=Candidate?sustained+samples/16000.0:0;
        if(!Candidate)floor=floor*0.95+rms*0.05;
        return sustained>=0.15;
    }
}

// Conservative recognition guard, not acoustic echo cancellation. Headphones are recommended.
public sealed class BargeInGate {
    readonly HashSet<string> replyWords;
    readonly string reply;
    static readonly HashSet<string> filler=new HashSet<string>("a an the is are was were be been it that this in on at to of for and or with i you me my your please no yes".Split(' '));
    double sustained,lastVoice=double.NegativeInfinity,distinctSince=double.NaN;
    readonly Queue<Tuple<double,double>> voicedFrames=new Queue<Tuple<double,double>>();
    public BargeInGate(string answer) {reply=Normalize(answer);replyWords=new HashSet<string>(reply.Split(' ').Select(EchoWord));}
    static string Normalize(string text) {return System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace((text??"").ToLowerInvariant(),"[^a-z0-9 ]"," ")," +"," ").Trim();}
    // Used only for echo comparison. Never alter the actual recognized request.
    static string EchoWord(string word) {
        if(word.Length>4 && word.EndsWith("ies"))return word.Substring(0,word.Length-3)+"y";
        if(word.Length>4 && (word.EndsWith("ches") || word.EndsWith("shes") || word.EndsWith("xes")))return word.Substring(0,word.Length-2);
        if(word.Length>3 && word.EndsWith("s") && !word.EndsWith("ss"))return word.Substring(0,word.Length-1);
        return word;
    }
    public bool IsEcho(string text) {
        string clean=Normalize(text);if(clean.Length==0)return true;
        var words=clean.Split(' ');
        var content=words.Where(w=>!filler.Contains(w)).Select(EchoWord).ToArray();
        return (" "+reply+" ").Contains(" "+clean+" ") ||
            (content.Length>0 && content.Count(w=>replyWords.Contains(w))>=(int)Math.Ceiling(content.Length*0.65));
    }
    internal string Evidence(double now) {return "voice_age_s="+(now-lastVoice).ToString("F2",System.Globalization.CultureInfo.InvariantCulture)+" sustained_s="+sustained.ToString("F2",System.Globalization.CultureInfo.InvariantCulture);}
    public bool Observe(double now,double duration,bool voice,double rms,string recognized,bool finalized=true,bool acousticEcho=false) {
        // VAD syllable gaps and the final endpoint pause must not discard an otherwise valid utterance.
        // Only non-echo voiced frames contribute; the rolling window bounds old evidence.
        if(!acousticEcho && voice && rms>=0.005){voicedFrames.Enqueue(Tuple.Create(now,duration));lastVoice=now;}
        while(voicedFrames.Count>0 && now-voicedFrames.Peek().Item1>5)voicedFrames.Dequeue();
        sustained=voicedFrames.Sum(frame=>frame.Item2);
        if(acousticEcho)return false;
        string clean=Normalize(recognized);
        bool stop=System.Text.RegularExpressions.Regex.IsMatch(clean,@"^(?:(?:stop|wait|pause|quiet)(?: shruti)? ?)+$") && !IsEcho(clean);
        int novel=clean.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).Where(w=>!filler.Contains(w)).Select(EchoWord).Distinct().Count(w=>!replyWords.Contains(w));
        bool distinct=stop || (novel>=2 && !IsEcho(clean));
        if(!distinct || now-lastVoice>1.5)distinctSince=double.NaN;
        else if(double.IsNaN(distinctSince))distinctSince=now;
        // A confident final result appears for one frame only. Requiring it
        // to persist until the next frame loses short commands like "stop".
        return sustained+0.0001>=(stop?0.1:0.3) && now-lastVoice<=1.5 && distinct &&
            (finalized || now-distinctSince+0.0001>=(stop?0.1:0.2));
    }
}

// Retains the audio that led to a detection; decoding is restarted on these exact frames.
public sealed class AudioPreRoll {
    public sealed class Frame { public byte[] Data;public double Time; }
    readonly Queue<Frame> frames=new Queue<Frame>();
    readonly double seconds;
    public AudioPreRoll(double seconds=3) {this.seconds=seconds;}
    public void Add(byte[] data,double now) {frames.Enqueue(new Frame {Data=data,Time=now});while(frames.Count>0 && now-frames.Peek().Time>seconds)frames.Dequeue();}
    public Frame[] Snapshot() {return frames.ToArray();}
    public Frame[] SnapshotFrom(double time) {return frames.Where(frame=>frame.Time>=time).ToArray();}
}

// Diagnostic events only: no transcript, audio, provider body, credential or exception message.
public static class SessionLog
{
    public static bool Enabled=true;
    static readonly object sync=new object();
    public static readonly string FilePath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Shruti","conversation-debug.log");
    public static void Write(string eventName) {
        if(!Enabled)return;
        lock(sync)try {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            if(File.Exists(FilePath) && new FileInfo(FilePath).Length>262144)File.WriteAllText(FilePath,"");
            File.AppendAllText(FilePath,DateTime.UtcNow.ToString("o")+" "+eventName+Environment.NewLine);
        } catch { }
    }
}

