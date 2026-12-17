using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

// Vosk decodes English locally. Windows waveIn supplies 16 kHz mono PCM in memory.
public sealed class OfflineSpeech : IDisposable
{
    [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr vosk_model_new(byte[] path);
    [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)] static extern void vosk_model_free(IntPtr model);
    [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr vosk_recognizer_new(IntPtr model, float rate);
    [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)] static extern void vosk_recognizer_free(IntPtr recognizer);
    [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)] static extern int vosk_recognizer_accept_waveform(IntPtr recognizer, byte[] data, int length);
    [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr vosk_recognizer_result(IntPtr recognizer);
    [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr vosk_recognizer_final_result(IntPtr recognizer);
    [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr vosk_recognizer_partial_result(IntPtr recognizer);
    [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)] static extern void vosk_recognizer_reset(IntPtr recognizer);
    [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)] static extern void vosk_recognizer_set_words(IntPtr recognizer,int words);
    [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)] static extern void vosk_set_log_level(int level);
    static readonly object modelSync=new object();
    static IntPtr cachedModel;
    static int modelUsers;
    static bool releaseRequested;
    IntPtr model, recognizer;
    public double LastConfidence {get {return lastConfidence;}}
    public static void PrepareModel() {
        lock(modelSync) {
            if(cachedModel!=IntPtr.Zero)return;
            string directory=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"models");
            string selected=Directory.Exists(Path.Combine(directory,"vosk-model-small-en-us-0.15"))?"vosk-model-small-en-us-0.15":"vosk-model-en-us-0.22-lgraph";
            string configured=Environment.GetEnvironmentVariable("SHRUTI_VOSK_MODEL");
            if(!string.IsNullOrWhiteSpace(configured)) {
                if(configured!="vosk-model-en-us-0.22-lgraph" && configured!="vosk-model-small-en-us-0.15")throw new InvalidOperationException("The configured Vosk model is unsupported.");
                selected=configured;
            }
            string path=Path.Combine(directory,selected);
            if(!Directory.Exists(path))throw new InvalidOperationException("The offline English speech model is missing. Keep the models folder beside Shruti.exe.");
            vosk_set_log_level(-1);cachedModel=vosk_model_new(Encoding.UTF8.GetBytes(path+"\0"));
            if(cachedModel==IntPtr.Zero)throw new InvalidOperationException("The offline speech model could not load.");
            releaseRequested=false;SessionLog.Write("vosk_model="+selected+" cached=true sample_rate=16000");
        }
    }
    public static void ReleaseModelCache() {
        lock(modelSync) {releaseRequested=true;if(modelUsers==0 && cachedModel!=IntPtr.Zero){vosk_model_free(cachedModel);cachedModel=IntPtr.Zero;}}
    }
    public OfflineSpeech()
    {
        try {
            lock(modelSync){PrepareModel();model=cachedModel;modelUsers++;}
            recognizer = vosk_recognizer_new(model, 16000);
            if (recognizer == IntPtr.Zero) throw new InvalidOperationException("The speech recognizer could not start.");
            vosk_recognizer_set_words(recognizer,1);
        } catch { Dispose(); throw; }
    }
    static string TextResult(IntPtr pointer, string field = "text")
    {
        int length = 0; while (Marshal.ReadByte(pointer, length) != 0) length++;
        var bytes = new byte[length]; Marshal.Copy(pointer, bytes, 0, length);
        var data = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(bytes));
        return data.ContainsKey(field) ? Convert.ToString(data[field]).Trim() : "";
    }
    public string Accept(byte[] bytes)
    {
        if(bytes.Length%2!=0)throw new InvalidDataException("Microphone PCM contains an incomplete 16-bit sample.");
        int state = vosk_recognizer_accept_waveform(recognizer, bytes, bytes.Length);
        if (state < 0) throw new InvalidOperationException("Offline speech decoding failed.");
        if(state!=1)return "";
        string text=AcceptedResult(vosk_recognizer_result(recognizer));SessionLog.Write("vosk=result characters="+text.Length);return text;
    }
    string AcceptedResult(IntPtr pointer) {
        int length=0;while(Marshal.ReadByte(pointer,length)!=0)length++;
        var bytes=new byte[length];Marshal.Copy(pointer,bytes,0,length);
        return AcceptedTranscript(Encoding.UTF8.GetString(bytes),out lastConfidence);
    }
    double lastConfidence;
    internal static string AcceptedTranscript(string json,out double confidence) {
        confidence=0;var data=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);
        object value,items;if(!data.TryGetValue("text",out value) || !(value is string) || !data.TryGetValue("result",out items))return "";
        var words=items as System.Collections.IList;if(words==null || words.Count==0)return "";
        double sum=0;int reliable=0;
        foreach(var item in words) {
            var word=item as Dictionary<string,object>;object raw;if(word==null || !word.TryGetValue("conf",out raw))return "";
            double c=Convert.ToDouble(raw,System.Globalization.CultureInfo.InvariantCulture);if(double.IsNaN(c) || c<0 || c>1)return "";
            sum+=c;if(c>=0.6)reliable++;
        }
        confidence=sum/words.Count;
        return confidence>=0.65 && reliable*2>=words.Count?((string)value).Trim():"";
    }
    public string Finish() { string text=AcceptedResult(vosk_recognizer_final_result(recognizer));SessionLog.Write("vosk=final_result characters="+text.Length);return text; }
    public string Partial() { return TextResult(vosk_recognizer_partial_result(recognizer), "partial"); }
    public void Reset() { vosk_recognizer_reset(recognizer);lastConfidence=0; }
    public void Dispose()
    {
        if (recognizer != IntPtr.Zero) { vosk_recognizer_free(recognizer); recognizer = IntPtr.Zero; }
        lock(modelSync)if(model!=IntPtr.Zero){model=IntPtr.Zero;modelUsers--;if(releaseRequested && modelUsers==0 && cachedModel!=IntPtr.Zero){vosk_model_free(cachedModel);cachedModel=IntPtr.Zero;}}
    }
    public static string DecodeWave(string file)
    {
        using (var decoder = new OfflineSpeech())
        using (var reader = new BinaryReader(File.OpenRead(file))) {
            if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "RIFF") throw new InvalidDataException("Expected a WAV file.");
            reader.ReadUInt32();
            if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "WAVE") throw new InvalidDataException("Expected WAVE audio.");
            bool validFormat = false;
            var result = new StringBuilder();
            while (reader.BaseStream.Position + 8 <= reader.BaseStream.Length) {
                string chunk = Encoding.ASCII.GetString(reader.ReadBytes(4)); uint size = reader.ReadUInt32();
                long next = reader.BaseStream.Position + size + (size % 2);
                if (next > reader.BaseStream.Length) throw new InvalidDataException("Truncated WAV file.");
                if (chunk == "fmt ") {
                    if (size < 16) throw new InvalidDataException("Invalid WAV format.");
                    int type = reader.ReadUInt16(), channels = reader.ReadUInt16(), rate = reader.ReadInt32();
                    reader.ReadUInt32(); reader.ReadUInt16(); int bits = reader.ReadUInt16();
                    validFormat = type == 1 && channels == 1 && rate == 16000 && bits == 16;
                } else if (chunk == "data") {
                    if (!validFormat) throw new InvalidDataException("Audio must be 16 kHz, mono, 16-bit PCM.");
                    uint remaining = size;
                    while (remaining > 0) {
                        byte[] bytes = reader.ReadBytes((int)Math.Min(remaining, 3200u));
                        string text = decoder.Accept(bytes); if (text.Length > 0) result.Append(text).Append(' ');
                        remaining -= (uint)bytes.Length;
                    }
                }
                reader.BaseStream.Position = next;
            }
            result.Append(decoder.Finish()); return result.ToString().Trim();
        }
    }
}

