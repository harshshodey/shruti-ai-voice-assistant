using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Text;
using System.Threading;

// Optional local final transcription. PCM is piped over stdin; no recording is saved.
internal static class FinalSpeech
{
    static bool UseGpu {get {return Path.GetFileName(Model)=="ggml-large-v3-turbo-q5_0.bin";}}
    static string Executable {get {return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"runtime",UseGpu?"whisper-cuda":"whisper","Release","whisper-cli.exe");}}
    internal static string DiagnosticModel;
    static string Model {get {
        string name=DiagnosticModel;
        string settings=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"speech-settings.json");
        if(name==null && File.Exists(settings)) {
            var values=new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(File.ReadAllText(settings));
            if(values!=null)values.TryGetValue("Model",out name);
        }
        if(string.IsNullOrWhiteSpace(name))name="ggml-base.en.bin";
        if(name!="ggml-base.en.bin" && name!="ggml-small.en.bin" && name!="ggml-large-v3-turbo-q5_0.bin")throw new InvalidOperationException("Choose an installed supported Whisper model in speech-settings.json.");
        return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"models",name);
    }}
    internal static bool Available {get {return File.Exists(Executable) && File.Exists(Model);}}
    internal static bool Unclear(string text) {
        if(string.IsNullOrWhiteSpace(text) || !Regex.IsMatch(text,@"[\p{L}\d]") ||
           Regex.IsMatch(text,@"^(?:Indian English[., ]+)?Contact names:",RegexOptions.IgnoreCase))return true;
        if(Regex.IsMatch(text,@"(?i)[\[(](?:music|inaudible|noise|silence|unintelligible|background noise|blank_audio|applause)[\])]"))return true;
        // Catch a decoder stuck repeating a phrase. Do not reject "stop stop stop".
        string words=Regex.Replace(text.ToLowerInvariant(),@"[^\p{L}\d]+"," ").Trim();
        return words.Length<=2048 && Regex.IsMatch(words,@"(?:^| )((?:[\p{L}\d]+ ){1,9}[\p{L}\d]+)(?: \1){2}(?: |$)");
    }
    internal static void CheckCancellation(CancellationToken caller,bool timedOut) {
        caller.ThrowIfCancellationRequested();
        if(timedOut)throw new TimeoutException("Speech recognition took too long. Please repeat a shorter request.");
    }
    internal static string Transcribe(byte[] pcm,CancellationToken token) {
        for(int attempt=0;attempt<2;attempt++) {
            try {
                string text=TranscribeOnce(pcm,token);
                // Whisper sometimes wraps the entire utterance in quotation marks.
                // Preserve quotes inside a dictated message.
                if(text.Length>=3 && ((text[0]=='"' && text[text.Length-1]=='"') ||
                    (text[0]=='\u201c' && text[text.Length-1]=='\u201d')))
                    return text.Substring(1,text.Length-2).Trim();
                return text;
            }
            catch(IOException) {
                token.ThrowIfCancellationRequested();
                SessionLog.Write("final_stt_pipe_retry attempt="+(attempt+1));
                if(attempt==1)throw new InvalidOperationException("The local speech recognizer stopped while receiving your voice. Please repeat the request.");
            }
        }
        throw new InvalidOperationException("Local speech recognition could not finish.");
    }
    internal static string WakeText(byte[] pcm,CancellationToken token) {
        return TranscribeOnce(pcm,token,true);
    }
    static string TranscribeOnce(byte[] pcm,CancellationToken token,bool wake=false) {
        string model=wake?Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"models","ggml-base.en.bin"):Model;
        string exe=wake?Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"runtime","whisper","Release","whisper-cli.exe"):Executable;
        bool gpu=!wake && UseGpu;
        if(pcm==null || pcm.Length==0 || pcm.Length%2!=0)throw new InvalidDataException("Speech audio is incomplete.");
        var vocabulary=new List<string>{"Shruti","WhatsApp"};
        // Pronunciation hints are separate from contact aliases: a hint never
        // grants permission to map a spoken name to a different saved contact.
        string hints=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Shruti","speech-vocabulary.json");
        if(!wake && File.Exists(hints)) {
            var names=new JavaScriptSerializer().Deserialize<string[]>(File.ReadAllText(hints));
            if(names!=null)vocabulary.AddRange(names.Where(n=>n!=null && n.Length<=80 && Regex.IsMatch(n,@"^[\p{L} .'-]+$")).Take(40));
        }
        string aliases=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Shruti","whatsapp-contacts.json");
        if(!wake && File.Exists(aliases)) {
            var contacts=new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(File.ReadAllText(aliases));
            if(contacts!=null)vocabulary.AddRange(contacts.Values.Concat(contacts.Keys).Where(n=>!string.IsNullOrWhiteSpace(n) && n.Length<=80 && Regex.IsMatch(n,@"^[\p{L} .'-]+$")).Distinct(StringComparer.OrdinalIgnoreCase).Take(20));
        }
        // Give the decoder spellings, never example actions that could be echoed as commands.
        var english=System.Globalization.CultureInfo.GetCultureInfo("en-US").TextInfo;
        string prompt="Indian English. Contact names: "+string.Join(", ",vocabulary.Distinct(StringComparer.OrdinalIgnoreCase).Select(n=>english.ToTitleCase(n)))+".";
        var start=new ProcessStartInfo(exe,(wake?"--prompt Shruti ":"--prompt \""+prompt+"\" ")+"-m \""+model+"\" -f - -otxt -of - -l en -nt -np "+(gpu?"-fa ":"-ng ")+"-t 4") {
            WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
        };
        foreach(string key in new[]{"INWORLD_API_KEY","GEMINI_API_KEY","OPENROUTER_API_KEY","SHRUTI_SESSION_TOKEN"})start.EnvironmentVariables.Remove(key);
        using(var process=new Process {StartInfo=start})using(var stop=CancellationTokenSource.CreateLinkedTokenSource(token)) {
            stop.CancelAfter(TimeSpan.FromSeconds(wake?5:60));token.ThrowIfCancellationRequested();
            process.Start();var output=process.StandardOutput.ReadToEndAsync();var error=process.StandardError.ReadToEndAsync();
            using(stop.Token.Register(delegate {try {if(!process.HasExited)process.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}})) {
                bool completeInput=false;
                try {
                    using(var writer=new BinaryWriter(process.StandardInput.BaseStream)) {
                        writer.Write(Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+pcm.Length);
                        writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);
                        writer.Write((short)1);writer.Write((short)1);writer.Write(16000);writer.Write(32000);
                        writer.Write((short)2);writer.Write((short)16);
                        writer.Write(Encoding.ASCII.GetBytes("data"));writer.Write(pcm.Length);writer.Write(pcm);completeInput=true;
                    }
                    process.WaitForExit();
                } catch(IOException) {
                    process.WaitForExit();CheckCancellation(token,stop.IsCancellationRequested);
                    string partial=output.GetAwaiter().GetResult().Trim();
                    string detail=error.GetAwaiter().GetResult();
                    string category=detail.IndexOf("model",StringComparison.OrdinalIgnoreCase)>=0?"model":detail.IndexOf("audio",StringComparison.OrdinalIgnoreCase)>=0?"audio_input":"process_exit";
                    SessionLog.Write("final_stt_pipe_error exit="+process.ExitCode+" complete_input="+completeInput+" category="+category);
                    if(completeInput && process.ExitCode==0 && partial.Length>0)return partial;
                    throw;
                }
                CheckCancellation(token,stop.IsCancellationRequested);
                string text=output.GetAwaiter().GetResult().Trim();error.GetAwaiter().GetResult();
                SessionLog.Write("final_stt_engine model="+Path.GetFileName(model)+" gpu_requested="+gpu+" exit="+process.ExitCode);
                if(process.ExitCode!=0 || text.Length==0)throw new InvalidOperationException("Local speech recognition could not finish. Please repeat the request.");
                return text;
            }
        }
    }
}
