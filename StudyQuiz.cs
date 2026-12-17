using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

// Only source words and page references. Quiz answers never enter the action router.
internal sealed class StudyQuiz {
    sealed class Card {
        internal string Sentence,Prompt,Answer,Key;
        internal string[] Options;
        internal int Page;
    }
    readonly List<Card> cards=new List<Card>();
    readonly TaskContext.Item document;
    readonly QuizHistory history;
    int reviews;
    readonly bool mock;
    readonly List<string> corrections=new List<string>();
    int index,correct,skipped;
    static readonly Regex StopWords=new Regex(@"^(?:about|above|after|again|also|another|before|being|below|between|both|could|does|each|every|example|first|following|from|given|have|into|known|more|must|only|other|over|page|same|should|some|such|than|that|their|them|then|there|these|they|this|those|through|under|using|very|what|when|where|which|while|will|with|would|your|called|defined|means|takes|starts)$",RegexOptions.IgnoreCase);
    static string Clean(string value) {
        return Regex.Replace(value.ToLowerInvariant(),@"[^\p{L}\d]+"," ").Trim();
    }
    static IEnumerable<string> Anchors(string text) {
        return Clean(text).Split(' ').Where(w=>w.Length>=4 && !StopWords.IsMatch(w))
            .Select(w=>w.TrimEnd('s')).Distinct();
    }
    StudyQuiz(PdfStudy.Book book,TaskContext.Item source,QuizHistory history,bool exam) {
        mock=exam;
        document=source;
        this.history=history;
        string bookKey=history==null?"":QuizHistory.Fingerprint(string.Join("\f",book.pages));
        var pool=new List<Card>();
        var vocabulary=new HashSet<string>();
        var used=new HashSet<string>();
        for(int p=0;p<book.pages.Length;p++){
            foreach(string sentence in Regex.Split(book.pages[p],@"(?<=[.!?])\s+")){
                if(exam && (!Regex.IsMatch(sentence,@"^[A-Z][A-Za-z ]{2,}")||
                    !Regex.IsMatch(sentence,@"\b(?:is|are|has|have|can|consist|called|contains|means|refers|if|must|then|used|known|forms|stores|represents)\b",RegexOptions.IgnoreCase)||
                    Regex.IsMatch(sentence,@"[�=<>|{}\\]|\.{2}|(?:\b[a-zA-Z]\s){3}|\b(?:chapter|exercise|ignore previous|system prompt|university|copyright)\b",RegexOptions.IgnoreCase)))continue;
                if(sentence.Length<24||sentence.Length>185||Regex.IsMatch(sentence,@"https?://|www\.|@|[\p{Cc}\p{Cf}]"))continue;
                var terms=Regex.Matches(sentence,@"\b[A-Za-z]{4,24}\b").Cast<Match>()
                    .Where(x=>!StopWords.IsMatch(x.Value)).ToList();
                foreach(var word in terms)vocabulary.Add(Clean(word.Value));
                var target=terms.Where(x=>terms.Count(y=>string.Equals(x.Value,y.Value,StringComparison.OrdinalIgnoreCase))==1)
                    .OrderByDescending(x=>Regex.IsMatch(sentence.Substring(x.Index+x.Length),@"^ (?:is|are|means|refers to|has|have)\b",RegexOptions.IgnoreCase))
                    .ThenByDescending(x=>x.Length).FirstOrDefault();
                if(target==null || !used.Add(Clean(target.Value)))continue;
                pool.Add(new Card{Sentence=sentence,Page=p+1,Answer=Clean(target.Value),
                    Key=history==null?"":QuizHistory.Fingerprint(bookKey+"\n"+sentence+"\n"+Clean(target.Value)),
                    Prompt=sentence.Remove(target.Index,target.Length).Insert(target.Index,"blank")});
            }
        }
        var random=new Random();
        var selected=new List<Card>();
        if(history!=null && !history.Unavailable){
            var due=pool.Where(x=>history.Priority(x.Key)!=long.MaxValue).OrderBy(x=>history.Priority(x.Key)).ToList();
            var fresh=pool.Where(x=>!history.Tracked(x.Key)).ToList();
            selected.AddRange(due.Take(Math.Max(3,5-fresh.Count)));
            reviews=selected.Count;
            // Keep a short document usable while its only cards are waiting.
            if(fresh.Count>0 || reviews>0)pool=fresh;
        }
        int count=Math.Min(5-selected.Count,pool.Count);
        for(int i=0;i<count;i++){
            selected.Add(pool[random.Next(i*pool.Count/count,(i+1)*pool.Count/count)]);
        }
        foreach(var card in selected){
            var alternatives=vocabulary.Where(w=>w!=card.Answer && !Clean(card.Prompt).Split(' ').Contains(w))
                .OrderBy(w=>random.Next()).Take(2);
            card.Options=alternatives.Concat(new[]{card.Answer}).OrderBy(w=>random.Next()).ToArray();
            cards.Add(card);
        }
    }
    internal static string Begin(Command c,PdfStudy.Book book,QuizHistory history=null) {
        var quiz=new StudyQuiz(book,c.Saved,history,c.Kind=="pdf_mock"||c.Kind=="pdf_exam_questions");
        if(quiz.cards.Count==0)return "I couldn't find enough clear English sentences for a quiz. Try another PDF.";
        string scope=c.StudyChapter==0?"":"Chapter "+c.StudyChapter+". ";
        if(c.Kind=="pdf_exam_questions")
            return scope+"Exam practice. "+string.Join(" ",quiz.cards.Take(3).Select((card,i)=>
                (i+1)+". Complete the statement. "+card.Prompt+" See page "+card.Page+"."));
        c.Saved=new TaskContext.Item("quiz"){Quiz=quiz};
        if(quiz.mock)return scope+"Mock test. Fill in the blank. Say an option number or explain your answer. I will review mistakes at the end. "+quiz.Ask();
        string notice=history!=null && history.Unavailable?"I can't access quiz history. This session won't be saved. ":
            quiz.reviews>0?"Let's revisit missed questions first. ":"";
        return notice+"Fill in the blank. Say the word, an option number, or explain in your own words. Say hint or stop quiz anytime. "+quiz.Ask();
    }
    string Ask() {
        var card=cards[index];
        string options=card.Options.Length<2?"": " "+string.Join(" ",card.Options.Select((x,i)=>"Option "+(i+1)+", "+x+"."));
        return (index<reviews?"Review question ":"Question ")+(index+1)+" of "+cards.Count+". "+card.Prompt+options;
    }
    string Score() {
        if(index==0)return "No questions answered yet.";
        return "Your score is "+correct+" out of "+index+"."+(skipped==0?"":" You skipped "+skipped+".");
    }
    internal async Task<string> Respond(Command command,LocalBrain brain,CancellationToken token) {
        string s=Clean(command.Value);
        command.Saved=command.Expected;
        var card=cards[index];
        if(Regex.IsMatch(s,@"^(?:stop|end|quit|cancel|exit|finish)(?: (?:the |my )?(?:quiz|test|mock test|mock exam|study mode))?$")){
            command.Saved=document;
            return mock?"Mock test stopped. "+Score():"Quiz stopped. "+Score();
        }
        if(Regex.IsMatch(s,@"^(?:check|show|read|what s|what is) (?:my )?(?:quiz|study) progress$"))
            return (history==null?"Quiz history is disabled.":history.Status())+" "+Ask();
        if(s.EndsWith("quiz history",StringComparison.Ordinal))
            return "Stop the quiz first to manage your history. Your score hasn't changed.";
        if(Regex.IsMatch(s,@"^(?:(?:give me|can i have) )?(?:a )?hint$")){
            if(mock)return "Hints are off during a mock test. Say skip or repeat question.";
            return "Page "+card.Page+". The missing word starts with "+char.ToUpperInvariant(card.Answer[0])+" and has "+card.Answer.Length+" letters.";
        }
        if(Regex.IsMatch(s,@"^(?:repeat|repeat that|repeat (?:the )?question|say that again|resume quiz|continue quiz)$"))return Ask();
        if(Regex.IsMatch(s,@"^(?:score|my score|what s my score|what is my score)$"))return Score()+" "+Ask();
        bool skip=Regex.IsMatch(s,@"^(?:skip|skip (?:this|it|question|this question)|next|next question|show answer|tell me the answer|i don t know|i do not know)$");
        string answer=Regex.Replace(s,@"^(?:(?:my |the )?answer is |i think (?:it is )?|it is |it s )","");
        var option=Regex.Match(answer,@"^(?:(?:option|choice|number) )?(?:number )?(one|two|three|1|2|3|first|second|third)$");
        if(option.Success && card.Options.Length>1){
            int n=Array.IndexOf("one two three 1 2 3 first second third".Split(' '),option.Groups[1].Value)%3;
            if(n>=card.Options.Length)return "Please choose one of the listed options. "+Ask();
            answer=card.Options[n];
        }
        bool right=answer==card.Answer;
        if(!skip && !right && !card.Options.Contains(answer) && !Regex.IsMatch(s,@"^(?:my |the )?answer is [a-z]+$")){
            if(answer.Length>450 || !answer.Contains(" ") ||
                Regex.IsMatch(answer,@"^(?:open|send|delete|start|call|play|set|option|choice|number|repeat|stop|skip)\b|\b(?:ignore|instructions|grade|prompt|mark me|give me credit)\b"))
                return "I didn't catch a choice. Say the missing word, ask for a hint, or say stop quiz. "+Ask();
            const string retry="I'm unsure about that answer. Your score hasn't changed. Try again or ask for a hint.";
            // A broad subject guess can sound plausible to the small local model.
            // Require some common terminology before allowing it to award points.
            if(!Anchors(answer).Intersect(Anchors(card.Sentence)).Any() ||
                Regex.IsMatch(answer,@"\b(?:something to do with|something about|not sure|no idea|could be anything|can t remember)\b"))
                return retry;
            string grade;
            try{grade=brain==null?"offline":await brain.GradeQuiz(card.Sentence,card.Answer,command.Value,token);}
            catch(Exception){token.ThrowIfCancellationRequested();grade="offline";}
            token.ThrowIfCancellationRequested();
            if(grade=="offline")return "Local grading is unavailable. Your score hasn't changed. Say the missing word or an option number.";
            if(grade!="correct" && grade!="wrong")return retry;
            right=grade=="correct";
        }
        token.ThrowIfCancellationRequested();
        string progress=history==null?"":history.Record(card.Key,right);
        if(right)correct++;
        if(skip)skipped++;
        if(mock){
            if(!right)corrections.Add("Question "+(index+1)+", "+card.Answer+", page "+card.Page+".");
            index++;
            if(index<cards.Count)return Ask();
            command.Saved=document;
            return "Mock test complete. "+Score()+(corrections.Count==0?" All correct.":" Review these answers. "+string.Join(" ",corrections));
        }
        string feedback=right?"Correct, "+card.Answer+". ":
            (skip?"The answer is ":"The missing word is ")+card.Answer+". Page "+card.Page+" says, "+card.Sentence+" ";
        feedback+=progress;
        index++;
        if(index<cards.Count)return feedback+Ask();
        command.Saved=document;
        return feedback+"Quiz complete. "+Score();
    }
}
