using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// Plain text only. User selection never enters chat or the general command router.
internal sealed class PdfQuestion:Form {
    readonly TextBox page=new TextBox(),question=new TextBox();
    readonly NumericUpDown number=new NumericUpDown();
    readonly Label count=new Label(),status=new Label();
    readonly Button open=new Button(),take=new Button(),solve=new Button();
    readonly CancellationTokenSource life=new CancellationTokenSource();
    readonly TaskCompletionSource<Command> result=new TaskCompletionSource<Command>(TaskCreationOptions.RunContinuationsAsynchronously);
    string[] pages;
    int sourcePage;
    readonly float scale;
    int U(int n){return (int)Math.Round(n*scale);}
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
    internal PdfQuestion(){
        Icon=ShrutiStyle.AppIcon;Text="Shruti AI Voice Assistant  /  Textbook maths";
        BackColor=ShrutiStyle.Ink;FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.CenterScreen;AutoScaleMode=AutoScaleMode.None;
        var area=Screen.FromPoint(Cursor.Position).WorkingArea;
        using(var g=CreateGraphics())scale=Math.Min(g.DpiX/96f,Math.Min((area.Width-36f)/900,(area.Height-40f)/700));
        ClientSize=new Size(U(900),U(700));ShrutiStyle.Round(this,U(20));
        Paint+=(s,e)=>ShrutiStyle.Mark(e.Graphics,U(36),U(31),U(29));
        Place(new Label(),79,21,600,56,"Textbook maths",35);
        var close=new Button();Place(close,820,23,45,40,"×",22);
        close.AccessibleName="Close textbook";close.Click+=delegate{Close();};
        Place(open,35,92,159,42,"Open PDF…",17);
        Place(new Label(),220,100,55,35,"Page",16);
        number.Minimum=1;number.Maximum=1;number.Enabled=false;number.AccessibleName="PDF page number";
        number.BackColor=ShrutiStyle.Gray(37);
        Place(number,273,96,85,38,"1",18);
        Place(count,374,99,223,35,"",16);
        Place(take,631,92,234,42,"Use selected text",17);
        foreach(var box in new[]{page,question}){
            box.Multiline=true;box.BorderStyle=BorderStyle.FixedSingle;box.BackColor=ShrutiStyle.Gray(32);
            box.ScrollBars=ScrollBars.Vertical;box.HideSelection=false;box.AcceptsReturn=true;
        }
        page.ReadOnly=true;page.AccessibleName="PDF text";
        Place(page,35,153,830,220,"Open a textbook and highlight one complete question. You can also type or paste the problem below.",18);
        Place(new Label(),35,397,820,32,"YOUR QUESTION    /    Check the numbers, signs and units",16);
        question.AccessibleName="Question to solve";question.MaxLength=500;
        Place(question,35,436,830,99,"",19);
        Place(status,35,553,830,64,"",16);status.ForeColor=ShrutiStyle.Soft;
        Place(solve,643,627,222,46,"Solve question",17);
        solve.BackColor=ShrutiStyle.Paper;solve.ForeColor=ShrutiStyle.Ink;
        Place(new Label(),35,638,565,36,"Local processing    /    One question at a time",16);
        take.Enabled=false;solve.Enabled=false;
        open.Click+=async delegate{await Choose();};
        number.ValueChanged+=delegate{DisplayPage();};
        take.Click+=delegate{
            string text=page.SelectedText.Trim();
            if(text.Length==0||text.Length>500){question.Clear();status.Text="Highlight one problem of up to 500 characters on the page above.";return;}
            question.Text=text;sourcePage=(int)number.Value;question.Focus();
        };
        question.TextChanged+=delegate{
            sourcePage=0;
            solve.Enabled=question.Text.Trim().Length>0;
            status.Text=solve.Enabled?"Edit any PDF extraction errors before solving. Use x^2 for x squared.":"Try “Twice a number plus five is seventeen. Find the number.”";
        };
        solve.Click+=delegate{
            var answer=WordProblem.Selected(question.Text);
            if(answer==null){status.Text=WordProblem.Guidance+" Check for missing values, zero divisors or mixed units.";return;}
            answer.SourcePage=sourcePage;
            result.TrySetResult(answer);Close();
        };
        KeyPreview=true;KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)Close();};
    }
    void DisplayPage(){
        if(pages==null)return;
        question.Clear();page.Text=pages[(int)number.Value-1]??"";
        page.Select(0,0);page.ScrollToCaret();
        take.Enabled=!string.IsNullOrWhiteSpace(page.Text);
        status.Text=take.Enabled?"Highlight a question on this page and click Use selected text.":"No readable text on this page. Paste the question below or try Scan equation for a picture.";
    }
    async Task Choose(){
        using(var picker=new OpenFileDialog{Title="Select a textbook",Filter="PDF textbook|*.pdf",RestoreDirectory=true}){
            if(picker.ShowDialog(this)==DialogResult.OK)await Read(picker.FileName);
        }
    }
    async Task Read(string file){
        pages=null;page.Clear();question.Clear();count.Text="";number.Enabled=take.Enabled=open.Enabled=question.Enabled=false;
        status.Text="Reading the PDF locally…";
        var token=life.Token;
        try{
            var book=await Task.Run(()=>PdfStudy.Extract(file,token),token);
            if(token.IsCancellationRequested)return;
            if(book==null||book.pages==null||book.pages.Length==0){
                status.Text=book!=null&&book.error=="locked"?"This PDF is locked. Paste one question below.":"Couldn't extract this PDF. Try a smaller text PDF or paste a question.";return;
            }
            pages=book.pages;number.Maximum=pages.Length;number.Value=1;number.Enabled=true;
            count.Text="of "+pages.Length+(book.limited?"  (partial PDF)":"");
            DisplayPage();
        }catch(Exception){if(!token.IsCancellationRequested)status.Text="The local PDF reader is unavailable. Paste a question below.";}
        finally{if(!token.IsCancellationRequested)open.Enabled=question.Enabled=true;}
    }
    internal async Task<Command> Review(string mode,CancellationToken token){
        token.ThrowIfCancellationRequested();Show();Activate();
        using(token.Register(()=>{try{BeginInvoke(new Action(Close));}catch(InvalidOperationException){}})){
            if(mode=="file")await Choose();else question.Focus();
            return await result.Task;
        }
    }
    internal async Task<Command> Diagnostic(string file,string image){
        Show();await Read(file);
        if(pages==null||pages.Length!=2)throw new InvalidOperationException("PDF fixture missing");
        number.Value=2;
        int start=page.Text.IndexOf("Twice",StringComparison.Ordinal);
        page.Select(start,page.Text.Length-start);take.PerformClick();
        using(var bmp=new Bitmap(Width,Height)){
            DrawToBitmap(bmp,ClientRectangle);bmp.Save(image,System.Drawing.Imaging.ImageFormat.Png);
        }
        solve.PerformClick();
        if(!result.Task.IsCompleted)throw new InvalidOperationException("Question rejected");
        return await result.Task;
    }
    protected override void Dispose(bool disposing){
        if(disposing&&!IsDisposed){life.Cancel();result.TrySetResult(null);life.Dispose();pages=null;}
        base.Dispose(disposing);
    }
}
