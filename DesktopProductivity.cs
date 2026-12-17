using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class DesktopProductivity {
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,StringBuilder value,int size);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd,int state);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out NativeRect rectangle);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
    [StructLayout(LayoutKind.Sequential)] struct NativeRect {internal int Left,Top,Right,Bottom;}
    static readonly Dictionary<string,string> Groups=new Dictionary<string,string>{
        {"Documents"," .pdf .docx .xlsx .pptx .txt .csv .odt .rtf "},
        {"Pictures"," .png .jpg .jpeg .webp .gif .bmp .heic "},
        {"Audio"," .mp3 .wav .flac .m4a .ogg "},
        {"Videos"," .mp4 .webm .mkv .mov .avi "},
        {"Archives"," .zip .7z .rar "}
    };
    readonly string downloads,shots;
    internal DesktopProductivity(string root=null,string captures=null){
        downloads=root??LocalFiles.Folders()["downloads"];
        shots=captures??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Shruti","Screenshots");
    }
    internal static Command Parse(string input){
        string s=Regex.Replace(input.ToLowerInvariant().TrimEnd('.','!','?'),@"[, ]+please$","");
        if(Regex.IsMatch(s,@"^(?:(?:take|save|capture|grab) (?:a |the )?screen ?shot(?: of (?:my |the )?screen)?|capture (?:my |the )?screen|screen ?shot)$"))
            return new Command("desktop_capture","");
        var folder=Regex.Match(s,@"^(?:open|show)(?: me)? (?:my |the )?(downloads|documents|desktop|pictures|screen ?shots|screen ?shot folder|sorted downloads)(?: folder)?$");
        if(folder.Success)return new Command("desktop_folder",folder.Groups[1].Value.StartsWith("screen")?"screenshots":folder.Groups[1].Value);
        if(Regex.IsMatch(s,@"^(?:organi[sz]e|sort|preview organi[sz]ing|tidy up) (?:my |the )?downloads(?: folder)?(?: by (?:file )?type)?$"))
            return new Command("desktop_preview","");
        if(Regex.IsMatch(s,@"^confirm (?:organi[sz]e|sort) (?:my )?downloads$"))return new Command("desktop_confirm","");
        if(Regex.IsMatch(s,@"^undo (?:the |my |last )?(?:downloads (?:sort|organi[sz]ation)|(?:sort|organi[sz]e) downloads)$"))return new Command("desktop_undo","");
        if(Regex.IsMatch(s,@"^cancel (?:the )?(?:downloads sort|organi[sz]ing downloads)$"))return new Command("desktop_cancel","");
        var create=Regex.Match(s,@"^(?:create|make) (?:a )?(?:new )?folder (?:for|called|named) (.+)$");
        if(create.Success)return new Command("desktop_create",create.Groups[1].Value);
        if(Regex.IsMatch(s,@"^move (?:all )?(?:my |the )?(?:downloaded )?p[. ]*d[. ]*f'?s?(?: from downloads)? (?:in|into|to) (?:that|this|the new) folder$"))
            return new Command("desktop_pdfs","");
        if(s=="confirm move pdfs"||s=="confirm pdf move"||s=="confirm move")return new Command("desktop_confirm","pdf");
        if(s=="cancel move"||s=="cancel pdf move")return new Command("desktop_cancel","");
        if(Regex.IsMatch(s,@"^undo (?:my |the )?last file (?:operation|move)$"))return new Command("desktop_undo","");
        if(Regex.IsMatch(s,@"^(?:find|check for|show)(?: me)? (?:my )?duplicate(?: files|s)(?: in (?:my )?downloads)?$"))
            return new Command("desktop_duplicates","");
        var window=Regex.Match(s,@"^(minimi[sz]e|maximi[sz]e|restore) (?:(?:the|this|my) )?(?:(?:active|current) )?window$");
        if(window.Success)return new Command("desktop_window",window.Groups[1].Value.Replace("ise","ize"));
        if(Regex.IsMatch(s,@"^restore (?:the )?(?:last|minimi[sz]ed|last minimi[sz]ed) window$"))return new Command("desktop_window","last");
        var snap=Regex.Match(s,@"^(?:snap|move) (?:(?:the|this|my) )?(?:(?:active|current) )?window (?:to )?(?:the )?(left|right)(?: side)?$");
        return snap.Success?new Command("desktop_window",snap.Groups[1].Value):null;
    }
    internal static bool LocalFolder(string path){
        if(string.IsNullOrEmpty(path)||!Regex.IsMatch(path,@"^[A-Za-z]:\\")||new DriveInfo(Path.GetPathRoot(path)).DriveType!=DriveType.Fixed)return false;
        var dir=new DirectoryInfo(path);
        if(dir.Parent==null)return false;
        for(;dir!=null;dir=dir.Parent)
            if(dir.Exists&&(dir.Attributes&FileAttributes.ReparsePoint)!=0)return false;
        return true;
    }
    internal string Capture(Rectangle area){
        if(!LocalFolder(shots))return "I couldn't verify the local screenshot folder.";
        Directory.CreateDirectory(shots);
        string path=Path.Combine(shots,"Shruti-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+".png");
        using(var image=new Bitmap(area.Width,area.Height,PixelFormat.Format24bppRgb)){
            using(var g=Graphics.FromImage(image))g.CopyFromScreen(area.Location,Point.Empty,area.Size);
            using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                image.Save(output,ImageFormat.Png);
        }
        return "Screenshot saved locally. Say open screenshots to see it.";
    }
    IntPtr minimized;
    uint minimizedPid;
    internal async Task<string> Window(IntPtr target,string action,CancellationToken token,bool fixture=false,System.Drawing.Rectangle? workArea=null){
        if(action=="last"){target=minimized;minimized=IntPtr.Zero;}
        uint pid;
        var name=new StringBuilder(128);
        if(target==IntPtr.Zero||GetWindowThreadProcessId(target,out pid)==0||!IsWindowVisible(target)||
            (!fixture&&pid==Process.GetCurrentProcess().Id)||GetClassName(target,name,128)==0||
            Regex.IsMatch(name.ToString(),@"^(Progman|WorkerW|Shell_TrayWnd|Shell_SecondaryTrayWnd|#32770)$")||
            (action=="last"&&(pid!=minimizedPid||!IsIconic(target))))return "I couldn't verify a suitable window.";
        token.ThrowIfCancellationRequested();
        bool snap=action=="left"||action=="right";
        var area=workArea??Screen.FromHandle(target).WorkingArea;
        int width=area.Width/2, x=action=="left"?area.Left:area.Right-width;
        if(!snap||IsZoomed(target)||IsIconic(target)){
            ShowWindowAsync(target,action=="minimize"?6:action=="maximize"?3:9);
            for(int i=0;i<15;i++){
                await Task.Delay(50,token);
                if(!IsWindowVisible(target))break;
                bool ok=action=="minimize"?IsIconic(target):action=="maximize"?IsZoomed(target):!IsIconic(target)&&!IsZoomed(target);
                if(!ok)continue;
                if(snap)break;
                if(action=="minimize"){minimized=target;minimizedPid=pid;}
                return action=="minimize"?"Window minimized. Say restore last window to bring it back.":action=="maximize"?"Window maximized.":"Window restored.";
            }
        }
        if(snap && IsWindowVisible(target) && !IsIconic(target) && !IsZoomed(target)){
            uint current;
            if(GetWindowThreadProcessId(target,out current)!=0 && current==pid &&
                SetWindowPos(target,IntPtr.Zero,x,area.Top,width,area.Height,0x4014)){
                for(int i=0;i<12;i++){
                    await Task.Delay(50,token);
                    NativeRect r;
                    if(GetWindowRect(target,out r)&&Math.Abs(r.Left-x)<=12&&Math.Abs(r.Right-x-width)<=12&&
                       Math.Abs(r.Top-area.Top)<=12&&Math.Abs(r.Bottom-area.Bottom)<=12)
                        return "Window moved to the "+action+".";
                }
            }
        }
        return "I couldn't verify that window change.";
    }
    sealed class Move {
        internal string From,To,Group;
        internal long Size,Modified,Created;
        internal bool Same(string path){
            var file=new FileInfo(path);
            return file.Exists&&Allowed(file)&&file.Length==Size&&file.LastWriteTimeUtc.Ticks==Modified&&file.CreationTimeUtc.Ticks==Created;
        }
    }
    static bool Allowed(FileInfo f){
        return (f.Attributes&(FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReadOnly|FileAttributes.ReparsePoint|FileAttributes.Offline))==0 &&
            !Regex.IsMatch(f.Name,@"^[.~]|[\p{Cf}\p{Cc}]");
    }
    List<Move> preview=new List<Move>(),undo=new List<Move>();
    TaskContext.Item ticket;
    string Sorted {get{return Path.Combine(downloads,"Shruti Sorted");}}
    string CreateFolder(Command c){
        string name=c.Value;
        if(!Regex.IsMatch(name,@"^[\p{L}\p{N}][\p{L}\p{N} _-]{0,59}$") ||
           Regex.IsMatch(name,@"^(?:con|prn|aux|nul|com\d|lpt\d|shruti sorted)$",RegexOptions.IgnoreCase))
            return "Try a short folder name using letters and numbers.";
        string path=Path.Combine(downloads,name);
        if(!LocalFolder(path)||!Directory.Exists(downloads)||File.Exists(path)||Directory.Exists(path))
            return "That name is taken or unavailable in Downloads. Try another name.";
        var created=Directory.CreateDirectory(path);
        if(!LocalFolder(path)||!created.Exists)return "I couldn't verify the new folder.";
        c.Saved=new TaskContext.Item("download_folder",name,created.CreationTimeUtc);
        return "Created "+name+" in Downloads. You can say move my downloaded PDFs into that folder.";
    }
    string Duplicates(CancellationToken token){
        if(!LocalFolder(downloads))return "I couldn't verify Downloads.";
        var files=new List<FileInfo>();
        int seen=0;
        bool partial=false;
        foreach(var file in new DirectoryInfo(downloads).EnumerateFiles()){
            token.ThrowIfCancellationRequested();
            if(++seen>3000){partial=true;break;}
            if(Allowed(file)&&file.Length>0)files.Add(file);
        }
        var hashes=new Dictionary<string,List<string>>();
        long budget=256L*1024*1024;
        byte[] buffer=new byte[65536];
        foreach(var group in files.GroupBy(f=>f.Length).Where(g=>g.Count()>1)){
            foreach(var f in group){
                token.ThrowIfCancellationRequested();
                if(f.Length>budget){partial=true;continue;}
                try{
                    f.Refresh();
                    if(!f.Exists||!Allowed(f)||f.Length!=group.Key||!LocalFolder(downloads)){partial=true;continue;}
                    using(var stream=f.Open(FileMode.Open,FileAccess.Read,FileShare.Read))
                    using(var sha=System.Security.Cryptography.SHA256.Create()){
                        if(stream.Length!=group.Key){partial=true;continue;}
                        budget-=stream.Length;
                        int n;
                        while((n=stream.Read(buffer,0,buffer.Length))>0){
                            token.ThrowIfCancellationRequested();
                            sha.TransformBlock(buffer,0,n,buffer,0);
                        }
                        sha.TransformFinalBlock(buffer,0,0);
                        string hash=Convert.ToBase64String(sha.Hash);
                        if(!hashes.ContainsKey(hash))hashes[hash]=new List<string>();
                        hashes[hash].Add(f.Name);
                    }
                }catch(IOException){partial=true;}catch(UnauthorizedAccessException){partial=true;}
            }
        }
        var matches=hashes.Values.Where(g=>g.Count>1).ToList();
        return (partial?"Partial scan. ":"")+"Found "+matches.Count+" duplicate groups in eligible Downloads files. "+
            string.Join(". ",matches.Take(3).Select(g=>string.Join(" and ",g.Take(2))))+" Nothing deleted.";
    }
    TaskContext.Item target;
    bool ValidTarget(TaskContext.Item item){
        if(item==null||item.Kind!="download_folder")return false;
        var dir=new DirectoryInfo(Path.Combine(downloads,item.Name));
        return dir.Exists&&LocalFolder(dir.FullName)&&dir.CreationTimeUtc==item.At;
    }
    string Preview(Command command,CancellationToken token){
        ticket=null;preview.Clear();
        bool pdf=command.Kind=="desktop_pdfs";
        target=pdf?command.Expected:null;
        if(pdf&&!ValidTarget(target))return "Create a new folder first, then ask me to move the PDFs within two minutes.";
        if(!LocalFolder(downloads)||!Directory.Exists(downloads)||!LocalFolder(Sorted))return "I couldn't verify a local Downloads folder.";
        int checkedFiles=0;
        foreach(var f in new DirectoryInfo(downloads).EnumerateFiles()){
            token.ThrowIfCancellationRequested();
            if(++checkedFiles>3000||preview.Count>=100)break;
            string ext=f.Extension.ToLowerInvariant();
            if(ext.Length<2 || !Allowed(f))continue;
            var group=Groups.FirstOrDefault(g=>g.Value.Contains(" "+ext+" ")).Key;
            if(group==null)continue;
            if(pdf&&ext!=".pdf")continue;
            string dest=pdf?Path.Combine(downloads,target.Name,f.Name):Path.Combine(Sorted,group,f.Name);
            if(File.Exists(dest)||Directory.Exists(dest)||!LocalFolder(Path.GetDirectoryName(dest)))continue;
            preview.Add(new Move{From=f.FullName,To=dest,Group=group,Size=f.Length,Modified=f.LastWriteTimeUtc.Ticks,Created=f.CreationTimeUtc.Ticks});
        }
        if(preview.Count==0)return "No eligible files found in the checked Downloads items. Nothing moved.";
        command.Saved=ticket=new TaskContext.Item("downloads");
        if(pdf)return "I can move "+preview.Count+" PDFs into "+target.Name+" in Downloads. Nothing moved yet. Say confirm move within a minute.";
        return "I can move "+preview.Count+" files into Shruti Sorted in Downloads. "+
            string.Join(", ",preview.GroupBy(m=>m.Group).Select(g=>g.Count()+" "+g.Key))+
            ". Nothing moved yet. Wake me and say confirm sort downloads within a minute.";
    }
    string MoveBatch(Command command,CancellationToken token){
        bool reverse=command.Kind=="desktop_undo";
        if(!reverse&&(ticket==null||command.Expected!=ticket))return "No current preview. Say organize my downloads first.";
        ticket=null;
        if(!reverse && ((target!=null)!=(command.Value=="pdf") || (target!=null&&!ValidTarget(target))))
            return "The confirmation or folder changed. Nothing moved.";
        var batch=reverse?undo.ToArray():preview.ToArray();
        if(batch.Length==0)return "There are no moves to undo in this session.";
        int count=0;
        foreach(var move in batch){
            token.ThrowIfCancellationRequested();
            try{
                string from=reverse?move.To:move.From,to=reverse?move.From:move.To;
                string folder=Path.GetDirectoryName(move.To);
                if(!LocalFolder(downloads)||!LocalFolder(folder)||!move.Same(from)||File.Exists(to)||Directory.Exists(to))continue;
                if(!reverse && target!=null&&!ValidTarget(target))continue;
                if(!reverse && target==null)Directory.CreateDirectory(folder);
                if(!LocalFolder(folder))continue;
                File.Move(from,to);
                if(reverse)undo.Remove(move);
                else{if(count==0)undo.Clear();undo.Add(move);}
                count++;
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        return (reverse?"Restored ":"Moved ")+count+" of "+batch.Length+" files."+
            (count<batch.Length?" I skipped files that changed, conflicted or weren't accessible.":"");
    }
    internal async Task<string> Run(Command c,CancellationToken token){
        token.ThrowIfCancellationRequested();
        try{
            switch(c.Kind){
                case "desktop_capture":return Capture(Screen.FromHandle(GetForegroundWindow()).Bounds);
                case "desktop_window":return await Window(GetForegroundWindow(),c.Value,token);
                case "desktop_create":return CreateFolder(c);
                case "desktop_duplicates":return await Task.Run(()=>Duplicates(token),token);
                case "desktop_pdfs":case "desktop_preview":return Preview(c,token);
                case "desktop_cancel":ticket=null;preview.Clear();return "Downloads preview cancelled.";
                case "desktop_confirm":case "desktop_undo":return MoveBatch(c,token);
                case "desktop_folder":
                    string folder=c.Value.StartsWith("screenshots")?shots:c.Value=="sorted downloads"?Sorted:LocalFiles.Folders()[c.Value];
                    if(!LocalFolder(folder)||!Directory.Exists(folder))return "That local folder isn't available yet.";
                    using(var proc=Process.Start(new ProcessStartInfo(folder){UseShellExecute=true,Verb="open"})){}
                    return "I asked Windows to open "+c.Value+".";
            }
        }catch(OperationCanceledException){throw;}
        catch(Exception){return "I couldn't finish that desktop action. Check folder access and try again.";}
        return "Unsupported desktop request.";
    }
}
