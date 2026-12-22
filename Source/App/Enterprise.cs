using System.Drawing.Drawing2D;
using static PDP.Theme;
namespace PDP;

static class Art {
    public static readonly Color Navy=Color.FromArgb(17,35,55),Border=Color.FromArgb(216,226,234),Mint=Color.FromArgb(72,219,192);
    public static GraphicsPath Round(float x,float y,float w,float h,float r){
        var p=new GraphicsPath();float d=Math.Max(.5f,Math.Min(2*r,Math.Min(w,h)));
        p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();return p;
    }
    public static void Box(Graphics g,float x,float y,float w,float h,float radius,Color bg,Color edge=default){
        if(w<2||h<2)return;
        using var path=Round(x+.5f,y+.5f,w-1,h-1,radius);
        using var brush=new SolidBrush(bg);g.FillPath(brush,path);
        if(edge!=default){using var pen=new Pen(edge);g.DrawPath(pen,path);}
    }
    public static void Mark(Graphics g,string name,float x,float y,float size,Color ink){
        var saved=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(size/24,size/24);
        using var p=new Pen(ink,1.85f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
        using var b=new SolidBrush(ink);
        void Line(params float[] points)=>g.DrawLines(p,Enumerable.Range(0,points.Length/2).Select(i=>new PointF(points[i*2],points[i*2+1])).ToArray());
        void Rect(float x,float y,float w,float h,float r=2){using var a=Round(x,y,w,h,r);g.DrawPath(p,a);}
        void Dot(float x,float y,float r)=>g.FillEllipse(b,x-r,y-r,2*r,2*r);
        switch(name){
          case "folder":Line(2,8,2,5,9,5,11,8,22,8,22,19,2,19,2,8,11,8);break;
          case "globe":g.DrawEllipse(p,2,2,20,20);g.DrawEllipse(p,8,2,8,20);Line(2,12,22,12);break;
          case "sheet":Rect(3,3,18,18);Line(3,9,21,9);Line(3,15,21,15);Line(10,9,10,21);break;
          case "settings":Line(3,7,6,7);Line(12,7,21,7);g.DrawEllipse(p,6,4,6,6);Line(3,17,12,17);Line(18,17,21,17);g.DrawEllipse(p,12,14,6,6);break;
          case "columns":Rect(3,3,18,18);Line(9,3,9,21);Line(15,3,15,21);break;
          case "paste":Rect(4,5,16,17);Rect(8,2,8,5);Line(8,12,16,12);Line(8,16,13,16);break;
          case "import":case "export":Line(3,15,3,20,21,20,21,15);Line(12,3,12,15);if(name=="import")Line(7,8,12,3,17,8);else Line(7,10,12,15,17,10);break;
          case "play":g.FillPolygon(b,new PointF[]{new(6,3),new(21,12),new(6,21)});break;
          case "stop":g.FillRectangle(b,5,5,14,14);break;
          case "checked":Rect(4,4,16,18);Line(8,13,11,16,16,10);Line(9,2,15,2);break;
          case "win":g.DrawEllipse(p,2,2,20,20);Line(7,12,10.5f,15.5f,17,9);break;
          case "lost":g.DrawEllipse(p,2,2,20,20);Line(8,8,16,16);Line(8,16,16,8);break;
          case "absent":Line(3,7,12,2,21,7,21,17,12,22,3,17,3,7,12,12,21,7);Line(12,12,12,22);Line(7,5,16,10);break;
          case "check":Line(12,2,22,20,2,20,12,2);Line(12,9,12,13);Dot(12,16.5f,1.1f);break;
          case "search":g.DrawEllipse(p,3,3,13.5f,13.5f);Line(15,15,21,21);break;
          case "list":for(int i=6;i<=18;i+=6){Dot(4,i,1.5f);Line(9,i,21,i);}break;
          case "retry":g.DrawArc(p,3,3,18,18,210,280);Line(2,3,3,9,9,8);break;
          case "info":g.DrawEllipse(p,2,2,20,20);Line(12,11,12,16);Dot(12,7.5f,1.1f);break;
          case "plus":Line(12,5,12,19);Line(5,12,19,12);break;
          case "save":Line(4,12,9,17,20,6);break;
          case "remove":Line(6,6,18,18);Line(18,6,6,18);break;
          case "clock":g.DrawEllipse(p,2,2,20,20);Line(12,6,12,12,16,14);break;
          case "image":Rect(3,3,18,18);Dot(8,8,2);Line(3,17,9,12,13,16,17,11,21,15);break;
          case "edit":Line(4,20,5,15,16,4,20,8,9,19,4,20);Line(13,7,17,11);break;
          case "copy":Rect(8,8,13,13);Line(5,16,3,16,3,3,16,3,16,5);break;
          case "down":Line(6,9,12,15,18,9);break;
          case "up":Line(6,15,12,9,18,15);break;
          case "pin":g.DrawEllipse(p,5,2,14,14);Line(6,13,12,22,18,13);g.DrawEllipse(p,10,7,4,4);break;
          case "user":g.DrawEllipse(p,8,3,8,8);g.DrawArc(p,4,14,16,13,180,180);break;
          case "brief":Rect(2,7,20,14,3);Rect(8,3,8,4);Line(3,12,21,12);Line(12,11,12,14);break;
          case "key":g.DrawEllipse(p,2,3,11,11);Line(11,13,20,22,22,20);Line(17,19,20,16);break;
          case "mail":Rect(2,5,20,14);Line(3,6,12,13,21,6);break;
          case "link":g.DrawArc(p,2,10,12,12,25,258);g.DrawArc(p,10,2,12,12,205,258);Line(8,16,16,8);break;
          case "pc":Rect(2,3,20,14);Line(12,17,12,21);Line(7,21,17,21);break;
          case "dot":Dot(12,12,6);break;
        }
        g.Restore(saved);
    }
    public static void Empty(Graphics g,float w,float h,bool search){
        if(h<76)return;
        float x=w/2-52,y=(h-74)/2;
        using var soft=new SolidBrush(Color.FromArgb(232,247,245));
        g.FillEllipse(soft,x-1,y,106,74);
        Box(g,x+22,y+7,60,58,6,Color.White,Color.FromArgb(165,197,207));
        Box(g,x+30,y+16,27,4,2,Color.FromArgb(114,154,174));
        Box(g,x+30,y+26,42,3,1.5f,Border);
        for(int i=0;i<3;i++)Box(g,x+31+i*10,y+46-i*6,6,10+i*6,2,Color.FromArgb(23,168,148));
        Box(g,x+59,y+35,34,34,16,Teal);Mark(g,search?"search":"checked",x+66,y+42,20,Color.White);
    }
}
sealed class Pane:Panel {
    public Action<Graphics,float,float> Sketch;
    public float Factor=1;
    public Pane(){DoubleBuffered=true;ResizeRedraw=true;Margin=Padding.Empty;}
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(Factor,Factor);
        Sketch?.Invoke(g,Width/Factor,Height/Factor);
    }
}
sealed class ActionButton:Button{
    internal bool Active;
    readonly string glyph,style;bool over,down;
    public float Factor;
    public ActionButton(string text,string icon,string kind,EventHandler act){
        glyph=icon;style=kind;Text=text;Font=F(9.5f,true);Cursor=Cursors.Hand;
        FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
        DoubleBuffered=true;ResizeRedraw=true;UseMnemonic=false;Click+=act;
    }
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);over=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);over=down=false;Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);down=true;Invalidate();}
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);down=false;Invalidate();}
    protected override void OnPaint(PaintEventArgs e){
        float Factor=this.Factor>0?this.Factor:DeviceDpi/96f;
        bool on=Enabled,hot=on&&(over||Focused),solid=Active||style is "primary" or "stop",dark=style=="nav"||!solid&&Parent.BackColor.GetBrightness()<.4f,text=style=="text";
        var bg=dark?Color.FromArgb(32,53,75):style=="stop"?Rust:solid?Teal:Color.White;
        var fg=solid||dark?Color.White:text?Teal:Ink;
        if(style=="soft"&&!solid&&!dark){bg=Color.FromArgb(232,247,244);fg=Teal;}
        var edge=dark?Color.FromArgb(59,78,99):text||solid?bg:style=="soft"?Color.FromArgb(168,219,210):Color.FromArgb(195,211,221);
        if(!on){fg=dark?Color.FromArgb(154,174,194):Color.FromArgb(122,143,159);if(!dark){bg=Color.FromArgb(242,246,249);edge=Art.Border;}}
        if(hot){bg=dark?Color.FromArgb(48,76,101):solid?ControlPaint.Dark(bg,.075f):Color.FromArgb(234,248,246);edge=dark?Art.Mint:Teal;}
        if(down)bg=ControlPaint.Dark(bg,.1f);
        var g=e.Graphics;g.Clear(Parent.BackColor);
        var s=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(Factor,Factor);
        Art.Box(g,0,0,Width/Factor,Height/Factor,7,bg,edge);
        if(Focused&&ShowFocusCues)Art.Box(g,3,3,Width/Factor-6,Height/Factor-6,5,Color.Transparent,solid?Art.Mint:Teal);
        var flags=TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
        int tw=TextRenderer.MeasureText(Text,Font,Size.Empty,flags).Width;
        int delta=glyph!=""&&Width>=tw+30*Factor?(int)(23*Factor):0;
        int left=(Width-tw-delta)/2;
        if(delta>0)Art.Mark(g,glyph,left/Factor,(Height/Factor-16)/2,16,fg);
        g.Restore(s);
        TextRenderer.DrawText(g,Text,Font,new Rectangle(delta,0,Width-delta,Height),fg,flags|TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
    }
}
sealed class SmoothGrid:DataGridView { public SmoothGrid(){DoubleBuffered=true;} }
