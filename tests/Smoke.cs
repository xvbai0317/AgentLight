using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace TaskLight {
partial class Host {
    StringBuilder log=new StringBuilder();
    void Verify(bool ok,string name){
        if(!ok)throw new Exception(name);
        log.AppendLine("PASS "+name);
    }
    public static int outcome;
    static Border FindMark(DependencyObject parent){
        var b=parent as Border;
        if(b!=null && b.Name=="MarkRead")return b;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){
            var mark=FindMark(VisualTreeHelper.GetChild(parent,i));
            if(mark!=null)return mark;
        }
        return null;
    }
    [STAThread] static int Main(){
        Desktop.SetProcessDPIAware();
        var a=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        Host h=new Host(a);
        a.Startup+=async (s,e)=>{
            try{
                h.opts=new Options{Buttons=false,Hotkey=false,HideFull=false,Private=true,TestFile=Path.Combine(TestFolder,"preferences.json")};
                h.results=new ResultBook(null);
                h.Start();h.clock.Stop();h.enabledGeneration++;
                h.RunTest();
                // Drain deferred deactivation from the tray menu before opening another panel.
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                await h.TestManualDetection();
                h.TestAppearance();
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                await h.RunForegroundTest();
            }catch(Exception ex){outcome=2;h.log.AppendLine(ex.ToString());}
            finally{h.Dispose();a.Shutdown();}
        };
        a.Run();
        Console.WriteLine(h.log.ToString());return outcome;
    }
    static Snapshot Fake(Stage stage){
        var examples=new[]{"Codex","TRAE","DSH","WorkBuddy"};
        var s=new Snapshot();foreach(string a in examples)s.Notices[a]="正常";
        for(int i=0;i<12;i++)s.Items.Add(new Item(examples[i%examples.Length],i.ToString()){State=i==0?stage:Stage.Done,Title="示例 "+i,At=DateTime.UtcNow.AddSeconds(-i*25)});
        return s;
    }
    static ToggleButton FindPin(DependencyObject root){
        var toggle=root as ToggleButton;
        if(toggle!=null && toggle.Name=="PinPanel")return toggle;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
            var pin=FindPin(VisualTreeHelper.GetChild(root,i));
            if(pin!=null)return pin;
        }
        return null;
    }
    async System.Threading.Tasks.Task TestPin(Window other){
        Reveal();panel.UpdateLayout();
        await System.Threading.Tasks.Task.Delay(100);
        var pin=FindPin(panel);
        Verify(pin!=null && pin.IsChecked==false && pin.ActualWidth>=28 && !opts.Pinned,"pin visible and initially off");
        ((IToggleProvider)new ToggleButtonAutomationPeer(pin)).Toggle();
        Verify(opts.Pinned && pin.IsChecked==true && Opened,"pin button switches on");
        var saved=Util.Json().Deserialize<Options>(File.ReadAllText(opts.TestFile));
        Verify(saved.Pinned && saved.Added.Length==opts.Added.Length,"pin stored with existing settings");
        board.Select(2);
        other.Activate();
        await System.Threading.Tasks.Task.Delay(180);
        Verify(other.IsActive && !panel.IsActive && Opened && panel.Topmost,"pinned panel stays on screen after switching windows");
        Refresh();panel.UpdateLayout();
        Verify(FindPin(panel).IsChecked==true && board.Filter==2 && other.IsActive,"refresh keeps pin, filter and external focus");
        SetFullScreen(true);
        Verify(!pill.IsVisible && !Opened && resumePanel,"full screen temporarily hides pin");
        SetFullScreen(false);panel.UpdateLayout();
        await System.Threading.Tasks.Task.Delay(150);
        Verify(Opened && pill.IsVisible && other.IsActive && board.Filter==2,"pinned view returns without taking focus");
        Reveal();panel.UpdateLayout();DismissTransientPanel();
        Verify(Opened,"navigation and repositioning preserve pin");
        managing=true;DrawPanel();panel.UpdateLayout();
        Verify(FindPin(panel).IsChecked==true,"tool manager shares pin state");
        BackToTasks();board.Close();
        Verify(!Opened && opts.Pinned,"explicit close works while pinned");
        SetFullScreen(true);SetFullScreen(false);
        Verify(!Opened,"full screen exit respects manual collapse");
        Toggle();panel.UpdateLayout();
        pin=FindPin(panel);
        Verify(pin.IsChecked==true && Opened,"manual reopen retains pin");
        ((IToggleProvider)new ToggleButtonAutomationPeer(pin)).Toggle();
        Verify(!opts.Pinned && Opened && !Util.Json().Deserialize<Options>(File.ReadAllText(opts.TestFile)).Pinned,"unpin restores transient mode");
        other.Activate();
        await System.Threading.Tasks.Task.Delay(180);
        Verify(other.IsActive && !Opened,"unpin restores outside-click dismissal");
    }
    async System.Threading.Tasks.Task RunForegroundTest(){
        Close();alert.Hide();
        var demo=new Window{Width=330,Height=106,Title="无关页面 - DeepSeek Harness",
            Content=new TextBlock{Text="任务灯测试窗口 · 验证从原应用直接查看",Margin=new Thickness(12)}};
        try{
            demo.Show();demo.Activate();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await TestPin(demo);
            var w=new AppWindow{App="DSH",Pid=Process.GetCurrentProcess().Id,Hwnd=new System.Windows.Interop.WindowInteropHelper(demo).Handle};
            var a=new Item("DSH","demo-first"){Title="示例甲",State=Stage.Done,At=DateTime.UtcNow,NativeUnread=true};
            var b=new Item("DSH","demo-second"){Title="示例乙",State=Stage.Done,At=DateTime.UtcNow,NativeUnread=true};
            var s=new Snapshot();s.Windows.Add(w);s.Items.Add(a);s.Items.Add(b);
            Update(s);
            await System.Threading.Tasks.Task.Delay(150);
            Verify(Desktop.Focused(w) && !Opened,"foreground sample active without TaskLight panel");
            WatchForeground(DateTime.UtcNow);
            for(int i=0;i<30 && checkingView;i++)await System.Threading.Tasks.Task.Delay(100);
            Verify(!checkingView && a.PendingResult && b.PendingResult,"unrelated foreground page leaves both unread");
            demo.Title="示例乙 - DeepSeek Harness";checkAgain=DateTime.MinValue;
            WatchForeground(DateTime.UtcNow);
            for(int i=0;i<40 && checkingView;i++)await System.Threading.Tasks.Task.Delay(100);
            Verify(!checkingView && a.PendingResult && !b.PendingResult && !Opened,"direct app view clears only the visible completed turn");
            demo.Title="示例甲 - DeepSeek Harness";checkAgain=DateTime.MinValue;
            WatchForeground(DateTime.UtcNow);
            await System.Threading.Tasks.Task.Delay(100);
            demo.Title="无关页面 - DeepSeek Harness";
            for(int i=0;i<40 && checkingView;i++)await System.Threading.Tasks.Task.Delay(100);
            Verify(!checkingView && a.PendingResult,"brief pass through another chat does not consume it");
        }finally{demo.Close();}
    }
    static readonly string TestFolder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-events");
    void RunTest(){
        var folder=TestFolder;
        Func<string,int> report=state=>Extra.Report(new[]{"--report","Agent demo","task_01",state,"单元测试"},folder);
        Verify(report("running")==0 && Extra.Read(folder).Single().State==Stage.Running,"custom running");
        Verify(report("waiting")==0 && Extra.Read(folder).Single().State==Stage.Waiting,"custom waiting");
        Verify(report("done")==0 && Extra.Read(folder).Single().State==Stage.Done,"custom done");
        Verify(report("clear")==0 && !Extra.Read(folder).Any(),"custom clear");
        Verify(Extra.Report(new[]{"--report","agent","../other","done","x"},folder)==3,"invalid id");
        pill.UpdateLayout();
        Verify(pill.IsVisible && pill.Topmost && OnScreen() && pill.ActualHeight>46 && pill.ActualWidth>160,"floating and within screen");
        log.AppendLine(pill.Left+" "+pill.Top+" "+pill.ActualWidth+" "+pill.ActualHeight);
        Update(Fake(Stage.Running));Verify(!alert.IsVisible && board.Unseen.Count==0,"no old notifications");
        Update(Fake(Stage.Waiting));Verify(alert.IsVisible && board.Unseen.Count==1 && !alert.IsActive,"non-activating decision alert");
        alert.Hide();
        Update(Fake(Stage.Waiting));Verify(!alert.IsVisible,"notification deduplication");
        Reveal();panel.UpdateLayout();
        Verify(Opened&&!alert.IsVisible && panel.ActualHeight>265 && panel.Top>=WorkArea().Top && panel.Left>=WorkArea().Left && panel.Top+panel.ActualHeight<=WorkArea().Bottom+2,"board bounds");
        log.AppendLine(panel.Left+" "+panel.Top+" "+panel.ActualWidth+" "+panel.ActualHeight);
        Verify(board.View.ScrollableHeight>0,"scrollable task list");
        board.Select(0);panel.UpdateLayout();
        Verify(((StackPanel)board.View.Content).Children.Count==1,"attention filter");
        board.Select(-1);panel.UpdateLayout();
        board.Acknowledge();Verify(board.Unseen.Count==0 && V.Counts(data)[0]==1,"read does not approve");
        Close();Verify(!Opened && pill.IsVisible,"collapse");
        Update(Fake(Stage.Running));Verify(!alert.IsVisible && V.Counts(data)[1]==1,"return to running");
        Update(Fake(Stage.Done));Verify(alert.IsVisible && board.Unseen.Count==1,"completion notification");
        var result=data.Items[0];
        Verify(V.Counts(data)[2]==1 && V.Counts(data)[3]==11 && result.Label=="已完成 · 未读","split result counters");
        Reveal();panel.UpdateLayout();
        Verify(result.PendingResult && board.Unseen.Count==1,"opening panel does not mark read");
        board.Select(2);panel.UpdateLayout();
        Verify(((StackPanel)board.View.Content).Children.Count==1,"unread-only filter");
        var markButton=FindMark(board.View);
        Verify(markButton!=null && markButton.ActualWidth>55,"visible inline mark-read button");
        var jump=board.Jump;bool navigated=false;board.Jump=row=>navigated=true;
        markButton.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Left){RoutedEvent=Mouse.MouseDownEvent});
        markButton.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,1,MouseButton.Left){RoutedEvent=Mouse.MouseUpEvent});
        panel.UpdateLayout();board.Jump=jump;
        Verify(Opened && !navigated && FindMark(board.View)==null,"inline read keeps panel open without launching");
        Verify(V.Counts(data)[2]==0 && V.Counts(data)[3]==12 && board.Unseen.Count==0,"single result read");
        SetRead(result,true);panel.UpdateLayout();
        Verify(V.Counts(data)[2]==1 && board.Unseen.Count==1,"restore unread");
        board.Select(3);panel.UpdateLayout();
        Verify(((StackPanel)board.View.Content).Children.Count==11,"history excludes unread");
        board.Acknowledge();panel.UpdateLayout();
        Verify(((StackPanel)board.View.Content).Children.Count==12 && !result.PendingResult,"read-all updates history");
        Close();
        Update(Fake(Stage.Running));Update(Fake(Stage.Done));
        Verify(V.Counts(data)[2]==1,"same conversation new result");
        SetRead(result);
        Verify(V.Counts(data)[2]==1,"old click cannot consume new result");
        var pending=data.Items.First();var before=pending.At;
        var next=Fake(Stage.Done);next.Items.First().At=before;next.Items.First().NativeUnread=false;
        Update(next);Verify(V.Counts(data)[2]==0 && board.Unseen.Count==0,"external read clears badge");
        var direct=Fake(Stage.Done);
        direct.Items[0].NativeUnread=true;direct.Items[1].NativeUnread=true;
        direct.Items[0].At=before.AddSeconds(4);
        Update(direct);
        var external=direct.Items[1].Copy();
        Verify(!Opened && V.Counts(data)[2]==2,"two results pending with panel closed");
        AcceptView(external);
        Verify(!Opened && V.Counts(data)[2]==1 && direct.Items[0].PendingResult && !direct.Items[1].PendingResult,"local app visit acknowledges only one result with panel closed");
        Update(direct);
        Verify(!direct.Items[1].PendingResult && !board.Unseen.Contains(external.Key),"stale native flag does not re-light badge");
        var echo=direct.Items[1].Copy();echo.At=echo.At.AddMilliseconds(30);
        direct.Items[1]=echo;Update(direct);
        Verify(!echo.PendingResult,"duplicate TRAE completion does not re-light badge");
        var latest=direct.Items[1].Copy();latest.Start=external.At.AddMilliseconds(200);latest.At=external.At.AddSeconds(1);
        direct.Items[1]=latest;Update(direct);AcceptView(external);
        Verify(latest.PendingResult && board.Unseen.Contains(latest.Key),"old direct visit cannot consume next turn");
        alert.Hide();opts.QuietUntil=DateTime.UtcNow.AddMinutes(30).Ticks;
        Update(Fake(Stage.Running));Update(Fake(Stage.Error));Verify(!alert.IsVisible && V.Counts(data)[0]==1,"quiet mode keeps errors");
        opts.Mini=true;DrawPill();pill.UpdateLayout();Verify(pill.ActualWidth==97,"mini mode");
        var area=WorkArea();pill.Top=area.Top+1;pill.Left=area.Left+2;Reveal();panel.UpdateLayout();
        Verify(panel.Top>pill.Top && panel.Left>=area.Left,"top-left docking");
        pill.Top=area.Bottom-55;pill.Left=area.Right-90;DrawPanel();panel.UpdateLayout();Verify(panel.Top+panel.ActualHeight<pill.Top+8,"bottom-right docking");
        Close();Settings(true);Verify(MenuVisible && menu.Items.Count>7,"tray menu");menu.IsOpen=false;
        Verify(Options.Load()!=null,"defaults");
        var options=Util.Json().Deserialize<Options>(Util.Json().Serialize(opts));Verify(options.Mini && options.Private && !options.Hotkey,"settings serialization");
        var storePath=Path.Combine(folder,"receipt-"+Guid.NewGuid().ToString("N")+".json");
        var book=new ResultBook(storePath);
        var prior=new Item("Codex","private-session-name"){State=Stage.Done,Title="private-title",At=DateTime.UtcNow.AddHours(-2)};
        book.Apply(prior,false);Verify(!prior.PendingResult,"no retroactive unknown results");
        prior.NativeUnread=true;book.Apply(prior,false);Verify(prior.PendingResult && book.Save(),"native unread persists");
        var disk=File.ReadAllText(storePath);
        Verify(!disk.Contains("private-title") && !disk.Contains("private-session-name"),"no titles or raw id persisted");
        var restored=new ResultBook(storePath);
        prior.NativeUnread=null;prior.PendingResult=false;
        restored.Apply(prior,false);Verify(prior.PendingResult,"restart keeps unread");
        restored.Mark(prior,false);Verify(restored.Save(),"save manual acknowledgement");
        prior.NativeUnread=true;
        new ResultBook(storePath).Apply(prior,false);Verify(!prior.PendingResult,"same result cannot be re-notified");
        prior.At=prior.At.AddMinutes(1);
        restored.Apply(prior,false);Verify(prior.PendingResult,"next turn ignores old mark");
        var newer=prior.Copy();newer.At=DateTime.UtcNow.AddMilliseconds(5);newer.NativeUnread=null;
        new ResultBook(storePath).Apply(newer,false);Verify(newer.PendingResult,"offline completion recovered");
        var stopped=new Item("DSH","interrupted"){State=Stage.Stopped,At=DateTime.UtcNow,NativeUnread=true};
        book.Apply(stopped,true);Verify(!stopped.PendingResult,"stopped excluded");
    }
    static T FindControl<T>(DependencyObject parent,string key) where T:FrameworkElement{
        var current=parent as T;
        if(current!=null && (current.Name==key || Equals(current.Tag,key)))return current;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){
            var child=FindControl<T>(VisualTreeHelper.GetChild(parent,i),key);
            if(child!=null)return child;
        }
        return null;
    }
    async System.Threading.Tasks.Task ClickDetect(){
        panel.UpdateLayout();
        var button=FindControl<Button>(panel,"DetectTools");
        if(button==null || !button.IsEnabled)throw new Exception("Missing detection button");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        for(int i=0;i<100 && discovering;i++)await System.Threading.Tasks.Task.Delay(20);
        if(discovering)throw new Exception("Detection timed out");
        panel.UpdateLayout();
    }
    void SelectTool(string name){
        var check=FindControl<CheckBox>(panel,name);
        if(check==null || check.ActualWidth<200)throw new Exception("Missing tool choice: "+name);
        ((IToggleProvider)new CheckBoxAutomationPeer(check)).Toggle();
    }
    static void ClickOn(Border button){
        button.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Left){RoutedEvent=Mouse.MouseDownEvent});
        button.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,1,MouseButton.Left){RoutedEvent=Mouse.MouseUpEvent});
    }
    // Render on transparent pixels so even a faint shadow in the positioning margin fails.
    void CheckEdges(string name,Border surface,int width,int radius,bool pillSurface=false){
        var slot=new Grid();
        slot.Children.Add(surface);
        slot.Measure(new Size(width,double.PositiveInfinity));
        double height=slot.DesiredSize.Height;
        slot.Arrange(new Rect(0,0,width,height));
        slot.UpdateLayout();
        foreach(double scale in new[]{1.0,1.25,1.5,2.0}){
            bool clean=(!pillSurface || height==54) && CleanEdge(slot,width,height,radius,scale,pillSurface);
            Verify(clean,"transparent exterior "+name+" dark="+V.Dark+" scale="+scale);
        }
    }
    static bool CleanEdge(Grid slot,int width,double height,int radius,double scale,bool solid){
        int w=(int)Math.Ceiling(width*scale),h=(int)Math.Ceiling(height*scale);
        var bitmap=new RenderTargetBitmap(w,h,96*scale,96*scale,PixelFormats.Pbgra32);
        bitmap.Render(slot);
        var pixels=new byte[w*h*4];
        bitmap.CopyPixels(pixels,w*4,0);
        // Allow one device pixel for antialiasing around the expected rounded rectangle.
        double limit=radius+1/scale;
        for(int y=0;y<h;y++){
            double py=(y+.5)/scale;
            double dy=Math.Max(0,Math.Max(7+radius-py,py-(height-9-radius)));
            for(int x=0;x<w;x++){
                if(pixels[(y*w+x)*4+3]==0)continue;
                double px=(x+.5)/scale;
                double dx=Math.Max(0,Math.Max(8+radius-px,px-(width-8-radius)));
                if(dx*dx+dy*dy>limit*limit)return false;
            }
        }
        // Guard against blank renders. Sample the fill above the glyphs.
        return pixels[((int)(11*scale)*w+w/2)*4+3]>=(solid?255:240);
    }
    void CheckAllEdges(){
        var sample=Fake(Stage.Running);
        CheckEdges("pill",V.Pill(sample,false,false,true,false,false),198,19,true);
        CheckEdges("mini",V.Pill(sample,false,true,true,false,false),97,19,true);
        CheckEdges("board",new Board().Create(sample),376,29);
        CheckEdges("welcome",new Board().Create(new Snapshot()),376,29);
        CheckEdges("manager",new Host(null).PreviewManager(),376,29);
        CheckEdges("preferences",new Host(null).PreviewPreferences(),376,29);
        CheckEdges("alert",V.Alert("","","",V.Gold,null,Fake(Stage.Waiting).Items[0]),334,23);
    }
    void CheckLogos(){
        var images=new System.Collections.Generic.HashSet<ImageSource>();
        foreach(string name in Agents.All){
            var icon=V.Badge(name);
            var brush=icon.Background as ImageBrush;
            Verify(brush!=null && brush.IsFrozen && images.Add(brush.ImageSource) &&
                brush.ImageSource.Width>0 && icon.Width==32 && icon.Height==32 &&
                V.Badge(name).Background==brush,"distinct cached application logo "+name);
        }
        Verify(!(V.Badge("MyAgent").Background is ImageBrush),"custom tools use generic icon");
    }
    void TestAppearance(){
        CheckLogos();
        opts.Private=false;
        data=Fake(Stage.Waiting);data.Items[0].Question="导航方案";
        data.Items[2].PendingResult=true;
        Reveal();panel.UpdateLayout();
        Verify(FindControl<Border>(panel,"Decision")!=null,"waiting task presented as a decision card");
        var input=FindControl<TextBox>(panel,"TaskSearch");
        Verify(input!=null&&input.ActualWidth>90,"search visible on task board");
        input.Focus();input.Text="导航";input.CaretIndex=1;
        Refresh();panel.UpdateLayout();
        Verify(input==board.Search && input.IsKeyboardFocusWithin && input.CaretIndex==1 && board.Query=="导航","background redraw preserves focused text box and caret");
        Verify(((StackPanel)board.View.Content).Children.Count==1 && FindControl<Border>(panel,"Decision")!=null,"question search narrows visible tasks");
        input.Text="coDEX";panel.UpdateLayout();
        Verify(((StackPanel)board.View.Content).Children.Count==3,"case insensitive tool search");
        input.Text="示例 11";panel.UpdateLayout();
        Verify(((StackPanel)board.View.Content).Children.Count==1 && board.View.ScrollableHeight==0,"title search and automatic scroll reset");
        TogglePrivate();panel.UpdateLayout();
        Verify(board.Query=="" && !Board.Matches(data.Items[0],"导航",true) && !Board.Matches(data.Items[0],"示例",true) &&
            Board.Matches(data.Items[0],"Codex",true),"privacy clears the query and prevents hidden content matches");
        TogglePrivate();
        board.Menu();panel.UpdateLayout();
        Verify(preferences && !managing && FindControl<Border>(panel,"Theme0")!=null,"preferences offer system appearance");
        foreach(int i in new[]{2,1,0}){
            ClickOn(FindControl<Border>(panel,"Theme"+i));panel.UpdateLayout();
            var saved=Options.Load(opts.TestFile);
            Verify((i==0 || V.Dark==(i==2)) && saved.Appearance==i && saved.Added.Length==9 && panel.ActualHeight<=WorkArea().Height,
                "appearance persisted with tools and layout "+i);
            if(i!=0)CheckAllEdges();
        }
        BackToTasks();Close();
        var wait=data.Items[0];
        ShowAlert("","","",V.Gold,wait);alert.UpdateLayout();
        ClickOn(FindControl<Border>(alert,"DismissAlert"));
        Verify(!Opened && !alert.IsVisible && wait.State==Stage.Waiting,"dismissing a notification does not open or resolve a task");
        ShowAlert("","","",V.Gold,wait);alert.UpdateLayout();ClickOn((Border)alert.Content);panel.UpdateLayout();
        Verify(Opened && board.FocusKey==wait.Key && board.Filter==0 && wait.State==Stage.Waiting,"decision alert opens matching filter without approval");
        Close();var unread=data.Items[2];
        ShowAlert("","","",V.Blue,unread);alert.UpdateLayout();ClickOn((Border)alert.Content);panel.UpdateLayout();
        Verify(Opened && board.FocusKey==unread.Key && board.Filter==2 && unread.PendingResult,"completion alert opens unread filter without marking it read");
        Close();
    }
    async System.Threading.Tasks.Task TestManualDetection(){
        int calls=0;
        string[] sample={"TRAE",Agents.Claude,"DSH"};
        detector=()=>{calls++;return sample;};
        data=new Snapshot();opts.Mini=false;opts.QuietUntil=0;
        Reveal();panel.UpdateLayout();
        Verify(Sources.Length==0 && board.Tools.Length==0 && Agents.All.All(probe.Disabled.Contains) &&
            FindControl<Button>(panel,"DetectTools")!=null,"fresh profile has no monitoring and offers detection");
        Manage();panel.UpdateLayout();
        Verify(calls==0 && detected==null && !alert.IsVisible && FindControl<Button>(panel,"AddTools")==null,"opening manager does not detect");
        BackToTasks();
        await ClickDetect();
        Verify(managing && calls==1 && Candidates.Length==3 && selected.Count==0 && Sources.Length==0 &&
            !FindControl<Button>(panel,"AddTools").IsEnabled && FindControl<CheckBox>(panel,"Codex")==null,"only detected tools shown and none prechecked");
        SelectTool("TRAE");
        Verify(selected.Contains("TRAE") && Sources.Length==0 && probe.Disabled.Contains("TRAE"),"checking alone does not monitor");
        BackToTasks();Manage();panel.UpdateLayout();
        Verify(calls==1 && detected==null && selected.Count==0 && Sources.Length==0,"back discards unconfirmed choices");
        await ClickDetect();
        SelectTool("TRAE");SelectTool(Agents.Claude);SelectTool("DSH");SelectTool("DSH");
        Refresh();panel.UpdateLayout();
        Verify(FindControl<CheckBox>(panel,"TRAE").IsChecked==true && selected.Count==2,"refresh preserves only staged selection");
        var add=FindControl<Button>(panel,"AddTools");
        Verify(add.IsEnabled && add.ActualHeight>24,"confirmation enabled after selection");
        add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));panel.UpdateLayout();
        Verify(Sources.SequenceEqual(new[]{"TRAE",Agents.Claude}) && probe.Disabled.Contains("DSH") &&
            !probe.Disabled.Contains("TRAE") && !probe.Disabled.Contains(Agents.Claude),"confirmation enables exactly chosen tools");
        await ClickDetect();
        Verify(Candidates.SequenceEqual(new[]{"DSH"}) && !selected.Any(),"recheck omits tools already added");
        SelectTool("DSH");await ClickDetect();
        Verify(!selected.Any() && !Sources.Contains("DSH") && !FindControl<Button>(panel,"AddTools").IsEnabled,"recheck discards unconfirmed selection");
        sample=Sources;await ClickDetect();
        Verify(!Candidates.Any() && FindControl<Button>(panel,"AddTools")==null && Sources.Length==2,"no duplicate choices when every match is added");
        ToggleSource("TRAE");
        var saved=Options.Load(opts.TestFile);
        Verify(saved.Added.SequenceEqual(Sources) && saved.Disabled.SequenceEqual(new[]{"TRAE"}) && probe.Disabled.Contains("TRAE"),"saved choices and pause survive restart");
        ToggleSource("TRAE");
        data.Items.Add(new Item("TRAE","test"));data.Windows.Add(new AppWindow{App="TRAE"});
        RemoveSource("TRAE");RemoveSource(Agents.Claude);
        Verify(Sources.Length==0 && !data.Items.Any() && !data.Windows.Any() && !Options.Load(opts.TestFile).Added.Any() &&
            Agents.All.All(probe.Disabled.Contains),"all tools removable, no stale windows or tasks");
        sample=new string[0];await ClickDetect();
        Verify(Candidates.Length==0 && Sources.Length==0 && !detectionFailed && FindControl<Button>(panel,"AddTools")==null,"empty result safe to retry");
        detector=()=>{throw new IOException();};await ClickDetect();
        Verify(detectionFailed && !Sources.Any() && !Candidates.Any(),"failed detection cannot reuse results");
        detector=()=>Agents.All;await ClickDetect();
        Verify(panel.ActualHeight<=WorkArea().Height && panel.Top>=WorkArea().Top && panel.Top+panel.ActualHeight<=WorkArea().Bottom+1,"picker fits work area");
        foreach(string agent in Agents.All)SelectTool(agent);
        AddSelected();BackToTasks();panel.UpdateLayout();
        Verify(Sources.Length==9 && board.Tools.Length==9 && panel.ActualHeight<WorkArea().Height,"nine tools after explicit selection");
        var legacy=Path.Combine(TestFolder,"legacy.json");
        File.WriteAllText(legacy,"{\"Disabled\":[\"Codex\"],\"Mini\":true,\"Discover\":true}");
        var old=Options.Load(legacy);
        Verify(old.Added.Length==0 && old.Mini && old.Disabled.Length==0,"upgrade with only implicit defaults stays empty");
        File.WriteAllText(legacy,"{\"Disabled\":[\"Codex\",\"Cursor\"],\"Added\":[\"Cursor\",\"Cursor\",\"unknown\"],\"Discover\":true,\"Ignored\":[\"Claude Code\"],\"Pinned\":true}");
        old=Options.Load(legacy);
        Verify(old.Added.SequenceEqual(new[]{"Cursor"}) && old.Disabled.SequenceEqual(old.Added) && old.Pinned,"upgrade preserves only explicit choices and settings");
    }
}
}
