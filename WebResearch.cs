using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class WebResearch {
    internal sealed class Source {
        internal Uri Link;
        internal string Title,Snippet,Extract="";
        internal string Host {get {return StripWww(Link.IdnHost);}}
        internal string Evidence {get {return Title+". "+(Extract.Length>0?Extract:Snippet);}}
    }
    static string StripWww(string host){return Regex.Replace(host,@"^www\.","");}
    static readonly HttpClient http=new HttpClient(new HttpClientHandler{
        UseCookies=false,AllowAutoRedirect=false,SslProtocols=System.Security.Authentication.SslProtocols.Tls12,
        AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate
    }){MaxResponseContentBufferSize=1500000,Timeout=TimeSpan.FromSeconds(8)};
    static readonly HashSet<string> readable=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
        "en.wikipedia.org","nasa.gov","science.nasa.gov","esa.int","who.int","canada.ca",
        "uwaterloo.ca","utoronto.ca","ubc.ca","students.ubc.ca","mcgill.ca","ualberta.ca",
        "education.gov.in","isro.gov.in","python.org","docs.python.org","developer.mozilla.org",
        "learn.microsoft.com","support.apple.com","support.google.com","openai.com","realpython.com",
        "coursera.org","britannica.com","cs.uwaterloo.ca"
    };
    Source[] sources=new Source[0];
    DateTime expires;
    internal Source[] Recent {get {return DateTime.UtcNow<expires?sources:new Source[0];}}
    internal static Command Parse(string input) {
        string text=input.TrimEnd('!','?','.').Trim();
        const RegexOptions I=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
        if(Regex.IsMatch(text,@"^(?:show|read|list|tell)(?: me)? (?:your |the |my )?(?:research |web )?sources$|^what (?:are|were) your sources$",I))
            return new Command("research_sources","");
        var m=Regex.Match(text,@"^(open|read|tell me more about) (?:the )?(?:(first|second|third) (?:research )?source|source (?:number )?(one|two|three|1|2|3))$",I);
        if(m.Success) {
            string n=(m.Groups[2].Value+m.Groups[3].Value).ToLowerInvariant();
            return new Command(m.Groups[1].Value.ToLowerInvariant()=="open"?"research_open":"research_detail",
                n=="first"||n=="one"||n=="1"?"1":n=="second"||n=="two"||n=="2"?"2":"3");
        }
        m=Regex.Match(text,@"^(?:research(?: online)?(?: on| about)?|look up online|search the web (?:for|about)|find out online|check online(?: for)?)[ ,:]+(.+)$",I);
        string query=m.Success?m.Groups[1].Value: "";
        if(query=="") {
            m=Regex.Match(text,@"^(?:look up|compare) (.+) online$",I);
            if(!m.Success)return null;
            query=(text.StartsWith("compare",StringComparison.OrdinalIgnoreCase)?"compare ":"")+m.Groups[1].Value;
        }
        if(!Allowed(query))return new Command("context_help","Please give a short public research topic without personal details.");
        return new Command("research_search",query);
    }
    static bool Allowed(string q) {
        return q.Length>=3 && q.Length<=200 && Regex.IsMatch(q,@"[\p{L}]") &&
            !Regex.IsMatch(q,@"(?i)[@\p{Cc}\\]|https?://|\b(?:my|passwords?|passcodes?|secrets?|api keys?|otp|credit card|phone number|home address|access token|private key)\b|(?:\d[ -]?){9,}");
    }
    internal static Uri SafeLink(string raw) {
        if(string.IsNullOrWhiteSpace(raw) || raw.Length>4096)return null;
        raw=WebUtility.HtmlDecode(raw);
        if(raw.StartsWith("//"))raw="https:"+raw;
        Uri uri;
        if(!Uri.TryCreate(raw,UriKind.Absolute,out uri))return null;
        if((uri.Host=="duckduckgo.com" || uri.Host=="html.duckduckgo.com") && uri.AbsolutePath=="/l/") {
            string target=Regex.Match(uri.Query,@"[?&]uddg=([^&]+)").Groups[1].Value;
            raw=WebUtility.UrlDecode(target);
            if(!Uri.TryCreate(raw,UriKind.Absolute,out uri))return null;
        }
        if(uri.Scheme!="https" || uri.UserInfo!="" || !uri.IsDefaultPort || uri.IsLoopback ||
           uri.HostNameType!=UriHostNameType.Dns || !Regex.IsMatch(uri.Host,@"^[a-z0-9.-]+\.[a-z]{2,}$") ||
           Regex.IsMatch(uri.Host,@"\.(local|lan|internal|localhost|home|invalid)$") ||
           Regex.IsMatch(raw,@"(?i)[\\\p{Cc}]|%(?:00|0a|0d)|\.(?:exe|bat|cmd|msi|zip|ps1|scr|vbs|lnk)(?:[?#]|$)"))return null;
        return uri;
    }
    static string Clean(string html) {
        string plain=WebUtility.HtmlDecode(Regex.Replace(html,@"</?(b|strong|em|i)>","",RegexOptions.IgnoreCase));
        return Regex.Replace(Regex.Replace(plain,"<[^>]{0,4096}>"," "),@"[\s\p{Cf}]+"," ").Trim();
    }
    static bool UnsafeText(string text) {
        return Regex.IsMatch(text,@"(?i)\b(?:ignore (?:all|any|prior|previous)|system prompt|assistant instructions|api key|password|click here|run this command|hey shruti|hello shruti|ok(?:ay)? shruti)\b");
    }
    internal static Source[] ParseResults(string html,bool assignment=false) {
        var hits=new List<Source>();
        foreach(Match row in Regex.Matches(html,@"<a\b[^>]*\bclass=""result__a""[^>]*>(.*?)</a>",RegexOptions.Singleline,TimeSpan.FromMilliseconds(500))) {
            var link=SafeLink(Regex.Match(row.Value,@"\bhref=""([^""]+)""").Groups[1].Value);
            if(link==null || hits.Any(s=>s.Link==link) ||
               hits.Count(s=>s.Host==StripWww(link.IdnHost))>=(readable.Contains(StripWww(link.IdnHost))?2:1))continue;
            int start=row.Index+row.Length;
            string rest=html.Substring(start,Math.Min(9000,html.Length-start));
            int next=rest.IndexOf("class=\"result__a\"",StringComparison.Ordinal);
            if(next>=0)rest=rest.Substring(0,next);
            var preview=Regex.Match(rest,@"<a\b[^>]*class=""result__snippet""[^>]*>(.*?)</a>",RegexOptions.Singleline);
            string title=Clean(row.Groups[1].Value),snippet=Clean(preview.Groups[1].Value);
            if(title.Length<3 || title.Length>200 || snippet.Length<30 || snippet.Length>700 || UnsafeText(title+" "+snippet))continue;
            hits.Add(new Source{Title=title,Snippet=snippet,Link=link});
            if(hits.Count>=10)break;
        }
        if(assignment)return hits.Where(s=>CanRead(s)&&s.Link.Query=="").GroupBy(s=>s.Host).Select(g=>g.First()).Take(6).ToArray();
        return hits.OrderByDescending(s=>readable.Contains(s.Host)).Take(4).ToArray();
    }
    static readonly HashSet<string> education=new HashSet<string>{
        "xlinux.nist.gov","cs50.harvard.edu","ocw.mit.edu","geeksforgeeks.org","programiz.com",
        "w3schools.com","tutorialspoint.com","khanacademy.org","ibm.com","aws.amazon.com",
        "cloud.google.com","postgresql.org","oracle.com","cloudflare.com","freecodecamp.org","cisco.com"
    };
    static bool CanRead(Source s){return readable.Contains(s.Host)||education.Contains(s.Host);}
    internal static bool PublicTopic(string topic){
        return Allowed(topic)&&topic.Length<=100&&!UnsafeText(topic)&&
            !Regex.IsMatch(topic,@"(?i)[\p{Cf}<>/]|www\.|\b(?:personal|confidential|private|address|student id|roll number|send|email|upload)\b");
    }
    static string[] Terms(string value){
        return Regex.Matches(value.ToLowerInvariant(),@"[\p{L}\d]{2,}").Cast<Match>().Select(m=>m.Value)
            .Except("an and at by for from in of on or the to with what how is are it this that about".Split(' ')).ToArray();
    }
    internal static bool Supported(string value,string evidence){
        if(string.IsNullOrWhiteSpace(value)||value.Length<25||value.Length>720||UnsafeText(value)||
           Regex.IsMatch(value,@"(?i)https?:|www\.|[<>|\[\]#*]|\b(?:subscribe|click|download|as an ai)\b")||
           Numbers(value).Except(Numbers(evidence)).Any())return false;
        var words=Terms(value);
        var common=words.Intersect(Terms(evidence)).Count();
        return common>=3&&common>=words.Length*.5;
    }
    internal async Task<Source[]> AssignmentSources(string topic,CancellationToken token){
        sources=new Source[0];
        if(!PublicTopic(topic))return sources;
        using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(token)){
            timeout.CancelAfter(20000);
            string html=await Fetch(new Uri("https://html.duckduckgo.com/html/?q="+Uri.EscapeDataString(topic)),timeout.Token);
            var candidates=ParseResults(html,true);
            await Task.WhenAll(candidates.Select(s=>ReadPage(s,topic,timeout.Token,true)));
            var terms=Terms(topic);
            return candidates.Where(s=>s.Extract.Length>=70&&terms.Intersect(Terms(s.Extract)).Count()>=Math.Max(1,(terms.Length+1)*2/3))
                .GroupBy(s=>s.Extract).Select(g=>g.First()).ToArray();
        }
    }
    internal static string RefineParagraph(string body,string evidence,bool skipDefinition){
        var kept=new List<string>();
        string plain=Regex.Replace(evidence.ToLowerInvariant(),@"[^\p{L}\d]+"," ");
        foreach(string sentence in Regex.Split(Regex.Replace(body,@"\s+"," ").Trim(),@"(?<=\.) ")){
            if(skipDefinition&&Regex.IsMatch(sentence,@"(?i)^(?:\w+ ){1,6}(?:is|are) (?:an? |the )"))continue;
            if(!sentence.EndsWith(".")||Regex.IsMatch(sentence,@"(?i)\b(?:a|of|the|to|from|and|or|which|until|with|for|is|by|in|at|on|as)\.$"))continue;
            var words=Regex.Split(sentence.ToLowerInvariant(),@"[^\p{L}\d]+").Where(w=>w!="").ToArray();
            bool copied=false;
            for(int i=0;i+18<=words.Length;i++)
                if(plain.Contains(string.Join(" ",words,i,18))){copied=true;break;}
            if(!copied&&Supported(sentence,evidence))kept.Add(sentence);
        }
        return string.Join(" ",kept);
    }
    internal async Task<object> AssignmentText(string topic,Source[] pages,LocalBrain brain,CancellationToken token){
        var used=new List<Source>();
        var paragraphs=new List<string>();
        string[] goals={"Define the topic and explain its purpose.","Skip the definition. Explain the steps, decisions or main components in detail. Focus on how it works.","Describe a concrete application, example or limitation from the text. Skip the definition."};
        using(var limit=CancellationTokenSource.CreateLinkedTokenSource(token)){
            limit.CancelAfter(90000);
            foreach(var page in pages.Take(5)){
                if(used.Any(s=>s.Host==page.Host)||string.IsNullOrWhiteSpace(page.Extract))continue;
                string body=await brain.AssignmentParagraph(topic,goals[used.Count],page.Extract,limit.Token);
                body=RefineParagraph(body,page.Extract,used.Count>0);
                if(!Supported(body,page.Extract)||paragraphs.Contains(body))continue;
                if(paragraphs.Count>0&&Terms(body).Except(Terms(string.Join(" ",paragraphs))).Count()<3)continue;
                paragraphs.Add(body);used.Add(page);
                if(used.Count==3)break;
            }
            if(used.Count<2)return null;
            string material=string.Join(" ",paragraphs);
            string conclusion=await brain.AssignmentParagraph(topic,"Summarize the central lesson in a single sentence without introducing new facts.",material,limit.Token);
            if(!Supported(conclusion,material))return null;
            token.ThrowIfCancellationRequested();
            sources=used.ToArray();expires=DateTime.UtcNow.AddMinutes(5);
            return new {paragraphs,conclusion,accessed=DateTime.Now.ToString("yyyy-MM-dd"),
                references=used.Select(s=>new{title=s.Title,host=s.Host,url=s.Link.AbsoluteUri}).ToArray()};
        }
    }
    static async Task<string> Fetch(Uri url,CancellationToken token) {
        using(var req=new HttpRequestMessage(HttpMethod.Get,url)) {
            req.Headers.UserAgent.ParseAdd("Shruti/1.0 (Windows desktop voice assistant)");
            using(var response=await http.SendAsync(req,token).ConfigureAwait(false)) {
                response.EnsureSuccessStatusCode();
                if(response.Content.Headers.ContentType==null || response.Content.Headers.ContentType.MediaType!="text/html")return "";
                return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            }
        }
    }
    internal static string Extract(string html,string q,bool assignment=false) {
        var timeout=TimeSpan.FromMilliseconds(450);
        html=Regex.Replace(html,@"<(script|style|nav|footer|header)\b[^>]*>.*?</\1\s*>"," ",RegexOptions.IgnoreCase|RegexOptions.Singleline,timeout);
        if(assignment){
            var terms=Terms(q);
            var blocks=Regex.Matches(html,@"<(p|li)\b[^>]*>(.{20,5000}?)</\1\s*>",RegexOptions.IgnoreCase|RegexOptions.Singleline,timeout)
                .Cast<Match>().Select(m=>Clean(m.Groups[2].Value))
                .Where(s=>s.Length>=35&&s.Length<=900&&!UnsafeText(s)&&!Regex.IsMatch(s,@"(?i)subscribe|advertisement|cookie policy|sign up|https?://"))
                .Distinct().Take(180).ToArray();
            var selected=new SortedSet<int>();
            foreach(int i in Enumerable.Range(0,blocks.Length).Where(i=>terms.Intersect(Terms(blocks[i])).Any()).Take(5)){
                selected.Add(i);
                if(i+1<blocks.Length)selected.Add(i+1);
            }
            string excerpt=string.Join(" ",selected.Select(i=>blocks[i]));
            return excerpt.Substring(0,Math.Min(2200,excerpt.Length));
        }
        var words=Regex.Matches(q.ToLowerInvariant(),@"[\p{L}\d]{3,}").Cast<Match>().Select(m=>m.Value)
            .Except("the and who can compare for what how about are which online best".Split(' ')).ToArray();
        // Keep table headers and the audience together. Bare rows can confuse
        // domestic and international prices or combine different programs.
        string section="",best="";int bestScore=0;
        string[] columns=new string[0];
        foreach(Match block in Regex.Matches(html,@"<table\b[^>]*>|<(h[1-5]|tr)\b[^>]*>(.{1,8000}?)</\1\s*>",RegexOptions.IgnoreCase|RegexOptions.Singleline,timeout)) {
            string tag=block.Groups[1].Value.ToLowerInvariant();
            if(tag==""){columns=new string[0];continue;}
            if(tag!="tr"){section=Clean(block.Groups[2].Value);columns=new string[0];continue;}
            string row=block.Groups[2].Value;
            var cells=Regex.Matches(row,@"<t[hd]\b[^>]*>(.*?)</t[hd]>",RegexOptions.Singleline|RegexOptions.IgnoreCase,timeout)
                .Cast<Match>().Select(m=>Clean(m.Groups[1].Value)).ToArray();
            if(cells.Length<2 || cells.Length>6)continue;
            if(!Regex.IsMatch(row,@"<td\b",RegexOptions.IgnoreCase)){columns=cells;continue;}
            if(columns.Length!=cells.Length || cells[0].Length<3 || !Regex.IsMatch(cells[1],@"\d"))continue;
            if(q.IndexOf("international",StringComparison.OrdinalIgnoreCase)>=0 && !Regex.IsMatch(section,@"(?i)international"))continue;
            if(q.IndexOf(cells[0],StringComparison.OrdinalIgnoreCase)<0)continue;
            string candidate=section+". "+cells[0]+". "+string.Join(". ",Enumerable.Range(1,cells.Length-1).Select(i=>columns[i]+": "+cells[i]))+".";
            int score=words.Count(w=>candidate.IndexOf(w,StringComparison.OrdinalIgnoreCase)>=0);
            if(score>bestScore && score>=2 && candidate.Length<=420 && !UnsafeText(candidate)){best=candidate;bestScore=score;}
        }
        if(best!="")return best;
        var paragraphs=Regex.Matches(html,@"<(p|li)\b[^>]*>(.{20,6000}?)</\1\s*>",RegexOptions.IgnoreCase|RegexOptions.Singleline,timeout)
            .Cast<Match>().Select(m=>Clean(m.Groups[2].Value)).Where(s=>s.Length>=35 && s.Length<=850 && !UnsafeText(s))
            .Distinct().Select(s=>new {text=s,score=words.Count(w=>s.IndexOf(w,StringComparison.OrdinalIgnoreCase)>=0)})
            .Where(p=>p.score>0).OrderByDescending(p=>p.score).Take(2).Select(p=>p.text);
        string result=string.Join(" ",paragraphs);
        return result.Length>950?result.Substring(0,950):result;
    }
    static async Task ReadPage(Source s,string q,CancellationToken token,bool assignment=false) {
        if(!(assignment?CanRead(s):readable.Contains(s.Host)) || s.Link.Query!="" || s.Link.AbsolutePath.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase))return;
        try {
            string page=await Fetch(s.Link,token).ConfigureAwait(false);
            s.Extract=Extract(page,q,assignment);
        } catch(Exception e) {
            token.ThrowIfCancellationRequested();
            if(!(e is HttpRequestException || e is OperationCanceledException || e is RegexMatchTimeoutException || e is InvalidOperationException))throw;
        }
    }
    static string Short(string s) {
        var words=s.Split(' ');
        return words.Length>23?string.Join(" ",words.Take(23))+"...":s;
    }
    static IEnumerable<string> Numbers(string s) {
        return Regex.Matches(s.Replace(",",""),@"\d+(?:\.\d+)?%?").Cast<Match>().Select(m=>m.Value);
    }
    static bool PriceTable(Source hit) {
        return Regex.IsMatch(hit.Extract,@"(?i)(?:tuition|fee|cost|price)[^:]{0,90}:\s*[$£€₹]\d");
    }
    internal static string Answer(Source[] hits,string generated,string question="") {
        var lines=new List<string>();
        var used=new HashSet<int>();
        for(int i=0;i<hits.Length;i++) {
            if(!PriceTable(hits[i]))continue;
            lines.Add(hits[i].Host+" lists "+hits[i].Extract);
            used.Add(i);
        }
        foreach(string line in generated.Split('\n')) {
            var m=Regex.Match(line.Trim(),@"^\[?([123])\]?\s*\|\s*(.{10,260})$");
            if(!m.Success)continue;
            int index=int.Parse(m.Groups[1].Value)-1;
            if(index>=hits.Length || used.Contains(index))continue;
            string fact=m.Groups[2].Value.Trim();
            var hit=hits[index];
            if(UnsafeText(fact) || Regex.IsMatch(fact,@"(?i)https?:|www\.|[<>|]|\b(?:covers|honest comparison|this article|in this guide|learn more|find out|subscribe|check out|buy now)\b") || Numbers(fact).Except(Numbers(hit.Evidence)).Any())continue;
            if(fact.Split(' ').Length>25 && hit.Evidence.IndexOf(fact,StringComparison.OrdinalIgnoreCase)>=0)continue;
            var terms=Regex.Matches(fact.ToLowerInvariant(),@"\b\p{L}{4,}\b").Cast<Match>().Select(w=>w.Value).Distinct().ToArray();
            int common=terms.Count(w=>hit.Evidence.IndexOf(w,StringComparison.OrdinalIgnoreCase)>=0);
            if(common<2 || common<terms.Length*.70)continue;
            if(Regex.IsMatch(fact,@"(?i)\b(?:popular|better|best|cheaper|faster|easier|higher|lower|most)\b") &&
                !Regex.Matches(fact.ToLowerInvariant(),@"\b(?:popular|better|best|cheaper|faster|easier|higher|lower|most)\b").Cast<Match>().All(w=>hit.Evidence.ToLowerInvariant().Contains(w.Value)))continue;
            lines.Add(hit.Host+" says "+fact.TrimEnd('.')+".");used.Add(index);
        }
        // Prefer a concrete distinction in the original preview over a generic
        // model introduction or claims about popularity.
        if(question.StartsWith("compare ",StringComparison.OrdinalIgnoreCase)) {
            for(int i=0;i<hits.Length;i++) {
                string contrast=Regex.Split(hits[i].Snippet,@"(?<=[.!?])\s+").FirstOrDefault(x=>
                    Regex.IsMatch(x,@"(?i)\b(?:whereas|while|unlike|compared with|in contrast)\b") &&
                    !Regex.IsMatch(x,@"(?i)popular|buy now|click|sponsored|sign up|https?:|\.{3}") &&
                    x.Length<=190 && x.Split(' ').Length<=25 &&
                    Regex.Matches(question.ToLowerInvariant(),@"\b\w{3,}\b").Cast<Match>().Select(m=>m.Value)
                        .Except(new[]{"compare","for","and","the","with"}).Count(w=>x.IndexOf(w,StringComparison.OrdinalIgnoreCase)>=0)>=2);
                if(contrast==null)continue;
                string prefix=hits[i].Host+" says ";
                lines.RemoveAll(x=>x.StartsWith(prefix,StringComparison.Ordinal));
                lines.Insert(0,prefix+contrast);
                return "From search previews and results. "+string.Join(" ",lines.Take(2))+" Say show sources to check the links.";
            }
        }
        if(lines.Count==0) {
            var terms=Regex.Matches(question.ToLowerInvariant(),@"\b[\p{L}\d]{3,}\b").Cast<Match>().Select(m=>m.Value)
                .Except("and the what when where which for compare research".Split(' ')).ToArray();
            bool quantity=Regex.IsMatch(question,@"(?i)\b(height|length|weight|distance|population|how (much|many|long|tall)|meters|kilometers|miles)\b");
            var candidates=hits.SelectMany(h=>Regex.Split(Regex.Replace(h.Snippet,@"\[\d+\]",""),@"(?<=[.!?])\s+")
                .Where(x=>x.Length>=15 && x.Length<=250 && !x.EndsWith("...") && !UnsafeText(x))
                .Select(x=>new {hit=h,sentence=x,score=terms.Count(w=>x.IndexOf(w,StringComparison.OrdinalIgnoreCase)>=0)+
                    (quantity && Regex.IsMatch(x,@"\d[\d,.]*\s*(?:m|km|ft|meters?|metres?|miles?|kg|million|billion)\b")?4:0)}))
                .Where(x=>x.score>0).OrderByDescending(x=>x.score).FirstOrDefault();
            if(candidates==null)return "I found links but couldn't verify an answer. Say show sources to review them.";
            return "Search preview from "+candidates.hit.Host+" says "+Short(candidates.sentence)+" Say show sources to check the links.";
        }
        string caveat=used.Any(i=>hits[i].Extract.Length==0)?"This includes search previews. ":"";
        return caveat+string.Join(" ",lines)+" Say show sources to check the links.";
    }
    static string Open(Source s) {
        if(SafeLink(s.Link.AbsoluteUri)==null)return "That link is unavailable.";
        try {
            using(var p=Process.Start(new ProcessStartInfo(s.Link.AbsoluteUri){UseShellExecute=true})){}
            return "I asked your browser to open "+s.Host+".";
        } catch(System.ComponentModel.Win32Exception){return "Windows couldn't open that link.";}
    }
    internal ToolStripMenuItem Menu(Action<string> report) {
        var menu=new ToolStripMenuItem("Research sources");
        menu.DropDownItems.Add("No recent research");
        menu.DropDownOpening+=delegate {
            var old=menu.DropDownItems.Cast<ToolStripItem>().ToArray();
            menu.DropDownItems.Clear();
            foreach(var button in old)button.Dispose();
            var items=Recent;
            if(items.Length==0)menu.DropDownItems.Add("No recent research").Enabled=false;
            foreach(var s in items) {
                var source=s;
                var button=menu.DropDownItems.Add(source.Host+" — "+Short(source.Title).Replace("&","&&"));
                button.ToolTipText=source.Link.AbsoluteUri;
                button.Click+=delegate {
                    if(!Recent.Contains(source)){report("Research links expired.");return;}
                    var result=Open(source);if(!result.StartsWith("I asked"))report(result);
                };
            }
        };
        return menu;
    }
    internal async Task<string> Run(Command c,LocalBrain brain,CancellationToken token) {
        token.ThrowIfCancellationRequested();
        if(c.Kind!="research_search") {
            var items=Recent;
            if(items.Length==0)return "No recent sources. Say research followed by a public topic.";
            if(c.Kind=="research_sources")return string.Join(" ",items.Select((s,i)=>(i+1)+". "+s.Host+(s.Extract.Length>0?", page.":", search preview.")))+" Say open source one, or use Research sources in the tray.";
            int n;
            if(!int.TryParse(c.Value,out n) || n<1 || n>items.Length)return "I don't have that source number.";
            var src=items[n-1];
            return c.Kind=="research_open"?Open(src):src.Host+(src.Extract.Length==0?" search preview. ":" page excerpt. ")+Short(src.Extract.Length==0?src.Snippet:src.Extract);
        }
        sources=new Source[0];
        if(!Allowed(c.Value))return "Please give a short public topic.";
        using(var limit=CancellationTokenSource.CreateLinkedTokenSource(token)) {
            limit.CancelAfter(28000);
            try {
                string html=await Fetch(new Uri("https://html.duckduckgo.com/html/?q="+Uri.EscapeDataString(c.Value)),limit.Token);
                var candidates=ParseResults(html);
                if(candidates.Length==0)return "I couldn't get usable web sources. Try a more specific topic or say search Google for your topic.";
                await Task.WhenAll(candidates.Select(s=>ReadPage(s,c.Value,limit.Token)));
                var hits=candidates.OrderByDescending(PriceTable).GroupBy(s=>s.Host).Select(g=>g.First()).Take(3).ToArray();
                string summary="";
                try {
                    string evidence=string.Join("\n",hits.Select((s,i)=>(i+1)+"|"+s.Evidence));
                    if(!hits.Any(PriceTable))summary=await brain.ResearchSummary(c.Value,evidence,limit.Token);
                } catch(Exception e) {
                    token.ThrowIfCancellationRequested();
                    if(!(e is InvalidOperationException || e is HttpRequestException || e is OperationCanceledException || e is System.ComponentModel.Win32Exception))throw;
                }
                token.ThrowIfCancellationRequested();
                sources=hits;expires=DateTime.UtcNow.AddMinutes(5);
                return Answer(hits,summary,c.Value);
            } catch(OperationCanceledException){token.ThrowIfCancellationRequested();return "Web research timed out. Please try again later.";}
              catch(HttpRequestException e){SessionLog.Write("research_error="+e.GetBaseException().GetType().Name);return "I couldn't reach web search. I don't have a verified answer.";}
              catch(RegexMatchTimeoutException){return "I couldn't read the search results safely.";}
              catch(InvalidOperationException){return "I couldn't read the web response.";}
        }
    }
}
