using System;
using System.Linq;
using System.Text.RegularExpressions;

internal sealed class CodingTutor {
    internal static readonly string[] Subjects={"C","C++","Python","Java","SQL","Data structures"};
    readonly Func<DateTimeOffset> now;
    readonly Random rng=new Random();
    DateTimeOffset expiry;
    int subject=2,lesson,previous=-1,score,total;
    bool answered;
    internal bool Active {get{return now()<expiry;}}
    internal string Subject {get{return Subjects[subject];}}
    internal string Title,Example,Prompt,Hint,Explanation,Feedback;
    internal int Expected;
    internal string Stats {get{return score+" / "+total+" correct";}}
    internal CodingTutor(Func<DateTimeOffset> clock){now=clock;}
    static string Clean(string s){
        s=Command.Clean(s).ToLowerInvariant().TrimEnd('.','?','!',':',',',';').Replace("c plus plus","c++").Replace("c + +","c++").Replace("c plus-plus","c++").Replace("sequel","sql");
        s=Regex.Replace(s,@"\bsee(?= |$|\+)","c");
        return Regex.Replace(s,@"\bs[. ]*q[. ]*l\b","sql");
    }
    static Command Action(string value){return new Command("coding",value);}
    internal static Command Parse(string input){
        string s=Clean(input);
        if(Regex.IsMatch(s,@"^(?:open|start|launch) (?:the |my )?(?:coding|programming) tutor$"))return Action("open");
        if(Regex.IsMatch(s,@"^(?:review my code|check my code|explain my (?:code|programming error|compiler error))$"))return Action("review");
        var m=Regex.Match(s,@"^(?:teach me|practise|practice|quiz me on|start|give me (?:a|an)) (c\+\+|c|python|java|sql|data structures)(?: programming)?(?: (loops|arrays|filters|counting|stacks|queues|exercise|lesson|practice|basics))?$");
        if(!m.Success)return null;
        int index=Array.FindIndex(Subjects,x=>x.ToLowerInvariant()==m.Groups[1].Value);
        string topic=m.Groups[2].Value;
        if(Regex.IsMatch(topic,@"^(loops|arrays|filters|counting|stacks|queues)$")&&
            !(index<4&&(topic=="loops"||topic=="arrays")||index==4&&(topic=="filters"||topic=="counting")||index==5&&(topic=="stacks"||topic=="queues")))return null;
        return Action("start "+index+((topic=="arrays"||topic=="counting"||topic=="queues")?" 1":" 0"));
    }
    internal Command Resolve(string input){
        var direct=Parse(input);
        if(direct!=null)return direct;
        if(!Active)return null;
        string s=Clean(input);
        if(Regex.IsMatch(s,@"^(?:give me (?:a |an )?)?(?:hint|a hint|clue)$"))return Action("hint");
        if(Regex.IsMatch(s,@"^(?:show (?:the |me the )?(?:solution|answer)|explain (?:it|the answer|the code)|why)$"))return Action("answer");
        if(Regex.IsMatch(s,@"^(?:next (?:exercise|question|problem)|another one|give me another exercise)$"))return Action("next");
        if(s=="next lesson"||s=="next topic")return Action("topic");
        if(s=="stop tutoring"||s=="stop coding"||s=="close coding tutor")return Action("stop");
        int n;
        if(QuantityFacts.TryPercentage(Regex.Replace(s,@"^(?:my answer is |the answer is |option |it prints |answer )",""),out n))return Action("guess "+n);
        End();return null;
    }
    internal void End(){expiry=DateTimeOffset.MinValue;}
    internal string Run(string action){
        expiry=now().AddMinutes(10);
        if(action=="stop"){End();return "Coding lesson closed.";}
        if(action.StartsWith("start ")){
            var args=action.Split(' ');subject=int.Parse(args[1]);lesson=int.Parse(args[2]);Generate();
        }else if(Title==null)Generate();
        else if(action=="topic"||action=="next"){if(action=="topic")lesson=1-lesson;Generate();}
        if(action=="review")return Feedback="Choose Review code. Paste your code, what it should do and the error, then choose Review locally.";
        if(action=="hint")return Feedback=Hint;
        if(action=="answer"){answered=true;return Feedback=Explanation;}
        if(action.StartsWith("guess ")){
            if(answered)return Feedback="This question is complete. "+Explanation+" Say next exercise.";
            int n;
            if(!int.TryParse(action.Substring(6),out n))return Feedback="Enter a whole number.";
            answered=true;total++;if(n==Expected)score++;
            return Feedback=(n==Expected?"Correct. ":"You answered "+n+". ")+Explanation+" Say next exercise.";
        }
        return Feedback=Subject+". "+Title+". "+Prompt+" Say your answer, or ask for a hint.";
    }
    void Generate(){
        int n;do{n=rng.Next(3,11);}while(n==previous);
        previous=n;answered=false;
        if(subject<4&&lesson==0){
            Title="Counting with loops";
            string output=subject==0?"printf(\"%d\", sum);":subject==1?"std::cout << sum;":"System.out.println(sum);";
            Example=subject==2?"total = 0\nfor i in range(1, "+n+"):\n    total += i\nprint(total)":
                "int sum = 0;\nfor (int i = 1; i < "+n+"; i++) {\n    sum += i;\n}\n"+output;
            Prompt="Start at zero. Add each integer from one up to, but excluding, "+n+". What is printed?";
            Hint="The last number added is "+(n-1)+". Make a running total after each addition.";
            Expected=n*(n-1)/2;
            Explanation="There are "+(n-1)+" terms. The last is "+(n-1)+". Multiply "+(n-1)+" by "+n+" and divide by two. The output is "+Expected+".";
        }else if(subject<4){
            Title="Zero-based indexing";
            string values=n+", "+(n+3)+", "+(n+6)+", "+(n+9);
            int i=rng.Next(1,4);
            Example=subject==2?"values = ["+values+"]\nprint(values["+i+"])":
                (subject==3?"int[] values":"int values[]")+" = {"+values+"};\n"+
                (subject==3?"System.out.println(values["+i+"]);":subject==0?"printf(\"%d\", values["+i+"]);":"std::cout << values["+i+"];");
            Prompt="The values are "+values+". Which value is at index "+i+"?";
            Hint="Index zero is the first element. Move right one position for each increase in the index.";
            Expected=n+3*i;Explanation="Index "+i+" means position "+(i+1)+" when counting from one. The value is "+Expected+".";
        }else if(subject==4){
            Title=lesson==0?"Filtering rows":"Counting non-null values";
            string vals=(n-2)+", "+n+", "+(n+1)+", "+(n+4)+", NULL";
            string op=lesson==0?(n%2==0?">=":">"):"";
            Example="-- scores.mark contains "+vals+"\nSELECT COUNT("+(lesson==0?"*":"mark")+")\nFROM scores"+(lesson==0?"\nWHERE mark "+op+" "+n:"")+";";
            Prompt="The marks are "+vals+". "+(lesson==0?"How many are "+(op==">"?"above ":"at least ")+n+"?":"How many does count of mark return?");
            Hint="Null means missing. "+(lesson==0?"Check whether equality is allowed.":"Count of a column skips missing entries.");
            Expected=lesson==1?4:op==">"?2:3;
            Explanation=lesson==1?"Four entries have a value. Count star would include all five rows.":"The test "+(op==">"?"excludes ":"includes ")+n+". Null does not pass the comparison. The count is "+Expected+".";
        }else{
            bool stack=lesson==0;Title=stack?"Stacks":"Queues";
            string put=stack?"push":"enqueue",take=stack?"pop":"dequeue";
            Example=put+"("+n+")\n"+put+"("+(n+2)+")\n"+take+"()\n"+put+"("+(n+5)+")\nprint("+take+"())";
            Prompt="Insert "+n+" then "+(n+2)+". Remove one item. Insert "+(n+5)+". What is removed next?";
            Hint=stack?"A stack removes the newest item first.":"A queue removes the oldest item first.";
            Expected=stack?n+5:n+2;Explanation=Hint+" First remove "+(stack?n+2:n)+". The next removal returns "+Expected+".";
        }
    }
}
