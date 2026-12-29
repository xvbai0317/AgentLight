using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace TaskLight {
static class Events {
    static Regex evt=new Regex(@"^.{0,155}?""type"":""(event_msg|response_item)"",""payload"":\{""type"":""([a-z_]+)""",RegexOptions.Compiled);
    static Regex stamp=new Regex(@"^.{0,8}?""timestamp"":""([^""]{16,40})""",RegexOptions.Compiled);
    public static void Codex(Item x,string l){
        if(!l.StartsWith("{\"timestamp\"",StringComparison.Ordinal))return;
        var m=evt.Match(l);if(!m.Success)return;
        var kind=m.Groups[2].Value;
        DateTime at=Util.Date(stamp.Match(l).Groups[1].Value);if(at==DateTime.MinValue)return;
        switch(kind){
            case "task_started":case "turn_started":x.Set(Stage.Running,at,"已开始新一轮");x.Start=at;return;
            case "turn_aborted":case "task_cancelled":x.Set(Stage.Stopped,at,"本轮已中断");return;
            case "task_complete":case "turn_complete":
                x.Set(Stage.Done,at,"收到本轮结束事件");
                x.ResultTurn=Regex.Match(l.Substring(0,Math.Min(600,l.Length)),@"""turn_id"":""([\w-]+)""").Groups[1].Value;return;
            case "turn_failed":case "task_failed":x.Set(Stage.Error,at,"执行失败");return;
            case "exec_approval_request":case "apply_patch_approval_request":case "request_permissions":
                x.Ask("approval",at,"","需要权限确认");return;
            case "request_user_input":x.Ask("user",at,"","需要回复");return;
            case "approval_resolved":case "request_resolved":x.Answer("approval",at);return;
            case "function_call":
                if(l.IndexOf("request_user_input",0,Math.Min(480,l.Length),StringComparison.Ordinal)<0)return;
                var p=Util.Parse(l).Child("payload");
                if(p.V("name")=="request_user_input_async"||p.V("name")=="request_user_input"){
                    string question=Util.Question(p.V("arguments"));
                    x.Ask(p.V("name").EndsWith("_async")?"user":p.V("call_id"),at,question,"需要回复");
                }return;
            case "function_call_output":
                if(x.State==Stage.Waiting && l.Length<300000)x.Answer(Util.Parse(l).Child("payload").V("call_id"),at);
                return;
            case "item_completed":
                if(x.State==Stage.Waiting){
                    var h=l.Substring(0,Math.Min(450,l.Length));
                    if(h.Contains("\"type\":\"UserMessage\"")||h.Contains("\"type\":\"UserInput\""))x.Answer("user",at);
                    if(h.Contains("\"type\":\"CommandExecution\"")||h.Contains("\"type\":\"FileChange\""))x.Answer("approval",at);
                }break;
            case "message":
                if(x.State==Stage.Waiting && l.Substring(0,Math.Min(330,l.Length)).Contains("\"role\":\"user\""))x.Answer("user",at);
                break;
            case "token_count":case "custom_tool_call":case "custom_tool_call_output":break;
            default:return;
        }
        if(x.At==DateTime.MinValue && kind=="token_count")x.Set(Stage.Running,at,"收到本轮活动事件");
        if(x.State==Stage.Running && at>x.At)x.At=at;
    }
    public static void Dsh(Item x,string l){
        if(!l.StartsWith("{\"type\":\"",StringComparison.Ordinal))return;
        int end=l.IndexOf('"',9);if(end<10)return;
        var kind=l.Substring(9,end-9);
        if(kind!="turn/start" && kind!="turn/end" && kind!="session/title" && kind!="tool/call" && kind!="tool/result" && kind!="approval/asked" && kind!="approval/decided" && kind!="step/start" && kind!="step/end" && kind!="assistant/message" && kind!="todo/write")return;
        if((kind=="tool/result" && x.State!=Stage.Waiting)||kind=="assistant/message"||l.Length>262144){
            var m=Regex.Match(l.Substring(0,Math.Min(135,l.Length)),@"""time"":(\d+)");
            if(x.State==Stage.Running && m.Success)x.At=Util.Date(m.Groups[1].Value);return;
        }
        var o=Util.Parse(l);var d=o.Child("data");DateTime at=Util.Date(o.V("time"));
        switch(kind){
            case "session/title":x.Title=Util.Clean(d.V("title"));return;
            case "turn/start":x.Set(Stage.Running,at,"收到开始事件");x.Start=at;return;
            case "turn/end":
                var result=Item.Classify(Util.Fallback(d.Child("reason").V("kind"),d.V("reason")));
                x.Set(result,at,result==Stage.Done?"收到本轮结束事件":result==Stage.Error?"本轮执行失败":"本轮已中断或原因未明");return;
            case "approval/asked":x.Ask(d.V("id"),at,"","等待授权 · "+Util.Clean(d.V("toolName"),28));return;
            case "approval/decided":x.Answer(d.V("id"),at);return;
            case "tool/call":
                if(Regex.IsMatch(d.V("name"),@"^(ask_user(?:_question)?|request_user_input|AskUserQuestion|askuser)$",RegexOptions.IgnoreCase)){
                    x.Ask(d.V("callId"),at,Util.Question(d.V("arguments")),"需要回复");return;
                }break;
            case "tool/result":x.Answer(d.Child("message").V("toolCallId"),at);break;
            case "todo/write":
                object value;
                if(d!=null && d.TryGetValue("todos",out value) && value is System.Collections.IList && x.State==Stage.Running){
                    var todos=((System.Collections.IList)value).Cast<object>().ToArray();
                    int done=todos.Count(v=>(v as Dictionary<string,object>).V("status")=="completed");
                    if(todos.Length>0)x.Hint="已完成 "+done+" / "+todos.Length+" 步";
                }break;
        }
        if(x.State==Stage.Running && at>x.At)x.At=at;
    }
    public static void Trae(Dictionary<string,Item> all,string l,string variant,Action<Item,string> link=null){
        int start=l.IndexOf('{');if(start<32 || start>240 || l.Length>64000)return;
        var h=l.Substring(0,start);
        bool realtime=h.Contains("Handle event: session_updated")||h.Contains("RealtimeEventService] Session updated:")||h.Contains("[Realtime] event: session_updated");
        bool trace=h.Contains("SessionStatusTrace] Session status changed:");
        bool ask=h.Contains("[NotificationPort] Waiting confirm detected")||h.Contains("[NotificationPort] Sending waiting notification");
        bool plan=h.Contains("[PlanItemHandler] New plan item created");
        bool begin=h.Contains("[StreamDomainService] Stream started");
        bool end=h.Contains("[DoneHandler] Stream done event received")||h.Contains("[NotificationPort] Stream stopped, cleaning up");
        bool refs=h.Contains("[MetadataHandler] received metadata") && l.Contains("\"references\":[");
        if(!trace && !realtime && !ask && !plan && !begin && !end && !refs)return;
        var o=refs?null:Util.Parse(l.Substring(start));
        string sid=refs?Regex.Match(l.Substring(start,Math.Min(220,l.Length-start)),@"""sessionId""\s*:\s*""([\w-]{1,90})""").Groups[1].Value:o.V(realtime?"chat_session_id":"sessionId");
        if(sid=="")return;
        var key=variant+"/"+sid;Item x;
        if(!all.TryGetValue(key,out x))all[key]=x=new Item("TRAE",key);
        if(refs){if(link!=null)link(x,l);return;}
        DateTime at=Util.Date(l.Substring(0,29));
        if(realtime){
            if(o.V("user_id")!="")x.Account=o.V("user_id");
            if(o.ContainsKey("is_unread") && at>=x.ReceiptAt && at>=x.Start){
                bool unread;
                string flag=o.V("is_unread");
                if(flag=="0" || flag=="1")flag=flag=="1"?"true":"false";
                if(bool.TryParse(flag,out unread)){x.NativeUnread=unread;x.ReceiptAt=at;}
            }
            if(!String.IsNullOrWhiteSpace(o.V("title")))x.Title=Util.Clean(o.V("title"));
            DateTime updated=Util.Date(o.V("updated_at"));
            // Remote clocks can be ahead of the renderer, hiding the next local event.
            if(updated!=DateTime.MinValue && updated<at)at=updated;
        }
        if(at<x.At || at==DateTime.MinValue)return;
        if(begin){
            if(x.State!=Stage.Waiting){x.Start=at;x.Set(Stage.Running,at,"正在生成回复");}
            return;
        }
        if(end){
            string state=Util.Fallback(o.V("status"),o.V("stopType"));
            if(state=="cancel"||state=="canceled"||state=="cancelled"||state=="aborted")x.Set(Stage.Stopped,at,"本轮已停止");
            else if(state=="completed")x.Set(Stage.Done,at,"收到本轮结束事件");
            else if(state=="failed"||state=="error")x.Set(Stage.Error,at,"本轮执行失败");
            return;
        }
        if(plan){if(x.State==Stage.Running)x.At=at;return;}
        if(ask){x.Set(Stage.Waiting,at,"等待你确认选项");return;}
        var source=o.V("source");
        // core.set records the initial list as well as real changes. Never notify from a list refresh.
        if(trace && source=="core.set" && o.V("prevStatus")=="")return;
        switch(o.V(trace?"nextStatus":"status")){
            case "3":if(x.State!=Stage.Running && x.State!=Stage.Waiting)x.Start=at;x.Set(Stage.Running,at,"收到执行状态");break;
            case "4":x.Set(Stage.Stopped,at,"本轮已停止");break;
            case "5":
                // After a cancelled stream TRAE sends a 4 -> 9 -> 5 list refresh.
                // A new turn has its own start; a refresh alone cannot undo a cancel.
                if((x.State==Stage.Stopped||x.State==Stage.Error) && source!="sse.done")break;
                if(x.State!=Stage.Done)x.Set(Stage.Done,at,"收到本轮结束状态");break;
            case "6":x.Set(Stage.Error,at,"本轮执行失败");break;
            case "8":x.Set(Stage.Waiting,at,"等待你确认选项");break;
            case "10":x.Set(Stage.Unclear,at,"正在停止");break;
        }
    }
}
class Snapshot {
    public int TraeProfiles;
    public List<Item> Items=new List<Item>();
    public Dictionary<string,string> Notices=new Dictionary<string,string>();
    public List<AppWindow> Windows=new List<AppWindow>();
}
partial class Reader {
    Dictionary<string,Tail> cursors=new Dictionary<string,Tail>(StringComparer.OrdinalIgnoreCase);
    Dictionary<string,Item> trae=new Dictionary<string,Item>();
    TraeInstances instances=new TraeInstances();
    string lastTraeWindows="";
    Dictionary<string,List<Item>> last=new Dictionary<string,List<Item>>();
    DateTime discover;string[] logs=new string[0],dshFiles=new string[0];string[] disabled;
    readonly string[] watched;
    public Reader(string[] muted=null,string[] added=null){
        watched=Agents.Monitored(added??new string[0]);
        disabled=Agents.Excluded(added??new string[0],muted??new string[0]);
    }
    Tail Get(string key){
        Tail f;
        if(!cursors.TryGetValue(key,out f))cursors[key]=f=new Tail();
        return f;
    }
    public static bool Fresh(Item x){
        return x.At>DateTime.UtcNow.AddHours(x.State==Stage.Waiting?-48:-24) && x.At<DateTime.UtcNow.AddMinutes(3);
    }
    public Snapshot Scan(List<AppWindow> buttons=null) {
        var snap=new Snapshot();snap.Windows=Desktop.Windows(disabled);
        bool refresh=DateTime.UtcNow>=discover;
        if(refresh){
            discover=DateTime.UtcNow.AddSeconds(12);
            foreach(var key in cursors.Keys.ToList())if(cursors[key].Modified<DateTime.UtcNow.AddDays(-3))cursors.Remove(key);
            foreach(var k in trae.Keys.ToList())if(trae[k].At<DateTime.UtcNow.AddDays(-3))trae.Remove(k);
        }
        foreach(var name in watched){
            if(disabled.Contains(name)){snap.Notices[name]="已暂停";continue;}
            List<Item> rows=new List<Item>();
            try{
                switch(name){
                    case "Codex":ReadCodex(rows);break;
                    case "TRAE":ReadTrae(rows,refresh,snap);break;
                    case "DSH":ReadDsh(rows,refresh);dshVisits.Sync(rows);break;
                    case "WorkBuddy":ReadBuddy(rows);break;
                    case Agents.Gravity:ReadGravity(rows);break;
                    case Agents.Raccoon:ReadRaccoon(rows);break;
                    case Agents.Cursor:ReadCursor(rows,refresh);break;
                    case Agents.Claude:ReadProjectLogs(name,Path.Combine(Agents.ClaudeHome,"projects"),rows,refresh);ClaudeSessions(rows);break;
                    case Agents.Gemini:ReadProjectLogs(name,Agents.GeminiHome,rows,refresh);break;
                }
                snap.Notices[name]=(name=="TRAE" && instances.Incomplete)?"部分实例待核实":"正常";last[name]=rows;
            }catch(Exception e){
                snap.Notices[name]=e is DirectoryNotFoundException?"未找到记录":e is DllNotFoundException?"缺少组件":e is InvalidDataException?"格式待核实":"暂时不可读";
                if(last.ContainsKey(name))rows=last[name].Select(i=>i.Copy()).ToList();
                foreach(var r in rows){r.State=Stage.Unclear;r.Hint="暂时无法读取新状态";}
            }
            foreach(var x in rows.Where(Fresh)){
                var y=x.Copy();
                if(y.State==Stage.Running && y.At<DateTime.UtcNow.AddMinutes(-20)){
                    y.State=Stage.Unclear;y.Hint="超过 20 分钟没有进度信号";
                }
                snap.Items.Add(y);
            }
        }
        if(buttons!=null)foreach(var w in buttons){
            if(disabled.Contains(w.App)|| !snap.Windows.Any(o=>o.Hwnd==w.Hwnd))continue;
            var candidates=snap.Items.Where(x=>x.App==w.App && (w.App!="TRAE" || ((x.TargetPid==0 || x.TargetPid==w.Pid) && (x.Window==IntPtr.Zero || x.Window==w.Hwnd))) && (x.State==Stage.Running||x.State==Stage.Waiting||x.State==Stage.Unclear)).ToList();
            var active=candidates.FirstOrDefault(x=>x.Window==w.Hwnd)??candidates.FirstOrDefault(x=>Desktop.Matches(w,x));
            if(active==null)active=candidates.FirstOrDefault(x=>x.State==Stage.Waiting);
            if(active==null && candidates.Count==1 && snap.Windows.Count(o=>o.App==w.App)==1)active=candidates[0];
            if(active==null){
                active=new Item(w.App,"dialog-"+w.Hwnd){Title="窗口中有待确认的选项",At=w.Seen};snap.Items.Add(active);
            }
            if(active.State!=Stage.Waiting){active.State=Stage.Waiting;active.At=w.Seen;active.Hint="窗口检测到授权或选择按钮";}
            active.Window=w.Hwnd;
        }
        try{snap.Items.AddRange(Extra.Read());}catch(IOException){}catch(UnauthorizedAccessException){}
        snap.Items=snap.Items.GroupBy(x=>x.Key).Select(g=>g.OrderByDescending(x=>x.At).First()).OrderBy(x=>x.State==Stage.Stopped?Stage.Done:x.State).ThenByDescending(x=>x.At).ToList();
        return snap;
    }
    static string DbPath(string folder,string db){
        string path=Path.Combine(Util.Home,folder,db);
        if(!File.Exists(path))throw new DirectoryNotFoundException();return path;
    }
    void ReadCodex(List<Item> rows){
        var file=DbPath(".codex","state_5.sqlite");
        const string columns="SELECT t.id,t.rollout_path,substr(coalesce(nullif(t.name,''),t.title),1,130)";
        const string tail=@" WHERE t.archived=0 AND coalesce(t.thread_source,'user')='user' AND t.source NOT LIKE '%subagent%'
 AND t.updated_at>=strftime('%s','now','-3 days') ORDER BY t.updated_at DESC LIMIT 100";
        List<string[]> result;
        try{result=LocalDb.Query(file,columns+",r.first_unread_turn,r.last_published_turn FROM threads t LEFT JOIN thread_read_receipts r ON t.id=r.thread_id"+tail);}
        catch(InvalidDataException){result=LocalDb.Query(file,columns+" FROM threads t"+tail);}
        string root=Path.GetFullPath(Path.Combine(Util.Home,".codex","sessions"))+Path.DirectorySeparatorChar;
        foreach(var r in result){
            string path=r[1];if(path.StartsWith(@"\\?\"))path=path.Substring(4);
            if(!Path.GetFullPath(path).StartsWith(root,StringComparison.OrdinalIgnoreCase)||!path.EndsWith(".jsonl"))continue;
            var f=new FileInfo(path);if(!f.Exists)continue;
            var c=Get(path);
            c.Read(f,false,l=>{try{Events.Codex(c.Card,l);}catch(ArgumentException){}catch(InvalidOperationException){}},()=>c.Card=new Item("Codex",r[0]));
            if(c.Card!=null && c.Card.At!=DateTime.MinValue){
                var row=c.Card.Copy();row.Title=Util.Clean(r[2]);
                if(r.Length>=5 && row.State==Stage.Done && row.ResultTurn!="" && r[4]==row.ResultTurn)row.NativeUnread=r[3]!="";
                rows.Add(row);
            }
        }
    }
    readonly DshVisits dshVisits=new DshVisits();
    void ReadDsh(List<Item> rows,bool refresh){
        string root=Path.Combine(Util.Home,".dsh","sessions");
        if(!Directory.Exists(root))throw new DirectoryNotFoundException();
        if(refresh || dshFiles.Length==0){
            var list=new List<string>();
            foreach(var proj in Directory.GetDirectories(root)){
                foreach(var dir in Directory.GetDirectories(proj,"session-*")){
                    string p=Path.Combine(dir,"session.v4.jsonl.zstd");
                    if(File.Exists(p))list.Add(p);
                }
            }
            dshFiles=list.OrderByDescending(File.GetLastWriteTimeUtc).Take(120).ToArray();
        }
        foreach(var p in dshFiles){
            var f=new FileInfo(p);if(!f.Exists || f.LastWriteTimeUtc<DateTime.UtcNow.AddDays(-3))continue;
            var c=Get(p);
            c.Read(f,true,l=>{try{Events.Dsh(c.Card,l);}catch(ArgumentException){}catch(InvalidOperationException){}},()=>c.Card=new Item("DSH",f.Directory.Name));
            if(c.Card!=null && c.Card.At!=DateTime.MinValue)rows.Add(c.Card.Copy());
        }
    }
    void ReadTrae(List<Item> rows,bool refresh,Snapshot snap){
        string current=string.Join(",",snap.Windows.Where(w=>w.App=="TRAE").Select(w=>w.Pid+"-"+w.Hwnd).OrderBy(s=>s));
        if(refresh || logs.Length==0 || current!=lastTraeWindows){
            lastTraeWindows=current;
            var list=new List<string>();bool any=false;
            foreach(string folder in instances.Discover(snap.Windows)){
                string root=Path.Combine(folder,"logs");if(!Directory.Exists(root))continue;
                any=true;
                try{
                foreach(var run in Directory.GetDirectories(root,"20*T*").OrderByDescending(s=>s).Take(4)){
                    foreach(var window in Directory.GetDirectories(run,"window*"))
                        list.AddRange(Directory.GetFiles(window,"renderer*.log").Where(p=>File.GetLastWriteTimeUtc(p)>DateTime.UtcNow.AddDays(-3)));
                }
                }catch(IOException){instances.Incomplete=true;}catch(UnauthorizedAccessException){instances.Incomplete=true;}
            }
            if(!any)throw new DirectoryNotFoundException();
            logs=list.OrderBy(File.GetLastWriteTimeUtc).ToArray();
        }
        snap.TraeProfiles=instances.Added;
        foreach(var p in logs){
            var f=new FileInfo(p);var variant=f.Directory.Parent.Parent.Parent.FullName.ToUpperInvariant();
            Action<Item,string> bind=(item,line)=>instances.Bind(item,variant,snap.Windows,line);
            try{
                Get(p).Read(f,false,l=>{try{Events.Trae(trae,l,variant,bind);}catch(ArgumentException){}catch(InvalidOperationException){}},()=>{});
            }catch(IOException){instances.Incomplete=true;}catch(UnauthorizedAccessException){instances.Incomplete=true;}
        }
        if(logs.Length==0 && !trae.Any())throw new DirectoryNotFoundException();
        foreach(var x in trae.Values.Where(Fresh)){
            var copy=x.Copy();
            instances.Bind(copy,x.Id.Substring(0,x.Id.LastIndexOf('/')),snap.Windows,null);
            rows.Add(copy);
        }
    }
    void ReadBuddy(List<Item> rows){
        var file=DbPath(".workbuddy-ai","workbuddy.db");
        const string select="SELECT id,substr(coalesce(nullif(custom_title,''),title),1,130),status,coalesce(last_activity_at,updated_at)";
        const string tail=" FROM sessions WHERE deleted_at IS NULL ORDER BY coalesce(last_activity_at,updated_at) DESC LIMIT 100";
        List<string[]> result;
        try{result=LocalDb.Query(file,select+",unread"+tail);}
        catch(InvalidDataException){result=LocalDb.Query(file,select+tail);}
        foreach(var r in result){
            var x=new Item("WorkBuddy",r[0]){Title=Util.Clean(r[1])};
            if(r.Length>4 && (r[4]=="1"||r[4]=="0"))x.NativeUnread=r[4]=="1";
            x.Set(Item.Classify(r[2]),Util.Date(r[3]),"本地会话状态 · "+Util.Clean(r[2],24));rows.Add(x);
        }
    }
}
}
