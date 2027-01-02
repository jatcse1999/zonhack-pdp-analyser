using static PDP.Theme;
using static PDP.FieldsUI;
using static PDP.ScheduleEditor;
namespace PDP;
sealed class EditProject:Form{
 public Project Value;
 readonly Label error;
 internal ScheduleEditor Schedule;
 public bool RunAfterSave;
 public EditProject(Vault db,Project source,bool isNew=false,bool canRun=true){
    Base(this,"ZonHack   /   "+(isNew?"New project":"Edit project"),1020,664);
    FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;StartPosition=FormStartPosition.CenterParent;
    Value=source.Copy();Value.Revision=source.Revision;Value.C=db.Pc.Credentials(source);
    var p=Value;
    if(isNew){p.C.Notify=true;p.C.SaveRuns=true;p.ChangesOnly=false;}
    var l=Section(this,isNew?"New project":"Project settings","brief",16,16,440,566);
    Schedule=new ScheduleEditor(this,p);var r=Schedule.Root;
    var logo=Act(l,p.Logo==""?"Add logo":"Logo set","image",302,12,119,34,()=>{});
    logo.Click+=(_,_)=>{
       using var d=new OpenFileDialog{Filter="Logo|*.png;*.jpg;*.jpeg"};
       if(d.ShowDialog()!=DialogResult.OK)return;
       try{
         using var src=Image.FromFile(d.FileName);using var thumb=new Bitmap(src,64,64);
         using var stream=new MemoryStream();thumb.Save(stream,System.Drawing.Imaging.ImageFormat.Png);p.Logo=Convert.ToBase64String(stream.ToArray());logo.Text="Logo set";
       }catch(Exception ex){error.Text=Err(ex);}
    };
    Caption(l,"Project name",19,55,190);Caption(l,"Seller names",226,55,193);
    var name=Input(l,"Project name",isNew?"":p.Name,"Brand or client",18,79,196,"brief");name.MaxLength=60;
    var seller=Input(l,"Target seller names",p.C.Seller,"Comma separated",225,79,197,"user");
    Caption(l,"Marketplaces",19,126,190);var zipLabel=Caption(l,p.C.Market+" postal code",226,126,196);
    var zip=Input(l,"Postal code",p.C.Zip,MarketCatalog.Get(p.C.Market).Postcode,225,149,197,"pin");
    var markets=Act(l,(p.Markets().Count>3?p.Markets().Count+" markets":p.MarketLabel()),"globe",18,149,196,40,()=>{});
    markets.AccessibleName="Select project marketplaces";
    var drafts=p.Markets().Keys.ToDictionary(m=>m,m=>p.Products(m).Text());
    string activeMarket=p.C.Market;bool loadingMarkets=false;
    var marketOrder=p.Markets().Keys.ToList();
    var asinMarket=Choice(l,"ASIN marketplace",18,202,153,"",33);
    asinMarket.Items.AddRange(marketOrder.Select(m=>m+" · ASIN + SKU").ToArray());
    asinMarket.SelectedIndex=marketOrder.IndexOf(activeMarket);
    var ids=Input(l,"ASIN list",drafts.GetValueOrDefault(activeMarket,""),"ASIN [Tab] SKU, one pair per line",18,244,404,"",130,true);
    var counter=L(l,"",18,376,403,26,9.2f,false,Slate);
    void Count(){var a=SkuInput.Read(ids.Text);counter.Text=$"{a.ids.Count} unique     /     {a.duplicates} repeated     /     {a.bad.Count} invalid";counter.ForeColor=a.bad.Count>0?Rust:Slate;}
    ids.TextChanged+=(_,_)=>Count();Count();
    void KeepDraft()=>drafts[activeMarket]=ids.Text;
    asinMarket.SelectedIndexChanged+=(_,_)=>{
       if(loadingMarkets||asinMarket.SelectedIndex<0)return;
       KeepDraft();activeMarket=marketOrder[asinMarket.SelectedIndex];ids.Text=drafts.GetValueOrDefault(activeMarket,"");
    };
    markets.Click+=(_,_)=>{
       KeepDraft();var selected=p.Markets();
       if(selected.ContainsKey(p.C.Market))selected[p.C.Market]=zip.Text.Trim().ToUpperInvariant();
       using var pick=new MarketplacePicker(selected);
       if(pick.ShowDialog(this)!=DialogResult.OK)return;
       if(p.LegacyReportMarket=="")p.LegacyReportMarket=p.C.Market;
       if(p.PriorMarket=="")p.PriorMarket=p.C.Market;
       p.Marketplaces=pick.Value;
       if(!p.Marketplaces.ContainsKey(p.C.Market))p.C.Market=p.Marketplaces.Keys.First();
       p.C.Zip=p.Marketplaces[p.C.Market];zip.Text=p.C.Zip;markets.Text=p.Markets().Count>3?p.Markets().Count+" markets":p.MarketLabel();zipLabel.Text=p.C.Market+" postal code";
       foreach(string m in p.Marketplaces.Keys)if(!drafts.ContainsKey(m))drafts[m]="";
       loadingMarkets=true;marketOrder=p.Marketplaces.Keys.ToList();asinMarket.Items.Clear();asinMarket.Items.AddRange(marketOrder.Select(m=>m+" · ASIN + SKU").ToArray());
       if(!marketOrder.Contains(activeMarket))activeMarket=p.C.Market;
       asinMarket.SelectedIndex=marketOrder.IndexOf(activeMarket);loadingMarkets=false;ids.Text=drafts[activeMarket];
       zip.PlaceholderText=MarketCatalog.Get(p.C.Market).Postcode;
    };
    void Append(string s){if(!string.IsNullOrWhiteSpace(s))ids.AppendText((ids.TextLength==0?"":"\r\n")+s.Trim());}
    Act(l,"Paste","paste",181,202,102,33,()=>{if(Clipboard.ContainsText())Append(Clipboard.GetText());});
    Act(l,"Import file","import",292,202,130,33,()=>{
       using var f=new OpenFileDialog{Filter="ASIN lists|*.txt;*.csv;*.tsv"};
       if(f.ShowDialog()==DialogResult.OK)try{Append(SkuInput.ImportFile(f.FileName));}catch(Exception ex){error.Text=Err(ex);}
    });
    var col=Act(l,"Columns  "+p.C.Active().Length,"columns",18,411,122,38,()=>{});
    col.Click+=(_,_)=>{using var pick=new ColumnPicker(p.C);if(pick.ShowDialog(this)==DialogResult.OK){p.C.Columns=pick.Selected;p.C.IncludeSync=pick.ShowSync;col.Text="Columns  "+p.C.Active().Length;}};
    Act(l,"Messages","mail",148,411,126,38,()=>{
       using var form=new MessageEditor(p);if(form.ShowDialog(this)==DialogResult.OK){p.C.ReportTemplate=form.Value.ReportTemplate;p.C.ApprovalTemplate=form.Value.ApprovalTemplate;}
    });
    var strip=Tint(l,18,507,404,41,false);
    var detail=L(strip,"",10,1,381,38,9.2f,false,Slate);
    void Info()=>detail.Text="Sheets  "+(p.C.Sheet==""?"Off":"Linked")+"     /     ClickUp  "+(p.C.TaskId==""?"No task":"Task set")+"     /     Reports  "+(p.C.Notify?"On":"Off");
    Info();
    Act(l,"Connections","settings",282,411,140,38,()=>{using var setup=new Connections(p.C,p.Name);if(setup.ShowDialog(this)==DialogResult.OK){p.C=setup.Value;Info();}},"soft");
    var changes=Switch(l,"Only changes or CHECK results",p.ChangesOnly,18,459,267,36);
    Act(l,"Alert rules","settings",292,460,130,34,()=>{
       using var f=new Form();Base(f,"Change alerts   /   "+p.Name,440,436);f.StartPosition=FormStartPosition.CenterParent;
       L(f,"Include changes in the selected fields",17,12,400,32,12,true);
       string[] fields=Project.ChangeFields;
       var checks=new CheckedListBox{Bounds=new(18,53,404,236),CheckOnClick=true,Font=F(11)};
       f.Controls.Add(checks);
       foreach(string k in fields)checks.Items.Add(k=="_image"?"Main image":k,p.WatchesAll||p.Watch.Contains(k));
       L(f,"Also enable the relevant report columns. The first observation establishes a baseline. Missed-run approvals are independent.",17,294,404,77,9,false,Slate);
       B(f,"Save rules",266,378,156,40,(_,_)=>{p.Watch=checks.CheckedIndices.Cast<int>().Select(i=>fields[i]).ToArray();f.Close();},true);
       f.ShowDialog(this);
    });

    Caption(r,"ClickUp approver IDs",19,442,236);
    L(r,"Optional",406,442,103,22,9,false,Slate).TextAlign=ContentAlignment.MiddleRight;
    var allow=Input(r,"ClickUp approver IDs",p.Approvers,"Leave blank for the token owner only",18,466,496,"user");
    L(r,"Missed runs wait for approval. Set the task and token in Connections.",18,511,496,38,9.4f,false,Slate);
    var footer=Card(this,0,596,1020,68);
    error=L(footer,"",18,4,539,59,9.5f,true,Rust);
    CancelButton=Act(footer,"Cancel","",570,13,104,42,()=>DialogResult=DialogResult.Cancel);
    var run=Act(footer,"Save and run","play",685,13,153,42,()=>Save(true),"soft");
    run.Enabled=canRun&&(isNew||source.Owner==db.Pc.Id)&&source.CanQueue();
    Act(footer,"Save project","save",849,13,155,42,()=>Save(false),"primary");
    void Save(bool runNow){
       try{
         KeepDraft();var items=SkuInput.Read(ids.Text);p.Name=name.Text.Trim();p.C.Seller=seller.Text.Trim();p.C.Zip=zip.Text.Trim().ToUpperInvariant();if(p.Marketplaces.Count>0)p.Marketplaces[p.C.Market]=p.C.Zip;
         if(p.Name==""||db.Projects.Any(x=>x.Id!=p.Id&&x.Name.Equals(p.Name,StringComparison.OrdinalIgnoreCase)))ErrorAt(name,"Choose a unique project name.");
         if(items.bad.Count>0)ErrorAt(ids,"Invalid ASINs: "+string.Join(", ",items.bad.Take(4)));
         if(!MarketplacePicker.Valid(p.C.Market,p.C.Zip))ErrorAt(zip,"Check the delivery postal code for "+p.C.Market+".");
         var lists=new Dictionary<string,MarketProducts>();
         foreach(string m in p.Markets().Keys){
            var parsed=SkuInput.Read(drafts.GetValueOrDefault(m,""));
            if(parsed.bad.Count>0)throw new Exception(m+": Invalid ASIN/SKU entries: "+string.Join(", ",parsed.bad.Take(3)));
            if((runNow||Schedule.Enabled)&&parsed.ids.Count==0)throw new Exception("Add at least one ASIN for "+m+" or deselect that marketplace.");
            lists[m]=new(){Items=parsed.ids.ToArray(),Skus=parsed.skus};
         }
         if(p.C.Sheet!=""&&db.Projects.Any(x=>x.Id!=p.Id&&x.C.Sheet!=""&&x.C.SheetId()==p.C.SheetId()))throw new Exception("Use a separate report sheet per project.");
         if(p.C.Sheet!=""&&db.Pc.Sheet!=""&&p.C.SheetId()==new Config{Sheet=db.Pc.Sheet}.SheetId())throw new Exception("The sync file cannot also be a report sheet.");
         p.MarketLists=lists;p.Items=lists.Values.SelectMany(v=>v.Items).Distinct().ToArray();p.C.Skus=new(lists[p.C.Market].Skus);Schedule.Apply(p);p.ChangesOnly=changes.Checked;
         p.Approvers=string.Join(",",Regex.Split(allow.Text.Trim(),@"[\s,]+").Where(t=>t!="").Distinct());
         if(p.Approvers!=""&&!Regex.IsMatch(p.Approvers,@"^\d+(,\d+)*$"))ErrorAt(allow,"Use numeric ClickUp member IDs.");
         if(isNew||p.Enabled!=source.Enabled||p.Zone!=source.Zone||p.Days!=source.Days||p.Times!=source.Times)p.Cursor=DateTime.UtcNow;
         foreach(var (m,z) in p.Markets())if(!MarketplacePicker.Valid(m,z))throw new Exception("Check the delivery postal code for "+m+".");
         foreach(var job in p.Jobs.Where(x=>x.State=="Awaiting"))if(p.C.TaskId!=source.C.TaskId||source.Approvers!=p.Approvers)job.Wait("Approval settings changed");
         RunAfterSave=runNow;DialogResult=DialogResult.OK;
       }catch(Exception ex){error.Text=Err(ex);}
    }
 }
}
