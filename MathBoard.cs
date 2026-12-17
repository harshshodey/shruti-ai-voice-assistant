using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Linq;

// One non-modal, movable board. All coordinates below use the same logical canvas.
internal sealed class MathBoard : Form {
    const int W=940,H=610;
    readonly MathTutor tutor;
    readonly float scale;
    readonly Color white=ShrutiStyle.Paper,muted=ShrutiStyle.Soft;
    readonly Button close=new Button();
    Point drag;
    bool moving;
    protected override bool ShowWithoutActivation {get{return true;}}
    internal MathBoard(MathTutor t){
        tutor=t;
        Icon=ShrutiStyle.AppIcon;Text="Shruti AI Voice Assistant • Maths tutor";FormBorderStyle=FormBorderStyle.None;
        BackColor=ShrutiStyle.Ink;DoubleBuffered=true;KeyPreview=true;
        AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.CenterScreen;
        var area=Screen.FromPoint(Cursor.Position).WorkingArea;
        using(var g=CreateGraphics())scale=Math.Min(g.DpiX/96f,Math.Min((area.Width-22f)/W,(area.Height-22f)/H));
        ClientSize=new Size(U(W),U(H));ShrutiStyle.Round(this,U(22));
        close.SetBounds(U(870),U(18),U(42),U(38));
        close.Text="×";close.AccessibleName="Close lesson";close.ForeColor=white;
        close.Font=ShrutiStyle.Face(U(24));close.FlatStyle=FlatStyle.Flat;
        close.FlatAppearance.BorderSize=0;close.FlatAppearance.MouseOverBackColor=ShrutiStyle.Line;
        close.Cursor=Cursors.Hand;close.Click+=delegate{Hide();};
        Controls.Add(close);
        KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)Hide();};
        MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left&&e.Y<U(76)){moving=true;drag=e.Location;Capture=true;}};
        MouseMove+=(s,e)=>{if(moving)Location=new Point(Cursor.Position.X-drag.X,Cursor.Position.Y-drag.Y);};
        MouseUp+=delegate{moving=false;Capture=false;};
        MouseCaptureChanged+=delegate{if(!Capture)moving=false;};
    }
    int U(float x){return (int)Math.Round(x*scale);}
    protected override void Dispose(bool disposing){if(disposing&&!close.IsDisposed)close.Font.Dispose();base.Dispose(disposing);}
    internal void RefreshLesson(){
        AccessibleDescription=(tutor.Problem??"")+" "+tutor.Reply;
        if(!Visible)Show();
        if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
        Invalidate();BringToFront();
    }
    const string MathFace="Cambria Math",Serif="Georgia",UI="Segoe UI",Bold="Segoe UI Semibold";
    static string N(double n){return n.ToString("0.#######",CultureInfo.InvariantCulture).Replace("-","−");}
    static string Sign(long n){return (n<0?" − ":" + ")+Math.Abs(n);}
    static string Term(long n,string suffix){return (n==-1?"−":n==1?"":N(n))+suffix;}
    internal static string Poly(long a,long b,long c){
        string s=a==0?"":Term(a,"x²");
        if(b!=0)s+=s==""?Term(b,"x"):(b<0?" − ":" + ")+Term(Math.Abs(b),"x");
        if(c!=0||s=="")s+=s==""?N(c):Sign(c);
        return s;
    }
    static string Ratio(long p,long q){
        if(q<0){p=-p;q=-q;}
        long x=Math.Abs(p),y=q;
        while(y!=0){long t=x%y;x=y;y=t;}
        return N(p/x)+(q==x?"":" / "+q/x);
    }
    static void Write(Graphics g,string text,float x,float y,float w,float h,float size,Color color,string family=UI,bool center=false){
        if(string.IsNullOrEmpty(text))return;
        using(var format=new StringFormat{Alignment=center?StringAlignment.Center:StringAlignment.Near,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisWord})
        using(var brush=new SolidBrush(color)){
            while(true){
                using(var f=ShrutiStyle.Face(size,family)){
                    if(size>12&&g.MeasureString(text,f,(int)w,format).Height>h+1){size--;continue;}
                    g.DrawString(text,f,brush,new RectangleF(x,y,w,h),format);break;
                }
            }
        }
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        var g=e.Graphics;g.ScaleTransform(scale,scale);
        g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        ShrutiStyle.Mark(g,36,24,27);
        Write(g,"S H R U T I",75,20,125,36,15,white,Bold);
        Write(g,"/      Mathematics",182,20,280,36,16,muted);
        Write(g,tutor.SourcePage>0?"PDF    /    PAGE  "+tutor.SourcePage:tutor.IsPractice?"P R A C T I C E":"L E S S O N",660,20,180,36,12,muted,Bold,true);
        using(var p=new Pen(ShrutiStyle.Line)){
            g.DrawLine(p,38,74,902,74);g.DrawLine(p,38,476,902,476);
        }
        if(tutor.Worked!=null)WorkedExample(g,tutor.Worked);
        else if(tutor.Polynomial!=null)Equation(g,tutor.Polynomial);
        else Topic(g);
        Write(g,"S H R U T I    /    G U I D E",37,488,340,25,12,muted,Bold);
        string reply=tutor.Reply??"Say “Solve two x plus three equals eleven” to see each step and the graph.";
        if(tutor.Waiting&&reply.StartsWith(tutor.Problem))reply="Say “Option two” to answer, “Give me a hint” for a clue or “Show steps” for the solution.";
        Write(g,reply,36,515,868,75,18,white);
    }
    void WorkedExample(Graphics g,WordProblem problem){
        Write(g,problem.Topic,35,86,860,61,37,white,Serif);
        Write(g,problem.Original,36,146,864,79,21,muted);
        string[] labels={"Set up","Calculate","Answer"};
        string[] lines={problem.Rule,problem.Substitution,problem.Answer};
        for(int i=0;i<3;i++){
            int y=231+i*78;
            using(var line=new Pen(ShrutiStyle.Line))g.DrawLine(line,38,y,902,y);
            Write(g,"0"+(i+1)+"     "+labels[i],36,y,195,73,16,muted,Bold);
            Write(g,lines[i],231,y,672,73,29,white,MathFace);
        }
    }
    void Step(Graphics g,int i,string heading,string formula){
        int y=171+96*i;
        Write(g,"0"+(i+1)+"     "+heading,36,y,395,26,14,muted,Bold);
        Write(g,formula,35,y+26,398,53,28,white,MathFace);
    }
    void Equation(Graphics g,int[] p){
        long a=p[2],b=p[1],c=p[0],d=b*b-4*a*c;
        string label=tutor.Problem.Replace("^2","²").Replace("+"," + ").Replace("-"," − ").Trim();
        Write(g,label,34,87,408,71,38,white,MathFace);
        Step(g,0,"Collect like terms",Poly(a,b,c)+" = 0");
        if(a==0){
            Step(g,1,b==0?"Cancel matching terms":"Isolate the variable",Poly(0,b,0)+" = "+N(-c));
            Step(g,2,b==0?"Conclusion":"Divide by "+N(b),b==0?(c==0?"All real numbers":"No solution"):"x = "+Ratio(-c,b));
        }else{
            bool completing=tutor.Request.Contains("method");
            Step(g,1,completing?"Complete the square":"Find the discriminant",
                completing?"("+Poly(0,2*a,b)+")² = "+N(d):"Δ = "+N(b*b)+" − ("+N(4*a*c)+") = "+N(d));
            long r=(long)Math.Sqrt(Math.Abs(d));
            string answer=d>=0&&r*r==d?Ratio(-b+r,2*a)+(d==0?"":"   or   "+Ratio(-b-r,2*a)):
                "("+N(-b)+" ± "+(d<0?"i":"")+"√"+Math.Abs(d)+") / ("+N(2*a)+")";
            Step(g,2,d<0?"Complex roots":d==0?"Repeated root":"Both roots","x = "+answer);
        }
        Plot(g,a,b,c);
    }
    static void Dot(Graphics g,float x,float y){
        g.FillEllipse(Brushes.Black,x-7,y-7,14,14);
        g.FillEllipse(Brushes.White,x-4.5f,y-4.5f,9,9);
    }
    void Plot(Graphics g,double a,double b,double c){
        var box=new RectangleF(466,150,414,246);
        double d=b*b-4*a*c;
        double mid=a!=0?-b/(2*a):b!=0?-c/b:0;
        double radius=a!=0?Math.Max(0.000001,Math.Sqrt(Math.Max(1,Math.Abs(d)))/(2*Math.Abs(a))*1.65):Math.Max(3,Math.Abs(mid)*0.7);
        // Evaluate around the vertex to avoid cancellation for nearly repeated roots.
        Func<double,double> value=dx=>a!=0?a*dx*dx-d/(4*a):b!=0?b*dx:c;
        double lo=Math.Min(0,Math.Min(value(-radius),Math.Min(value(0),value(radius))));
        double hi=Math.Max(0,Math.Max(value(-radius),Math.Max(value(0),value(radius))));
        double pad=hi==lo?1:(hi-lo)*0.15;hi+=pad;lo-=pad;
        Func<double,float> X=dx=>box.Left+(float)((dx/radius+1)*box.Width/2);
        Func<double,float> Y=y=>box.Bottom-(float)((y-lo)/(hi-lo)*box.Height);
        using(var bg=new SolidBrush(ShrutiStyle.Gray(29)))g.FillRectangle(bg,446,101,456,349);
        Write(g,"y = "+Poly((long)a,(long)b,(long)c),460,105,425,40,21,white,MathFace,true);
        using(var grid=new Pen(ShrutiStyle.Gray(48)))
        using(var axis=new Pen(ShrutiStyle.Gray(130),1.3f))
        using(var curve=new Pen(white,2.7f)){
            for(int i=0;i<=8;i++){
                float x=box.Left+box.Width*i/8;g.DrawLine(grid,x,box.Top,x,box.Bottom);
                if(i%2==0){float y=box.Top+box.Height*i/8;g.DrawLine(grid,box.Left,y,box.Right,y);}
            }
            g.DrawLine(axis,box.Left,Y(0),box.Right,Y(0));
            if(Math.Abs(mid)<=radius)g.DrawLine(axis,X(-mid),box.Top,X(-mid),box.Bottom);
            var points=Enumerable.Range(0,201).Select(i=>radius*(i/100.0-1)).Select(dx=>new PointF(X(dx),Y(value(dx)))).ToArray();
            g.DrawLines(curve,points);
            if(a!=0&&d>=0||a==0&&b!=0){
                double offset=a==0?0:Math.Sqrt(d)/(2*Math.Abs(a));
                foreach(double dx in offset==0?new[]{0d}:new[]{-offset,offset}){
                    Dot(g,X(dx),Y(0));
                    double root=mid+dx;
                    Write(g,(Math.Abs(root-Math.Round(root,7))<1e-12?"x = ":"x ≈ ")+N(root),X(dx)-72,402,144,38,16,white,Bold,true);
                }
            }else Write(g,c==0?"All x satisfy the equation":"No real intercept",454,402,440,38,16,muted,UI,true);
        }
    }
    void Topic(Graphics g){
        string key=(tutor.Topic??"").ToLowerInvariant();
        string title=key==""?"Maths tutor":CultureInfo.CurrentCulture.TextInfo.ToTitleCase(key);
        Write(g,title,35,88,868,70,39,white,Serif);
        if(tutor.IsPractice){
            var parts=Regex.Split(tutor.Problem.Substring(key.Length+2),@" Option [1-4], ");
            Write(g,parts[0],36,162,862,94,24,white);
            for(int i=0;i<4&&i+1<parts.Length;i++){
                int x=38+443*(i%2),y=275+87*(i/2);
                using(var bg=new SolidBrush(ShrutiStyle.Gray(32)))g.FillRectangle(bg,x,y,418,73);
                Write(g,"0"+(i+1),x+15,y,38,73,15,muted,Bold);
                Write(g,parts[i+1].TrimEnd('.'),x+56,y,350,73,20,white);
            }
            return;
        }
        if(key=="trigonometry"||key=="circles"||key=="ellipse"||key=="parabola"||key=="coordinate geometry"){
            Geometry(g,key);return;
        }
        string formula=Formula(key);
        Write(g,formula,40,160,860,133,46,white,MathFace,true);
        string guide=key==""?"Solve an equation   /   Draw a circle   /   Teach me probability":"Say “Next question” to try a practice problem.";
        Write(g,guide,50,316,840,90,21,muted,UI,true);
    }
    static string Formula(string key){
        switch(key){
            case "quadratics":case "quadratic equations":return "x = (−b ± √(b² − 4ac)) / (2a)";
            case "probability":return "P(A) = favourable outcomes / total outcomes";
            case "conditional probability":return "P(A | B) = P(A ∩ B) / P(B)";
            case "calculus":case "differentiation":return "d/dx (xⁿ) = n xⁿ⁻¹";
            case "integration":return "∫ f(x) dx = F(x) + C     where F′ = f";
            case "limits":return "sin(x) / x → 1     as x → 0";
            case "matrices":return "det A = ad − bc     (2 × 2)";
            case "logarithms":return "log₂ 8 = 3      ⇔      2³ = 8";
            case "sets":case "inclusion and exclusion":return "|A ∪ B| = |A| + |B| − |A ∩ B|";
            case "permutation":case "permutations":return "P(n, r) = n! / (n − r)!";
            case "counting":return "m choices × n choices = mn pairs";
            case "combinations":return "C(n, r) = n! / (r! (n − r)!)";
            case "complex numbers":return "|a + bi| = √(a² + b²)";
            case "statistics":return "Var(aX + b) = a² Var(X)";
            case "functions":return "(f ∘ g)(x) = f(g(x))";
            case "relations":return "Number of relations = 2^(m × n)";
            case "inequalities":return "|x| < k    ⇔    −k < x < k    (k > 0)";
            case "vectors":return "u · v = |u| |v| cos θ";
            case "binomial theorem":return "(1 + x)³ = 1 + 3x + 3x² + x³";
            case "sequences":return "aₙ = a₁ + (n − 1)d";
            case "series":return "S = a / (1 − r)     for |r| < 1";
            default:return "2x + 3 = 11     →     x = 4";
        }
    }
    void Geometry(Graphics g,string key){
        using(var line=new Pen(white,2.5f))
        using(var guide=new Pen(muted,1.5f){DashStyle=DashStyle.Dash}){
            if(key=="trigonometry"||key=="coordinate geometry"){
                g.DrawPolygon(line,new[]{new Point(506,389),new Point(786,389),new Point(786,179)});
                g.DrawLines(line,new[]{new Point(768,389),new Point(768,371),new Point(786,371)});
                g.DrawArc(line,452,335,108,108,-36.87f,36.87f);
                Write(g,"θ",571,342,50,50,22,white,MathFace);
                Write(g,"5",623,230,48,42,22,white,MathFace);
                Write(g,"3",800,262,48,42,22,white,MathFace);
                Write(g,"4",640,395,48,42,22,white,MathFace);
                if(key=="trigonometry"){
                    Step(g,0,"Opposite over hypotenuse","sin θ = 3 / 5");
                    Step(g,1,"Adjacent over hypotenuse","cos θ = 4 / 5");
                    Step(g,2,"Opposite over adjacent","tan θ = 3 / 4");
                }else{
                    Step(g,0,"Horizontal and vertical change","Δx = 4     Δy = 3");
                    Step(g,1,"Slope","m = 3 / 4");
                    Step(g,2,"Distance","√(4² + 3²) = 5");
                }
            }else if(key=="parabola"){
                g.DrawLine(guide,492,307,884,307);g.DrawLine(guide,515,163,515,450);
                g.DrawLines(line,Enumerable.Range(-138,277).Select(y=>new PointF(580+y*y/260f,307+y)).ToArray());
                Dot(g,580,307);Dot(g,645,307);
                Write(g,"V",556,309,40,40,18,white);Write(g,"F",650,309,40,40,18,white);
                Step(g,0,"Standard form","y² = 4ax");Step(g,1,"Focus","F = (a, 0)");Step(g,2,"Directrix","x = −a");
            }else{
                bool circle=key=="circles";
                int w=circle?130:190,h=circle?130:114;
                g.DrawEllipse(line,670-w,306-h,w*2,h*2);
                g.DrawLine(guide,670-w,306,670+w,306);
                g.DrawLine(guide,670,306-h,670,306+h);
                Dot(g,670,306);
                if(circle){
                    g.DrawLine(line,670,306,748,202);Dot(g,748,202);
                    Write(g,"r",720,243,35,36,22,white,MathFace);
                    Step(g,0,"Centre at the origin","x² + y² = r²");Step(g,1,"Circumference","C = 2πr");Step(g,2,"Area","A = πr²");
                }else{
                    Dot(g,518,306);Dot(g,822,306);
                    Write(g,"a",746,265,40,40,21,white,MathFace);Write(g,"b",645,221,40,40,21,white,MathFace);
                    Step(g,0,"Standard form","x²/a² + y²/b² = 1");Step(g,1,"Focal distance","c = √(a² − b²)");Step(g,2,"Eccentricity","e = c / a");
                }
            }
        }
    }
}
