using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;

internal static class ShrutiStyle {
    internal static readonly Icon AppIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    internal static Color Ink=Gray(20), Paper=Gray(245), Soft=Gray(181), Line=Gray(58);
    internal static Color Gray(int n){return Color.FromArgb(n,n,n);}
    internal static Font Face(float size,string family="Segoe UI"){return new Font(family,size,FontStyle.Regular,GraphicsUnit.Pixel);}
    internal static void Round(Control c,int radius){
        using(var path=new GraphicsPath()){
            int d=radius*2,w=c.Width,h=c.Height;
            path.AddArc(0,0,d,d,180,90);path.AddArc(w-d,0,d,d,270,90);
            path.AddArc(w-d,h-d,d,d,0,90);path.AddArc(0,h-d,d,d,90,90);
            path.CloseFigure();
            var old=c.Region;c.Region=new Region(path);if(old!=null)old.Dispose();
        }
    }
    // Share one still frame of the real orb. No animation timers in the menus.
    static readonly Lazy<Bitmap> emblem=new Lazy<Bitmap>(()=>{
        using(var orb=new AssistantOrb()){
            orb.UseExternalClock();
            return orb.Render(200);
        }
    });
    internal static void Mark(Graphics g,float x,float y,float size){
        var state=g.Save();
        try{
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            // The idle sphere occupies the middle 70 percent of its canvas.
            g.DrawImage(emblem.Value,new RectangleF(x,y,size,size),new RectangleF(29,29,142,142),GraphicsUnit.Pixel);
        }finally{g.Restore(state);}
    }
    internal static void Chart(Graphics g){
        g.Clear(Ink);
        using(var title=Face(38,"Georgia"))
        using(var small=Face(14,"Segoe UI Semibold"))
        using(var month=Face(20))
        using(var grid=new Pen(Line)){
            Mark(g,43,30,24);
            TextRenderer.DrawText(g,"S H R U T I    /    R E A D I N G",small,new Point(76,33),Soft);
            TextRenderer.DrawText(g,"Books read",title,new Point(38,65),Paper);
            for(int i=0;i<=3;i++)g.DrawLine(grid,48,403-i*82,752,403-i*82);
            for(int i=0;i<3;i++){
                int count=new[]{3,9,6}[i],x=160+i*240,h=count*27;
                using(var b=new SolidBrush(Gray(new[]{134,242,190}[i])))g.FillRectangle(b,x-63,403-h,126,h);
                TextRenderer.DrawText(g,count.ToString(),month,new Rectangle(x-64,366-h,128,30),Paper,TextFormatFlags.HorizontalCenter);
                TextRenderer.DrawText(g,new[]{"April","May","June"}[i],month,new Rectangle(x-80,417,160,36),Soft,TextFormatFlags.HorizontalCenter);
            }
        }
    }
    internal static void Apply(ToolStripDropDownMenu menu,bool main=true){
        var renderer=new MonoMenu();
        menu.Renderer=renderer;menu.BackColor=Ink;menu.ForeColor=Paper;
        menu.ShowImageMargin=false;menu.ShowCheckMargin=false;
        menu.Font=renderer.Body;menu.Padding=new Padding(7,7,7,7);
        menu.MinimumSize=new Size(main?322:282,0);
        foreach(ToolStripItem item in menu.Items){
            var entry=item as ToolStripMenuItem;
            if(entry==null)continue;
            entry.Padding=new Padding(34,7,24,7);
            entry.AutoSize=false;entry.Size=new Size(main?308:286,36);
            if(entry.HasDropDownItems){
                var child=entry.DropDown as ToolStripDropDownMenu;
                if(child!=null)Apply(child,false);
            }
        }
        if(main){
            menu.Items.Insert(0,new ToolStripMenuItem("Shruti"){Name="brand",Enabled=false,AutoSize=false,Size=new Size(302,52)});
        }
        menu.ItemAdded+=(sender,e)=>{
            if(e.Item is ToolStripMenuItem){
                e.Item.AutoSize=false;e.Item.Size=new Size(360,36);
            }
        };
        menu.SizeChanged+=delegate{if(menu.Width>35 && menu.Height>35)Round(menu,13);};
        menu.Disposed+=delegate{renderer.Release();};
    }
    sealed class MonoMenu:ToolStripProfessionalRenderer {
        internal readonly Font Body=Face(15);
        readonly Font symbol=Face(16,"Segoe MDL2 Assets"), brand=Face(26,"Georgia"), hint=Face(12,"Segoe UI Semibold");
        internal void Release(){Body.Dispose();symbol.Dispose();brand.Dispose();hint.Dispose();}
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(Ink);}
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){}
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e){}
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e){}
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e){
            using(var p=new Pen(Line))e.Graphics.DrawLine(p,11,e.Item.Height/2,e.Item.Width-12,e.Item.Height/2);
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
            if(e.Item.Selected && e.Item.Enabled)
                using(var b=new SolidBrush(Gray(53)))e.Graphics.FillRectangle(b,1,0,e.Item.Width-2,e.Item.Height);
            DrawRow(e.Graphics,(ToolStripMenuItem)e.Item);
        }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e){}
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){}
        void DrawRow(Graphics graphics,ToolStripMenuItem item){
            int w=item.Width,h=item.Height;
            if(item.HasDropDownItems){
                int x=w-20,y=h/2;
                using(var p=new Pen(Soft,1.4f))graphics.DrawLines(p,new[]{new Point(x,y-4),new Point(x+4,y),new Point(x,y+4)});
            }
            var flags=TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis;
            if(item.Name=="brand"){
                Mark(graphics,10,(h-30)/2,30);
                TextRenderer.DrawText(graphics,"Shruti",brand,new Rectangle(46,0,w-55,h),Paper,flags);
                return;
            }
            string glyph=item.Checked?"\uE73E":item.Tag as string;
            if(glyph!=null)TextRenderer.DrawText(graphics,glyph,symbol,new Rectangle(5,0,32,h),Soft,flags|TextFormatFlags.HorizontalCenter);
            string shortcut=item.Name=="heard"?"Ctrl + Shift + F12":item.Name=="open"?"Left Alt":"";
            int extra=shortcut==""?0:TextRenderer.MeasureText(shortcut,hint).Width+5;
            TextRenderer.DrawText(graphics,item.Text.Replace("&&","&"),Body,new Rectangle(39,0,w-66-extra,h),item.Enabled?Paper:Soft,flags);
            if(extra>0)TextRenderer.DrawText(graphics,shortcut,hint,new Rectangle(w-extra-12,0,extra,h),Soft,flags|TextFormatFlags.Right);
        }
    }
}

