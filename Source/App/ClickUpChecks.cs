using static PDP.Diagnostics;
namespace PDP;
static class ClickUpChecks {
 static JsonNode N(object value)=>JsonSerializer.SerializeToNode(value);
 public static async Task Run(){
    int reads=0;
    Api.Fake=(url,token,body)=>{
       if(body!=null)throw new Exception("Connection check must not send messages");
       reads++;
       if(url.Contains("/task/"))return N(new{team_id="100"});
       return N(new{teams=new object[]{new{id="100",members=new[]{new{user=new{id=111}},new{user=new{id=222}}}},new{id="200",members=new[]{new{user=new{id=111}},new{user=new{id=222}}}}}});
    };
    try{
       var cfg=new Config{TaskId="sample123",Members="111,222",Notify=true};cfg.Protect("fake-test-value");
       await Api.TestClick(cfg);
       Check(cfg.Workspace=="100"&&reads==2,"Blank ClickUp workspace detected from task and token");
       cfg.Workspace="";cfg.TaskId="";bool blocked=false;
       try{await Api.TestClick(cfg);}catch(Exception){blocked=true;}
       Check(blocked&&cfg.Workspace=="","Multiple workspace matches require a task or explicit selection");
       cfg.Workspace="100";cfg.Members="999";blocked=false;
       try{await Api.TestClick(cfg);}catch(Exception){blocked=true;}
       Check(blocked,"Unknown DM member does not pass connection test");
       cfg.Members="";cfg.Workspace="";cfg.TaskId="sample123";
       await Api.TestClick(cfg);
       Check(cfg.Workspace=="","Task-only notifications do not require Workspace or Member IDs");
       cfg.Members="111,222";
       using var form=new Connections(cfg){ShowInTaskbar=false,Opacity=0};form.Show();
       var save=form.Controls.OfType<Button>().Single(x=>x.Text=="Save settings");save.PerformClick();
       for(int i=0;i<100&&form.DialogResult!=DialogResult.OK;i++)await Task.Delay(10);
       if(form.DialogResult!=DialogResult.OK)Log("Save state: "+string.Join(" / ",form.Controls.OfType<Label>().Select(l=>l.Text)));
       Check(form.DialogResult==DialogResult.OK&&form.Value.Workspace=="100","Save automatically resolves the missing workspace");
       using var preview=new Connections(cfg){ShowInTaskbar=false,Opacity=0};preview.Show();Program.Capture(preview,"clickup-auto-workspace");preview.Close();
    }finally{Api.Fake=null;}
 }
}