public sealed class Microphone : IDisposable
{
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct InputCaps {
        public ushort Manufacturer,Product;public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string Name;
        public uint Formats;public ushort Channels,Reserved;
    }
    [StructLayout(LayoutKind.Sequential, Pack = 2)] struct WaveFormat {
        public ushort Format, Channels; public uint Rate, BytesPerSecond; public ushort Alignment, Bits, Extra;
    }
    [StructLayout(LayoutKind.Sequential)] struct WaveHeader {
        public IntPtr Data; public uint Length, Recorded; public UIntPtr User;
        public uint Flags, Loops; public IntPtr Next; public UIntPtr Reserved;
    }
    [DllImport("winmm.dll")] static extern uint waveInOpen(out IntPtr handle, uint device, ref WaveFormat format, IntPtr callback, IntPtr instance, uint flags);
    [DllImport("winmm.dll")] static extern uint waveInPrepareHeader(IntPtr handle, IntPtr header, uint size);
    [DllImport("winmm.dll")] static extern uint waveInUnprepareHeader(IntPtr handle, IntPtr header, uint size);
    [DllImport("winmm.dll")] static extern uint waveInAddBuffer(IntPtr handle, IntPtr header, uint size);
    [DllImport("winmm.dll")] static extern uint waveInStart(IntPtr handle);
    [DllImport("winmm.dll")] static extern uint waveInReset(IntPtr handle);
    [DllImport("winmm.dll")] static extern uint waveInClose(IntPtr handle);
    [DllImport("winmm.dll")] static extern uint waveInGetID(IntPtr handle,out uint device);
    [DllImport("winmm.dll",CharSet=CharSet.Unicode)] static extern uint waveInGetDevCapsW(UIntPtr device,out InputCaps caps,uint size);
    [DllImport("winmm.dll")] static extern uint waveInGetNumDevs();
    [DllImport("winmm.dll")] static extern uint waveInMessage(IntPtr device,uint message,ref uint parameter1,ref uint parameter2);
    public static string DescribeDevices() {
        var names=new List<string>();for(uint i=0;i<waveInGetNumDevs();i++){InputCaps caps;if(waveInGetDevCapsW(new UIntPtr(i),out caps,(uint)Marshal.SizeOf(typeof(InputCaps)))==0)names.Add(i+": "+caps.Name);}return string.Join("; ",names);
    }
    public uint DeviceId {get;private set;}
    public string DeviceName {get;private set;}
    public long ProcessedBytes {get;private set;}
    readonly System.Diagnostics.Stopwatch stats=System.Diagnostics.Stopwatch.StartNew();
    double nextStats=2;
    double periodEnergy;long periodSamples;int periodClipped,periodPeak;
    IntPtr handle;
    readonly List<IntPtr> headers = new List<IntPtr>();
    readonly uint headerSize = (uint)Marshal.SizeOf(typeof(WaveHeader));
    int next;
    static void Check(uint code)
    {
        if (code != 0) throw new InvalidOperationException("Windows could not use the microphone (code " + code + "). Check your default input device and Settings > Privacy & security > Microphone > desktop app access.");
    }
    public Microphone()
    {
        try {
            uint selected=0xFFFFFFFF;
            string settings=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"conversation-settings.json");
            if(File.Exists(settings)) {
                var values=new JavaScriptSerializer().Deserialize<Dictionary<string,double>>(File.ReadAllText(settings));
                double id;if(values.TryGetValue("MicrophoneDeviceId",out id)) {
                    if(double.IsNaN(id) || id < -1 || id!=Math.Truncate(id) || id>=waveInGetNumDevs())throw new InvalidOperationException("MicrophoneDeviceId must be -1 (Windows default) or an available microphone device number.");
                    if(id>=0)selected=(uint)id;
                }
            }
            bool windowsDefault=selected==0xFFFFFFFF;
            if(windowsDefault) {
                uint preferred=0xFFFFFFFF,flags=0;
                // Query the mapper before opening: waveInGetID on a mapper handle can return -1.
                if(waveInMessage(new IntPtr(-1),0x2015,ref preferred,ref flags)==0 && preferred<waveInGetNumDevs())selected=preferred;
                else SessionLog.Write("microphone_mapper_resolution=unavailable");
            }
            var format = new WaveFormat { Format = 1, Channels = 1, Rate = 16000, BytesPerSecond = 32000, Alignment = 2, Bits = 16 };
            Check(waveInOpen(out handle, selected, ref format, IntPtr.Zero, IntPtr.Zero, 0));
            uint actual;Check(waveInGetID(handle,out actual));DeviceId=actual;
            InputCaps caps;DeviceName=waveInGetDevCapsW(new UIntPtr(actual),out caps,(uint)Marshal.SizeOf(typeof(InputCaps)))==0?caps.Name:"Unknown Windows input";
            SessionLog.Write("microphone_format=PCM sample_rate=16000 channels=1 bits=16 buffer_ms=100 device_id="+actual+" windows_default="+windowsDefault);
            for (int i = 0; i < 16; i++) {
                var header = new WaveHeader { Data = Marshal.AllocHGlobal(3200), Length = 3200 };
                IntPtr pointer = Marshal.AllocHGlobal((int)headerSize);
                Marshal.StructureToPtr(header, pointer, false); headers.Add(pointer);
                Check(waveInPrepareHeader(handle, pointer, headerSize)); Check(waveInAddBuffer(handle, pointer, headerSize));
            }
            Check(waveInStart(handle));
        } catch { Dispose(); throw; }
    }
    public byte[] Read(CancellationToken token)
    {
        var waiting=System.Diagnostics.Stopwatch.StartNew();
        while (true) {
            token.ThrowIfCancellationRequested();
            byte[] bytes=TryReadReady();if(bytes!=null)return bytes;
            if(waiting.Elapsed.TotalSeconds>5)throw new InvalidOperationException("The microphone stopped delivering audio. Check its connection and Windows microphone access, then retry with Left Alt or turn wake listening off and on.");
            Thread.Sleep(10);
        }
    }
    public byte[] TryReadReady() {
        IntPtr pointer=headers[next];var header=(WaveHeader)Marshal.PtrToStructure(pointer,typeof(WaveHeader));
        if((header.Flags&1)==0)return null;
        int ready=0;foreach(var entry in headers)if((((WaveHeader)Marshal.PtrToStructure(entry,typeof(WaveHeader))).Flags&1)!=0)ready++;
        if(ready==headers.Count)SessionLog.Write("microphone_queue_saturated=true possible_driver_gap=true");
        if(header.Recorded>header.Length || header.Recorded%2!=0)throw new InvalidDataException("Windows returned invalid microphone PCM.");
        byte[] bytes=new byte[header.Recorded];Marshal.Copy(header.Data,bytes,0,bytes.Length);
        Check(waveInAddBuffer(handle,pointer,headerSize));next=(next+1)%headers.Count;ProcessedBytes+=bytes.Length;
        for(int i=0;i+1<bytes.Length;i+=2){int sample=BitConverter.ToInt16(bytes,i);double value=sample/32768.0;periodEnergy+=value*value;periodSamples++;if(Math.Abs(sample)>=32700)periodClipped++;}
        periodPeak=Math.Max(periodPeak,Level(bytes));
        if(stats.Elapsed.TotalSeconds>=nextStats) {
            nextStats=stats.Elapsed.TotalSeconds+2;
            SessionLog.Write("microphone_level rms="+Math.Sqrt(periodEnergy/Math.Max(1,periodSamples)).ToString("F4",System.Globalization.CultureInfo.InvariantCulture)+" peak_percent="+periodPeak+" clipped_samples="+periodClipped+" processed_bytes="+ProcessedBytes+" ready_buffers="+ready);
            periodEnergy=0;periodSamples=0;periodClipped=periodPeak=0;
        }
        return bytes;
    }
    public static int Level(byte[] bytes)
    {
        int peak = 0;
        for (int i = 0; i + 1 < bytes.Length; i += 2) peak = Math.Max(peak, Math.Abs((int)BitConverter.ToInt16(bytes, i)));
        return Math.Min(100, peak * 100 / 32768);
    }
    public void Dispose()
    {
        if (handle == IntPtr.Zero) return;
        waveInReset(handle);
        foreach (IntPtr pointer in headers) {
            var header = (WaveHeader)Marshal.PtrToStructure(pointer, typeof(WaveHeader));
            uint code = waveInUnprepareHeader(handle, pointer, headerSize);
            // Never free memory that the Windows driver still owns.
            if (code == 0 || (header.Flags & 2) == 0) { Marshal.FreeHGlobal(header.Data); Marshal.FreeHGlobal(pointer); }
        }
        headers.Clear(); waveInClose(handle); handle = IntPtr.Zero;
    }
}

public sealed class WakeGate
{
    public DateTime ArmedUntil = DateTime.MinValue;
    public bool Armed(DateTime now) { return now < ArmedUntil; }
    public void Reset() { ArmedUntil = DateTime.MinValue; }
    public string Consume(string text, DateTime now, out bool woke)
    {
        woke = false;
        string clean = System.Text.RegularExpressions.Regex.Replace(text.ToLowerInvariant(), "[^a-z0-9 ]", " ");
        clean = System.Text.RegularExpressions.Regex.Replace(clean, " +", " ").Trim();
        if (Armed(now)) { Reset(); return clean; }
        foreach (string phrase in new [] { "hey shruti", "hey assistant" }) {
            if (clean == phrase || clean.StartsWith(phrase + " ")) {
                woke = true; string command = clean.Substring(phrase.Length).Trim();
                if (command.Length == 0) ArmedUntil = now.AddSeconds(12);
                return command;
            }
        }
        return null;
    }
}
