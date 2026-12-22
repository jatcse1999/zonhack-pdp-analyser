using static PDP.Diagnostics;
namespace PDP;
static class StartupChecks {
 public static async Task Run(){
    int attempts=0;
    var feed=new UpdateFeed{Probe=async()=>{attempts++;await Task.Delay(10);return new ReleaseInfo("4.6.0",new string('A',64),"preview");}};
    await Task.WhenAll(feed.Check(),feed.Check());
    Check(attempts==1&&feed.Available.version=="4.6.0"&&feed.Checked,"One startup check and a newer version notification");
    await feed.Check();Check(attempts==1,"Startup check is cached for this launch");
    var retry=new UpdateFeed{Probe=()=>{attempts++;throw new HttpRequestException("offline");}};
    await retry.Check();int after=attempts;await retry.Check();
    Check(!retry.Checked&&retry.Error=="offline"&&attempts==after,"Offline update check stays quiet and waits before retry");
    retry.RetryAt=DateTime.MinValue;retry.Probe=()=>Task.FromResult<ReleaseInfo>(null);await retry.Check();
    Check(retry.Checked&&retry.Available==null&&retry.Error=="","Update checking recovers when connection returns");
    int clicks=0;var finished=new TaskCompletionSource();
    using(var form=new Form{Opacity=0,ShowInTaskbar=false}){
       var strip=new UpdateStrip(feed,async()=>{clicks++;await finished.Task;}){Bounds=new(0,0,700,62)};form.Controls.Add(strip);
       form.Show();await Task.Yield();
       var button=strip.Controls.OfType<Button>().Single();button.PerformClick();button.PerformClick();
       Check(clicks==1&&!button.Enabled,"One click starts update and prevents duplicate installation");
       finished.SetResult();await Task.Yield();form.Close();
    }
    using var vault=new Vault(Path.Combine(Home,"startup-preview"));
    var p=new Project{Name="Demo project",Items=["B000000001"]};p.Own(vault.Pc.Id);vault.Save(p);
    Program.UpdateFeed.Preview(feed.Available);
    using(var ui=new Dashboard(vault){Opacity=0,ShowInTaskbar=false}){
       ui.Show();await Task.Yield();ui.Demo(0);ui.Update();
       Check(ui.Controls.Cast<Control>().SelectMany(x=>x.Controls.Cast<Control>()).SelectMany(x=>x.Controls.Cast<Control>()).OfType<UpdateStrip>().Single().Visible,"Startup banner appears on dashboard");Program.Capture(ui,"startup-update");ui.Close();
    }
    Directory.CreateDirectory(Path.Combine(Home,"startup-login"));
    using(var sign=new SignIn(new Session(Path.Combine(Home,"startup-login"))){Opacity=0,ShowInTaskbar=false}){
       sign.Show();await Task.Yield();sign.Update();
       Check(sign.Controls.OfType<UpdateStrip>().Single().Visible,"Update can be offered before login");Program.Capture(sign,"login-update");sign.Close();
    }
    Program.UpdateFeed.Preview(null);
 }
}
