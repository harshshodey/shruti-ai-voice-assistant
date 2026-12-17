using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

// Only curriculum labels, page numbers and original exercises go into the output.
internal static class PastPapers {
    sealed class Topic {
        internal readonly string Name,Question,Answer;
        internal readonly Regex Pattern;
        internal Topic(string name,string pattern,string question,string answer){
            Name=name;Question=question;Answer=answer;
            Pattern=new Regex(@"\b(?:"+pattern+@")\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        }
    }
    static readonly Topic[] bank={
        new Topic("Abstraction","abstraction","A user calls printReport without seeing how the file is formatted. What design principle does this illustrate?","Abstraction exposes the operation while hiding implementation details behind an interface."),
        new Topic("Inline functions","inline functions?","Does the C++ inline keyword guarantee removal of function call overhead?","No. The compiler decides whether to substitute the body at a particular call site."),
        new Topic("Inheritance","inheritance|derived class","Model a bus and a vehicle using inheritance. Which class should contain the registration number?","Vehicle is the base class. Bus inherits the registration number and adds bus-specific data such as seat capacity."),
        new Topic("Encapsulation","encapsulation|data hiding","How would you prevent an object from having a negative seat count?","Keep the count private and validate all updates, including initialization, before storing a value."),
        new Topic("Polymorphism","polymorphism|dynamic binding","Why can a call to draw through a Shape reference produce a circle or a square?","Runtime dispatch selects the override belonging to the actual object when the base method is virtual."),
        new Topic("Overloading","overload(?:ing|ed)?","Can two C++ functions with identical parameter types differ only in return type? Give a valid alternative.","No. Change the parameter list, for example print(int) and print(double)."),
        new Topic("Constructors","constructors?|destructors?","When is a local C++ object initialized and when is it destroyed?","Its constructor runs at initialization. Its destructor runs on leaving scope, including normal stack unwinding."),
        new Topic("Virtual functions","virtual (?:member )?(?:functions?|methods?|destructors?)","Why give a C++ base class a virtual destructor?","Deleting a derived object through a base pointer then invokes the derived destructor before the base destructor."),
        new Topic("Friend functions","friend functions?","Does a friend function become a member of the class that grants friendship?","No. The declaration grants access to private and protected members without making that function a member."),
        new Topic("Exceptions","exceptions?|exception handling","How do throw and catch cooperate when a file fails to open?","The failing operation can throw an exception. A matching handler catches it and reports or handles the failure."),
        new Topic("Templates","templates?","Why use a function template for swapping two values?","One implementation can serve multiple compatible types, with type checking during compilation."),
        new Topic("SQL","sql|select query|group by","Write a query to count students by city in Students(city, name).","SELECT city, COUNT(*) FROM Students GROUP BY city;"),
        new Topic("Normalization","normalization|normalisation|normal form|bcnf","A student table repeats the department name for every student. What update problem could occur?","One rename may leave inconsistent rows. Store department details separately using a department key."),
        new Topic("Stacks","stacks?|lifo","Push 3, 5 and 8 onto an empty stack. Pop twice. What remains?","8 and 5 leave in that order. Only 3 remains."),
        new Topic("Queues","queues?|fifo","Enqueue 3, 5 and 8. Dequeue once and enqueue 2. What is at the front?","5. The first item, 3, leaves first."),
        new Topic("Binary search","binary search","Trace binary search for 7 in [1, 3, 5, 7, 9].","Compare 5 first. Search the right half and compare 7 using the lower midpoint."),
        new Topic("Linked lists","linked lists?","How can you insert a node at the front of a singly linked list?","Point the new node to the current head, then update the head to the new node."),
        new Topic("Deadlocks","deadlocks?","Two processes each wait for a lock held by the other. Suggest a prevention rule.","Acquire locks in a common order to prevent circular wait."),
        new Topic("Computer networks","tcp|udp|computer networks?","Why might a file transfer use TCP?","TCP supplies an ordered byte stream with loss detection and retransmission."),
        new Topic("Matrices","matrix|matrices|determinants?","Find the determinant of a two by two matrix with rows (3, 2) and (1, 4).","3 times 4 minus 2 times 1 equals 10."),
        new Topic("Probability","probability|probabilities","Two fair coins are tossed independently. Find the probability of exactly one head.","HT and TH are two of four equally likely outcomes, so the probability is 1/2."),
        new Topic("Permutations and combinations","permutations?|combinations?|ncr|npr","How many teams of three can be formed from six people?","Order is irrelevant. Six choose three equals 20."),
        new Topic("Sets","set theory|union of sets|intersection of sets|venn diagram","Two sets have 7 and 9 elements with 3 in common. Find the union size.","7 + 9 - 3 = 13."),
        new Topic("Trigonometry","trigonometry|trigonometric|sin x|cos x|tan x","For acute x with sin x = 3/5, find cos x.","The positive square root of 1 minus 9/25 is 4/5."),
        new Topic("Calculus",@"differentiate(?!\s+(?:between|among|the following))\s+(?:x\b|y\b|sin\b|cos\b|tan\b|log\b|f\s*\()|differentiation|derivatives?|definite integral|indefinite integral|integrate\s+(?:x|y|sin|cos)|calculus","Differentiate x cubed plus 4x and evaluate at x = 2.","The derivative is 3x squared plus 4, giving 16."),
        new Topic("Quadratic equations","quadratic(?: equations?)?|discriminant","Find the roots of x squared minus 5x plus 6.","The factors are (x - 2) and (x - 3). The roots are 2 and 3."),
        new Topic("Coordinate geometry","coordinate geometry|straight line|slope of|equation of (?:a |the )?line","Find the slope through (1, 2) and (4, 8).","The rise is 6 and the run is 3. The slope is 2."),
        new Topic("Logarithms","logarithms?|log base","If log base 2 of x is 5, find x.","x is 2 to the fifth power, or 32."),
        new Topic("Number systems","binary number|decimal to binary|hexadecimal|octal","Convert decimal 26 to binary.","26 equals 16 + 8 + 2, so the binary representation is 11010."),
        new Topic("Logical reasoning","logical reasoning|syllogism|blood relation","All tutors are readers. Some readers are writers. Must some tutors be writers?","No. The readers who write could all be outside the tutor group.")
    };
    internal static Command Parse(string input,TaskContext.Item item){
        string s=Regex.Replace(input,@"\bb[. ]*c[. ]*a\b\.?","bca");
        s=Regex.Replace(s,@"\bn[. ]*i[. ]*[mn][. ]*[cs][. ]*e[. ]*t\b\.?","nimcet");
        var m=Regex.Match(s,@"^(?:analy[sz]e|compare|review|(?:make|create|generate) (?:a )?practice paper from) (?:my |the )?(?:first )?(two|three|2|3) (?:(bca|nimcet) )?(?:(?:past|previous year|question|exam) )*(?:papers|pdfs for (?:bca|nimcet))$");
        if(!m.Success)return null;
        string course=m.Groups[2].Value;
        if(course=="")course=s.EndsWith("nimcet")?"nimcet":s.EndsWith("bca")?"bca":"";
        if(course=="")return new Command("context_help","Say analyze the first two BCA papers or analyze the first two NIMCET papers."){Saved=item};
        return new Command("pdf_papers",course.ToUpperInvariant()){Expected=item,StudyChapter=m.Groups[1].Value=="three"||m.Groups[1].Value=="3"?3:2};
    }
    internal static async Task<string> Run(Command c,LocalFiles files,StudyPlanner planner,
        Func<string,CancellationToken,PdfStudy.Book> extract,string folder,CancellationToken token){
        string[] paths;
        string issue=files.SelectStudySet(c,c.StudyChapter,out paths);
        if(issue!=null)return issue;
        var papers=new List<string[]>();
        var fingerprints=new HashSet<string>();
        foreach(string path in paths){
            token.ThrowIfCancellationRequested();
            PdfStudy.Book book;
            try{book=await Task.Run(()=>extract(path,token),token);}
            catch(OperationCanceledException){throw;}
            catch(Exception){return "I couldn't read all the papers. Please check the local PDF reader.";}
            if(book.error!=null||book.limited||book.pages==null||book.pages.All(string.IsNullOrWhiteSpace))
                return "Paper "+(papers.Count+1)+" is incomplete, locked or has no readable text. Choose searchable PDFs.";
            var pages=book.pages.Select(s=>Regex.Replace(s.ToLowerInvariant(),@"\s+"," ").Trim()).ToArray();
            if(!fingerprints.Add(QuizHistory.Fingerprint(string.Join(" ",pages))))
                return "Two papers have the same text. Choose different papers so the counts are accurate.";
            papers.Add(pages);
        }
        var plan=new Dictionary<string,string>();
        string warning="";
        try{if(planner!=null)plan=planner.RevisionTopics(c.Value);}
        catch(Exception){warning="I couldn't read your plan, so I used paper counts alone. ";}
        var topics=new List<Tuple<Topic,string[],string>>();
        foreach(var topic in bank){
            token.ThrowIfCancellationRequested();
            var hits=new List<string>();
            for(int i=0;i<papers.Count;i++){
                int page=Array.FindIndex(papers[i],s=>topic.Pattern.IsMatch(s));
                if(page>=0)hits.Add("Paper "+(i+1)+", p. "+(page+1));
            }
            if(hits.Count==0)continue;
            string status=plan.Where(p=>p.Key==topic.Name.ToLowerInvariant()||topic.Pattern.IsMatch(p.Key))
                .Select(p=>p.Value).OrderByDescending(x=>x=="weak").FirstOrDefault()??"";
            topics.Add(Tuple.Create(topic,hits.ToArray(),status));
        }
        if(topics.Count==0)return "I didn't recognize supported topics in these PDFs. No practice paper was created.";
        var ranked=topics.OrderByDescending(t=>t.Item2.Length+(t.Item3=="weak"?1:0)-(t.Item3=="done"?1:0))
            .ThenByDescending(t=>t.Item3=="weak").ThenByDescending(t=>t.Item2.Length).ThenBy(t=>t.Item1.Name).ToArray();
        var report=new {papers=paths.Select(Path.GetFileName).ToArray(),topics=ranked.Select(t=>new{
            name=t.Item1.Name,hits=t.Item2,status=t.Item3,question=t.Item1.Question,answer=t.Item1.Answer}).ToArray()};
        int repeated=topics.Count(t=>t.Item2.Length>1);
        string summary=warning+repeated+" recurring topics found. Revise "+string.Join(", ",ranked.Take(3).Select(t=>
            t.Item1.Name+(t.Item3=="weak"?" marked weak":"")+" in "+t.Item2.Length+" of "+paths.Length+" papers"))+". ";
        return summary+await DocumentCreator.Run(new Command("desktop_doc_paper",c.Value),null,token,folder,null,report);
    }
}
