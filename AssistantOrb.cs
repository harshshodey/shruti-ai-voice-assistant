using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

public enum AssistantState { IDLE, LISTENING, THINKING, SPEAKING }

// Evolved original layered-light renderer; no labels, contours, or decorative orbit.
public sealed class AssistantOrb : Control
{
    readonly Timer animation = new Timer { Interval=50 };
    readonly Stopwatch clock=Stopwatch.StartNew();
    double previous, phase;
    float level, target, expansion, speed=0.22f;
    Color tint=Color.FromArgb(60,213,217);
    AssistantState state;
    public AssistantState State { get { return state; } }
    public float SmoothedAmplitude { get { return level; } }
    public AssistantOrb() {
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
        animation.Tick += delegate { Invalidate(); }; animation.Start();
    }
    public void UseExternalClock() { animation.Stop(); }
    public void SetActivity(AssistantState next,float amplitude) { state=next; target=Math.Max(0,Math.Min(1,amplitude)); }
    static Color Mix(Color a,Color b,float t) { return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t)); }
    void Advance() {
        double now=clock.Elapsed.TotalSeconds,dt=Math.Min(0.12,Math.Max(0.001,now-previous)); previous=now;
        level+=(target-level)*(float)(1-Math.Exp(-dt/(target>level?0.065:0.32)));
        float size=state==AssistantState.IDLE?0:state==AssistantState.THINKING?0.07f:0.13f;
        expansion+=(size-expansion)*(float)(1-Math.Exp(-dt/0.4));
        speed+=((state==AssistantState.THINKING?0.9f:0.22f)-speed)*(float)(1-Math.Exp(-dt/0.6)); phase+=dt*speed;
        Color wanted=state==AssistantState.THINKING?Color.FromArgb(130,112,235):state==AssistantState.LISTENING?Color.FromArgb(55,235,210):state==AssistantState.SPEAKING?Color.FromArgb(77,168,252):Color.FromArgb(60,213,217);
        tint=Mix(tint,wanted,(float)(1-Math.Exp(-dt/0.45)));
    }
    static void Glow(Graphics g,float x,float y,float r,Color color,int alpha) {
        using(var path=new GraphicsPath()) { path.AddEllipse(x-r,y-r,r*2,r*2);
            using(var brush=new PathGradientBrush(path)) { brush.CenterColor=Color.FromArgb(alpha,color); brush.SurroundColors=new[]{Color.FromArgb(0,color)}; g.FillPath(brush,path); }
        }
    }
    public Bitmap Render(int pixels) {
        Advance(); var bitmap=new Bitmap(pixels,pixels,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(bitmap)) {
            g.Clear(Color.Transparent); g.SmoothingMode=SmoothingMode.AntiAlias; g.CompositingQuality=CompositingQuality.HighQuality;
            // 200 logical pixel canvas gives a ~116 px idle sphere, room for its soft glow.
            float r=pixels*0.29f*(1+expansion+level*0.09f+0.018f*(float)Math.Sin(previous*1.2));
            float x=pixels/2f,y=pixels/2f+(float)Math.Sin(previous*0.65)*pixels*0.007f;
            Glow(g,x,y,r*1.48f,tint,(int)(40+level*18));
            using(var circle=new GraphicsPath()) {
                circle.AddEllipse(x-r,y-r,r*2,r*2);
                using(var body=new PathGradientBrush(circle)) {
                    body.CenterPoint=new PointF(x-r*0.32f,y-r*0.36f);
                    body.CenterColor=Color.FromArgb(240,31,99,133); body.SurroundColors=new[]{Color.FromArgb(228,7,19,45)};
                    g.FillPath(body,circle);
                }
                var saved=g.Save();g.SetClip(circle,CombineMode.Intersect);
                for(int i=0;i<7;i++) {
                    double a=phase*(1+i*0.07)+i*1.73;
                    float px=x+(float)Math.Cos(a)*r*0.48f,py=y+(float)Math.Sin(a*1.19)*r*0.48f;
                    Glow(g,px,py,r*(0.66f+0.06f*(float)Math.Sin(a)),i%3==0?Color.FromArgb(160,95,231):i%3==1?tint:Color.FromArgb(46,144,233),115);
                }
                // Wide translucent currents produce volume without visible waveform strokes.
                for(int i=0;i<3;i++) {
                    var layer=g.Save(); g.TranslateTransform(x,y);g.RotateTransform((float)(phase*22+i*65));g.ScaleTransform(1,0.38f);
                    Glow(g,-r*0.16f,r*0.45f*(float)Math.Sin(phase+i),r*0.92f,i==1?Color.FromArgb(153,105,234):tint,65);g.Restore(layer);
                }
                Glow(g,x-r*0.36f,y-r*0.44f,r*0.58f,Color.FromArgb(194,246,255),98);
                Glow(g,x+r*0.55f,y+r*0.45f,r*0.55f,Color.FromArgb(65,62,171),70);
                g.Restore(saved);
            }
        }
        return bitmap;
    }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e); using(var frame=Render(Math.Max(1,Math.Min(Width,Height)))) e.Graphics.DrawImageUnscaled(frame,0,0);
    }
    protected override void Dispose(bool disposing) { if(disposing) animation.Dispose();base.Dispose(disposing); }
}
