using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class EquationScan : Form {
    internal static string Canonical(string value){
        if(string.IsNullOrWhiteSpace(value)||value.Length>120)return "";
        string text=value.Trim().ToLowerInvariant().Replace('−','-').Replace('–','-').Replace("²","^2").Replace("^{2}","^2")
            .Replace(@"\(","").Replace(@"\)","").Replace(@"\[","").Replace(@"\]","").Trim('$',' ','\u0060');
        text=Regex.Replace(text,@"(?<=\d)\s*\*\s*x","x");
        return MathTutor.ValidEquation(text)?text.Replace(" ",""):"";
    }
    internal static async Task<string> Read(Bitmap image,CancellationToken token){
        string encoded=ScreenReader.EncodeImage(image);
        token.ThrowIfCancellationRequested();
        return Canonical(await LocalBrain.DescribeImage(encoded,"",token,true));
    }
    internal static Bitmap Crop(Bitmap source,Rectangle area){
        area.Intersect(new Rectangle(Point.Empty,source.Size));
        if(area.Width<8||area.Height<8)throw new ArgumentException();
        double ratio=Math.Min(3,Math.Min(1000.0/area.Width,720.0/area.Height));
        int w=Math.Max(1,(int)(area.Width*ratio)),h=Math.Max(1,(int)(area.Height*ratio));
        var image=new Bitmap(w+60,h+60,PixelFormat.Format24bppRgb);
        using(var g=Graphics.FromImage(image)){
            g.Clear(Color.White);g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.DrawImage(source,new Rectangle(30,30,w,h),area,GraphicsUnit.Pixel);
        }
        return image;
    }
    internal static Bitmap LoadPhoto(string path){
        if(new FileInfo(path).Length>32000000)throw new ArgumentException();
        using(var original=Image.FromFile(path)){
            if((long)original.Width*original.Height>52000000)throw new ArgumentException();
            if(Array.IndexOf(original.PropertyIdList,274)>=0){
                var data=original.GetPropertyItem(274).Value;
                if(data.Length>0&&data[0]>=1&&data[0]<=8)
                    original.RotateFlip((RotateFlipType)new[]{0,0,4,2,6,5,1,7,3}[data[0]]);
            }
            return new Bitmap(original);
        }
    }
    readonly Panel preview=new Panel();
    readonly TextBox input=new TextBox();
    readonly Label status=new Label();
    readonly Button scan=new Button(),solve=new Button();
    readonly CancellationTokenSource lifetime=new CancellationTokenSource();
    readonly TaskCompletionSource<string> done=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
    Bitmap page;
    Rectangle selection;
    Point start;
    bool dragging,busy;
    readonly float scale;
    int U(int n){return (int)Math.Round(scale*n);}
    void Place(Control c,int x,int y,int w,int h,string text,int size){
        c.SetBounds(U(x),U(y),U(w),U(h));c.Text=text;
        c.Font=ShrutiStyle.Face(U(size),size>=30?"Georgia":"Segoe UI");
        c.ForeColor=ShrutiStyle.Paper;
        if(c is Button){
            var b=(Button)c;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderColor=ShrutiStyle.Line;
            b.BackColor=ShrutiStyle.Gray(38);b.Cursor=Cursors.Hand;
        }
        Controls.Add(c);
    }
    internal EquationScan(){
        Icon=ShrutiStyle.AppIcon;Text="Shruti AI Voice Assistant  /  Equation reader";BackColor=ShrutiStyle.Ink;
        FormBorderStyle=FormBorderStyle.None;MaximizeBox=false;MinimizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;AutoScaleMode=AutoScaleMode.None;
        var area=Screen.FromPoint(Cursor.Position).WorkingArea;
        using(var g=CreateGraphics())scale=Math.Min(g.DpiX/96f,Math.Min((area.Width-50f)/840,(area.Height-90f)/650));
        ClientSize=new Size(U(840),U(650));
        ShrutiStyle.Round(this,U(18));
        Paint+=(s,e)=>ShrutiStyle.Mark(e.Graphics,U(33),U(27),U(29));
        var close=new Button();
        Place(close,763,20,45,39,"×",22);close.AccessibleName="Close equation reader";
        close.Click+=delegate{Close();};
        Place(new Label(),75,19,600,49,"Read an equation",34);
        Place(new Label(),31,72,783,31,"Drag around one equation, then choose Read selection. Processing stays on this PC.",17);
        Place(preview,32,114,776,291,"",14);
        preview.BackColor=ShrutiStyle.Gray(34);preview.Cursor=Cursors.Cross;
        preview.Paint+=(s,e)=>{
            if(page==null)return;
            Rectangle img=ImageBox();
            e.Graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
            e.Graphics.DrawImage(page,img);
            if(selection.Width>0&&selection.Height>0){
                var r=selection;
                using(var mask=new Region(img))
                using(var shade=new SolidBrush(Color.FromArgb(155,0,0,0))){
                    mask.Exclude(r);e.Graphics.FillRegion(shade,mask);
                }
                e.Graphics.DrawRectangle(Pens.Black,r);r.Inflate(1,1);e.Graphics.DrawRectangle(Pens.White,r);
            }
        };
        preview.MouseDown+=(s,e)=>{
            if(busy||page==null||e.Button!=MouseButtons.Left||!ImageBox().Contains(e.Location))return;
            start=e.Location;dragging=true;preview.Capture=true;ClearSelection();
        };
        preview.MouseMove+=(s,e)=>{
            if(!dragging)return;
            selection=Rectangle.Intersect(ImageBox(),Rectangle.FromLTRB(Math.Min(start.X,e.X),Math.Min(start.Y,e.Y),Math.Max(start.X,e.X),Math.Max(start.Y,e.Y)));
            preview.Invalidate();
        };
        preview.MouseUp+=(s,e)=>{dragging=false;preview.Capture=false;scan.Enabled=selection.Width>=8&&selection.Height>=8;};
        preview.MouseCaptureChanged+=delegate{if(!preview.Capture)dragging=false;};
        Place(status,31,422,782,50,"",16);status.ForeColor=ShrutiStyle.Soft;
        input.Multiline=true;input.AcceptsReturn=false;input.BorderStyle=BorderStyle.FixedSingle;input.BackColor=ShrutiStyle.Gray(38);
        input.MaxLength=90;input.AccessibleName="Check or correct equation";
        Place(input,32,475,776,48,"",24);
        var open=new Button();var paste=new Button();var all=new Button();
        Place(open,32,549,116,51,"Photo…",17);Place(paste,158,549,100,51,"Paste",17);
        Place(all,268,549,116,51,"Select all",16);Place(scan,394,549,198,51,"Read selection",17);
        Place(solve,602,549,206,51,"Solve equation",17);
        solve.BackColor=ShrutiStyle.Paper;solve.ForeColor=ShrutiStyle.Ink;
        Place(new Label(),31,611,770,30,"Check every sign and exponent before solving. Use x^2 for x squared.",15);
        open.Click+=delegate{if(!busy)Source("file");};
        paste.Click+=delegate{if(!busy)Source("clipboard");};
        all.Click+=delegate{if(!busy&&page!=null){ClearSelection();selection=ImageBox();scan.Enabled=true;preview.Invalidate();}};
        scan.Click+=async delegate{await ScanAsync();};
        input.TextChanged+=delegate{
            solve.Enabled=!busy&&Canonical(input.Text)!="";
            if(!busy&&input.Text.Length>0)status.Text=solve.Enabled?"Check the equation, then choose Solve equation.":"Use one equation with x, whole numbers, +, − and =. For example, x^2-5x+6=0.";
        };
        solve.Click+=delegate{
            string eq=Canonical(input.Text);
            if(busy||eq=="")return;
            done.TrySetResult(eq);Close();
        };
        scan.Enabled=solve.Enabled=false;
        KeyPreview=true;KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)Close();};
    }
    Rectangle ImageBox(){
        double fit=Math.Min((double)preview.Width/page.Width,(double)preview.Height/page.Height);
        int w=Math.Max(1,(int)(page.Width*fit)),h=Math.Max(1,(int)(page.Height*fit));
        return new Rectangle((preview.Width-w)/2,(preview.Height-h)/2,w,h);
    }
    void ClearSelection(){
        selection=Rectangle.Empty;input.Clear();scan.Enabled=false;preview.Invalidate();
        status.Text="Select just one line or type an equation below, for example 2x + 3 = 11.";
    }
    void Source(string mode){
        Bitmap next=null;
        try{
            if(mode=="file"){
                using(var picker=new OpenFileDialog{Title="Choose a photo of an equation",Filter="Photos and screenshots|*.png;*.jpg;*.jpeg;*.bmp",RestoreDirectory=true}){
                    if(picker.ShowDialog(this)!=DialogResult.OK)return;
                    next=LoadPhoto(picker.FileName);
                }
            }else if(mode=="clipboard"){
                using(var pic=Clipboard.GetImage()){
                    if(pic==null){status.Text="Copy an image with Windows + Shift + S, then choose Paste.";return;}
                    next=new Bitmap(pic);
                }
            }else{
                var bounds=Screen.FromPoint(Cursor.Position).Bounds;
                next=new Bitmap(bounds.Width,bounds.Height);
                using(var g=Graphics.FromImage(next))g.CopyFromScreen(bounds.Location,Point.Empty,bounds.Size);
            }
            if(page!=null)page.Dispose();
            page=next;next=null;ClearSelection();
        }catch(Exception){status.Text="Could not open that image. Try a smaller JPG or PNG, or paste a screenshot.";}
        finally{if(next!=null)next.Dispose();}
    }
    async Task ScanAsync(){
        if(busy||page==null||!scan.Enabled)return;
        busy=true;scan.Enabled=solve.Enabled=input.Enabled=false;
        input.Clear();status.Text="Reading the selected line locally…";
        try{
            var img=ImageBox();
            double kx=(double)page.Width/img.Width,ky=(double)page.Height/img.Height;
            var r=new Rectangle((int)((selection.X-img.X)*kx),(int)((selection.Y-img.Y)*ky),
                (int)Math.Ceiling(selection.Width*kx),(int)Math.Ceiling(selection.Height*ky));
            using(var crop=Crop(page,r))
            using(var limit=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token)){
                limit.CancelAfter(90000);
                string answer=await Task.Run(()=>Read(crop,limit.Token));
                if(IsDisposed||lifetime.IsCancellationRequested)return;
                input.Text=answer;
                status.Text=answer==""?"I couldn't read one equation. Select a clearer line or type it below.":"Does this match the image? Edit any mistakes before solving.";
            }
        }catch(Exception ex){
            if(!IsDisposed)status.Text=ex is FileNotFoundException?"Local vision files are missing. Run Setup-Vision.ps1 or type the equation.":"Could not read this selection. Try a clearer crop or type the equation.";
        }finally{
            busy=false;
            if(!IsDisposed){scan.Enabled=input.Enabled=true;solve.Enabled=Canonical(input.Text)!="";input.Focus();input.Select(input.TextLength,0);}
        }
    }
    internal async Task<string> DiagnosticRead(Bitmap sample,string previewPath){
        page=new Bitmap(sample);
        Show();
        ClearSelection();selection=ImageBox();scan.Enabled=true;
        await ScanAsync();
        if(!input.Visible||!input.Enabled||input.TextLength==0||GetChildAtPoint(input.Location)!=input)
            throw new InvalidOperationException("Review box unavailable");
        input.Refresh();
        using(var bmp=new Bitmap(Width,Height)){
            DrawToBitmap(bmp,new Rectangle(0,0,Width,Height));
            using(var field=new Bitmap(input.Width,input.Height)){
                input.DrawToBitmap(field,input.ClientRectangle);
                using(var canvas=Graphics.FromImage(bmp))canvas.DrawImageUnscaled(field,input.Location);
            }
            bmp.Save(previewPath,ImageFormat.Png);
        }
        if(done.Task.IsCompleted||!solve.Enabled)return "";
        solve.PerformClick();
        return await done.Task;
    }
    internal async Task<string> Review(string mode,CancellationToken token){
        token.ThrowIfCancellationRequested();
        if(mode=="screen")Source(mode);
        Show();Activate();
        using(token.Register(()=>{try{BeginInvoke(new Action(Close));}catch(InvalidOperationException){}})){
            if(mode!="screen")Source(mode);
            return await done.Task;
        }
    }
    protected override void Dispose(bool disposing){
        if(disposing&&!IsDisposed){
            lifetime.Cancel();done.TrySetResult(null);
            if(page!=null){page.Dispose();page=null;}
            lifetime.Dispose();
        }
        base.Dispose(disposing);
    }
}
