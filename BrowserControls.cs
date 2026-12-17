using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;

internal sealed class BrowserControls {
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out int pid);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    // Native INPUT layout for the x64 build. Only fixed browser shortcuts go here.
    [StructLayout(LayoutKind.Explicit,Size=40)]
    struct KeyInput {
        [FieldOffset(0)] internal uint Type;
        [FieldOffset(8)] internal ushort Key;
        [FieldOffset(12)] internal uint Flags;
    }
    [DllImport("user32.dll")] static extern uint SendInput(uint count,KeyInput[] input,int size);
    static bool Press(IntPtr hwnd,CancellationToken token,params Keys[] keys){
        var events=new KeyInput[2*keys.Length];
        for(int i=0;i<keys.Length;i++){
            uint flags=keys[i]>=Keys.PageUp && keys[i]<=Keys.Down?1u:0u;
            events[i]=new KeyInput{Type=1,Key=(ushort)keys[i],Flags=flags};
            events[events.Length-i-1]=new KeyInput{Type=1,Key=(ushort)keys[i],Flags=flags|2};
        }
        return IntPtr.Size==8 && Ready(hwnd,token) && SendInput((uint)events.Length,events,Marshal.SizeOf(typeof(KeyInput)))==events.Length;
    }
    TaskContext.Item ticket;
    IntPtr target;
    int[] identity;
    string title;

    static Command Action(string name,string value=""){return new Command("browser_"+name,value);}
    internal static Command Parse(string input){
        string raw=Regex.Replace(input.Trim(),@"(?:,? please)?[.!?]*$","",RegexOptions.IgnoreCase);
        string s=raw.ToLowerInvariant();
        if(Regex.IsMatch(s,@"^(?:open |create )?(?:a )?new (?:browser )?tab$"))return Action("new");
        if(Regex.IsMatch(s,@"^(?:restore|reopen|undo close) (?:the )?(?:last )?(?:closed )?tab$"))return Action("restore");
        if(Regex.IsMatch(s,@"^close (?:the |this |current |the current )?(?:browser )?tab$"))return Action("close");
        if(s=="confirm close tab" || s=="confirm closing the tab")return Action("confirm");
        if(s=="cancel close tab")return Action("cancel");
        if(Regex.IsMatch(s,@"^(?:close|delete) .*tabs?$"))return Action("unsupported");
        var m=Regex.Match(s,@"^(?:(?:go|switch|move) to )?(?:the )?(next|previous|last|first|second|third|fourth|fifth|sixth|seventh|eighth|ninth|tenth) (?:browser )?tab$");
        if(m.Success){
            string word=m.Groups[1].Value;
            int index=Array.IndexOf("first second third fourth fifth sixth seventh eighth ninth tenth".Split(' '),word);
            return index<0?Action(word):Action("number",(index+1).ToString());
        }
        m=Regex.Match(s,@"^(?:(?:go|switch|move) to )?tab (?:number )?([0-9]{1,3}|one|two|three|four|five|six|seven|eight|nine|ten)$");
        if(m.Success){
            int n=Array.IndexOf("one two three four five six seven eight nine ten".Split(' '),m.Groups[1].Value);
            return Action("number",n<0?m.Groups[1].Value:(n+1).ToString());
        }
        m=Regex.Match(s,@"^(?:go|switch|move) to (?:the )?(?:tab (?:called |named )?(.+)|(.+) tab)$");
        if(m.Success)return Action("name",m.Groups[1].Value+m.Groups[2].Value);
        if(s=="count tabs" || s=="how many tabs are open")return Action("count");
        if(s=="scroll down" || s=="page down")return Action("down");
        if(s=="scroll up" || s=="page up")return Action("up");
        m=Regex.Match(s,@"^(?:scroll|go) (?:all the way )?to (?:the )?(top|bottom)(?: of (?:this |the )?page)?$");
        if(m.Success)return Action(m.Groups[1].Value);
        if(s=="go back" || s=="browser back")return Action("back");
        if(s=="go forward" || s=="browser forward")return Action("forward");
        if(Regex.IsMatch(s,@"^(refresh|reload) (this |the )?(page|tab)$"))return Action("refresh");
        if(s=="find next" || s=="next match")return Action("more");
        if(s=="find previous" || s=="previous match")return Action("less");
        if(s=="close find" || s=="close the find box")return Action("endfind");
        m=Regex.Match(raw,@"^find (?:([^\r\n]+?) (?:on|in) (?:the |this )?page|(?:on|in) (?:the |this )?page[,:]? (.+))$",RegexOptions.IgnoreCase);
        if(m.Success)return Action("find",m.Groups[1].Value+m.Groups[2].Value);
        m=Regex.Match(s,@"^(?:open|visit|go to) (?:the )?(?:(?:website|site) )?(.+)$");
        if(!m.Success)return null;
        string host=m.Groups[1].Value.Replace(" dot ",".");
        switch(host){
            case "wikipedia":host="wikipedia.org";break;
            case "github":case "git hub":host="github.com";break;
            case "reddit":host="reddit.com";break;
            case "linkedin":host="linkedin.com";break;
            default:
                if(!s.StartsWith("open website ") && !host.Contains(":") && (!host.Contains(".") || host.Contains(" ") || Regex.IsMatch(host,@"\.(pdf|docx?|xlsx?|exe|txt|pptx?|png|jpg|mp3|mp4|zip)$")))return null;
                if(host.StartsWith("https://"))host=host.Substring(8).TrimEnd('/');
                break;
        }
        if(host.Length>253 || !Regex.IsMatch(host,@"^(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}$"))
            return Action("invalid");
        return Action("site","https://"+host+"/");
    }

    static bool ChromeUI(AutomationElement element,IntPtr hwnd){
        for(var p=element;p!=null;p=TreeWalker.ControlViewWalker.GetParent(p)){
            if(p.Current.ControlType==ControlType.Document)return false;
            if(p.Current.NativeWindowHandle==hwnd.ToInt32())return true;
        }
        return false;
    }
    static bool FindBox(AutomationElement field,IntPtr hwnd){
        return field!=null && field.Current.ControlType==ControlType.Edit && ChromeUI(field,hwnd)
            && Regex.IsMatch(field.Current.Name,@"^Find\b",RegexOptions.IgnoreCase);
    }
    static InvokePattern Button(AutomationElement root,IntPtr hwnd,params string[] names){
        var button=root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button))
            .Cast<AutomationElement>().SingleOrDefault(b=>names.Contains(b.Current.Name,StringComparer.OrdinalIgnoreCase) && ChromeUI(b,hwnd));
        return button==null?null:(InvokePattern)button.GetCurrentPattern(InvokePattern.Pattern);
    }
    static bool Selected(AutomationElement tab){
        return (bool)tab.GetCurrentPropertyValue(SelectionItemPattern.IsSelectedProperty);
    }
    static AutomationElement[] Tabs(IntPtr hwnd){
        return AutomationElement.FromHandle(hwnd).FindAll(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.TabItem))
            .Cast<AutomationElement>().Where(t=>ChromeUI(t,hwnd)).ToArray();
    }
    internal static int Choose(string[] names,string term){
        var matches=Enumerable.Range(0,names.Length).Where(i=>names[i].IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
        return matches.Length==1?matches[0]:matches.Length==0?-1:-2;
    }
    static bool Ready(IntPtr hwnd,CancellationToken token){
        token.ThrowIfCancellationRequested();
        return GetForegroundWindow()==hwnd && new[]{16,17,18,91,92}.All(k=>GetAsyncKeyState(k)>=0);
    }
    const string Changed="The browser or tab changed. Please try again.";
    internal Task<string> Run(Command c,CancellationToken token){
        IntPtr hwnd=GetForegroundWindow();
        return Task.Run(()=>{
            try{return Execute(c,hwnd,token);}
            catch(OperationCanceledException){throw;}
            catch(Exception){return "I couldn't verify that browser action. Keep Chrome or Edge in front and try again.";}
        },token);
    }
    string Execute(Command c,IntPtr hwnd,CancellationToken token){
        token.ThrowIfCancellationRequested();
        string op=c.Kind.Substring("browser_".Length);
        var pending=ticket;ticket=null;
        if(op=="cancel")return "I left the tab open.";
        if(op=="invalid")return "Say a website name like example dot com, without a path.";
        if(op=="unsupported")return "I can close only the current tab, with confirmation.";
        if(op=="site"){
            if(!Regex.IsMatch(c.Value,@"^https://[a-z0-9.-]+/\z"))return "Invalid website.";
            Process.Start(new ProcessStartInfo(c.Value){UseShellExecute=true});
            return "I asked your default browser to open the website.";
        }
        if(op=="confirm" && (pending==null || pending!=c.Expected || target!=hwnd))return "No matching tab close is pending.";
        int pid;GetWindowThreadProcessId(hwnd,out pid);
        using(var p=Process.GetProcessById(pid)){
            if(p.ProcessName!="chrome" && p.ProcessName!="msedge")return "Bring Chrome or Edge to the front first.";
        }
        Keys[] keys=null;
        if(op=="endfind" || op=="down" || op=="up" || op=="top" || op=="bottom"){
            var focused=AutomationElement.FocusedElement;
            if(op=="endfind"){
                if(!FindBox(focused,hwnd))return "I couldn't verify the Find box.";
                keys=new[]{Keys.Escape};
            }else if(focused!=null && focused.Current.ControlType==ControlType.Edit)
                return "Click the page first, or say close Find if you're searching.";
            else {
                // Selecting a tab can leave navigation keys targeting the tab strip.
                var page=AutomationElement.FromHandle(hwnd).FindFirst(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document));
                if(page==null || page.Current.IsOffscreen || !Ready(hwnd,token))return Changed;
                page.SetFocus();
                token.WaitHandle.WaitOne(150);
                if(!Ready(hwnd,token))return Changed;
            }
        }
        switch(op){
            case "new":
                var create=Button(AutomationElement.FromHandle(hwnd),hwnd,"New tab");
                if(create==null){keys=new[]{Keys.ControlKey,Keys.T};break;}
                int before=Tabs(hwnd).Length;
                if(!Ready(hwnd,token))return Changed;
                create.Invoke();
                token.WaitHandle.WaitOne(450);
                return Ready(hwnd,token) && Tabs(hwnd).Length==before+1?"Opened a new tab.":"I couldn't verify opening the tab.";
            case "restore":keys=new[]{Keys.ControlKey,Keys.ShiftKey,Keys.T};break;
            case "back":keys=new[]{Keys.Menu,Keys.Left};break;
            case "forward":keys=new[]{Keys.Menu,Keys.Right};break;
            case "refresh":keys=new[]{Keys.ControlKey,Keys.R};break;
            case "more":keys=new[]{Keys.F3};break;
            case "less":keys=new[]{Keys.ShiftKey,Keys.F3};break;
            case "find":keys=new[]{Keys.ControlKey,Keys.F};break;
            case "down":keys=new[]{Keys.PageDown};break;
            case "up":keys=new[]{Keys.PageUp};break;
            case "top":keys=new[]{Keys.ControlKey,Keys.Home};break;
            case "bottom":keys=new[]{Keys.ControlKey,Keys.End};break;
        }
        if(keys!=null){
            if(!Press(hwnd,token,keys))return Changed;
            if(op!="find")return "Browser shortcut sent.";
            for(int i=0;i<24;i++){
                token.WaitHandle.WaitOne(60);
                if(!Ready(hwnd,token))return Changed;
                var field=AutomationElement.FocusedElement;
                object value;
                if(FindBox(field,hwnd) && field.TryGetCurrentPattern(ValuePattern.Pattern,out value)){
                    var edit=(ValuePattern)value;
                    if(!field.Current.HasKeyboardFocus || !Ready(hwnd,token))return Changed;
                    edit.SetValue(c.Value);
                    if(edit.Current.Value==c.Value)return "I entered the text in Find.";
                    break;
                }
            }
            return "I couldn't verify the browser's Find box.";
        }
        var tabs=Tabs(hwnd);
        if(tabs.Length==0)return "I couldn't read the tabs. Close Find or any browser dialog first.";
        if(op=="count")return tabs.Length==1?"This window has one tab.":"This window has "+tabs.Length+" tabs.";
        var active=tabs.SingleOrDefault(Selected);
        if(active==null || !Ready(hwnd,token))return Changed;
        if(op=="close" || op=="confirm"){
            if(tabs.Length<2)return "I left the last tab open.";
            if(op=="close"){
                identity=active.GetRuntimeId();title=active.Current.Name;target=hwnd;
                ticket=c.Saved=new TaskContext.Item("browser_close");
                return "Say confirm close tab within thirty seconds to close this tab.";
            }
            var close=Button(active,hwnd,"Close","Close tab");
            if(close==null)return "I couldn't identify this tab's Close button.";
            if(!identity.SequenceEqual(active.GetRuntimeId()) || active.Current.Name!=title || !Selected(active) || !Ready(hwnd,token))return Changed;
            close.Invoke();
            token.WaitHandle.WaitOne(450);
            if(Ready(hwnd,token) && Tabs(hwnd).Length==tabs.Length-1)return "Closed the tab.";
            return "I couldn't verify closing the tab. Check the browser.";
        }
        int current=Array.IndexOf(tabs,active),index;
        switch(op){
            case "next":index=(current+1)%tabs.Length;break;
            case "previous":index=(current+tabs.Length-1)%tabs.Length;break;
            case "last":index=tabs.Length-1;break;
            case "number":index=int.Parse(c.Value)-1;break;
            case "name":index=Choose(tabs.Select(t=>t.Current.Name).ToArray(),c.Value);break;
            default:return "Unknown browser action.";
        }
        if(index==-2)return "Several tabs match. Please say a tab number.";
        if(index<0 || index>=tabs.Length)return "I couldn't find that tab.";
        if(index==current)return "That tab is already selected.";
        var selection=(SelectionItemPattern)tabs[index].GetCurrentPattern(SelectionItemPattern.Pattern);
        if(!Ready(hwnd,token))return Changed;
        selection.Select();
        for(int i=0;i<10 && Ready(hwnd,token);i++){
            if(Selected(tabs[index]))return "Switched tabs.";
            token.WaitHandle.WaitOne(60);
        }
        return Changed;
    }
}
