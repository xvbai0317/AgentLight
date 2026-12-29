using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;

namespace TaskLight {
partial class Reader {
    Dictionary<string,string[]> recentLogs=new Dictionary<string,string[]>();
    Dictionary<string,Item> raccoon=new Dictionary<string,Item>();
    Dictionary<string,string> raccoonIds=new Dictionary<string,string>();
    Dictionary<string,Item> gravity=new Dictionary<string,Item>();
    Dictionary<string,Item> cursorIndex=new Dictionary<string,Item>();
    DateTime cursorRead=DateTime.MinValue;
    static string[] Files(string d,string filter){return Directory.Exists(d)?Directory.GetFiles(d,filter):new string[0];}
    static string[] Dirs(string d){return Directory.Exists(d)?Directory.GetDirectories(d):new string[0];}
    static IEnumerable<string> ProjectLogs(string home,string app){
        foreach(var p in Dirs(home)){
            if(app==Agents.Cursor){
                string t=Path.Combine(p,"agent-transcripts");
                foreach(var s in Dirs(t)){
                    string file=Path.Combine(s,Path.GetFileName(s)+".jsonl");
                    if(File.Exists(file))yield return file;
                }
                foreach(var file in Files(t,"*.jsonl"))yield return file;
            }else if(app==Agents.Gemini){
                foreach(var file in Files(Path.Combine(p,"chats"),"*.json*"))
                    if(file.EndsWith(".jsonl")||file.EndsWith(".json"))yield return file;
            }else foreach(var file in Files(p,"*.jsonl"))yield return file;
        }
    }
    static void Consume(string app,Item x,string line,DateTime time){
        if(string.IsNullOrWhiteSpace(line) || line.Length>3800000)return;
        try{
            var d=Util.Parse(line);
            if(d==null)return;
            if(app==Agents.Claude)AgentEvents.Claude(x,d,time);
            if(app==Agents.Cursor)AgentEvents.Cursor(x,d,time);
            if(app==Agents.Gemini){
                if(d.V("sessionId")!="")x.Id=d.V("sessionId");
                if(d.ContainsKey("messages") && d["messages"] is System.Collections.IList){
                    foreach(var msg in (System.Collections.IList)d["messages"])if(msg is Dictionary<string,object>)AgentEvents.Gemini(x,(Dictionary<string,object>)msg,time);
                }else AgentEvents.Gemini(x,d,time);
            }
        }catch(InvalidOperationException){}catch(ArgumentException){}
    }
    public static DateTime Modified(string path){
        return File.Exists(path)?File.GetLastWriteTimeUtc(path):DateTime.MinValue;
    }
    void ReadProjectLogs(string app,string home,List<Item> rows,bool refresh){
        if(!Directory.Exists(home))throw new DirectoryNotFoundException();
        if(refresh || !recentLogs.ContainsKey(app)){
            recentLogs[app]=ProjectLogs(home,app).Select(p=>new FileInfo(p)).Where(f=>f.Exists && f.LastWriteTimeUtc>DateTime.UtcNow.AddDays(-3)).OrderByDescending(f=>f.LastWriteTimeUtc).Take(150).Select(f=>f.FullName).ToArray();
        }
        foreach(var file in recentLogs[app]){
            var f=new FileInfo(file);if(!f.Exists)continue;
            var tail=Get(file);
            string id=Path.GetFileNameWithoutExtension(f.Name);
            try{
                if(f.Extension==".json"){
                    if(f.Length>3800000)continue;
                    if(tail.Card==null || tail.Modified!=f.LastWriteTimeUtc){
                        var x=new Item(app,id);Consume(app,x,File.ReadAllText(file),f.LastWriteTimeUtc);
                        if(x.At!=DateTime.MinValue){tail.Card=x;tail.Modified=f.LastWriteTimeUtc;}
                    }
                }else tail.Read(f,false,line=>Consume(app,tail.Card,line,f.LastWriteTimeUtc),()=>tail.Card=new Item(app,id));
                if(tail.Card!=null && tail.Card.At!=DateTime.MinValue)rows.Add(tail.Card.Copy());
            }catch(IOException){}
        }
    }
    void ClaudeSessions(List<Item> rows){
        foreach(var file in Files(Path.Combine(Agents.ClaudeHome,"sessions"),"*.json").Take(100)){
            try{
                var info=new FileInfo(file);
                if(!info.Exists||info.Length>65536||info.LastWriteTimeUtc<DateTime.UtcNow.AddHours(-24))continue;
                var d=Util.Parse(File.ReadAllText(file));
                string sid=Util.Fallback(d.V("sessionId"),d.V("session_id"));
                if(sid=="")continue;
                var x=rows.FirstOrDefault(v=>v.Id==sid);
                string status=d.V("status").ToLowerInvariant();
                if(x==null || x.At>info.LastWriteTimeUtc || x.State==Stage.Done || x.State==Stage.Error || x.State==Stage.Stopped)continue;
                if(Item.Classify(status)==Stage.Waiting || status=="permission" || status=="waiting_permission" || status=="needs_attention" || status=="waiting_for_user_input")
                    x.Set(Stage.Waiting,info.LastWriteTimeUtc,"等待授权或回复");
            }catch{}
        }
    }
    static DateTime AgentTime(string raw){
        long n;
        if(long.TryParse(raw,out n)){
            if(n>100000000000000000L)n/=1000000;
            else if(n>100000000000000L)n/=1000;
            return Util.Date(n.ToString());
        }
        int suffix=raw.IndexOf(" +",StringComparison.Ordinal);if(suffix>0)raw=raw.Substring(0,suffix);
        return Util.Date(raw);
    }
    void ReadGravity(List<Item> rows){
        bool found=false;
        foreach(string folder in Agents.GravityHomes){
            string file=Path.Combine(folder,"conversation_summaries.db");if(!File.Exists(file))continue;
            found=true;
            const string columns="SELECT conversation_id,substr(title,1,110),status,last_modified_time,step_count,not_fully_idle,killed,last_user_input_step_index FROM conversation_summaries WHERE coalesce(parent_conversation_id,'')='' ORDER BY last_modified_time DESC LIMIT 120";
            foreach(var r in LocalDb.Query(file,columns)){
                if(r[0]=="")continue;
                DateTime at=AgentTime(r[3]);int steps,last;int.TryParse(r[4],out steps);
                if(at==DateTime.MinValue || at<DateTime.UtcNow.AddDays(-3) || steps==0)continue;
                string id=Path.GetFileName(folder)+"/"+r[0];
                var x=new Item(Agents.Gravity,id){Title=Util.Clean(r[1])};
                Item previous;
                bool running=gravity.TryGetValue(id,out previous) && (previous.State==Stage.Running || previous.State==Stage.Done && previous.At==at);
                bool answered=int.TryParse(r[7],out last) && last>=0 && steps>last+1;
                AgentEvents.Gravity(x,r[2],r[5]=="1",r[6]=="1",steps,at,running||answered);
                gravity[id]=x;rows.Add(x.Copy());
            }
        }
        if(!found)throw new DirectoryNotFoundException();
    }
    void ReadRaccoon(List<Item> rows){
        bool log=File.Exists(Agents.RaccoonLog),db=File.Exists(Agents.RaccoonDb);
        if(!log && !db)throw new DirectoryNotFoundException();
        if(log){
            var file=new FileInfo(Agents.RaccoonLog);
            Get(file.FullName).Read(file,false,l=>AgentEvents.Raccoon(raccoon,raccoonIds,l),()=>{});
        }
        var map=raccoon.Values.Where(Fresh).ToDictionary(x=>x.Id,x=>x.Copy());
        if(db)try{
            foreach(var r in LocalDb.Query(Agents.RaccoonDb,@"SELECT id,substr(title,1,100),last_chatted_at_ms,
                (SELECT role FROM messages m WHERE m.session_id=s.id AND m.active=1 AND m.visible=1 ORDER BY seq DESC LIMIT 1)
                FROM sessions s WHERE available=1 AND chat_type='local_agent' ORDER BY last_chatted_at_ms DESC LIMIT 100")){
                Item x;
                if(!map.TryGetValue(r[0],out x)){
                    if(log && map.Keys.Any(k=>k.StartsWith("local-")))continue;
                    var at=AgentTime(r[2]);if(at<DateTime.UtcNow.AddHours(-24))continue;
                    x=new Item(Agents.Raccoon,r[0]);
                    x.Set(r[3]=="user"?Stage.Running:Stage.Unclear,at,"缺少本轮结束信号");map[r[0]]=x;
                }
                x.Title=Util.Clean(r[1]);
            }
        }catch(IOException){if(!log)throw;}catch(InvalidDataException){if(!log)throw;}
        rows.AddRange(map.Values);
    }
    void ReadCursor(List<Item> rows,bool refresh){
        string home=Path.Combine(Agents.CursorHome,"projects");
        bool logs=Directory.Exists(home);
        if(logs)ReadProjectLogs(Agents.Cursor,home,rows,refresh);
        if(!File.Exists(Agents.CursorDb)){if(!logs)throw new DirectoryNotFoundException();return;}
        try{
            var stamp=new[]{Modified(Agents.CursorDb),Modified(Agents.CursorDb+"-wal")}.Max();
            if(stamp!=cursorRead || refresh){
                var index=new Dictionary<string,Item>();
                var sqls=new[]{
                  "SELECT composerId, CAST(value AS TEXT),lastUpdatedAt FROM composerHeaders WHERE isArchived=0 AND isSubagent=0 AND length(value)<1048576 ORDER BY lastUpdatedAt DESC LIMIT 120",
                  "SELECT substr(key,14),CAST(value AS TEXT),'' FROM cursorDiskKV WHERE key GLOB 'composerData:*' AND value IS NOT NULL AND length(value)<2097152 ORDER BY rowid DESC LIMIT 120"};
                foreach(var sql in sqls){
                    List<string[]> records;
                    try{records=LocalDb.Query(Agents.CursorDb,sql);}catch(InvalidDataException){continue;}
                    foreach(var r in records){
                        try{
                            if(index.ContainsKey(r[0]))continue;
                            var d=Util.Parse(r[1]);
                            if(d==null||d.V("isSubagent")=="True"||d.V("isArchived")=="True")continue;
                            var x=new Item(Agents.Cursor,r[0]){Title=Util.Clean(Util.Fallback(d.V("name"),d.V("title")))};
                            var at=AgentTime(Util.Fallback(r[2],Util.Fallback(d.V("lastUpdatedAt"),d.V("createdAt"))));
                            string status=d.V("status");
                            if(d.V("isGenerating")=="True")status="running";
                            if(d.V("isWaitingForUser")=="True"||d.V("isPendingApproval")=="True")status="waiting";
                            x.Set(Item.Classify(status),at,"Cursor 会话状态");
                            if(d.ContainsKey("hasUnreadMessages"))x.NativeUnread=d.V("hasUnreadMessages")=="True";
                            if(x.State!=Stage.Unclear || x.Title!="")index[x.Id]=x;
                        }catch(ArgumentException){}catch(InvalidOperationException){}
                    }
                }
                cursorIndex=index;cursorRead=stamp;
            }
            foreach(var x in cursorIndex.Values){
                var r=rows.FirstOrDefault(z=>z.Id==x.Id);
                if(r==null){if(x.State!=Stage.Unclear && Fresh(x))rows.Add(x.Copy());continue;}
                if(x.Title!="")r.Title=x.Title;
                if(x.State!=Stage.Unclear && x.At>=r.At && !(x.State==Stage.Running && r.State==Stage.Waiting))r.Set(x.State,x.At,x.Hint);
                if(x.NativeUnread.HasValue && x.At>=r.At.AddSeconds(-3))r.NativeUnread=x.NativeUnread;
            }
        }catch(IOException){if(!logs)throw;}
    }
}
}
