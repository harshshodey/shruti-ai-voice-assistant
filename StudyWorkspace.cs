using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class StudyWorkspace {
    static readonly string[] sites={"Khan Academy","GeeksforGeeks","Google Classroom","NPTEL","Wikipedia","LeetCode"};
    static readonly string[] urls={"https://www.khanacademy.org/","https://www.geeksforgeeks.org/","https://classroom.google.com/","https://nptel.ac.in/","https://en.wikipedia.org/","https://leetcode.com/"};
    readonly string path;
    readonly DesktopProductivity desktop;
    readonly Func<Dictionary<IntPtr,string>> fixtures;
    readonly Action<string[]> launch;
    int selected=3;
    bool damaged;
    List<Entry> saved=new List<Entry>();
    internal StudyWorkspace(string root,DesktopProductivity desktop,Func<Dictionary<IntPtr,string>> fixtures=null,Action<string[]> launch=null){
        this.desktop=desktop;this.fixtures=fixtures;this.launch=launch??Launch;
        if(root==null)return;
        path=Path.Combine(root,"study-sites.txt");
        try{
            int mask;
            if(!int.TryParse(File.ReadAllText(path),out mask)||mask<0||mask>=(1<<sites.Length))throw new InvalidDataException();
            selected=mask;
        }catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
        catch(Exception){selected=0;damaged=true;}
    }
    internal ToolStripMenuItem Menu(){
        var menu=new ToolStripMenuItem("Study websites");
        if(damaged){menu.DropDownItems.Add("Settings unavailable").Enabled=false;return menu;}
        for(int i=0;i<sites.Length;i++){
            int bit=1<<i;
            var item=new ToolStripMenuItem(sites[i]){Checked=(selected&bit)!=0};
            item.Click+=delegate{
                int mask=selected^bit;
                try{
                    if(path!=null){
                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                        try{
                            File.WriteAllText(temp,mask.ToString());
                            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
                        }finally{if(File.Exists(temp))File.Delete(temp);}
                    }
                    selected=mask;item.Checked=(selected&bit)!=0;
                }catch(Exception){ShrutiSheet.Open("Study websites","Settings","Your change could not be saved.");}
            };
            menu.DropDownItems.Add(item);
        }
        return menu;
    }
    internal static Command Parse(string input){
        string s=Regex.Replace(input.Trim().ToLowerInvariant(),@"(?:,? please)?[.!?,:]*$","").Replace("work space","workspace").Replace("web sites","websites");
        if(Regex.IsMatch(s,@"^(?:prepare|set up|setup) (?:my |the )?(?:laptop|computer|pc|desktop) for (?:study|studying|a study session)$|^(?:start|open|set up) (?:my )?study workspace$"))return new Command("workspace_prepare","");
        if(Regex.IsMatch(s,@"^(?:open|launch) (?:my |the )?(?:usual |saved )?study (?:websites|sites|tabs)$"))return new Command("workspace_sites","");
        if(Regex.IsMatch(s,@"^(?:save|remember) (?:my |the |this )?(?:current )?(?:workspace|window layout)$"))return new Command("workspace_save","");
        if(Regex.IsMatch(s,@"^(?:restore|bring back) (?:my |the )?(?:last |previous |saved )?(?:workspace|window layout)$"))return new Command("workspace_restore","");
        var pair=Regex.Match(s,@"^(?:arrange|put|place|open|snap) (?:google )?(chrome|calculator|notepad|edge) (?:and|with) (?:the |google )?(chrome|calculator|notepad|edge) side[ -]by[ -]side$");
        if(pair.Success && pair.Groups[1].Value!=pair.Groups[2].Value)return new Command("workspace_pair",pair.Groups[1].Value+" "+pair.Groups[2].Value);
        return null;
    }

    [StructLayout(LayoutKind.Sequential)] struct Placement {
        internal int length,flags,state,minX,minY,maxX,maxY,left,top,right,bottom;
    }
    delegate bool Callback(IntPtr h,IntPtr param);
    [DllImport("user32.dll")] static extern bool EnumWindows(Callback callback,IntPtr param);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,int flag);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder name,int length);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder name,int length);
    [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h,ref Placement placement);
    [DllImport("user32.dll")] static extern bool SetWindowPlacement(IntPtr h,ref Placement placement);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attribute,out int value,int size);
    sealed class Entry {
        internal IntPtr Handle;
        internal string App;
        internal int Pid;
        internal Placement Original;
        internal bool Valid(){
            int pid;
            return IsWindowVisible(Handle) && GetWindowThreadProcessId(Handle,out pid)!=0 && Pid==pid;
        }
    }
    static string Identify(IntPtr h,int pid){
        int hidden;
        if(GetWindow(h,4)!=IntPtr.Zero || (DwmGetWindowAttribute(h,14,out hidden,4)==0 && hidden!=0))return null;
        var name=new StringBuilder(128);
        GetClassName(h,name,128);
        string cls=name.ToString();
        using(var p=Process.GetProcessById(pid)){
            switch(p.ProcessName.ToLowerInvariant()){
                case "chrome":return cls=="Chrome_WidgetWin_1"?"chrome":null;
                case "msedge":return cls=="Chrome_WidgetWin_1"?"edge":null;
                case "code":return cls=="Chrome_WidgetWin_1"?"code":null;
                case "explorer":return cls=="CabinetWClass"?"explorer":null;
                case "notepad":return cls=="Notepad"?"notepad":null;
                case "calculatorapp":case "calculator":case "applicationframehost":
                    GetWindowText(h,name,128);return name.ToString()=="Calculator"?"calculator":null;
                default:return null;
            }
        }
    }
    List<Entry> Windows(){
        var result=new List<Entry>();
        var test=fixtures==null?null:fixtures();
        Callback add=(h,unused)=>{
            try{
                int pid;
                if(!IsWindowVisible(h)||GetWindowThreadProcessId(h,out pid)==0)return true;
                string app=test==null?Identify(h,pid):test[h];
                var placement=new Placement{length=Marshal.SizeOf(typeof(Placement))};
                if(app!=null && GetWindowPlacement(h,ref placement))
                    result.Add(new Entry{Handle=h,Pid=pid,App=app,Original=placement});
            }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
            return true;
        };
        if(test!=null){foreach(var h in test.Keys)add(h,IntPtr.Zero);}
        else EnumWindows(add,IntPtr.Zero);
        return result;
    }
    static bool Matches(Entry entry){
        var p=new Placement{length=Marshal.SizeOf(typeof(Placement))};
        var saved=entry.Original;
        return entry.Valid() && GetWindowPlacement(entry.Handle,ref p) && p.state==saved.state &&
            Math.Abs(saved.left-p.left)<=12 && Math.Abs(saved.top-p.top)<=12 &&
            Math.Abs(saved.right-p.right)<=12 && Math.Abs(saved.bottom-p.bottom)<=12;
    }
    static async Task<bool> Restore(Entry e,CancellationToken token){
        token.ThrowIfCancellationRequested();
        if(!e.Valid())return false;
        if(Matches(e))return true;
        var p=e.Original;p.flags|=4;
        if(!SetWindowPlacement(e.Handle,ref p))return false;
        for(int i=0;i<12;i++){
            await Task.Delay(60,token);
            if(Matches(e))return true;
        }
        return false;
    }
    static void Launch(string[] args){
        string name=args[0],file;
        switch(name){
            case "chrome":file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Google\Chrome\Application\chrome.exe");break;
            case "edge":file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),@"Microsoft\Edge\Application\msedge.exe");break;
            case "calculator":file=Path.Combine(Environment.SystemDirectory,"calc.exe");break;
            case "notepad":file=Path.Combine(Environment.SystemDirectory,"notepad.exe");break;
            default:throw new InvalidOperationException();
        }
        if(!File.Exists(file)||args.Skip(1).Any(url=>!urls.Contains(url)))throw new InvalidOperationException();
        using(var p=Process.Start(new ProcessStartInfo(file,string.Join(" ",args.Skip(1))){UseShellExecute=false})){}
    }
    async Task<Entry> GetApp(string app,CancellationToken token,bool alreadyRequested=false){
        var existing=Windows().FirstOrDefault(w=>w.App==app);
        if(existing!=null)return existing;
        token.ThrowIfCancellationRequested();
        if(!alreadyRequested)launch(new[]{app});
        for(int i=0;i<30;i++){
            await Task.Delay(150,token);
            var opened=Windows().FirstOrDefault(w=>w.App==app);
            if(opened!=null)return opened;
        }
        return null;
    }
    internal async Task<string> Run(Command cmd,CancellationToken token){
        token.ThrowIfCancellationRequested();
        try{
            if(cmd.Kind=="workspace_save"){
                var entries=Windows();
                if(entries.Count==0)return "No supported windows to save. Your previous layout is unchanged.";
                saved=entries;
                return "Saved the layout of "+saved.Count+" windows until Shruti exits.";
            }
            if(cmd.Kind=="workspace_restore"){
                if(saved.Count==0)return "Say save my current workspace first.";
                var live=Windows();int restored=0;
                foreach(var e in saved)
                    if(live.Any(w=>w.Handle==e.Handle && w.Pid==e.Pid && w.App==e.App) && await Restore(e,token))restored++;
                return "Restored "+restored+" of "+saved.Count+" windows."+(restored==saved.Count?"":" Some windows were closed or unavailable.");
            }
            if(cmd.Kind!="workspace_pair" && cmd.Kind!="workspace_prepare" && cmd.Kind!="workspace_sites")return "Unknown workspace action.";
            if(cmd.Kind!="workspace_pair"){
                var selectedSites=urls.Where((url,i)=>(selected&(1<<i))!=0).ToArray();
                if(selectedSites.Length==0)return "Choose your study websites in Shruti settings first.";
                launch(new[]{"chrome"}.Concat(selectedSites).ToArray());
                if(cmd.Kind=="workspace_sites")return "I asked Chrome to open "+selectedSites.Length+" study sites.";
                await Task.Delay(750,token);
            }
            var pair=cmd.Kind=="workspace_pair"?cmd.Value.Split(' '):new[]{"chrome","calculator"};
            var left=await GetApp(pair[0],token,cmd.Kind=="workspace_prepare");
            if(left==null)return "I couldn't find the "+pair[0]+" window.";
            var right=await GetApp(pair[1],token);
            if(right==null || !left.Valid() || !right.Valid())return "I couldn't verify both windows.";
            var area=Screen.FromHandle(left.Handle).WorkingArea;
            string a=await desktop.Window(left.Handle,"left",token,fixtures!=null,area);
            if(!a.StartsWith("Window moved"))return "I couldn't position "+pair[0]+".";
            string b=await desktop.Window(right.Handle,"right",token,fixtures!=null,area);
            if(!b.StartsWith("Window moved")){
                await Restore(left,token);await Restore(right,token);
                return "I couldn't position both windows. I tried to restore their previous layout.";
            }
            return "Arranged "+pair[0]+" and "+pair[1]+" side by side."+(cmd.Kind=="workspace_prepare"?" I requested your study sites in Chrome.":"");
        }catch(OperationCanceledException){throw;}
        catch(Exception){return "I couldn't finish the workspace request. Check that the selected apps are installed.";}
    }
}