internal sealed class ShrutiSheet:Form {
    readonly Panel body=new Panel();
    readonly float scale;
    readonly Font title,caption,copy,lead;
    int y;
    int U(int value){return (int)Math.Round(scale*value);}
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("uxtheme.dll",CharSet=CharSet.Unicode)] static extern int SetWindowTheme(IntPtr handle,string theme,string subId);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
    internal ShrutiSheet(string heading,params string[] rows){
        Icon=ShrutiStyle.AppIcon;Text="Shruti AI Voice Assistant – "+heading;FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.CenterScreen;ShowInTaskbar=false;TopMost=true;
        BackColor=ShrutiStyle.Ink;ForeColor=ShrutiStyle.Paper;DoubleBuffered=true;KeyPreview=true;
        AutoScaleMode=AutoScaleMode.None;
        var area=Screen.FromPoint(Cursor.Position).WorkingArea;
        using(var g=CreateGraphics())scale=Math.Min(g.DpiX/96f,Math.Min((area.Height-24)/450f,(area.Width-24)/510f));
        title=ShrutiStyle.Face(U(36),"Georgia");caption=ShrutiStyle.Face(U(12),"Segoe UI Semibold");
        copy=ShrutiStyle.Face(U(16));lead=ShrutiStyle.Face(U(18),"Segoe UI Semibold");
        ClientSize=new Size(U(554),U(440));
        body.SetBounds(U(32),U(137),Width-U(55),U(220));
        body.HandleCreated+=delegate{SetWindowTheme(body.Handle,"DarkMode_Explorer",null);};
        body.AutoScroll=true;Controls.Add(body);
        for(int i=0;i+1<rows.Length;i+=2){
            if(string.IsNullOrWhiteSpace(rows[i+1]))continue;
            Add(rows[i].ToUpperInvariant(),caption,ShrutiStyle.Soft,6);
            Add(rows[i+1],i==0?lead:copy,ShrutiStyle.Paper,22);
        }
        body.Height=Math.Min(Math.Max(U(105),y-U(12)),Math.Min(U(520),area.Height-U(260)));
        Height=body.Bottom+U(95);
        ShrutiStyle.Round(this,U(18));
        var done=ButtonFor("Done",Width-U(134),Height-U(63),102,40,true);
        done.DialogResult=DialogResult.OK;AcceptButton=done;CancelButton=done;
        var close=ButtonFor("×",Width-U(60),U(15),32,32,false);close.AccessibleName="Close";close.DialogResult=DialogResult.Cancel;
        if(heading!="Voice guide" && !heading.StartsWith("Step ")){
            var guide=ButtonFor("Voice guide",U(32),Height-U(63),113,40,false);
            guide.Click+=delegate{Guide();};
        }
        Paint+=(sender,e)=>{
            var g=e.Graphics;
            ShrutiStyle.Mark(g,U(32),U(24),U(24));
            TextRenderer.DrawText(g,"S H R U T I",caption,new Point(U(63),U(28)),ShrutiStyle.Soft);
            TextRenderer.DrawText(g,heading,title,new Point(U(27),U(62)),ForeColor);
            using(var pen=new Pen(ShrutiStyle.Line)){
                g.DrawLine(pen,U(32),U(116),Width-U(32),U(116));
                g.DrawLine(pen,U(32),body.Bottom+U(9),Width-U(32),body.Bottom+U(9));
            }
        };
        MouseDown+=(sender,e)=>{if(e.Button==MouseButtons.Left && e.Y<U(116)){ReleaseCapture();SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);}};
        KeyDown+=(sender,e)=>{
            if(e.KeyCode==Keys.PageDown || e.KeyCode==Keys.PageUp){
                body.AutoScrollPosition=new Point(0,-body.AutoScrollPosition.Y+(e.KeyCode==Keys.PageDown?1:-1)*(body.Height-U(25)));e.Handled=true;
            }
        };
        Shown+=delegate{Activate();done.Focus();};
    }
    void Add(string text,Font font,Color color,int spacing){
        int width=body.Width-SystemInformation.VerticalScrollBarWidth-U(11);
        var label=new Label{Text=text,Font=font,ForeColor=color,UseMnemonic=false,AutoSize=true,MaximumSize=new Size(width,0),Location=new Point(0,y)};
        body.Controls.Add(label);y+=label.PreferredHeight+U(spacing);
    }
    Button ButtonFor(string text,int x,int top,int width,int height,bool primary){
        var b=new Button{Text=text,FlatStyle=FlatStyle.Flat,Font=copy,BackColor=primary?ShrutiStyle.Paper:ShrutiStyle.Gray(39),ForeColor=primary?BackColor:ForeColor,Cursor=Cursors.Hand};
        b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=ShrutiStyle.Gray(primary?211:62);
        b.SetBounds(x,top,U(width),U(height));ShrutiStyle.Round(b,U(10));Controls.Add(b);return b;
    }
    protected override void Dispose(bool disposing){
        base.Dispose(disposing);
        if(disposing){title.Dispose();caption.Dispose();copy.Dispose();lead.Dispose();}
    }
    internal static ShrutiSheet Lesson(int page){
        ShrutiSheet f;
        if(page==0) f=new ShrutiSheet("Step 1   Meet Shruti",
            "Try your first request","After finishing this guide, tap Left Alt once. When the pink orb appears, say “Set a timer for ten seconds.”",
            "Wait for the reply","Pause for about three seconds. No second keypress is needed. Press any key to silence the timer when it rings.",
            "Wake by voice","Say “Hey Shruti” instead of pressing Alt. Wake listening uses your microphone locally and is on by default after startup.");
        else if(page==1) f=new ShrutiSheet("Step 2   Find your controls",
            "Open the menu","Click the up arrow near the Windows clock. Right-click the pink orb. If it is already beside the clock, right-click it there.",
            "Microphone","Choose Settings → Wake listening to switch hands-free listening off or on. Left Alt still works when wake listening is off.",
            "Check a request","Press Ctrl + Shift + F12 to see what Shruti heard and how it replied. Choose Stop in the tray to stop a reply, or Exit to close Shruti.");
        else f=new ShrutiSheet("Step 3   Try a task",
            "Everyday tasks","“Open Calculator.”\n“Remind me every Thursday to water my plants.”",
            "Study and remember","“Explain a variable in programming.”\n“Remember my favourite colour is green.”",
            "Before using connected apps","WhatsApp calls and messages can go out immediately. Email opens for review. Cloud providers receive text when selected.",
            "Come back anytime","Right-click the tray orb → Getting started. Choose Voice guide for more examples.");
        var done=(Button)f.AcceptButton;
        done.Text=page==2?"Finish":"Next";
        f.CancelButton=null;
        if(page>0)f.ButtonFor("Back",f.U(32),f.Height-f.U(63),80,40,false).DialogResult=DialogResult.Retry;
        if(page<2)f.ButtonFor("Skip guide",f.Width-f.U(256),f.Height-f.U(63),110,40,false).DialogResult=DialogResult.Ignore;
        f.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Escape)f.DialogResult=DialogResult.Cancel;};
        return f;
    }
    internal static bool Walkthrough(bool firstRun,string testMarker=null){
        var marker=testMarker??System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Shruti","welcome-v1.done");
        if(firstRun && System.IO.File.Exists(marker))return true;
        for(int page=0;page<3;){
            using(var f=Lesson(page)){
                var result=f.ShowDialog();
                if(result==DialogResult.Retry){page--;continue;}
                if(result==DialogResult.Ignore)break;
                if(result!=DialogResult.OK)return false;
                page++;
            }
        }
        if(firstRun)try{
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(marker));
            System.IO.File.WriteAllText(marker,"1");
        }catch(System.IO.IOException){}catch(UnauthorizedAccessException){}
        return true;
    }
    internal static void Open(string heading,params string[] rows){using(var sheet=new ShrutiSheet(heading,rows))sheet.ShowDialog();}
    internal static string[] History(string request,string answer,string error,string call,string result){
        if(request==null)return new[]{"Getting started","Your first request will appear here.","Try it","Press Left Alt and say “Give me my daily briefing.”","Return here","Press Ctrl + Shift + F12 to see what Shruti heard.","Last error",error=="No errors."?null:error};
        return new[]{"You said",request,"Shruti",answer??"Working on your request…","Last error",error=="No errors."?null:error,
            "Last call",call,"Call result",call==null?null:result??"Call not confirmed."};
    }
    internal static void Guide(){using(var sheet=CreateGuide())sheet.ShowDialog();}
    internal static ShrutiSheet CreateGuide(){
        return new ShrutiSheet("Voice guide","Start a conversation","Tap Left Alt or say “Hey Shruti”. Speak naturally, then pause for three seconds.",
            "Your day","“Give me my daily briefing.”\n“Give me an offline briefing.”\n“Set a timer for ten minutes.”",
            "Workspace","“Save my current workspace.”\n“Prepare my laptop for studying.”\n“Restore my previous workspace.”",
            "Study","“Summarize my latest downloaded PDF.”\n“Make revision notes from this PDF.”",
            "Screen & browser","“Explain this chart.”\n“Switch to the next tab.”",
            "Shortcuts","Ctrl + Shift + F12 opens Last heard. Esc closes this guide.");
    }
}
