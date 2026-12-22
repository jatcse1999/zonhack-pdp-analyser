using static PDP.Theme;
namespace PDP;
sealed class UpdateFeed {
 public ReleaseInfo Available{get;private set;}
 public event Action Changed;
 public bool Busy{get;private set;}
 public bool Checked{get;private set;}
 public string Error{get;private set;}="";
 internal DateTime RetryAt;
 internal Func<Task<ReleaseInfo>> Probe=Updates.Check;
 public async Task Check(bool force=false){
    if(Busy||!force&&(Checked||DateTime.UtcNow<RetryAt))return;
    Busy=true;
    try{Available=await Probe();Checked=true;Error="";}
    catch(Exception ex){Error=Err(ex);RetryAt=DateTime.UtcNow.AddMinutes(2);}
    finally{Busy=false;Changed?.Invoke();}
 }
 internal void Preview(ReleaseInfo release){Available=release;Checked=true;Changed?.Invoke();}
}
sealed class UpdateStrip:Panel {
 readonly UpdateFeed feed;
 readonly Label title,note;
 readonly Button install;
 bool working;
 public UpdateStrip(UpdateFeed feed,Func<Task> action){
    this.feed=feed;BackColor=Color.FromArgb(229,247,241);
    Visible=false;
    title=L(this,"",14,6,550,23,10.1f,true,Teal);
    note=L(this,"",14,29,550,22,9.1f,false,Slate);
    install=B(this,"Update & restart",0,0,177,38,async(_,_)=>{
       if(working)return;working=true;install.Enabled=false;
       note.Text="Downloading and verifying update…";
       try{await action();}
       catch(Exception ex){note.Text=Err(ex);note.ForeColor=Rust;}
       finally{working=false;install.Enabled=true;}
    },true);
    Resize+=(_,_)=>Arrange();
    feed.Changed+=RefreshState;Disposed+=(_,_)=>feed.Changed-=RefreshState;
    RefreshState();
 }
 void Arrange(){
    float scale=DeviceDpi/96f;
    int D(float n)=>(int)Math.Round(n*scale);
    bool narrow=Width<D(600);
    int line=Width-D(narrow?28:209);
    title.SetBounds(D(14),D(5),line,D(24));
    note.SetBounds(D(14),D(29),line,D(narrow?28:24));
    install.SetBounds(Width-D(191),D(narrow?64:11),D(177),D(38));
 }
 protected override void OnParentChanged(EventArgs e){
    base.OnParentChanged(e);
    if(Parent!=null){Parent.VisibleChanged+=(_,_)=>RefreshState();Parent.HandleCreated+=(_,_)=>RefreshState();}
    if(FindForm() is Form form)form.Shown+=(_,_)=>RefreshState();
    RefreshState();
 }
 void RefreshState(){
    if(IsDisposed)return;
    var form=FindForm();if(form==null||!form.IsHandleCreated)return;
    if(form.InvokeRequired){form.BeginInvoke(RefreshState);return;}
    bool show=feed.Available!=null;
    title.Text=show?"ZonHack "+feed.Available.version+" is available":"";
    if(!working){note.Text="Your saved projects will be kept.";note.ForeColor=Slate;}
    Visible=show;Arrange();
 }
}
