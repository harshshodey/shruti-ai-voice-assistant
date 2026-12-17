using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;

internal static class WindowsControls {
    static readonly Dictionary<string,string> destinations=new Dictionary<string,string>{
        {"settings","ms-settings:"},{"sound settings","ms-settings:sound"},{"display settings","ms-settings:display"},
        {"wifi settings","ms-settings:network-wifi"},{"bluetooth settings","ms-settings:bluetooth"},
        {"file explorer",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe")},
        {"task manager",Path.Combine(Environment.SystemDirectory,"Taskmgr.exe")},
        {"chrome",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Google\Chrome\Application\chrome.exe")},
        {"edge",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),@"Microsoft\Edge\Application\msedge.exe")}
    };
    const string level=@"(?:(?:my|the) )?(?:(?:system|screen|laptop|display|speaker|computer) )?(?<device>volume|brightness)";
    static Command Help(string s){return new Command("context_help",s);}
    static Command Level(Match m,string action) {
        string device=m.Groups["device"].Value;
        int value=10;
        if(m.Groups["number"].Success && !QuantityFacts.TryPercentage(m.Groups["number"].Value,out value))
            return Help("Please give a whole percentage from zero to one hundred. Nothing changed.");
        return new Command("windows_"+device,action+":"+value);
    }
    internal static Command Parse(string input) {
        string t=Regex.Replace(input.ToLowerInvariant().TrimEnd('.','?','!'),@"[, ]+please$","");
        t=Regex.Replace(t,@"\bwi[ ‐‑-]?fi\b","wifi");
        var app=Regex.Match(t,@"^(?:open|launch|start|bring up) (?:the )?(?:windows |google |microsoft )?(.+)$");
        if(app.Success) {
            string name=app.Groups[1].Value;
            if(name=="calculator" || name=="notepad")return new Command("app",name=="calculator"?"calc.exe":"notepad.exe");
            if(destinations.ContainsKey(name))return new Command("windows_open",name);
        }
        var radio=Regex.Match(t,@"^(?:(?:is|check|what's|what is) (?:my |the )?(wifi|bluetooth)(?: status| on| off| enabled)?|(wifi|bluetooth) status)$");
        if(radio.Success)return new Command("windows_status",t.Contains("bluetooth")?"Bluetooth":"WiFi");
        radio=Regex.Match(t,@"^(?:(?:turn|switch) (on|off) (?:my |the )?(?:wifi|bluetooth)|(?:turn|switch) (?:my |the )?(?:wifi|bluetooth) (on|off)|(enable|disable) (?:my |the )?(?:wifi|bluetooth))$");
        if(radio.Success)return new Command(t.Contains("off") || t.StartsWith("disable")?"windows_confirm":"windows_on",t.Contains("bluetooth")?"Bluetooth":"WiFi");
        var mute=Regex.Match(t,@"^(mute|unmute)(?: (?:the |my )?(?:sound|speakers|volume|laptop|computer|audio))?$");
        if(mute.Success)return new Command("windows_volume",mute.Groups[1].Value+":0");
        var m=Regex.Match(t,@"^(?:(?:what is|what's|check|tell me|show me) )?"+level+@"(?: level| status)?$");
        if(m.Success)return Level(m,"read");
        const string percent=@"(?<number>.+?)(?:\s*%| per ?cent)?";
        m=Regex.Match(t,@"^turn (?:(?:up|down) "+level+"|"+level+@" (?:up|down)) to "+percent+"$");
        if(m.Success)return Level(m,"set");
        m=Regex.Match(t,@"^(?:set|change|adjust|turn|raise|lower|increase|decrease) "+level+@" to "+percent+"$");
        if(m.Success)return Level(m,"set");
        m=Regex.Match(t,@"^(?:(?<dir>raise|increase|lower|decrease|reduce) "+level+@"|(?:turn )?"+level+@" (?<dir>up|down)|turn (?<dir>up|down) "+level+@")(?: (?:by )?"+percent+")?$");
        if(m.Success)return Level(m,Regex.IsMatch(m.Groups["dir"].Value,"^(raise|increase|up)$")?"up":"down");
        if(t=="make it louder" || t=="make it quieter")return new Command("windows_volume",t.EndsWith("louder")?"up:10":"down:10");
        if(t=="make the screen brighter" || t=="dim the screen")return new Command("windows_brightness",t.StartsWith("dim")?"down:10":"up:10");
        if(Regex.IsMatch(t,@"^(?:set|change|adjust|turn|raise|lower|increase|decrease|reduce) "+level+@"\b"))
            return Help("Try set volume to 30 percent, or increase brightness by ten percent.");
        if(Regex.IsMatch(t,@"^(?:turn|switch|enable|disable)\b.*\b(?:wifi|bluetooth)\b"))
            return Help("Please ask about one connection at a time, for example turn on Bluetooth.");
        return null;
    }
    internal static int Target(int current,string action,int amount) {
        if(amount<0 || amount>100)throw new ArgumentOutOfRangeException();
        switch(action) {
            case "read":return current;
            case "set":return amount;
            case "up":return Math.Min(100,current+amount);
            case "down":return Math.Max(0,current-amount);
            default:throw new ArgumentException();
        }
    }
    static string Volume(string action,int amount,CancellationToken token) {
        using(var devices=new MMDeviceEnumerator())
        using(var device=devices.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia)) {
            var endpoint=device.AudioEndpointVolume;
            int before=(int)Math.Round(endpoint.MasterVolumeLevelScalar*100);
            token.ThrowIfCancellationRequested();
            if(action=="mute" || action=="unmute")endpoint.Mute=action=="mute";
            else if(action!="read")endpoint.MasterVolumeLevelScalar=Target(before,action,amount)/100f;
            bool muted=endpoint.Mute;
            if((action=="mute" && !muted) || (action=="unmute" && muted))return "Windows didn't confirm the mute change.";
            return "Volume is "+(int)Math.Round(endpoint.MasterVolumeLevelScalar*100)+" percent"+(muted?", muted.":".");
        }
    }
    static ManagementObject Monitor(string type) {
        using(var search=new ManagementObjectSearcher(@"root\wmi","SELECT * FROM "+type+" WHERE Active = TRUE"))
        using(var results=search.Get()) {
            if(results.Count!=1)throw new InvalidOperationException();
            foreach(ManagementObject obj in results)return obj;
            throw new InvalidOperationException();
        }
    }
    static int Brightness() {
        using(var screen=Monitor("WmiMonitorBrightness"))return Convert.ToInt32(screen["CurrentBrightness"]);
    }
    static string Display(string action,int amount,CancellationToken token) {
        int current=Brightness();
        if(action!="read") {
            int requested=Target(current,action,amount);
            using(var screen=Monitor("WmiMonitorBrightnessMethods")) {
                token.ThrowIfCancellationRequested();
                if(Convert.ToUInt32(screen.InvokeMethod("WmiSetBrightness",new object[]{(uint)0,(byte)requested}))!=0)
                    return "Windows declined the brightness change.";
            }
            for(int i=0;i<6;i++) {
                if(token.WaitHandle.WaitOne(120))token.ThrowIfCancellationRequested();
                current=Brightness();
                if(current==requested)break;
            }
            if(current!=requested)return "I requested "+requested+" percent. The screen reports "+current+" percent.";
        }
        return "Brightness is "+current+" percent.";
    }
    static Task<object> Invoke(MethodInfo method,object instance,CancellationToken token,params object[] args) {
        return Everyday.AwaitWindows(method.Invoke(instance,args),method.ReturnType.GetGenericArguments()[0],token);
    }
    static async Task<string> Radio(Command c,CancellationToken token) {
        if(c.Value!="WiFi" && c.Value!="Bluetooth")throw new ArgumentException();
        string name=c.Value=="WiFi"?"Wi-Fi":"Bluetooth";
        if(c.Kind=="windows_confirm") {
            c.Saved=new TaskContext.Item("radio_off",c.Value);
            return "This may disconnect your devices. Say confirm "+name+" off within thirty seconds, or cancel.";
        }
        var type=Type.GetType("Windows.Devices.Radios.Radio, Windows.System.Devices, ContentType=WindowsRuntime",true);
        var radios=(System.Collections.IEnumerable)await Invoke(type.GetMethod("GetRadiosAsync"),null,token);
        object chosen=null;
        foreach(object radio in radios) {
            if(type.GetProperty("Kind").GetValue(radio).ToString()!=c.Value)continue;
            if(chosen!=null)return "There are several "+name+" radios. Please use Windows Settings.";
            chosen=radio;
        }
        if(chosen==null)return "Windows didn't report a "+name+" radio.";
        Func<string> state=()=>type.GetProperty("State").GetValue(chosen).ToString();
        string target=c.Kind=="windows_on"?"On":"Off";
        if(c.Kind=="windows_status" || state()==target)return name+" is "+state().ToLowerInvariant()+".";
        if(c.Kind!="windows_on" && c.Kind!="windows_off")throw new ArgumentException();
        token.ThrowIfCancellationRequested();
        var access=await Invoke(type.GetMethod("RequestAccessAsync"),null,token);
        if(access.ToString()!="Allowed")return "Windows didn't allow "+name+" control. Try opening "+name+" settings.";
        token.ThrowIfCancellationRequested();
        var set=type.GetMethod("SetStateAsync");
        var result=await Invoke(set,chosen,token,Enum.Parse(set.GetParameters()[0].ParameterType,target));
        if(result.ToString()!="Allowed")return "Windows declined the "+name+" change.";
        for(int i=0;i<15 && state()!=target;i++)await Task.Delay(150,token);
        return state()==target?name+" is "+target.ToLowerInvariant()+".":"I couldn't verify the "+name+" change.";
    }
    internal static async Task<string> Run(Command c,CancellationToken token) {
        token.ThrowIfCancellationRequested();
        try {
            if(c.Kind=="windows_open") {
                string file;
                if(!destinations.TryGetValue(c.Value,out file))return "That app is not supported.";
                if(!file.StartsWith("ms-settings:") && !File.Exists(file))return "I couldn't find "+c.Value+" in its usual location.";
                using(var launched=Process.Start(new ProcessStartInfo(file){UseShellExecute=true})){}
                return "I asked Windows to open "+c.Value+".";
            }
            if(c.Kind=="windows_volume" || c.Kind=="windows_brightness") {
                var parts=c.Value.Split(':');int amount;
                if(parts.Length!=2 || !int.TryParse(parts[1],out amount) || amount<0 || amount>100)throw new ArgumentException();
                return await Task.Run(()=>c.Kind=="windows_volume"?Volume(parts[0],amount,token):Display(parts[0],amount,token),token);
            }
            using(var limit=CancellationTokenSource.CreateLinkedTokenSource(token)) {
                limit.CancelAfter(10000);return await Radio(c,limit.Token);
            }
        } catch(Exception ex) {
            token.ThrowIfCancellationRequested();
            SessionLog.Write("windows_control_error="+ex.GetBaseException().GetType().Name);
            if(c.Kind=="windows_brightness")return "I couldn't verify brightness for this screen. Try display settings.";
            return "I couldn't verify that Windows action. Please check Windows Settings.";
        }
    }
}
