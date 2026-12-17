using System;
using System.IO;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal static class DocumentCreator {
    const string Reference=@"(?:it|that|this|those notes|these notes|that document|the last document|that presentation)";
    const string Format=@"(?:a |an )?(?<format>(?:power ?point )?(?:slides|presentation)|power ?point|(?:study|revision) notes|word document|excel(?: (?:spreadsheet|sheet|workbook))?|spreadsheet|revision tracker)";
    static Command Edit(string text,TaskContext.Item recent){
        string s=Regex.Replace(text.TrimEnd(':',',',';',' ').ToLowerInvariant(),@"^(?:(?:now|also|please)[, ]+)+|,? please$","");
        var expand=Regex.Match(s,@"^(?:expand|extend|make) (?:it|this|that|these slides|(?:(?:this|that|the|my) )?(?:presentation|deck)) (?:to |into )?(\d+|[a-z]+) slides$");
        string action=expand.Success?"expand":
            Regex.IsMatch(s,@"^add (?:more|two more|2 more|some more) examples(?: to (?:it|this|that))?$")?"examples":
            Regex.IsMatch(s,@"^(?:make (?:it|that|this) (?:simpler|easier to understand)|simplify (?:it|this|that))$")?"simple":
            Regex.IsMatch(s,@"^(?:rewrite (?:this|it|that) (?:professionally|in a professional tone)|make (?:it|this|that) (?:more )?professional)$")?"professional":null;
        if(action==null)return null;
        if(recent==null||recent.Kind!="document"||string.IsNullOrEmpty(recent.DocumentDraft)){
            if(!expand.Success && recent!=null)return null;
            return new Command("desktop_doc_missing","");
        }
        if(expand.Success){
            string number=expand.Groups[1].Value;
            int count;
            if(!int.TryParse(number,out count))
                count=Array.IndexOf("zero one two three four five six seven eight nine ten eleven twelve".Split(' '),number);
            if(count<5||count>12||count<=recent.DocumentDraft.Split('\n').Length)
                return new Command("desktop_doc_limit","Choose a larger slide count, up to twelve."){Expected=recent};
            action="expand"+count;
        }
        if(action=="examples"&&recent.DocumentDraft.Split('\n').Length>10)
            return new Command("desktop_doc_limit","Two more examples would exceed twelve sections."){Expected=recent};
        return new Command("desktop_doc_edit_"+action,recent.Name){Expected=recent};
    }
    internal static Command Parse(string text,TaskContext.Item recent=null){
        text=text.TrimEnd('.','!','?',' ');
        var assignment=Regex.Match(text,@"^(?:(?:research and )?(?:create|write|make|prepare|generate|draft)(?: me)? (?:(?:a|an|my) )?(?:b[. ]*c[. ]*a[. ]+)?(?:research )?assignment(?: (?:on|about|for) (.+))?|research (.+?) and (?:create|write|prepare|make) (?:an? )?(?:bca )?assignment)$",RegexOptions.IgnoreCase);
        if(assignment.Success){
            string subject=Regex.Replace((assignment.Groups[1].Value+assignment.Groups[2].Value).Trim(),@"(?:,? (?:with (?:sources|references|citations)|please))+$","",RegexOptions.IgnoreCase);
            return WebResearch.PublicTopic(subject)?new Command("desktop_doc_assignment",subject):new Command("desktop_doc_public","");
        }
        var edit=Edit(text,recent);
        if(edit!=null)return edit;
        var convert=Regex.Match(text,@"^(?:(?:now|also|please)[, ]+)*(?:(?:turn|convert|make|put) "+Reference+@" (?:into|to|in) "+Format+@"|(?:make|create|prepare|generate|write) "+Format+@" (?:from|based on|for|using) "+Reference+@")(?:,? please)?$",RegexOptions.IgnoreCase);
        if(convert.Success){
            if(recent!=null && (recent.Kind=="pdf"||recent.Kind=="files") && PdfStudy.Parse(text.ToLowerInvariant(),recent)!=null)return null;
            if(recent==null||recent.Kind!="document"||string.IsNullOrEmpty(recent.DocumentDraft))
                return new Command("desktop_doc_missing","");
            string format=convert.Groups["format"].Value.ToLowerInvariant();
            string output=format.Contains("notes")?"notes":format.Contains("word")?"word":
                Regex.IsMatch(format,"excel|spreadsheet|tracker")?"review":"slides";
            return new Command("desktop_doc_"+output,recent.Name){Expected=recent};
        }
        if(Regex.IsMatch(text,@"^(?:open|show) (?:my )?(?:shruti documents|created documents)(?: folder)?$",RegexOptions.IgnoreCase))
            return new Command("desktop_doc_folder","");
        var m=Regex.Match(text,@"^(?:create|write|make|prepare|generate)(?: me)? (?:a |an |some )?(?:(?:microsoft )?word document|study notes|revision notes|(?:power ?point )?(?:presentation|slides)|(?:excel )?(?:spreadsheet|workbook|sheet)|excel)(?=\s|$)",RegexOptions.IgnoreCase);
        if(!m.Success)return null;
        if(Regex.IsMatch(text.Substring(m.Length),@"^\s+(?:from|using|based on)\b",RegexOptions.IgnoreCase))return null;
        string prefix=m.Value.ToLowerInvariant();
        string kind=prefix.Contains("notes")?"notes":prefix.Contains("presentation")||prefix.Contains("slides")?"slides":prefix.Contains("document")?"word":"sheet";
        string topic=Regex.Replace(text.Substring(m.Length).Trim(),@"^(?:on|about|for|called|titled|named)\b\s*","",RegexOptions.IgnoreCase);
        if(topic.Length>100||!Regex.IsMatch(topic,@"[\p{L}\p{N}]")||Regex.IsMatch(topic,@"[\p{Cc}\p{Cf}]"))
            return new Command("desktop_doc_help","");
        return new Command("desktop_doc_"+kind,topic);
    }
    internal static async Task<string> Run(Command cmd,LocalBrain brain,CancellationToken token,string folder=null,WebResearch research=null,object paper=null){
        string kind=cmd.Kind.Substring("desktop_doc_".Length);
        if(kind=="public")return "Give me a short public assignment topic without personal details. I search online for sources.";
        if(kind=="limit"){cmd.Saved=cmd.Expected;return cmd.Value;}
        string edit=kind.StartsWith("edit_")?kind.Substring(5):null;
        if(edit!=null)kind=edit.StartsWith("expand")?"slides":cmd.Expected.DocumentFormat;
        if(kind=="missing")return "I don't have a recent draft. Create a Word document, study notes or slides first.";
        if(kind=="help")return "Give me a short topic, like create study notes on computer networks.";
        string home=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if(folder==null && string.IsNullOrEmpty(home))return "Your Documents folder is unavailable.";
        folder=folder??Path.Combine(home,"Shruti");
        string root=AppDomain.CurrentDomain.BaseDirectory;
        string python=Path.Combine(root,@"runtime\documents\Scripts\python.exe");
        string script=Path.Combine(root,@"tools\documents.py");
        try{
            token.ThrowIfCancellationRequested();
            if(!DesktopProductivity.LocalFolder(folder))return "I couldn't verify a local documents folder.";
            if(kind=="folder"){
                if(!Directory.Exists(folder))return "Create a document first.";
                using(Process.Start(new ProcessStartInfo(folder){UseShellExecute=true,Verb="open"})){}
                return "I asked Windows to open your Shruti documents.";
            }
            if(!File.Exists(python)||!File.Exists(script))return "Document tools are missing. Run Setup-Documents first.";
            if(kind=="paper"&&paper!=null){
                string data=new JavaScriptSerializer().Serialize(new{kind,topic=cmd.Value,report=paper});
                return await Task.Run(()=>Write(python,script,data,folder,cmd,kind,token),token);
            }
            string draft="";
            if(kind=="assignment"){
                if(research==null)research=new WebResearch();
                if(!brain.UsesLocalQwen)return "Select local Qwen before creating a research assignment.";
                try{
                    var sources=await research.AssignmentSources(cmd.Value,token);
                    if(sources.Length<2)return "I couldn't read enough relevant pages from different sites. Try a more specific topic. No assignment was saved.";
                    var report=await research.AssignmentText(cmd.Value,sources,brain,token);
                    if(report==null)return "I couldn't link enough of the draft to the sources. No assignment was saved.";
                    string payload=new JavaScriptSerializer().Serialize(new{kind,topic=cmd.Value,report});
                    return await Task.Run(()=>Write(python,script,payload,folder,cmd,kind,token),token);
                }catch(System.Net.Http.HttpRequestException){return "Research or local generation was unavailable. No assignment was saved.";}
                catch(InvalidOperationException){return "I couldn't finish the research draft. No assignment was saved.";}
            }
            if(edit!=null){
                try{draft=await brain.EditDocument(cmd.Value,cmd.Expected.DocumentDraft,edit,token);}
                catch(OperationCanceledException){throw;}
                catch(InvalidDataException){return "The edit had repeated or missing sections. Your original is unchanged.";}
                catch(Exception){return "Local Qwen couldn't finish the edit. Your original is unchanged.";}
                if(draft==null)return "Choose local Qwen to edit documents privately.";
                if(draft==cmd.Expected.DocumentDraft)return "The wording didn't change. I kept the original.";
            }
            else if(cmd.Expected!=null)draft=cmd.Expected.DocumentDraft;
            else if(kind!="sheet"){
                try{draft=await brain.DraftDocument(cmd.Value,kind,token);}
                catch(OperationCanceledException){throw;}
                catch(Exception){return "Local Qwen couldn't finish the draft. No file was saved.";}
                if(draft==null)return "Choose local Qwen to generate documents privately.";
            }
            string json=new JavaScriptSerializer().Serialize(new{kind,topic=cmd.Value,draft});
            string result=await Task.Run(()=>Write(python,script,json,folder,cmd,kind,token),token);
            if(draft!="" && cmd.Saved!=null)cmd.Saved.DocumentDraft=draft;
            return result;
        }catch(OperationCanceledException){token.ThrowIfCancellationRequested();return "Document creation timed out. No file was saved.";}
        catch(Exception){return "I couldn't create the file. Check the document tools and Documents folder access.";}
    }
    static string Write(string python,string script,string json,string folder,Command cmd,string kind,CancellationToken token){
        var info=new ProcessStartInfo(python,"-I \""+script+"\""){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
        };
        info.EnvironmentVariables.Clear();
        foreach(var key in new[]{"SystemRoot","TEMP","TMP","WINDIR","LOCALAPPDATA","USERPROFILE"})
            if(Environment.GetEnvironmentVariable(key)!=null)info.EnvironmentVariables[key]=Environment.GetEnvironmentVariable(key);
        using(var process=Process.Start(info))
        using(var bytes=new MemoryStream())
        using(var limit=CancellationTokenSource.CreateLinkedTokenSource(token)){
            limit.CancelAfter(20000);
            using(limit.Token.Register(()=>{try{process.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}})){
                byte[] input=Encoding.UTF8.GetBytes(json);
                process.StandardInput.BaseStream.Write(input,0,input.Length);
                process.StandardInput.Close();
                process.StandardOutput.BaseStream.CopyTo(bytes);
                process.WaitForExit();
                limit.Token.ThrowIfCancellationRequested();
                if(process.ExitCode!=0||bytes.Length<1000)return "I couldn't verify the generated document. Nothing was saved.";
            }
            string ext=kind=="slides"?".pptx":kind=="sheet"||kind=="review"?".xlsx":".docx";
            string label=kind=="assignment"?"Assignment":kind=="slides"?"Presentation":kind=="sheet"?"Spreadsheet":kind=="review"?"Revision tracker":kind=="notes"?"Study notes":"Document";
            if(kind=="paper")label="Practice paper";
            string name=label+" - "+Regex.Replace(cmd.Value,@"[^\p{L}\p{N} -]+"," ").Trim();
            if(!DesktopProductivity.LocalFolder(folder))throw new IOException();
            Directory.CreateDirectory(folder);
            if(!DesktopProductivity.LocalFolder(folder))throw new IOException();
            string temp=Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp");
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                try{bytes.WriteTo(output);}
                catch{output.Dispose();File.Delete(temp);throw;}
            }
            try{
                for(int i=1;i<=100;i++){
                    token.ThrowIfCancellationRequested();
                    string dest=Path.Combine(folder,name+(i==1?"":" ("+i+")")+ext);
                    if(File.Exists(dest)||Directory.Exists(dest))continue;
                    File.Move(temp,dest);
                    if(kind=="assignment")return "Assignment saved as "+Path.GetFileName(dest)+" in Documents, Shruti. Say show sources to review the references.";
                    if(kind!="sheet"&&kind!="paper")cmd.Saved=new TaskContext.Item("document",cmd.Value){DocumentFormat=kind};
                    return label+" saved as "+Path.GetFileName(dest)+" in Documents, Shruti. Say open Shruti documents.";
                }
                throw new IOException();
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }
}
