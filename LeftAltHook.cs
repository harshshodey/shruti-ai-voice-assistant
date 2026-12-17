using System;
using System.Runtime.InteropServices;
using System.Diagnostics;

// Observes keys without consuming them. AltGr text-entry chords remain untouched.
public sealed class LeftAltHook : IDisposable
{
    delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);
    readonly HookProc callback;
    IntPtr hook;
    readonly LeftAltGesture gesture = new LeftAltGesture();
    public event Action Activated;
    public event Action<int> PhysicalKeyDown;
    [StructLayout(LayoutKind.Sequential)] struct KeyData { public uint Key, Scan, Flags, Time; public UIntPtr Extra; }
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr handle);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr handle, int code, IntPtr message, IntPtr data);
    [DllImport("kernel32.dll", CharSet = CharSet.Auto)] static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    public LeftAltHook()
    {
        callback = OnKey;
        // Include keys already held when the hook starts, without duplicating generic modifier aliases.
        for(int key=8;key<256;key++) if(key!=0x10 && key!=0x11 && key!=0x12 && (GetAsyncKeyState(key)&0x8000)!=0) gesture.Feed(key,true);
        using (var process = Process.GetCurrentProcess()) using (var module = process.MainModule)
            hook = SetWindowsHookEx(13, callback, GetModuleHandle(module.ModuleName), 0);
        if (hook == IntPtr.Zero) throw new InvalidOperationException("Windows could not enable Left Alt. Restart Shruti and try again.");
    }
    IntPtr OnKey(int code, IntPtr message, IntPtr data)
    {
        if (code >= 0) {
            int kind = message.ToInt32();
            if (kind == 0x100 || kind == 0x104 || kind == 0x101 || kind == 0x105) {
                var key = (KeyData)Marshal.PtrToStructure(data, typeof(KeyData));
                if((key.Flags & 0x10)==0 && (kind==0x100 || kind==0x104)) {
                    var down=PhysicalKeyDown;if(down!=null)down((int)key.Key);
                }
                if ((key.Flags & 0x10)==0 && gesture.Feed((int)key.Key, kind == 0x100 || kind == 0x104)) {
                    var handler = Activated; if (handler != null) handler();
                }
            }
        }
        return CallNextHookEx(hook, code, message, data);
    }
    public void Dispose() { if (hook != IntPtr.Zero) { UnhookWindowsHookEx(hook); hook = IntPtr.Zero; } }
}
public sealed class LeftAltGesture
{
    bool held, chord;
    readonly System.Collections.Generic.HashSet<int> other = new System.Collections.Generic.HashSet<int>();
    public bool Feed(int key, bool down)
    {
        if (key == 0xA4) {
            if (down) { if (!held) { held = true; chord = other.Count > 0; } return false; }
            bool activate = held && !chord; held = false; chord = false; return activate;
        }
        // Every other key, including Control and Right Alt/AltGr, makes this a chord.

        if (down) { other.Add(key); if (held) chord = true; } else other.Remove(key);
        return false;
    }
}

