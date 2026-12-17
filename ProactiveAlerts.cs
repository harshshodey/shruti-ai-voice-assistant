using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

// Called by the form's timer. Re-evaluate current records after a busy period
// instead of queueing copies of events that may have moved or been cancelled.
internal sealed class ProactiveAlerts {
    public sealed class State {
        public bool Meetings=true,Reminders=true,Battery=true,Speak=false;
        public int BatteryStage;
        public Dictionary<string,long> Sent=new Dictionary<string,long>();
    }
    internal sealed class Power {
        internal int Percent;
        internal PowerLineStatus Line;
        internal static Power Read() {
            var status=SystemInformation.PowerStatus;
            var flags=status.BatteryChargeStatus;
            float value=status.BatteryLifePercent;
            if(flags==BatteryChargeStatus.Unknown || (flags & BatteryChargeStatus.NoSystemBattery)!=0 ||
               float.IsNaN(value) || value<0 || value>1)return null;
            return new Power{Percent=(int)Math.Round(value*100),Line=status.PowerLineStatus};
        }
        internal static string Describe(Power power) {
            if(power==null)return "Windows couldn't report a battery level.";
            return "Battery is at "+power.Percent+" percent."+(power.Line==PowerLineStatus.Online?" Plugged in.":
                power.Line==PowerLineStatus.Offline?" Running on battery.":"");
        }
    }
    readonly string root,path;
    internal readonly State Options;
    readonly bool unavailable;
    internal ProactiveAlerts(string root) {
        this.root=root;path=Path.Combine(root,"proactive.bin");
        Options=new State();
        if(!File.Exists(path))return;
        try {
            byte[] data=ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser);
            var saved=new JavaScriptSerializer().Deserialize<State>(Encoding.UTF8.GetString(data));
            if(saved==null || saved.Sent==null)throw new InvalidDataException();
            Options=saved;
        } catch(Exception) {unavailable=true;SessionLog.Write("proactive_state=unreadable");}
    }
    void Save() {
        if(unavailable)throw new InvalidDataException();
        Directory.CreateDirectory(root);
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            byte[] data=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(Options));
            File.WriteAllBytes(tmp,ProtectedData.Protect(data,null,DataProtectionScope.CurrentUser));
            if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
        } finally {if(File.Exists(tmp))File.Delete(tmp);}
    }
    internal ToolStripMenuItem Menu(Action<string> error) {
        var menu=new ToolStripMenuItem("Proactive alerts");
        if(unavailable) {menu.DropDownItems.Add("Alert settings unavailable").Enabled=false;return menu;}
        AddSwitch(menu,"Calendar events (10 min)",Options.Meetings,v=>Options.Meetings=v,error);
        AddSwitch(menu,"Reminder previews (5 min)",Options.Reminders,v=>Options.Reminders=v,error);
        AddSwitch(menu,"Low battery (20% and 10%)",Options.Battery,v=>Options.Battery=v,error);
        AddSwitch(menu,"Speak alerts when idle",Options.Speak,v=>Options.Speak=v,error);
        return menu;
    }
    void AddSwitch(ToolStripMenuItem parent,string title,bool initial,Action<bool> set,Action<string> error) {
        var item=new ToolStripMenuItem(title){Checked=initial};
        item.Click+=delegate {
            set(!item.Checked);
            try {Save();item.Checked=!item.Checked;}
            catch(Exception){set(item.Checked);error("Shruti couldn't save the alert settings.");}
        };
        parent.DropDownItems.Add(item);
    }
    static string Key(string category,long ticks,string title) {
        using(var hash=SHA256.Create())
            return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(category+":"+ticks+":"+title)));
    }
    internal void Check(DateTimeOffset now,bool idle,Power power,LocalReminders reminders,Action<string,string> notify) {
        if(unavailable)return;
        var state=Options;
        var utc=now.UtcDateTime;
        var local=now.LocalDateTime;
        bool dirty=false;
        foreach(string key in state.Sent.Where(x=>x.Value<=utc.Ticks).Select(x=>x.Key).ToArray()) {
            state.Sent.Remove(key);dirty=true;
        }
        if(power!=null && power.Percent>=25 && state.BatteryStage!=0) {state.BatteryStage=0;dirty=true;}
        try {
            if(!idle)return;
            if(state.Battery && power!=null && power.Line==PowerLineStatus.Offline && power.Percent<=20) {
                int stage=power.Percent<=10?2:1;
                if(stage>state.BatteryStage) {
                    notify("Shruti battery","Battery at "+power.Percent+" percent. Please plug in your laptop.");
                    state.BatteryStage=stage;dirty=true;return;
                }
            }
            if(state.Meetings) {
                try {
                    var events=Organizer.Calendar(root).OrderBy(e=>e.Ticks).ToList();
                    foreach(var e in events) {
                        var start=new DateTime(e.Ticks,DateTimeKind.Local);
                        if(start>local.AddMinutes(10))break;
                        if(start<=local.AddMinutes(-2))continue;
                        string key=Key("event",e.Ticks,e.Title);
                        if(state.Sent.ContainsKey(key))continue;
                        bool overlap=events.Any(other=>other!=e && Math.Abs(other.Ticks-e.Ticks)<TimeSpan.TicksPerHour);
                        string time=start.ToString("h:mm tt",System.Globalization.CultureInfo.InvariantCulture);
                        notify("Shruti calendar",e.Title+(start>local?" starts at ":" started at ")+time+"."+
                            (overlap?" Another calendar event overlaps.":""));
                        state.Sent[key]=utc.AddMinutes(15).Ticks;dirty=true;return;
                    }
                } catch(Exception){SessionLog.Write("proactive_calendar=unavailable");}
            }
            if(state.Reminders) {
                foreach(var r in reminders.Upcoming(utc.AddMinutes(1),utc.AddMinutes(5))) {
                    string key=Key("reminder",r.UtcTicks,r.Text);
                    if(state.Sent.ContainsKey(key))continue;
                    var due=new DateTime(r.UtcTicks,DateTimeKind.Utc).ToLocalTime();
                    notify("Shruti reminder","Coming up at "+due.ToString("h:mm tt",System.Globalization.CultureInfo.InvariantCulture)+": "+r.Text+".");
                    state.Sent[key]=r.UtcTicks;dirty=true;return;
                }
            }
        } finally {if(dirty)Save();}
    }
}
