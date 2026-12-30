using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Threading;
using System.Windows.Interop;
using System.Windows.Input;
using System.Diagnostics;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;
using System.Threading.Tasks;
using Path=System.IO.Path;
using Application=System.Windows.Application;

[assembly: AssemblyTitle("任务灯")]
[assembly: AssemblyProduct("任务灯 · TaskLight")]
[assembly: AssemblyVersion("1.5.0.0")]

namespace TaskLight {
class Options {
    internal string TestFile=null;
    public double Left=-10000,Top=-10000;
    public bool Mini=false,Private=false,Buttons=true,HideFull=true,Hotkey=false,Pinned=false;
    public string[] Disabled=new string[0],Added=new string[0];
    public long QuietUntil;
    public static string FileName {get{return Path.Combine(Util.Settings,"preferences.json");}}
    public static Options Load(string path=null){
        try{
            var o=Util.Json().Deserialize<Options>(File.ReadAllText(path??FileName));
            if(o==null || double.IsNaN(o.Left) || double.IsNaN(o.Top))return new Options();
            // In older profiles only Added records an explicit choice. Never infer consent from defaults.
            o.Added=Agents.Monitored(o.Added);
            o.Disabled=o.Added.Intersect(o.Disabled??new string[0]).ToArray();
            return o;
        }catch{return new Options();}
    }
    public void Save(){
        try{
            var path=TestFile??FileName;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path+".tmp",Util.Json().Serialize(this),Encoding.UTF8);
            if(File.Exists(path))File.Replace(path+".tmp",path,null);else File.Move(path+".tmp",path);
        }catch{}
    }
}
class Program {
    static Mutex gate;
    static EventWaitHandle wake;
    [STAThread]public static int Main(string[] args){
        Desktop.SetProcessDPIAware();
        try{
            if(args.Length>0 && args[0]=="--report")return Extra.Report(args);
            if(args.Length==2&&args[0]=="--preview"){Preview(args[1]);return 0;}
            if(args.Length==2&&args[0]=="--check"){
                File.WriteAllText(args[1],Checks.Run(true),Encoding.UTF8);return 0;
            }
            bool fresh;
            gate=new Mutex(true,@"Local\TaskLight.Desktop.v1",out fresh);
            wake=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\TaskLight.Show.v1");
            if(!fresh){wake.Set();return 0;}
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var host=new Host(app);
            var subscription=ThreadPool.RegisterWaitForSingleObject(wake,(s,timeout)=>app.Dispatcher.BeginInvoke(new Action(host.Reveal)),null,-1,false);
            app.DispatcherUnhandledException+=(s,e)=>{Record(e.Exception);e.Handled=true;};
            app.Startup+=(s,e)=>host.Start();
            app.Exit+=(s,e)=>{subscription.Unregister(null);host.Dispose();};
            app.Run();gate.ReleaseMutex();return 0;
        }catch(Exception e){
            Record(e);if(args.Length==0)MessageBox.Show("任务灯启动失败，请检查同目录组件及本机 .NET Framework 环境。","任务灯");return 2;
        }
    }
    static void Record(Exception e){
        try{
            Directory.CreateDirectory(Util.Settings);
            File.WriteAllText(Path.Combine(Util.Settings,"last-error.txt"),DateTime.Now.ToString("s")+" "+e.GetType().Name+" "+e.StackTrace);
        }catch{}
    }
    static void Preview(string folder){
        Directory.CreateDirectory(folder);
        var snap=new Snapshot();
        var now=DateTime.UtcNow;
        snap.Items.Add(new Item("TRAE","1"){State=Stage.Waiting,At=now.AddMinutes(-2),Title="首页改版 · 选择导航方案",Question="移动端使用底部导航还是侧边栏？",Hint="需要回复"});
        snap.Items.Add(new Item(Agents.Cursor,"2"){State=Stage.Done,At=now.AddMinutes(-4),Title="整理本周会议摘要",PendingResult=true});
        snap.Items.Add(new Item(Agents.Claude,"3"){State=Stage.Running,At=now.AddSeconds(-15),Title="修复导出文件的中文编码"});
        snap.Items.Add(new Item("TRAE","4"){State=Stage.Done,At=now.AddMinutes(-7),Title="核对采购清单与报价单"});
        foreach(var item in snap.Items)snap.Notices[item.App]="正常";
        var b=new Board{MaxList=390,Pinned=true,Tools=snap.Notices.Keys.ToArray()};b.Unseen.Add(snap.Items[1].Key);
        var card=b.Create(snap);
        var bg=new Grid{Background=new LinearGradientBrush(V.B("#354756").Color,V.B("#17222E").Color,55)};
        var pill=V.Pill(snap,true,false,true,false,false);pill.Width=192;pill.HorizontalAlignment=HorizontalAlignment.Right;
        var stack=V.Col(card,pill);stack.Width=376;stack.HorizontalAlignment=HorizontalAlignment.Center;stack.VerticalAlignment=VerticalAlignment.Center;
        bg.Children.Add(stack);
        var tip=V.Text("任务灯   /   示例任务",12,"#B0C5D6").Margin(30,0,0,37);tip.HorizontalAlignment=HorizontalAlignment.Left;tip.VerticalAlignment=VerticalAlignment.Bottom;bg.Children.Add(tip);
        V.Save(bg,Path.Combine(folder,"preview.png"),420,604);
        var demo=new Host(null);
        var picker=demo.PreviewManager();
        picker.Width=376;picker.HorizontalAlignment=HorizontalAlignment.Center;picker.VerticalAlignment=VerticalAlignment.Center;
        var backdrop=new Grid{Background=bg.Background};backdrop.Children.Add(picker);
        V.Save(backdrop,Path.Combine(folder,"tools.png"),416,600);
        var welcome=new Board().Create(new Snapshot());
        welcome.Width=376;welcome.VerticalAlignment=VerticalAlignment.Center;
        var initial=new Grid{Background=bg.Background};initial.Children.Add(welcome);
        V.Save(initial,Path.Combine(folder,"welcome.png"),416,380);
        V.Save(V.Brand(64),Path.Combine(folder,"mark.png"),64,64,1);
    }
}
partial class Host {
    Application app;
    Options opts=Options.Load();
    Probe probe=new Probe();
    Reader reader;
    Forms.NotifyIcon tray;
    Drawing.Icon icon;
    Window pill,panel,alert;
    Board board=new Board();
    ResultBook results=new ResultBook(Path.Combine(Util.Settings,"result-receipts.json"));
    bool receiptError;
    DispatcherTimer clock;
    Snapshot data=new Snapshot();
    IntPtr hwnd;
    ContextMenu menu;
    bool hidden,full,hot,scanning,first=true,disposed,drag,resetSources,resumePanel;
    DateTime toastEnd,nextScan=DateTime.MinValue,nextAge=DateTime.MinValue,overrideUntil=DateTime.MinValue;
    Point down;double dragLeft,dragTop;
    int enabledGeneration=0;
    string signature="",toastKey="";
    public Host(Application owner){app=owner;}
    bool Quiet {get{return opts.QuietUntil>DateTime.UtcNow.Ticks;}}
    bool Opened {get{return panel!=null && panel.IsVisible;}}
    bool MenuVisible {get{return menu!=null && menu.IsOpen;}}
    double Scale {get{var src=PresentationSource.FromVisual(pill);return src==null?1:src.CompositionTarget.TransformToDevice.M11;}}
    double PillWidth {get{return opts.Mini?86:192;}}
    Rect WorkArea(){
        var a=Forms.Screen.FromHandle(hwnd).WorkingArea;double d=Scale;
        return new Rect(a.X/d,a.Y/d,a.Width/d,a.Height/d);
    }
    Rect Primary(){
        var a=Forms.Screen.PrimaryScreen.WorkingArea;double d=Scale;
        return new Rect(a.X/d,a.Y/d,a.Width/d,a.Height/d);
    }
    Window Surface(double width,string name){
        var w=new Window{Title=name,Width=width,WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,
            ResizeMode=ResizeMode.NoResize,Topmost=true,ShowActivated=false,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.Manual,UseLayoutRounding=true,SnapsToDevicePixels=true};
        TextOptions.SetTextFormattingMode(w,TextFormattingMode.Display);return w;
    }
    public void Start(){
        reader=new Reader(opts.Disabled,opts.Added);
        pill=Surface(PillWidth,"任务灯");panel=Surface(376,"任务灯 · 任务动态");alert=Surface(316,"任务灯 · 提醒");
        panel.KeyDown+=(s,e)=>{if(e.Key==Key.Escape){if(managing)BackToTasks();else Close();}};
        panel.Deactivated+=(s,e)=>app.Dispatcher.BeginInvoke(new Action(()=>{
            if(!disposed && !opts.Pinned && !MenuVisible && !panel.IsActive && !pill.IsActive)Close();
        }));
        pill.MouseRightButtonUp+=(s,e)=>Settings();
        pill.MouseLeftButtonDown+=(s,e)=>{
            down=pill.PointToScreen(e.GetPosition(pill));dragLeft=pill.Left;dragTop=pill.Top;drag=false;pill.CaptureMouse();
        };
        pill.MouseMove+=(s,e)=>{
            if(!pill.IsMouseCaptured||e.LeftButton!=MouseButtonState.Pressed)return;
            var p=pill.PointToScreen(e.GetPosition(pill));Vector delta=p-down;
            if(!drag&&delta.Length>5){drag=true;DismissTransientPanel();}
            if(drag){
                pill.Left=dragLeft+delta.X/Scale;pill.Top=dragTop+delta.Y/Scale;
                if(Opened)Place(panel,false);
            }
        };
        pill.MouseLeftButtonUp+=(s,e)=>{
            if(!pill.IsMouseCaptured)return;
            pill.ReleaseMouseCapture();
            if(drag){Clamp(true);drag=false;Refresh();}else Toggle();
        };
        board.Manage=Manage;board.Detect=Detect;board.Jump=Jump;board.More=RowMenu;board.ReadOne=row=>SetRead(row);board.Source=Connections;board.ToggleQuiet=ToggleQuiet;
        board.Close=Close;board.Menu=()=>Settings();board.Acknowledge=ReadAll;board.PinChanged=SetPinned;
        board.Select=id=>{board.Scroll=0;board.Filter=id;DrawPanel();};
        hwnd=new WindowInteropHelper(pill).EnsureHandle();
        HwndSource.FromHwnd(hwnd).AddHook(Message);
        SetupKey();
        clock=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(600)};
        clock.Tick+=(s,e)=>Tick();
        icon=Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
        tray=new Forms.NotifyIcon{Text="任务灯",Icon=icon,Visible=true};
        tray.MouseClick+=(s,e)=>app.Dispatcher.BeginInvoke(new Action(()=>{
            if(e.Button==Forms.MouseButtons.Right)Settings(true);
            else if(e.Button==Forms.MouseButtons.Left){if(!pill.IsVisible)Reveal();else Toggle();}
        }));
        probe.Enabled=opts.Buttons;probe.Disabled=Excluded;probe.Start();
        DrawPill();
        pill.Left=opts.Left;pill.Top=opts.Top;
        if(!OnScreen())DefaultPosition();
        full=opts.HideFull && Desktop.Full(hwnd);
        if(!full)pill.Show();
        Clamp(false);
        clock.Start();Tick();
    }
    bool OnScreen(){
        var scale=Scale;return Forms.Screen.AllScreens.Any(m=>m.WorkingArea.Contains((int)((pill.Left+PillWidth/2)*scale),(int)((pill.Top+26)*scale)));
    }
    void DefaultPosition(){var a=Primary();pill.Left=a.Right-PillWidth-16;pill.Top=a.Bottom-54-16;}
    void Clamp(bool save){
        if(!OnScreen())DefaultPosition();
        var a=WorkArea();
        pill.Left=Math.Max(a.Left-3,Math.Min(a.Right-PillWidth+3,pill.Left));
        pill.Top=Math.Max(a.Top-2,Math.Min(a.Bottom-50,pill.Top));
        if(save){opts.Left=pill.Left;opts.Top=pill.Top;opts.Save();}
    }
    void SetupKey(){
        if(hot)Desktop.UnregisterHotKey(hwnd,22);
        hot=opts.Hotkey && Desktop.RegisterHotKey(hwnd,22,0x4003,0x78);
    }
    IntPtr Message(IntPtr w,int msg,IntPtr p,IntPtr l,ref bool done){
        if(msg==0x312 && p.ToInt32()==22){if(Opened)Close();else Reveal();done=true;}
        if(msg==0x7e || msg==0x2e0)app.Dispatcher.BeginInvoke(new Action(()=>{Clamp(false);Refresh();}));
        return IntPtr.Zero;
    }
    void SetPinned(bool pinned){
        opts.Pinned=board.Pinned=pinned;
        opts.Save();
    }
    void DismissTransientPanel(){
        if(!opts.Pinned)Close();
        alert.Hide();
    }
    void SetFullScreen(bool value){
        if(full==value || drag)return;
        full=value;
        if(full){
            resumePanel=Opened && opts.Pinned;
            if(resumePanel)panel.Hide();else Close();
            alert.Hide();pill.Hide();
        }else if(!hidden){
            pill.Show();
            if(resumePanel && opts.Pinned){
                // ShowActivated is false. Returning from full screen must not steal focus.
                DrawPanel();panel.Show();nextAge=DateTime.UtcNow.AddSeconds(25);
            }
            resumePanel=false;DrawPill();
        }
    }
    void Tick(){
        if(disposed)return;
        DateTime now=DateTime.UtcNow;
        if(alert.IsVisible && now>toastEnd)alert.Hide();
        SetFullScreen(opts.HideFull && now>overrideUntil && Desktop.Full(hwnd));
        if(!Quiet && opts.QuietUntil!=0){opts.QuietUntil=0;opts.Save();Refresh();}
        if(Opened && now>nextAge && !MenuVisible){nextAge=now.AddSeconds(25);DrawPanel();}
        WatchForeground(now);
        if(now>=nextScan && !scanning){
            scanning=true;nextScan=now.AddSeconds(3);
            var current=reader;int generation=enabledGeneration;
            Task.Run(()=>current.Scan(probe.Latest())).ContinueWith(task=>{
                if(disposed)return;
                app.Dispatcher.BeginInvoke(new Action(()=>{
                    scanning=false;if(disposed || generation!=enabledGeneration)return;
                    if(task.IsFaulted){var ignore=task.Exception;return;}
                    Update(task.Result);
                }));
            });
        }
    }
    void Update(Snapshot fresh){
        var old=data.Items.ToDictionary(x=>x.Key,x=>x);
        var incoming=new List<Item>();
        foreach(var r in fresh.Items){
            Item prev;bool known=old.TryGetValue(r.Key,out prev);
            bool changed=known?prev.State!=r.State || (r.State==Stage.Done && r.At>prev.At.AddSeconds(3)):r.At>DateTime.UtcNow.AddMinutes(-2);
            bool live=!first && !resetSources;
            bool newResult=results.Apply(r,live && known && prev.State!=Stage.Done && prev.State!=Stage.Unclear);
            if(r.State==Stage.Done){
                if(r.PendingResult)board.Unseen.Add(r.Key);else board.Unseen.Remove(r.Key);
                if(live && newResult)incoming.Add(r);
            }else if(r.State==Stage.Waiting||r.State==Stage.Error){
                if(live && changed){incoming.Add(r);board.Unseen.Add(r.Key);}
            }else board.Unseen.Remove(r.Key);
        }
        receiptError=!results.Save();
        if(first)incoming.AddRange(fresh.Items.Where(i=>i.State==Stage.Waiting));
        board.Unseen.RemoveWhere(k=>!fresh.Items.Any(i=>i.Key==k));
        if(alert.IsVisible && toastKey!="" && !fresh.Items.Any(x=>x.Key==toastKey && (x.PendingResult || x.State==Stage.Waiting || x.State==Stage.Error)))alert.Hide();
        first=false;resetSources=false;data=fresh;
        var interval=TimeSpan.FromMilliseconds(data.Items.Any(r=>r.PendingResult)?300:600);
        if(clock.Interval!=interval)clock.Interval=interval;
        string sig=string.Join("|",data.Items.Select(x=>x.Key+x.State+x.PendingResult+x.Short+x.Window+x.Question+x.Hint+Util.Ago(x.At)))+string.Join("|",data.Notices.Select(x=>x.Key+x.Value))+string.Join(",",data.Windows.Select(w=>w.Hwnd.ToString()))+receiptError;
        if(sig!=signature){signature=sig;Refresh();}
        if(!Quiet && incoming.Count>0 && !Opened && !hidden && !full && !MenuVisible){
            var r=incoming[0];string title=r.App+"  ·  "+r.Label;
            if(incoming.Count>1)title+="    另有 "+(incoming.Count-1)+" 条动态";
            ShowAlert(title,opts.Private?"点击查看任务动态":Util.Fallback(r.Question,r.Short),r.State==Stage.Done?"mail":"wait",V.Accent(r.State),r.Key);
        }
    }
    void DrawPill(){
        if(drag)return;
        var nums=V.Counts(data);
        bool broken=receiptError || data.Notices.Any(x=>x.Value!="正常" && x.Value!="已暂停");
        pill.Width=PillWidth;
        pill.Content=V.Pill(data,Opened,opts.Mini,board.Unseen.Count>0,Quiet,broken);
        tray.Text="任务灯  需关注 "+V.Count(nums[0])+"  执行中 "+V.Count(nums[1])+"  待查看 "+V.Count(nums[2])+"  已结束 "+V.Count(nums[3])+(Quiet?"  静音中":"");
    }
    void Refresh(){DrawPill();if(Opened)DrawPanel();}
    void Place(Window w,bool detailed){
        var a=WorkArea();double roomAbove=pill.Top-a.Top,roomBelow=a.Bottom-pill.Top-54;
        bool above=roomAbove>roomBelow;
        if(detailed){
            board.Privacy=opts.Private;board.Quiet=Quiet;board.Pinned=opts.Pinned;
            double ver=Math.Max(roomAbove,roomBelow);
            board.Tools=Sources;
            board.MaxList=Math.Min(389,Math.Max(130,(ver<430?a.Height:ver)-222-(Sources.Length>4?36:0)));
            w.Content=managing?Manager():board.Create(data);
        }
        var el=(FrameworkElement)w.Content;el.Measure(new Size(w.Width,Double.PositiveInfinity));double h=el.DesiredSize.Height;
        bool right=pill.Left+PillWidth/2>a.Left+a.Width/2;
        double x=right?pill.Left+PillWidth-w.Width:pill.Left;
        double y=above?pill.Top-h+4:pill.Top+50;
        if(Math.Max(roomAbove,roomBelow)<h-4){
            x=right?pill.Left-w.Width+6:pill.Left+PillWidth-6;y=pill.Top-h/2+27;
        }
        w.Left=Math.Max(a.Left,Math.Min(a.Right-w.Width,x));w.Top=Math.Max(a.Top,Math.Min(a.Bottom-h,y));
    }
    void DrawPanel(){Place(panel,true);}
    void ShowAlert(string title,string note,string icon,string color,string key=""){
        if(!pill.IsVisible)return;
        toastKey=key;
        var view=V.Alert(title,note,icon,color);view.Cursor=Cursors.Hand;
        view.MouseLeftButtonUp+=(s,e)=>{alert.Hide();Reveal();};
        view.MouseRightButtonUp+=(s,e)=>alert.Hide();
        alert.Content=view;Place(alert,false);toastEnd=DateTime.UtcNow.AddSeconds(5);alert.Show();
    }
    public void Reveal(){
        EndManagement();resumePanel=false;
        hidden=false;full=false;overrideUntil=DateTime.UtcNow.AddSeconds(3);
        if(!pill.IsVisible)pill.Show();
        Clamp(false);alert.Hide();
        if(!Opened){board.Filter=-1;board.Scroll=0;}
        DrawPanel();panel.Show();panel.Activate();panel.Focus();DrawPill();nextAge=DateTime.UtcNow.AddSeconds(25);
    }
    void Toggle(){if(Opened)Close();else Reveal();}
    void Close(){resumePanel=false;EndManagement();if(panel!=null && panel.IsVisible)panel.Hide();if(tray!=null && !disposed)DrawPill();}
    void ToggleQuiet(){opts.QuietUntil=Quiet?0:DateTime.UtcNow.AddMinutes(30).Ticks;opts.Save();alert.Hide();Refresh();}
    int jumpNumber;
    readonly LocalViews localViews=new LocalViews();
    IntPtr probedWindow;
    DateTime checkAgain;
    bool checkingView;
    int readVersion;
    async void WatchForeground(DateTime now){
        if(checkingView || !data.Items.Any(r=>r.PendingResult))return;
        var window=data.Windows.FirstOrDefault(Desktop.Focused);
        if(window==null){probedWindow=IntPtr.Zero;return;}
        if(window.Hwnd==probedWindow && now<checkAgain)return;
        if(!data.Items.Any(r=>r.App==window.App && r.PendingResult) || Excluded.Contains(window.App))return;
        probedWindow=window.Hwnd;checkAgain=now.AddMilliseconds(900);
        var rows=data.Items.Where(r=>r.App==window.App).Select(r=>r.Copy()).ToArray();
        bool single=data.Windows.Count(w=>w.App==window.App)==1;
        int revision=readVersion,generation=enabledGeneration;
        checkingView=true;
        try{
            var match=await Task.Run(()=>localViews.Find(window,rows,single));
            if(match==null || !match.PendingResult || disposed || !Desktop.Focused(window))return;
            await Task.Delay(320);
            if(disposed || revision!=readVersion || generation!=enabledGeneration || !Desktop.Focused(window))return;
            var again=await Task.Run(()=>localViews.Find(window,rows,single));
            if(disposed || revision!=readVersion || generation!=enabledGeneration || !Desktop.Focused(window))return;
            if(!LocalViews.SameResult(match,again))return;
            AcceptView(match);
        }catch(Exception){/* Unavailable accessibility data leaves the result unread. */}
        finally{checkingView=false;}
    }
    void AcceptView(Item match){
        var latest=data.Items.FirstOrDefault(r=>r.Key==match.Key);
        if(LocalViews.SameResult(match,latest))SetRead(latest,false,false);
    }
    void SetRead(Item selected,bool pending=false,bool manual=true){
        var current=data.Items.FirstOrDefault(x=>x.Key==selected.Key);
        if(current==null || current.State!=selected.State || current.At!=selected.At)return;
        if(current.State==Stage.Done){
            readVersion++;
            results.Mark(current,pending,manual);receiptError=!results.Save();
            if(!pending && alert.IsVisible && toastKey==current.Key)alert.Hide();
        }
        if(current.PendingResult)board.Unseen.Add(current.Key);else board.Unseen.Remove(current.Key);
        signature="";Refresh();
    }
    void ReadAll(){
        readVersion++;
        foreach(var row in data.Items.Where(i=>i.PendingResult))results.Mark(row,false);
        receiptError=!results.Save();
        board.Unseen.Clear();signature="";Refresh();
    }
    async void Launch(Item row,AppWindow w){
        int token=++jumpNumber;
        DismissTransientPanel();
        if(!Desktop.Show(w.Hwnd)){ShowAlert("无法切换到 "+w.App,"请在任务栏选择原窗口","wait",V.Gold);return;}
        if(row==null)return;
        if(row.App=="DSH" && row.Id.StartsWith("session-")){
                bool unique=row.Title!="" && data.Items.Count(i=>i.App=="DSH" && i.Title==row.Title)==1;
                bool single=data.Windows.Count(i=>i.App=="DSH")==1;
                bool selected=await Task.Run(()=>Navigation.ConfirmDsh(row,w,unique,single));
            if(disposed || token!=jumpNumber)return;
            if(!selected){
                if(!Opened)ShowAlert("已打开 DSH 窗口","无法唯一定位对话，请在侧栏核对标题","wait",V.Gold);
                return;
            }
        }
        if(row.State!=Stage.Done || row.App=="DSH")SetRead(row);
    }
    void Jump(Item x){
        if(Navigation.Link(x)!=""){OpenConversation(x);return;}
        JumpWindow(x);
    }
    async void OpenConversation(Item x){
        int token=++jumpNumber;
        var started=DateTime.UtcNow;
        DismissTransientPanel();
        if(!Navigation.OpenLink(x)){
            ShowAlert("无法打开 "+x.App+" 对话","右键任务可选择窗口或复制标题","wait",V.Gold);return;
        }
        if(x.App=="Codex"){
            bool verified=await Task.Run(()=>Navigation.ConfirmCodex(x.Id,started));
            if(disposed || token!=jumpNumber)return;
            if(!verified){
                if(!Opened)ShowAlert("未确认 Codex 对话切换","请核对对话标题，右键任务可复制标题","wait",V.Gold);
                return;
            }
        }
        if(x.State!=Stage.Done || x.App=="Codex")SetRead(x);
    }
    void RowMenu(Item row){
        var m=NewMenu();
        Add(m,Navigation.Label(row),()=>Jump(row));
        if(row.State==Stage.Done)
            Add(m,row.PendingResult?"标为已读":"标为未读",()=>SetRead(row,!row.PendingResult));
        if(Agents.All.Contains(row.App) && (Navigation.Link(row)!="" || row.App=="DSH"))
            Add(m,"仅切换到应用窗口",()=>JumpWindow(row,true));
        if(row.Title!=""&&!opts.Private)Add(m,"复制对话标题",()=>Clipboard.SetText(row.Title));
        if(row.App=="Codex" && Navigation.Link(row)!="")Add(m,"复制 Codex 对话链接",()=>Clipboard.SetText(Navigation.Link(row)));
        string sid=row.App=="TRAE"?Navigation.TraeSession(row):row.Id;
        if(sid!="" && !sid.StartsWith("dialog-") && Agents.All.Contains(row.App))Add(m,"复制会话 ID",()=>Clipboard.SetText(sid));
        OpenMenu(m);
    }
    void JumpWindow(Item x,bool only=false){
        if(!Agents.All.Contains(x.App)){
            var target=Extra.Target(x);
            if(target!=IntPtr.Zero)Launch(x,new AppWindow{Hwnd=target,App=x.App});
            else{
                var m=NewMenu();Add(m,x.App+"   ·   "+x.Label,null);
                Add(m,"未提供可用的窗口进程号，请在原工具中查看",null);
                Add(m,"标为已读",()=>SetRead(x));OpenMenu(m);
            }
            return;
        }
        var choices=Desktop.Windows(Excluded).Where(w=>w.App==x.App && (x.App!="TRAE"||x.TargetPid==0||w.Pid==x.TargetPid)).ToList();
        var match=choices.FirstOrDefault(w=>w.Hwnd==x.Window)??choices.FirstOrDefault(w=>Desktop.Matches(w,x));
        if(match!=null || choices.Count==1){Launch(only?null:x,match??choices[0]);return;}
        if(choices.Count==0){Connections(x.App);return;}
        var chooser=NewMenu();Add(chooser,"选择 "+x.App+" 窗口",null);AppendWindows(chooser,choices,only?null:x);OpenMenu(chooser);
    }
    void AppendWindows(ContextMenu m,List<AppWindow> choices,Item item=null){
        int n=1;
        foreach(var w in choices){var dest=w;
            Add(m,opts.Private?"切换到窗口 "+n:"↗  "+Util.Clean(w.Title.Replace("_","__"),34),()=>Launch(item,dest));n++;
        }
    }
    ContextMenu NewMenu(){
        if(MenuVisible)menu.IsOpen=false;
        var m=new ContextMenu{FontFamily=new FontFamily("Microsoft YaHei UI"),FontSize=13,Padding=new Thickness(4),Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint};
        m.Closed+=(s,e)=>{if(menu==m)menu=null;};return m;
    }
    void Add(ContextMenu m,string name,Action click,bool? mark=null){
        var option=new MenuItem{Header=name,IsEnabled=click!=null,IsCheckable=mark.HasValue,IsChecked=mark??false,Padding=new Thickness(9,6,10,6)};
        if(click!=null)option.Click+=(s,e)=>{try{click();}catch{MessageBox.Show("这项操作未能完成，请检查系统权限或文件位置。","任务灯");}};
        m.Items.Add(option);
    }
    void OpenMenu(ContextMenu m){menu=m;menu.IsOpen=true;}
    void Connections(string name){
        var choices=Desktop.Windows(Excluded).Where(w=>w.App==name).ToList();
        var m=NewMenu();string state;
        if(!data.Notices.TryGetValue(name,out state))state="检查中";
        Add(m,name+"    ·    "+state,null);
        if(name=="TRAE")Add(m,"已接入 "+data.TraeProfiles+" 个独立数据目录及默认目录",null);
        Add(m,Agents.Info(name),null);
        if(choices.Count==0)Add(m,"没有可切换的窗口，请先打开原工具",null);
        else AppendWindows(m,choices);
        m.Items.Add(new Separator());
        bool paused=opts.Disabled.Contains(name);
        Add(m,paused?"恢复监测":"暂停监测此工具",()=>ToggleSource(name));
        Add(m,"从监测列表移除",()=>RemoveSource(name));
        OpenMenu(m);
    }
    void Settings(bool fromTray=false){
        var m=NewMenu();
        if(receiptError)Add(m,"未读记录暂时无法保存",null);
        if(fromTray)Add(m,"打开任务面板",Reveal);
        Add(m,"管理工具 · "+Sources.Length+" 个已接入",Manage);
        Add(m,"检测工具",Detect);
        m.Items.Add(new Separator());
        Add(m,Quiet?"恢复提醒":"安静 30 分钟",ToggleQuiet,Quiet);
        Add(m,"仅显示优先状态",()=>{double old=PillWidth;opts.Mini=!opts.Mini;pill.Left+=old-PillWidth;Refresh();Clamp(true);},opts.Mini);
        Add(m,"隐藏任务标题和问题",()=>{opts.Private=!opts.Private;opts.Save();alert.Hide();Refresh();},opts.Private);
        Add(m,"全屏时自动隐藏",()=>{opts.HideFull=!opts.HideFull;opts.Save();},opts.HideFull);
        Add(m,"辅助检测可见审批按钮",()=>{opts.Buttons=!opts.Buttons;probe.Enabled=opts.Buttons;opts.Save();nextScan=DateTime.MinValue;},opts.Buttons);
        Add(m,"快捷键 Ctrl + Alt + F9"+(opts.Hotkey&&!hot?"（被占用）":""),()=>{opts.Hotkey=!opts.Hotkey;SetupKey();opts.Save();},hot);
        bool auto=File.Exists(Desktop.Link);Add(m,"登录时启动",()=>Desktop.SetStartup(!auto),auto);
        m.Items.Add(new Separator());
        Add(m,"恢复到屏幕右下角",()=>{DefaultPosition();Clamp(true);hidden=false;pill.Show();Refresh();});
        if(!hidden)Add(m,"隐藏到托盘",()=>{hidden=true;Close();alert.Hide();pill.Hide();});
        Add(m,"退出任务灯",()=>app.Shutdown());OpenMenu(m);
    }
    public void Dispose(){
        disposed=true;probe.Quit=true;if(clock!=null)clock.Stop();
        if(hot)Desktop.UnregisterHotKey(hwnd,22);
        if(tray!=null){tray.Visible=false;tray.Dispose();}if(icon!=null)icon.Dispose();
    }
}
}
