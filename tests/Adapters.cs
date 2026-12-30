using System;
using System.Linq;
using System.Text;
using System.IO;
namespace TaskLight {
class AdapterChecks {
    static int n;
    static void Assert(bool v,string s){
        if(!v)throw new Exception("FAILED "+s);
        Console.WriteLine("PASS "+s);n++;
    }
    static Item One(Snapshot s,string tool){return s.Items.Single(r=>r.App==tool);}
    static void TestDshVisits(){
        var when=new DateTime(2024,12,31,0,0,0,DateTimeKind.Utc);
        var now=when.AddDays(2);
        var rows=Enumerable.Range(1,3).Select(i=>new Item("DSH","session-"+new string((char)('0'+i),8)+"-1234-4321-8888-000000123456"){State=Stage.Done,At=when}).ToList();
        var views=new DshVisits();
        Assert(views.Current(rows[2].Id) && !views.Current(rows[0].Id),"only latest complete DSH selection is current");
        views.Apply(rows,now);
        Assert(rows[0].NativeUnread==false && rows[0].Title=="","untitled DSH result opened after completion");
        Assert(!rows[1].NativeUnread.HasValue,"matching suffix and separate timestamp cannot clear another session");
        Assert(!rows[2].NativeUnread.HasValue,"pre-completion selection alone keeps pending result");
        var book=new ResultBook(null);
        var result=rows[0].Copy();result.NativeUnread=null;book.Apply(result,true);
        Assert(result.PendingResult,"initial DSH completion is unread");
        book.Apply(rows[0],false);
        Assert(!rows[0].PendingResult,"matched visit clears existing DSH receipt");
        book.Mark(rows[0],true);book.Apply(rows[0],false);
        Assert(rows[0].PendingResult,"preserve explicit manual unread");
        rows[0].At=now;rows[0].NativeUnread=null;
        views.Apply(rows,now);book.Apply(rows[0],true);
        Assert(rows[0].PendingResult && !rows[0].NativeUnread.HasValue,"old view cannot clear a newer result");
        rows[0].Title="排查任务";rows[2].Title="其他对话";
        Assert(LocalViews.ByTitle(rows.ToArray(),"排查任务 3分钟前")==rows[0],"live sidebar selection wins over old DSH ID");
        Assert(LocalViews.ByTitle(rows.ToArray(),"其他对话 1分钟")==rows[2],"reading another conversation does not select the pending one");
        rows[1].Title=rows[0].Title;
        Assert(LocalViews.ByTitle(rows.ToArray(),"排查任务 3分钟前")==null,"duplicate labels remain ambiguous");
        Assert(!LocalViews.SameResult(rows[0],null) && !LocalViews.SameResult(rows[0],rows[2]),"switching conversation cancels pending view");
        var next=rows[0].Copy();next.At=next.At.AddSeconds(2);
        Assert(!LocalViews.SameResult(rows[0],next),"old foreground result cannot clear a new completion");
        Assert(LocalViews.SameResult(rows[0],rows[0].Copy()),"same foreground completion");
        rows[0].ReceiptAt=DateTime.UtcNow;rows[0].NativeUnread=false;
        book.Apply(rows[0],false);rows[0].NativeUnread=true;book.Apply(rows[0],false);
        Assert(!rows[0].PendingResult,"late native unread cannot reopen confirmed read");
        var path=Path.Combine(Util.Roam,@"@deepseek-ai\dsh-desktop\Local Storage\leveldb\000007.log");
        using(var f=File.OpenWrite(path))f.SetLength(f.Length-5);
        Assert(!views.Current(rows[2].Id),"incomplete batch cannot confirm active session");
    }
    static void TestLocalViews(){
        var views=new LocalViews();
        string trae=Path.Combine(Util.Roam,"Trae CN");
        const string title="a.py - report [SSH: node-a] - TRAE";
        Assert(views.ProjectId(trae,title,false)=="active-id","full folder resolves duplicate SSH project names");
        Assert(views.ProjectId(trae,title.Replace("node-a","node-b"),false)=="","wrong SSH host cannot clear a result");
        Assert(views.ProjectId(trae,title.Replace("report","report-new"),false)=="","project prefix is not a match");
        File.WriteAllText(Path.Combine(trae,@"User\globalStorage\storage.json"),"{\"windowsState\":{\"openedWindows\":[]}}");
        Assert(views.ProjectId(trae,title,false)=="","no guess when multiple SSH paths remain");
        Assert(views.ProjectId(Path.Combine(Util.Roam,"Cursor"),"test.py - Project - Cursor",true)=="composer-A","Cursor selected composer in active project");
        Assert(LocalViews.CursorSelection("{\"lastFocusedComposerIds\":[\"b\"],\"selectedComposerIds\":[\"a\"]}")=="","stale Cursor focus ignored");
        foreach(var name in new[]{"Codex","WorkBuddy",Agents.Claude,Agents.Gemini,Agents.Gravity,Agents.Raccoon}){
            string brand=name==Agents.Raccoon?"商汤小浣熊":name;
            var row=new Item(name,"sample"){Title="整理结果"};
            Assert(LocalViews.ByCaption(new[]{row},"整理结果 - "+brand)==row && LocalViews.ByCaption(new[]{row},brand)==null,name+" exact title only");
        }
    }
    static void Append(string suffix,string text){
        File.AppendAllText(Path.Combine(Util.Home,suffix),text+"\n",new UTF8Encoding(false));
    }
    static int Main(){
        try{
            var initial=new Reader().Scan();
            Assert(!initial.Items.Any() && !initial.Notices.Any() && !initial.Windows.Any(),"empty profile skips every adapter and window");
            var found=Agents.Detect();
            Assert(found.Length==9 && Agents.All.All(found.Contains),"manual detection finds all nine fixture tools");
            var unconfirmed=new Reader().Scan();
            Assert(!unconfirmed.Items.Any() && !unconfirmed.Notices.Any() && !unconfirmed.Windows.Any(),"detection alone never enables monitoring");
            foreach(var name in found){
                var only=new Reader(added:new[]{name}).Scan();
                Assert(only.Notices.Keys.SequenceEqual(new[]{name}) && only.Items.All(i=>i.App==name) && only.Windows.All(w=>w.App==name),name+" isolated");
            }
            var single=new Reader(added:new[]{Agents.Claude}).Scan();
            Assert(single.Items.Count==1 && single.Items[0].App==Agents.Claude,"only selected agent");
            var samples=new[]{Agents.Claude,Agents.Cursor,Agents.Raccoon,Agents.Gemini,Agents.Gravity};
            var read=new Reader(added:samples);var s=read.Scan();
            foreach(var a in samples)Console.WriteLine(a+" "+s.Notices[a]+" count="+s.Items.Count(i=>i.App==a));
            Assert(s.Items.Count==8,"merged session counts, no subagents");
            var c=One(s,Agents.Claude);
            Assert(c.State==Stage.Waiting && c.Question=="请选择测试目录","Claude structured question");
            var r=One(s,Agents.Raccoon);
            Assert(r.State==Stage.Waiting && r.Title=="浣熊任务" && r.Id=="raccoon-demo","Raccoon maps local to upstream and waits");
            var u=One(s,Agents.Cursor);
            Assert(u.State==Stage.Done && u.Title=="索引名称","Cursor index joins turn transcript");
            Assert(One(s,Agents.Gemini).State==Stage.Waiting,"Gemini waiting for tool approval");
            Assert(s.Items.Any(i=>i.Title=="AG0"&&i.State==Stage.Running),"Antigravity running");
            Assert(s.Items.Any(i=>i.Title=="AG1"&&i.State==Stage.Done),"Antigravity idle with later steps");
            Assert(s.Items.Any(i=>i.Title=="AG2"&&i.State==Stage.Unclear),"Antigravity idle but incomplete");
            Assert(s.Items.Any(i=>i.Title=="AG3"&&i.State==Stage.Stopped),"Antigravity killed");
            string time=DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
            Append(@".claude\projects\project-a\claude-demo.jsonl","{\"type\":\"user\",\"message\":{\"content\":[{\"type\":\"tool_result\",\"tool_use_id\":\"call1\"}]}}");
            Append(@".office-raccoon\agent\logs\box-agent.log",time+" [INFO] session/prompt  session_id=alpha  upstream_session_id=raccoon-demo");
            Append(@".cursor\projects\work\agent-transcripts\cursor-demo\cursor-demo.jsonl","{\"role\":\"user\",\"message\":{\"content\":\"next\"}}");
            Append(@".gemini\tmp\example\chats\session-demo.jsonl","{\"type\":\"gemini\",\"content\":\"ok\"}");
            s=read.Scan();
            Assert(One(s,Agents.Claude).State==Stage.Running,"Claude resume after tool answer");
            Assert(One(s,Agents.Raccoon).State==Stage.Running,"Raccoon resume");
            Assert(One(s,Agents.Cursor).State==Stage.Running,"Cursor new turn");
            Assert(One(s,Agents.Gemini).State==Stage.Done,"Gemini finished");
            Append(@".claude\projects\project-a\claude-demo.jsonl","{\"type\":\"assistant\",\"message\":{\"stop_reason\":\"end_turn\"}}");
            Append(@".office-raccoon\agent\logs\box-agent.log",time+" [INFO] session/done  session_id=alpha  stop_reason=end_turn");
            Append(@".cursor\projects\work\agent-transcripts\cursor-demo\cursor-demo.jsonl","{\"type\":\"turn_ended\",\"status\":\"error\"}");
            s=read.Scan();
            Assert(One(s,Agents.Claude).State==Stage.Done,"Claude done");
            Assert(One(s,Agents.Raccoon).State==Stage.Done,"Raccoon done");
            Assert(One(s,Agents.Cursor).State==Stage.Error,"Cursor error");
            var paused=new Reader(new[]{Agents.Cursor},samples).Scan();
            Assert(!paused.Items.Any(x=>x.App==Agents.Cursor) && paused.Notices[Agents.Cursor]=="已暂停","pause gates adapter");
            TestDshVisits();
            TestLocalViews();
            Console.WriteLine(n+" adapter tests passed");return 0;
        }catch(Exception ex){Console.WriteLine(ex);return 1;}
    }
}
}
