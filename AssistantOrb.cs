using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Drawing.Imaging;
using System.Windows.Forms;

public enum AssistantState { IDLE, LISTENING, THINKING, SPEAKING }

// The colored folds are generated on a spherical surface in desktop coordinates.
public sealed class AssistantOrb : Control
{
    readonly Timer animation = new Timer { Interval=50 };
    readonly Stopwatch clock=Stopwatch.StartNew();
    double previous, phase;
    float level, target, expansion, speed=0.22f;
    readonly int[] palette = new int[256];
    static readonly float[] waves = MakeWaves();
    int[] pixelsBuffer;
    static float[] MakeWaves() {
        var table = new float[4096];
        for (int i=0;i<table.Length;i++) table[i]=(float)Math.Sin(i*2*Math.PI/table.Length);
        return table;
    }
    static float Wave(float angle) { return waves[((int)(angle*651.89865f)) & 4095]; }
    static float Clamp(float value) { return Math.Max(0,Math.Min(1,value)); }
    static int Blend(int a,int b,float t) {
        int red=(int)(((a>>16)&255)*(1-t)+((b>>16)&255)*t);
        int green=(int)(((a>>8)&255)*(1-t)+((b>>8)&255)*t);
        int blue=(int)((a&255)*(1-t)+(b&255)*t);
        return (red<<16)|(green<<8)|blue;
    }
    AssistantState state;
    public AssistantState State { get { return state; } }
    public float SmoothedAmplitude { get { return level; } }
    public AssistantOrb() {
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
        int[] stops={0xef4fbd,0xd56bc7,0xb192d4,0xa1bce9,0x83ebef};
        for(int i=0;i<256;i++) {
            float at=i*(stops.Length-1)/255f;
            int k=Math.Min(stops.Length-2,(int)at);
            palette[i]=Blend(stops[k],stops[k+1],at-k);
        }
        animation.Tick += delegate { Invalidate(); }; animation.Start();
    }
    public void UseExternalClock() { animation.Stop(); }
    public void SetActivity(AssistantState next,float amplitude) { state=next; target=Math.Max(0,Math.Min(1,amplitude)); }
    void Advance() {
        double now=clock.Elapsed.TotalSeconds,dt=Math.Min(0.12,Math.Max(0.001,now-previous)); previous=now;
        level+=(target-level)*(float)(1-Math.Exp(-dt/(target>level?0.065:0.32)));
        float size=state==AssistantState.IDLE?0:state==AssistantState.THINKING?0.07f:0.13f;
        expansion+=(size-expansion)*(float)(1-Math.Exp(-dt/0.4));
        speed+=((state==AssistantState.THINKING?0.9f:0.22f)-speed)*(float)(1-Math.Exp(-dt/0.6)); phase+=dt*speed;
    }
    public Bitmap Render(int pixels) {
        Advance();
        var bitmap=new Bitmap(pixels,pixels,PixelFormat.Format32bppPArgb);
        if(pixelsBuffer==null || pixelsBuffer.Length!=pixels*pixels) pixelsBuffer=new int[pixels*pixels];
        else Array.Clear(pixelsBuffer,0,pixelsBuffer.Length);
        float t=(float)phase*2.7f;
        float radius=pixels*0.35f*(1+expansion+level*0.09f+0.014f*Wave((float)previous*1.2f));
        float cx=pixels*0.5f, cy=cx+pixels*0.006f*Wave((float)previous*0.65f);
        float angle=0.3f+1.25f*Wave(t*0.66f);
        float sin=Wave(angle),cos=Wave(angle+1.5708f);
        float feather=Math.Max(1.25f,radius*0.027f);
        for(int row=Math.Max(0,(int)(cy-radius-1));row<Math.Min(pixels,cy+radius+1);row++) {
            float y=(row+0.5f-cy)/radius;
            for(int col=Math.Max(0,(int)(cx-radius-1));col<Math.Min(pixels,cx+radius+1);col++) {
                float x=(col+0.5f-cx)/radius;
                float depth=1-x*x-y*y;
                if(depth<=0) continue;
                float z=(float)Math.Sqrt(depth);
                float u=x*cos+y*sin, v=y*cos-x*sin;
                // Depth bends each fold around the rim; two traveling waves change its width.
                float ripple=Wave(u*3.1f+t)+0.36f*Wave(5*u-1.2f*t);
                float fold=Wave(5.3f*v+1.6f*ripple+1.8f*z+t*0.76f);
                float color=Clamp(0.5f+0.44f*fold+0.12f*Wave(3*u-t+2*z));
                int surface=palette[(int)(255*color)];
                // A drifting fold exposes the pale inner shell near the poles.
                float edge=Math.Abs(y+0.19f*ripple+0.12f*Wave(x*4-t))-0.77f;
                float opening=Clamp(edge*8+0.4f);
                opening=opening*opening*(3-2*opening);
                int shell=y<0?Blend(0xee60c7,0xfff6fb,Clamp((1+y)*3.8f)):
                              Blend(0x9bf6f4,0xf4ffff,Clamp((1-y)*3.4f));
                int rgb=Blend(surface,shell,opening);
                rgb=Blend(rgb,0xffecff,0.22f*(1-z)*(1-z));
                int alpha=(int)(255*Clamp(depth*radius/(2*feather)));
                pixelsBuffer[row*pixels+col]=(alpha<<24)|((((rgb>>16)&255)*alpha/255)<<16)|
                    ((((rgb>>8)&255)*alpha/255)<<8)|((rgb&255)*alpha/255);
            }
        }
        var data=bitmap.LockBits(new Rectangle(0,0,pixels,pixels),ImageLockMode.WriteOnly,bitmap.PixelFormat);
        try { Marshal.Copy(pixelsBuffer,0,data.Scan0,pixelsBuffer.Length); }
        finally { bitmap.UnlockBits(data); }
        return bitmap;
    }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e); using(var frame=Render(Math.Max(1,Math.Min(Width,Height)))) e.Graphics.DrawImageUnscaled(frame,0,0);
    }
    protected override void Dispose(bool disposing) { if(disposing) animation.Dispose();base.Dispose(disposing); }
}
