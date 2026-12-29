using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
using Microsoft.Win32;

namespace TaskLight {
static class Navigation {
    public static string TraeSession(Item item){
        if(item.App!="TRAE")return "";
        int pos=item.Id.LastIndexOf('/');
        if(pos<0)return "";
        string id=item.Id.Substring(pos+1);
        return Regex.IsMatch(id,@"\A[0-9a-fA-F]{24}\z")?id:"";
    }
    public static string Link(Item item){
        Guid id;
        if(item.App=="Codex" && Guid.TryParseExact(item.Id,"D",out id) && id!=Guid.Empty)
            return "codex://threads/"+id.ToString("D");
        if(item.App=="WorkBuddy" && Guid.TryParseExact(item.Id,"D",out id) && id!=Guid.Empty)
            return "workbuddy-ai://chat/"+id.ToString("D");
        string sid=TraeSession(item);
        if(sid!="" && item.Project=="" && Regex.IsMatch(item.Account,@"\A\d{1,24}\z") &&
           item.Id.Substring(0,item.Id.LastIndexOf('/')).Equals(Path.Combine(Util.Roam,"Trae CN"),StringComparison.OrdinalIgnoreCase)){
            // The CN desktop handler resolves local history within its signed-in account.
            // Never send an SSH or another profile's session to the default installation.
            return "trae-cn://trae.ai-ide/analytics/open-session?version=1&u="+item.Account+
                "&app_id=6eefa01c-1036-4c7e-9ca5-d891f63bfcd8&session_id="+sid;
        }
        return "";
    }
    public static string Label(Item x){
        if(Link(x)!="")return "打开 "+x.App+" 对话";
        if(x.App=="DSH" && x.Title!="")return "在 DSH 侧栏查找此对话";
        if(x.App=="TRAE")return "切换到 TRAE 项目窗口（仅窗口）";
        return "切换到 "+x.App+" 窗口";
    }
    // Only pass internally constructed and validated app URIs to Windows. No shell commands.
    public static bool OpenLink(Item x){
        var url=Link(x);if(url=="")return false;
        try{
            string scheme=url.Substring(0,url.IndexOf(':'));
            using(var key=Registry.ClassesRoot.OpenSubKey(scheme)){
                if(key==null)return false;
                if(scheme!="codex"){
                    using(var cmd=key.OpenSubKey(@"shell\open\command")){
                        if(cmd==null)return false;
                        string command=Convert.ToString(cmd.GetValue(""));
                        if(scheme=="trae-cn" && command.IndexOf(@"\Trae CN.exe",StringComparison.OrdinalIgnoreCase)<0)return false;
                        if(scheme=="workbuddy-ai" && command.IndexOf(@"\WorkBuddyAI.exe",StringComparison.OrdinalIgnoreCase)<0 && command.IndexOf(@"\WorkBuddyAI-app.exe",StringComparison.OrdinalIgnoreCase)<0)return false;
                    }
                }
            }
            var p=Process.Start(new ProcessStartInfo{FileName=url,UseShellExecute=true,ErrorDialog=false});
            if(p!=null)p.Dispose();
            return true;
        }catch{return false;}
    }
    public static string SelectedCodex(){
        try{
            var path=Path.Combine(Util.Home,".codex",".codex-global-state.sqlite");
            var r=LocalDb.Query(path,"SELECT value FROM settings WHERE key='desktop-last-route-v1' LIMIT 1");
            if(r.Count!=1)return "";
            string route=Util.Parse(r[0][0]).V("route");
            Guid id;
            if(route.StartsWith("/local/",StringComparison.Ordinal) && Guid.TryParseExact(route.Substring(7),"D",out id))return id.ToString("D");
        }catch{}
        return "";
    }
    public static bool RouteMatch(string line,string id,DateTime start){
        int at=line.IndexOf(" ownerRoutePath=/local/",StringComparison.Ordinal);
        if(at<24 || !line.Contains("IAB_LIFECYCLE received browser sidebar owner sync"))return false;
        var stamp=Util.Date(line.Substring(0,24));
        if(stamp<start.AddMilliseconds(-50) || stamp>start.AddSeconds(10))return false;
        var token=line.Substring(at+" ownerRoutePath=/local/".Length).Split(' ','?','#','\r')[0];
        return string.Equals(token,id,StringComparison.OrdinalIgnoreCase);
    }
    static bool PageOpened(string id,DateTime start){
        try{
            var logs=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Codex","Logs");
            foreach(var day in new[]{DateTime.Now,DateTime.UtcNow}.Select(d=>Path.Combine(d.ToString("yyyy"),d.ToString("MM"),d.ToString("dd"))).Distinct()){
                var dir=Path.Combine(logs,day);
                if(!Directory.Exists(dir))continue;
                foreach(var file in new DirectoryInfo(dir).EnumerateFiles("codex-desktop-*.log").OrderByDescending(z=>z.LastWriteTimeUtc).Take(6)){
                    using(var stream=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                        stream.Position=Math.Max(0,stream.Length-65536);
                        using(var reader=new StreamReader(stream)){
                            string line;while((line=reader.ReadLine())!=null)if(RouteMatch(line,id,start))return true;
                        }
                    }
                }
            }
        }catch{}
        return false;
    }
    public static bool ConfirmCodex(string id,DateTime start){
        if(!Regex.IsMatch(id,@"\A[a-fA-F0-9-]{36}\z"))return false;
        for(int i=0;i<12;i++){
            Thread.Sleep(i<3?160:420);
            if(PageOpened(id,start))return true;
        }
        return string.Equals(SelectedCodex(),id,StringComparison.OrdinalIgnoreCase);
    }
    public static bool IsDshTitle(string name,string title){
        if(string.IsNullOrWhiteSpace(title)||title.EndsWith("…")||string.IsNullOrWhiteSpace(name))return false;
        string trimmed=Util.Clean(name,260);
        return trimmed.Equals(title,StringComparison.Ordinal) ||
            Regex.IsMatch(trimmed,@"\A"+Regex.Escape(title)+@"\s+(?:刚刚|昨天|今天|\d{1,2}:\d{2}|\d+ ?(?:秒|分钟|小时|天|周|个月|年)前?|\d+[mhdw]|\d{1,2}[-/月]\d{1,2}日?)\z");
    }
    public static bool ConfirmDsh(Item x,AppWindow w,bool unique,bool single){
        if(w.App!="DSH" || x.App!="DSH")return false;
        if(single && Desktop.Foreground(w.Hwnd)){
            var view=new DshVisits();
            if(view.Current(x.Id)){
                Thread.Sleep(700);
                if(Desktop.Foreground(w.Hwnd) && view.Current(x.Id))return true;
            }
        }
        return unique && Desktop.Foreground(w.Hwnd) && DshSelect(x,w);
    }
    public static bool DshSelect(Item x,AppWindow w,bool select=true){
        if(w.App!="DSH" || x.App!="DSH" || x.Title=="" || !x.Id.StartsWith("session-"))return false;
        try{
            var root=AutomationElement.FromHandle(w.Hwnd);
            var filter=new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.TreeItem);
            var rows=root.FindAll(TreeScope.Descendants,filter).Cast<AutomationElement>()
                .Where(e=>e.Current.ClassName.Contains("_sessionRow") && IsDshTitle(e.Current.Name,x.Title)).ToList();
            if(rows.Count!=1)return false;
            var row=rows[0];
            object pattern;
            if(!row.Current.IsEnabled || !row.TryGetCurrentPattern(SelectionItemPattern.Pattern,out pattern))return false;
            var selection=(SelectionItemPattern)pattern;
            if(!row.Current.ClassName.Contains("_selected")){
                if(!select)return false;
                selection.Select();
            }
            for(int i=0;i<8;i++){
                if(row.Current.ClassName.Contains("_selected") && IsDshTitle(row.Current.Name,x.Title))return true;
                Thread.Sleep(150);
            }
        }catch{}
        return false;
    }
}
}
