using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

// A local calendar draft, never an unverified claim of cloud-calendar insertion.
internal static class CalendarSkill {
    internal static Command Parse(string text) {
        var match=Regex.Match(text,@"^(?:add|put|schedule|export) (?<title>.+?) (?:to|on|in) (?:my |the )?calendar (?<when>.+)$",RegexOptions.IgnoreCase);
        if(!match.Success)match=Regex.Match(text,@"^(?:create|add|schedule) (?:a |an )?calendar event (?:for )?(?<title>.+?) (?<when>(?:today|tomorrow|monday|tuesday|wednesday|thursday|friday|saturday|sunday|every day|every (?:monday|tuesday|wednesday|thursday|friday|saturday|sunday)) at .+)$",RegexOptions.IgnoreCase);
        if(!match.Success)match=Regex.Match(text,@"^schedule (?!.*\b(?:reminder|alarm|timer)\b)(?:a |an )?(?<title>.+?) (?<when>(?:today|tomorrow|day after tomorrow|monday|tuesday|wednesday|thursday|friday|saturday|sunday) at .+)$",RegexOptions.IgnoreCase);
        if(match.Success)return new Command(text.StartsWith("export ",StringComparison.OrdinalIgnoreCase)?"calendar_draft":"calendar_add",match.Groups["title"].Value+"\n"+match.Groups["when"].Value);
        if(Regex.IsMatch(text,@"^(?:add|put|note|schedule|create|set)\b.*\bcalendar\b",RegexOptions.IgnoreCase))return new Command("calendar_help","");
        return null;
    }
    static string Escape(string value){return value.Replace("\\","\\\\").Replace("\r\n","\n").Replace("\r","\n").Replace("\n","\\n").Replace(";","\\;").Replace(",","\\,");}
    static void Line(StringBuilder output,string line) {
        int bytes=0;
        for(int i=0;i<line.Length;i++) {
            string part=line[i].ToString();
            if(char.IsHighSurrogate(line[i]) && i+1<line.Length && char.IsLowSurrogate(line[i+1]))part+=line[++i];
            int size=Encoding.UTF8.GetByteCount(part);
            if(bytes+size>75){output.Append("\r\n ");bytes=1;}
            output.Append(part);bytes+=size;
        }
        output.Append("\r\n");
    }
    internal static string Render(string title,DateTime start,string repeat,DateTimeOffset created) {
        var output=new StringBuilder();
        foreach(string line in new[]{"BEGIN:VCALENDAR","VERSION:2.0","PRODID:-//Shruti//Calendar Draft//EN","CALSCALE:GREGORIAN","BEGIN:VEVENT","UID:"+Guid.NewGuid().ToString("N")+"@shruti.local","DTSTAMP:"+created.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'",CultureInfo.InvariantCulture),"DTSTART:"+start.ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'",CultureInfo.InvariantCulture),"DTEND:"+start.AddHours(1).ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'",CultureInfo.InvariantCulture),"SUMMARY:"+Escape(title)})Line(output,line);
        // Recurrence is intentionally handled by the calendar app: timezone-aware
        // repeat rules require its own settings, rather than a fixed UTC series.
        Line(output,"END:VEVENT");Line(output,"END:VCALENDAR");return output.ToString();
    }
    internal static string Execute(Command command,string directory,DateTimeOffset now,Action<string> open) {
        const string help="Say add water my plants to my calendar tomorrow at 9 AM. I save one-hour events locally. Say export instead of add to open a draft in your calendar app.";
        if(command.Kind=="calendar_help")return help;
        string[] parts=command.Value.Split(new[]{'\n'},2);if(parts.Length!=2 || parts[0].Length>300 || string.IsNullOrWhiteSpace(parts[0]) || Regex.IsMatch(parts[0],@"[\x00-\x1f]"))return help;
        DateTime due;string repeat,error;
        if(!ScheduleTime.TryResolve(parts[1],now.LocalDateTime,out due,out repeat,out error))return error;
        if(repeat.Length>0)return "Repeating calendar events are not connected yet. You can set a repeating Shruti reminder, or create a one-time calendar draft.";
        Directory.CreateDirectory(directory);string path=Path.Combine(directory,"shruti-event-"+Guid.NewGuid().ToString("N")+".ics");
        File.WriteAllText(path,Render(parts[0],due,repeat,now),new UTF8Encoding(false));
        try {open(path);}
        catch(Exception ex) {
            if(!(ex is System.ComponentModel.Win32Exception) && !(ex is InvalidOperationException))throw;
            return "Your calendar draft file was created, but Windows could not open a calendar app. It is in "+directory+". It has not been added to an online calendar.";
        }
        return "I opened a one-hour calendar draft for "+parts[0]+" on "+due.ToString("dddd, d MMMM, h:mm tt",CultureInfo.InvariantCulture)+". Review it and save it in your calendar app; I cannot verify that save.";
    }
}
