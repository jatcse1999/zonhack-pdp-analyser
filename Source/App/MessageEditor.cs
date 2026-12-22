using static PDP.Theme;
using static PDP.FieldsUI;
using static PDP.ScheduleEditor;
namespace PDP;
sealed class MessageEditor:Form {
 public readonly Config Value;
 readonly TextBox editor,preview;
 readonly ToggleField custom;
 readonly ActionButton report,approval;
 readonly Label count,error;
 readonly bool[] enabled=new bool[2];
 readonly string[] drafts=new string[2];
 readonly Project source;
 bool loading;
 int mode;
 public MessageEditor(Project project){
    source=project;Value=project.C.Clone();
    Base(this,"ZonHack   /   ClickUp messages",1024,674);FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;StartPosition=FormStartPosition.CenterParent;
    var l=Section(this,"ClickUp messages","link",16,16,496,578);
    var r=Section(this,"Preview","sheet",526,16,482,578);
    report=Act(l,"Run report","sheet",18,61,225,38,()=>Mode(0));
    approval=Act(l,"Missed run approval","clock",253,61,225,38,()=>Mode(1));
    custom=Switch(l,"Use custom message",false,18,110,294,32);
    Act(l,"Reset default","retry",348,110,130,33,()=>{drafts[mode]=Default(mode);enabled[mode]=false;ShowDraft();});
    Caption(l,"Your message",19,151,450);
    editor=Input(l,"Custom ClickUp message","","Write your message",18,177,460,"",267,true);editor.Font=F(10.5f);editor.MaxLength=4000;editor.AcceptsReturn=true;
    Caption(l,"Insert report data",19,454,450);
    var fields=Choice(l,"Message fields",18,481,333,"columns");
    fields.Items.AddRange(MessageText.Tokens.Select(x=>"{"+x+"}").ToArray());fields.SelectedIndex=0;
    Act(l,"Insert","plus",362,481,116,38,()=>{
       if(!custom.Checked)custom.Checked=true;
       editor.Focus();editor.SelectedText=fields.Text;
    });
    count=L(l,"",19,529,455,36,9.2f,false,Slate);
    L(r,"Sample data • no message is sent",19,55,444,32,9.5f,false,Slate);
    preview=Input(r,"Message preview","","",18,96,446,"",462,true);preview.ReadOnly=true;preview.Font=F(10.2f);
    error=L(this,"",19,601,650,60,9.3f,false,Rust);
    CancelButton=Act(this,"Cancel","",698,612,110,42,()=>DialogResult=DialogResult.Cancel);
    Act(this,"Save messages","save",820,612,188,42,()=>{
       SaveDraft();
       for(int i=0;i<2;i++)if(enabled[i]&&string.IsNullOrWhiteSpace(drafts[i])){error.Text="Write a message or turn off the custom message.";Mode(i);editor.Focus();return;}
       if(drafts.Any(s=>s.Length>4000)){error.Text="Keep each message within 4000 characters.";return;}
       Value.ReportTemplate=enabled[0]?drafts[0].Trim():"";Value.ApprovalTemplate=enabled[1]?drafts[1].Trim():"";
       DialogResult=DialogResult.OK;
    },"primary");
    enabled[0]=Value.ReportTemplate!="";enabled[1]=Value.ApprovalTemplate!="";
    drafts[0]=enabled[0]?Value.ReportTemplate:MessageText.DefaultReport;drafts[1]=enabled[1]?Value.ApprovalTemplate:MessageText.DefaultApproval;
    custom.CheckedChanged+=(_,_)=>{if(loading)return;enabled[mode]=custom.Checked;editor.Enabled=custom.Checked;RefreshPreview();};
    editor.TextChanged+=(_,_)=>{if(loading)return;drafts[mode]=editor.Text;RefreshPreview();};
    ShowDraft();
 }
 static string WindowsLines(string value)=>value.Replace("\r\n","\n").Replace("\n","\r\n");
 static string Default(int i)=>i==0?MessageText.DefaultReport:MessageText.DefaultApproval;
 void SaveDraft(){drafts[mode]=editor.Text;enabled[mode]=custom.Checked;}
 void Mode(int next){SaveDraft();mode=next;ShowDraft();}
 void ShowDraft(){
    loading=true;custom.Checked=enabled[mode];editor.Text=WindowsLines(drafts[mode]);editor.Enabled=enabled[mode];report.Active=mode==0;approval.Active=mode==1;report.Invalidate();approval.Invalidate();loading=false;RefreshPreview();
 }
 void RefreshPreview(){
    try{
       var (p,j)=MessageText.Example(source);
       p.C.ReportTemplate=mode==0&&custom.Checked?editor.Text:"";p.C.ApprovalTemplate=mode==1&&custom.Checked?editor.Text:"";
       preview.Text=WindowsLines(mode==0?MessageText.Completion(p.C,j.Results,j.SheetLink,j.Alerts,p,j):MessageText.Approval(p,j,p.C));
       count.Text=editor.TextLength+" / 4000 characters"+(mode==1?"    •    Approval commands stay included":"");
    }catch(Exception ex){preview.Text=Err(ex);}
 }
 internal void Demo(bool missed=false){
    Mode(missed?1:0);custom.Checked=true;
    editor.Text=WindowsLines(missed?"Hi team,\n{project} missed its scheduled run at {scheduled_time}.\nReason: {reason}\n\nCan we start the remaining {remaining} ASINs now?":"Hi team,\n\n{project} PDP check is complete.\nChecked: {checked} / {total_asins}\nWinning: {winning}\nNeeds review: {check_count}\n\n{changes}\n\nReport: {sheet_url}");
 }
}
sealed class DeleteProjectDialog:Form {
 public DeleteProjectDialog(Project project){
    Base(this,"ZonHack   /   Delete project",490,273);FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;StartPosition=FormStartPosition.CenterParent;
    var card=Section(this,"Delete project?","remove",16,16,458,174);
    L(card,project.Name,19,57,419,31,12,true);
    L(card,"Remove this project and stop its schedules on synced PCs.\nSaved CSV reports will stay in the Reports folder.",19,96,419,64,10,false,Slate);
    CancelButton=Act(this,"Cancel","",174,213,112,42,()=>DialogResult=DialogResult.Cancel);
    Act(this,"Delete project","remove",297,213,177,42,()=>DialogResult=DialogResult.OK,"stop");
 }
}
