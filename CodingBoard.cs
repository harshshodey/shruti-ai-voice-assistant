using System;
using System.Windows.Forms;
using System.Drawing;
using System.Threading;

internal sealed class CodingBoard:Form {
    readonly CodingTutor tutor;
    readonly TextBox code=new TextBox(),answer=new TextBox(),comment=new TextBox();
    readonly Label heading=new Label(),prompt=new Label(),score=new Label();
    readonly Button check=new Button(),hint=new Button(),next=new Button(),review=new Button(),topic=new Button();
    readonly Button[] subjects=new Button[CodingTutor.Subjects.Length];
    readonly float scale;
    string draft="";
    bool reviewing;
    CancellationTokenSource reading;
    int U(int x){return (int)Math.Round(x*scale);}
    void Place(Control c,int x,int y,int w,int h,string text,int size,string font="Segoe UI"){
        c.SetBounds(U(x),U(y),U(w),U(h));c.Font=ShrutiStyle.Face(U(size),font);
        c.Text=text;c.ForeColor=ShrutiStyle.Paper;
        var b=c as Button;
        if(b!=null){b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.BackColor=ShrutiStyle.Gray(38);b.Cursor=Cursors.Hand;}
        Controls.Add(c);
    }
    internal CodingBoard(CodingTutor model){
        tutor=model;
        Icon=ShrutiStyle.AppIcon;Text="Shruti AI Voice Assistant  /  Coding tutor";BackColor=ShrutiStyle.Ink;StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.None;AutoScaleMode=AutoScaleMode.None;KeyPreview=true;
        var area=Screen.FromPoint(Cursor.Position).WorkingArea;
        using(var g=CreateGraphics())scale=Math.Min(g.DpiX/96f,Math.Min((area.Width-32f)/920,(area.Height-44f)/682));
        ClientSize=new Size(U(920),U(682));ShrutiStyle.Round(this,U(20));
        Paint+=(s,e)=>ShrutiStyle.Mark(e.Graphics,U(33),U(29),U(28));
        Place(new Label(),77,31,325,33,"S H R U T I     /     Coding tutor",16,"Segoe UI Semibold");
        Place(score,687,31,155,33,"",16);
        var close=new Button();Place(close,848,22,40,40,"×",22);close.AccessibleName="Close coding tutor";close.Click+=delegate{Close();};
        for(int i=0;i<subjects.Length;i++){
            int index=i;
            var b=subjects[i]=new Button();
            Place(b,33+i*144,82,134,43,CodingTutor.Subjects[i],16);
            b.Click+=delegate{tutor.Run("start "+index+" 0");Present(false);};
        }
        Place(heading,32,143,855,55,"",34,"Georgia");
        Place(prompt,33,202,854,62,"",18);
        code.Multiline=true;code.AcceptsReturn=true;code.AcceptsTab=true;code.MaxLength=1800;
        code.BorderStyle=BorderStyle.FixedSingle;code.ScrollBars=ScrollBars.Both;code.WordWrap=false;
        code.AccessibleName="Lesson code or review input";code.BackColor=ShrutiStyle.Gray(30);
        Place(code,33,268,854,171,"",19,"Consolas");
        comment.Multiline=true;comment.ReadOnly=true;comment.ScrollBars=ScrollBars.Vertical;
        comment.BackColor=BackColor;comment.BorderStyle=BorderStyle.None;comment.AccessibleName="Tutor feedback";
        Place(comment,33,523,854,130,"",17);
        answer.AccessibleName="Numeric answer";answer.BackColor=ShrutiStyle.Gray(39);answer.MaxLength=6;
        Place(answer,33,463,90,42,"",21);
        Place(check,136,456,145,46,"Check",16);check.BackColor=ShrutiStyle.Paper;check.ForeColor=ShrutiStyle.Ink;
        Place(hint,291,456,92,46,"Hint",16);
        Place(next,393,456,154,46,"Next exercise",16);
        Place(topic,557,456,144,46,"Next lesson",16);
        Place(review,711,456,176,46,"Review code",16);
        next.Click+=delegate{tutor.Run("next");Present(false);};
        topic.Click+=delegate{tutor.Run("topic");Present(false);};
        hint.Click+=delegate{comment.Text=tutor.Run("hint");};
        review.Click+=delegate{Present(!reviewing);};
        answer.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;check.PerformClick();}};
        check.Click+=async delegate{
            if(!reviewing){comment.Text=tutor.Run("guess "+answer.Text.Trim());score.Text=tutor.Stats;return;}
            if(string.IsNullOrWhiteSpace(code.Text)){comment.Text="Paste your example above first.";return;}
            using(var source=new CancellationTokenSource()){
                reading=source;check.Enabled=false;code.ReadOnly=true;comment.Text="Reviewing locally with Qwen…";
                try{
                    string result=await LocalBrain.ReviewCode(tutor.Subject,code.Text,source.Token);
                    if(!IsDisposed&&reading==source)comment.Text="Local review · code was not run\r\n"+result.Replace("\r","").Replace("\n","\r\n");
                }catch(Exception){
                    if(!IsDisposed&&reading==source)comment.Text="Local review could not finish. Check the Qwen installation or try a shorter example.";
                }finally{if(!IsDisposed&&reading==source){reading=null;check.Enabled=true;code.ReadOnly=false;}}
            }
        };
        KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)Close();};
        FormClosed+=delegate{tutor.End();};
    }
    void CancelReview(){if(reading!=null){reading.Cancel();reading=null;}}
    protected override void Dispose(bool disposing){if(disposing)CancelReview();base.Dispose(disposing);}
    internal void Present(bool edit){
        CancelReview();
        if(reviewing)draft=code.Text;
        reviewing=edit;
        foreach(var b in subjects){
            bool selected=b.Text==tutor.Subject;
            b.BackColor=selected?ShrutiStyle.Paper:ShrutiStyle.Gray(38);
            b.ForeColor=selected?ShrutiStyle.Ink:ShrutiStyle.Paper;
        }
        heading.Text=edit?"Review your "+tutor.Subject+" code":tutor.Title;
        prompt.Text=edit?"Paste code only. Put your goal or error in a comment. Leave out secrets. Local review checks up to 1,800 characters without running code.":tutor.Prompt;
        score.Text=tutor.Stats;
        code.ReadOnly=!edit;code.ScrollBars=edit?ScrollBars.Both:ScrollBars.None;code.Text=edit?draft:tutor.Example.Replace("\n","\r\n");
        comment.ScrollBars=edit?ScrollBars.Vertical:ScrollBars.None;
        code.Select(0,0);code.ScrollToCaret();
        answer.Visible=hint.Visible=next.Visible=topic.Visible=!edit;
        answer.Clear();check.Enabled=true;check.Left=U(edit?33:136);check.Text=edit?"Review locally":"Check";
        review.Text=edit?"Back to lesson":"Review code";
        comment.Text=edit?"Feedback will appear here. Verify suggestions in your own editor.":tutor.Feedback==tutor.Subject+". "+tutor.Title+". "+tutor.Prompt+" Say your answer, or ask for a hint."?"Say the answer or enter a number and press Enter. Ask for a hint if you get stuck.":tutor.Feedback;
        if(!Visible)Show();BringToFront();
        if(edit)code.Focus();else answer.Focus();
    }
}
