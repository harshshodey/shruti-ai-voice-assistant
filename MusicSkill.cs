using System;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Runtime.InteropServices;

internal static class MusicSkill
{
    internal static Command Parse(string request) {
        if(request=="play music" || request=="play some music" || request=="play the music")return new Command("daily_media","play");
        var match=Regex.Match(request,@"^play (?<song>.+?)(?: on (?<service>spotify|youtube music))?$",RegexOptions.IgnoreCase);
        if(match.Success) {
            string song=match.Groups["song"].Value.Trim();
            if(song.Length>200 || Regex.IsMatch(song,@"[\x00-\x1f]"))return new Command("music_invalid","");
            if(song.Equals("music",StringComparison.OrdinalIgnoreCase))song="";
            return new Command("music",match.Groups["service"].Value.Equals("spotify",StringComparison.OrdinalIgnoreCase)?"spotify\n"+song:"youtube\n"+song);
        }
        if(request.Equals("open spotify",StringComparison.OrdinalIgnoreCase))return new Command("music","spotify\n");
        if(request.Equals("open youtube music",StringComparison.OrdinalIgnoreCase))return new Command("music","youtube\n");
        return null;
    }
    internal static string Address(Command command) {
        var parts=command.Value.Split(new[]{'\n'},2);
        if(parts.Length!=2 || (parts[0]!="spotify" && parts[0]!="youtube"))throw new InvalidOperationException("Invalid music request.");
        return parts[0]=="spotify"
            ? "https://open.spotify.com/"+(parts[1].Length==0?"":"search/"+Uri.EscapeDataString(parts[1]))
            : "https://music.youtube.com/"+(parts[1].Length==0?"":"search?q="+Uri.EscapeDataString(parts[1]));
    }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    static string SoundKey(string word) {
        // Allow alternate Roman spellings of aspirated consonants and v/w.
        return Regex.Replace(word.Replace('v','w'),@"([bgkdtp])h","$1");
    }
    internal static bool Matches(string song,string label) {
        string[] terms=Regex.Split(song.ToLowerInvariant(),@"[^\p{L}\p{N}]+").Where(w=>w.Length>0 && w!="by").Distinct().ToArray();
        var words=Regex.Split(label.ToLowerInvariant(),@"[^\p{L}\p{N}]+").Where(w=>w.Length>0).ToArray();
        if(terms.Length==0 || words.Length==0)return false;
        if(terms.All(w=>words.Contains(w)))return true;
        if(terms.Length>1 && terms.Last()=="song")terms=terms.Take(terms.Length-1).ToArray();
        if(terms.All(w=>words.Contains(w)))return true;
        // Permit one spelling difference only, anchored to the title.
        if(words.Length<terms.Length)return false;
        int differences=0;
        for(int i=0;i<terms.Length;i++) {
            string a=terms[i],b=words[i];
            if(a==b)continue;
            if(++differences>1)return false;
            if(a.Length>=5 && a.Length==b.Length && SoundKey(a)==SoundKey(b))continue;
            if(terms.Length<2 || a.Length<4 || a.Length!=b.Length || a[0]!=b[0] ||
                Regex.Replace(a,"[aeiouy]","_")!=Regex.Replace(b,"[aeiouy]","_"))return false;
        }
        return true;
    }
    internal static bool IsSearch(string address,string song) {
        if(address.StartsWith("https://",StringComparison.OrdinalIgnoreCase))address=address.Substring(8);
        const string prefix="music.youtube.com/search?q=";
        return address.StartsWith(prefix,StringComparison.OrdinalIgnoreCase) &&
            Uri.UnescapeDataString(address.Substring(prefix.Length).Replace("+"," ")).Equals(song,StringComparison.OrdinalIgnoreCase);
    }
    static bool AtSearch(AutomationElement window,string song) {
        var address=window.FindFirst(TreeScope.Descendants,new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit),
            new PropertyCondition(AutomationElement.NameProperty,"Address and search bar")));
        object p;
        return address!=null && address.TryGetCurrentPattern(ValuePattern.Pattern,out p) && IsSearch(((ValuePattern)p).Current.Value,song);
    }
    static bool Sponsored() {
        try {
            var hwnd=GetForegroundWindow();
            if(hwnd==IntPtr.Zero)return false;
            var window=AutomationElement.FromHandle(hwnd);
            using(var process=Process.GetProcessById(window.Current.ProcessId))
                if(!process.ProcessName.Equals("chrome",StringComparison.OrdinalIgnoreCase))return false;
            var address=window.FindFirst(TreeScope.Descendants,new AndCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit),
                new PropertyCondition(AutomationElement.NameProperty,"Address and search bar")));
            object pattern;
            if(address==null || !address.TryGetCurrentPattern(ValuePattern.Pattern,out pattern) ||
                !Regex.IsMatch(((ValuePattern)pattern).Current.Value,@"^(?:https://)?music\.youtube\.com/watch\?"))return false;
            return window.FindFirst(TreeScope.Descendants,new AndCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text),
                new PropertyCondition(AutomationElement.NameProperty,"Sponsored"),
                new PropertyCondition(AutomationElement.IsOffscreenProperty,false)))!=null;
        } catch(Exception){return false;}
    }
    static bool CardMatches(AutomationElement button,string song) {
        var bounds=button.Current.BoundingRectangle;
        var parent=button;
        for(int depth=0;depth<6;depth++) {
            parent=TreeWalker.ControlViewWalker.GetParent(parent);
            if(parent==null || parent.Current.ControlType==ControlType.Document)break;
            var card=parent.Current.BoundingRectangle;
            if(card.Width<=bounds.Width || card.Height>bounds.Height*6)continue;
            var titles=parent.FindAll(TreeScope.Descendants,new OrCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Hyperlink),
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text)));
            foreach(AutomationElement title in titles) {
                var box=title.Current.BoundingRectangle;
                if(!title.Current.IsOffscreen && !box.IsEmpty && box.Right<=bounds.Left &&
                   box.Bottom>=bounds.Top-bounds.Height && box.Top<=bounds.Bottom &&
                   Matches(song,title.Current.Name))return true;
            }
        }
        return false;
    }
    static bool StartResult(string song,CancellationToken token) {
        var hwnd=GetForegroundWindow();
        if(hwnd==IntPtr.Zero)return false;
        var window=AutomationElement.FromHandle(hwnd);
        using(var process=Process.GetProcessById(window.Current.ProcessId))
            if(!process.ProcessName.Equals("chrome",StringComparison.OrdinalIgnoreCase))return false;
        if(!AtSearch(window,song))return false;
        var doc=window.FindFirst(TreeScope.Descendants,new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document),
            new PropertyCondition(AutomationElement.IsOffscreenProperty,false)));
        if(doc==null || !doc.Current.Name.Contains("YouTube Music"))return false;
        var results=doc.FindAll(TreeScope.Descendants,new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),
            new OrCondition(new PropertyCondition(AutomationElement.AutomationIdProperty,"play-button"),
                            new PropertyCondition(AutomationElement.NameProperty,"Play"))));
        foreach(AutomationElement result in results.Cast<AutomationElement>().OrderBy(e=>e.Current.IsOffscreen).ThenBy(e=>e.Current.BoundingRectangle.Top)) {
            string label=result.Current.Name;
            object pattern;
            if(!result.Current.IsEnabled || !result.TryGetCurrentPattern(InvokePattern.Pattern,out pattern))continue;
            if(label=="Play") {
                if(result.Current.IsOffscreen || !CardMatches(result,song))continue;
            } else if(!label.StartsWith("Play ") || !Matches(song,label.Substring(5)))continue;
            if(GetForegroundWindow()!=hwnd || !AtSearch(window,song) || result.Current.Name!=label)return false;
            token.ThrowIfCancellationRequested();
            ((InvokePattern)pattern).Invoke();
            return true;
        }
        return false;
    }
    static Command CorrectSearch(Command command) {
        if(command.Kind!="music" || !command.Value.StartsWith("youtube\n"))return command;
        string file=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Shruti","song-aliases.json");
        if(!System.IO.File.Exists(file))return command;
        try {
            var aliases=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,string>>(System.IO.File.ReadAllText(file));
            string key=Regex.Replace(command.Value.Substring(8).ToLowerInvariant(),@"\s+song$","").Trim();
            string title;
            if(aliases!=null && aliases.TryGetValue(key,out title) && !string.IsNullOrWhiteSpace(title) && title.Length<=200 && !Regex.IsMatch(title,@"[\p{Cc}]"))
                return new Command("music","youtube\n"+title);
        } catch(System.IO.IOException){} catch(ArgumentException){} catch(InvalidOperationException){}
        return command;
    }
    internal static async Task<string> Run(Command command,CancellationToken token) {
        token.ThrowIfCancellationRequested();
        command=CorrectSearch(command);
        string outcome=Execute(command);
        if(!outcome.StartsWith("Windows accepted") || !command.Value.StartsWith("youtube\n") || command.Value.Length==8)return outcome;
        string song=command.Value.Substring(8);
        for(int i=0;i<15;i++) {
            await Task.Delay(400,token);
            bool started;
            try {started=await Task.Run(()=>StartResult(song,token),token);}
            catch(OperationCanceledException){throw;}
            catch(ElementNotAvailableException){continue;}
            catch(Exception){break;}
            if(!started)continue;
            for(int j=0;j<12;j++) {
                await Task.Delay(400,token);
                if((j==2 || j==7 || j==11) && await Task.Run(()=>Sponsored(),token))
                    return "YouTube Music is showing an ad before your selection.";
                string status=await Everyday.Media("status",token);
                if(status.StartsWith("Playing ") && Matches(song,status.Substring(8)))return status;
                if(!status.StartsWith("Playing ") && status.Contains("respond in time"))break;
            }
            return "I selected a matching result, but couldn't verify playback. Check YouTube Music.";
        }
        return "I opened YouTube Music but couldn't start a matching song. Choose a result in Chrome.";
    }
    internal static string Execute(Command command) {
        if(command.Kind=="music_invalid")return "Please give me a shorter song or artist name.";
        string address=Address(command);
        bool spotify=command.Value.StartsWith("spotify\n",StringComparison.Ordinal);
        try {
            // Use the installed Spotify protocol only if Windows has a registered handler.
            using(var handler=spotify && command.Value.EndsWith("\n")?Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(@"spotify\shell\open\command"):null)
                if(handler!=null)address="spotify:";
            using(var launched=Process.Start(new ProcessStartInfo(address) {UseShellExecute=true})){}
            return "Windows accepted the request to open "+(spotify?"Spotify":"YouTube Music")+
                (command.Value.EndsWith("\n")?".":". Choose a result and press play.");
        }catch(System.ComponentModel.Win32Exception){return "Windows couldn't open the music app or page. Nothing was played.";}
    }
}
