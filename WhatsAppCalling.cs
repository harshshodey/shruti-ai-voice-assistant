using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

// Uses the signed-in Chrome UI. No cookies, passwords or message history are read.
internal static class WhatsAppCalling
{
    internal static Command Parse(string text) {
        text=Regex.Replace(text,@"[,\s]+please$","",RegexOptions.IgnoreCase).Trim();
        var match=Regex.Match(text,@"^(?:(?:make|place) (?:a )?(?:whatsapp )?call to|(?:whatsapp )?call) (?<name>.+?)(?: (?:on|through|using) whatsapp)?$",RegexOptions.IgnoreCase);
        if(!match.Success) {
            bool request=Regex.IsMatch(text,@"\b(?:make (?:a )?call|call to|call .*whatsapp)\b",RegexOptions.IgnoreCase);
            return request && !Regex.IsMatch(text,@"^(?:how|what|why|explain)\b",RegexOptions.IgnoreCase)?new Command("whatsapp_invalid",""):null;
        }
        string name=match.Groups["name"].Value.Trim();
        if(name.Length<2 || name.Length>80 || !Regex.IsMatch(name,@"^[\p{L} .'-]+$"))return new Command("whatsapp_invalid","");
        return new Command("whatsapp_prepare",name);
    }
    internal static bool ContactRowMatches(string label,string name) {
        return Regex.IsMatch(ContactKey(label),@"^(?:view status\s+)?"+Regex.Escape(ContactKey(name))+@"(?: \(you\))?(?:$|\s+(?:today|yesterday|monday|tuesday|wednesday|thursday|friday|saturday|sunday|\d{1,2}:\d{2}|\d{1,2}/\d{1,2}/\d{2,4})\b)",RegexOptions.IgnoreCase);
    }
    internal static string ContactKey(string name) {
        string clean=Regex.Replace(name.ToLowerInvariant(),@"[\p{So}\p{Sk}\p{Cs}\uFE0E\uFE0F\u200D]","");
        clean=Regex.Replace(clean,@"\b(?:maidam|ma'am|maam)\b","madam");
        clean=clean.Replace("oo","u");
        clean=Regex.Replace(clean,@"([aeiou])\1+","$1");
        return Regex.Replace(clean,@"\s+"," ").Trim();
    }
    internal static string ResolveAlias(string name,Dictionary<string,string> aliases) {
        if(aliases==null)return name;
        string mapped;
        if(aliases.TryGetValue(name.ToLowerInvariant(),out mapped))return mapped;
        // Recognizers can split a name ("him Anshu"). Only join whitespace
        // against the user's configured names, never guess a similar contact.
        string joined=Regex.Replace(name,@"\s+","");
        var matches=aliases.Where(pair=>string.Equals(Regex.Replace(pair.Key,@"\s+",""),joined,StringComparison.OrdinalIgnoreCase))
            .Select(pair=>pair.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if(matches.Length>1)throw new InvalidOperationException("That spoken name matches several saved contacts. Say the full saved name.");
        return matches.Length==1?matches[0]:name;
    }
    [StructLayout(LayoutKind.Sequential)] struct Point {public int X,Y;}
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr window,uint flags);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags,uint x,uint y,uint data,UIntPtr extra);
    static void ClickContact(AutomationElement window,AutomationElement contact,CancellationToken token,bool audioButton=false,bool perform=true) {
        var handle=new IntPtr(window.Current.NativeWindowHandle);
        SetForegroundWindow(handle);Thread.Sleep(100);token.ThrowIfCancellationRequested();
        var rectangle=contact.Current.BoundingRectangle;
        if(rectangle.IsEmpty || rectangle.Width<=0 || rectangle.Height<=0)throw new InvalidOperationException("The contact row is not visible. Keep Chrome open.");
        // Select the title line, not the avatar/status ring or message-preview link.
        var location=new System.Windows.Point(rectangle.Left+(audioButton?rectangle.Width/2:Math.Min(100,rectangle.Width/2)),rectangle.Top+(audioButton?rectangle.Height/2:Math.Min(18,rectangle.Height/3)));
        if(audioButton) {
            if(contact.Current.ControlType!=ControlType.Button || contact.Current.Name!="Voice call" || !contact.Current.IsEnabled || contact.Current.IsOffscreen)
                throw new InvalidOperationException("WhatsApp's audio call button is not ready.");
        } else if(contact.Current.ControlType!=ControlType.DataItem || !contact.Current.IsEnabled || contact.Current.IsOffscreen)
            throw new InvalidOperationException("The contact row is not ready. Keep WhatsApp visible.");
        // Chrome can return the document from UIA hit-testing even for visible rows.
        // Check native window ownership instead; the exact chat composer is verified
        // after selection, before the audio call button can ever be clicked.
        if(!window.Current.BoundingRectangle.Contains(location))
            throw new InvalidOperationException("The WhatsApp control is outside the Chrome window.");
        var point=new Point {X=(int)location.X,Y=(int)location.Y};
        if(GetForegroundWindow()!=handle || GetAncestor(WindowFromPoint(point),2)!=handle)throw new InvalidOperationException("Chrome needs to be visible to select the contact. Please bring Chrome to the front.");
        if(!perform)return;
        Point original;GetCursorPos(out original);
        try {
            token.ThrowIfCancellationRequested();
            if(!SetCursorPos(point.X,point.Y))throw new InvalidOperationException("Windows could not select the contact.");
            mouse_event(2,0,0,0,UIntPtr.Zero);mouse_event(4,0,0,0,UIntPtr.Zero);
        } finally {SetCursorPos(original.X,original.Y);}
    }
    static AutomationElement[] Named(AutomationElement root,ControlType type,string name) {
        return root.FindAll(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,type),new PropertyCondition(AutomationElement.NameProperty,name,PropertyConditionFlags.IgnoreCase))).Cast<AutomationElement>().Where(e=>!e.Current.IsOffscreen).ToArray();
    }
    static void Invoke(AutomationElement element) {
        object pattern;
        if(!element.Current.IsEnabled || !element.TryGetCurrentPattern(InvokePattern.Pattern,out pattern))throw new InvalidOperationException("WhatsApp did not expose an accessible button. Please use its visible controls.");
        ((InvokePattern)pattern).Invoke();
    }
    static AutomationElement Chrome(CancellationToken token) {
        var candidates=new List<AutomationElement>();
        var chromeIds=new HashSet<int>();
        foreach(var process in Process.GetProcessesByName("chrome"))using(process)chromeIds.Add(process.Id);
        // Chrome hosts several windows in one process. MainWindowHandle can point
        // at a different window from the one containing the user's WhatsApp tab.
        foreach(var window in AutomationElement.RootElement.FindAll(TreeScope.Children,Condition.TrueCondition).Cast<AutomationElement>().Where(e=>chromeIds.Contains(e.Current.ProcessId))) {
            token.ThrowIfCancellationRequested();
            if(window.Current.NativeWindowHandle==0)continue;
            AutomationElement[] tabs=new AutomationElement[0];
            for(int attempt=0;attempt<3;attempt++) {
                tabs=window.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.TabItem)).Cast<AutomationElement>().Where(e=>Regex.IsMatch(e.Current.Name,@"^(?:\(\d+\) )?WhatsApp(?: -|$)")).ToArray();
                if(tabs.Length>0 || !Regex.IsMatch(window.Current.Name,@"^(?:\(\d+\) )?WhatsApp(?: -|$)"))break;
                // Chromium may expose its tab tree lazily while backgrounded.
                SetForegroundWindow(new IntPtr(window.Current.NativeWindowHandle));
                if(token.WaitHandle.WaitOne(200))token.ThrowIfCancellationRequested();
            }
            if(tabs.Length>1)throw new InvalidOperationException("More than one WhatsApp tab is open. Keep one WhatsApp tab open before calling.");
            if(tabs.Length==1) {
                object selection;
                if(!tabs[0].TryGetCurrentPattern(SelectionItemPattern.Pattern,out selection))throw new InvalidOperationException("Chrome did not allow selecting the WhatsApp tab.");
                SetForegroundWindow(new IntPtr(window.Current.NativeWindowHandle));
                ((SelectionItemPattern)selection).Select();candidates.Add(window);
            }
        }
        if(candidates.Count!=1)throw new InvalidOperationException("Open one signed-in WhatsApp tab in Chrome before asking me to call.");
        return candidates[0];
    }
    static AutomationElement Document(AutomationElement window) {
        var address=Named(window,ControlType.Edit,"Address and search bar");object pattern;
        if(address.Length!=1 || !address[0].TryGetCurrentPattern(ValuePattern.Pattern,out pattern) || !Regex.IsMatch(((ValuePattern)pattern).Current.Value,@"^(?:https://)?web\.whatsapp\.com/?$",RegexOptions.IgnoreCase))throw new InvalidOperationException("I could not verify the official WhatsApp page. Open web.whatsapp.com in Chrome.");
        var docs=window.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document)).Cast<AutomationElement>().Where(e=>!e.Current.IsOffscreen && e.Current.Name.IndexOf("WhatsApp",StringComparison.OrdinalIgnoreCase)>=0).ToArray();
        if(docs.Length!=1)throw new InvalidOperationException("WhatsApp is still loading or needs you to sign in.");
        return docs[0];
    }
    static bool CurrentChat(AutomationElement doc,string name) {
        const string prefix="Type a message to ";
        return doc.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit)).Cast<AutomationElement>()
            .Count(e=>!e.Current.IsOffscreen && e.Current.Name.StartsWith(prefix,StringComparison.Ordinal) && ContactKey(e.Current.Name.Substring(prefix.Length))==ContactKey(name))==1;
    }
    static string Complete(AutomationElement window,AutomationElement doc,string name,bool perform,CancellationToken token) {
        var call=Named(doc,ControlType.Button,"Voice call");
        if(!CurrentChat(doc,name) || call.Length!=1)throw new InvalidOperationException("I could not verify the selected contact and audio call button. Keep the WhatsApp chat visible.");
        ClickContact(window,call[0],token,true,false);
        if(!perform)return "Verified the selected contact and audio call button. No call was placed.";
        token.ThrowIfCancellationRequested();ClickContact(window,call[0],token,true);
        for(int attempt=0;attempt<25;attempt++) {
            Thread.Sleep(200);token.ThrowIfCancellationRequested();
            bool outgoing=window.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button)).Cast<AutomationElement>().Any(e=>!e.Current.IsOffscreen && Regex.IsMatch(e.Current.Name,@"^(?:end call|cancel call|hang up)$",RegexOptions.IgnoreCase));
            if(outgoing)return "WhatsApp is starting the audio call to "+name+".";
        }
        return "I clicked the audio call button, but could not verify that WhatsApp started the call. Please check WhatsApp for a permission prompt or error.";
    }
    internal static string SavedName(string name) {
            string aliasFile=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Shruti","whatsapp-contacts.json");
            if(System.IO.File.Exists(aliasFile)) {
                var aliases=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,string>>(System.IO.File.ReadAllText(aliasFile));
                name=ResolveAlias(name,aliases);
            }
            return name;
    }
    internal static Task<string> Run(string name,bool confirm,CancellationToken token,bool forceSearch=false,bool savedFamilyContact=false) {
        return Task.Run(delegate {
            token.ThrowIfCancellationRequested();
            if(!savedFamilyContact)name=SavedName(name);
            return SelectThenComplete(
                ()=>Navigate(name,forceSearch||savedFamilyContact,token),
                window=>Complete(window,Document(window),name,confirm,token),token);
        },token);
    }
    internal static string SelectThenComplete<T>(Func<T> select,Func<T,string> complete,CancellationToken token) {
        T selected=SelectWithRetry(select,token);
        token.ThrowIfCancellationRequested();
        return complete(selected);
    }
    static T SelectWithRetry<T>(Func<T> select,CancellationToken token) {
        T selected=default(T);
        for(int attempt=0;attempt<2;attempt++) {
            token.ThrowIfCancellationRequested();
            try {selected=select();break;}
            catch(ElementNotAvailableException) {
                if(attempt==1)throw;
                if(token.WaitHandle.WaitOne(200))token.ThrowIfCancellationRequested();
            }
        }
        token.ThrowIfCancellationRequested();
        return selected;
    }
    const string ComposerPrefix="Type a message to ";
    // Limit message matching to literal names with optional decorative emoji
    // at the edges. Never apply the call search's vowel substitutions here.
    internal static bool RecipientMatches(string label,string name) {
        if(string.IsNullOrWhiteSpace(name) || label==null || !label.StartsWith(ComposerPrefix,StringComparison.Ordinal))return false;
        string displayed=label.Substring(ComposerPrefix.Length);
        if(string.Equals(displayed,name,StringComparison.OrdinalIgnoreCase))return true;
        const string decoration=@"(?:[ \u2600-\u27BF\uFE0E\uFE0F\u200D]|\uD83C[\uDC00-\uDFFF]|\uD83D[\uDC00-\uDFFF]|\uD83E[\uDD00-\uDEFF])*";
        return Regex.IsMatch(displayed,@"\A"+decoration+Regex.Escape(name)+decoration+@"\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
    static string ResolveComposerName(AutomationElement doc,string name) {
        var labels=doc.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit))
            .Cast<AutomationElement>().Where(e=>!e.Current.IsOffscreen).Select(e=>e.Current.Name)
            .Where(label=>label.StartsWith(ComposerPrefix,StringComparison.Ordinal)).ToArray();
        if(labels.Length!=1 || !RecipientMatches(labels[0],name))return null;
        return labels[0].Substring(ComposerPrefix.Length);
    }
    internal static string InspectMessageSelection(string recipient) {
        string name=SavedName(recipient);
        var window=Chrome(CancellationToken.None);
        Thread.Sleep(400);
        bool before=CurrentChat(Document(window),name);
        var selected=SelectMessageChat(name,CancellationToken.None);
        var doc=Document(selected);
        string displayed=ResolveComposerName(doc,name);
        var boxes=Named(doc,ControlType.Edit,ComposerPrefix+displayed);
        object pattern;
        if(displayed==null || boxes.Length!=1 || !boxes[0].TryGetCurrentPattern(ValuePattern.Pattern,out pattern) || ((ValuePattern)pattern).Current.IsReadOnly)
            throw new InvalidOperationException("Exact recipient composer not found.");
        bool ready=DraftAllowed(boxes[0].Current.Name,displayed,((ValuePattern)pattern).Current.Value,Named(doc,ControlType.Button,"Send").Length!=0);
        return "Exact editable recipient verified. Already open before test="+before+". Empty and ready="+ready+". No typing or submission.";
    }
    internal static string InspectComposer() {
        var window=Chrome(CancellationToken.None);
        Thread.Sleep(450);
        var doc=Document(window);
        var boxes=doc.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit)).Cast<AutomationElement>()
            .Where(e=>!e.Current.IsOffscreen && e.Current.Name.StartsWith("Type a message to ")).ToArray();
        object pattern;
        if(boxes.Length!=1 || !boxes[0].TryGetCurrentPattern(ValuePattern.Pattern,out pattern))return "No unique active chat composer.";
        var field=(ValuePattern)pattern;
        string s=field.Current.Value;
        string category=s==null?"null":s==""?"empty":Regex.IsMatch(s,@"^[\s\u200b\ufeff]+$")?"formatting: "+String.Join(",",s.Take(8).Select(c=>((int)c).ToString("X4"))):"occupied";
        var buttons=Named(doc,ControlType.Button,"Send");
        object invoke;
        bool supported=buttons.Length==1 && buttons[0].Current.IsEnabled && buttons[0].TryGetCurrentPattern(InvokePattern.Pattern,out invoke);
        return "Foreground="+(GetForegroundWindow()==new IntPtr(window.Current.NativeWindowHandle))+" editable="+!field.Current.IsReadOnly+" value="+category+" sendButton="+buttons.Length+" canInvoke="+supported;
    }
    internal static bool ComposerEquals(string actual,string expected) {
        // Chrome's contenteditable accessibility value can include one terminal paragraph break.
        return actual!=null && expected!=null && (actual==expected || actual==expected+"\n" || actual==expected+"\r\n");
    }
    internal static bool DraftAllowed(string label,string name,string existing,bool sendVisible=false) {
        return !sendVisible && !string.IsNullOrWhiteSpace(name) && String.Equals(label,"Type a message to "+name,StringComparison.OrdinalIgnoreCase) && ComposerEquals(existing,"");
    }
    // Shruti builds for x64. The INPUT union begins at byte 8 and occupies 32 bytes.
    [StructLayout(LayoutKind.Explicit,Size=40)]
    struct TextInput {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(10)] public ushort Character;
        [FieldOffset(12)] public uint Flags;
    }
    [DllImport("user32.dll")] static extern uint SendInput(uint count,TextInput[] input,int size);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    static bool TypeDraft(AutomationElement window,AutomationElement box,ValuePattern field,string name,string body,CancellationToken token) {
        if(IntPtr.Size!=8 || body.Length==0 || body.Length>500 || Regex.IsMatch(body,@"[\p{Cc}\u2028\u2029]"))return false;
        var input=new TextInput[body.Length*2];
        for(int i=0;i<body.Length;i++) {
            input[2*i]=new TextInput{Type=1,Character=body[i],Flags=4};
            input[2*i+1]=new TextInput{Type=1,Character=body[i],Flags=6};
        }
        box.SetFocus();
        if(token.WaitHandle.WaitOne(180))token.ThrowIfCancellationRequested();
        var doc=Document(window);
        if(!DraftAllowed(box.Current.Name,name,field.Current.Value,Named(doc,ControlType.Button,"Send").Length>0)
            || !box.Current.HasKeyboardFocus || !Automation.Compare(box,AutomationElement.FocusedElement)
            || GetForegroundWindow()!=new IntPtr(window.Current.NativeWindowHandle)
            || new[]{16,17,18,91,92}.Any(key=>GetAsyncKeyState(key)<0))return false;
        token.ThrowIfCancellationRequested();
        return SendInput((uint)input.Length,input,Marshal.SizeOf(typeof(TextInput)))==input.Length;
    }
    internal static string FinishMessage(string name,bool send,Func<bool> stillMatches,Action submit,Func<bool> cleared,CancellationToken token) {
        token.ThrowIfCancellationRequested();
        if(!send)return "Your WhatsApp draft for "+name+" is ready. Review it and press Send in WhatsApp.";
        if(!stillMatches())return "WhatsApp changed before I could send. Please check the draft. Nothing was sent.";
        token.ThrowIfCancellationRequested();
        // Even an exception from Invoke may follow a successful submission. Never retry.
        try {
            submit();
            if(cleared())return "I pressed Send in WhatsApp for "+name+".";
        } catch(OperationCanceledException){throw;}
        catch(Exception){ /* Submission outcome unknown. */ }
        return "I couldn't verify whether WhatsApp sent it. Check the chat before trying again.";
    }
    static bool CheckComposer(AutomationElement window,AutomationElement box,string name,string text,AutomationElement sendButton) {
        var doc=Document(window);
        var boxes=Named(doc,ControlType.Edit,"Type a message to "+name);
        var buttons=Named(doc,ControlType.Button,"Send");
        object pattern;
        if(boxes.Length!=1 || !boxes[0].TryGetCurrentPattern(ValuePattern.Pattern,out pattern))return false;
        if(sendButton!=null && (buttons.Length!=1 || !Automation.Compare(sendButton,buttons[0]) ||
            !Automation.Compare(box,boxes[0]) || !sendButton.Current.IsEnabled || !boxes[0].Current.HasKeyboardFocus))return false;
        if(sendButton==null && buttons.Length!=0)return false;
        return ComposerEquals(((ValuePattern)pattern).Current.Value,text) &&
            GetForegroundWindow()==new IntPtr(window.Current.NativeWindowHandle);
    }
    internal static Task<string> Message(string recipient,string body,bool send,CancellationToken token) {
        return Task.Run(delegate {
            token.ThrowIfCancellationRequested();
            string name=SavedName(recipient);
            if(String.IsNullOrWhiteSpace(name) || name.Length>100 || String.IsNullOrWhiteSpace(body) || body.Length>500 || Regex.IsMatch(body,@"[\p{Cc}\u2028\u2029]"))
                return "Please give me one contact and a shorter message. Nothing was sent.";
            AutomationElement window;
            try {window=SelectMessageChat(name,token);}
            catch(OperationCanceledException){throw;}
            catch(ElementNotAvailableException){return "WhatsApp kept refreshing. I couldn't open the contact. Nothing was sent.";}
            catch(InvalidOperationException ex){
                SessionLog.Write("whatsapp=selection_failed error_type="+ex.GetType().Name);
                return ex.Message+" Nothing was sent.";
            }
            catch(Exception ex){
                SessionLog.Write("whatsapp=selection_failed error_type="+ex.GetType().Name);
                return "I couldn't open the WhatsApp chat. Keep Chrome visible and try again. Nothing was sent.";
            }
            try {
                var doc=Document(window);
                // Pin the full displayed name for all remaining focus, typing and Send checks.
                string displayed=ResolveComposerName(doc,name);
                if(displayed==null)return "The open chat doesn't match the requested name. Nothing was sent.";
                var edits=Named(doc,ControlType.Edit,ComposerPrefix+displayed);
                object value;
                if(edits.Length!=1 || !edits[0].TryGetCurrentPattern(ValuePattern.Pattern,out value) || ((ValuePattern)value).Current.IsReadOnly)
                    return "I couldn't verify an editable chat for that exact name. Nothing was sent.";
                var field=(ValuePattern)value;
                if(GetForegroundWindow()!=new IntPtr(window.Current.NativeWindowHandle))
                    return "Chrome lost focus. Keep WhatsApp in front and try again. Nothing was sent.";
                bool sendVisible=Named(doc,ControlType.Button,"Send").Length!=0;
                if(!DraftAllowed(edits[0].Current.Name,displayed,field.Current.Value,sendVisible))
                    return "I couldn't confirm an empty message box for that contact. I left it unchanged.";
                token.ThrowIfCancellationRequested();
                // Type exactly once into the empty verified composer, without Enter.
                if(!TypeDraft(window,edits[0],field,displayed,body,token))
                    return "I couldn't type the complete draft. Check the WhatsApp message box. Nothing was sent.";
                for(int i=0;i<8;i++) {
                    if(token.WaitHandle.WaitOne(150))token.ThrowIfCancellationRequested();
                    var current=Document(window);
                    var boxes=Named(current,ControlType.Edit,ComposerPrefix+displayed);
                    object updated;
                    if(boxes.Length!=1)break;
                    var buttons=Named(current,ControlType.Button,"Send");
                    if(boxes[0].TryGetCurrentPattern(ValuePattern.Pattern,out updated) &&
                        ComposerEquals(((ValuePattern)updated).Current.Value,body) && buttons.Length==1) {
                        return FinishMessage(name,send,
                            ()=>CheckComposer(window,boxes[0],displayed,body,buttons[0]),
                            ()=>Invoke(buttons[0]),
                            ()=>{
                                for(int n=0;n<12;n++) {
                                    if(token.WaitHandle.WaitOne(150))token.ThrowIfCancellationRequested();
                                    if(CheckComposer(window,null,displayed,"",null))return true;
                                }
                                return false;
                            },token);
                    }
                }
                return "Please check the draft in WhatsApp. I couldn't verify it. Nothing was sent.";
            } catch(OperationCanceledException){throw;}
            catch(Exception){return "I couldn't verify the WhatsApp draft. Keep one signed-in WhatsApp tab open in Chrome and use the full saved name. Nothing was sent.";}
        },token);
    }
    static AutomationElement SelectMessageChat(string name,CancellationToken token) {
        return SelectWithRetry(()=>Navigate(name,true,token,true),token);
    }
    // WhatsApp also lists past messages under the sender's name in the same grid.
    internal static bool IsHistoryResult(IEnumerable<string> precedingRows) {
        foreach(string label in precedingRows) {
            switch((label??"").Trim().ToLowerInvariant()) {
                case "messages":return true;
                case "chats":case "contacts":case "groups in common":return false;
            }
        }
        return false;
    }
    static IEnumerable<string> PreviousRows(AutomationElement item) {
        for(int i=0;i<64;i++) {
            item=TreeWalker.ControlViewWalker.GetPreviousSibling(item);
            if(item==null)yield break;
            yield return item.Current.Name;
        }
    }
    // Refresh the whole snapshot if even one row disappears. Skipping a stale
    // row could hide a duplicate and make an ambiguous recipient look unique.
    static List<AutomationElement> ContactRows(AutomationElement doc,string name) {
        var matches=new List<AutomationElement>();
        var rows=doc.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.DataItem));
        foreach(AutomationElement row in rows) {
            if(row.Current.IsOffscreen || !ContactRowMatches(row.Current.Name,name))continue;
            var item=row;
            var parent=TreeWalker.ControlViewWalker.GetParent(item);
            while(parent!=null && !parent.Equals(doc)) {
                if(parent.Current.ControlType==ControlType.DataItem)item=parent;
                parent=TreeWalker.ControlViewWalker.GetParent(parent);
            }
            if(!matches.Any(e=>e.Equals(item)) && !IsHistoryResult(PreviousRows(item)))matches.Add(item);
        }
        return matches;
    }
    internal static T StableResult<T>(Func<List<T>> scan,Func<T,T,bool> same,Action wait,CancellationToken token,int attempts) where T:class {
        T previous=null;
        for(int i=0;i<attempts;i++) {
            token.ThrowIfCancellationRequested();
            wait();
            token.ThrowIfCancellationRequested();
            try {
                var matches=scan();
                if(matches.Count>1)throw new InvalidOperationException("Several contacts match. Say the full saved WhatsApp name.");
                T current=matches.SingleOrDefault();
                if(current!=null && previous!=null && same(previous,current))return current;
                previous=current;
            } catch(ElementNotAvailableException) {previous=null;}
        }
        return null;
    }
    static AutomationElement Navigate(string name,bool forceSearch,CancellationToken token,bool message=false) {
            var window=Chrome(token);Thread.Sleep(300);token.ThrowIfCancellationRequested();
            var doc=Document(window);
            // The composer identifies the open chat independently from sidebar search results.
            if(!forceSearch && CurrentChat(doc,name))return window;
            var search=Named(doc,ControlType.Edit,"Search or start a new chat");object value;
            if(search.Length==0)search=Named(doc,ControlType.Edit,"");
            if(search.Length!=1 || !search[0].TryGetCurrentPattern(ValuePattern.Pattern,out value) || ((ValuePattern)value).Current.IsReadOnly)throw new InvalidOperationException("WhatsApp search is unavailable to desktop automation. I have not started a call.");
            AutomationElement match=null;
            // A spelling difference can prevent full-name search from returning
            // the contact at all. Broaden the search only, never the final match.
            string first=Regex.Split(name.Trim(),@"\s+")[0];
            string broad=first.Length>=4?first.Substring(0,4):name;
            foreach(string query in (message?new[]{name}:new[]{broad,name}).Distinct(StringComparer.OrdinalIgnoreCase)) {
                ((ValuePattern)value).SetValue(query);
                match=StableResult(()=>ContactRows(Document(window),name),(a,b)=>Automation.Compare(a,b),
                    ()=>token.WaitHandle.WaitOne(180),token,20);
                if(match!=null)break;
            }
            if(match==null)throw new InvalidOperationException("I could not find a stable exact contact match. Say the full saved WhatsApp name.");
            token.ThrowIfCancellationRequested();object scroll;
            if(match.TryGetCurrentPattern(ScrollItemPattern.Pattern,out scroll)) {
                ((ScrollItemPattern)scroll).ScrollIntoView();
                if(token.WaitHandle.WaitOne(150))token.ThrowIfCancellationRequested();
            }
            // Selecting an accessibility item does not reliably open a WhatsApp
            // chat. Click its observed title, then independently verify composer.
            if(GetForegroundWindow()!=new IntPtr(window.Current.NativeWindowHandle) || !ContactRowMatches(match.Current.Name,name) || IsHistoryResult(PreviousRows(match)))
                throw new InvalidOperationException("The selected WhatsApp result changed. Please try again.");
            ClickContact(window,match,token);
            for(int attempt=0;attempt<20;attempt++) {
                Thread.Sleep(150);token.ThrowIfCancellationRequested();doc=Document(window);
                if(CurrentChat(doc,name) && (message || Named(doc,ControlType.Button,"Voice call").Length==1))break;
            }
            if(!CurrentChat(doc,name))throw new InvalidOperationException(message?"The requested chat didn't open.":"I could not verify the selected contact. I have not started a call.");
            return window;
    }
}
