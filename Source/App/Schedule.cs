using static PDP.Theme;
using static PDP.FieldsUI;
using static PDP.Art;
namespace PDP;
static class Plan {
 public static string Duration(int n)=>n%60==0?n/60+"h":n+"m";
 public static string Clock(int n)=>$"{n/60:00}:{n%60:00}";
 public static int Minutes(string s){
    if(!TimeOnly.TryParseExact(s.Trim(),new[]{"HH:mm","H:mm"},CultureInfo.InvariantCulture,DateTimeStyles.None,out var t))
       throw new Exception("Use 24-hour times such as 09:00.");
    return t.Hour*60+t.Minute;
 }
 public static int[] List(string s)=>s.Split(new[]{',',';','\r','\n'},StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Select(Minutes).Distinct().OrderBy(i=>i).ToArray();
 public static string Generate(int from,int until,int step){
    if(from<0||until>=1440||step<1||until<from)throw new Exception("End time must be on or after start time on the same day.");
    return string.Join(", ",Enumerable.Range(0,(until-from)/step+1).Select(i=>Clock(from+i*step)));
 }
}
sealed class ScheduleEditor {
 public readonly Panel Root;
 readonly SortedSet<int> list=new();
 readonly ActionButton[] days=new ActionButton[7];
 readonly ComboBox zone,every;
 readonly int[] steps=[15,30,45,60,90,120,180,240,360,480,720];
 readonly DateTimePicker from,until,at;
 readonly Label summary;
 readonly ActionButton fixedMode,repeat;
 readonly ToggleField toggle;
 readonly Label[] dates=new Label[3];
 readonly Panel exact,range;
 readonly FlowLayoutPanel chips;
 readonly ToolTip tips=new();
 public bool Enabled=>toggle.Checked;
 bool Repeating=>repeat.Active;
 public static ActionButton Act(Control p,string label,string icon,int x,int y,int w,int h,Action click,string style=""){
    var b=new ActionButton(label,icon,style,(_,_)=>click()){Bounds=new(x,y,w,h)};
    p.Controls.Add(b);return b;
 }
 static DateTimePicker Time(Control p,int min,int x,int y,int w){
    var t=new DateTimePicker{Format=DateTimePickerFormat.Custom,CustomFormat="HH:mm",ShowUpDown=true,Font=F(10.8f,true),Value=DateTime.Today.AddMinutes(min)};
    new EntryFrame(p,t,"clock",x,y,w,38);return t;
 }
 static int Get(DateTimePicker t)=>t.Value.Hour*60+t.Value.Minute;
 public ScheduleEditor(Control parent,Project p){
    var r=Root=Section(parent,"Run schedule","clock",470,16,534,566);
    toggle=Switch(r,"Auto off",p.Enabled,396,12,119,34);toggle.Font=F(10,true);
    fixedMode=Act(r,"Specific times","clock",18,61,244,37,()=>Mode(false));
    repeat=Act(r,"Repeat every","retry",272,61,243,37,()=>Mode(true));
    exact=Card(r,18,110,498,99);range=Card(r,18,110,498,99);
    foreach(int n in Plan.List(p.Times))list.Add(n);
    at=Time(exact,540,0,0,121);at.AccessibleName="New start time";
    Act(exact,"Add time","plus",130,0,115,38,()=>AddTime(),"soft");
    Act(exact,"Paste times","paste",254,0,130,38,()=>{
       try{
          var values=Plan.List(Clipboard.GetText());
          if(values.Length==0)throw new Exception("Copy a list such as 08:00, 12:30, 18:00 first.");
          list.UnionWith(values);Rebuild();
       }catch(Exception ex){DisplayError(Err(ex));}
    });
    Act(exact,"Clear all","",393,0,104,38,()=>{list.Clear();Rebuild();});
    chips=new FlowLayoutPanel{Bounds=new(0,46,498,53),AutoScroll=true,WrapContents=false,BackColor=Color.White,Padding=Padding.Empty};exact.Controls.Add(chips);
    L(range,"Every",0,0,169,24,9.5f,true);L(range,"From",191,0,132,24,9.5f,true);L(range,"Until",346,0,136,24,9.5f,true);
    every=Choice(range,"Repeat interval",0,25,173,"retry",38);
    every.Items.AddRange(steps.Select(s=>s%60!=0?s+" minutes":s==60?"1 hour":s/60+" hours").ToArray());
    every.SelectedIndex=Array.IndexOf(steps,p.Interval) is int index&&index>=0?index:5;
    from=Time(range,p.StartMinute,190,25,137);until=Time(range,p.EndMinute,346,25,150);
    L(range,"Includes the end time when it falls on the interval.",0,65,491,29,9.5f,false,Slate);
    from.ValueChanged+=(_,_)=>Refresh();until.ValueChanged+=(_,_)=>Refresh();every.SelectedIndexChanged+=(_,_)=>Refresh();
    L(r,"Repeat on",18,211,151,32,10,true);
    Act(r,"Every day","",292,211,108,31,()=>SetDays(127));Act(r,"Mon – Fri","",408,211,107,31,()=>SetDays(62));
    for(int n=0;n<7;n++){
       int k=n;
       var b=days[n]=Act(r,new[]{"Sun","Mon","Tue","Wed","Thu","Fri","Sat"}[n],"",18+72*n,251,64,34,()=>{days[k].Active=!days[k].Active;Refresh();});
       b.Active=(p.Days&(1<<n))!=0;
    }
    Caption(r,"Time zone",19,306,95);
    zone=Choice(r,"Time zone",126,297,389,"globe");
    zone.Items.AddRange(TimeZoneInfo.GetSystemTimeZones().Select(z=>z.Id).ToArray());zone.SelectedItem=p.Zone;
    var box=Tint(r,18,350,497,80);
    summary=L(box,"",11,4,472,29,9.7f,true,Teal);
    for(int i=0;i<3;i++){
       dates[i]=L(box,"",10+i*161,35,154,35,9.45f,true,Ink);
       dates[i].TextAlign=ContentAlignment.MiddleCenter;
       dates[i].BackColor=Color.FromArgb(248,253,252);
    }
    toggle.CheckedChanged+=(_,_)=>Refresh();
    zone.SelectedIndexChanged+=(_,_)=>Refresh();
    r.Disposed+=(_,_)=>tips.Dispose();
    bool use=p.Interval>0&&steps.Contains(p.Interval)&&Plan.Generate(p.StartMinute,p.EndMinute,p.Interval)==p.Times;
    Mode(use);Rebuild();
    at.KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;AddTime();}};
 }
 void DisplayError(string error){summary.ForeColor=Rust;summary.Text=error;foreach(var label in dates)label.Visible=false;}
 void AddTime(){
    int v=Get(at);if(!list.Add(v)){DisplayError(Plan.Clock(v)+" is already in your schedule.");return;}
    Rebuild();
 }
 void SetDays(int mask){for(int i=0;i<7;i++)days[i].Active=(mask&(1<<i))!=0;Refresh();}
 void Rebuild(){
    chips.SuspendLayout();
    foreach(Control c in chips.Controls.Cast<Control>().ToArray())c.Dispose();
    if(list.Count==0)L(chips,"Choose a time and click Add time.",0,0,390,32,9,false,Slate);
    foreach(int n in list){
       var b=Act(chips,Plan.Clock(n)+"   ×","",0,0,84,32,()=>{list.Remove(n);Rebuild();},"soft");
       b.Size=new((int)(84*chips.DeviceDpi/96f),(int)(32*chips.DeviceDpi/96f));b.Margin=new Padding(0,0,7,0);
       b.AccessibleName="Remove "+Plan.Clock(n);tips.SetToolTip(b,"Remove "+Plan.Clock(n));
    }
    chips.ResumeLayout();Refresh();
 }
 void Mode(bool on){
    fixedMode.Active=!on;repeat.Active=on;exact.Visible=!on;range.Visible=on;
    Refresh();
 }
 public void Apply(Project p){
    p.Interval=Repeating?steps[every.SelectedIndex]:0;
    p.StartMinute=Get(from);p.EndMinute=Get(until);
    p.Times=Repeating?Plan.Generate(p.StartMinute,p.EndMinute,p.Interval):string.Join(", ",list.Select(Plan.Clock));
    p.Days=Enumerable.Range(0,7).Where(i=>days[i].Active).Sum(i=>1<<i);p.Zone=zone.Text;p.Enabled=Enabled;
    if(p.Times=="")throw new Exception("Add at least one start time.");
    if(p.Days==0)throw new Exception("Select at least one day.");
    if(p.Zone=="")throw new Exception("Choose a time zone.");
 }
 void Refresh(){
    toggle.Text=Enabled?"Auto on":"Auto off";toggle.AccessibleName=toggle.Text;toggle.ForeColor=Enabled?Teal:Slate;
    foreach(var b in days.Append(fixedMode).Append(repeat)){b.Invalidate();b.AccessibleDescription=b.Active?"Selected":"Not selected";}
    try{
       var p=new Project();Apply(p);
       int n=Plan.List(p.Times).Length;
       summary.ForeColor=Enabled?Teal:Color.FromArgb(150,80,12);
       summary.Parent.BackColor=Enabled?Color.FromArgb(232,247,243):Color.FromArgb(255,246,224);
       summary.Text=n+(n==1?" run":" runs")+" per selected day    /    "+(Enabled?"Next starts":"Preview only • auto off");
       var now=DateTime.UtcNow;var tz=TimeZoneInfo.FindSystemTimeZoneById(p.Zone);
       var upcoming=p.Slots(now,now.AddDays(30)).Take(3).Select(d=>TimeZoneInfo.ConvertTimeFromUtc(d,tz).ToString("ddd dd MMM  HH:mm",CultureInfo.InvariantCulture));
       var slots=upcoming.ToArray();for(int i=0;i<3;i++){dates[i].Visible=true;dates[i].Text=slots.ElementAtOrDefault(i)??"—";dates[i].BackColor=Enabled?Color.FromArgb(248,253,252):Color.FromArgb(255,252,244);}
       tips.SetToolTip(summary,p.Times);
    }catch(Exception ex){DisplayError(Err(ex));}
 }
 internal void TestPlan(){
    toggle.Checked=false;
    Diagnostics.Check(!Enabled&&summary.Text.Contains("auto off"),"Disabled schedule is clearly marked as a preview");
    toggle.Checked=true;
    Mode(false);list.Clear();at.Value=DateTime.Today.AddHours(18);AddTime();AddTime();
    at.Value=DateTime.Today.AddHours(8);AddTime();SetDays(62);
    var test=new Project();Apply(test);
    Diagnostics.Check(test.Days==62&&test.Times=="08:00, 18:00","Time chips deduplicate, sort and save weekdays");
    Mode(true);every.SelectedIndex=5;from.Value=DateTime.Today.AddHours(8);until.Value=DateTime.Today.AddHours(20);SetDays(127);
    Apply(test);Diagnostics.Check(test.Interval==120&&Plan.List(test.Times).Length==7,"Interval editor generates seven starts");
 }
}
