using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Diagnostics;

namespace TaskLight {
static class Agents {
    public const string Gravity="Antigravity",Raccoon="小浣熊",Claude="Claude Code",Cursor="Cursor",Gemini="Gemini CLI";
    public static readonly string[] All={"Codex","TRAE","DSH","WorkBuddy",Gravity,Raccoon,Claude,Cursor,Gemini};
    public static readonly string[] Details={"线程索引与会话事件","本地会话状态与确认事件","压缩会话与审批事件","本地会话状态表","会话摘要与运行状态","本地聊天索引和 Agent 运行日志","项目会话和交互请求","会话索引和轮次记录","本机 CLI 聊天记录"};
    public static string Info(string name){int i=Array.IndexOf(All,name);return i<0?"本地状态上报":Details[i];}
    static bool Shortcut(params string[] names){
#if !FIXTURES
        foreach(var loc in new[]{Environment.SpecialFolder.CommonPrograms,Environment.SpecialFolder.Programs,Environment.SpecialFolder.DesktopDirectory}){
            string dir=Environment.GetFolderPath(loc);if(string.IsNullOrEmpty(dir))continue;
            foreach(var name in names)if(File.Exists(Path.Combine(dir,name+".lnk"))||File.Exists(Path.Combine(dir,name,name+".lnk")))return true;
        }
#endif
        return false;
    }
    public static string Dir(string variable,string fallback){
        string v=Environment.GetEnvironmentVariable(variable);
        try{if(!String.IsNullOrWhiteSpace(v) && Regex.IsMatch(v,@"^[A-Za-z]:[\\/]") && new DriveInfo(v.Substring(0,1)).DriveType==DriveType.Fixed)return Path.GetFullPath(v);}
        catch{}return Path.Combine(Util.Home,fallback);
    }
#if FIXTURES
    public static readonly string ClaudeHome=Path.Combine(Util.Home,".claude");
#else
    public static readonly string ClaudeHome=Dir("CLAUDE_CONFIG_DIR",".claude");
#endif
    public static readonly string CursorHome=Path.Combine(Util.Home,".cursor");
    public static readonly string CursorDb=Path.Combine(Util.Roam,@"Cursor\User\globalStorage\state.vscdb");
    public static readonly string RaccoonHome=Path.Combine(Util.Home,".office-raccoon");
    public static readonly string RaccoonDb=Path.Combine(RaccoonHome,@"user-data\local-chat.sqlite3");
    public static readonly string RaccoonLog=Path.Combine(RaccoonHome,@"agent\logs\box-agent.log");
    public static readonly string[] GravityHomes=new[]{Path.Combine(Util.Home,@".gemini\antigravity"),Path.Combine(Util.Home,@".gemini\antigravity-cli")};
    public static readonly string GeminiHome=Path.Combine(Util.Home,@".gemini\tmp");
    // Discovery is deliberately limited to process names, installed executables and known data locations.
    // It never opens a session file, looks at window captions or reads a tool's settings.
    public static string[] Detect(){
        var result=new List<string>();
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
#if FIXTURES
        string programs=Path.Combine(Util.Home,"Programs");
#else
        foreach(var p in Process.GetProcesses())using(p){try{names.Add(p.ProcessName);}catch{}}
        string programs=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs");
#endif
        if(names.Contains("Codex") || File.Exists(Path.Combine(Util.Home,@".codex\state_5.sqlite")) ||
           Directory.Exists(Path.Combine(Util.Home,@".codex\sessions")) || File.Exists(Path.Combine(Util.Roam,@"npm\codex.cmd")) ||
           File.Exists(Path.Combine(programs,@"Codex\Codex.exe")) || Shortcut("Codex"))result.Add("Codex");
        if(TraeInstances.DefaultNames.Any(n=>names.Contains(n) || Directory.Exists(Path.Combine(Util.Roam,n,"logs")) ||
           Directory.Exists(Path.Combine(Util.Roam,n,"User")) || File.Exists(Path.Combine(programs,n,n+".exe"))) ||
           Shortcut(TraeInstances.DefaultNames))result.Add("TRAE");
        if(names.Contains("DeepSeek Harness") || names.Contains("dsh") || names.Contains("dsh-desktop") ||
           Directory.Exists(Path.Combine(Util.Home,@".dsh\sessions")) || Directory.Exists(Path.Combine(Util.Roam,@"@deepseek-ai\dsh-desktop")) ||
           Shortcut("DeepSeek Harness","DSH"))result.Add("DSH");
        if(names.Contains("WorkBuddy") || names.Contains("workbuddyai-app") || names.Contains("workbuddy-app") || names.Contains("WorkBuddy AI") ||
           File.Exists(Path.Combine(Util.Home,@".workbuddy-ai\workbuddy.db")) || Directory.Exists(Path.Combine(Util.Roam,"WorkBuddy AI")) ||
           Shortcut("WorkBuddy","WorkBuddy AI"))result.Add("WorkBuddy");
        if(names.Contains("Antigravity") || GravityHomes.Any(g=>Directory.Exists(Path.Combine(g,"conversations")) || File.Exists(Path.Combine(g,"conversation_summaries.db"))) ||
           File.Exists(Path.Combine(programs,@"antigravity\Antigravity.exe")) || Shortcut("Antigravity"))result.Add(Gravity);
        if(names.Contains("商汤小浣熊")||names.Contains("office-raccoon")||File.Exists(RaccoonDb)||File.Exists(RaccoonLog)||Directory.Exists(Path.Combine(RaccoonHome,"agent"))||Shortcut("商汤小浣熊","办公小浣熊"))result.Add(Raccoon);
        if(names.Contains("claude")||Directory.Exists(Path.Combine(ClaudeHome,"projects"))||File.Exists(Path.Combine(Util.Home,@".local\bin\claude.exe")) ||
           File.Exists(Path.Combine(Util.Roam,@"npm\claude.cmd")))result.Add(Claude);
        if(names.Contains("Cursor")||File.Exists(CursorDb)||Directory.Exists(Path.Combine(CursorHome,"projects"))||File.Exists(Path.Combine(programs,@"cursor\Cursor.exe")) || Shortcut("Cursor"))result.Add(Cursor);
        if(names.Contains("gemini") || File.Exists(Path.Combine(Util.Roam,@"npm\gemini.cmd")) || (Directory.Exists(GeminiHome) && File.Exists(Path.Combine(Util.Home,@".gemini\projects.json"))))result.Add(Gemini);
        return result.ToArray();
    }
    public static string[] Monitored(string[] additions){return All.Intersect(additions??new string[0]).ToArray();}
    public static string[] Excluded(string[] additions,string[] disabled){return All.Except(Monitored(additions).Except(disabled??new string[0])).ToArray();}
}
static class AgentEvents {
    static IEnumerable<Dictionary<string,object>> Parts(object v){
        var a=v as System.Collections.IList;
        if(a!=null)foreach(var p in a){var d=p as Dictionary<string,object>;if(d!=null)yield return d;}
    }
    static string FirstText(Dictionary<string,object> d){
        if(d==null || !d.ContainsKey("content"))return "";
        string t=d["content"] as string;
        if(t==null)t=Parts(d["content"]).Select(z=>z.V("text")).FirstOrDefault(z=>z!="");
        return Util.Clean(t,70);
    }
    static bool Asking(string tool){
        return Regex.IsMatch(tool,@"^(AskUserQuestion|ask_user_question|ask_user|request_user_input|ExitPlanMode|request_permission|request_approval|confirm_plan|ask_question|AskQuestion|exit_plan_mode)$",RegexOptions.IgnoreCase);
    }
    static void Start(Item x,DateTime at,string why){
        if(x.State!=Stage.Running)x.Start=at;
        x.Set(Stage.Running,at,why);
    }
    static bool Explicit(Item x,string k,DateTime at){
        var s=Item.Classify(k);
        if(s==Stage.Unclear)return false;
        if(s==Stage.Waiting)x.Ask("approval",at,"","等待确认或回复");
        else if(s==Stage.Running)Start(x,at,"正在处理");
        else x.Set(s,at,s==Stage.Done?"收到本轮结束事件":s==Stage.Stopped?"本轮已停止":"本轮出错");
        return true;
    }
    public static void Claude(Item x,Dictionary<string,object> o,DateTime fallback){
        if(o.V("isSidechain")=="True")return;
        string kind=o.V("type"),sub=o.V("subtype");
        if(kind=="custom-title"||kind=="ai-title"){
            string title=Util.Fallback(o.V("customTitle"),o.V("aiTitle"));
            if(title!="")x.Title=Util.Clean(title);return;
        }
        var at=Util.Date(o.V("timestamp"));if(at==DateTime.MinValue)at=fallback;
        var msg=o.Child("message");
        if(kind=="user"){
            if(o.V("isMeta")=="True")return;
            bool response=false;
            if(msg!=null && msg.ContainsKey("content"))foreach(var p in Parts(msg["content"])){
                if(p.V("type")=="tool_result"){
                    response=true;x.Answer(p.V("tool_use_id"),at);
                }
            }
            if(response && x.State==Stage.Waiting)return;
            if(!response && x.Title=="")x.Title=FirstText(msg);
            Start(x,at,response?"工具已返回":"收到新任务");return;
        }
        if(kind=="system"){
            if(sub=="turn_duration" && x.State==Stage.Running)x.Set(Stage.Done,at,"本轮结束");
            else if(sub=="turn_aborted"||sub=="interrupted")x.Set(Stage.Stopped,at,"本轮中断");
            else if(sub=="permission_request")x.Ask("approval",at,"","等待授权");
            else if(sub=="permission_resolved")x.Answer("approval",at);
            return;
        }
        if(kind=="progress"){
            if(x.State==Stage.Running && at>x.At)x.At=at;
            return;
        }
        if(kind!="assistant" || msg==null)return;
        string stop=msg.V("stop_reason");
        if(o.V("isApiErrorMessage")=="True" || stop=="error" || stop=="max_tokens"){x.Set(Stage.Error,at,"本轮出错或达到限制");return;}
        bool tool=false;
        if(msg.ContainsKey("content"))foreach(var p in Parts(msg["content"])){
            if(p.V("type")!="tool_use")continue;
            tool=true;
            if(Asking(p.V("name"))){
                string question=p.Child("input").V("question");
                if(question=="" && p.Child("input")!=null)question=Util.Question(Util.Json().Serialize(p.Child("input")));
                x.Ask(p.V("id"),at,Util.Clean(question),p.V("name")=="ExitPlanMode"?"等待确认计划":"等待回复或授权");
            }
        }
        if(x.State==Stage.Waiting && tool)return;
        if(!tool && (stop=="end_turn"||stop=="stop_sequence"))x.Set(Stage.Done,at,"收到回复结束信号");
        else if(stop=="refusal")x.Set(Stage.Stopped,at,"已停止");
        else if(x.State!=Stage.Waiting)Start(x,at,tool?"正在调用工具":"正在生成");
    }
    public static void Cursor(Item x,Dictionary<string,object> d,DateTime at){
        string role=d.V("role"),kind=d.V("type");
        if(kind=="turn_ended"||kind=="turn_end"){
            if(!Explicit(x,d.V("status"),at))x.Set(Stage.Unclear,at,"结束状态待核实");return;
        }
        if(kind=="permission_request"||kind=="user_input_requested"){x.Ask("approval",at,"","等待授权或回复");return;}
        if(role=="user"){
            if(x.Title=="")x.Title=FirstText(d.Child("message"));
            Start(x,at,"收到新任务");
        }else if(role=="assistant"){
            var m=d.Child("message");
            if(m!=null && m.ContainsKey("content"))foreach(var p in Parts(m["content"])){
                if(Asking(p.V("name"))){x.Ask(p.V("id"),at,"","等待确认");return;}
            }
            if(x.State!=Stage.Waiting)Start(x,at,"正在生成");
        }
    }
    public static void Gemini(Item x,Dictionary<string,object> d,DateTime fallback){
        if(d.ContainsKey("$set"))return;
        var at=Util.Date(d.V("timestamp"));if(at==DateTime.MinValue)at=fallback;
        string type=d.V("type");
        if(type=="user"){
            if(x.Title=="")x.Title=FirstText(d);
            Start(x,at,"收到新任务");return;
        }
        if(type=="error" || type=="cancelled"){Explicit(x,type,at);return;}
        if(type!="gemini" && type!="assistant")return;
        if(d.ContainsKey("toolCalls")){
            foreach(var tool in Parts(d["toolCalls"])){
                var state=tool.V("status").ToLowerInvariant();
                if(state=="awaiting_approval" || state=="pending_approval"||state=="awaiting_confirmation"||((state=="pending"||state=="executing") && Asking(tool.V("name")))){
                    x.Ask(tool.V("id"),at,"","等待工具确认");return;
                }
            }
            if(Parts(d["toolCalls"]).Any()){Start(x,at,"工具调用");return;}
        }
        if(FirstText(d)!="")x.Set(Stage.Done,at,"收到回复");else Start(x,at,"生成中");
    }
    static string Field(string line,string key){
        var s=" "+key+"=";int i=line.IndexOf(s,StringComparison.Ordinal);if(i<0)return "";
        i+=s.Length;int e=line.IndexOf(' ',i);return line.Substring(i,(e<0?line.Length:e)-i).Trim();
    }
    public static void Raccoon(Dictionary<string,Item> all,Dictionary<string,string> aliases,string line){
        if(line.Length<32 || !(line.Contains("] session/")||line.Contains("] tool/")||line.Contains("] permission/")||line.Contains("] approval/")))return;
        DateTime at=Util.Date(line.Substring(0,24));if(at==DateTime.MinValue)return;
        string local=Field(line,"session_id"),sid=Field(line,"upstream_session_id");
        if(sid=="")sid=Field(line,"task_id");
        if(local==""&&sid=="")return;
        string temp="local-"+local;
        if(sid==""){
            if(!aliases.TryGetValue(local,out sid))sid=temp;
        }else if(local!=""){
            aliases[local]=sid;
            if(all.ContainsKey(temp)){
                if(!all.ContainsKey(sid) || all[sid].At<all[temp].At){all[sid]=all[temp];all[sid].Id=sid;}
                all.Remove(temp);
            }
        }
        Item x;if(!all.TryGetValue(sid,out x))all[sid]=x=new Item(Agents.Raccoon,sid);
        if(at<x.At)return;
        if(line.Contains("] session/done ")){
            string reason=Field(line,"stop_reason");
            if(reason=="end_turn" || reason=="stop")x.Set(Stage.Done,at,"收到本轮结束事件");
            else if(reason=="cancel"||reason=="user_cancelled")x.Set(Stage.Stopped,at,"本轮已停止");
            else if(reason=="max_tokens")x.Set(Stage.Error,at,"超出本轮限制");
            else if(!Explicit(x,reason,at))x.Set(Stage.Unclear,at,"结束原因待核实");
        }else if(line.Contains("] session/prompt ") || line.Contains("] permission/response ") || line.Contains("] approval/resolved "))Start(x,at,"新一轮执行");
        else if(line.Contains("] permission/request ")||line.Contains("] approval/request "))x.Ask("approval",at,"","等待授权");
        else if(line.Contains("] session/error "))x.Set(Stage.Error,at,"本轮出错");
        else if(line.Contains("] session/cancel "))x.Set(Stage.Stopped,at,"本轮已停止");
        else if(line.Contains("] tool/") && x.State==Stage.Running)x.At=at;
    }
    public static void Gravity(Item x,string raw,bool busy,bool killed,int steps,DateTime at,bool wasRunning){
        string status=raw.ToLowerInvariant().Replace("cascade_run_status_","");
        if(killed){x.Set(Stage.Stopped,at,"已停止");return;}
        if(status=="canceling" || status=="cancelling"){x.Set(Stage.Unclear,at,"正在停止");return;}
        if(status=="busy"){Start(x,at,"正在执行");return;}
        if(Explicit(x,status,at))return;
        if(status=="idle" && busy)x.Set(Stage.Unclear,at,"仍有未结束的步骤，请核实");
        else if(status=="idle" && steps>0 && wasRunning)x.Set(Stage.Done,at,"本轮运行已结束");
        else x.Set(Stage.Unclear,at,status=="idle"?"当前空闲，缺少本轮结束信号":"状态待核实");
    }
}
}
