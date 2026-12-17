using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
// Resolve Windows media APIs at runtime so older machines can still use other skills.

internal static class Everyday {
    internal static Command Parse(string input) {
        string text=input.TrimEnd('.','!','?');
        switch(text.ToLowerInvariant()) {
            case "pause music":case "pause the music":case "pause playback":case "pause song":case "pause the song":case "stop the music":case "stop music":return new Command("daily_media","pause");
            case "resume music":case "resume the music":case "resume playback":case "resume the song":case "resume song":case "continue playing":return new Command("daily_media","play");
            case "next track":case "next song":case "skip song":case "skip this song":case "skip this track":case "play the next song":case "play next song":case "play next track":return new Command("daily_media","next");
            case "previous track":case "previous song":case "play previous song":case "play the previous song":case "play previous track":return new Command("daily_media","previous");
            case "what's playing":case "what is playing":case "what song is playing":case "what song is this":case "what's playing now":return new Command("daily_media","status");
            case "read the news":case "latest news":case "what's the latest news":case "read the headlines":return new Command("daily_news","");
            case "offline briefing":case "offline daily briefing":case "give me an offline briefing":
            case "give me my offline briefing":case "give me my daily briefing offline":return new Command("daily_morning","offline");
            case "morning briefing":case "start my morning briefing":case "daily briefing":case "my daily briefing":
            case "give me my daily briefing":case "give me my morning briefing":case "start my daily briefing":
            case "what's my daily briefing":case "my morning briefing":return new Command("daily_morning","");
        }
        var news=ParseNews(text);
        if(news!=null)return news;
        var maps=ParseMaps(text);
        if(maps!=null)return maps;
        var m=Regex.Match(input,@"^(?:draft|write|compose|send) (?:a )?whatsapp message (?:saying|that says) (.+)$",RegexOptions.IgnoreCase);
        if(m.Success)return new Command("daily_whatsapp",m.Groups[1].Value);
        m=Regex.Match(input,@"^(?:draft|write|compose|send) (?:an )?email to ([a-z0-9._+-]+@[a-z0-9.-]+\.[a-z]{2,}) (?:saying|that says) (.+)$",RegexOptions.IgnoreCase);
        if(m.Success)return new Command("daily_email",m.Groups[1].Value+"\n"+m.Groups[2].Value);
        return null;
    }
    internal static string TravelMode(string word) {
        switch(word.ToLowerInvariant()) {
            case "drive":case "driving":case "car":return "driving";
            case "walk":case "walking":case "foot":return "walking";
            case "cycle":case "cycling":case "bicycle":case "bicycling":return "bicycling";
            case "two-wheeler":case "two wheeler":case "motorcycle":case "scooter":return "two-wheeler";
            case "bus":case "train":case "transit":case "public transport":return "transit";
            default:return "";
        }
    }
    static Command ParseMaps(string text) {
        const RegexOptions flags=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
        if(text.Length>500 || Regex.IsMatch(text,@"[\p{Cc}]"))return null;
        const string lead=@"^(?:(?:show me|give me|get me|get|show) )?";
        var route=Regex.Match(text,lead+@"(?:(?<mode>driving|walking|cycling|bicycling|public transport|transit|two[- ]wheeler) )?(?:directions|a route|the route|route|navigate|take me|traffic|check traffic|travel time|how long (?:will|does|would) it take(?: me)?(?: to (?:get|go|travel|(?<verb>drive|walk|cycle)))?)(?: from (?<origin>.+?))? to (?<dest>.+?)(?: (?:by|via|on) (?<end>car|foot|bus|train|bicycle|motorcycle|scooter|two[- ]wheeler|public transport|transit))?$",flags);
        if(route.Success) {
            string from=route.Groups["origin"].Value.Trim(),to=route.Groups["dest"].Value.Trim();
            if(Regex.IsMatch(from,@"^(?:here|my location|my current location|current location)$",flags))from="";
            string[] modes=new[]{"mode","verb","end"}.Select(k=>TravelMode(route.Groups[k].Value)).Where(v=>v!="").Distinct().ToArray();
            if(modes.Length>1)return new Command("daily_maps_help","");
            string mode=modes.FirstOrDefault()??"";
            if(mode=="" && Regex.IsMatch(text,@"^(?:show me |check )?traffic ",flags))mode="driving";
            return new Command("daily_maps",from=="" && mode==""?to:from+"\n"+to+"\n"+mode);
        }
        var city=Regex.Match(text,@"^(?:find|show me|look for|search for) ((?:restaurants?|cafes?|coffee shops?|hotels?|hospitals?|pharmacies|pharmacy|petrol pumps?|petrol stations?|ATMs?|parks?|bus stops?|railway stations?) in .+)$",flags);
        if(city.Success)return new Command("daily_places",city.Groups[1].Value);
        var place=Regex.Match(text,@"^(?:(?:find|show me|search for|look for|where is|where's|where are) )?(?:the |a |an )?(?:nearby|nearest|closest) (.+)$",flags);
        if(place.Success) {
            string term=place.Groups[1].Value;
            return new Command("daily_places",term+(Regex.IsMatch(term,@"\b(?:in|near|around) .+",flags)?"":" near me"));
        }
        place=Regex.Match(text,@"^(?:(?:find|show me|search for|look for|where is|where's|where are) (.+? (?:near|around) .+)|([\p{L}0-9 &'-]{1,55} near me)|(?:find|show me|search for|look for) (.+?) on (?:google )?maps|(?:search|open) (?:google )?maps for (.+))$",flags);
        if(!place.Success || Regex.IsMatch(text,@"^(?:send|email|message|remind|call|play|set|don't|do not|note|remember|add|schedule|what|how|is|are)\b",flags))return null;
        return new Command("daily_places",place.Groups.Cast<Group>().Skip(1).First(g=>g.Success).Value);
    }
    internal static string Address(Command c) {
        if(c.Value.Length>500)return null;
        if(c.Kind=="daily_maps" || c.Kind=="daily_places") {
            string link;
            if(c.Kind=="daily_places")link="https://www.google.com/maps/search/?api=1&query="+Uri.EscapeDataString(c.Value);
            else {
                var parts=c.Value.Split('\n');
                if(parts.Length==1)parts=new[]{"",c.Value,""};
                if(parts.Length!=3 || string.IsNullOrWhiteSpace(parts[1]) || TravelMode(parts[2])!=parts[2])return null;
                link="https://www.google.com/maps/dir/?api=1&destination="+Uri.EscapeDataString(parts[1])+
                    (parts[0]==""?"":"&origin="+Uri.EscapeDataString(parts[0]))+(parts[2]==""?"":"&travelmode="+parts[2]);
            }
            return link.Length<=2048?link:null;
        }
        if(c.Kind=="daily_whatsapp")return "https://wa.me/?text="+Uri.EscapeDataString(c.Value);
        if(c.Kind=="daily_email") {
            var pair=c.Value.Split('\n');
            if(pair.Length==2 && Regex.IsMatch(pair[0],@"^[a-zA-Z0-9._+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}$"))
                return "mailto:"+pair[0]+"?body="+Uri.EscapeDataString(pair[1]);
        }
        return null;
    }
    internal static async Task<object> AwaitWindows(object operation,Type result,CancellationToken token) {
        var method=typeof(WindowsRuntimeSystemExtensions).GetMethods().Single(m=>m.Name=="AsTask" && m.IsGenericMethodDefinition && m.GetGenericArguments().Length==1 && m.GetParameters().Length==2 && m.GetParameters()[0].ParameterType.Name=="IAsyncOperation`1" && m.GetParameters()[1].ParameterType==typeof(CancellationToken));
        var task=(Task)method.MakeGenericMethod(result).Invoke(null,new object[]{operation,token});
        await task.ConfigureAwait(false);
        return task.GetType().GetProperty("Result").GetValue(task);
    }
    static string Property(object target,Type type,string name) {
        return Convert.ToString(type.GetProperty(name).GetValue(target));
    }
    static string State(object player,Type type) {
        var info=type.GetMethod("GetPlaybackInfo");
        return Property(info.Invoke(player,null),info.ReturnType,"PlaybackStatus");
    }
    static async Task<string> Track(object player,Type type,CancellationToken token) {
        var method=type.GetMethod("TryGetMediaPropertiesAsync");
        var result=method.ReturnType.GetGenericArguments()[0];
        var metadata=await AwaitWindows(method.Invoke(player,null),result,token);
        string title=Property(metadata,result,"Title"),artist=Property(metadata,result,"Artist");
        if(String.IsNullOrWhiteSpace(title))return "";
        string label=title+(String.IsNullOrWhiteSpace(artist)?"":" by "+artist);
        return Regex.Replace(label.Substring(0,Math.Min(140,label.Length)),@"\s+"," ");
    }
    internal static async Task<string> Media(string action,CancellationToken token) {
        using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(token)) {
            timeout.CancelAfter(5000);
            try {
                var type=Type.GetType("Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager, Windows.Media.Control, ContentType=WindowsRuntime",true);
                var manager=await AwaitWindows(type.GetMethod("RequestAsync").Invoke(null,null),type,timeout.Token);
                var current=type.GetMethod("GetCurrentSession");
                var player=current.Invoke(manager,null);
                if(action=="probe")return player==null?"No player":"Player found";
                if(player==null)return "No active Windows player. Start a song first.";
                timeout.Token.ThrowIfCancellationRequested();
                var session=current.ReturnType;
                string state=State(player,session);
                if(action=="status") {
                    string label=await Track(player,session,timeout.Token);
                    return state+(label.Length>0?" "+label:"")+".";
                }
                string target=action=="pause"?"Paused":action=="play"?"Playing":null;
                if(state==target)return target+".";
                string before=target==null?await Track(player,session,timeout.Token):"";
                string method;
                switch(action) {
                    case "pause":method="TryPauseAsync";break;
                    case "play":method="TryPlayAsync";break;
                    case "next":method="TrySkipNextAsync";break;
                    case "previous":method="TrySkipPreviousAsync";break;
                    default:return "Unknown playback control.";
                }
                bool ok=(bool)await AwaitWindows(current.ReturnType.GetMethod(method).Invoke(player,null),typeof(bool),timeout.Token);
                if(!ok)return "The player declined "+action+".";
                for(int i=0;i<14;i++) {
                    await Task.Delay(200,timeout.Token);
                    state=State(player,session);
                    if(target!=null && state==target)return state+".";
                    if(target==null && before.Length>0 && state=="Playing") {
                        string after=await Track(player,session,timeout.Token);
                        if(after.Length>0 && before!=after)return "Playing "+after+".";
                    }
                }
                return "I sent "+action+", but couldn't verify the change.";
            } catch(OperationCanceledException){token.ThrowIfCancellationRequested();return "The player didn't respond in time.";}
            catch(Exception ex){token.ThrowIfCancellationRequested();if(action=="probe")return ex.GetBaseException().GetType().Name;return "Windows couldn't control that player.";}
        }
    }
    static readonly HttpClient Client=new HttpClient(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(8),MaxResponseContentBufferSize=2000000};
    static Command ParseNews(string text) {
        const RegexOptions flags=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
        var follow=Regex.Match(text,@"^(?<verb>open|read|repeat|tell me more about|give me details about) (?:the )?(?<n>first|second|third|1st|2nd|3rd|1|2|3) (?:headline|story|news item|article)$",flags);
        if(follow.Success) {
            string n=follow.Groups["n"].Value.ToLowerInvariant();
            return new Command(follow.Groups["verb"].Value.ToLowerInvariant()=="open"?"daily_news_open":"daily_news_more",
                n=="first"||n.StartsWith("1")?"1":n=="second"||n.StartsWith("2")?"2":"3");
        }
        if(text.Length>145)return null;
        const string topic=@"(?<topic>[\p{L}\p{N}][\p{L}\p{N} .&'-]{0,59}?)";
        const string start=@"^(?:(?:tell me|read(?: me)?|give me|show me|what['’]s|what is|what are) )?(?:the )?(?:(?:latest|today['’]s|top|recent) )?";
        const string end=@"(?: today| right now)?$";
        var hit=Regex.Match(text,@"^what(?:['’]s| is) happening in "+topic+end,flags);
        if(!hit.Success)hit=Regex.Match(text,start+@"(?:news|headlines)(?: (?:about|in|from|on|for) "+topic+@")?"+end,flags);
        if(!hit.Success)hit=Regex.Match(text,start+topic+@" (?:news|headlines)"+end,flags);
        if(!hit.Success)hit=Regex.Match(text,start+@"(?<topic>cricket|sports|football|technology|business|IPL) updates"+end,flags);
        if(!hit.Success)return null;
        string query=hit.Groups["topic"].Value.Trim();
        if(Regex.IsMatch(query,@"\b(?:send|message|email|draft|call|remind|play|cancel|forget|remember|stop|don['’]t|not|my|timer|alarm|delete|add|note|open|search|set|schedule|save)\b",flags))return null;
        return new Command("daily_news",query.Equals("India",StringComparison.OrdinalIgnoreCase)?"":query);
    }
    class Story {
        public string Title,Link,Related;
        public DateTimeOffset Published;
    }
    static Story[] recent=new Story[0];
    static DateTimeOffset expires;
    static string Clean(string s) {
        return Regex.Replace(System.Net.WebUtility.HtmlDecode(s??""),@"\s+"," ").Trim();
    }
    internal static string Headlines(string xml,string topic="",bool requireDate=false) {
        var doc=new XmlDocument{XmlResolver=null};
        using(var reader=XmlReader.Create(new StringReader(xml),new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=2000000}))doc.Load(reader);
        var now=DateTimeOffset.UtcNow;
        var items=new System.Collections.Generic.List<Story>();
        foreach(XmlElement item in doc.SelectNodes("/rss/channel/item")) {
            string title=Clean(Field(item,"title"));
            if(title.Length==0 || title.Length>300 || items.Any(x=>x.Title.Equals(title,StringComparison.OrdinalIgnoreCase)))continue;
            DateTimeOffset published;
            bool dated=DateTimeOffset.TryParse(Field(item,"pubDate"),System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.AssumeUniversal,out published);
            if((!dated && requireDate) || (dated && (published<now.AddDays(-1) || published>now.AddMinutes(5))))continue;
            string link=Field(item,"link");
            if(!Regex.IsMatch(link,@"\Ahttps://news\.google\.com/rss/articles/[a-zA-Z0-9_-]+(?:\?[a-zA-Z0-9_=&%-]+)?\z"))link=null;
            string related=null;
            foreach(Match a in Regex.Matches(Field(item,"description"),@"<a [^>]{1,4096}>([^<]{12,240})</a>",RegexOptions.IgnoreCase)) {
                string other=Clean(a.Groups[1].Value);
                if(!title.StartsWith(other,StringComparison.OrdinalIgnoreCase) && other.IndexOf("full coverage",StringComparison.OrdinalIgnoreCase)<0){related=other;break;}
            }
            items.Add(new Story{Title=title,Published=published,Link=link,Related=related});
            if(items.Count==3)break;
        }
        recent=items.ToArray();
        expires=now.AddMinutes(10);
        if(items.Count==0)return "I couldn't find recent headlines for "+(topic==""?"India":topic)+".";
        return (topic==""?"India":topic)+" headlines from Google News. "+string.Join(" ",items.Select((s,i)=>(i+1)+". "+s.Title+"."));
    }
    static string Field(XmlElement item,string key) {return item[key]==null?"":item[key].InnerText;}
    internal static string NewsDetail(Command c,Action<string> open) {
        int n;
        if(DateTimeOffset.UtcNow>=expires || recent.Length==0)return "Ask me for the latest news first.";
        if(!int.TryParse(c.Value,out n) || n<1 || n>recent.Length)return recent.Length==1?"I only found one headline.":"I only found two headlines.";
        var story=recent[n-1];
        if(c.Kind=="daily_news_open") {
            if(story.Link==null)return "I don't have a verified Google News link for that story.";
            try {open(story.Link);return "I asked your browser to open the story.";}
            catch(System.ComponentModel.Win32Exception){return "Windows couldn't open the article.";}
        }
        string time=story.Published==DateTimeOffset.MinValue?"":" Published "+story.Published.ToLocalTime().ToString("d MMMM 'at' h:mm tt",System.Globalization.CultureInfo.InvariantCulture)+".";
        return story.Title+"."+time+(story.Related==null?" I only have the headline.":" Related coverage says, "+story.Related+".")+
            (story.Link==null?"":" Say open the "+new[]{"first","second","third"}[n-1]+" story to read it.");
    }
    internal static async Task<string> Run(Command c,string root,CancellationToken token) {
        token.ThrowIfCancellationRequested();
        if(c.Kind=="daily_media")return await Media(c.Value,token);
        if(c.Kind=="daily_news_open" || c.Kind=="daily_news_more")
            return NewsDetail(c,urlToOpen=>{using(var process=Process.Start(new ProcessStartInfo(urlToOpen){UseShellExecute=true})){}});
        if(c.Kind=="daily_news" || c.Kind=="daily_morning") {
            recent=new Story[0];
            string topic=c.Kind=="daily_news"?c.Value:"";
            string feed="https://news.google.com/rss"+(topic==""?"?":"/search?q="+Uri.EscapeDataString(topic+" when:1d")+"&")+"hl=en-IN&gl=IN&ceid=IN:en";
            var now=DateTime.Now;
            string first=c.Kind=="daily_morning"?"Today is "+now.ToString("dddd, d MMMM")+". "+Organizer.Run(new Command("calendar_list","today"),root,now)+" ":"";
            try {
                using(var response=await Client.GetAsync(feed,token)) {
                    if(!response.IsSuccessStatusCode)return first+"News unavailable, HTTP "+(int)response.StatusCode+".";
                    var xml=await response.Content.ReadAsStringAsync();
                    token.ThrowIfCancellationRequested();
                    return first+Headlines(xml,topic,true);
                }
            } catch(OperationCanceledException){token.ThrowIfCancellationRequested();return first+"News took too long.";}
            catch(HttpRequestException){return first+"I couldn't reach Google News.";}
            catch(XmlException){return first+"I couldn't read the news feed.";}
        }
        if(c.Kind=="daily_maps_help")return "Please choose one way to travel, such as walking or driving.";
        string url=Address(c);
        if(url==null)return "Please use a shorter destination or draft and check the address.";
        try {
            using(var process=Process.Start(new ProcessStartInfo(url){UseShellExecute=true})){}
            if(c.Kind=="daily_places")return "I requested a Google Maps search for "+c.Value+".";
            if(c.Kind=="daily_maps")return "I requested directions to "+(c.Value.Contains("\n")?c.Value.Split('\n')[1]:c.Value)+". Check Google Maps for the route and estimated time.";
            return c.Kind=="daily_email"?"I requested an email draft. Review and send it in your mail app.":"I requested a WhatsApp draft. Choose a recipient and send it yourself.";
        }catch(System.ComponentModel.Win32Exception){return "Windows couldn't open the app. Nothing was sent.";}
    }
}
