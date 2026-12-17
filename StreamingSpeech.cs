using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using NAudio.Wave;

// Desktop client: only a local backend URL, never provider credentials.
public sealed class StreamingSpeech : IDisposable
{
    readonly HttpClient client;
    readonly SemaphoreSlim serial = new SemaphoreSlim(1, 1);
    readonly object sync = new object();
    CancellationTokenSource active;
    WaveOutEvent output;
    PlaybackMeter meter;
    bool disposed;
    PlaybackMeter recentMeter;
    long recentPosition;
    readonly System.Diagnostics.Stopwatch echoClock=System.Diagnostics.Stopwatch.StartNew();
    double echoUntil;
    internal string DiagnosticSubmittedText {get;private set;}
    internal Action<byte[],WaveFormat> DiagnosticRenderedPcm;
    internal int DiagnosticEchoFrames;
    internal long DiagnosticDecodedBytes {get;private set;}
    internal long DiagnosticDeliveredBytes {get;private set;}
    internal double DiagnosticAudioSeconds {get;private set;}
    public StreamingSpeech() : this(new Uri("http://127.0.0.1:17861/")) { }
    public StreamingSpeech(Uri endpoint)
    {
        if (!endpoint.IsLoopback || endpoint.Scheme != "http") throw new ArgumentException("The desktop TTS component requires its loopback companion server.");
        client = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = endpoint, Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.Add("X-Shruti-Client", "winforms-v1");
        CompanionSession.Authenticate(client);
    }
    public bool IsPlaying {
        get { lock (sync) { try { return output != null && output.PlaybackState == PlaybackState.Playing && output.GetPosition() > 0; } catch { return false; } } }
    }
    public float Amplitude {
        get { lock (sync) { try { return output != null && meter != null ? meter.At(output.GetPosition()) : 0; } catch { return 0; } } }
    }
    public bool IsPlaybackEcho(byte[] microphone) {
        PlaybackMeter reference;long position;
        lock(sync) {
            reference=meter??(echoClock.Elapsed.TotalSeconds<echoUntil?recentMeter:null);position=recentPosition;
            if(output!=null)try{position=output.GetPosition();}catch{return false;}
        }
        bool echo=reference!=null && reference.Echo.Correlation(microphone,position)>=0.85;
        if(echo)Interlocked.Increment(ref DiagnosticEchoFrames);return echo;
    }
    public void Cancel(string reason="explicit_cancel")
    {
        SessionLog.Write("speech_cancel_reason="+reason);
        lock (sync) { if (active != null) active.Cancel(); if (output != null) output.Stop(); }
    }
    public async Task SpeakAsync(string text, CancellationToken token, bool localOnly=false)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        if (text.Length > 4000) throw new InvalidOperationException("This reply is too long for one streaming speech request.");
        SessionLog.Write("tts=text_submitted characters="+text.Length+" complete_response=true");
        DiagnosticSubmittedText=localOnly?null:text;
        CancellationTokenSource local;
        lock (sync) {
            if (disposed) throw new ObjectDisposedException("StreamingSpeech");
            token.ThrowIfCancellationRequested();
            if (active != null) active.Cancel();
            active = local = CancellationTokenSource.CreateLinkedTokenSource(token);
        }
        // Allow generation plus the whole reply at a slow speaking pace, not a fixed playback cutoff.
        local.CancelAfter(TimeSpan.FromSeconds(90+text.Length/8.0));
        bool acquired = false;
        try {
            await serial.WaitAsync(local.Token).ConfigureAwait(false); acquired = true;
            await Task.Run(() => Play(text, local.Token, localOnly), local.Token).ConfigureAwait(false);
        } catch(Exception ex) {
            SessionLog.Write("speech_exit="+ex.GetType().Name+" caller_cancelled="+token.IsCancellationRequested+" local_cancelled="+local.IsCancellationRequested);
            throw;
        } finally {
            if (acquired) serial.Release();
            lock (sync) { if (active == local) active = null; local.Dispose(); }
        }
    }
    async Task Play(string text, CancellationToken token, bool localOnly)
    {
        var json = new JavaScriptSerializer();
        using (var request = new HttpRequestMessage(HttpMethod.Post, localOnly?"tts-local":"tts")) {
            request.Content = new StringContent(json.Serialize(new { text = text }), Encoding.UTF8, "application/json");
            HttpResponseMessage response;
            try { response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false); }
            catch (HttpRequestException) { SessionLog.Write("tts_error=backend_unreachable");throw new InvalidOperationException("Speech server is unavailable. Start Shruti using Start-Shruti.cmd, or start its local TTS server."); }
            using (response)
            using (token.Register(delegate { response.Dispose(); })) {
                SessionLog.Write("tts_backend_http="+(int)response.StatusCode);
                System.Collections.Generic.IEnumerable<string> requestIds;
                if(response.Headers.TryGetValues("X-Shruti-Request-Id",out requestIds))foreach(var id in requestIds){Guid parsed;if(Guid.TryParse(id,out parsed))SessionLog.Write("tts_request_id="+parsed.ToString("N"));}
                System.Collections.Generic.IEnumerable<string> statuses;
                int upstreamStatus=0;
                if(response.Headers.TryGetValues("X-Shruti-Upstream-Status",out statuses))
                    foreach(var value in statuses)if(int.TryParse(value,out upstreamStatus) && upstreamStatus>=100 && upstreamStatus<=599)SessionLog.Write("tts_inworld_http="+upstreamStatus);
                if (!response.IsSuccessStatusCode) {
                    // Backend returns only sanitized codes. Never display arbitrary server bodies.
                    int status = (int)response.StatusCode;
                    string code = "";
                    try {
                        var details = json.DeserializeObject(await response.Content.ReadAsStringAsync().ConfigureAwait(false)) as Dictionary<string, object>;
                        if (details != null && details.ContainsKey("error")) code = details["error"] as string;
                    } catch { }
                    // Log only known codes, never arbitrary response content.
                    string safeCode=code=="TTS_NOT_CONFIGURED" || code=="PROVIDER_AUTH_FAILED" || code=="TTS_NETWORK_FAILED" || code=="TTS_CANCELLED_OR_TIMED_OUT" || code=="PROVIDER_REQUEST_REJECTED" || code=="PROVIDER_RESOURCE_NOT_FOUND" || code=="PROVIDER_FAILED" || code=="PROVIDER_RATE_LIMIT" ? code : "TTS_FAILED";
                    SessionLog.Write("tts_error="+safeCode);
                    if (code == "SESSION_AUTH_REQUIRED") throw new InvalidOperationException("Shruti's local session is missing or expired. Exit Shruti and reopen Start-Shruti.vbs. Do not change the Inworld key.");
                    if (code == "PROVIDER_AUTH_FAILED") throw new InvalidOperationException("Inworld rejected the server key. Check the saved Windows INWORLD_API_KEY and restart Start-Shruti.cmd.");
                    if (code == "TTS_NETWORK_FAILED") throw new InvalidOperationException("The speech server could not reach Inworld. Check your internet connection and try again.");
                    if (code == "TTS_CANCELLED_OR_TIMED_OUT") throw new InvalidOperationException("Inworld took too long to reply. Please try again.");
                    if (code == "PROVIDER_REQUEST_REJECTED" || code == "PROVIDER_RESOURCE_NOT_FOUND") throw new InvalidOperationException("Inworld rejected the voice/model request (HTTP "+upstreamStatus+"). Verify the exact Chloe voice ID and TTS-2 access in your Inworld account. No alternative voice is used.");
                    if (code == "PROVIDER_FAILED" && upstreamStatus==402) throw new InvalidOperationException("Inworld refused voice generation with HTTP 402 (payment required). Check your Inworld account's available credits and billing status. Shruti has not changed billing or switched voices.");
                    if (code == "PROVIDER_FAILED") throw new InvalidOperationException("Inworld returned a service error (HTTP "+upstreamStatus+"). The local key is configured, but speech generation failed. Please try again later.");
                    throw new InvalidOperationException(code == "TTS_NOT_CONFIGURED" ? "Your answer was generated, but Chloe cannot speak because the speech server has no INWORLD_API_KEY. Add it under Windows User environment variables, then Exit Shruti from its tray menu and reopen Start-Shruti.vbs. See AUDIO-DIAGNOSIS.md for steps. No alternative voice is used." :
                        status == 429 ? "Speech is rate limited. Wait a moment and try again." : "Inworld speech failed (HTTP " + status + "). Check the server credential, account access, or connection.");
                }
                if (response.Content.Headers.ContentType == null || response.Content.Headers.ContentType.MediaType != "audio/mpeg")
                    throw new InvalidDataException("The speech server did not return MP3 audio.");
                using (var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                using (var fully = new FullReadStream(stream, token)) {
                    AcmMp3FrameDecompressor decoder = null;
                    BufferedWaveProvider pcm = null; WaveOutEvent device = null; PlaybackMeter provider = null;
                    var ended = new TaskCompletionSource<bool>();
                    long totalPcm = 0; int frames=0;bool started = false;
                    DiagnosticDecodedBytes=DiagnosticDeliveredBytes=0;DiagnosticAudioSeconds=0;
                    try {
                        var decoded = new byte[65536];
                        while (true) {
                            token.ThrowIfCancellationRequested();
                            var frame = Mp3Frame.LoadFromStream(fully);
                            if (frame == null) break;
                            frames++;
                            if (decoder == null) {
                                decoder = new AcmMp3FrameDecompressor(new Mp3WaveFormat(frame.SampleRate,
                                    frame.ChannelMode == ChannelMode.Mono ? 1 : 2, frame.FrameLength, frame.BitRate));
                                if (decoder.OutputFormat.BitsPerSample != 16) throw new InvalidDataException("Unsupported decoded audio format.");
                                pcm = new BufferedWaveProvider(decoder.OutputFormat) { BufferDuration = TimeSpan.FromSeconds(2), ReadFully = false };
                                provider = new PlaybackMeter(pcm,DiagnosticRenderedPcm);
                                device = new WaveOutEvent { DesiredLatency = 100, NumberOfBuffers = 3 };
                                device.PlaybackStopped += delegate(object sender, StoppedEventArgs args) {
                                    SessionLog.Write("playback=stopped cancelled="+token.IsCancellationRequested+" fault="+(args.Exception!=null));
                                    if (args.Exception != null) ended.TrySetException(args.Exception); else ended.TrySetResult(true);
                                };
                                device.Init(provider);
                                lock (sync) { output = device; meter = provider; }
                            }
                            int length = decoder.DecompressFrame(frame, decoded, 0);
                            while (pcm.BufferLength - pcm.BufferedBytes < length) {
                                token.ThrowIfCancellationRequested();
                                if (ended.Task.IsCompleted) throw new IOException("Audio output stopped unexpectedly.");
                                await Task.Delay(10, token).ConfigureAwait(false);
                            }
                            provider.Enqueue(decoded, 0, length); totalPcm += length;
                            if (!started && pcm.BufferedDuration.TotalMilliseconds >= 250) { device.Play(); started = true;SessionLog.Write("playback=start prebuffer_ms=250"); }
                        }
                        if (totalPcm == 0) throw new InvalidDataException("The speech stream contained no playable audio.");
                        if(fully.IncompleteRead)throw new InvalidDataException("Chloe's MP3 stream ended inside an audio frame. The answer did not finish; please try again.");
                        DiagnosticDecodedBytes=totalPcm;DiagnosticAudioSeconds=totalPcm/(double)decoder.OutputFormat.AverageBytesPerSecond;
                        SessionLog.Write("tts=request_completed mp3_frames="+frames+" compressed_bytes="+fully.Position+" decoded_pcm_bytes="+totalPcm+" audio_seconds="+DiagnosticAudioSeconds.ToString("F2",System.Globalization.CultureInfo.InvariantCulture));
                        provider.MarkComplete();
                        if (!started) { device.Play(); started = true; }
                        using (token.Register(delegate { ended.TrySetCanceled(); })) await ended.Task.ConfigureAwait(false);
                        token.ThrowIfCancellationRequested();
                        DiagnosticDeliveredBytes=provider.AudioBytesDelivered;
                        if(DiagnosticDeliveredBytes!=totalPcm)throw new IOException("Speech playback ended before all generated audio was delivered.");
                        SessionLog.Write("playback=drained audio_bytes="+DiagnosticDeliveredBytes+" all_decoded_audio=true underrun_reads="+provider.UnderrunReads);
                    } catch (Exception) {
                        token.ThrowIfCancellationRequested();
                        throw;
                    } finally {
                        lock (sync) { if (output == device) { recentMeter=provider;try{recentPosition=device.GetPosition();}catch{recentPosition=0;}echoUntil=echoClock.Elapsed.TotalSeconds+2;output = null; meter = null; } }
                        if (device != null) { device.Stop(); device.Dispose(); }
                        if (decoder != null) decoder.Dispose();
                    }
                }
            }
        }
    }
    public void Dispose()
    {
        lock (sync) { disposed = true; }
        Cancel(); client.Dispose();
        // The active task owns the decoder/output; it releases them in finally.
    }
}

