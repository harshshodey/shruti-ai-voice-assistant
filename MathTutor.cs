using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;

// The recognizer supplies text. Only a complete, bounded polynomial is evaluated.
internal sealed class MathTutor {
    readonly ExamSimulator exam;
    readonly Func<DateTimeOffset> now;
    DateTimeOffset until;
    ExamSimulator.Question question;
    string title,steps,alternative,shortcut,topic,lastId,filter;
    bool waiting;
    internal int[] Polynomial {get;private set;}
    internal WordProblem Worked {get;private set;}
    internal int SourcePage {get;private set;}
    internal string Topic {get{return topic;}}
    internal string Problem {get{return title;}}
    internal bool IsPractice {get{return question!=null;}}
    internal bool Waiting {get{return waiting;}}
    internal string Reply {get;private set;}
    internal string Request {get;private set;}
    internal bool Listening {get{return now()<until;}}
    internal void End(){until=DateTimeOffset.MinValue;}
    internal MathTutor(ExamSimulator simulator,Func<DateTimeOffset> clock){exam=simulator;now=clock;}
    const string Help="Say solve two x plus three equals eleven, teach me probability, or practise my weak maths topics.";
    static string Clean(string input){
        return Command.Clean(input).TrimEnd('!','?','.').ToLowerInvariant().Replace("practice ","practise ").Replace("math ","maths ");
    }
    internal static Command Parse(string input){
        string s=Clean(input).TrimEnd(':',',',';');
        if(Regex.IsMatch(s,@"^(?:solve|select|choose|pick|open|read) (?:(?:a|an|the|this|my) )?(?:(?:maths|word|pdf|textbook) )?(?:question|problem|equation) (?:from|in|on) (?:a |the |my |this )?(?:p\.?\s*d\.?\s*f|textbook)(?: textbook)?$|^(?:open|start|solve) (?:a |the )?(?:pdf question|textbook question|word problem)$"))
            return new Command("math_pdf",s.EndsWith("word problem")?"text":"file");
        var word=Regex.Match(s,@"^(?:solve|explain) (?:this |the |a )?word problem[ ,:.-]+(.+)$");
        if(word.Success)return new Command("math_tutor","word "+word.Groups[1].Value);
        if(WordProblem.Try(s)!=null)return new Command("math_tutor","word "+s);
        var photo=Regex.Match(s,@"^(?:read|scan|solve|open) (?:(?:the|this|my|a|an) )?(?:(?:handwritten|hand written|written|maths) )?(?:equation|maths problem|math problem)(?: (?:from|in|on) (?:my |the |a |this )?(photo|picture|image|file|clipboard|screenshot|screen|notebook))?$");
        if(photo.Success&&(photo.Groups[1].Success||s.Contains("written")||s.StartsWith("scan ")))
            return new Command("math_scan",Regex.IsMatch(photo.Groups[1].Value,"^(clipboard|screenshot)$")?"clipboard":photo.Groups[1].Value=="screen"?"screen":"file");
        var graph=Regex.Match(s,@"^(?:plot|graph|draw|show)(?: me)? (?:(?:the |a )?graph of )?(?:y\s*(?:=|equals|is equal to)\s*)?([^=]*x[^=]*)$");
        if(graph.Success&&Regex.IsMatch(graph.Groups[1].Value,@"(?:\bx\b|\dx|x²)")&&
            (s.StartsWith("graph ")||s.StartsWith("plot ")||s.Contains("graph of ")||s.Contains("y equals ")||s.Contains("y=")))
            return new Command("math_tutor","plot "+graph.Groups[1].Value);
        var shape=Regex.Match(s,@"^(?:draw|show|teach)(?: me)? (?:a |an |the )?(?:diagram of (?:a |an )?)?(circle|ellipse|parabola|right triangle|right angled triangle|triangle)$");
        if(shape.Success)return new Command("math_tutor","teach "+(s.EndsWith("triangle")?"trigonometry":s.EndsWith("circle")?"circles":shape.Groups[1].Value));
        if(Regex.IsMatch(s,@"^(?:start |open )?(?:the )?maths tutor$"))return new Command("math_tutor","help");
        if(s.Length<=300&&Regex.IsMatch(s,@"^(?:solve|show me how to solve) .*(?:=|\bequals?\b|\bis equal to\b|\bx\b|\dx|²)"))
            return new Command("math_tutor",s);
        if(Regex.IsMatch(s,@"^(?:practise (?:my )?(?:weak )?(?:nimcet )?maths?(?: topics| mistakes)?|test me on (?:my )?(?:weak )?maths?(?: topics| mistakes)?|give me a maths question)$"))
            return new Command("math_tutor","practice");
        var m=Regex.Match(s,@"^(teach me|explain|what is the formula for|give me the formula for|practise|test me on) (.+)$");
        if(m.Success&&Rules.ContainsKey(m.Groups[2].Value))
            return new Command("math_tutor",(m.Groups[1].Value=="practise"||m.Groups[1].Value=="test me on"?"practice ":"teach ")+m.Groups[2].Value);
        return null;
    }
    internal Command Resolve(string input){
        string s=Clean(input);
        var c=Parse(s);
        if(c!=null)return c;
        if(Listening){
            if(s=="close maths tutor"||s=="close the lesson")return new Command("math_tutor","stop");
            if(Polynomial!=null&&(s=="show the graph"||s=="show me the graph"||s=="plot it"))return new Command("math_tutor","graph");
            if(Regex.IsMatch(s,@"^(?:(?:show me |give me |use |try )?(?:an? |the )?(?:shortcut|another method|different method|alternative method|formula|hint|solution|answer|next question|another one)|repeat question|explain (?:it|that)(?: again)?|show (?:the )?steps|stop(?: tutoring| maths tutor)?)$"))
                return new Command("math_tutor",s);
            if(waiting&&Regex.IsMatch(s,@"^(?:my answer is )?(?:option |choice )?(?:one|two|three|four|[1-4abcd])$"))return new Command("math_tutor",s);
        }
        until=DateTimeOffset.MinValue;
        return null;
    }
    internal string[] Rows(){
        if(title==null)return new[]{"Try saying",Help};
        return new[]{"Problem",title,"Method",waiting?shortcut:steps,"Another way",waiting?null:alternative,"Shortcut",waiting?null:shortcut};
    }
    internal string Run(Command cmd){
        Request=cmd.Value;
        Reply=Respond(cmd);
        if(cmd.SourcePage>0||cmd.Value.StartsWith("solve ")||cmd.Value.StartsWith("plot ")||cmd.Value.StartsWith("word ")||cmd.Value.StartsWith("teach ")||IsPractice||cmd.Value=="help")
            SourcePage=cmd.SourcePage;
        return Reply;
    }
    string Respond(Command cmd){
        string s=cmd.Value;
        until=now().AddMinutes(10);
        if(s.StartsWith("stop")){until=DateTimeOffset.MinValue;waiting=false;return "Maths tutor stopped.";}
        if(s=="help"){Reset();return Help;}
        if(s.StartsWith("word ")){
            Reset();
            Worked=WordProblem.Try(s.Substring(5));
            if(Worked==null)return "Could you repeat that with all the numbers, units and what to find? "+WordProblem.Guidance;
            title=Worked.Original;topic=Worked.Topic;
            steps=Worked.Explanation;shortcut=Worked.Rule;
            return steps;
        }
        if(s.StartsWith("plot ")){
            string answer=Solve("solve "+s.Substring(5)+" equals zero");
            if(Polynomial==null)return answer;
            return (Polynomial[2]==0?"The line meets the horizontal axis wherever y is zero. ":
                Polynomial[2]>0?"This parabola opens upwards. ":"This parabola opens downwards. ")+answer;
        }
        if(s=="graph")return "The graph shows the left side minus the right side. Where it meets the horizontal axis, the equation is true. "+steps;
        if(s.StartsWith("solve ")||s.StartsWith("show me how to solve "))return Solve(s);
        if(s.StartsWith("teach ")){
            Reset();
            topic=s.Substring(6);title=topic;filter=topic;
            steps=shortcut=Rules[topic];
            switch(topic){
                case "trigonometry":steps="Look at the angle marked theta. The opposite side is three, the adjacent side is four and the hypotenuse is five. So sine is three fifths, cosine is four fifths and tangent is three quarters.";break;
                case "coordinate geometry":steps="The horizontal change is four and the vertical change is three. The slope is three quarters. The distance is the square root of sixteen plus nine, which is five.";break;
                case "circles":steps="The line from the centre to the edge is the radius, r. Double it for the diameter. Multiply the diameter by pi for circumference, or multiply the squared radius by pi for area.";break;
                case "ellipse":steps="The middle dot is the centre. The two outer dots are the foci. Subtract b squared from a squared and take the square root to find the distance from the centre to either focus.";break;
                case "parabola":steps="V is the vertex and F is the focus. The vertical dashed line is the directrix. Each point on the curve is equally far from the focus and the directrix.";break;
            }
            return steps+" Say next question to practise.";
        }
        if(s=="practice"||s.StartsWith("practice ")||s.Contains("next question")||s.Contains("another one")){
            if(s.StartsWith("practice"))filter=s.Length>8?s.Substring(9):null;
            return Practice();
        }
        if(s.Contains("hint")||s.Contains("formula")||s.Contains("shortcut"))return shortcut??Help;
        if(s=="repeat question")return title??Help;
        if(waiting){
            var answer=Regex.Match(s,@"\b(one|two|three|four|[1-4abcd])$");
            if(!answer.Success){waiting=false;return steps;}
            int choice=Array.IndexOf("one two three four 1 2 3 4 a b c d".Split(' '),answer.Value)%4;
            bool ok=choice==question.Answer;
            waiting=false;
            var warning=exam.History.Save(new ExamHistory.Attempt{Course="NIMCET",Drill=true,Score=ok?1:0,
                Items=new[]{new ExamHistory.Result{Id=question.Id,Topic=question.Topic,Subject=question.Subject,Status=ok?1:-1}}});
            return (ok?"Correct. ":"You chose "+question.Options[choice]+". ")+steps+warning+" Say next question to continue.";
        }
        if(s.Contains("method"))return alternative??shortcut??Help;
        return steps??Help;
    }
    void Reset(){Worked=null;Polynomial=null;waiting=false;question=null;title=steps=shortcut=alternative=topic=filter=null;}
    string Practice(){
        var bank=exam.MathsBank().Where(q=>filter==null||Rules[q.Topic]==Rules[filter]).ToArray();
        if(bank.Length==0)return "No practice question for that topic yet. Say practise maths.";
        var other=bank.Where(q=>q.Id!=lastId).ToArray();
        if(other.Length>0)bank=other;
        question=exam.History.Pending().Join(bank,r=>r.Id,q=>q.Id,(r,q)=>q).FirstOrDefault()??bank[0];
        Worked=null;Polynomial=null;lastId=question.Id;topic=question.Topic;waiting=true;alternative=null;
        title=topic+". "+question.Prompt+" "+string.Join(". ",question.Options.Select((v,i)=>"Option "+(i+1)+", "+v))+".";
        shortcut=Rules[topic];
        steps="Option "+(question.Answer+1)+", "+question.Options[question.Answer]+". "+question.Why;
        return title+" Say an option number, hint, or show steps.";
    }
    static readonly Dictionary<string,string> Rules=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
        {"Matrices","For a two by two determinant, multiply the main diagonal and subtract the product of the other diagonal. Scaling every row by k multiplies an n by n determinant by k to the power n."},
        {"Probability","For equally likely outcomes, divide favourable cases by total cases. For example, exactly one head in two fair tosses gives two out of four. Without replacement, update the counts after each draw."},
        {"Conditional probability","Restrict the sample space to the known event. Divide the probability of both events by the probability of the known event, provided it is positive."},
        {"Sets","A set of n elements has two to the n subsets. For two sets, add their sizes and subtract the overlap once to find the union."},
        {"Calculus","The derivative gives the slope. For x raised to n, multiply by n and lower the exponent by one. For example, x cubed becomes three x squared."},
        {"Differentiation","The derivative gives the slope. For x raised to n, multiply by n and lower the exponent by one. For example, x cubed becomes three x squared."},
        {"Logarithms","Log base b of y asks what exponent turns b into y. Since two cubed is eight, log base two of eight is three."},
        {"Combinations","When order does not matter, choose r from n using n factorial divided by the product of r factorial and n minus r factorial. For at least conditions, subtract the unwanted cases."},
        {"Coordinate geometry","Find the changes in x and y. Divide the change in y by the nonzero change in x for slope. For distance, square both changes, add and take the square root."},
        {"Quadratic equations","For a x squared plus b x plus c equals zero, the roots are negative b plus or minus the square root of b squared minus four a c, all over two a. Their sum is negative b over a and product is c over a."},
        {"Quadratics","For a x squared plus b x plus c equals zero, the roots are negative b plus or minus the square root of b squared minus four a c, all over two a. Their sum is negative b over a and product is c over a."},
        {"Binomial theorem","In one plus a x raised to n, the coefficient of x to the r is n choose r times a to the r."},
        {"Circles","Complete each square. In standard form the squared horizontal and vertical distances from the centre add to the radius squared."},
        {"Complex numbers","The square of i is negative one. For a plus b i, the modulus is the square root of a squared plus b squared."},
        {"Counting","Decide if order matters. Multiply choices across successive steps. Split into disjoint cases when restrictions change those choices."},
        {"Ellipse","For major and minor semiaxes a and b, find c by taking the square root of a squared minus b squared. Eccentricity equals c divided by a."},
        {"Functions","Apply the innermost function first. For injections remove each used output. For onto functions subtract assignments missing one or more outputs, accounting for overlaps."},
        {"Inclusion and exclusion","Add both counts and subtract the overlap once for either event, or twice for exactly one."},
        {"Inequalities","For positive k, absolute value of an expression below k means the expression lies strictly between negative k and k."},
        {"Integration","For a definite integral, evaluate an antiderivative at the upper bound and subtract its value at the lower bound. For area between curves, integrate the upper curve minus the lower."},
        {"Limits","Substitute first. For zero over zero try factoring, rationalising with the conjugate or using sine x over x approaching one in radians."},
        {"Parabola","Compare y squared equals four a x. The focus is at a comma zero and the vertex is the origin."},
        {"Permutation","For distinct objects in a line use n factorial. Divide by factorials of repeated counts. For distinct objects in a circle fix one object before arranging the rest."},
        {"Permutations","For distinct objects in a line use n factorial. Divide by factorials of repeated counts. For distinct objects in a circle fix one object before arranging the rest."},
        {"Relations","A relation is a subset of ordered pairs. For sets of sizes m and n, each of the m times n pairs can be included or excluded."},
        {"Sequences","In an arithmetic progression, term n equals the first term plus n minus one times the common difference. The sum is n times the average of the first and last terms."},
        {"Series","For an infinite geometric series with absolute ratio below one, divide the first term by one minus the ratio. For polynomial sums split the terms first."},
        {"Statistics","For a median sort first and take the middle value or average the middle pair. For variance, multiplying all data by k scales variance by k squared."},
        {"Trigonometry","Sine squared plus cosine squared equals one. Sine of twice an angle equals twice its sine times its cosine. Tangent is sine divided by cosine when defined."},
        {"Vectors","For a dot product multiply corresponding components and add. Alternatively multiply both lengths by the cosine of the included angle."},
    };

    static string Normalize(string s){
        s=Regex.Replace(s,@"^(?:show me how to )?solve (?:for x[, :]+)?(?:the equation )?","");
        s=Regex.Replace(s.Replace("²","^2").Replace('−','-'),@"\b(?:is equal to|equals to|equals|equal to)\b","=");
        s=Regex.Replace(s,@"\b(?:minus|negative)\b","-");
        s=Regex.Replace(s,@"\bplus\b","+");
        s=Regex.Replace(s,@"x\s*(?:squared|square|to the power (?:two|2))\b","x^2");
        s=Regex.Replace(s,@"\b[a-z]+(?:[ -](?:one|two|three|four|five|six|seven|eight|nine))?\b",m=>{
            int n;return QuantityFacts.TryPercentage(m.Value,out n)?n.ToString():m.Value;
        });
        s=Regex.Replace(s,@"(?<=\d)\s*(?:times|\*)\s*(?=x)","");
        if(Regex.IsMatch(s,@"\d\s+\d"))return "";
        return s.Replace(" ","");
    }
    static bool Collect(string side,int direction,int[] terms){
        int at=0;
        foreach(Match m in Regex.Matches(side,@"([+-]?)(?:(\d{0,3})x(\^2)?|(\d{1,3}))")){
            if(m.Index!=at||(at>0&&m.Groups[1].Length==0))return false;
            int degree=m.Groups[4].Success?0:m.Groups[3].Success?2:1;
            string digits=m.Groups[degree==0?4:2].Value;
            terms[degree]+=direction*(m.Groups[1].Value=="-"?-1:1)*(digits==""?1:int.Parse(digits));
            at+=m.Length;
        }
        return at>0&&at==side.Length;
    }
    static string Fraction(long p,long q){
        if(q<0){p=-p;q=-q;}
        long x=Math.Abs(p),y=q;
        while(y!=0){long r=x%y;x=y;y=r;}
        return (p/x).ToString()+(q==x?"":" over "+(q/x));
    }
    internal static bool ValidEquation(string text){
        if(string.IsNullOrEmpty(text)||text.Length>90||!Regex.IsMatch(text,@"^[0-9x +\-^=]+$")||!text.Contains("x")||Regex.IsMatch(text,@"\d +\d"))return false;
        var sides=text.Replace(" ","").Split('=');
        var terms=new int[3];
        return sides.Length==2&&Collect(sides[0],1,terms)&&Collect(sides[1],-1,terms);
    }
    string Solve(string input){
        Reset();
        string[] sides=Normalize(input).Split('=');
        var terms=new int[3];
        if(sides.Length!=2||!input.Contains("x")||!Collect(sides[0],1,terms)||!Collect(sides[1],-1,terms)){
            until=DateTimeOffset.MinValue;
            return "I couldn't read that equation. Use whole number coefficients and x or x squared. Try solve two x plus three equals eleven.";
        }
        Polynomial=terms;
        title=sides[0]+" = "+sides[1];
        long a=terms[2],b=terms[1],c=terms[0];
        if(a==0){
            if(b==0)return steps=c==0?"Both sides simplify to the same expression. Every real x works.":"The x terms cancel, leaving "+c+" equals zero. There is no solution.";
            string root=Fraction(-c,b);
            shortcut="For b x plus c equals zero, divide negative c by b. Here that gives "+root+".";
            alternative="Divide the collected equation by "+b+" first. That gives x plus "+Fraction(c,b)+" equals zero. Subtract "+Fraction(c,b)+" to get "+root+".";
            return steps="Collect the x terms on the left and constants on the right. "+b+" times x equals "+(-c)+". Divide both sides by "+b+". x equals "+root+".";
        }
        filter="quadratics";
        long d=b*b-4*a*c,r=(long)Math.Sqrt(Math.Abs(d));
        string roots;
        if(d>=0&&r*r==d){
            string first=Fraction(-b+r,2*a),second=Fraction(-b-r,2*a);
            roots=d==0?"One repeated root, "+first+".":"The roots are "+first+" and "+second+".";
        }else{
            roots=(d<0?"No real roots. The complex roots are ":"The roots are ")+"open bracket "+(-b)+" plus or minus "+(d<0?"i times ":"")+"the square root of "+Math.Abs(d)+" close bracket, divided by "+(2*a)+".";
        }
        shortcut=d<0?"The discriminant is negative, so there are no real solutions.":d==0?"The discriminant is zero. Divide negative b by twice a for the repeated root "+Fraction(-b,2*a)+".":
            "Look for two numbers with sum "+Fraction(-b,a)+" and product "+Fraction(c,a)+". "+roots;
        alternative="Complete the square. Multiply the equation by "+(4*a)+" and add "+(b*b)+" to both sides. The square of the quantity "+(2*a)+" x plus "+b+" equals "+d+". Take both square roots and isolate x. "+roots;
        return steps="Move everything to the left. The coefficients a, b and c are "+a+", "+b+" and "+c+". The discriminant is b squared minus four a c. That gives "+(b*b)+" minus "+(4*a*c)+", or "+d+". Use negative b plus or minus the square root of that result, all over "+(2*a)+". "+roots;
    }
}
