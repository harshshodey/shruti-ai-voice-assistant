using System;
using System.IO;
using System.Media;

// One owned playback resource. No service, recording, or API key is needed.
internal sealed class TimerAlarm : IDisposable
{
    readonly MemoryStream audio;
    readonly SoundPlayer player;
    readonly Func<DateTimeOffset> now;
    DateTimeOffset? stopAt;
    internal bool IsRinging {get {return stopAt.HasValue;}}
    internal TimerAlarm(Func<DateTimeOffset> now) {
        this.now=now;
        const int rate=22050, samples=rate*2;
        audio=new MemoryStream();
        using(var writer=new BinaryWriter(audio,System.Text.Encoding.ASCII,true)) {
            writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+samples*2);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);
            writer.Write((short)1);writer.Write((short)1);writer.Write(rate);writer.Write(rate*2);
            writer.Write((short)2);writer.Write((short)16);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));writer.Write(samples*2);
            for(int i=0;i<samples;i++) {
                double t=i/(double)rate;
                double local=t<0.18?t:t>=0.32 && t<0.50?t-0.32:-1;
                double envelope=local<0?0:Math.Min(1,Math.Min(local/0.015,(0.18-local)/0.025));
                writer.Write((short)(6000*envelope*Math.Sin(2*Math.PI*660*t)));
            }
        }
        audio.Position=0;player=new SoundPlayer(audio);player.Load();
    }
    internal void Start() {
        Stop();player.PlayLooping();stopAt=now().AddSeconds(30);
    }
    internal void CheckTimeout() {if(stopAt.HasValue && now()>=stopAt.Value)Stop();}
    internal bool Stop() {
        if(!IsRinging)return false;
        player.Stop();stopAt=null;return true;
    }
    public void Dispose() {Stop();player.Dispose();audio.Dispose();}
}
