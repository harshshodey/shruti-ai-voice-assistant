using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal sealed class Inbox {
    const RegexOptions I=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Item=@"(?:(?:the )?(?:(first|second|third|fourth|fifth|[1-5]) (?:email|message|one)|(?:email|message) (?:number )?([1-5]|one|two|three|four|five))|it|that email)";
    static int Index(Match m) {
        string key=(m.Groups[1].Value+m.Groups[2].Value).ToLowerInvariant();
        if(key=="")return -1;
        return Array.IndexOf("first second third fourth fifth one two three four five 1 2 3 4 5".Split(' '),key)%5;
    }
    internal static Command Parse(string text) {
        var s=text.TrimEnd('.','?','!');
        if(Regex.IsMatch(s,@"^(?:check|read|summari[sz]e|list)(?: me)? (?:my |the )?(?:latest |recent |new )?(?:unread )?(?:emails?|e-mails?|inbox|gmail|mail)$",I))
            return new Command("inbox_list",Regex.IsMatch(s,@"\b(?:new|unread|check)\b",I)?"is:unread":"");
        if(Regex.IsMatch(s,@"^(?:check|read|summari[sz]e|list)(?: me)? (?:my |the )?important (?:unread )?(?:emails?|mail)$",I))
            return new Command("inbox_list","is:important is:unread");
        var m=Regex.Match(s,@"^(?:find|search(?: for)?|read|summari[sz]e) (?:my )?(unread )?(?:emails?|mail|gmail|inbox) (from|about|for|containing) (.+)$",I);
        if(m.Success) {
            string term=m.Groups[3].Value;
            if(!Regex.IsMatch(term,@"^[\p{L}\p{N}][\p{L}\p{N} .@_+'-]{0,99}$"))return new Command("inbox_help","");
            return new Command("inbox_list",(m.Groups[1].Success?"is:unread ":"")+(m.Groups[2].Value.Equals("from",StringComparison.OrdinalIgnoreCase)?"from:":"")+"\""+term+"\"");
        }
        m=Regex.Match(s,@"^(?:read|summari[sz]e) "+Item+"$",I);
        if(m.Success && !Regex.IsMatch(s,@" (?:it|(?:first|second|third|fourth|fifth) one)$",I))return new Command("inbox_preview",Index(m).ToString());
        m=Regex.Match(text,@"^(?:draft (?:a )?)?reply to "+Item+@"[, ]+saying[,: ]+(.+)$",I);
        if(m.Success)return new Command("inbox_reply",Index(m)+"\n"+m.Groups[3].Value);
        if(Regex.IsMatch(s,@"^(?:draft (?:a )?)?reply to "+Item+@"(?:\b|$)",I))return new Command("inbox_help","");
        return null;
    }

    internal sealed class Header {public string name{get;set;} public string value{get;set;}}
    internal sealed class Payload {public Header[] headers{get;set;}}
    internal sealed class Mail {
        public string id{get;set;}
        public string snippet{get;set;}
        public Payload payload{get;set;}
        internal string Field(string key) {
            var values=(payload==null?null:payload.headers)??new Header[0];
            var found=values.Where(h=>string.Equals(h.name,key,StringComparison.OrdinalIgnoreCase)).ToArray();
            return found.Length==0?"":found.Length==1?found[0].value??"":null;
        }
        internal string Preview(bool detail) {
            string sender=Field("From");
            try {var a=new MailAddress(sender);sender=a.DisplayName.Length>0?a.DisplayName:a.Address;}catch {sender="unknown sender";}
            return Clean(sender,48)+". "+Clean(Field("Subject"),90)+". "+(detail?Clean(snippet,240):"");
        }
        static string Clean(string s,int length) {
            string plain=Regex.Replace(WebUtility.HtmlDecode(s??""),@"https?://\S+|[\p{C}\s]+"," ",I).Trim();
            return plain.Length<=length?plain:plain.Substring(0,length)+"...";
        }
        internal string Draft(string account,string body) {
            string from=Field("From"),reply=Field("Reply-To"),subject=Field("Subject");
            if(string.IsNullOrWhiteSpace(from)||reply==null||subject==null||string.IsNullOrWhiteSpace(body)||body.Length>900||
                Regex.IsMatch(from+reply+subject+body,@"[\p{Cc}\p{Cf}]"))return null;
            try {
                var addresses=new MailAddressCollection();addresses.Add(from);
                if(addresses.Count!=1)return null;
                string to=addresses[0].Address;
                if(!Regex.IsMatch(to,@"^[\w.+-]+@[\w.-]+\.[a-z]{2,}$",I))return null;
                if(reply!="") {
                    addresses.Clear();addresses.Add(reply);
                    if(addresses.Count!=1||!string.Equals(to,addresses[0].Address,StringComparison.OrdinalIgnoreCase))return null;
                }
                if(!subject.StartsWith("Re:",StringComparison.OrdinalIgnoreCase))subject="Re: "+subject;
                string url="https://mail.google.com/mail/?authuser="+Uri.EscapeDataString(account)+"&view=cm&fs=1&to="+Uri.EscapeDataString(to)+"&su="+Uri.EscapeDataString(subject)+"&body="+Uri.EscapeDataString(body);
                return url.Length<2000?url:null;
            } catch(FormatException){return null;}
        }
    }
    sealed class Page {public Mail[] messages{get;set;}}
    static readonly HttpClient Http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){MaxResponseContentBufferSize=512000};
    static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Shruti");
    static Dictionary<string,string> Load(string file) {
        var data=ProtectedData.Unprotect(File.ReadAllBytes(Path.Combine(Root,file)),null,DataProtectionScope.CurrentUser);
        return new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(Encoding.UTF8.GetString(data));
    }
    static async Task<string> Get(string path,string bearer,CancellationToken ct) {
        using(var req=new HttpRequestMessage(HttpMethod.Get,"https://gmail.googleapis.com/gmail/v1/users/me/messages"+path)){
            req.Headers.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",bearer);
            using(var response=await Http.SendAsync(req,ct)){
                if(!response.IsSuccessStatusCode)throw new InvalidOperationException(((int)response.StatusCode).ToString());
                return await response.Content.ReadAsStringAsync();
            }
        }
    }
    internal static async Task<Mail[]> Fetch(string query,Func<string,Task<string>> read) {
        var json=new JavaScriptSerializer();
        var page=json.Deserialize<Page>(await read("?maxResults=5&q="+Uri.EscapeDataString("in:inbox "+query)));
        var list=new List<Mail>();
        foreach(var entry in (page.messages??new Mail[0]).Take(5)) {
            if(!Regex.IsMatch(entry.id,@"^[A-Za-z0-9_-]+$"))throw new FormatException();
            var mail=json.Deserialize<Mail>(await read("/"+entry.id+"?format=full&fields=id,snippet,payload(headers)"));
            if(mail.id!=entry.id)throw new FormatException();
            list.Add(mail);
        }
        return list.ToArray();
    }
    Mail[] recent=new Mail[0];
    int selected=-1;
    DateTime expires;
    string owner;
    internal string Use(Command command,string account,Action<string> open) {
        var snapshot=recent;
        if(account!=owner||DateTime.UtcNow>=expires||snapshot.Length==0)return "Ask me to check your unread emails first.";
        var parts=command.Value.Split(new[]{'\n'},2);
        int i=int.Parse(parts[0]);
        if(i<0)i=selected;
        if(i<0||i>=snapshot.Length)return "Please specify an email number from the last inbox results.";
        selected=i;
        if(command.Kind=="inbox_preview")return "Email "+(i+1)+" from "+snapshot[i].Preview(true);
        var url=snapshot[i].Draft(owner,parts[1]);
        if(url==null)return "I could not verify one reply address or the draft was too long. Open Gmail to reply manually.";
        open(url);
        return "I opened a Gmail compose link. Check the account, address and message before sending.";
    }
    internal string Results(Mail[] items,string account,bool details) {
        recent=items;owner=account;selected=recent.Length==1?0:-1;expires=DateTime.UtcNow.AddMinutes(5);
        Task.Delay(TimeSpan.FromMinutes(5)).ContinueWith(_=>{
            System.Threading.Interlocked.CompareExchange(ref recent,new Mail[0],items);
        },TaskScheduler.Default);
        if(items.Length==0)return "No matching emails in your inbox.";
        return "Here are the latest matches. "+string.Join(" ",items.Select((x,i)=>(i+1)+". "+x.Preview(details)));
    }
    internal async Task<string> Run(Command c,CancellationToken token) {
        if(c.Kind=="inbox_help")return "Try find emails from Alex, then draft a reply to the first email saying thank you.";
        if(c.Kind=="inbox_list")recent=new Mail[0];
        if(!File.Exists(Path.Combine(Root,"google-inbox.bin")))return "Run Connect Gmail in the Shruti folder to allow read only access.";
        using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(token)){
            timeout.CancelAfter(20000);
            var ct=timeout.Token;
            try {
                ct.ThrowIfCancellationRequested();
                var state=Load("google-inbox.bin");
                if(c.Kind!="inbox_list")return Use(c,state["account"],url=>Process.Start(url));
                var client=Load("google-desktop.bin");
                if(client["client_id"]!=state["client"])return "Please reconnect Gmail.";
                var fields=new Dictionary<string,string>{{"client_id",client["client_id"]},{"client_secret",client["client_secret"]},{"grant_type","refresh_token"},{"refresh_token",state["refresh"]}};
                using(var form=new FormUrlEncodedContent(fields))
                using(var response=await Http.PostAsync("https://oauth2.googleapis.com/token",form,ct)){
                    if(!response.IsSuccessStatusCode)return "Gmail sign in failed. Try reconnecting Gmail.";
                    var auth=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(await response.Content.ReadAsStringAsync());
                    var items=await Fetch(c.Value,path=>Get(path,(string)auth["access_token"],ct));
                    ct.ThrowIfCancellationRequested();
                    return Results(items,state["account"],true);
                }
            }catch(OperationCanceledException){token.ThrowIfCancellationRequested();return "Gmail took too long. Try again later.";}
            catch(InvalidOperationException ex){if(ex.Message=="403")return "Check Gmail API access and read permission.";return "Gmail request failed. Please try again later.";}
            catch(Exception){return "I could not finish that Gmail request. Check your connection and Gmail sign in.";}
        }
    }
}
