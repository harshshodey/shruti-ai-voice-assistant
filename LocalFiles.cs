using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

internal sealed class LocalFiles {
    static readonly string[] Allowed={".pdf",".txt",".docx",".xlsx",".pptx",".png",".jpg",".jpeg"};
    const string Types=@"pdfs?|documents?|files?|notes|spreadsheets?|presentations?|photos?|images?|pictures?|word documents?|text files?|excel files?";
    static string Words(string s) {
        return Regex.Replace(s.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim();
    }
    internal static Command Parse(string input) {
        string s=Regex.Replace(input.ToLowerInvariant().TrimEnd('.','!','?'),@"[, ]+please$","");
        s=Regex.Replace(s,@"\bp[. ]*d[. ]*f\b","pdf");
        var m=Regex.Match(s,@"^(open|find|locate|show|search for)(?: me)? (?:my |the |a )?(.+)$");
        if(!m.Success)return null;
        string query=m.Groups[2].Value;
        if(m.Groups[1].Value!="open")
            query=Regex.Replace(query,@"^(?:past |previous year )?(b[. ]*c[. ]*a|n[. ]*i[. ]*[mn][. ]*[cs][. ]*e[. ]*t) (?:past |previous year |question |exam )*papers(?= in |$)",x=>x.Groups[1].Value.StartsWith("b")?"bca pdfs":"nimcet pdfs");
        if(Regex.IsMatch(query,@"\b(?:online|on google|on the web|in gmail|on youtube|on whatsapp)\b"))return null;
        var folder=Regex.Match(query,@" (?:in|from|on) (?:my |the )?(downloads|documents|desktop|pictures)(?: folder)?$");
        string scope=folder.Groups[1].Value;
        if(folder.Success)query=query.Substring(0,folder.Index);
        bool latest=Regex.IsMatch(query,@"^(?:most recent|newest|latest|last) ");
        query=Regex.Replace(query,@"^(?:most recent|newest|latest|last) ","");
        if(query.StartsWith("downloaded ")){scope="downloads";query=query.Substring(11);}
        if(Regex.IsMatch(query,@"^(?:[\p{L}\p{N} ]+ )?assignment$"))
            query=Regex.Replace(query,@"\bb[. ]*c[. ]*a\b","bca")+" file";
        var type=Regex.Match(query,@"^("+Types+@") (?:named|called|about|containing|for) (.+)$");
        string term,category;
        if(type.Success){category=type.Groups[1].Value;term=type.Groups[2].Value;}
        else {
            type=Regex.Match(query,@"^(?:(.+?)[ .])?("+Types+@")$");
            if(!type.Success && scope=="")return null;
            category=type.Success?type.Groups[2].Value:"file";
            term=type.Success?type.Groups[1].Value:query;
        }
        if(category=="notes" && term=="" && !latest && scope=="")return null;
        if(Regex.IsMatch(term,@"[\\/:*?""<>|]|\.\.") || term.Length>120)return new Command("files_help","");
        return new Command("files_search",string.Join("\n",m.Groups[1].Value,scope,category,Words(term),latest?"latest":""));
    }
    internal static Command Choose(string text,TaskContext.Item item) {
        var m=Regex.Match(text,@"^open (?:the )?(?:(first|second|third) (?:file|one|result)|file (?:number )?(one|two|three|1|2|3)|it|that file)$");
        if(!m.Success)return null;
        string n=m.Groups[1].Value+m.Groups[2].Value;
        return new Command("files_pick",n==""?"0":n=="first"||n=="one"||n=="1"?"1":n=="second"||n=="two"||n=="2"?"2":"3"){Expected=item};
    }
    static bool Accept(string category,string ext) {
        if(!Allowed.Contains(ext))return false;
        if(category.StartsWith("pdf"))return ext==".pdf";
        if(category.StartsWith("word"))return ext==".docx";
        if(category.StartsWith("text"))return ext==".txt";
        if(category.StartsWith("spreadsheet")||category.StartsWith("excel"))return ext==".xlsx";
        if(category.StartsWith("presentation"))return ext==".pptx";
        bool picture=ext==".jpg"||ext==".jpeg"||ext==".png";
        if(Regex.IsMatch(category,"^(?:photo|image|picture)"))return picture;
        return category.StartsWith("file")||!picture;
    }
    internal static Dictionary<string,string> Folders() {
        var roots=new Dictionary<string,string>{
            {"downloads",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads")},
            {"desktop",Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)},
            {"documents",Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)},
            {"pictures",Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)}
        };
        try {
            var download=Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders","{374DE290-123F-4565-9164-39C4925E467B}",null) as string;
            if(!string.IsNullOrWhiteSpace(download))roots["downloads"]=Environment.ExpandEnvironmentVariables(download);
        }catch(System.Security.SecurityException){}
        return roots;
    }
    sealed class Hit {
        internal string PathName,Label;
        internal DateTime Modified,Created;
        internal long Size;
    }
    sealed class Matches {
        internal List<Hit> Hits=new List<Hit>();
        internal bool Partial;
    }
    readonly Dictionary<string,string> roots;
    readonly Action<string> launch;
    Hit[] choices=new Hit[0];
    TaskContext.Item current;
    internal LocalFiles(Dictionary<string,string> folders=null,Action<string> open=null) {
        roots=folders??Folders();
        launch=open??(path=>{using(var p=Process.Start(new ProcessStartInfo(path){UseShellExecute=true,Verb="open"})){}});
    }
    static bool Safe(FileSystemInfo item) {
        return (item.Attributes & (FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReparsePoint|FileAttributes.Offline))==0
            && !item.Name.StartsWith(".") && !item.Name.StartsWith("~") && !Regex.IsMatch(item.Name,@"[\p{Cf}\p{Cc}]");
    }
    static bool Local(string root) {
        return !string.IsNullOrEmpty(root) && Regex.IsMatch(root,@"^[a-zA-Z]:\\") && new DriveInfo(Path.GetPathRoot(root)).DriveType==DriveType.Fixed;
    }
    Matches Scan(string[] q,CancellationToken token) {
        var result=new Matches();
        var clock=Stopwatch.StartNew();
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var words=q[3].Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
        int budget=50000;
        var queue=new Queue<Tuple<string,DirectoryInfo>>();
        foreach(var pair in roots)if((q[1]==""||pair.Key==q[1]) && Local(pair.Value) && Directory.Exists(pair.Value))
            queue.Enqueue(Tuple.Create(pair.Key,new DirectoryInfo(pair.Value)));
        if(queue.Count==0)result.Partial=true;
        while(queue.Count>0) {
            var entry=queue.Dequeue();var dir=entry.Item2;
            try {
                if(!seen.Add(dir.FullName)||!Safe(dir))continue;
                foreach(var f in dir.EnumerateFileSystemInfos()) {
                    token.ThrowIfCancellationRequested();
                    if(--budget<0 || clock.ElapsedMilliseconds>4500){result.Partial=true;return result;}
                    if(!Safe(f))continue;
                    if(f is DirectoryInfo) {
                        if(!Regex.IsMatch(f.Name,@"^(?:node_modules|__pycache__|obj|bin|venv|runtime|packages)$",RegexOptions.IgnoreCase))
                            queue.Enqueue(Tuple.Create(entry.Item1,(DirectoryInfo)f));
                        continue;
                    }
                    if(!Accept(q[2],f.Extension.ToLowerInvariant()))continue;
                    string title=Words(Path.GetFileNameWithoutExtension(f.Name));
                    if(!words.All(w=>(" "+title+" ").Contains(" "+w+" ")))continue;
                    var file=(FileInfo)f;
                    result.Hits.Add(new Hit{PathName=f.FullName,Label=f.Name+" in "+(dir.FullName==roots[entry.Item1]?entry.Item1:dir.Name),
                        Modified=f.LastWriteTimeUtc,Created=f.CreationTimeUtc,Size=file.Length});
                }
            }catch(UnauthorizedAccessException){result.Partial=true;}
            catch(IOException){result.Partial=true;}
        }
        return result;
    }
    static string Validate(Hit h) {
            var file=new FileInfo(h.PathName);
            if(!file.Exists||!Safe(file)||file.LastWriteTimeUtc!=h.Modified||file.CreationTimeUtc!=h.Created||file.Length!=h.Size)
                return "That file changed or disappeared. Please search again.";
            for(var dir=file.Directory;dir!=null && dir.Parent!=null;dir=dir.Parent)
                if((dir.Attributes & FileAttributes.ReparsePoint)!=0)return "I can't open files through a linked folder.";
            return null;
    }
    internal string SelectStudySet(Command command,int count,out string[] paths){
        paths=null;
        if(current==null || current!=command.Expected || count<2 || count>3 || choices.Length<count)
            return "Find at least "+count+" PDFs first. Try find PDFs in Downloads.";
        var selected=choices.Take(count).ToArray();
        try{
            foreach(var hit in selected){
                if(!hit.PathName.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase))return "Please find PDF files only.";
                var problem=Validate(hit);
                if(problem!=null)return problem;
            }
        }catch(Exception){return "I can't access a selected PDF. Please search again.";}
        paths=selected.Select(hit=>hit.PathName).ToArray();
        command.Saved=current=new TaskContext.Item("files","study"+count);
        return null;
    }
    internal string SelectPdf(Command c,int number,out string path) {
        path=null;
        if(current==null || current!=c.Expected || number>choices.Length)return "Please find a PDF first.";
        if(number==0 && choices.Length!=1){c.Saved=current;return "Which file? Say summarize the first file or read the second file.";}
        var hit=choices[Math.Max(number-1,0)];
        if(!hit.PathName.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase)){c.Saved=current;return "Please select a PDF.";}
        try {
            var problem=Validate(hit);
            if(problem!=null)return problem;
        }catch(Exception){return "I can't access that PDF. Please search again.";}
        path=hit.PathName;
        choices=new[]{hit};
        c.Saved=current=new TaskContext.Item("pdf");
        return null;
    }
    string Open(Hit h,CancellationToken token) {
        try {
            var problem=Validate(h);
            if(problem!=null)return problem;
            token.ThrowIfCancellationRequested();
            launch(h.PathName);
            return "I asked Windows to open "+h.Label+".";
        }catch(OperationCanceledException){throw;}
        catch(Exception){return "Windows couldn't open that file. Check its location and default app.";}
    }
    internal async Task<string> Run(Command c,CancellationToken token) {
        token.ThrowIfCancellationRequested();
        if(c.Kind=="files_pick") {
            int n=int.Parse(c.Value);
            if(current==null||current!=c.Expected||n>choices.Length)return "Please search again and choose a listed file.";
            if(n==0 && choices.Length!=1){c.Saved=current;return "Which file? Say open the first file, second file or third file.";}
            return Open(choices[Math.Max(0,n-1)],token);
        }
        current=null;choices=new Hit[0];
        if(c.Kind!="files_search")return "Try find my latest downloaded PDF.";
        var q=c.Value.Split('\n');
        var result=await Task.Run(()=>Scan(q,token),token);
        token.ThrowIfCancellationRequested();
        var ordered=result.Hits.OrderByDescending(h=>q[1]=="downloads"?h.Created:h.Modified).ThenBy(h=>h.PathName).ToArray();
        if(ordered.Length==0)return result.Partial?"I couldn't check every folder. Try a specific folder.":"I found no matching local files.";
        bool latest=q[4]=="latest" && (ordered.Length==1 || (q[1]=="downloads"?ordered[0].Created!=ordered[1].Created:ordered[0].Modified!=ordered[1].Modified));
        if(q[0]=="open" && !result.Partial && (latest||ordered.Length==1) && (q[3]!=""||latest)){
            if(ordered[0].PathName.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase)){
                choices=new[]{ordered[0]};
                c.Saved=current=new TaskContext.Item("files");
            }
            return Open(ordered[0],token);
        }
        choices=ordered.Take(latest&&!result.Partial?1:3).ToArray();
        c.Saved=current=new TaskContext.Item("files");
        return (result.Partial?"Search was incomplete. ":"")+
            string.Join(". ",choices.Select((h,i)=>(i+1)+". "+h.Label))+
            (choices.Length==1?". Say open it.":". Say open the first file, or choose another number.");
    }
}
