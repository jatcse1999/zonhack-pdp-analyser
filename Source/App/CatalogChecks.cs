using static PDP.Diagnostics;
namespace PDP;
static class CatalogChecks {
 public static async Task Run(){
    var defaults=new Dictionary<string,string>{["US"]="90210",["CA"]="M5A 1A1",["MX"]="03100",["UK"]="SW1A 1AA",["DE"]="10115",["FR"]="75001",["IT"]="07100",["ES"]="28001",["SE"]="100 12",["NL"]="1000 AA",["BE"]="1000",["PL"]="00-001",["IE"]="D02 X285",["SG"]="018960",["AU"]="3000",["JP"]="061-3601",["IN"]="533262",["TR"]="38000",["EG"]="11311",["SA"]="",["AE"]=""};
    Check(defaults.All(d=>MarketCatalog.Get(d.Key).Postcode==d.Value),"All 21 supplied postcode defaults match exactly, including leading zeroes and optional SA/AE");
    Check(MarketCatalog.All.Length==23&&MarketCatalog.All.Select(m=>m.Host).Distinct().Count()==23&&MarketCatalog.All.All(m=>MarketplacePicker.Valid(m.Code,m.Postcode)),"All 23 official marketplaces have unique domains and valid default postcodes");
    Check(new Config().Zip=="90210"&&new Config{Market="BR"}.Host()=="amazon.com.br"&&new Config{Market="ZA"}.Host()=="amazon.co.za"&&new Config{Market="BE"}.Host()=="amazon.com.be","New-project default and additional marketplace domains are routed correctly");
    bool unknown=false;try{new Config{Market="XX"}.Host();}catch{unknown=true;}Check(unknown,"Unknown marketplace cannot silently scan Amazon US");
    Check(Reader.ZipMatches("Deliver to 0613601","061-3601")&&Reader.ZipMatches("Toronto M5A1A1","M5A 1A1")&&!Reader.ZipMatches("Deliver anywhere","")&&!MarketplacePicker.Valid("DE","SW1A 1AA"),"Postal matching supports compact local formats without treating an empty postcode as verified");
    Check(Reader.ZipMatches("القاهرة ١١٣١١","11311")&&Reader.ZipMatches("０６１－３６０１","061-3601")&&MarketplacePicker.Valid("IE","D6W F123"),"Arabic and full-width postal digits and Ireland D6W routing are supported");
    using(var picker=new MarketplacePicker(new(){{"US","10001"}}){Opacity=0,ShowInTaskbar=false}){
       picker.Show();await Task.Yield();
       Check(picker.Postcodes["US"].Text=="10001"&&picker.Postcodes["CA"].Text=="M5A 1A1"&&picker.Choices.Count==23,"Existing postcode is preserved and new markets show the supplied defaults");
       picker.Search.Text="japan";
       Check(picker.Choices["JP"].Visible&&!picker.Choices["US"].Visible,"Country search filters the scrollable marketplace list");
       picker.Defaults.PerformClick();picker.Search.Text="";picker.Choices["JP"].Checked=true;picker.Choices["SA"].Checked=true;
       Check(picker.Postcodes["US"].Text=="90210"&&picker.Postcodes["JP"].Text=="061-3601"&&picker.Postcodes["SA"].Text=="","Use default postcodes restores the requested values");
       Program.Capture(picker,"all-marketplaces");
       picker.Controls.OfType<Button>().Single(b=>b.Text=="Apply markets").PerformClick();
       Check(picker.DialogResult==DialogResult.OK&&picker.Value.Count==3&&picker.Value["SA"]=="","Optional no-postcode markets can be saved alongside postal-code markets");
    }
    using var reader=new Reader();await reader.Start();
    foreach(var m in MarketCatalog.All){
       string money=m.Code switch{"JP"=>"￥1,199","DE" or "IT" or "ES"=>"1.199,50 €","FR"=>"1 199,50 €","SE"=>"1 199,50 kr","PL"=>"1 199,50 zł","BR"=>"R$ 1.199,50","TR"=>"₺1.199,50","SA"=>"١٬١٩٩٫٥٠ ر.س.",_=>m.Currency+"1,199.50"};
       var cfg=new Config{Market=m.Code,Zip=m.Postcode,Seller="Test seller",Columns=["PDP Price","Stars","Ratings","Delivery ZIP"]};
       string html="<html><body><input id='ASIN' value='B000000001'><div id='glow-ingress-line2'>"+m.Postcode+"</div><h1 id='productTitle'>Regional test item</h1><div id='corePrice_feature_div'><span class='a-price priceToPay'><span class='a-offscreen'>"+money+"</span></span></div><button id='add-to-cart-button'>Buy</button><span id='sellerProfileTriggerId'>Test seller</span><span id='acrPopover'><span class='a-icon-alt'>4,5 sur 5</span></span><span id='acrCustomerReviewText'>1.234 Bewertungen</span></body></html>";
       if(m.Code=="JP")html=html.Replace("4,5 sur 5","5つ星のうち4.5");
       var row=await reader.Read("B000000001",cfg,html);
       Check(row.Val("Buy Box")=="Winning"&&row.Val("PDP Price")== (m.Code=="JP"?"1199":"1199.5")&&row.Val("Stars")=="4.5"&&row.Val("Ratings")=="1234"&&row.Val("Amazon URL").Contains(m.Host),m.Code+" localized price, rating, postcode and domain fixture");
       Check(row.Display("PDP Price").StartsWith(m.Currency)&&JsonSerializer.Serialize(Sheets.Cell(row["PDP Price"],"PDP Price",market:m.Code)).Contains("numberFormat"),m.Code+" report currency format");
       if(m.Postcode=="")Check(row.Val("Delivery ZIP")==""&&row.Val("Check Notes").Contains("current Amazon delivery location"),m.Code+" current-location mode is explicit and does not invent a postcode");
    }
    var p=new Project{Name="All markets",Marketplaces=MarketCatalog.All.ToDictionary(m=>m.Code,m=>m.Postcode),Items=["B000000001"]};
    p.C.Sheet=new string('W',44);p.Add(DateTime.UtcNow,true);
    foreach(var j in p.Jobs){j.State="Done";var row=Record(j.Items[0],j.Options);row["Buy Box"]="Winning";j.Results.Add(row);j.SheetLink=p.C.Link()+"#gid="+p.Jobs.IndexOf(j);}
    string summary=MessageText.Combined(p.C,p.Jobs,p);
    Check(p.Jobs.Count==23&&p.Jobs.All(j=>j.BatchId==p.Jobs[0].BatchId)&&MarketCatalog.All.All(m=>summary.Contains("Amazon "+m.Code+" • Done")),"All 23 selected markets remain in one combined reporting batch");
    Check(Api.Parts(summary).Length==1,"The all-market summary fits in one ClickUp message");
    File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"all-marketplaces-summary.txt"),summary);
 }
}
