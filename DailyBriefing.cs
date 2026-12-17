using System;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Windows.Forms;

[Flags]
internal enum BriefParts {
    Weather=1,Calendar=2,Reminders=4,Study=8,News=16,
    Local=Calendar|Reminders|Study,All=Local|Weather|News
}

internal sealed class BriefPreferences {
    readonly string path;
    internal BriefParts Enabled {get;private set;}
    internal bool Unreadable {get;private set;}
    internal BriefPreferences(string root){
        Enabled=BriefParts.All;
        if(root==null)return;
        path=Path.Combine(root,"briefing-options.txt");
        try{
            int bits;
            if(!int.TryParse(File.ReadAllText(path),out bits) || bits<0 || bits>(int)BriefParts.All)
                throw new InvalidDataException();
            Enabled=(BriefParts)bits;
        }catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
        catch(IOException){Protect();}
        catch(UnauthorizedAccessException){Protect();}
        catch(InvalidDataException){Protect();}
    }
    void Protect(){Enabled=BriefParts.Local;Unreadable=true;}
    internal BriefParts ForRequest(string mode){
        return mode=="offline"?Enabled & BriefParts.Local:Enabled;
    }
    internal void Toggle(BriefParts part){
        if(path==null || Unreadable)throw new IOException();
        var next=Enabled^part;
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllText(temporary,((int)next).ToString());
            if(File.Exists(path))File.Replace(temporary,path,null);
            else File.Move(temporary,path);
            Enabled=next;
        }finally{if(File.Exists(temporary))File.Delete(temporary);}
    }
    internal ToolStripMenuItem Menu(){
        var menu=new ToolStripMenuItem("Daily briefing");
        if(Unreadable){
            menu.DropDownItems.Add("Settings unreadable · offline").Enabled=false;
            return menu;
        }
        foreach(var flag in new[]{BriefParts.Weather,BriefParts.Calendar,BriefParts.Reminders,BriefParts.Study,BriefParts.News}){
            var part=flag;
            string title=part==BriefParts.Study?"Study plan":part==BriefParts.Weather?"Weather · online":part==BriefParts.News?"News · online":part.ToString();
            var item=new ToolStripMenuItem(title){Checked=Enabled.HasFlag(part)};
            item.Click+=delegate{
                try{Toggle(part);item.Checked=Enabled.HasFlag(part);}
                catch(Exception){ShrutiSheet.Open("Daily briefing","Settings","I couldn't save that change. Your previous selection is still active.");}
            };
            menu.DropDownItems.Add(item);
        }
        return menu;
    }
}

internal static class DailyBriefing {
    static string Short(string text,int max){
        if(string.IsNullOrWhiteSpace(text))return "";
        if(text.Length<=max)return text;
        int cut=text.LastIndexOf(' ',max);
        return text.Substring(0,cut>0?cut:max).TrimEnd('.',',')+". There's more in the full list.";
    }
    static async Task<string> Section(Command cmd,Func<Command,CancellationToken,Task<string>> run,CancellationToken token,string fallback){
        try{
            var result=await run(cmd,token);
            return string.IsNullOrWhiteSpace(result)?fallback:result;
        }catch(Exception){return fallback;}
    }
    internal static async Task<string> Read(DateTime now,string name,string city,Func<Command,CancellationToken,Task<string>> run,CancellationToken token,BriefParts enabled=BriefParts.All){
        token.ThrowIfCancellationRequested();
        using(var limit=CancellationTokenSource.CreateLinkedTokenSource(token)){
            limit.CancelAfter(TimeSpan.FromSeconds(9));
            var skip=Task.FromResult("");
            var agenda=enabled.HasFlag(BriefParts.Calendar)?Section(new Command("calendar_list","today"),run,limit.Token,"Calendar unavailable."):skip;
            var reminders=enabled.HasFlag(BriefParts.Reminders)?Section(new Command("reminder_today",""),run,limit.Token,"Reminders unavailable."):skip;
            var plan=enabled.HasFlag(BriefParts.Study)?Section(new Command("plan_show","today"),run,limit.Token,"Study plan unavailable."):skip;
            var weather=!enabled.HasFlag(BriefParts.Weather)||string.IsNullOrWhiteSpace(city)?skip:Section(new Command("weather_today",city),run,limit.Token,"Weather unavailable.");
            var news=enabled.HasFlag(BriefParts.News)?Section(new Command("daily_news",""),run,limit.Token,"Headlines unavailable."):skip;
            await Task.WhenAll(agenda,reminders,plan,weather,news);
            token.ThrowIfCancellationRequested();
            string study=plan.Result;
            if(study.StartsWith("I need an upcoming exam date") || study.StartsWith("How much study time"))study="";
            var greeting=now.Hour<12?"Good morning":now.Hour<17?"Good afternoon":"Good evening";
            return string.Join(" ",Array.FindAll(new[]{
                greeting+(string.IsNullOrWhiteSpace(name)?"":", "+name)+". It's "+now.ToString("dddd, d MMMM",System.Globalization.CultureInfo.InvariantCulture)+".",
                Short(weather.Result,280), Short(agenda.Result,450), Short(reminders.Result,420),
                Short(study,450),Short(news.Result,620)
            },s=>s.Length>0));
        }
    }
}
