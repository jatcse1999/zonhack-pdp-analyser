namespace PDP;
static class Approvals {
 const string Root="https://api.clickup.com/api/v2/";
 static string PathFor(string task)=>Root+"task/"+task+"/comment";
 static string Text(JsonNode item)=>item["comment_text"]?.ToString()??string.Concat(item["comment"]?.AsArray().Select(v=>v["text"]?.ToString())??[]);
 public static bool Apply(Job job,JsonNode item,DateTime now){
    if(job.State!="Awaiting"||job.Asked==0)return false;
    var uid=item["user"]?["id"]?.ToString()??"";
    if(uid==""||!job.Approvers.Split(',').Contains(uid))return false;
    if(!long.TryParse(item["date"]?.ToString(),out long when)||when<job.Asked||when>new DateTimeOffset(now).ToUnixTimeMilliseconds()+60000)return false;
    var words=Regex.Split(Text(item).Trim().ToUpperInvariant(),@"\s+");
    if(words.Length<2||words[1]!=job.Code)return false;
    if(words[0]=="RUN"&&words.Length==2){job.State="Approved";job.Ready=now;}
    else if(words[0]=="SKIP"&&words.Length==2)job.State="Skipped";
    else if(words[0]=="DELAY"&&words.Length==3&&int.TryParse(words[2],out int n)&&n>0&&n<=1440){
       job.State="Delayed";job.Ready=now.AddMinutes(n);
    }else return false;
    job.Reason=words[0]+" approved by ClickUp member "+uid;
    return true;
 }
 public static async Task Handle(Project p,Job j,Config c){
    string task=c.TaskKey(),token=c.Secret();
    if(string.IsNullOrEmpty(task)||token=="")throw new Exception("Missed run needs a ClickUp task and token in Connections.");
    if(j.State=="Missed"){
       string allow=p.Approvers;
       if(allow=="")allow=(await Api.Request(Root+"user",token,null,true))["user"]["id"].ToString();
       if(!Regex.IsMatch(allow,@"^\d+(,\d+)*$"))throw new Exception("Invalid ClickUp approver IDs.");
       var question=MessageText.Approval(p,j,c);
       long sent=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
       var result=await Api.Request(PathFor(task),token,new{comment_text=question,notify_all=false},true);
       string comment=result["id"]?.ToString();
       if(!Regex.IsMatch(comment??"",@"^\d+$"))throw new Exception("Approval comment not confirmed.");
       j.State="Awaiting";j.Comment=comment;j.ApprovalTask=task;j.Approvers=allow;
       j.Asked=long.TryParse(result["date"]?.ToString(),out long t)?t:sent;
       p.Log(j.Code+"   Waiting for ClickUp approval");return;
    }
    if(j.State!="Awaiting"||task!=j.ApprovalTask||!Regex.IsMatch(j.Comment,@"^\d+$"))throw new Exception("Approval destination changed. Request approval again.");
    var items=new List<JsonNode>();
    for(int page=0;page<5;page++){
       var prev=items.LastOrDefault();
       string suffix=prev==null?"":"?start="+Uri.EscapeDataString(prev["date"].ToString())+"&start_id="+Uri.EscapeDataString(prev["id"].ToString());
       var list=(await Api.Request(PathFor(task)+suffix,token,null,true))["comments"]?.AsArray();
       if(list==null||list.Count==0)break;
       items.AddRange(list);
       if(list.Count<25||list.Any(n=>n["id"]?.ToString()==j.Comment))break;
    }
    var children=await Api.Request(Root+"comment/"+j.Comment+"/reply",token,null,true);
    var replies=(children["comments"]??children["replies"])?.AsArray();if(replies!=null)items.AddRange(replies);
    foreach(var item in items.OrderBy(x=>x["date"]?.ToString()))if(Apply(j,item,DateTime.UtcNow)){p.Log(j.Code+"   "+j.Reason);return;}
 }
}
