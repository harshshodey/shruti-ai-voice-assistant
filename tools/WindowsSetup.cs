// Build with Build-WindowsSetup.ps1. Only reviewed source is embedded.
using System;
using System.IO;
using System.IO.Compression;
using System.Diagnostics;
using System.Reflection;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
[assembly:AssemblyTitle("Shruti AI Voice Assistant Setup")]
[assembly:AssemblyProduct("Shruti AI Voice Assistant")]
[assembly:AssemblyVersion("1.0.0.3")]

internal sealed class WindowsSetup : Form {
    readonly Label status = new Label {AutoSize=false};
    readonly Button action = new Button();
    readonly ProgressBar progress = new ProgressBar();
    bool busy,finished;
    const string Title="Shruti AI Voice Assistant";
    static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","ShrutiPreview");
    WindowsSetup(){
        Text=Title+" Setup";Icon=Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
        StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=false;AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
        ClientSize=new Size(530,368);BackColor=Color.FromArgb(19,19,21);ForeColor=Color.White;
        Font=new Font("Segoe UI",11);
        var image=new PictureBox{Image=Icon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom};
        image.SetBounds(26,30,44,44);Controls.Add(image);
        var label=new Label{Text="Install Shruti",Font=new Font("Georgia",25),AutoSize=true};
        label.Location=new Point(80,29);Controls.Add(label);
        status.SetBounds(32,99,463,158);
        status.Text="Windows x64 preview  /  Current user only\r\n\r\nSetup downloads several GB of local AI models, speech tools, Python and Node.js, then builds Shruti on this PC. Internet and 8 GB of free space are required.\r\n\r\nWake listening starts after the first-run guide.";
        Controls.Add(status);
        progress.SetBounds(32,265,464,5);progress.Visible=false;Controls.Add(progress);
        action.Text="Install";action.SetBounds(344,293,152,44);action.BackColor=Color.White;action.ForeColor=BackColor;
        action.FlatStyle=FlatStyle.Flat;action.Click+=Install;Controls.Add(action);
        FormClosing+=(sender,e)=>{if(busy && e.CloseReason==CloseReason.UserClosing)e.Cancel=true;};
    }
    async void Install(object sender,EventArgs e){
        if(finished){Close();return;}
        busy=true;action.Enabled=false;action.Text="Installing";
        progress.Visible=true;progress.Style=ProgressBarStyle.Marquee;
        status.Text="Preparing the application folder. Leave this window open.";
        try{
            await Task.Run(()=>Run(Folder,false,null,line=>BeginInvoke(new Action(()=>status.Text=line))));
            status.Text="Shruti is installed.\r\n\r\nOpen Shruti AI Voice Assistant from Start or the desktop. Choose Next to explore the guide.\r\n\r\nInstalled in "+Folder;
        }catch(Exception ex){status.Text="Setup stopped.\r\n\r\n"+ex.Message;}
        busy=false;finished=true;progress.Visible=false;action.Text="Close";action.Enabled=true;
    }
    static void Run(string path,bool test,string cache,Action<string> update){
        if(!Environment.Is64BitOperatingSystem)throw new Exception("Windows x64 is required.");
        if(Directory.Exists(path))throw new Exception("This folder already exists. Setup leaves previous files untouched. See the installation guide before retrying.\r\n"+path);
        if(new DriveInfo(Path.GetPathRoot(path)).AvailableFreeSpace<8L*1024*1024*1024)throw new Exception("Free at least 8 GB before setup.");
        Directory.CreateDirectory(path);
        using(var zip=new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("source"),ZipArchiveMode.Read)){
            foreach(var entry in zip.Entries){
                if(!entry.FullName.StartsWith("Shruti/",StringComparison.Ordinal))throw new InvalidDataException();
                var file=Path.GetFullPath(Path.Combine(path,entry.FullName.Substring(7)));
                if(!file.StartsWith(path+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
                Directory.CreateDirectory(Path.GetDirectoryName(file));entry.ExtractToFile(file);
            }
        }
        if(test && cache!=null){
            foreach(var item in new[]{@"work\whisper-bin-x64.zip",@"work\llama-runtime.zip",@"work\vosk-runtime.zip",@"work\speech-model.zip",@"models\ggml-base.en.bin",@"models\qwen2.5-1.5b-instruct-q4_k_m.gguf",@"models\kokoro\kokoro-v1.0.onnx",@"models\kokoro\voices-v1.0.bin"}){
                var file=Path.Combine(path,item);
                Directory.CreateDirectory(Path.GetDirectoryName(file));File.Copy(Path.Combine(cache,item),file);
            }
        }
        update("Downloading and verifying dependencies. This can take several minutes.");
        Exec(path,"setup.ps1"," -PrivateRuntime",update);
        if(!test)Exec(path,"Create-Shortcuts.ps1","",update);
    }
    static void Exec(string path,string script,string flags,Action<string> update){
        var info=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
            "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \""+Path.Combine(path,script)+"\""+flags){
            WorkingDirectory=path,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var key in new[]{"GEMINI_API_KEY","INWORLD_API_KEY","OPENROUTER_API_KEY","SHRUTI_SESSION_TOKEN","GH_TOKEN","GITHUB_TOKEN","NODE_OPTIONS","PYTHONPATH","PYTHONHOME"})info.EnvironmentVariables.Remove(key);
        info.EnvironmentVariables["PSModulePath"]=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\Modules");
        using(var child=Process.Start(info)){
            var errors=child.StandardError.ReadToEndAsync();
            string line;
            while((line=child.StandardOutput.ReadLine())!=null){
                if(line.StartsWith("Downloading ")&&!line.Contains("://")||line.StartsWith("Setting up ")) update(line);
            }
            child.WaitForExit();
            if(child.ExitCode!=0){
                var text=errors.GetAwaiter().GetResult();
                string reason=text.Contains("Checksum")?"A download failed integrity checks.":text.Contains("timed out")?"A connection timed out.":"Check your connection, available disk space and Windows prerequisites.";
                throw new Exception(script+" failed. "+reason+"\r\nSee docs\\SETUP.md in "+path);
            }
        }
    }
    [STAThread] static int Main(string[] args){
        if(args.Length==2 && args[0]=="--check"){
            string target=Path.Combine(Path.GetTempPath(),"ShrutiCheck-"+Guid.NewGuid().ToString("N").Substring(0,10));
            Console.WriteLine(target);try{Run(target,true,args[1]=="online"?null:args[1],Console.WriteLine);return 0;}
            catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
        }
        Application.EnableVisualStyles();Application.Run(new WindowsSetup());return 0;
    }
}
