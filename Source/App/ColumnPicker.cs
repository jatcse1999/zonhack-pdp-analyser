using static PDP.Theme;
namespace PDP;

sealed class ColumnPicker : Form {
    static readonly (string name,string[] fields)[] groups=[
        ("Pricing & promotions",["PDP Price","Strikethrough","Crossed Price","Reference Type","Savings","Coupon","Deal"]),
        ("Offers & delivery",["Sold by","Seller ID","Competitor Seller Names","Offers","Availability","Ships from","Delivery"]),
        ("Images & content",["Image Count","Video Count","Main Image Change Status","Bullet Point Count","A+ Content Status","Premium A+ Content Status","Brand Story Status"]),
        ("Ratings & demand",["Stars","Ratings","Bought in Past Month","Best Sellers Rank","Badge"]),
        ("Listing",["SKU","Brand","Variant","PDP Title","Title Length","Title Change Status"]),
        ("Report details",["Target seller","Delivery ZIP","Time (BDT)","Check Notes","Amazon URL"])
    ];
    readonly Dictionary<string,CheckBox> options=new();
    readonly Label total;
    readonly CheckBox sync;
    readonly ToolTip help=new(){AutoPopDelay=15000};
    public string[] Selected=>Fields.Where(k=>Config.Required(k)||options[k].Checked).ToArray();
    public bool ShowSync=>sync.Checked;
    public ColumnPicker(Config cfg){
        Theme.Base(this,"PDP analyser  •  Report columns",906,632);
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;StartPosition=FormStartPosition.CenterParent;
        var top=Card(this,0,0,906,82);
        L(top,"Report columns",20,6,254,39,16,true);
        total=L(top,"",279,9,208,33,10,true,Teal);
        B(top,"Select all",512,14,105,35,(_,_)=>Set(_=>true));
        B(top,"Buy Box basics",626,14,137,35,(_,_)=>Set(x=>x is "PDP Price" or "Target seller" or "Sold by" or "Check Notes" or "Time (BDT)" or "Availability" or "Delivery ZIP"));
        B(top,"Clear optional",772,14,118,35,(_,_)=>Set(_=>false));
        L(top,"ASIN, Date and Buy Box are always included for daily tracking and CHECK results.",21,50,839,27,9.5f,false,Slate);
        var selected=cfg.Active();
        for(int i=0;i<groups.Length;i++){
            var (name,fields)=groups[i];
            var part=Card(this,16+294*(i%3),i<3?96:340,286,i<3?234:180);
            L(part,name,14,6,193,30,10.5f,true,Teal);
            var toggle=B(part,"",209,7,63,27,(_,_)=>{
               bool on=fields.Any(k=>!options[k].Checked);
               foreach(string k in fields)options[k].Checked=on;
            });
            void UpdateGroup(){
                toggle.Text=fields.All(k=>options[k].Checked)?"None":"All";
                total.Text=Selected.Length+" of "+Fields.Length+" selected";
            }
            for(int n=0;n<fields.Length;n++){
                string key=fields[n];
                var box=new CheckBox{Text=key,Checked=selected.Contains(key),Bounds=new(16,38+n*27,265,26),UseMnemonic=false,Font=F(10),ForeColor=Ink,Cursor=Cursors.Hand};
                options.Add(key,box);part.Controls.Add(box);
                var def=Spec.FirstOrDefault(v=>v[0].ToString()==key)?.AsArray();
                if(def?.Count>3)help.SetToolTip(box,def[3].ToString());
                box.CheckedChanged+=(_,_)=>UpdateGroup();
            }
            toggle.Text=fields.All(k=>options[k].Checked)?"None":"All";
        }
        total.Text=Selected.Length+" of "+Fields.Length+" selected";
        var bottom=Card(this,0,534,906,98);
        sync=new CheckBox{Text="Include Sheet status in CSV",Checked=cfg.IncludeSync,Bounds=new(20,8,320,30),Font=F(9.5f,true),ForeColor=Ink,Cursor=Cursors.Hand};
        bottom.Controls.Add(sync);
        L(bottom,"Applies to future runs. Unchecked columns are hidden in Google Sheets.\r\nPreviously saved values are kept.",18,37,587,51,9.5f,false,Slate);
        CancelButton=B(bottom,"Cancel",610,28,101,40,(_,_)=>DialogResult=DialogResult.Cancel);
        AcceptButton=B(bottom,"Save selection",721,28,165,40,(_,_)=>DialogResult=DialogResult.OK,true);
        Disposed+=(_,_)=>help.Dispose();
    }
    internal void Set(Func<string,bool> select){
        foreach(var (key,box) in options)box.Checked=select(key);
    }
}
