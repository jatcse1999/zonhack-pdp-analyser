namespace PDP;
sealed record MarketDetails(string Code,string Name,string Host,string Postcode,string Region,string Currency,string Pattern,int Decimals=2);
static class MarketCatalog {
 public static readonly MarketDetails[] All=[
    new("US","United States","amazon.com","90210","Americas","$",@"\d{5}(?:-\d{4})?"),
    new("CA","Canada","amazon.ca","M5A 1A1","Americas","$",@"[A-Z]\d[A-Z] ?\d[A-Z]\d"),
    new("MX","Mexico","amazon.com.mx","03100","Americas","MX$",@"\d{5}"),
    new("BR","Brazil","amazon.com.br","01001-000","Americas","R$",@"\d{5}-?\d{3}"),
    new("UK","United Kingdom","amazon.co.uk","SW1A 1AA","Europe","£",@"[A-Z]{1,2}\d[A-Z\d]? ?\d[A-Z]{2}"),
    new("DE","Germany","amazon.de","10115","Europe","€",@"\d{5}"),
    new("FR","France","amazon.fr","75001","Europe","€",@"\d{5}"),
    new("IT","Italy","amazon.it","07100","Europe","€",@"\d{5}"),
    new("ES","Spain","amazon.es","28001","Europe","€",@"\d{5}"),
    new("SE","Sweden","amazon.se","100 12","Europe","SEK ",@"\d{3} ?\d{2}"),
    new("NL","Netherlands","amazon.nl","1000 AA","Europe","€",@"\d{4} ?[A-Z]{2}"),
    new("BE","Belgium","amazon.com.be","1000","Europe","€",@"\d{4}"),
    new("PL","Poland","amazon.pl","00-001","Europe","PLN ",@"\d{2}-\d{3}"),
    new("IE","Ireland","amazon.ie","D02 X285","Europe","€",@"(?:[A-Z]\d{2}|D6W) ?[A-Z0-9]{4}"),
    new("SG","Singapore","amazon.sg","018960","Asia-Pacific","S$",@"\d{6}"),
    new("AU","Australia","amazon.com.au","3000","Asia-Pacific","A$",@"\d{4}"),
    new("JP","Japan","amazon.co.jp","061-3601","Asia-Pacific","¥",@"\d{3}-?\d{4}",0),
    new("IN","India","amazon.in","533262","Asia-Pacific","₹",@"\d{6}"),
    new("TR","Turkey","amazon.com.tr","38000","Asia-Pacific","₺",@"\d{5}"),
    new("EG","Egypt","amazon.eg","11311","Middle East & Africa","EGP ",@"\d{5}"),
    new("SA","Saudi Arabia","amazon.sa","","Middle East & Africa","SAR ",@"(?:\d{5}(?:-\d{4})?)?"),
    new("AE","United Arab Emirates","amazon.ae","","Middle East & Africa","AED ",@"\d{0,5}"),
    new("ZA","South Africa","amazon.co.za","2001","Middle East & Africa","R ",@"\d{4}")
 ];
 public static MarketDetails Get(string code)=>All.FirstOrDefault(m=>m.Code==code)??throw new Exception("Unsupported Amazon marketplace: "+code);
 public static bool Valid(string code,string postcode)=>All.FirstOrDefault(m=>m.Code==code) is MarketDetails m&&Regex.IsMatch(postcode??"","^(?:"+m.Pattern+")$");
 public static string Money(string code,double amount){var m=Get(string.IsNullOrEmpty(code)?"US":code);return m.Currency+amount.ToString(m.Decimals==0?"0":"0.00",CultureInfo.InvariantCulture);}
 public static string SheetMoney(string code){var m=Get(code);return "\""+m.Currency+"\"#,##0"+(m.Decimals==0?"":".00");}
}
