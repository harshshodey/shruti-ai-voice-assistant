using System;
using System.Collections.Generic;
using NAudio.Wave;

// Bounded reference of the PCM actually supplied to Windows, including underrun silence.
// This is an echo rejection guard, not full acoustic echo cancellation or speaker verification.
public sealed class PlaybackEchoReference {
    const int Rate=2000;
    readonly float[] samples=new float[Rate*10];
    readonly object sync=new object();
    readonly int nativeRate,channels,blockAlign;
    long total;int phase,accumulated;double sum;
    public PlaybackEchoReference(WaveFormat format) {nativeRate=format.SampleRate;channels=format.Channels;blockAlign=format.BlockAlign;}
    public void Add(byte[] pcm,int offset,int count) {
        lock(sync)for(int p=offset;p+blockAlign<=offset+count;p+=blockAlign) {
            double mono=0;for(int c=0;c<channels;c++)mono+=BitConverter.ToInt16(pcm,p+c*2)/32768.0;mono/=channels;
            sum+=mono;accumulated++;phase+=Rate;
            if(phase>=nativeRate){samples[(int)(total%samples.Length)]=(float)(sum/accumulated);total++;phase-=nativeRate;sum=0;accumulated=0;}
        }
    }
    public double Correlation(byte[] microphone,long playedBytes) {
        int length=microphone.Length/16;if(length<80)return 0;var input=new double[length];double inputMean=0,inputEnergy=0;
        for(int i=0;i<length;i++){double value=0;for(int n=0;n<8;n++)value+=BitConverter.ToInt16(microphone,(i*8+n)*2)/32768.0;input[i]=value/8;inputMean+=input[i];}
        inputMean/=length;for(int i=0;i<length;i++){input[i]-=inputMean;inputEnergy+=input[i]*input[i];}
        if(inputEnergy/length<0.000004)return 0;
        long played=(long)(Math.Max(0,playedBytes)/(double)blockAlign/nativeRate*Rate);
        float[] reference;
        lock(sync) {
            long start=Math.Max(total-samples.Length,Math.Max(0,played-Rate*2));long end=Math.Min(total,played+Rate/5);
            if(end-start<length)return 0;reference=new float[(int)(end-start)];for(int i=0;i<reference.Length;i++)reference[i]=samples[(int)((start+i)%samples.Length)];
        }
        var prefix=new double[reference.Length+1];var square=new double[reference.Length+1];
        for(int i=0;i<reference.Length;i++){prefix[i+1]=prefix[i]+reference[i];square[i+1]=square[i]+reference[i]*reference[i];}
        double best=0;
        for(int offset=0;offset+length<=reference.Length;offset++) {
            double sum=prefix[offset+length]-prefix[offset];double energy=square[offset+length]-square[offset]-sum*sum/length,dot=0;
            for(int i=0;i<length;i++)dot+=input[i]*reference[offset+i];
            if(energy/length<0.000004)continue;double score=Math.Abs(dot)/Math.Sqrt(inputEnergy*energy);if(score>best)best=score;
            if(best>=0.85)break;
        }
        return best;
    }
}
