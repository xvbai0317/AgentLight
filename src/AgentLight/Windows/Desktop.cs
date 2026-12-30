using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Automation;
using System.Threading;
using System.Reflection;

namespace TaskLight {
class AppWindow {
    public string App,Title;
    public int Pid;
    public IntPtr Hwnd;
    public DateTime Seen=DateTime.UtcNow;
}
static class Desktop {
    delegate bool EnumProc(IntPtr w, IntPtr p);
    [DllImport("user32.dll")]static extern bool EnumWindows(EnumProc proc,IntPtr lp);
    [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr h,int mode);
    [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]static extern int GetWindowThreadProcessId(IntPtr h,out int id);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder buf,int len);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder buf,int len);
    [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out RECT rect);
    [DllImport("dwmapi.dll")]static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int value,int size);
    [DllImport("user32.dll")]public static extern bool DestroyIcon(IntPtr icon);
    [DllImport("user32.dll")]public static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint vk);
    [DllImport("user32.dll")]public static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32.dll")]public static extern bool SetProcessDPIAware();
    [StructLayout(LayoutKind.Sequential)]struct RECT{public int L,T,R,B;}
    static string Map(string p){
        switch(p.ToLowerInvariant()){
            case "trae":case "trae cn":case "trae solo cn":case "trae solo":return "TRAE";
            case "deepseek harness":case "dsh":case "dsh-desktop":return "DSH";
            case "workbuddy":case "workbuddyai-app":case "workbuddy ai":case "workbuddy-app":return "WorkBuddy";
            case "chatgpt":case "codex":return "Codex";
            case "antigravity":case "antigravity desktop":return Agents.Gravity;
            case "商汤小浣熊":case "小浣熊":case "office-raccoon":case "raccoonoffice":case "raccoon":return Agents.Raccoon;
            case "cursor":return Agents.Cursor;
            case "claude":case "claude-code":return Agents.Claude;
            case "gemini":return Agents.Gemini;
            case "windowsterminal":case "conhost":case "wezterm-gui":case "alacritty":return "Terminal";
            default:return null;
        }
    }
    public static List<AppWindow> Windows(string[] excluded=null){
        var skip=excluded??Agents.All;
        List<AppWindow> apps=new List<AppWindow>();
        if(Agents.All.All(skip.Contains))return apps;
        Dictionary<int,string> kinds=new Dictionary<int,string>();
        foreach(var proc in Process.GetProcesses())using(proc){
            try{string app=Map(proc.ProcessName);if(app!=null)kinds[proc.Id]=app;}catch{}
        }
        EnumWindows((h,p)=>{
            try{
                if(!IsWindowVisible(h))return true;
                int pid;GetWindowThreadProcessId(h,out pid);string app;
                if(!kinds.TryGetValue(pid,out app))return true;
                if(skip.Contains(app) || (app=="Terminal" && skip.Contains(Agents.Claude) && skip.Contains(Agents.Gemini)))return true;
                var b=new StringBuilder(380);if(GetWindowText(h,b,b.Capacity)==0)return true;
                if(app=="Terminal"){
                    var title=b.ToString();
                    if(!skip.Contains(Agents.Claude) && Regex.IsMatch(title,@"\bClaude Code\b",RegexOptions.IgnoreCase))app=Agents.Claude;
                    else if(!skip.Contains(Agents.Gemini) && Regex.IsMatch(title,@"\bGemini CLI\b",RegexOptions.IgnoreCase))app=Agents.Gemini;
                    else return true;
                }
                int cloaked;DwmGetWindowAttribute(h,14,out cloaked,4);
                if(cloaked!=0)return true;
                RECT r;if(!GetWindowRect(h,out r) || (!IsIconic(h) && (r.R-r.L<220 || r.B-r.T<100)))return true;
                string name=b.ToString();
                if(name=="Default IME"||name=="MSCTFIME UI"||name=="Chrome Legacy Window"||name=="Media View")return true;
                apps.Add(new AppWindow{Hwnd=h,Title=Util.Clean(name),App=app,Pid=pid});
            }catch{}return true;
        },IntPtr.Zero);
        return apps;
    }
    public static bool Matches(AppWindow w,Item x){
        return w.App==x.App && x.Title.Length>=4 && w.Title.IndexOf(x.Title.Substring(0,Math.Min(12,x.Title.Length)),StringComparison.OrdinalIgnoreCase)>=0;
    }
    public static bool Foreground(IntPtr w){return w!=IntPtr.Zero && GetForegroundWindow()==w && IsWindowVisible(w) && !IsIconic(w);}
    public static bool Focused(AppWindow window){
        int pid;
        return window!=null && Foreground(window.Hwnd) && GetWindowThreadProcessId(window.Hwnd,out pid)!=0 && pid==window.Pid;
    }
    public static string Caption(IntPtr window){
        var text=new StringBuilder(512);
        return GetWindowText(window,text,text.Capacity)>0?Util.Clean(text.ToString(),510):"";
    }
    public static bool Show(IntPtr w){
        if(!IsWindowVisible(w))return false;
        if(IsIconic(w))ShowWindowAsync(w,9);
        return SetForegroundWindow(w)||GetForegroundWindow()==w;
    }
    public static bool Full(IntPtr own){
        var w=GetForegroundWindow();if(w==IntPtr.Zero || w==own || IsIconic(w))return false;
        var buf=new StringBuilder(80);GetClassName(w,buf,80);
        if(new[]{"Progman","WorkerW","Shell_TrayWnd","Shell_SecondaryTrayWnd"}.Contains(buf.ToString()))return false;
        RECT r;if(!GetWindowRect(w,out r))return false;
        var screen=System.Windows.Forms.Screen.FromHandle(own);
        if(System.Windows.Forms.Screen.FromHandle(w).DeviceName!=screen.DeviceName)return false;
        var b=screen.Bounds;
        return r.L<=b.Left && r.T<=b.Top && r.R>=b.Right && r.B>=b.Bottom;
    }
    // This only inspects the names of visible buttons in the four allow-listed applications.
    // No InvokePattern, input simulation, document access or screenshot capture.
    public static bool HasDecision(IEnumerable<string> labels){
        bool yes=false,no=false;
        foreach(string s in labels){
            string v=Regex.Replace(s.Trim().ToLowerInvariant(),@"\s+"," ");
            if(v.Length>60)continue;
            if(Regex.IsMatch(v,@"^(?:仅允许一次|仅本次允许|本次允许|允许一次|允许本次|仅此次允许|仅此次|批准一次|批准本次|同意一次|允许这一次|仅本次运行|是，继续|是，继续操作|allow once|allow this time|approve once|yes, proceed)(?:[（(，, ]|$)"))return true;
            if(Regex.IsMatch(v,@"^(允许|批准|同意|允许运行|允许执行|确认执行|接受并执行|允许此操作|始终允许|本次会话允许|允许本次会话|运行命令|approve|allow|always allow|run command|allow for this session|approve session|approve for this session|accept and run|allow this session)$"))yes=true;
            if(Regex.IsMatch(v,@"^(拒绝|拒绝执行|不允许|不同意|deny|reject|don't allow|decline|skip|跳过|不执行|禁止)$"))no=true;
        }
        return yes && no;
    }
    public static bool Buttons(IntPtr w){
        try{
            var root=AutomationElement.FromHandle(w);
            if(root==null)return false;
            var filter=new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),
                new PropertyCondition(AutomationElement.IsOffscreenProperty,false),new PropertyCondition(AutomationElement.IsEnabledProperty,true));
            var cache=new CacheRequest{AutomationElementMode=AutomationElementMode.None,TreeScope=TreeScope.Element};
            cache.Add(AutomationElement.NameProperty);
            using(cache.Activate()){
                var buttons=root.FindAll(TreeScope.Descendants,filter);
                return HasDecision(buttons.Cast<AutomationElement>().Select(b=>b.Cached.Name??""));
            }
        }catch{return false;}
    }
    public static string Link {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"任务灯.lnk");}}
    public static void SetStartup(bool enabled){
        if(!enabled){if(File.Exists(Link))File.Delete(Link);return;}
        var shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        var link=shell.GetType().InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{Link});
        var exe=Assembly.GetExecutingAssembly().Location;
        link.GetType().InvokeMember("TargetPath",BindingFlags.SetProperty,null,link,new object[]{exe});
        link.GetType().InvokeMember("WorkingDirectory",BindingFlags.SetProperty,null,link,new object[]{Path.GetDirectoryName(exe)});
        link.GetType().InvokeMember("Save",BindingFlags.InvokeMethod,null,link,null);
        Marshal.FinalReleaseComObject(link);Marshal.FinalReleaseComObject(shell);
    }
}
class Probe {
    volatile List<AppWindow> found=new List<AppWindow>();
    public volatile bool Enabled=true,Quit=false;
    public volatile string[] Disabled=Agents.All;
    public List<AppWindow> Latest(){return Enabled?found:new List<AppWindow>();}
    public void Start(){
        new Thread(()=>{
            while(!Quit){
                List<AppWindow> next=new List<AppWindow>();
                if(Enabled)try{
                    foreach(var w in Desktop.Windows(Disabled)){
                        if(!Disabled.Contains(w.App) && Desktop.Buttons(w.Hwnd)){
                            var prev=found.FirstOrDefault(a=>a.Hwnd==w.Hwnd);
                            if(prev!=null)w.Seen=prev.Seen;
                            next.Add(w);
                        }
                        if(Quit)return;
                    }
                }catch{}
                found=next;
                Thread.Sleep(next.Count>0?3500:8500);
            }
        }){IsBackground=true,Name="Button check",Priority=ThreadPriority.BelowNormal}.Start();
    }
}
}
