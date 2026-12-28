using static PDP.Theme;
using static PDP.FieldsUI;
using static PDP.ScheduleEditor;
namespace PDP;
sealed class MarketplacePicker:Form {
 public static readonly string[] Supported=MarketCatalog.All.Select(m=>m.Code).ToArray();
 public Dictionary<string,string> Value=new();
 internal readonly Dictionary<string,CheckBox> Choices=new();
 internal readonly Dictionary<string,TextBox> Postcodes=new();
 internal readonly TextBox Search;
 internal readonly Button Defaults;
 public static bool Valid(string market,string zip)=>MarketCatalog.Valid(market,zip);
 public MarketplacePicker(Dictionary<string,string> current){
    Base(this,"ZonHack   /   Project marketplaces",820,648);
    FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;StartPosition=FormStartPosition.CenterParent;
    L(this,"Amazon marketplaces • 23",22,15,506,40,17,true);
    L(this,"Select markets and review each delivery postcode.",23,52,730,24,10,false,Slate);
    Search=Input(this,"Find marketplace","","Search country, code or Amazon domain",20,88,492,"search");
    Defaults=Act(this,"Use default postcodes","retry",528,88,272,40,()=>{
       foreach(var m in MarketCatalog.All)Postcodes[m.Code].Text=m.Postcode;
    },"soft");
    var scroll=new Panel{Bounds=new(20,140,780,416),AutoScroll=true,BackColor=Color.White};Controls.Add(scroll);
    var sections=new Dictionary<string,Label>();var rows=new Dictionary<string,Panel>();
    foreach(var m in MarketCatalog.All){
       if(!sections.ContainsKey(m.Region))sections[m.Region]=L(scroll,m.Region,10,0,730,28,11,true,Teal);
       var row=new Panel{Bounds=new(0,0,754,53),BackColor=Color.White};scroll.Controls.Add(row);rows[m.Code]=row;
       var check=new CheckBox{Text=m.Code+" • "+m.Name,Checked=current.ContainsKey(m.Code),Bounds=new(10,6,463,36),Font=F(10.5f,true),AccessibleName=m.Code+" marketplace",AutoSize=false};
       row.Controls.Add(check);Choices[m.Code]=check;
       var postal=Input(row,m.Code+" postal code",current.GetValueOrDefault(m.Code,m.Postcode),m.Postcode==""?"Optional / current location":m.Postcode,490,5,246,"pin");
       postal.Enabled=check.Checked;check.CheckedChanged+=(_,_)=>postal.Enabled=check.Checked;Postcodes[m.Code]=postal;
    }
    void Filter(){
       scroll.SuspendLayout();scroll.AutoScrollPosition=Point.Empty;int y=4;
       foreach(var region in sections.Keys){
          var matches=MarketCatalog.All.Where(m=>m.Region==region&&(m.Code+" "+m.Name+" "+m.Host+" "+m.Region).Contains(Search.Text.Trim(),StringComparison.OrdinalIgnoreCase)).ToArray();
          sections[region].Visible=matches.Length>0;sections[region].Top=y;
          if(matches.Length>0)y+=32;
          foreach(var m in MarketCatalog.All.Where(m=>m.Region==region)){
             var row=rows[m.Code];row.Visible=matches.Contains(m);if(row.Visible){row.Top=y;y+=53;}
          }
       }
       scroll.AutoScrollMinSize=new Size(0,y+5);scroll.ResumeLayout();
    }
    Search.TextChanged+=(_,_)=>Filter();Shown+=(_,_)=>Filter();
    L(this,"Separate ASIN/SKU lists per market • one combined ClickUp summary.\nSA / AE may use the current Amazon delivery location without a postcode.",22,564,773,38,9.1f,false,Slate);
    var error=L(this,"",22,605,392,35,9.2f,true,Rust);
    CancelButton=Act(this,"Cancel","",435,605,124,34,()=>DialogResult=DialogResult.Cancel);
    Act(this,"Apply markets","save",572,605,228,34,()=>{
       var selected=new Dictionary<string,string>();
       foreach(string market in Supported.Where(m=>Choices[m].Checked)){
          string zip=Postcodes[market].Text.Trim().ToUpperInvariant();
          if(!Valid(market,zip)){error.Text="Check the postcode for "+market+".";Search.Text=market;Postcodes[market].Focus();return;}
          selected[market]=zip;
       }
       if(selected.Count==0){error.Text="Select at least one marketplace.";return;}
       Value=selected;DialogResult=DialogResult.OK;
    },"primary");
 }
}
