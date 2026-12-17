using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal static class Messaging {
    const RegexOptions I=RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    const string Name=@"[\p{L}\p{N}][\p{L}\p{N} .'_-]{0,79}";
    const string Separator=@"(?:\s*,?\s+(?:saying that|saying|that says|that)[,:]?\s+|,\s*|\s*:\s*)";
    internal static string Address(string raw) {
        string s=raw.Trim().TrimEnd('.');
        s=Regex.Replace(s,@"\s+(?:at the rate|at sign|at)\s+","@",I);
        s=Regex.Replace(s,@"\s+dot\s+",".",I);
        s=Regex.Replace(s,@"\s+underscore\s+","_",I);
        s=Regex.Replace(s,@"\s+(?:dash|hyphen)\s+","-",I);
        s=Regex.Replace(s,@"\s*([@.])\s*","$1");
        if(s.Length>254 || s.Contains("..") || s.Contains(".@") || s.StartsWith("."))return null;
        return Regex.IsMatch(s,@"\A[a-zA-Z0-9._+-]{1,64}@(?:[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?\.)+[a-zA-Z]{2,63}\z")?s:null;
    }
    static string Key(string n) {return Regex.Replace(n.Trim().ToLowerInvariant(),@"^my ","");}
    internal static Command Parse(string input) {
        string text=input.Trim();
        if(Regex.IsMatch(text,@"^(?:draft|write|compose|send) (?:a )?whatsapp message (?:saying|that says) .+$",I))return null;
        if(Regex.IsMatch(text,@"^whats ?app call\b",I))return null;
        var from=Regex.Match(text,@"^(?:show|open|find|check) (?:my )?(unread )?(?:emails?|mail) from (.+?)[.!?]*$",I);
        if(from.Success && !text.ToLowerInvariant().Contains("whatsapp")) {
            string raw=from.Groups[2].Value;
            if(Address(raw)==null && !ValidName(raw))return Help();
            return new Command(from.Groups[1].Success?"daily_msg_unread_from":"daily_msg_from",Address(raw)??Key(raw));
        }
        if(Regex.IsMatch(text,@"^(?:show|open|check) (?:my )?(?:unread (?:emails|mail)|gmail inbox|inbox|gmail)[.!?]*$",I))
            return new Command("daily_msg_inbox",Regex.IsMatch(text,@"\bunread\b",I)?"unread":"inbox");
        var remember=Regex.Match(text,@"^(?:remember|save) (?:that )?(?:the )?email(?: address)? (?:for|of) (?<person>.+?) (?:is|as) (?<address>.+)$",I);
        if(!remember.Success)remember=Regex.Match(text,@"^(?:remember|save) (?:that )?(?<person>.+?)'s email(?: address)? (?:is|as) (?<address>.+)$",I);
        if(remember.Success) {
            string who=Key(remember.Groups["person"].Value),addr=Address(remember.Groups["address"].Value);
            if(!ValidName(who) || addr==null)return Help();
            return new Command("daily_msg_save",who+"\n"+addr);
        }
        var forget=Regex.Match(text,@"^forget (?:the )?email(?: address)? (?:for|of) (.+?)[.!?]*$",I);
        if(forget.Success)return new Command("daily_msg_forget",Key(forget.Groups[1].Value));
        // Accept Gmail before or after the recipient, never inside the dictated body.
        const string viaGmail=@"(?: (?:on|via|through|using) (?<gmail>g ?mail))?";
        const string mailSubject=@"(?:[,.:]? (?:with (?:the )?)?subject(?: line)?(?: is)?[:,]? (?<subject>.+?))?";
        var mail=Regex.Match(text,@"^(?:(?:draft|send|compose|write) (?:an? )?)?(?:e-?mail|mail|(?<gmail>g ?mail))"+viaGmail+
            @" (?:to )?(?<to>.+?)"+viaGmail+mailSubject+@"(?:[.,] (?:saying that|saying|that says)[:,]? |"+Separator+@")(?<body>.+)$",I);
        if(mail.Success) {
            string raw=mail.Groups["to"].Value.Trim();
            string address=Address(raw);
            string subject=mail.Groups["subject"].Value.Trim(),body=mail.Groups["body"].Value.Trim();
            if((address==null && !ValidName(raw)) || subject.Length>120 || body.Length>500 || body.Length==0)return Help();
            bool gmail=mail.Groups["gmail"].Success;
            if(!gmail && address!=null && subject=="" && address.Length+body.Length<500)
                return new Command("daily_email",address+"\n"+body);
            return new Command(gmail?"daily_msg_gmail":"daily_msg_email",(address??Key(raw))+"\n"+subject+"\n"+body);
        }
        // Whisper can end a sentence after the service or command. Do not split initials in names.
        // Keep the question itself in the body. Only infer a boundary for a
        // question opening, not arbitrary text after the first word of a name.
        const string question=@"\s+(?=(?:when|where|how|what|why|who)\s+(?:(?:will|would|can|could|should|do|does|did|has|have|is|are|am|was|were)\s+|(?:i|we|you|they|he|she)\s+(?:am|are|is|will|can)\s+)\S)";
        const string messageSeparator=@"(?:"+Separator+"|"+question+")";
        const string boundary=@"(?:[.!?]+\s+(?:saying[,:]?\s+)?|"+messageSeparator+@")";
        const string service=@"(?:,? (?:on|through|via) whats ?app)";
        // Route symbol-only requests through the usual recipient and send guards.
        var mark=Regex.Match(text,@"^(?:send|draft) (?:just )?(?:a |one )?(?:question mark|\?)"+service+@"? to (?<to>"+Name+@"?)"+service+@"?[.!?]*$",I);
        const string request=@"(?:draft|write|compose|send) (?:a )?(?:whats ?app )?(?:message|text)"+service+@"? to ";
        var wa=Regex.Match(text,@"^(?:"+request+@"|(?:send|write) (?:a )?whats ?app to |(?:message|text|whats ?app) )(?<to>.+?)(?:"+service+boundary+"|"+messageSeparator+@")(?<body>.+)$",I);
        if(!wa.Success)wa=Regex.Match(text,@"^(?:send|write) (?<to>.+?) (?:a )?(?:whats ?app )?(?:message|text)"+boundary+@"(?<body>.+)$",I);
        // Only infer a trailing symbol when spoken explicitly. A final '?' can
        // be punctuation added by transcription to an incomplete request.
        const string spokenMark=@"(?:just )?(?:a |one )?question mark[.!?]*";
        if(!wa.Success && !mark.Success)
            mark=Regex.Match(text,@"^"+request+@"(?<to>"+Name+@"?)"+service+@"? "+spokenMark+"$",I);
        if(mark.Success || wa.Success) {
            string name=(mark.Success?mark:wa).Groups["to"].Value.Trim(),body=mark.Success?"?":wa.Groups["body"].Value.Trim();
            // Speech recognition can wrap the entire dictated message in quotation marks.
            if(body.Length>=2 && ((body[0]=='"' && body[body.Length-1]=='"') ||
                (body[0]=='\u201c' && body[body.Length-1]=='\u201d')))
                body=body.Substring(1,body.Length-2).Trim();
            if(Regex.IsMatch(body,"^"+spokenMark+"$",I))body="?";
            if(!ValidName(name) || body.Length==0 || body.Length>500 || Regex.IsMatch(name,@"\b(?:and|or)\b",I))return Help();
            // Only an explicit send verb in a named WhatsApp request authorizes submission.
            bool send=text.StartsWith("send ",StringComparison.OrdinalIgnoreCase);
            return new Command(send?"daily_msg_send":"daily_msg_chat",name+"\n"+body);
        }
        if(Regex.IsMatch(text,@"^(?:read|summari[sz]e|reply to|respond to)\b.*\b(?:emails?|gmail|mail|inbox|whats ?app)\b",I))
            return new Command("daily_msg_unavailable","");
        if(Regex.IsMatch(text,@"^(?:(?:draft|send|compose|write) (?:an? )?)?(?:gmail|e-?mail|mail|message|text|whats ?app message)\b|^send .+ (?:message|text|whats ?app)\b",I))
            return new Command("unconnected_action","");
        return null;
    }
    static bool ValidName(string value){return Regex.IsMatch(value,@"\A"+Name+@"\z");}
    static Command Help(){return new Command("daily_msg_help","");}
    internal static string Link(string address,string subject,string body,bool gmail) {
        if(address==null || Address(address)!=address || subject.Length>120 || body.Length>500 || Regex.IsMatch(subject+body,@"[\p{Cc}\u2028\u2029]"))return null;
        return (gmail?"https://mail.google.com/mail/?view=cm&fs=1&to="+Uri.EscapeDataString(address)+"&su=":"mailto:"+address+"?subject=")+Uri.EscapeDataString(subject)+"&body="+Uri.EscapeDataString(body);
    }
    static Dictionary<string,string> Load(string path) {
        if(!File.Exists(path))return new Dictionary<string,string>();
        byte[] bytes=ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser);
        return new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(Encoding.UTF8.GetString(bytes));
    }
    static void Save(string path,Dictionary<string,string> values) {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(values));
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            File.WriteAllBytes(temp,ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser));
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        } finally {if(File.Exists(temp))File.Delete(temp);}
    }
    internal static async Task<string> Run(Command c,string root,CancellationToken token,Action<string> open) {
        token.ThrowIfCancellationRequested();
        string[] parts=c.Value.Split('\n');
        string path=Path.Combine(root,"email-contacts.bin");
        try {
            if(c.Kind=="daily_msg_chat" || c.Kind=="daily_msg_send") {
                if(parts.Length!=2 || !ValidName(parts[0]))return "Please repeat the contact and message.";
                return await WhatsAppCalling.Message(parts[0],parts[1],c.Kind=="daily_msg_send",token);
            }
            if(c.Kind=="daily_msg_inbox") {
                open("https://mail.google.com/mail/"+(c.Value=="unread"?"#search/is%3Aunread":"#inbox"));
                return "I requested your "+(c.Value=="unread"?"unread messages":"inbox")+" in Gmail.";
            }
            if(c.Kind=="daily_msg_unavailable")return "I can't read that request. For Gmail, try check my unread emails.";
            if(c.Kind=="daily_msg_help")return "Check the recipient and use a message under 500 characters. Nothing was sent.";
            var contacts=Load(path);
            string name=parts[0];
            if(c.Kind=="daily_msg_save") {
                if(contacts.ContainsKey(name))return "That name already has an address. Forget it first to change it.";
                contacts.Add(name,parts[1]);Save(path,contacts);return "Saved the email address for "+name+" on this computer.";
            }
            if(c.Kind=="daily_msg_forget") {
                if(!contacts.Remove(name))return "No email address was saved for that name.";
                Save(path,contacts);return "Removed the saved email address for "+name+".";
            }
            string address=Address(name);
            if(address==null && !contacts.TryGetValue(name,out address))return "I don't have a saved address for "+name+". Say remember the email for "+name+" is, followed by the address.";
            if(c.Kind=="daily_msg_from" || c.Kind=="daily_msg_unread_from") {
                if(Address(address)!=address)return "Please check the saved address.";
                string search=(c.Kind=="daily_msg_unread_from"?"is:unread ":"")+"from:"+address;
                token.ThrowIfCancellationRequested();
                open("https://mail.google.com/mail/#search/"+Uri.EscapeDataString(search));
                return "I requested a sender search in Gmail.";
            }
            string link=Link(address,parts[1],parts[2],c.Kind=="daily_msg_gmail");
            if(link==null)return "Please check the address. Nothing was sent.";
            token.ThrowIfCancellationRequested();
            open(link);
            return "I requested an email draft. Check the account, recipient and message before pressing Send.";
        } catch(OperationCanceledException){throw;}
        catch(Exception){return "I couldn't prepare that request. Check the app and saved contact. Nothing was sent.";}
    }
}
