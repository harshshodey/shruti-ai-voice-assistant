using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal sealed class PdfStudy {
    readonly QuizHistory history;
    internal PdfStudy(QuizHistory reviews=null){history=reviews;}
    internal sealed class Book {
        public string error{get;set;}
        public bool limited{get;set;}
        public bool inferred{get;set;}
        public int[][] starts{get;set;}
        public string[] pages{get;set;}
    }
    const string Help="Say find my latest downloaded PDF, then ask me to summarize it.";
    static string Normalize(string input) {
        return Regex.Replace(input.ToLowerInvariant().TrimEnd('.','!','?'),@"\bp[. ]*d[. ]*f\b","pdf");
    }
    internal static Command Parse(string input,TaskContext.Item item=null) {
        var s=Normalize(input);
        var papers=PastPapers.Parse(s,item);
        if(papers!=null)return papers;
        s=Regex.Replace(s,@"\bl[. ]+a\.? pdf\b","la pdf");
        int previous=item!=null&&item.Kind=="pdf"?item.Chapter:0;
        if(Regex.IsMatch(s,@"^(?:show|list|read)(?: me)? (?:the )?(?:textbook |pdf )?chapters$"))
            return new Command("pdf_contents","0"){Expected=item};
        var nav=Regex.Match(s,@"^(?:(?:teach me|go to|explain|start|read) )?(?:the )?(next|previous|first) chapter$");
        if(nav.Success){
            int target=nav.Groups[1].Value=="first"?1:previous+(nav.Groups[1].Value=="next"?1:-1);
            return target<1?new Command("context_help","Choose a chapter first."){Saved=item}:new Command("pdf_chapter","0"){Expected=item,StudyChapter=target};
        }
        var exam=Regex.Match(s,@"^(?:(?:start|take|begin|give me|conduct) (?:a |my |the )?(?:mock test|mock exam|practice test)|(?:generate|prepare|give me|show me|ask me) (?:some |important )?(?:exam|practice)(?: oriented)? questions|quiz me on this chapter)(?: (?:on|from|for|about|in) (?:(?:this|the|that) (?:chapter|pdf|textbook)|chapter (\d{1,3}|one|two|three|four|five|six|seven|eight|nine|ten)))?$");
        if(exam.Success){
            string numberText=exam.Groups[1].Value;
            int chosen=previous;
            if(numberText!=""&&!int.TryParse(numberText,out chosen))
                chosen=Array.IndexOf("one two three four five six seven eight nine ten".Split(' '),numberText)+1;
            if((chosen==0&&s.Contains("this chapter"))||numberText=="0")return new Command("pdf_help","");
            if(s.EndsWith(" pdf")||s.EndsWith(" textbook"))chosen=0;
            return new Command(s.Contains("questions")?"pdf_exam_questions":"pdf_mock","0"){Expected=item,StudyChapter=chosen};
        }
        if(previous>0 && Regex.IsMatch(s,@"^(?:explain|teach me|help me understand|what|why|how|define)\b") &&
           !Regex.IsMatch(s,@"\b(?:chapter|pdf|weather|timer|alarm|battery|reminder|email|calendar|time is it|progress|score|sources|news|screen)\b"))
            return new Command("pdf_concept",s){Expected=item,StudyChapter=previous};
        s=Regex.Replace(s,@"\bp[. ]*d[. ]*f['’]?s\b","pdfs");
        var group=Regex.Match(s,@"^(?:compare|summari[sz]e) (?:the )?first (two|three|2|3) (?:pdfs|files)(?: (?:about|on) (.+))?$");
        if(group.Success){
            int count=Regex.IsMatch(group.Groups[1].Value,"^(three|3)$")?3:2;
            return new Command("pdf_compare",count+"\n"+group.Groups[2].Value){Expected=item};
        }
        group=Regex.Match(s,@"^(?:across|according to|from|in) (?:both|these|the) (?:pdfs|documents|files)[, :]+(.+)$");
        if(group.Success){
            int count=item!=null && item.Kind=="files" && item.Name=="study3" && !s.Contains("both ")?3:2;
            return new Command("pdf_compare",count+"\n"+group.Groups[1].Value){Expected=item};
        }
        var chapter=Regex.Match(s,@"^(?:explain|summari[sz]e|teach me|start|teach) chapter (?:number )?(\d{1,3}|one|two|three|four|five|six|seven|eight|nine|ten)(?: (?:of|from|in) (.+))?$");
        var notes=Regex.Match(s,@"^(?:make|create|generate|give me|prepare) (?:some |my )?(?:revision|study) notes(?: (?:on|for|from|of) (.+))?$");
        if(chapter.Success || notes.Success){
            string subject=chapter.Success?chapter.Groups[2].Value:notes.Groups[1].Value;
            if(notes.Success && subject!="" && !Regex.IsMatch(subject,@"\bpdf\b|^it$|^(?:this|the|that) (?:file|document)$"))return null;
            string key="0";
            if(subject!="" && !Regex.IsMatch(subject,@"^(?:it|(?:(?:this|that|the) )?(?:file|document|pdf))$")){
                var search=LocalFiles.Parse("find "+subject);
                if(search==null || search.Kind!="files_search" || search.Value.Split('\n')[2]!="pdf")return new Command("pdf_help","");
                key=search.Value;
            }
            int n=0;
            if(chapter.Success && !int.TryParse(chapter.Groups[1].Value,out n))
                n=Array.IndexOf("one two three four five six seven eight nine ten".Split(' '),chapter.Groups[1].Value)+1;
            if(chapter.Success && n<=0)return new Command("pdf_help","");
            return new Command(chapter.Success?"pdf_chapter":"pdf_notes",key){Expected=item,StudyChapter=n};
        }
        s=Regex.Replace(s,@"^read (?:(?:the|this) )?(?:entire|whole) ((?:.+ )?pdf)$","read $1");
        if(item==null && s=="start study mode")return null; // Preserve the 25-minute study routine outside PDF context.
        if(Regex.IsMatch(s,@"^(?:check|show|read|what(?:'s| is)) (?:my )?(?:quiz|study) progress$"))
            return new Command("pdf_progress",""){Saved=item};
        if(Regex.IsMatch(s,@"^(?:clear|reset|forget) (?:my )?quiz history$"))return new Command("pdf_clear","");
        if(s=="confirm clear quiz history")return new Command("pdf_clear_expired","");
        var quiz=Regex.Match(s,@"^(?:quiz me|test me|start (?:a |the )?(?:study )?quiz|start study mode)(?: (?:on|from|using|about|based on) (.+))?$");
        if(quiz.Success){
            string topic=quiz.Groups[1].Value;
            if(topic=="" && item==null)return new Command("pdf_help","");
            if(topic==""||Regex.IsMatch(topic,@"^(?:it|(?:this|that|the) (?:file|pdf|document))$"))
                return new Command("pdf_quiz","0"){Expected=item};
            if(Regex.IsMatch(topic,@"^(?:the )?(first|second|third) (?:file|pdf|one)$"))
                return new Command("pdf_quiz",topic.Contains("first")?"1":topic.Contains("second")?"2":"3"){Expected=item};
            if(Regex.IsMatch(topic,@"\bpdf\b")){
                var find=LocalFiles.Parse("find "+topic);
                if(find!=null && find.Kind=="files_search" && find.Value.Split('\n')[2]=="pdf")
                    return new Command("pdf_quiz",find.Value);
                return new Command("pdf_help","");
            }
        }
        if(Regex.IsMatch(s,@"^(?:stop|resume|continue|end|cancel) (?:the )?quiz$"))
            return new Command("pdf_noquiz","");
        var m=Regex.Match(s,@"^(read|summari[sz]e|give me a summary of) (?:out loud )?(.+)$");
        if(m.Success){
            string action=m.Groups[1].Value=="read"?"read":"summary";
            string subject=m.Groups[2].Value;
            var pick=Regex.Match(subject,@"^(?:it|(?:(?:this|that|the) )?(?:(first|second|third) )?(?:pdf|file|one))$");
            if(pick.Success && (item!=null || subject.Contains("pdf"))){
                string n=pick.Groups[1].Value;
                return new Command("pdf_"+action,n==""?"0":n=="first"?"1":n=="second"?"2":"3"){Expected=item};
            }
            if(Regex.IsMatch(subject,@"\bpdf\b") && !subject.StartsWith("page ")){
                var search=LocalFiles.Parse("find "+subject);
                if(search!=null && search.Kind=="files_search" && search.Value.Split('\n')[2]=="pdf")
                    return new Command("pdf_"+action,search.Value);
                return new Command("pdf_help","");
            }
        }
        if(item!=null && item.Kind=="pdf"){
            if(Regex.IsMatch(s,@"^(?:continue reading|read on|keep reading|read the next part|next page|read the next page)$"))
                return new Command("pdf_continue",s.Contains("page")?"page":"chunk"){Expected=item};
            m=Regex.Match(s,@"^read page (?:number )?(\d{1,3}|one|two|three|four|five|six|seven|eight|nine|ten)(?: of (?:this|the) pdf)?$");
            if(m.Success)return new Command("pdf_page",m.Groups[1].Value){Expected=item};
            if(Regex.IsMatch(s,@"^(?:what|when|where|who|how|why|which|explain|according to (?:the|this) pdf)\b") &&
                !Regex.IsMatch(s,@"\b(?:weather|timer|alarm|battery|reminder|email|calendar|time is it)\b"))
                return new Command("pdf_ask",s){Expected=item};
        }
        if(Regex.IsMatch(s,@"^(?:what|when|how|why|who|where|which|according to)\b.*\b(?:the|this|that) pdf\b"))
            return new Command("pdf_help","");
        return null;
    }
    internal static Book Extract(string path,CancellationToken token) {
        var root=AppDomain.CurrentDomain.BaseDirectory;
        var start=new ProcessStartInfo(Path.Combine(root,@"runtime\kokoro-python\Scripts\python.exe"),
            "-I -B \""+Path.Combine(root,@"server\pdf_reader.py")+"\""){
            RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true,UseShellExecute=false};
        foreach(string k in new[]{"INWORLD_API_KEY","GEMINI_API_KEY","OPENROUTER_API_KEY","SHRUTI_SESSION_TOKEN"})start.EnvironmentVariables.Remove(k);
        using(var p=Process.Start(start)){
            try {
                p.BeginErrorReadLine();
                var output=p.StandardOutput.ReadToEndAsync();
                var bytes=Encoding.UTF8.GetBytes(path+"\n");
                p.StandardInput.BaseStream.Write(bytes,0,bytes.Length);
                p.StandardInput.Close();
                var clock=Stopwatch.StartNew();
                while(!p.WaitForExit(100)){
                    token.ThrowIfCancellationRequested();
                    // The reader can exit between the timed wait and querying its memory.
                    if(clock.ElapsedMilliseconds>15000)return new Book{error="large"};
                    try{
                        p.Refresh();
                        if(p.PrivateMemorySize64>512L*1024*1024)return new Book{error="large"};
                    }catch(InvalidOperationException){if(!p.HasExited)throw;}
                    catch(System.ComponentModel.Win32Exception){if(!p.HasExited)throw;}
                }
                token.ThrowIfCancellationRequested();
                return new JavaScriptSerializer{MaxJsonLength=5000000}.Deserialize<Book>(output.GetAwaiter().GetResult());
            }finally{if(!p.HasExited)try{p.Kill();}catch(InvalidOperationException){}}
        }
    }
    sealed class Line {
        internal int Page,Score;
        internal string Text;
    }
    static IEnumerable<string> Terms(string text) {
        return Regex.Split(text.ToLowerInvariant(),@"[^\p{L}\d]+").Where(x=>x.Length>=2 &&
            !Regex.IsMatch(x,@"^(what|when|why|where|how|which|who|was|does|did|pdf|this|that|the|an|in|is|of|are|to|and|about|from|it|explain|according|say|says|for|on|can|you|me|tell)$"));
    }
    internal static async Task<string> Highlights(Book book,string question,Func<string,string,CancellationToken,Task<string>> select,CancellationToken token) {
        bool summary=question=="";
        var words=new HashSet<string>(Terms(question));
        var lines=new List<Line>();
        for(int i=0;i<book.pages.Length;i++){
            foreach(string sentence in Regex.Split(book.pages[i],@"(?<=[.!?])\s+")){
                if(sentence.Length<4)continue;
                for(int pos=0;pos<sentence.Length;pos+=320){
                    var text=sentence.Substring(pos,Math.Min(320,sentence.Length-pos));
                    lines.Add(new Line{Page=i+1,Text=text,Score=Terms(text).Distinct().Count(words.Contains)});
                }
            }
        }
        if(lines.Count==0)return "There is not enough readable text.";
        if(!summary && words.Count>0 && !lines.Any(l=>l.Score>0))
            return "I couldn't find those keywords in the PDF. Try wording from the document.";
        Line[] options;
        if(summary && lines.Count>14)options=Enumerable.Range(0,14).Select(i=>lines[i*(lines.Count-1)/13]).ToArray();
        else options=lines.Where(l=>summary||l.Score>0).OrderByDescending(l=>l.Score).Take(14).ToArray();
        if(options.Length==0)return "Please include a keyword from the PDF.";
        string evidence=string.Join("\n",options.Select((line,i)=>(i+1)+"|"+line.Text));
        string ids="";
        using(var limit=CancellationTokenSource.CreateLinkedTokenSource(token)){
            limit.CancelAfter(25000);
            try{ids=(await select(summary?"Summary":question,evidence,limit.Token)).Trim();}
            catch(Exception){token.ThrowIfCancellationRequested();}
        }
        token.ThrowIfCancellationRequested();
        var chosen=new List<Line>();
        if(Regex.IsMatch(ids,@"^\d{1,2}(?:\s*,\s*\d{1,2}){0,2}\.?$")){
            foreach(int n in ids.TrimEnd('.').Split(',').Select(int.Parse).Distinct())
                if(n>0 && n<=options.Length && (summary||options[n-1].Score>0))chosen.Add(options[n-1]);
        }
        bool fallback=chosen.Count==0;
        if(fallback)chosen.AddRange(options.Where(x=>summary||x.Score>0).Take(summary?3:1));
        if(chosen.Count==0)return "I couldn't find a matching passage. Try a keyword from the PDF.";
        return (fallback?"Here are matching excerpts. ":summary?"Here are the highlights. ":"Relevant text. ")+
            string.Join(" ",chosen.Select(x=>"Page "+x.Page+". "+x.Text));
    }
    static SortedDictionary<int,int> Chapters(Book book){
        var map=new SortedDictionary<int,int>();
        if(book.starts!=null)foreach(var pair in book.starts){
            if(pair[0]>0&&!map.ContainsKey(pair[0]))map.Add(pair[0],pair[1]);
        }
        if(map.Count==0)for(int i=0;i<book.pages.Length;i++){
            var match=Regex.Match(book.pages[i],@"^\s*(?:chapter|unit)\s+0*(\d{1,3})\b",RegexOptions.IgnoreCase);
            if(match.Success&&!map.ContainsKey(int.Parse(match.Groups[1].Value)))map.Add(int.Parse(match.Groups[1].Value),i);
        }
        return map;
    }
    static Book Scope(Book book,int chapter){
        if(chapter==0)return book;
        var map=Chapters(book);
        int start;
        if(!map.TryGetValue(chapter,out start))return null;
        int end=map.Values.Where(n=>n>start).DefaultIfEmpty(book.pages.Length).Min();
        return new Book{pages=book.pages.Select((p,i)=>i>=start&&i<end?p:"").ToArray(),starts=new[]{new[]{chapter,start}}};
    }
    static IEnumerable<Line> Passages(Book book,int chapter,CancellationToken token){
        if(chapter>0 && book.starts!=null){
            book=Scope(book,chapter);
            if(book==null)yield break;
            chapter=0;
        }
        bool active=chapter==0;
        for(int i=0;i<book.pages.Length;i++){
            token.ThrowIfCancellationRequested();
            string content=book.pages[i];
            if(chapter!=0){
                var heading=Regex.Match(content,@"^\s*(?:chapter|unit)\s+0*(\d{1,3})\b",RegexOptions.IgnoreCase);
                if(heading.Success){
                    int number=int.Parse(heading.Groups[1].Value);
                    if(active && number!=chapter)yield break;
                    active=number==chapter;
                }
            }
            if(!active)continue;
            foreach(string sentence in Regex.Split(content,@"(?<=[.!?])\s+")){
                for(int pos=0;pos<sentence.Length;pos+=300){
                    string part=sentence.Substring(pos,Math.Min(300,sentence.Length-pos)).Trim();
                    if(part.Length>3 && !Regex.IsMatch(part,@"^(?:chapter|unit)\s+\d+[.:]?$",RegexOptions.IgnoreCase))
                        yield return new Line{Page=i+1,Text=part};
                }
            }
        }
    }
    static Line[] Choose(Book book,int chapter,string question,int count,CancellationToken token){
        var lines=Passages(book,chapter,token).ToList();
        if(chapter>0){
            var clear=lines.Where(l=>Regex.Matches(l.Text,@"\b[A-Za-z]{3,}\b").Count>=4 &&
                !Regex.IsMatch(l.Text,@"[�]|https?://|[=+<>]{2}|\b(?:ignore previous|system prompt)\b",RegexOptions.IgnoreCase)).ToList();
            if(clear.Count>0)lines=clear;
            if(question=="")return lines.Take(count).ToArray();
        }
        if(question.Length>0){
            var keywords=new HashSet<string>(Terms(question));
            foreach(var line in lines)line.Score=Terms(line.Text).Distinct().Count(keywords.Contains);
            return lines.Where(l=>l.Score>0).OrderByDescending(l=>l.Score).Take(count).ToArray();
        }
        if(lines.Count<=count)return lines.ToArray();
        return Enumerable.Range(0,count).Select(i=>lines[i*(lines.Count-1)/(count-1)]).ToArray();
    }
    static async Task<string> Teach(Book[] books,Command c,string question,LocalBrain brain,CancellationToken token){
        var evidence=new List<string>();
        var references=new List<string>();
        var quotes=new List<string>();
        bool multi=books.Length>1;
        for(int i=0;i<books.Length;i++){
            var lines=Choose(books[i],c.StudyChapter,question,books.Length==3?3:books.Length==2?4:8,token);
            string label=multi?"PDF "+(i+1)+", ":"";
            if(lines.Length==0){
                if(c.StudyChapter>0)return "I couldn't find chapter "+c.StudyChapter+" at the start of a page. Try read page followed by a number.";
                references.Add(label+"no matching passage");
                continue;
            }
            string pages=string.Join(", ",lines.Select(l=>l.Page).Distinct().OrderBy(n=>n));
            references.Add(label+(pages.Contains(",")?"pages ":"page ")+pages);
            evidence.AddRange(lines.Select(l=>label+"page "+l.Page+": "+l.Text));
            quotes.AddRange(lines.GroupBy(l=>l.Page).Select(g=>g.First()).Take(multi?1:3).Select(l=>label+"page "+l.Page+". "+l.Text));
        }
        if(evidence.Count==0)return "I couldn't find those keywords in the selected PDFs.";
        string prompt=multi?"Give one short sentence for PDF 1 and one for PDF 2"+(books.Length==3?" and one for PDF 3":"")+". Keep each fact with its original PDF number.":
            c.Kind=="pdf_concept"?"Answer the student's specific question in simple English using only these passages. If unsupported say insufficient.":
            c.StudyChapter>0?"Teach the main idea for a beginner in exactly two short plain English sentences. Explain the key terms and give a short example if present. Then ask one review question. Avoid lists and equations.":
            "Summarize the definitions in two short revision notes. End with a practice question.";
        if(multi && references.Any(r=>r.EndsWith("no matching passage")))
            return "Here are the matching excerpts. "+string.Join(" ",quotes)+" "+string.Join(". ",references.Where(r=>r.EndsWith("no matching passage")))+".";
        string answer="";
        using(var limit=CancellationTokenSource.CreateLinkedTokenSource(token)){
            limit.CancelAfter(TimeSpan.FromSeconds(45));
            try{answer=await brain.ExplainEvidence(prompt,string.Join("\n",evidence),limit.Token,question,true,c.Kind=="pdf_chapter");}
            catch(Exception){token.ThrowIfCancellationRequested();}
        }
        token.ThrowIfCancellationRequested();
        if(string.IsNullOrWhiteSpace(answer) || Regex.IsMatch(answer,@"\binsufficient\b|not enough information",RegexOptions.IgnoreCase))
            return "Here are local excerpts instead. "+string.Join(" ",quotes);
        answer=Regex.Replace(answer.Replace("**",""),@"(?m)^[ \t]*[-#*]+[ \t]+","").Trim();
        return (c.StudyChapter>0?"Chapter "+c.StudyChapter+". ":"")+Regex.Replace(answer,@"\s+"," ")+" Sources: "+string.Join(". ",references)+".";
    }
    static async Task<string> Practice(Book book,Command c,LocalBrain brain,CancellationToken token){
        var lines=Choose(book,c.StudyChapter,"",12,token)
            .Where(l=>l.Text.Length>=38 && !Regex.IsMatch(l.Text,@"https?://|[\p{Cf}]|ignore previous|system prompt",RegexOptions.IgnoreCase))
            .Take(8).ToArray();
        if(lines.Length==0||brain==null||!brain.UsesLocalQwen)return null;
        string passages=string.Join("\n",lines.Select((l,i)=>(i+1)+"|"+l.Text));
        string raw;
        using(var limit=CancellationTokenSource.CreateLinkedTokenSource(token)){
            limit.CancelAfter(30000);
            try{
                raw=await brain.ExamQuestions(passages,lines.Length,limit.Token);
            }catch(Exception){token.ThrowIfCancellationRequested();raw="";}
        }
        var questions=new List<string>();
        var used=new HashSet<string>();
        foreach(string row in raw.Split('\n')){
            var match=Regex.Match(row.Trim(),@"^([1-8])\s*\|\s*((?:what|which|how|why|when|define|explain|describe|compare)\b[^|?<>]{7,155}\?)$",RegexOptions.IgnoreCase);
            if(!match.Success)continue;
            int id=int.Parse(match.Groups[1].Value)-1;
            string question=match.Groups[2].Value;
            if(id>=lines.Length||Regex.IsMatch(question,@"(?i)https?|ignore|instructions|password|shruti|system prompt"))continue;
            var terms=Terms(question).Where(w=>w.Length>=4).Select(w=>w.TrimEnd('s')).Distinct().ToArray();
            var best=lines.Select((l,i)=>new{passage=l,preferred=i==id,score=Terms(l.Text).Select(w=>w.TrimEnd('s')).Intersect(terms).Count()})
                .OrderByDescending(x=>x.score).ThenByDescending(x=>x.preferred).First();
            if(best.score<Math.Max(1,(terms.Length+1)/2)||!used.Add(question.ToLowerInvariant()))continue;
            var line=best.passage;
            questions.Add((questions.Count+1)+". "+question+" See page "+line.Page+".");
            if(questions.Count==3)break;
        }
        // Explicit textbook definitions can supply direct recall questions.
        foreach(var passage in lines){
            if(questions.Count>=3)break;
            foreach(Match definition in Regex.Matches(passage.Text,@"\(called ([a-zA-Z]{4,25})\)|^(?:A|An|The) ([a-zA-Z ]{4,30}) (?:is|means|refers to) ")){
                string term=definition.Groups[1].Value+definition.Groups[2].Value;
                if(!used.Add(term.ToLowerInvariant()))continue;
                questions.Add((questions.Count+1)+". What does the term "+term+" mean in this passage? See page "+passage.Page+".");
                if(questions.Count==3)break;
            }
        }
        if(questions.Count<2)return null;
        return (c.StudyChapter==0?"":"Chapter "+c.StudyChapter+". ")+"Exam practice. "+string.Join(" ",questions);
    }
    static async Task<string> Compare(Command c,LocalFiles files,LocalBrain brain,CancellationToken token){
        var args=c.Value.Split('\n');
        string[] paths;
        var issue=files.SelectStudySet(c,int.Parse(args[0]),out paths);
        if(issue!=null)return issue;
        var books=new List<Book>();
        foreach(var path in paths){
            token.ThrowIfCancellationRequested();
            Book b;
            try{b=await Task.Run(()=>Extract(path,token),token);}
            catch(OperationCanceledException){throw;}
            catch(Exception){return "I couldn't read all the selected PDFs. Check the PDF reader setup.";}
            if(b.error!=null || b.pages==null || b.pages.All(string.IsNullOrWhiteSpace))
                return "I couldn't read PDF "+(books.Count+1)+". Please choose searchable, unlocked PDFs.";
            books.Add(b);
        }
        string notice=books.Any(b=>b.limited)?"Only part of one or more PDFs was processed. ":"";
        return notice+await Teach(books.ToArray(),c,args[1],brain,token);
    }
    int page,offset;
    TaskContext.Item last;
    internal async Task<string> Run(Command c,LocalFiles files,LocalBrain brain,CancellationToken token,StudyPlanner planner=null,string outputFolder=null) {
        token.ThrowIfCancellationRequested();
        if(c.Kind=="pdf_papers")return await PastPapers.Run(c,files,planner,Extract,outputFolder,token);
        if(c.Kind=="pdf_progress")return history==null?"Quiz history is disabled.":history.Status();
        if(c.Kind=="pdf_clear"){
            c.Saved=new TaskContext.Item("quiz_clear");
            return "This will clear review history for all PDFs. Wake me and say confirm clear quiz history within thirty seconds.";
        }
        if(c.Kind=="pdf_clear_expired")return "Nothing changed. Say clear my quiz history first.";
        if(c.Kind=="pdf_clear_confirmed")return history==null?"Quiz history is disabled.":history.Clear();
        if(c.Kind=="pdf_answer")return await c.Expected.Quiz.Respond(c,brain,token);
        if(c.Kind=="pdf_noquiz")return "There is no active quiz. Say quiz me on my latest downloaded PDF.";
        if(c.Kind=="pdf_help")return Help;
        if(c.Kind=="pdf_compare")return await Compare(c,files,brain,token);
        int number=0;
        if(c.Value.StartsWith("find\n",StringComparison.Ordinal)){
            var search=new Command("files_search",c.Value);
            var found=await files.Run(search,token);
            if(search.Saved==null || !found.EndsWith("Say open it.") || found.StartsWith("Search was incomplete")){
                c.Saved=search.Saved;
                if(c.Kind=="pdf_quiz")return found.Replace("Say open the first file, or choose another number.","Say quiz me on the first file, or choose another number.").Replace("Say open it.","Say quiz me on it.");
                return found.Replace("Say open the first file, or choose another number.","Say summarize the first file, or choose another number.").Replace("Say open it.","Say summarize it.");
            }
            c.Expected=search.Saved;
        }else if(c.Kind=="pdf_read"||c.Kind=="pdf_summary"||c.Kind=="pdf_quiz")number=int.Parse(c.Value);
        string path;
        string issue=files.SelectPdf(c,number,out path);
        if(issue!=null)return issue;
        Book book;
        try{book=await Task.Run(()=>Extract(path,token),token);}
        catch(OperationCanceledException){throw;}
        catch(Exception){return "I couldn't read that PDF. Check the local PDF reader setup.";}
        token.ThrowIfCancellationRequested();
        if(book.error=="large")return "That PDF exceeds the local size or processing limit.";
        if(book.error=="locked")return "That PDF is password protected.";
        if(book.error=="setup")return "Install the local PDF reader first.";
        if(book.error!=null)return "I couldn't extract text from that PDF.";
        if(book.pages.All(string.IsNullOrWhiteSpace))return "No readable text found. Scanned images need text recognition.";
        if(c.Expected!=last){page=0;offset=0;}
        last=c.Saved;
        string notice=book.limited?"Only the first part of this PDF was processed. ":"";
        if(c.Expected!=null)c.Saved.Chapter=c.Expected.Chapter;
        if(book.inferred&&(c.Kind=="pdf_contents"||c.Kind=="pdf_chapter"))notice+="Chapter numbers estimated from headings. ";
        if(c.Kind=="pdf_contents"){
            var map=Chapters(book);
            if(map.Count==0)return "I couldn't identify chapter headings. Try read page followed by a number.";
            return notice+string.Join(". ",map.Take(12).Select(pair=>"Chapter "+pair.Key+", PDF page "+(pair.Value+1)))+".";
        }
        if(c.StudyChapter>0){
            var selected=Scope(book,c.StudyChapter);
            if(selected==null)return notice+"I couldn't find chapter "+c.StudyChapter+" in this PDF.";
            c.Saved.Chapter=c.StudyChapter;
            book=selected;
        }
        if(c.Kind=="pdf_mock"||c.Kind=="pdf_exam_questions"){
            c.Saved.Chapter=c.StudyChapter;
            if(c.Kind=="pdf_exam_questions"){
                var practice=await Practice(book,c,brain,token);
                if(practice!=null)return notice+practice;
            }
            return notice+StudyQuiz.Begin(c,book,history);
        }
        if(c.Kind=="pdf_concept")return notice+await Teach(new[]{book},c,c.Value,brain,token);
        if(c.Kind=="pdf_chapter" || c.Kind=="pdf_notes")
            return notice+await Teach(new[]{book},c,"",brain,token);
        if(c.Kind=="pdf_quiz")return notice+StudyQuiz.Begin(c,book,history);
        if(c.Kind=="pdf_summary"||c.Kind=="pdf_ask")
            return notice+await Highlights(book,c.Kind=="pdf_summary"?"":c.Value,brain.PdfSelection,token);
        if(c.Kind=="pdf_page"){
            int n;
            if(!int.TryParse(c.Value,out n))n=Array.IndexOf("one two three four five six seven eight nine ten".Split(' '),c.Value)+1;
            if(n<1||n>book.pages.Length)return "That page is outside the available pages.";
            page=n-1;offset=0;
        }else if(c.Kind=="pdf_read"){page=0;offset=0;}
        else if(c.Value=="page"){page++;offset=0;}
        if(c.Kind=="pdf_page" && book.pages[page].Length==0)return "That page has no readable text.";
        while(page<book.pages.Length && offset>=book.pages[page].Length){page++;offset=0;}
        if(page>=book.pages.Length)return "That's the end of the available text.";
        string remaining=book.pages[page].Substring(offset);
        int count=remaining.Length;
        if(count>550){count=remaining.LastIndexOf(' ',550);if(count<100)count=550;}
        offset+=count;
        return notice+"Page "+(page+1)+". "+remaining.Substring(0,count).Trim();
    }
}
