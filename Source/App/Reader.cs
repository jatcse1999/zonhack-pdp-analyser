using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;
namespace PDP;
public sealed class Reader : IDisposable {
 readonly string host;
 public Reader(Config config=null){host=(config??new Config()).Host();frame.Text="ZonHack  •  "+host;}
 readonly Form frame=new Form{Text="PDP analyser  |  Amazon US",ClientSize=new(1210,805),StartPosition=FormStartPosition.CenterScreen};
 readonly WebView2 web=new WebView2{Dock=DockStyle.Fill};
 public async Task Start(bool manual=false){
    frame.Controls.Add(web);
    if(manual)frame.Show();else {frame.CreateControl();_=frame.Handle;_=web.Handle;}
    var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Home,"WebView2",host));
    await web.EnsureCoreWebView2Async(env);
    web.CoreWebView2.Settings.IsPasswordAutosaveEnabled=false;
    web.CoreWebView2.Settings.IsGeneralAutofillEnabled=false;
    web.CoreWebView2.Settings.AreDevToolsEnabled=false;
    web.CoreWebView2.NewWindowRequested+=(_,a)=>a.Handled=true;
    web.CoreWebView2.DownloadStarting+=(_,a)=>a.Cancel=true;
    web.CoreWebView2.PermissionRequested+=(_,a)=>a.State=CoreWebView2PermissionState.Deny;
    web.CoreWebView2.NavigationStarting+=(_,a)=>{
        if(a.Uri=="about:blank"||a.Uri.StartsWith("data:text/html",StringComparison.Ordinal))return;
        if(!Uri.TryCreate(a.Uri,UriKind.Absolute,out var uri)||uri.Scheme!="https"||!(uri.Host==host||uri.Host.EndsWith("."+host,StringComparison.OrdinalIgnoreCase)))a.Cancel=true;
    };
 }
 public async Task Manual(string asin){
    var done=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    frame.FormClosed+=(_,_)=>done.TrySetResult(true);
    web.CoreWebView2.Navigate("https://www."+host+"/dp/"+asin);
    await done.Task;
 }
 public async Task Go(string url,string html=null){
    string navError="";
    var done=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    void End(object o,CoreWebView2NavigationCompletedEventArgs a){navError=a.WebErrorStatus+" HTTP "+a.HttpStatusCode;done.TrySetResult(a.IsSuccess);}
    web.CoreWebView2.NavigationCompleted+=End;
    try{
       if(html==null)web.CoreWebView2.Navigate(url);else web.NavigateToString(html);
       var result=await Task.WhenAny(done.Task,Task.Delay(35000));
       if(result!=done.Task){web.CoreWebView2.Stop();throw new TimeoutException("Page timed out");}
       if(!await done.Task){
          for(int i=0;i<14;i++){
             await Task.Delay(380);
             try{
                 if(await Yes(Block))return;
                 if(await Yes(url=="https://www."+host+"/"?"!!document.querySelector('#glow-ingress-block')":"!!document.querySelector('#productTitle')"))return;
             }catch{}
          }

          if(await Yes(Block))return;
          if(!await Yes("!!document.querySelector('#productTitle')"))throw new Exception("Could not load page. "+navError);
       }
    }finally{web.CoreWebView2.NavigationCompleted-=End;}
 }
 async Task<JsonNode> Js(string code)=>JsonNode.Parse(await web.ExecuteScriptAsync(code));
 async Task<bool> Yes(string code)=>(await Js(code))?.ToString().ToLowerInvariant()=="true";
 const string Block=@"!!(/checkpoint\/|validatecaptcha/i.test(location.pathname)||document.querySelector('#captchacharacters,img[src*=captcha]')||/check the box to continue|i am human|verify you are human|not a robot|enter the characters you see|automated access to amazon/i.test(document.body?.innerText||''))";
 const string Header=@"[...document.querySelectorAll('#glow-ingress-line2,#nav-global-location-popover-link,#glow-ingress-block')].map(x=>x.innerText).join(' ')";
 internal static bool ZipMatches(string header,string zip){
    if(string.IsNullOrWhiteSpace(zip))return false;
    string Digits(string text)=>string.Concat(text.Select(c=>char.IsDigit(c)?((int)char.GetNumericValue(c)).ToString(CultureInfo.InvariantCulture):c.ToString()));
    string compact=Regex.Replace(Digits(zip).ToUpperInvariant(),@"[\s-]","");
    string pattern=string.Join(@"[\s\-\u2010-\u2015\uff0d]*",compact.Select(c=>Regex.Escape(c.ToString())));
    string normalized=Regex.Replace(Digits(header).ToUpperInvariant(),@"[\u200b-\u200f\u202a-\u202e]","");
    return Regex.IsMatch(normalized,@"(?<!\d)"+pattern+@"(?!\d)");
 }
 async Task<bool> AtZip(string zip)=>ZipMatches((await Js(Header))?.ToString()??"",zip);
 bool triedProductLocation;
 public async Task Location(string zip){
    if(string.IsNullOrWhiteSpace(zip))return;
    try{
       await Go("https://www."+host+"/");await Task.Delay(1500);
       await SetLocation(zip);
    }catch(Exception ex){if(Program.Test)Diagnostics.Log("ZIP set: "+Err(ex));}
 }
 async Task<bool> SetLocation(string zip){
       if(await Yes(Block)||await AtZip(zip))return false;
       if(!await Yes("!!document.querySelector('#GLUXZipUpdateInput,#GLUXZipUpdateInput_0')")){
           await Js("(document.querySelector('#nav-global-location-popover-link')||document.querySelector('#glow-ingress-block'))?.click()");
       }
       for(int i=0;i<18;i++){
          await Task.Delay(260);
          if(await Yes("!!document.querySelector('#GLUXZipUpdateInput,#GLUXZipUpdateInput_0')"))break;
          if(await Yes(Block))return false;
       }
       var action=@"(()=>{const zip=ZIP;let x=document.querySelector('#GLUXZipUpdateInput');const a=document.querySelector('#GLUXZipUpdateInput_0'),b=document.querySelector('#GLUXZipUpdateInput_1');const set=(e,v)=>{e.focus();e.value=v;e.dispatchEvent(new Event('input',{bubbles:true}));e.dispatchEvent(new Event('change',{bubbles:true}));};if(x)set(x,zip);else if(a&&b){const digits=zip.replace(/\D/g,'');if(digits.length!==7)return false;set(a,digits.slice(0,3));set(b,digits.slice(3));}else return false;document.querySelector('#GLUXZipUpdate input,#GLUXZipUpdate button,input[aria-labelledby=GLUXZipUpdate-announce]')?.click();return true})()";
       if(Program.Test)Diagnostics.Log("ZIP input found: "+await Yes("!!document.querySelector('#GLUXZipUpdateInput,#GLUXZipUpdateInput_0')"));
       if(await Yes(action.Replace("ZIP",JsonSerializer.Serialize(zip)))){
          await Task.Delay(2250);
          try{await Js("document.querySelector('#GLUXConfirmClose, #GLUXConfirmClose-announce, #GLUXZipConfirmationButton, #GLUXConfirmClose input')?.click()");}catch{}
          await Task.Delay(1800);
          return true;
       }
       return false;
 }
 static readonly string pdp="("+TextFile("pdp.js")+")",content="("+TextFile("content.js")+")",offers="("+TextFile("sellers.js")+")()";
 public async Task<JsonObject> Read(string a,Config cfg,string fixture=null){
    var d=Record(a,cfg);
    JsonObject Check(string reason){d["Buy Box"]="CHECK";d["Check Notes"]=reason;return d;}
    try {
        await Go(d.Val("Amazon URL"),fixture);
        if(fixture==null)await Task.Delay(1250);
        if(await Yes(Block))return Check("Amazon CAPTCHA / human verification");
        if(fixture==null&&cfg.Zip!=""&&!triedProductLocation&&!await AtZip(cfg.Zip)&&await Yes("!!document.querySelector('#productTitle')")){
           triedProductLocation=true;
           bool changed=false;
           try{changed=await SetLocation(cfg.Zip);}catch(Exception ex){if(Program.Test)Diagnostics.Log("Product ZIP: "+Err(ex));}
           if(await Yes(Block))return Check("Amazon CAPTCHA / human verification");
           if(changed){
              await Go(d.Val("Amazon URL"));await Task.Delay(1250);
              if(await Yes(Block))return Check("Amazon CAPTCHA / human verification");
           }
        }
        var actual=(await Js(@"(document.querySelector('input#ASIN,input[name=ASIN]')?.value||document.querySelector('#dp[data-asin]')?.dataset.asin||location.pathname.match(/\/(?:dp|gp\/product)\/([a-z0-9]{10})/i)?.[1]||'').toUpperCase()"))?.ToString()??"";
        if(actual!=a)return Check(actual==""?"ASIN not confirmed":"Redirected to "+actual);
        if(!await Yes("!!document.querySelector('#productTitle')")){
           await Task.Delay(1300);if(await Yes(Block))return Check("Amazon CAPTCHA / human verification");
        }
        void Merge(JsonObject o){if(o==null)throw new Exception("Listing layout not recognised");foreach(var item in o)d[item.Key]=item.Value?.DeepClone();}
        var args="("+JsonSerializer.Serialize(cfg.Active())+")";
        Merge((await Js(pdp+args))?.AsObject());
        if(d.Val("PDP Title")=="")return Check("Product title unavailable");
        if(cfg.Has("Title Length"))d["Title Length"]=d.Val("PDP Title").EnumerateRunes().Count();
        bool zip=cfg.Zip==""||await AtZip(cfg.Zip);

        if(zip&&cfg.Zip!="")d["Delivery ZIP"]=cfg.Zip;
        if(cfg.Zip=="")d["Check Notes"]="No postcode configured; current Amazon delivery location used.";
        bool canBuy=await Yes(@"[...document.querySelectorAll('#add-to-cart-button,#buy-now-button,#add-to-cart-button-ubb')].some(e=>!e.disabled&&e.getClientRects().length>0)");
        bool absent=await Yes(@"/currently unavailable|temporarily out of stock|no featured offers|see all buying options|derzeit nicht verfügbar|actuellement indisponible|attualmente non disponibile|no disponible|não disponível|niet beschikbaar|niedostępny|tillfälligt slut|şu anda mevcut değil|在庫切れ|現在お取り扱い|غير متوفر/i.test([...document.querySelectorAll('#availability,#buybox-see-all-buying-choices,#desktop_buybox')].map(e=>e.innerText).join(' '))");
        string seller=d.Val("Sold by");
        if(!zip)Check("Delivery ZIP unconfirmed. Use Amazon setup if needed.");
        else if(!canBuy&&absent)d["Buy Box"]="No Buy Box";
        else if(canBuy&&seller!="")d["Buy Box"]=cfg.Names().Length==0?"Offer found":cfg.Own(seller)?"Winning":"Not Winning";
        else Check("Seller or active offer not confirmed");
        if(fixture==null&&cfg.Any("A+ Content Status","Brand Story Status","Premium A+ Content Status","Bullet Point Count")){
           await Js(@"(()=>{if(!document.querySelector('#feature-bullets')?.offsetHeight)[...document.querySelectorAll('#voyagerAccordian_feature_div span,#voyagerAccordian_feature_div a,#voyagerAccordion_feature_div button')].find(x=>x.innerText?.trim()==='Top highlights')?.click();document.querySelector('#aplus_feature_div,#aplusBrandStory_feature_div')?.scrollIntoView();})()");
           await Task.Delay(550);
        }
        if(cfg.Any("A+ Content Status","Brand Story Status","Premium A+ Content Status","Bullet Point Count","Main Image Change Status","Image Count","Video Count"))Merge((await Js(content+args))?.AsObject());
        if(!cfg.Has("Competitor Seller Names"))return d;
        if(cfg.Names().Length==0)d["Competitor Seller Names"]="No target seller";
        else if(zip){
            bool more=fixture==null && await Yes(@"(()=>{const el=[...document.querySelectorAll('#aod-ingress-link,#dynamic-aod-ingress-box a,#buybox-see-all-buying-choices a,#olp_feature_div a[href*=offer-listing]')].find(e=>e.getClientRects().length);if(!el)return false;el.click();return true})()");
            if(more)await Task.Delay(1850);
            if(more&&await Yes(Block))return Check("Amazon CAPTCHA / human verification");
            var list=(await Js(offers))?.AsArray();
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void Add(string raw){
              var x=Regex.Split(raw,@"\s+Seller rating is\b|\s+\d(?:\.\d+)? out of 5 stars|\s+\(\d[\d,]* ratings",RegexOptions.IgnoreCase)[0].Trim();
              if(x.Length>0&&!cfg.Own(x))names.Add(x);
            }
            Add(seller);
            if(list!=null)foreach(var x in list[1].AsArray())Add(x.ToString());
            d["Competitor Seller Names"]=names.Count>0?string.Join(" | ",names):more&&(list==null||list[1].AsArray().Count==0)||seller==""?"CHECK":"None visible";
        }
    }catch(TimeoutException){return Check("Page timed out");}catch(Exception ex){return Check(Err(ex));}
    return d;
 }
 public void Dispose(){if(!frame.IsDisposed)frame.Dispose();web.Dispose();}
}
