using System.Drawing.Drawing2D;
namespace PDP;
sealed class Splash : Form {
    readonly System.Windows.Forms.Timer timer=new(){Interval=20};
    readonly Stopwatch elapsed=new();
    float progress=.64f;
    public Splash(){
        Theme.Base(this,"ZonHack PDP Analyser  •  Starting",524,244);
        FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.CenterScreen;ShowInTaskbar=false;
        DoubleBuffered=true;BackColor=Theme.Ink;KeyPreview=true;
        timer.Tick+=(_,_)=>{
            progress=Math.Min(1,elapsed.ElapsedMilliseconds/1100f);
            Invalidate();
            if(progress>=1)Close();
        };
        Shown+=(_,_)=>{if(!Program.Test){progress=0;elapsed.Start();timer.Start();}};
        FormClosed+=(_,_)=>timer.Stop();
        Disposed+=(_,_)=>timer.Dispose();
        KeyDown+=(_,_)=>Close(); MouseDown+=(_,_)=>Close();
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        g.ScaleTransform(ClientSize.Width/524f,ClientSize.Height/244f);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var bg=new LinearGradientBrush(new Rectangle(0,0,524,244),Color.FromArgb(13,38,55),Color.FromArgb(0,82,79),8f);
        g.FillRectangle(bg,0,0,524,244);
        using var grid=new Pen(Color.FromArgb(23,173,236,216),1);
        for(int x=308;x<524;x+=36)g.DrawLine(grid,x,0,x,244);
        for(int y=14;y<244;y+=36)g.DrawLine(grid,308,y,524,y);
        var accent=Color.FromArgb(89,228,191);
        using var mint=new SolidBrush(accent);
        PointF[] line=[new(308,158),new(344,122),new(380,133),new(416,78),new(452,95),new(488,50),new(528,25)];
        using var fill=new LinearGradientBrush(new Point(0,25),new Point(0,204),Color.FromArgb(70,accent),Color.Transparent);
        g.FillPolygon(fill,[..line,new(528,204),new(308,204)]);
        using var stroke=new Pen(accent,2.5f){LineJoin=LineJoin.Round};
        g.DrawLines(stroke,line);
        foreach(var p in line.Skip(1).Take(5)){g.FillEllipse(Brushes.White,p.X-4,p.Y-4,8,8);}
        g.DrawIcon(Icon,new Rectangle(30,32,43,43));
        void Label(string s,float size,float x,float y,Color color,bool bold=false){
            using var font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
            using var ink=new SolidBrush(color);g.DrawString(s,font,ink,x,y);
        }
        Label("ZONHACK",13,82,44,accent,true);
        Label("ZonHack PDP Analyser",25,26,92,Color.White,true);
        Label("Project workspace",16,29,137,Color.FromArgb(207,233,232));
        Label("Loading preferences…",13,30,192,Color.White);
        Label("v"+Updates.VersionText,13,464,192,Color.White,true);
        g.FillRectangle(mint,0,239,524*progress,5);
    }
}
