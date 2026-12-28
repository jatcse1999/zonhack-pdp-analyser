namespace PDP;
class Diagnostics {
 static string path=Path.Combine(AppContext.BaseDirectory,"diagnostic.txt");
 public static void Log(string s)=>File.AppendAllText(path,s+"\n");
 public static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);Log(msg+" OK");}
 public static async Task Run(string[] args){

    SkuInput.Test();
    var cfg=new Config{Seller="Test seller",Zip="10001"};
    Check(Fields.Length==40,"40 columns including SKU");
    Check(Parse("B0C6F4F9L1 b0c6f4f9l1 https://www.amazon.com/dp/B0G5PH2HFK").ids.Count==2,"ASIN + URL + duplicate");
    await Offline.Exercise();
    using var rd=new Reader();await rd.Start();
    string a="B0C6F4F9L1";
    var html="""<html><body><input id="ASIN" value="B0C6F4F9L1"><div id="glow-ingress-line2">NY 10001</div><h1 id="productTitle">Test item</h1><div id="corePrice_feature_div"><span class="a-price priceToPay">$19.23</span></div><button id="add-to-cart-button">Cart</button><span id="sellerProfileTriggerId">Test seller</span><div id="feature-bullets"><ul><li>One</li><li>Two</li></ul></div><div id="aplus_feature_div"><div class="aplus-module aplus-premium">A</div></div></body></html>""";
    for(int i=0;i<5;i++)Check((await rd.Read(a,cfg,"<html><body>I am human</body></html>")).Val("Check Notes").Contains("CAPTCHA"),"Skip challenge "+i);
    var r=await rd.Read(a,cfg,html);
    Log(r.ToJsonString());
    Check(r.Val("Buy Box")=="Winning"&&r.Val("PDP Price")=="19.23"&&r.Val("Bullet Point Count")=="2"&&r.Val("Premium A+ Content Status")=="Yes","WebView2 product after CAPTCHA");
    var lite=new Config{Columns=["Bullet Point Count","Title Length"],IncludeSync=false,Seller="Test seller",Zip="10001"};
    var cut=lite.Project(await rd.Read(a,lite,html));
    Check(cut.Count==5&&cut.Val("Title Length")=="9"&&cut.Val("Bullet Point Count")=="2"&&cut.Val("Buy Box")=="Winning","Independent fields and required status");
    foreach(string field in Fields.Where(k=>!Config.Required(k))){
        var one=new Config{Columns=[field],Seller="Test seller",Zip="10001"};
        var temp=await rd.Read(a,one,html);
        if(temp.Val("Buy Box")!="Winning"||!temp.ContainsKey(field))throw new Exception("Column failed "+field+" "+temp.Val("Check Notes"));
        one.Project(temp);
        if(temp.Count!=4)throw new Exception("Extra data for "+field);
    }
    Check(true,"All 36 optional fields tested individually");
    lite.Save();var read=Config.Read();
    Check(read.Active().SequenceEqual(lite.Active())&&!read.IncludeSync,"Preferences restored after reopening");
    var pathCsv=Path.Combine(Home,"selected.csv");
    Csv(pathCsv,[cut],lite);
    Check(File.ReadAllLines(pathCsv)[0]==string.Join(",",lite.Active().Select(k=>"\""+k+"\"")),"Exact CSV column selection");
    new Config().Save();
    if(args.Contains("--live")){
        if(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PDP_READ_TEST"))){cfg.Sheet=Environment.GetEnvironmentVariable("PDP_READ_TEST");Log("Google access: "+(!string.IsNullOrEmpty(await new Sheets(cfg).Init(false))));}await rd.Location(cfg.Zip);cfg.Seller="WavesRx";
        var live=await rd.Read(a,cfg);Log("US live "+live.Val("Buy Box")+" | "+live.Val("Sold by")+" | "+live.Val("PDP Price")+" | "+live.Val("Check Notes"));
    }
 }
}
