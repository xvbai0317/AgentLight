using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
namespace TaskLight {
static class Checks {
    static int n;
    static void Verify(bool test,string what) {if(!test)throw new Exception("FAIL "+what);n++;}
    public static string Run(bool buttons){
        var output=new StringBuilder();n=0;
        var x=new Item("Codex","test");
        Func<string,string> ev=t=>"{\"timestamp\":\"2026-12-25T07:36:46.783Z\",\"ordinal\":15,\"type\":\"event_msg\",\"payload\":{\"type\":\""+t+"\"}}";
        Events.Codex(x,ev("task_started"));Verify(x.State==Stage.Running,"start");
        Events.Codex(x,"{\"timestamp\":\"2026-12-25T07:37:00.000Z\",\"type\":\"response_item\",\"payload\":{\"type\":\"function_call\",\"name\":\"request_user_input_async\",\"call_id\":\"1\"}}");
        Verify(x.State==Stage.Waiting,"async input");
        Events.Codex(x,"{\"timestamp\":\"2026-12-25T07:37:00.000Z\",\"type\":\"response_item\",\"payload\":{\"type\":\"function_call_output\",\"call_id\":\"1\"}}");
        Verify(x.State==Stage.Waiting,"async ack");
        Events.Codex(x,ev("item_completed").Replace("\"}}","\",\"item\":{\"type\":\"UserMessage\"}}}"));Verify(x.State==Stage.Running,"answer");
        Events.Codex(x,ev("task_complete"));Verify(x.State==Stage.Done,"done");
        Events.Codex(x,ev("task_started"));Events.Codex(x,ev("turn_aborted"));Verify(x.State==Stage.Stopped,"cancel");
        x=new Item("DSH","test");
        Func<string,string,string> ds=(t,d)=>"{\"type\":\""+t+"\",\"time\":1798184241000,\"data\":{"+d+"}}";
        Events.Dsh(x,ds("turn/start",""));Verify(x.State==Stage.Running,"dsh start");
        Events.Dsh(x,ds("approval/asked","\"id\":\"1\""));Events.Dsh(x,ds("approval/asked","\"id\":\"2\""));Verify(x.State==Stage.Waiting,"dsh approval");
        Events.Dsh(x,ds("approval/decided","\"id\":\"1\""));Verify(x.State==Stage.Waiting,"multiple");
        Events.Dsh(x,ds("approval/decided","\"id\":\"2\""));Verify(x.State==Stage.Running,"dsh approved");
        Events.Dsh(x,ds("turn/end","\"reason\":{\"kind\":\"error\"}"));Verify(x.State==Stage.Error,"dsh error");
        Events.Dsh(x,ds("turn/end","\"reason\":{\"kind\":\"completed\"}"));Verify(x.State==Stage.Done,"dsh completed");
        var all=new Dictionary<string,Item>();
        Action<int> change=k=>Events.Trae(all,"2026-12-25T15:38:01.222+08:00 [info] [RealtimeInitService][local] Handle event: session_updated {\"chat_session_id\":\"test\",\"status\":"+k+",\"title\":\"title\"}","test");
        change(3);x=all.Values.Single();Verify(x.State==Stage.Running,"trae start");
        change(8);Verify(x.State==Stage.Waiting,"trae wait");change(5);Verify(x.State==Stage.Done,"trae finish");
        change(4);Verify(x.State==Stage.Stopped,"trae stop");change(6);Verify(x.State==Stage.Error,"trae error");
        change(3);change(4);change(9);change(5);Verify(x.State==Stage.Stopped,"TRAE stop survives list refresh");
        change(3);change(5);Verify(x.State==Stage.Done,"TRAE new turn after cancellation");
        Verify(TraeInstances.Argument("trae.exe --user-data-dir D:\\work\\profileA")==@"D:\work\profileA","TRAE custom path");
        Verify(TraeInstances.Argument("\"C:\\Trae CN.exe\" --user-data-dir=\"D:\\My Projects\\中文\" --reuse-window")==@"D:\My Projects\中文","TRAE quoted path");
        Verify(TraeInstances.Argument("trae.exe --reuse-window")=="","TRAE default profile");
        var testWindows=new List<AppWindow>{new AppWindow{Title="file.py - project-demo [SSH: example] - TRAE CN"}};
        string log="2026-12-25T15:38:01.222+08:00 [info] [ai-chat/v2] ";
        Events.Trae(all,log+"[StreamDomainService] Stream started {\"sessionId\":\"test\"}","other");
        var y=all["other/test"];
        Verify(all.Count==2 && y.State==Stage.Running && x.State==Stage.Done,"TRAE separate instances");
        Events.Trae(all,log+"[MetadataHandler] received metadata {\"sessionId\":\"test\",\"references\":[{\"uri\":\"/projects/project-demo/path/file.py\"}]}","other",(item,line)=>item.Project=TraeInstances.Workspace(line,testWindows));
        Verify(y.Project=="project-demo","SSH project match");
        Events.Trae(all,log+"[NotificationPort] Waiting confirm detected, scheduling notification: {\"sessionId\":\"test\"}","other");
        Verify(y.State==Stage.Waiting,"TRAE confirmation");
        Events.Trae(all,log+"[DoneHandler] Stream done event received {\"sessionId\":\"test\",\"status\":\"canceled\"}","other");
        Verify(y.State==Stage.Stopped,"TRAE canceled");
        Events.Trae(all,log+"[Realtime] event: session_updated {\"chat_session_id\":\"test\",\"status\":3,\"updated_at\":\"2026-12-25T15:38:04.222+08:00\"}","other");
        Events.Trae(all,log.Replace("15:38:01","15:38:02")+"[NotificationPort] Waiting confirm detected, scheduling notification: {\"sessionId\":\"test\"}","other");
        Verify(y.State==Stage.Waiting,"Remote clock ahead does not mask immediate confirmation");
        Events.Trae(all,log+"[Realtime] event: session_updated {\"chat_session_id\":\"read\",\"status\":5,\"is_unread\":1}","test");
        Verify(all["test/read"].NativeUnread==true,"TRAE numeric unread flag");
        Events.Trae(all,log.Replace("15:38:01","15:38:02")+"[Realtime] event: session_updated {\"chat_session_id\":\"read\",\"status\":5,\"is_unread\":0}","test");
        Verify(all["test/read"].NativeUnread==false,"TRAE numeric read flag");
        Verify(Item.Classify("completed")==Stage.Done && Item.Classify("idle")==Stage.Unclear && Item.Classify("waiting_for_approval")==Stage.Waiting,"workbuddy");
        string guid="12345678-1234-7234-82ab-123456789000";
        Verify(Navigation.Link(new Item("Codex",guid))=="codex://threads/"+guid,"local Codex thread");
        Verify(Navigation.Link(new Item("Codex",guid+"?q=invalid"))=="" && Navigation.Link(new Item("Codex","dialog-101"))=="","no arbitrary link");
        Verify(Navigation.Link(new Item("WorkBuddy",guid))=="workbuddy-ai://chat/"+guid,"WorkBuddy chat");
        Verify(Navigation.Link(new Item("Custom",guid))=="","no external protocol");
        var local=new Item("TRAE",Path.Combine(Util.Roam,"Trae CN")+"/"+"123456789abcdef012345678"){Account="12345"};
        Verify(Navigation.Link(local).StartsWith("trae-cn://trae.ai-ide/analytics/open-session?") && Navigation.Link(local).EndsWith("session_id=123456789abcdef012345678"),"TRAE local");
        local.Project="test";Verify(Navigation.Link(local)=="","no SSH cross profile routing");
        Verify(Navigation.Link(new Item("TRAE","D:\\Alternate/123456789abcdef012345678"){Account="12345"})=="","no other profile redirect");
        Verify(Navigation.IsDshTitle("周报 5分钟","周报") && Navigation.IsDshTitle("周报","周报") && !Navigation.IsDshTitle("周报 一季度","周报") && !Navigation.IsDshTitle("周报 5分钟前","周"),"unique session title or time");
        var clock=DateTime.Parse("2026-12-25T08:11:25.800Z").ToUniversalTime();
        string route="2026-12-25T08:11:25.885Z info [electron-message-handler] IAB_LIFECYCLE received browser sidebar owner sync originWebContentsId=1 ownerRoutePath=/local/"+guid+" windowId=1";
        Verify(Navigation.RouteMatch(route,guid,clock) && !Navigation.RouteMatch(route,guid,clock.AddSeconds(2)) && !Navigation.RouteMatch(route,Guid.NewGuid().ToString(),clock),"same conversation and fresh page only");
        Verify(Desktop.HasDecision(new[]{"仅允许一次"}) && Desktop.HasDecision(new[]{"Allow","Deny"}) && !Desktop.HasDecision(new[]{"允许","取消"}) && !Desktop.HasDecision(new[]{"发送","运行"}),"button pairs");
        Verify(Util.Question("{\"questions\":[{\"title\":\"回归\"}]}")=="回归","structured questions");
        output.AppendLine("PASS "+n+" checks");
        var settings=Options.Load();
        output.AppendLine("Configured: "+String.Join(", ",settings.Added));
        var sw=Stopwatch.StartNew();Reader reader=new Reader(settings.Disabled,settings.Added);Snapshot s=reader.Scan();
        output.AppendLine("Initial read "+sw.ElapsedMilliseconds+" ms. TRAE additional profiles "+s.TraeProfiles);
        var views=new LocalViews();
        foreach(var window in s.Windows){
            var appRows=s.Items.Where(r=>r.App==window.App).ToArray();
            try{
                var selected=views.Find(window,appRows,s.Windows.Count(w=>w.App==window.App)==1);
                output.AppendLine("Local view "+window.App+" matched="+(selected!=null)+" result="+
                    (selected==null?"-":selected.At.ToLocalTime().ToString("MM-dd HH:mm:ss"))+" foreground="+Desktop.Focused(window));
            }catch(Exception ex){output.AppendLine("Local view "+window.App+" check skipped "+ex.GetType().Name);}
        }
        foreach(var a in settings.Added){
            var item=s.Items.Where(i=>i.App==a).ToList();
            if(a=="DSH")output.AppendLine("DSH matched post-completion views="+item.Count(i=>i.State==Stage.Done && i.NativeUnread==false));
            output.AppendLine(a+" "+s.Notices[a]+" windows="+s.Windows.Count(w=>w.App==a)+" "+string.Join(", ",item.GroupBy(i=>i.State).Select(g=>g.Key+"="+g.Count()))+" titled="+item.Count(i=>i.Title.Length>0));
            foreach(var i in item.Take(8))output.AppendLine("  "+i.State+" "+i.At.ToLocalTime().ToString("G")+" "+(i.Title.Length>0?"has title":"no title")+(i.Project==""?"":" SSH bound="+(i.Window!=IntPtr.Zero)));
        }
        sw.Restart();var again=reader.Scan();
        output.AppendLine("Incremental read "+sw.ElapsedMilliseconds+" ms. Items "+again.Items.Count);
        if(buttons)foreach(var w in s.Windows){
            sw.Restart();bool b=Desktop.Buttons(w.Hwnd);output.AppendLine(w.App+" approval controls "+b+" "+sw.ElapsedMilliseconds+" ms");
        }
        return output.ToString();
    }
#if CHECKS
    [STAThread] static void Main(){Console.WriteLine(Run(true));}
#endif
}
}