// Mp3Frame requires full reads and a logical Position, not network read boundaries.
public sealed class FullReadStream : Stream
{
    readonly Stream inner; readonly CancellationToken token; long position;
    public FullReadStream(Stream inner, CancellationToken token) { this.inner = inner; this.token = token; }
    public bool IncompleteRead {get;private set;}
    public override int Read(byte[] buffer, int offset, int count)
    {
        int total = 0;
        while (total < count) {
            token.ThrowIfCancellationRequested();
            int read = inner.ReadAsync(buffer, offset + total, count - total, token).GetAwaiter().GetResult();
            if (read == 0) {if(total>0)IncompleteRead=true;break;} total += read; position += read;
        }
        return total;
    }
    public override bool CanRead { get { return true; } }
    public override bool CanSeek { get { return false; } }
    public override bool CanWrite { get { return false; } }
    public override long Position { get { return position; } set { throw new NotSupportedException(); } }
    public override long Length { get { throw new NotSupportedException(); } }
    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
    public override void SetLength(long value) { throw new NotSupportedException(); }
    public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
}

// Meter the decoded samples consumed by the device, indexed by its playback position.
// This avoids animating the orb according to download speed or text length.
public sealed class PlaybackMeter : IWaveProvider
{
    struct Point { public long Position; public float Level; }
    readonly BufferedWaveProvider source;
    readonly Queue<Point> points = new Queue<Point>();
    readonly object sync = new object();
    long delivered; float last;
    bool complete;
    long audioDelivered;
    int underruns;
    public readonly PlaybackEchoReference Echo;
    readonly Action<byte[],WaveFormat> diagnosticRendered;
    public long AudioBytesDelivered {get {lock(sync)return audioDelivered;}}
    public int UnderrunReads {get {lock(sync)return underruns;}}
    public void Enqueue(byte[] buffer,int offset,int count) {lock(sync){if(complete)throw new InvalidOperationException("Audio arrived after stream completion.");source.AddSamples(buffer,offset,count);}}
    public void MarkComplete() {lock(sync)complete=true;}
    public PlaybackMeter(BufferedWaveProvider source,Action<byte[],WaveFormat> diagnosticRendered=null) { this.source = source;Echo=new PlaybackEchoReference(source.WaveFormat);this.diagnosticRendered=diagnosticRendered; }
    public WaveFormat WaveFormat { get { return source.WaveFormat; } }
    public int Read(byte[] buffer, int offset, int count)
    {
        int window = Math.Max(WaveFormat.BlockAlign, WaveFormat.AverageBytesPerSecond / 50);
        window -= window % WaveFormat.BlockAlign;
        int outputCount;byte[] observed=null;
        lock (sync) {
            // Queue writes, EOF and reads share one lock. Empty reads are silence until true EOF.
            int read=source.Read(buffer,offset,count);audioDelivered+=read;
            outputCount=complete?read:count;
            if(outputCount>read){Array.Clear(buffer,offset+read,outputCount-read);underruns++;}
            Echo.Add(buffer,offset,outputCount);
            if(diagnosticRendered!=null && outputCount>0){observed=new byte[outputCount];Array.Copy(buffer,offset,observed,0,outputCount);}
            for (int index = 0; index < outputCount; index += window) {
                int size = Math.Min(window, outputCount - index); double sum = 0;
                for (int i = 0; i + 1 < size; i += 2) { double sample = BitConverter.ToInt16(buffer, offset + index + i) / 32768.0; sum += sample * sample; }
                float rms = (float)Math.Min(1, Math.Sqrt(sum / Math.Max(1, size / 2)) * 4);
                points.Enqueue(new Point { Position = delivered + index, Level = rms });
            }
            delivered += outputCount;
            while (points.Count > 300) points.Dequeue();
        }
        if(observed!=null)diagnosticRendered(observed,WaveFormat);
        return outputCount;
    }
    public float At(long position)
    {
        lock (sync) {
            while (points.Count > 0 && points.Peek().Position <= position) last = points.Dequeue().Level;
            return last;
        }
    }
}
