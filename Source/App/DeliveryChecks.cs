using static PDP.Diagnostics;
namespace PDP;
static class DeliveryChecks {
 public static async Task Run(){
    using var db=new Vault(Path.Combine(Home,"delivery-check"));
    var p=new Project{Name="Delivery demo",Items=["B000000001"]};
    p.C.Sheet=new string('S',35);p.C.Notify=true;p.C.TaskId="task123";p.C.Protect("test-only-value");p.Own(db.Pc.Id);db.Pc.For(p).Trust(p);db.Save(p);
    var first=p.Add(DateTime.UtcNow,true);first.State="Done";first.Results.Add(Record(p.Items[0],p.C));first.NeedsSheet=first.NeedsMessage=true;db.Save(p);
    int sends=0,sheetCalls=0;bool clickFails=false;
    Api.Fake=(url,token,body)=>{
       if(body!=null){sends++;if(clickFails)throw new Exception("ClickUp sample failure");}
       return JsonSerializer.SerializeToNode(new{id=123});
    };
    var engine=new Engine(db){TestDeliverSheet=(job,c)=>{sheetCalls++;throw new Exception("Google sample failure");}};
    try{
       await engine.Outbox(p);
       Check(first.NeedsSheet&&!first.NeedsMessage&&first.MessageDelivered&&sends==1&&first.Log.Contains("Google Sheets:"),"Sheet failure does not block ClickUp report");
       p.PrepareDelivery(first);Check(!first.NeedsMessage,"Retry keeps an already sent ClickUp report complete");
       engine.TestDeliverSheet=(job,c)=>{sheetCalls++;return Task.FromResult(c.Link());};
       await engine.Outbox(p);
       Check(!first.NeedsSheet&&first.SheetDelivered&&sends==1&&first.DeliveryStatus().Contains("Sheets: Saved"),"Sheet retry does not resend a successful ClickUp message");
       var second=p.Add(DateTime.UtcNow,true);second.State="Done";second.Results.Add(Record(p.Items[0],p.C));second.NeedsSheet=second.NeedsMessage=true;clickFails=true;
       await engine.Outbox(p);int before=sheetCalls;
       Check(!second.NeedsSheet&&second.SheetDelivered&&second.NeedsMessage&&second.Log.Contains("ClickUp:"),"ClickUp failure does not block Google Sheet report");
       clickFails=false;await engine.Outbox(p);
       Check(sheetCalls==before&&second.MessageDelivered&&!second.NeedsMessage,"ClickUp-only retry does not rewrite the Sheet");
       var legacy=new Job{Title=p.Name,Due=DateTime.UtcNow,State="Done",Options=new Config(),Results=[Record(p.Items[0],p.C)],Items=p.Items};
       p.Jobs.Add(legacy);p.PrepareDelivery(legacy);
       Check(legacy.Options.Sheet==""&&legacy.DeliveryOptions.Sheet==p.C.Sheet&&legacy.NeedsSheet&&legacy.NeedsMessage&&legacy.State=="Done","Saved local-only results can be delivered using current settings without rescanning");
       Check(Vault.Decode(Vault.Encode(p)).Jobs.Last().DeliveryOptions.Sheet==p.C.Sheet,"Retry destinations and delivery status survive restart and sync");
       await engine.Outbox(p);
       p.C.Notify=false;
       var onlySheet=new Job{Title=p.Name,Due=DateTime.UtcNow,State="Done",Options=new Config(),Results=[Record(p.Items[0],p.C)],Items=p.Items};p.Jobs.Add(onlySheet);p.PrepareDelivery(onlySheet);
       Check(onlySheet.NeedsSheet&&!onlySheet.NeedsMessage&&onlySheet.DeliveryStatus().Contains("ClickUp: Off"),"Disabled notifications stay off when sending a Sheet report");
       db.Pc.For(p).Trust(p);db.SavePc();
       using(var ui=new Dashboard(db){Opacity=0,ShowInTaskbar=false}){ui.Show();ui.Demo(2);
       IEnumerable<Control> All(Control c)=>c.Controls.Cast<Control>().SelectMany(x=>new[]{x}.Concat(All(x)));
       Check(All(ui).OfType<Button>().Single(b=>b.Text=="Send report").Enabled,"Saved run delivery button is enabled on the primary trusted PC");
       Program.Capture(ui,"delivery-history");ui.Close();}
       var preview=p.C.Clone();preview.Notify=true;
       using(var form=new Connections(preview){Opacity=0,ShowInTaskbar=false}){form.Show();Program.Capture(form,"delivery-connections");form.Close();}
    }finally{Api.Fake=null;}
 }
}
