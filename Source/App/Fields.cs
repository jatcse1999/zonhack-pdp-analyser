using System.Drawing.Drawing2D;
using static PDP.Theme;
using static PDP.Art;
namespace PDP;

// The outer control owns the outline and padding. Text editing, tab order,
// clipboard, IME, dropdown navigation and password handling remain native.
sealed class EntryFrame:Panel {
    readonly Control input;
    readonly Panel viewport;
    readonly string glyph;
    readonly ToolTip tip=new(){InitialDelay=350,AutoPopDelay=18000};
    bool over,invalid;
    public bool Invalid {get=>invalid;set{invalid=value;Invalidate();}}
    float S=>DeviceDpi/96f;
    int D(float v)=>(int)Math.Round(v*S);
    Color Paper=>BackColor.GetBrightness()<.4f?Color.FromArgb(19,39,58):Color.White;
    public EntryFrame(Control parent,Control child,string icon,int x,int y,int w,int h){
       DoubleBuffered=true;ResizeRedraw=true;Margin=Padding.Empty;BackColor=parent.BackColor;
       Bounds=new(x,y,w,h);input=child;glyph=icon;
       child.BackColor=Paper;child.ForeColor=Ink;
       if(child is TextBox t){
           t.BorderStyle=BorderStyle.None;
           t.TextChanged+=(_,_)=>{Invalid=false;Hint();};
           Cursor=Cursors.IBeam;
       }else Cursor=Cursors.Hand;
       child.GotFocus+=(_,_)=>Invalidate();child.LostFocus+=(_,_)=>Invalidate();
       child.MouseEnter+=(_,_)=>Hover(true);child.MouseLeave+=(_,_)=>Hover(false);
       MouseEnter+=(_,_)=>Hover(true);MouseLeave+=(_,_)=>Hover(false);
       if(child is TextBox)Controls.Add(child);
       else {
           viewport=new Panel{BackColor=Paper,Margin=Padding.Empty,TabStop=false};
           viewport.Controls.Add(child);Controls.Add(viewport);
       }
       parent.Controls.Add(this);
       MouseDown+=(_,e)=>{
          if(!child.Enabled)return;
          child.Focus();
          if(child is ComboBox cb)cb.DroppedDown=true;
          if(child is DateTimePicker dt&&e.X>Width-D(27))dt.Value=DateTime.Today.Add(dt.Value.TimeOfDay).AddMinutes(e.Y<Height/2?1:-1);
       };
       Disposed+=(_,_)=>tip.Dispose();
       Hint();PerformLayout();
    }
    void Hover(bool b){if(over!=b){over=b;Invalidate();}}
    void Hint(){
       if(input is not TextBox t||t.Multiline||t.UseSystemPasswordChar||glyph=="key")return;
       string text=TextRenderer.MeasureText(t.Text,t.Font).Width>t.Width?t.Text:"";
       tip.SetToolTip(t,text);tip.SetToolTip(this,text);
    }
    protected override void OnLayout(LayoutEventArgs e){
       base.OnLayout(e);if(input==null||Width<30)return;
       int left=D(glyph==""?12:36);
       if(input is TextBox t){
          int h=t.Multiline?Height-2*D(10):t.PreferredHeight;
          if(t.Multiline)h=Math.Max(t.Font.Height,h/t.Font.Height*t.Font.Height);
          t.SetBounds(left,Math.Max(1,(Height-h)/2),Math.Max(20,Width-left-D(10)),Math.Max(10,h));
          Hint();
       }else{
          // Mask Windows' native chrome without hiding the first letters.
          if(viewport==null)return;
          int inset=2;
          int nativeH=input is ComboBox cb?cb.PreferredHeight:((DateTimePicker)input).PreferredHeight;
          int cut=2,room=Math.Max(8,Width-left-D(31));
          viewport.SetBounds(left,(Height-nativeH)/2+cut,room,nativeH-2*cut);
          input.SetBounds(-inset,-cut,room+inset+D(27),nativeH);
       }
    }
    protected override void OnPaint(PaintEventArgs e){
       base.OnPaint(e);if(input==null)return;
       var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(S,S);
       float w=Width/S,h=Height/S;
       Color border=invalid?Rust:ContainsFocus?Teal:over?Color.FromArgb(120,166,179):Color.FromArgb(192,207,218);
       if(ContainsFocus||invalid)Box(g,0,0,w,h,9,Color.FromArgb(38,border));
       Box(g,1,1,w-2,h-2,8,Paper,border);
       if(glyph!="")Mark(g,glyph,12,(h-16)/2,16,ContainsFocus?Teal:Slate);
       if(input is ComboBox)Mark(g,"down",w-25,(h-17)/2,17,Slate);
       if(input is DateTimePicker){
          Mark(g,"up",w-23,h/2-13,14,Slate);Mark(g,"down",w-23,h/2-1,14,Slate);
       }
    }
}
sealed class ToggleField:CheckBox {
    public ToggleField(){SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);UseMnemonic=false;Cursor=Cursors.Hand;Font=F(9.6f);ForeColor=Ink;}
    protected override void OnPaint(PaintEventArgs e){
       var g=e.Graphics;float s=DeviceDpi/96f;var st=g.Save();
       g.Clear(Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(s,s);
       float y=(Height/s-20)/2;
       Box(g,1,y,36,20,10,Checked?Teal:Color.FromArgb(173,189,202));
       g.FillEllipse(Brushes.White,Checked?20:4,y+3,14,14);g.Restore(st);
       int start=(int)(46*s);
       TextRenderer.DrawText(g,Text,Font,new Rectangle(start,0,Width-start,Height),Enabled?ForeColor:Slate,TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
       if(ShowFocusCues&&Focused)ControlPaint.DrawFocusRectangle(g,ClientRectangle);
    }
}
static class FieldsUI {
 public static Label Caption(Control p,string name,int x,int y,int width)=>L(p,name,x,y,width,22,9.5f,true,Ink);
 public static TextBox Input(Control p,string label,string value,string placeholder,int x,int y,int w,string icon="",int height=40,bool lines=false){
    var t=new TextBox{Text=value,PlaceholderText=placeholder,Font=lines?new Font("Consolas",10.75f):F(10.5f),Multiline=lines,AccessibleName=label,ShortcutsEnabled=true};
    if(lines)t.ScrollBars=ScrollBars.Vertical;
    new EntryFrame(p,t,icon,x,y,w,height);
    return t;
 }
 public static ComboBox Choice(Control p,string label,int x,int y,int w,string icon="",int h=40){
    var c=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Font=F(10.3f),FlatStyle=FlatStyle.Flat,AccessibleName=label,MaxDropDownItems=12};
    new EntryFrame(p,c,icon,x,y,w,h);c.DropDownWidth=Math.Max(w,220);
    return c;
 }
 public static ToggleField Switch(Control p,string label,bool val,int x,int y,int w,int h=32){
    var box=new ToggleField{Bounds=new(x,y,w,h),Text=label,Checked=val,AccessibleName=label};p.Controls.Add(box);return box;
 }
 public static Panel Section(Control p,string title,string icon,int x,int y,int w,int h){
    var box=Card(p,x,y,w,h);
    box.Paint+=(_,e)=>{
       var g=e.Graphics;float s=box.DeviceDpi/96f;
       g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(s,s);
       g.Clear(p.BackColor);Box(g,0,0,box.Width/s,box.Height/s,12,Color.White,Border);
       Box(g,18,13,32,32,9,Color.FromArgb(226,245,241));Mark(g,icon,25,20,18,Teal);
    };
    L(box,title,59,9,w-220,39,14,true);
    return box;
 }
 public static Panel Tint(Control p,int x,int y,int w,int h,bool on=true){
    var box=Card(p,x,y,w,h);box.BackColor=on?Color.FromArgb(232,247,243):Color.FromArgb(240,245,249);
    box.Paint+=(_,e)=>{var g=e.Graphics;float s=box.DeviceDpi/96f;g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(s,s);
        g.Clear(p.BackColor);Box(g,0,0,box.Width/s,box.Height/s,8,box.BackColor);};
    return box;
 }
 public static (TextBox sheet,TextBox key,Label email) Google(Panel card,string title,string url,string path){
    Caption(card,title,20,55,665);
    var sheet=Input(card,title,url,"Paste a Google Sheets link or spreadsheet ID",18,79,696,"link");
    sheet.Font=F(10);
    Caption(card,"Service account JSON file",20,128,650);
    var key=Input(card,"Service account JSON file",path,"Use the default service account on this PC",18,152,557,"folder");
    B(card,"Browse",585,152,129,40,(_,_)=>{
        using var open=new OpenFileDialog{Filter="Google service account (*.json)|*.json"};
        if(open.ShowDialog(card)==DialogResult.OK)key.Text=open.FileName;
    });
    var bar=Tint(card,18,203,557,38);
    var email=L(bar,"",10,2,536,34,9.5f,true,Teal);LongHint(email);
    B(card,"Copy email",585,203,129,38,(_,_)=>{if(email.Text.Contains('@'))Clipboard.SetText(email.Text);});
    return (sheet,key,email);
 }
 public static void ErrorAt(TextBox t,string message){
    if(t.Parent is EntryFrame frame)frame.Invalid=true;
    t.Focus();throw new Exception(message);
 }
 public static void LongHint(Label text){
    var tip=new ToolTip{AutoPopDelay=18000,InitialDelay=350};
    text.TextChanged+=(_,_)=>tip.SetToolTip(text,text.Text);
    text.Disposed+=(_,_)=>tip.Dispose();
 }
}
