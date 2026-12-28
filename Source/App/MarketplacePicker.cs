using static PDP.Theme;
using static PDP.FieldsUI;
using static PDP.ScheduleEditor;
namespace PDP;
sealed class MarketplacePicker:Form {
 public static readonly string[] Supported=["US","CA","UK"];
 public Dictionary<string,string> Value=new();
 internal readonly Dictionary<string,CheckBox> Choices=new();
 internal readonly Dictionary<string,TextBox> Postcodes=new();
 public static bool Valid(string market,string zip)=>Supported.Contains(market)&&Regex.IsMatch(zip??"",market switch{
    "US"=>@"^\d{5}$","CA"=>@"^[A-Z]\d[A-Z] ?\d[A-Z]\d$",_=>@"^[A-Z]{1,2}\d[A-Z\d]? ?\d[A-Z]{2}$"});
 public MarketplacePicker(Dictionary<string,string> current){
    Base(this,"ZonHack   /   Project marketplaces",590,463);
    FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;StartPosition=FormStartPosition.CenterParent;
    var card=Section(this,"Marketplaces","globe",16,16,558,351);
    L(card,"Select markets and set each delivery postal code.",19,56,515,29,10,false,Slate);
    string[] names=["US • United States","CA • Canada","UK • United Kingdom"];
    string[] defaults=["10001","M5V 2T6","SW1A 1AA"];
    for(int i=0;i<Supported.Length;i++){
       string market=Supported[i];int y=107+i*64;
       var check=new CheckBox{Text=names[i],Checked=current.ContainsKey(market),Bounds=new(21,y,270,40),Font=F(11,true),AccessibleName=market+" marketplace",AutoSize=false};
       card.Controls.Add(check);Choices[market]=check;
       var postal=Input(card,market+" postal code",current.GetValueOrDefault(market,defaults[i]),defaults[i],310,y,226,"pin");
       postal.Enabled=check.Checked;check.CheckedChanged+=(_,_)=>postal.Enabled=check.Checked;Postcodes[market]=postal;
    }
    L(card,"One ASIN list and schedule apply to every selected market.\nEach market gets its own run and report tabs in the same Sheet.",20,299,515,43,9.2f,false,Slate);
    var error=L(this,"",20,374,550,28,9.3f,true,Rust);
    CancelButton=Act(this,"Cancel","",281,412,112,37,()=>DialogResult=DialogResult.Cancel);
    Act(this,"Apply markets","save",405,412,169,37,()=>{
       var selected=new Dictionary<string,string>();
       foreach(string market in Supported.Where(m=>Choices[m].Checked)){
          string zip=Postcodes[market].Text.Trim().ToUpperInvariant();
          if(!Valid(market,zip)){error.Text="Check the delivery postal code for "+market+".";Postcodes[market].Focus();return;}
          selected[market]=zip;
       }
       if(selected.Count==0){error.Text="Select at least one marketplace.";return;}
       Value=selected;DialogResult=DialogResult.OK;
    },"primary");
 }
}
