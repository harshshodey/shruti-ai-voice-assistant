using System;
using System.Globalization;
using System.Text.RegularExpressions;

// Each rule consumes the entire selected question. Never dispatch PDF text as a user command.
internal sealed class WordProblem {
    internal string Original,Topic,Rule,Substitution,Answer,Explanation;
    internal const string Guidance="Select one complete question with its numbers and units. I can solve linear or quadratic equations, number puzzles, percentages, ratios, average speed and rectangles.";
    static string Number(decimal n){return n.ToString("0.######",CultureInfo.InvariantCulture);}
    static string Divide(decimal p,decimal q){
        decimal v=p/q;
        if(decimal.Round(v,6)*q==p)return Number(v);
        return Number(p)+" / "+Number(q)+" ≈ "+Number(v);
    }
    static string Spoken(string s){return s.Replace("≈","approximately").Replace(" / "," divided by ").Replace("²"," squared").Replace("km/h","kilometres per hour");}
    static decimal Get(Match m,int i){return decimal.Parse(m.Groups[i].Value,CultureInfo.InvariantCulture);}
    const string Num=@"([0-9]{1,6})";
    static string Normalize(string s){
        s=Regex.Replace(s.Trim().ToLowerInvariant(),@"\s+"," ");
        s=Regex.Replace(s,@"^(?:(?:question|q)\.?\s*)?\d{1,3}[.)]\s+","");
        s=Regex.Replace(s,@"^(?:solve|find the roots of|solve for x|solve the equation)\s*[:;,]?\s+","");
        return s.TrimEnd('.','?','!').Trim();
    }
    internal static Command Selected(string raw){
        if(string.IsNullOrWhiteSpace(raw)||raw.Length>500)return null;
        string s=Normalize(raw);
        string eq=EquationScan.Canonical(s);
        if(eq!="")return new Command("math_tutor","solve "+eq);
        return Try(raw)==null?null:new Command("math_tutor","word "+raw.Trim());
    }
    internal static WordProblem Try(string raw){
        if(string.IsNullOrWhiteSpace(raw)||raw.Length>500)return null;
        string s=Normalize(raw);
        s=Regex.Replace(s,@"\b(?:one hundred|zero|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|(?:twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety)(?:[ -](?:one|two|three|four|five|six|seven|eight|nine))?)\b",token=>{
            int v;return QuantityFacts.TryPercentage(token.Value,out v)?v.ToString():token.Value;
        });
        s=Regex.Replace(s,@"[.,;]\s+"," ");
        var result=new WordProblem{Original=Regex.Replace(raw.Trim(),@"\s+"," ")};
        var m=Regex.Match(s,@"^(?:what is |find |calculate )?"+Num+@"\s*(?:%|percent|per cent) of "+Num+"$");
        if(m.Success){
            decimal a=Get(m,1),b=Get(m,2);
            result.Topic="Percentages";result.Rule="Part = whole × rate / 100";
            result.Substitution=b+" × "+a+" / 100";
            result.Answer=Number(a*b/100);
            result.Explanation="Percent means out of a hundred. Multiply "+b+" by "+a+", then divide by a hundred. The answer is "+result.Answer+".";
            return result;
        }
        m=Regex.Match(s,@"^(?:divide|split|share) "+Num+@" (?:in|into) (?:the |a )?ratio (?:of )?"+Num+@"\s*(?::|to)\s*"+Num+"$");
        if(m.Success){
            decimal total=Get(m,1),a=Get(m,2),b=Get(m,3);
            if(a==0||b==0)return null;
            result.Topic="Ratios";result.Rule="One part = total / sum of weights";
            result.Substitution=total+" / ("+a+" + "+b+") = "+Divide(total,a+b);
            result.Answer=Divide(total*a,a+b)+"   and   "+Divide(total*b,a+b);
            result.Explanation="There are "+(a+b)+" parts. Divide "+total+" by "+(a+b)+", then multiply by "+a+" and "+b+" respectively. The shares are "+Spoken(result.Answer)+".";
            return result;
        }
        m=Regex.Match(s,@"^(?:(?:a|the) (?:car|train|bus|cyclist|runner) (?:travels|travels a distance of|covers|runs) |(?:find|calculate) (?:the )?average speed (?:for |over )?)"+Num+@"\s*(km|kilometres?|kilometers?|m|metres?|meters?) in "+Num+@"\s*(hours?|hrs?|minutes?|mins?|seconds?|secs?)(?: (?:find|calculate|what is|what's) (?:(?:the|its) )?(?:average )?speed)?$");
        if(m.Success){
            decimal distance=Get(m,1),time=Get(m,3);
            if(time==0)return null;
            bool km=m.Groups[2].Value.StartsWith("k");
            string t=m.Groups[4].Value;
            decimal seconds=time*(t.StartsWith("h")?3600:t.StartsWith("m")?60:1);
            string unit=km?"km/h":"m/s";
            result.Topic="Average speed";result.Rule="Average speed = distance / time";
            result.Substitution=distance+(km?" km / (":" m / (")+seconds+(km?" / 3600) h":") s");
            result.Answer=Divide(distance*(km?3600:1),seconds)+" "+unit;
            result.Explanation="Divide distance by elapsed time. "+(km?"Use hours for kilometres per hour. ":"Use seconds for metres per second. ")+"The average speed is "+Spoken(result.Answer.Replace("m/s","metres per second"))+".";
            return result;
        }
        m=Regex.Match(s,@"^(?:find|calculate|what is) (?:the )?(area|perimeter) of (?:a |the )?rectangle (?:with |of )?(?:length )?"+Num+@"\s*(cm|m|mm|centimetres?|centimeters?|metres?|meters?) (?:and |by )(?:width |breadth )?"+Num+@"\s*\3$");
        if(m.Success){
            decimal l=Get(m,2),w=Get(m,4);
            if(l==0||w==0)return null;
            string u=m.Groups[3].Value;
            if(u.Length>2)u=u[0]=='c'?"cm":"m";
            bool area=m.Groups[1].Value=="area";
            result.Topic=area?"Rectangle area":"Rectangle perimeter";
            result.Rule=area?"Area = length × width":"Perimeter = 2 × (length + width)";
            result.Substitution=area?l+" × "+w:"2 × ("+l+" + "+w+")";
            result.Answer=(area?l*w:2*(l+w))+" "+u+(area?"²":"");
            result.Explanation=(area?"Multiply the two sides and use square units. ":"Add the two sides and double the sum. ")+"The "+m.Groups[1].Value+" is "+Spoken(result.Answer)+".";
            return result;
        }
        m=Regex.Match(s,@"^(twice|double|thrice|triple|[0-9]{1,6} times) (?:a |the )?number (plus|minus|increased by|decreased by) "+Num+@" (?:is|equals|is equal to) "+Num+@"(?: (?:find|what is) (?:the |that )?number)?$");
        if(m.Success){
            string times=m.Groups[1].Value;
            decimal a=times=="twice"||times=="double"?2:times=="thrice"||times=="triple"?3:decimal.Parse(times.Split(' ')[0]);
            if(a==0)return null;
            bool minus=m.Groups[2].Value=="minus"||m.Groups[2].Value=="decreased by";
            decimal offset=Get(m,3),right=Get(m,4),balance=right+(minus?offset:-offset);
            result.Topic="Find the number";result.Rule=a+"x"+(minus?" − ":" + ")+offset+" = "+right;
            result.Substitution=a+"x = "+right+(minus?" + ":" − ")+offset+" = "+balance;
            result.Answer="x = "+Divide(balance,a);
            result.Explanation="Let x be the number. "+(minus?"Add ":"Subtract ")+offset+(minus?" to":" from")+" both sides. That leaves "+a+" times x equal to "+balance+". Divide by "+a+". So x equals "+Spoken(Divide(balance,a))+".";
            return result;
        }
        return null;
    }
}
