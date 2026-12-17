using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Per-pixel alpha, not a chroma key: the soft glow is translucent on every desktop.
public class OrbOverlay : Form
{
    [StructLayout(LayoutKind.Sequential)] struct NativePoint { public int X, Y; public NativePoint(int x, int y) { X=x; Y=y; } }
    [StructLayout(LayoutKind.Sequential)] struct NativeSize { public int Width, Height; public NativeSize(int w,int h) { Width=w; Height=h; } }
    [StructLayout(LayoutKind.Sequential, Pack=1)] struct Blend { public byte Op, Flags, Alpha, Format; }
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("shcore.dll")] static extern int SetProcessDpiAwareness(int awareness);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor,int kind,out uint x,out uint y);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(NativePoint point,int flags);
    public static void EnableDisplayScaling() { try { SetProcessDpiAwareness(2); } catch(DllNotFoundException) { } catch(EntryPointNotFoundException) { } }
    protected static float ScreenScale(Screen screen) {
        try { uint x,y;var monitor=MonitorFromPoint(new NativePoint(screen.Bounds.Left+1,screen.Bounds.Top+1),2);
            if(GetDpiForMonitor(monitor,0,out x,out y)==0)return x/96f;
        } catch(DllNotFoundException) { } catch(EntryPointNotFoundException) { }
        using(var g=Graphics.FromHwnd(IntPtr.Zero))return g.DpiX/96f;
    }
    [DllImport("user32.dll", SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr window, IntPtr dest, ref NativePoint position, ref NativeSize size, IntPtr source, ref NativePoint origin, int key, ref Blend blend, int flags);
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams { get { var p=base.CreateParams; p.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x8000000; return p; } }
    public OrbOverlay() {
        Icon=ShrutiStyle.AppIcon;Text="Shruti AI Voice Assistant"; FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false; TopMost=true;
        StartPosition=FormStartPosition.Manual; AutoScaleMode=AutoScaleMode.None;
    }
    protected override void WndProc(ref Message message) {
        if (message.Msg==0x21) { message.Result=new IntPtr(3); return; }
        if (message.Msg==0x84) { message.Result=new IntPtr(-1); return; }
        base.WndProc(ref message);
    }
    protected void Present(Bitmap bitmap) {
        IntPtr screen=GetDC(IntPtr.Zero), memory=CreateCompatibleDC(screen), image=IntPtr.Zero, old=IntPtr.Zero;
        try {
            image=bitmap.GetHbitmap(Color.FromArgb(0)); old=SelectObject(memory,image);
            var position=new NativePoint(Left,Top); var size=new NativeSize(bitmap.Width,bitmap.Height); var origin=new NativePoint(0,0);
            var blend=new Blend { Alpha=255, Format=1 };
            if (!UpdateLayeredWindow(Handle,screen,ref position,ref size,memory,ref origin,0,ref blend,2))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        } finally {
            if (old!=IntPtr.Zero) SelectObject(memory,old); if(image!=IntPtr.Zero) DeleteObject(image);
            DeleteDC(memory); ReleaseDC(IntPtr.Zero,screen);
        }
    }
}
