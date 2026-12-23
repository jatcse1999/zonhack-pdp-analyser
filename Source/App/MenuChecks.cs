using static PDP.Diagnostics;
namespace PDP;
static class MenuChecks {
 public static async Task Run(){
    using var db=new Vault(Path.Combine(Home,"menu-check"));
    using var form=new Dashboard(db){Opacity=0,ShowInTaskbar=false};
    form.Show();
    var show=typeof(Dashboard).GetMethod("More",BindingFlags.Instance|BindingFlags.NonPublic);
    var field=typeof(Dashboard).GetField("moreMenu",BindingFlags.Instance|BindingFlags.NonPublic);
    var menu=(ContextMenuStrip)field.GetValue(form);
    for(int i=0;i<5;i++){
       show.Invoke(form,null);await Task.Yield();menu.Close(ToolStripDropDownCloseReason.AppClicked);await Task.Yield();
       Check(!menu.IsDisposed&&menu.Items.Count==3,"More menu survives close "+(i+1));
    }
    show.Invoke(form,null);menu.Close(ToolStripDropDownCloseReason.ItemClicked);await Task.Yield();
    Check(!menu.IsDisposed,"Item-click close does not dispose the menu during Windows processing");
    form.Close();Check(menu.IsDisposed,"Menu is released only when dashboard closes");
 }
}
