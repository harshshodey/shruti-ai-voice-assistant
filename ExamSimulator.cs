using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

// Voice practice with a clock independent of Shruti's short conversational context.
internal sealed class ExamSimulator {
    internal sealed class Question {
        internal string Topic,Prompt,Why,Id,Subject;
        internal string[] Options;
        internal int Answer,Points,Part;
        internal int Choice=-1;
        internal bool Skipped;
        internal decimal Earned {get{return Choice<0?0m:Choice==Answer?Points:Points==1?0m:-Points/4m;}}
    }
    readonly Func<double> clock;
    readonly Random random;
    readonly List<Question> paper=new List<Question>();
    readonly List<Question> missed=new List<Question>();
    double deadline;
    double started;
    bool drill,full;
    internal ExamHistory History=new ExamHistory();
    internal Question[] MathsBank(){
        var bank=new ExamSimulator(null,random.Next()){drill=true,nimcet=true};
        bank.Build();
        return bank.paper.Where(q=>q.Subject=="Mathematics").ToArray();
    }
    int index,review;
    bool nimcet,changed;
    string summary,revision;
    internal bool Active {get;private set;}
    internal int CorrectOption {get{return paper[index].Answer+1;}}
    internal decimal Score {get{return paper.Sum(q=>q.Earned);}}
    internal ExamSimulator(Func<double> now=null,int? seed=null){
        var timer=Stopwatch.StartNew();
        clock=now??(()=>timer.Elapsed.TotalSeconds);
        random=seed.HasValue?new Random(seed.Value):new Random();
    }
    internal static Command Parse(string input){
        string s=Clean(input);
        if(Regex.IsMatch(s,@"^(?:start|begin|take|launch)(?: a| an| my| the)? (?:(?:full(?:[ -]length)?|120 question|one hundred (?:and )?twenty question) (?:nimcet|insit)|nimcet full(?:[ -]length)?) (?:(?:mock|practice) )?(?:test|exam|paper)$"))
            return new Command("exam_start","full");
        if(Regex.IsMatch(s,@"^(?:how is my preparation going|how s my preparation going|(?:show|read|check) (?:my )?exam (?:progress|history|analytics))$"))return new Command("exam_stats","progress");
        if(Regex.IsMatch(s,@"^(?:which subject am i weakest in|what is my weakest subject|show my weak topics)$"))return new Command("exam_stats","weak");
        if(Regex.IsMatch(s,@"^compare (?:my |the )?last (?:five|5) (?:mock )?(?:exams|tests|mocks)$"))return new Command("exam_stats","compare");
        if(Regex.IsMatch(s,@"^(?:show |give me |read )?(?:my )?weekly (?:exam|performance|mock) report$"))return new Command("exam_stats","weekly");
        if(Regex.IsMatch(s,@"^(?:am i ready for (?:my |the )?exams?|check my exam readiness|how ready am i)$"))return new Command("exam_stats","ready");
        if(Regex.IsMatch(s,@"^(?:test me on my mistakes|retry my mistakes|practice my mistakes)$"))return new Command("exam_stats","retry");
        s=Regex.Replace(s,@"^((?:start|begin|take|launch) an )insit (?=mock (?:test|exam)$)","$1nimcet ");
        var start=Regex.Match(s,@"^(?:start|begin|take|launch)(?: a| an| my| the)? (?:timed )?(bca|nimcet) (?:timed )?(?:(?:mock|practice) )?(?:test|exam|exam simulator)$");
        if(start.Success)return new Command("exam_start",start.Groups[1].Value);
        if(s=="resume exam"||s=="continue exam")return new Command("exam_review","score");
        if(Regex.IsMatch(s,@"^(?:show|read|repeat|give)(?: me)? (?:my |the |last )?exam (?:report|results?|score)$"))return new Command("exam_review","score");
        if(Regex.IsMatch(s,@"^(?:review|explain|show)(?: my| the)? (?:exam )?mistakes$"))return new Command("exam_review","first");
        if(s=="next mistake"||s=="repeat mistake")return new Command("exam_review",s);
        if(s=="what should i revise"||s=="what should i revise first"||s=="exam revision advice")return new Command("exam_review","advice");
        return null;
    }
    static string Clean(string input){
        string s=Regex.Replace(Command.Clean(input).ToLowerInvariant(),@"[.,!?;:]+"," ").Trim();
        s=Regex.Replace(s,@"^(start|begin|take|launch) a(?=b *c *a\b)","$1 a ");
        s=Regex.Replace(s,@"\bn *i *[mn] *[cs] *e *t\b","nimcet");
        return Regex.Replace(Regex.Replace(s,@"\bb *c *a\b","bca"),@"\s+"," ");
    }
    static string BcaSubject(string topic){
        switch(topic){
            case "Stacks":case "Queues":case "Complexity":case "Binary search":return "Data structures and algorithms";
            case "SQL":case "Database keys":return "Databases";
            case "Inheritance":case "Encapsulation":case "Recursion":case "C programming":return "Programming";
            default:return topic;
        }
    }
    void Pick(int part,int marks,int count,params string[] bank){
        if(nimcet){
            var extra=part==0?NimcetBank.Maths:part==1?NimcetBank.Reasoning:marks==6?NimcetBank.Computers:NimcetBank.English;
            if(full){
                // Sample the introductory pool. Retain the harder problems in each long paper.
                int intro=extra.Length*3/10;
                bank=bank.Concat(extra.Take(intro)).OrderBy(x=>random.Next()).Take(intro).Concat(extra.Skip(intro)).ToArray();
                count=extra.Length;
            }else bank=bank.Concat(extra).ToArray();
        }
        foreach(var entry in bank.OrderBy(x=>random.Next()).Take(drill?bank.Length:count)){
            var fields=entry.Split('|');
            var options=fields.Skip(2).Take(4).OrderBy(x=>random.Next()).ToArray();
            paper.Add(new Question{Topic=fields[0],Prompt=fields[1],Options=options,Answer=Array.IndexOf(options,fields[2]),Why=fields[6],
                Id=QuizHistory.Fingerprint(fields[1]),Subject=!nimcet?BcaSubject(fields[0]):part==0?"Mathematics":part==1?"Reasoning":marks==6?"Computer awareness":"English",
                Part=drill?0:part,Points=drill?1:marks});
        }
    }
    void Build(){
        if(!nimcet){
            Pick(0,1,10,
                "Stacks|Which structure removes the most recently added item first?|Stack|Queue|Min heap|Sorted list|A stack follows last in, first out. Trace two pushes and a pop.",
                "SQL|Which SQL clause filters groups after aggregation?|Having|Where|Order by|From|Having tests groups. Where filters individual rows before grouping.",
                "Binary search|What condition is needed for ordinary binary search on an array?|Sorted values|Unique values|An even length|Only positive values|The ordering tells you which half to eliminate. Duplicates are allowed.",
                "Operating systems|Which scheduler assigns the CPU in fixed time slices in circular order?|Round robin|First come first served|Shortest job first|Nonpreemptive priority|Round robin cycles through ready processes using a time quantum.",
                "Computer networks|Which transport protocol provides an ordered reliable byte stream?|TCP|UDP|IP|ARP|TCP uses sequence numbers, acknowledgements and retransmission to deliver bytes in order.",
                "Inheritance|Which concept lets a derived class reuse a base class interface?|Inheritance|Recursion|Indexing|Normalization|Inheritance models an is-a relationship. A bus can inherit from vehicle.",
                "Number systems|What is binary one zero one one in decimal?|11|9|13|7|The active place values are eight, two and one. Their sum is eleven.",
                "Database keys|Which key identifies each row and cannot contain null values?|Primary key|Foreign key|Secondary index|Sort key|A primary key enforces uniqueness and non-null values.",
                "C programming|What is the first valid index of a nonempty array in C?|Zero|One|Minus one|The array length|C array indexing counts offsets from the start, beginning with zero.",
                "Complexity|How many times does an inner loop of four iterations run across five outer iterations?|20|9|16|25|Each of five outer iterations runs the inner loop four times. Multiply five by four.",
                "Recursion|What stops a recursive function from calling itself indefinitely?|Base case|Header file|Global variable|Function prototype|A base case returns without another recursive call. Each step must approach it.",
                "Encapsulation|What protects object state behind controlled operations?|Encapsulation|Iteration|Sorting|Scheduling|Encapsulation lets an object validate changes instead of exposing its data directly.",
                "Queues|A queue receives four, six and eight in order. Which leaves first?|Four|Six|Eight|None|A regular queue serves the earliest arrival first.");
            return;
        }
        Pick(0,12,5,
            "Matrices|A two by two matrix has rows three, one and two, four. Find its determinant.|10|14|8|12|Multiply three by four and subtract one times two.",
            "Probability|Two fair coins are tossed independently. What is the probability of exactly one head?|One half|One quarter|Three quarters|One|Heads tails and tails heads are two of four equally likely outcomes.",
            "Sets|Two sets have six and nine elements and share four. How many elements are in their union?|11|15|19|5|Add six and nine, then subtract the four shared elements once.",
            "Calculus|What is the derivative of x cubed at x equals two?|12|8|6|4|The derivative is three times x squared. Substituting two gives twelve.",
            "Logarithms|What is the logarithm of thirty two to base two?|5|4|6|16|Two raised to the fifth power is thirty two.",
            "Combinations|How many pairs can be selected from five people if order does not matter?|10|20|25|5|Five times four counts ordered pairs. Divide by two to remove the reversed duplicates.",
            "Coordinate geometry|Find the slope of a line through one comma two and three comma eight.|3|2|6|4|Divide the change in y, six, by the change in x, two.",
            "Quadratic equations|What is the sum of the roots of x squared minus seven x plus ten equals zero?|7|10|Minus seven|5|The sum equals the negative coefficient of x divided by the leading coefficient.");
        Pick(1,6,4,
            "Ordering|Asha is taller than Ravi. Ravi is taller than Jo. Who is shortest?|Jo|Ravi|Asha|Cannot tell|The order from tallest to shortest is Asha, Ravi, Jo.",
            "Logical reasoning|All roses are flowers. No flower is a stone. Which follows?|No rose is a stone|All stones are roses|Some roses are stones|All flowers are roses|Roses are a subset of flowers, which excludes all stones.",
            "Number series|Complete the pattern of doubling and adding one. Two, five, eleven, twenty three.|47|46|45|49|Double twenty three to get forty six, then add one.",
            "Directions|You face north, turn right twice, then left once. Which way do you face?|East|West|North|South|The turns take you east, south and finally east.",
            "Coding patterns|Each letter moves one place forward in the alphabet. What does B become?|C|A|D|Z|Moving one position forward from B gives C.",
            "Calendar reasoning|Today is Tuesday. What day is it in seventeen days?|Friday|Thursday|Monday|Saturday|Two weeks leave the day unchanged. Three more days after Tuesday gives Friday.");
        Pick(2,6,2,
            "Number systems|How many distinct bit patterns can four bits represent?|16|4|8|32|Each bit has two states. Two to the power four equals sixteen.",
            "Memory|Which storage normally loses its contents when power is switched off?|RAM|ROM|Solid state drive|Optical disc|Ordinary working RAM is volatile and needs power to retain its contents.",
            "Logic gates|Which gate outputs one only when both binary inputs are one?|AND|OR|Exclusive OR|NAND|The AND truth table has one true row, where both inputs are true.",
            "Data units|How many bits are in a standard byte?|Eight|Four|Sixteen|Two|One standard byte consists of eight bits.");
        Pick(2,4,1,
            "English vocabulary|Which word is closest in meaning to concise?|Brief|Lengthy|Vague|Delayed|Concise means expressing an idea clearly in few words.",
            "English grammar|Choose the correct verb. Each of the students blank a book.|Has|Have|Having|Were|Each is singular, so the verb is has.",
            "English vocabulary|Which word is opposite in meaning to scarce?|Abundant|Rare|Limited|Insufficient|Scarce means in short supply. Abundant means plentiful.");
    }
    static string Marks(decimal value){return value.ToString("0.#",CultureInfo.InvariantCulture);}
    string TimeLeft(){
        int seconds=Math.Max(0,(int)Math.Ceiling(deadline-clock()));
        return seconds/60+" minutes and "+seconds%60+" seconds left in this part.";
    }
    string Ask(){
        var q=paper[index];
        return "Question "+(index+1)+" of "+paper.Count+". "+q.Prompt+" "+
            string.Join(". ",q.Options.Select((x,i)=>"Option "+(i+1)+", "+x))+".";
    }
    string Part(){
        int part=paper[index].Part;
        if(full)return new[]{"Maths. Seventy minutes.","Reasoning. Thirty minutes.","Computer awareness and English. Twenty minutes."}[part]+" "+Ask();
        return (nimcet?new[]{"Maths. Seven minutes.","Reasoning. Three minutes.","Computer awareness and English. Two minutes."}[part]:"Ten minutes. No negative marks.")+" "+Ask();
    }
    int Duration(int part){return drill?paper.Count*60:nimcet?new[]{420,180,120}[part]*(full?10:1):600;}
    string Finish(bool expired){
        Active=false;changed=false;review=0;
        missed.AddRange(paper.Where(q=>q.Choice!=q.Answer));
        int correct=paper.Count-missed.Count,wrong=missed.Count(q=>q.Choice>=0);
        summary=(expired?"Time is up. ":"Exam complete. ")+Marks(Score)+" out of "+paper.Sum(q=>q.Points)+" marks. "+
            correct+" correct, "+wrong+" incorrect, "+(missed.Count-wrong)+" unanswered.";
        var priorities=missed.GroupBy(q=>q.Topic).OrderByDescending(g=>g.Sum(q=>q.Points-q.Earned)).Take(3).Select(g=>g.Key);
        revision=missed.Count==0?"Full marks. Try another timed set.":"Revise "+string.Join(", then ",priorities)+
            ". Spend five minutes per topic, starting with the most marks lost. "+
            (wrong>0?"Explain why each wrong choice fails. ":"")+
            (missed.Count>wrong?"Retry unanswered questions without a timer. ":"")+"Say review my mistakes.";
        summary+=History.Save(new ExamHistory.Attempt{
            Course=full?"NIMCET full":nimcet?"NIMCET":"BCA",Score=Score,Drill=drill,
            Seconds=(int)Math.Max(0,Math.Min(clock(),deadline)-started),
            Items=paper.Select(q=>new ExamHistory.Result{Id=q.Id,Topic=q.Topic,Subject=q.Subject,
                Status=q.Choice<0?0:q.Choice==q.Answer?1:-1}).ToArray()});
        return summary+" "+revision;
    }
    // A late answer must never be applied to the first question of a new part.
    internal string Tick(){
        if(!Active)return null;
        double now=clock();
        while(now>=deadline){
            int part=paper[index].Part;
            while(index<paper.Count&&paper[index].Part==part)index++;
            if(index==paper.Count)return Finish(true);
            deadline+=Duration(paper[index].Part);
            changed=true;
        }
        if(!changed)return null;
        changed=false;
        pendingPart=true;
        return "Part time is up. Say resume exam. "+TimeLeft();
    }
    bool pendingPart;
    string Correction(Question q){
        return "Question "+(paper.IndexOf(q)+1)+". "+q.Topic+". "+q.Prompt+" "+
          (q.Choice>=0?"You chose "+q.Options[q.Choice]+". ":q.Skipped?"Skipped. ":"Unanswered. ")+
          "Answer: "+q.Options[q.Answer]+". "+q.Why+" Marks: "+Marks(q.Earned)+".";
    }
    internal string Report(){
        if(Active)return TimeLeft()+"\n\n"+Ask();
        if(summary==null)return History.Describe("progress");
        string sections=full?"\n\n"+string.Join("\n",paper.GroupBy(q=>q.Subject).Select(g=>g.Key+"   "+Marks(g.Sum(q=>q.Earned))+" / "+g.Sum(q=>q.Points))):"";
        return summary+sections+"\n\n"+revision+"\n\n"+string.Join("\n\n",missed.Select(Correction));
    }
    internal string Run(Command command){
        if(!Active&&command.Kind=="exam_stats"){
            if(command.Value!="retry")return History.Describe(command.Value);
            var pending=History.Pending().ToArray();
            if(pending.Length==0)return History.Describe("retry");
            var bank=new ExamSimulator{drill=true};
            bank.Build();bank.nimcet=true;bank.Build();
            var selected=pending.Join(bank.paper,r=>r.Id,q=>q.Id,(r,q)=>q).Take(5).ToList();
            if(selected.Count==0)return History.Describe("retry");
            paper.Clear();paper.AddRange(selected);missed.Clear();summary=revision=null;index=0;pendingPart=false;
            drill=true;nimcet=false;full=false;Active=true;started=clock();deadline=started+Duration(0);
            return "Mistake practice. One minute per question overall. No penalty. "+Ask();
        }
        if(!Active && command.Kind=="exam_start"){
            drill=false;
            full=command.Value=="full";
            nimcet=full||command.Value=="nimcet";
            paper.Clear();missed.Clear();summary=revision=null;index=0;pendingPart=false;
            Build();Active=true;started=clock();deadline=started+Duration(0);
            return (full?"Full NIMCET practice. Two hours. Wrong answers cost a quarter of their marks. ":nimcet?"NIMCET mini exam. A wrong answer costs a quarter of its marks. ":"BCA practice exam. ")+
                "Say option one through four, skip, or finish exam. "+Part();
        }
        if(!Active){
            if(summary==null)return Report();
            if(command.Value=="score"||command.Kind=="exam_answer")return summary+" "+revision;
            if(command.Value=="advice"||missed.Count==0)return revision;
            if(command.Value=="first")review=0;
            if(command.Value=="next mistake"){
                if(review+1>=missed.Count)return "Review complete. "+revision;
                review++;
            }
            return Correction(missed[review])+(review+1<missed.Count?" Say next mistake.":"");
        }
        string boundary=Tick();
        if(!Active)return boundary;
        string text=Clean(command.Value);
        if(Regex.IsMatch(text,@"^(?:finish|end|submit|stop|cancel|quit)(?: (?:my |the )?(?:mock )?(?:exam|test))?$"))return Finish(false);
        if(pendingPart){pendingPart=false;return "New part. "+TimeLeft()+" "+Ask();}
        if(Regex.IsMatch(text,@"^(?:time left|time remaining|how much time (?:is left|do i have|remains))$"))return TimeLeft();
        if(Regex.IsMatch(text,@"^(?:repeat|repeat (?:that|(?:the )?question)|resume exam|continue exam)$"))return Ask();
        var m=Regex.Match(text,@"^(?:(?:my |the )?answer is |i choose )?(?:(?:option|choice|number) )?(one|two|three|four|[1-4]|[abcd])$");
        bool skip=Regex.IsMatch(text,@"^(?:skip|skip (?:this|question|this question)|next question|pass)$");
        if(!m.Success&&!skip)return "No answer recorded. Say option one through four, repeat question, time left, skip, or finish exam.";
        var current=paper[index];
        if(skip)current.Skipped=true;
        else current.Choice=Array.IndexOf("one two three four 1 2 3 4 a b c d".Split(' '),m.Groups[1].Value)%4;
        index++;
        if(index==paper.Count)return Finish(false);
        if(current.Part==paper[index].Part)return Ask();
        deadline=clock()+Duration(paper[index].Part);
        return Part();
    }
}
