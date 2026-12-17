using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

// Arithmetic grounding, not canned answers or intent routing. No service or model is called here.
internal static class QuantityFacts {
    const string Unit=@"(?:seconds?|minutes?|hours?|days?)";
    static readonly Regex quantities=new Regex(@"(?<![\w.,])(?<n>\d+(?:\.\d+)?)\s*(?<u>"+Unit+@")\b",RegexOptions.IgnoreCase);
    static decimal Factor(string unit) {return unit.ToLowerInvariant().StartsWith("day")?86400:unit.ToLowerInvariant().StartsWith("hour")?3600:unit.ToLowerInvariant().StartsWith("minute")?60:1;}
    internal static bool TryPercentage(string text,out int value) {
        value=0;
        if(!Regex.IsMatch(text,@"^(?:[0-9]{1,3}|[a-z]+(?:[ -][a-z]+){0,2})$"))return false;
        string number=NumericWords(text+" percent");
        return int.TryParse(number.Substring(0,number.Length-8),NumberStyles.None,CultureInfo.InvariantCulture,out value) && value<=100;
    }
    static string NumericWords(string text) {
        var words=new Dictionary<string,int>();string[] small="zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen".Split(' ');for(int i=0;i<small.Length;i++)words[small[i]]=i;
        string[] tens="twenty thirty forty fifty sixty seventy eighty ninety".Split(' ');for(int i=0;i<tens.Length;i++)words[tens[i]]=20+i*10;
        string vocabulary=string.Join("|",words.Keys)+"|hundred|thousand|and|minus|negative|point";
        return Regex.Replace(text,@"\b(?:"+vocabulary+@")(?:[ -]+(?:"+vocabulary+@"))*(?=\s+(?:"+Unit+@"|percent)\b)",m=>{
            var tokens=m.Value.ToLowerInvariant().Split(new[]{' ','-'},StringSplitOptions.RemoveEmptyEntries);
            long total=0,group=0;int previous=-1;bool invalid=false;
            foreach(string word in tokens) {
                int value;
                if(word=="and"){if(group==0)invalid=true;continue;}
                if(word=="hundred"){if(group<1 || group>9 || previous<1 || previous>9)invalid=true;group*=100;previous=100;continue;}
                if(word=="thousand"){if(group<1 || group>999 || total>0)invalid=true;total=group*1000;group=0;previous=-1;continue;}
                if(!words.TryGetValue(word,out value)){invalid=true;continue;}
                if(previous>=0 && previous!=100 && !(previous>=20 && previous<=90 && previous%10==0 && value>0 && value<10))invalid=true;
                group+=value;previous=value;
            }
            // A marker prevents matching only a suffix of an unsupported spoken quantity.
            return invalid?"unsupportedquantity":(total+group).ToString(CultureInfo.InvariantCulture);
        },RegexOptions.IgnoreCase);
    }
    internal static bool TryTimerSeconds(string text,out int seconds) {
        seconds=0;
        if(text.Length>80)return false;
        var parts=Regex.Match(text.Trim(),@"^(?<part>.+?\s+(?:seconds?|minutes?|hours?))(?:\s+(?:and\s+)?(?<part>.+?\s+(?:seconds?|minutes?|hours?))){0,2}$");
        if(!parts.Success)return false;
        decimal total=0;var units=new HashSet<decimal>();
        foreach(Capture part in parts.Groups["part"].Captures) {
            var match=Regex.Match(NumericWords(part.Value),@"^(?<n>\d+(?:\.\d+)?)\s+(?<u>seconds?|minutes?|hours?)$");
            decimal amount;
            if(!match.Success || !decimal.TryParse(match.Groups["n"].Value,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out amount) || amount>86400)return false;
            decimal factor=Factor(match.Groups["u"].Value);
            if(!units.Add(factor))return false;
            total+=amount*factor;
        }
        if(total<1 || total>86400 || total!=decimal.Truncate(total))return false;
        seconds=(int)total;
        return true;
    }
    static decimal? QuestionSeconds(string question) {
        if(Regex.IsMatch(question,@"(?:[-+]\s*\d|\b(?:minus|negative)\b)",RegexOptions.IgnoreCase))return null;
        var matches=quantities.Matches(NumericWords(question));if(matches.Count!=1)return null;decimal number;if(!decimal.TryParse(matches[0].Groups["n"].Value,NumberStyles.Number,CultureInfo.InvariantCulture,out number) || number>100000000)return null;
        return number*Factor(matches[0].Groups["u"].Value);
    }
    public static string Context(string question) {
        var seconds=QuestionSeconds(question);if(!seconds.HasValue)return "";
        return " Verified arithmetic for the duration in this question: "+seconds.Value.ToString("0.########",CultureInfo.InvariantCulture)+" seconds = "+(seconds.Value/60).ToString("0.########",CultureInfo.InvariantCulture)+" minutes = "+(seconds.Value/3600).ToString("0.########",CultureInfo.InvariantCulture)+" hours. Explain the concept naturally. If a conversion is useful, use these verified values; do not invent other conversions or unnecessary numeric examples.";
    }
    public static bool Consistent(string question,string answer) {
        var expected=QuestionSeconds(question);if(!expected.HasValue)return true;
        string text=NumericWords(answer);
        var claims=Regex.Matches(text,@"\b(?:equals?|equivalent to|approximately|roughly|about|is)\s+(?<d>\d+(?:\.\d+)?\s*"+Unit+@"(?:\s*(?:and|,)\s*\d+(?:\.\d+)?\s*"+Unit+@")*)",RegexOptions.IgnoreCase);
        foreach(Match claim in claims) {
            decimal actual=0;foreach(Match part in quantities.Matches(claim.Groups["d"].Value)){decimal amount;if(!decimal.TryParse(part.Groups["n"].Value,NumberStyles.Number,CultureInfo.InvariantCulture,out amount) || amount>100000000)return false;actual+=amount*Factor(part.Groups["u"].Value);}
            if(Math.Abs(actual-expected.Value)>Math.Max(0.05m,expected.Value*0.02m))return false;
        }
        return true;
    }
}
