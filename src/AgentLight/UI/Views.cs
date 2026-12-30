using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Shapes;
using System.Windows.Media.Effects;
using Path=System.Windows.Shapes.Path;
using Color=System.Windows.Media.Color;

namespace TaskLight {
static class V {
    public const string Base="#141A21",Edge="#34404C",Ink="#F2F6FC",Muted="#9EAEBF",Low="#8192A7",Mint="#65E2C3",Gold="#FFCA72",Blue="#92B9FF",Red="#FF928F";
    static Dictionary<string,SolidColorBrush> palette=new Dictionary<string,SolidColorBrush>();
    public static SolidColorBrush B(string col){
        if(!palette.ContainsKey(col)){
            var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(col));b.Freeze();palette[col]=b;
        }
        return palette[col];
    }
    public static TextBlock Text(string t,double size=13,string color=Ink,bool strong=false){
        return new TextBlock{Text=t,FontSize=size,FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,
            FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI, Microsoft YaHei"),Foreground=B(color),
            VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap};
    }
    public static StackPanel H(params UIElement[] items){var s=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};foreach(var i in items)s.Children.Add(i);return s;}
    public static StackPanel Col(params UIElement[] items){var s=new StackPanel();foreach(var i in items)s.Children.Add(i);return s;}
    public static Border Box(UIElement inside,string bg,int radius,double x=0,double y=0){
        return new Border{Child=inside,Background=B(bg),CornerRadius=new CornerRadius(radius),Padding=new Thickness(x,y,x,y)};
    }
    public static T Margin<T>(this T e,double left,double top=0,double right=0,double bottom=0) where T:FrameworkElement{
        e.Margin=new Thickness(left,top,right,bottom);return e;
    }
    public static Grid Split(FrameworkElement l,FrameworkElement fill,FrameworkElement r){
        Grid g=new Grid();
        foreach(var w in new[]{GridLength.Auto,new GridLength(1,GridUnitType.Star),GridLength.Auto})g.ColumnDefinitions.Add(new ColumnDefinition{Width=w});
        var items=new[]{l,fill,r};
        for(int i=0;i<3;i++)if(items[i]!=null){Grid.SetColumn(items[i],i);g.Children.Add(items[i]);}
        return g;
    }
    public static Border Dot(string color,int dim=6){
        return new Border{Background=B(color),CornerRadius=new CornerRadius(dim),Width=dim,Height=dim,VerticalAlignment=VerticalAlignment.Center};
    }
    public static FrameworkElement Glyph(string name,string color,double size=16){
        string d;double thickness=1.8;
        switch(name){
            case "next":d="M8,5 L15,12 8,19";break;
            case "up":d="M5,15 L12,8 19,15";break;
            case "down":d="M5,9 L12,16 19,9";break;
            case "go":d="M6,18 L18,6 M6,6 H18 V18";break;
            case "close":d="M6,6 L18,18 M18,6 L6,18";break;
            case "pin":d="M6,3 H18 M8,3 V9 Q8,10 6,11.5 Q4.5,12.5 4.5,15 H19.5 Q19.5,12.5 18,11.5 Q16,10 16,9 V3 M12,15 V22";break;
            case "more":d="M4,12 L4.1,12 M12,12 L12.1,12 M20,12 L20.1,12";thickness=3.6;break;
            case "bell":d="M4,17 Q6,14 6,10 V9 A6,6 0 0 1 18,9 V10 Q18,14 20,17 Z M10,20 Q12,22 14,20";break;
            case "silent":d="M3,3 L21,21 M6,6 Q5,9 6,11 Q6,14 4,17 H17 M10,20 Q12,22 14,20 M10,3 A6,6 0 0 1 18,9 V11 L19,13";break;
            case "wait":d="M12,2 A10,10 0 1 1 11.99,2 M12,7 V13 M12,16.9 V17";thickness=2.15;break;
            case "run":d="M4,10 V16 M10,4 V20 M16,7 V17 M22,10 V13";thickness=2.8;break;
            case "done":d="M3,12 L9.2,18 21,5.8";thickness=2.8;break;
            case "mail":d="M4,4.5 H20 Q22,4.5 22,6.5 V17.5 Q22,19.5 20,19.5 H4 Q2,19.5 2,17.5 V6.5 Q2,4.5 4,4.5 Z M3,6 L12,13 L21,6";thickness=2;break;
            case "seen":d="M1,13 L6,18 16,6 M11,16 L13,18 23,6";break;
            case "stop":d="M8,5 V19 M16,5 V19";thickness=3;break;
            case "logo":d="M2.5,13 H6.5 L10,4 14,20 17.5,11 H21.5";thickness=2.6;break;
            default:d="M4,12 H20";break;
        }
        var frame=new Canvas{Width=24,Height=24};
        frame.Children.Add(new Path{Data=Geometry.Parse(d),Stroke=B(color),StrokeThickness=thickness,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
        return new Viewbox{Child=frame,Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center};
    }
    public static Border Brand(int dim){
        var b=Box(Glyph("logo","#092F2C",dim*.76),Mint,dim/3);b.Width=dim;b.Height=dim;b.VerticalAlignment=VerticalAlignment.Center;
        b.Background=new LinearGradientBrush(B("#94F6CE").Color,B("#44CECC").Color,52);return b;
    }
    public static Border Click(Border b,Action action,string tip,string hover="#273441"){
        var initial=b.Background;b.Cursor=Cursors.Hand;
        if(!string.IsNullOrWhiteSpace(tip)){b.ToolTip=tip;ToolTipService.SetInitialShowDelay(b,400);ToolTipService.SetShowDuration(b,9500);}
        b.MouseEnter+=(s,e)=>b.Background=B(hover);
        b.MouseLeave+=(s,e)=>b.Background=initial;
        bool down=false;
        b.MouseLeftButtonDown+=(s,e)=>{down=true;e.Handled=true;};
        b.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;if(down){down=false;action();}};
        b.MouseLeave+=(s,e)=>down=false;
        return b;
    }
    public static Border Button(string icon,string tip,Action action,bool active=false){
        var b=Box(Glyph(icon,active?Gold:Muted,17),active?"#3F3426":"Transparent",9);b.Width=30;b.Height=30;
        return Click(b,action,tip);
    }
    public static Button ActionButton(string name,string label,Action action,bool primary=true){
        string fill=primary?Mint:"#203635";
        var face=Box(Text(label,12.5,primary?"#0D322E":Mint,true),fill,9,16,8);
        var button=new Button{
            Name=name,Content=face,Cursor=Cursors.Hand,
            Template=new ControlTemplate(typeof(Button)){VisualTree=new FrameworkElementFactory(typeof(ContentPresenter))}
        };
        System.Windows.Automation.AutomationProperties.SetName(button,label);
        button.Click+=(s,e)=>{if(action!=null)action();};
        button.MouseEnter+=(s,e)=>face.Background=B(primary?"#96F1D9":"#28514D");
        button.MouseLeave+=(s,e)=>face.Background=B(fill);
        button.IsEnabledChanged+=(s,e)=>button.Opacity=button.IsEnabled?1:.4;
        return button;
    }
    public static ToggleButton PinButton(bool pinned,Action<bool> changed){
        var button=new ToggleButton{
            Name="PinPanel",Width=30,Height=30,Cursor=Cursors.Hand,IsChecked=pinned,
            Template=new ControlTemplate(typeof(ToggleButton)){VisualTree=new FrameworkElementFactory(typeof(ContentPresenter))}
        };
        System.Windows.Automation.AutomationProperties.SetName(button,"固定面板");
        ToolTipService.SetInitialShowDelay(button,300);
        var face=Box(null,"Transparent",9);face.Width=face.Height=30;
        button.Content=face;
        Action paint=()=>{
            bool on=button.IsChecked==true;
            var icon=Glyph("pin",on?Mint:Muted,18);
            icon.HorizontalAlignment=HorizontalAlignment.Center;
            if(!on){icon.RenderTransformOrigin=new Point(.5,.5);icon.RenderTransform=new RotateTransform(35);}
            face.Child=icon;
            face.Background=B(on?(button.IsMouseOver?"#25534F":"#193F3D"):(button.IsMouseOver?"#273441":"Transparent"));
            button.ToolTip=on?"取消固定，点击其他窗口时自动收起":"固定面板，点击其他窗口时保持显示";
        };
        paint();
        button.MouseEnter+=(s,e)=>paint();
        button.MouseLeave+=(s,e)=>paint();
        RoutedEventHandler toggle=(s,e)=>{paint();if(changed!=null)changed(button.IsChecked==true);};
        button.Checked+=toggle;button.Unchecked+=toggle;
        return button;
    }
    public static Border Shell(UIElement child,int radius,string edge=Edge){
        var b=Box(child,Base,radius);
        b.BorderThickness=new Thickness(1);b.BorderBrush=B(edge);
        b.Effect=new DropShadowEffect{Opacity=.32,BlurRadius=11,ShadowDepth=3,Direction=270,Color=Colors.Black};
        return b.Margin(8,7,8,9);
    }
    public static string Accent(Stage stage){
        return stage==Stage.Running?Mint:stage==Stage.Done?Blue:stage==Stage.Error?Red:stage==Stage.Stopped?Muted:Gold;
    }
    public static bool Attention(Item x){return x.State==Stage.Waiting || x.State==Stage.Error || x.State==Stage.Unclear;}
    public static int[] Counts(Snapshot s){return new[]{s.Items.Count(Attention),s.Items.Count(i=>i.State==Stage.Running),s.Items.Count(i=>i.State==Stage.Done && i.PendingResult),s.Items.Count(i=>i.State==Stage.Done && !i.PendingResult)};}
    public static int Priority(Item i){return i.State==Stage.Waiting?0:i.State==Stage.Error?1:i.PendingResult?2:i.State==Stage.Unclear?3:i.State==Stage.Running?4:5;}
    public static string Count(int n){return n>=100?"99+":n.ToString();}
    public static string[] Icons={"wait","run","mail","done"};
    public static string[] TabColors={Gold,Mint,Blue,Muted};
    public static string[] Groups={"需关注","执行中","待查看","已结束"};
    public static Border Pill(Snapshot s,bool show,bool mini,bool unread,bool quiet,bool broken){
        int[] ns=Counts(s);string edge=ns[0]>0?"#986E3B":unread?"#5878AA":Edge;
        var g=H();
        if(mini){
            int k=ns[0]>0?0:ns[2]>0?2:ns[1]>0?1:2;
            g.Children.Add(Glyph(Icons[k],ns[k]==0?Low:TabColors[k],16));g.Children.Add(Text(Count(ns[k]),14,Ink,true).Margin(7,0));
        }else{
            for(int i=0;i<3;i++){
                if(i>0)g.Children.Add(new Border{Height=14,Width=1,Background=B("#35404C")}.Margin(9,0,9));
                g.Children.Add(Glyph(Icons[i],ns[i]>0?TabColors[i]:Low,i==1?15:16));
                var t=Text(Count(ns[i]),14,ns[i]>0?(i==2?Blue:Ink):Muted,true).Margin(5);t.MinWidth=9;g.Children.Add(t);
            }
            g.Children.Add(Glyph(quiet?"silent":show?"down":"up",quiet?Gold:Muted,13).Margin(10));
        }
        var outer=new Grid();g.HorizontalAlignment=HorizontalAlignment.Center;outer.Children.Add(g);
        if(unread || broken){
            var dot=Dot(broken?Gold:Blue,6).Margin(0,5,6);dot.HorizontalAlignment=HorizontalAlignment.Right;dot.VerticalAlignment=VerticalAlignment.Top;outer.Children.Add(dot);
        }
        var b=Shell(outer,19,edge);b.Height=38;
        b.ToolTip=String.Format("任务灯   需关注 {0}   执行中 {1}   已完成待查看 {2}\n单击展开或收起，拖动移位，右键设置{3}",ns[0],ns[1],ns[2],broken?"\n部分来源或未读记录需要检查":"");
        b.Cursor=Cursors.Hand;return b;
    }
    public static Border TaskRow(Item x,bool privacy,bool unseen,Action open,Action read){
        string color=x.State==Stage.Done && !x.PendingResult?Muted:Accent(x.State);
        string appColor=x.App=="Codex"?"#97E8D5":x.App=="TRAE"?"#B4E88D":x.App=="DSH"?"#92BEFF":"#D1B6FF";
        string title=privacy?"任务 · "+x.Id.Substring(Math.Max(0,x.Id.Length-5)):x.Short;
        string state=x.State==Stage.Waiting && x.Hint.Contains("授权")?"待授权":x.Label;
        string detail=Util.Ago(x.At);
        if(x.State==Stage.Running && x.Hint.Contains("步"))detail=x.Hint;
        var meta=H(Text(x.App,11.7,appColor,true),Text("·",12,Low).Margin(6,0,6),Text(detail,11.5,Muted));
        if(unseen && !x.PendingResult)meta.Children.Add(Dot(Blue).Margin(6));
        var label=H(x.PendingResult?Glyph("mail",Blue,14).Margin(0,0,6):(FrameworkElement)Dot(color,6).Margin(0,0,6),Text(state,11.5,color,true));
        if(x.PendingResult){
            var mark=Click(Box(H(Glyph("seen",Blue,13).Margin(0,0,4),Text("标为已读",11.5,Blue,true)),"#293F5D",6,7,3),
                read,"仅将这一轮标为已读，不打开对话","#36577C");
            mark.Name="MarkRead";
            label.Children.Add(mark.Margin(9));
        }
        var first=Split(null,meta,label);
        var second=Split(null,Text(title,13.5,Ink,true).Margin(0,0,10),Glyph("go",Low,13)).Margin(0,5);
        var content=Col(first,second);
        if(x.State==Stage.Waiting && !privacy && x.Question.Length>0)content.Children.Add(Text(x.Question,12,Gold).Margin(0,4));
        string bg=x.PendingResult?"#1E3049":x.State==Stage.Waiting?"#302A22":x.State==Stage.Error?"#322529":"#1D2630";
        string tip=(privacy?"":Util.Clean(x.Short,45)+"\n")+(privacy?x.Label:x.Hint)+"  ·  "+x.At.ToLocalTime().ToString("MM-dd HH:mm:ss")+"\n"+Navigation.Label(x)+"  ·  右键更多操作";
        return Click(Box(content,bg,11,13,10),open,tip,x.State==Stage.Waiting?"#43372A":"#273441").Margin(0,0,0,6);
    }
    public static Border Alert(string title,string hint,string icon,string accent){
        return Shell(Split(Glyph(icon,accent,19).Margin(14,0,12),Col(Text(title,13.5,Ink,true),Text(hint,11.8,Muted).Margin(0,3)).Margin(0,10,12,10),null),15,Edge);
    }
    public static void Save(FrameworkElement e,string path,int width,int height,int scale=2){
        e.Measure(new Size(width,height));e.Arrange(new Rect(0,0,width,height));e.UpdateLayout();
        var bmp=new RenderTargetBitmap(width*scale,height*scale,96*scale,96*scale,PixelFormats.Pbgra32);bmp.Render(e);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
        using(var stream=File.Create(path))png.Save(stream);
    }
}
class Board {
    public int Filter=-1;
    public double Scroll=0,MaxList=362;
    public bool Privacy,Quiet,Pinned;
    public Action<bool> PinChanged;
    public HashSet<string> Unseen=new HashSet<string>();
    public Action Close,ToggleQuiet,Menu,Acknowledge,Manage,Detect;
    public string[] Tools=new string[0];
    public Action<int> Select;
    public Action<Item> Jump,More,ReadOne;
    public Action<string> Source;
    public ScrollViewer View;
    public Border Create(Snapshot s){
        var tools=V.H(V.PinButton(Pinned,PinChanged),V.Button(Quiet?"silent":"bell",Quiet?"恢复提醒":"安静 30 分钟",ToggleQuiet,Quiet).Margin(2),
            V.Button("more","设置与接入状态",Menu).Margin(2),V.Button("close","收起面板  Esc",Close).Margin(2));
        var hdr=V.Split(V.Brand(30).Margin(0,0,10),V.H(V.Text("任务灯",17,V.Ink,true)),tools).Margin(3,0,0,14);
        var tabs=new Grid();int[] ns=V.Counts(s);
        for(int i=0;i<4;i++){
            int id=i;tabs.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            bool mail=i==2 && ns[i]>0;
            var h=V.H(V.Glyph(V.Icons[i],V.TabColors[i],16).Margin(0,0,6),V.Text(V.Count(ns[i]),16,V.TabColors[i],true));
            h.HorizontalAlignment=HorizontalAlignment.Center;
            var caption=V.Text(V.Groups[i],11.8,mail?V.Blue:V.Ink,mail).Margin(0,2);
            caption.HorizontalAlignment=HorizontalAlignment.Center;
            var bg=mail?"#223957":Filter==i?"#2A3744":"#202A35";
            var t=V.Box(V.Col(h,caption),bg,10,0,6).Margin(i==0?0:3,0,i==3?0:3);
            t.BorderBrush=V.B(Filter==i?V.TabColors[i]:mail?"#3C5E8B":"Transparent");t.BorderThickness=new Thickness(1);
            V.Click(t,()=>Select(Filter==id?-1:id),new[]{"待决定、出错和待核实的任务","查看执行中的任务","仅显示完成但未读的结果","查看没有未读标记的已结束任务"}[i]+"\n再次点击恢复全部任务","#303E4C");
            Grid.SetColumn(t,i);tabs.Children.Add(t);
        }
        var shown=s.Items.Where(x=>Filter<0 || (Filter==0 && V.Attention(x)) || (Filter==1 && x.State==Stage.Running) || (Filter==2 && x.PendingResult) || (Filter==3 && x.State==Stage.Done && !x.PendingResult)).OrderBy(V.Priority).ThenByDescending(x=>x.At).ToList();
        var section=V.Text((Filter<0?"任务动态":V.Groups[Filter])+(shown.Count>4?"  ·  "+shown.Count+" 项":""),12,V.Muted,true);
        Border action;
        if((Filter==2 && ns[2]>0) || (Filter<0 && Unseen.Count>0))action=V.Click(V.Box(V.H(V.Glyph("seen",V.Blue,14).Margin(0,0,6),V.Text("全部已读",11.7,V.Blue)),"Transparent",6,5,3),Acknowledge,"清除新消息标记，待决定项仍会保留");
        else if(Filter>=0)action=V.Click(V.Box(V.Text("显示全部",11.7,V.Mint),"Transparent",6,5,3),()=>Select(-1),"取消筛选");
        else action=V.Box(V.Text("近 24 小时",11.7,V.Muted),"Transparent",4,3,3);
        var bar=V.Split(section,null,action).Margin(3,10,0,7);
        var list=V.Col();
        foreach(var x in shown){
            var chosen=x;
            var row=V.TaskRow(x,Privacy,Unseen.Contains(x.Key),()=>Jump(chosen),()=>{if(ReadOne!=null)ReadOne(chosen);});
            row.MouseRightButtonUp+=(sender,e)=>{e.Handled=true;if(More!=null)More(chosen);};
            list.Children.Add(row);
        }
        if(Tools.Length==0 && s.Items.Count==0){
            var intro=V.Col(V.Text("还没有添加工具",15,V.Ink,true),
                V.Text("检测本机工具，勾选并添加后开始监测",12,V.Muted).Margin(0,5,0,15),
                V.ActionButton("DetectTools","检测工具",Detect));
            foreach(FrameworkElement e in intro.Children)e.HorizontalAlignment=HorizontalAlignment.Center;
            list.Children.Add(V.Box(intro,"#1D2630",11,0,22));
        }else if(!shown.Any()){
            var empty=V.Col(V.Glyph("done",V.Mint,28),V.Text(Filter==0?"目前没有需要处理的任务":Filter==1?"当前没有执行中的任务":Filter==2?"没有待查看的结果":Filter==3?"暂无已读的结束记录":"等待新的任务信号",14,V.Ink,true).Margin(0,9),V.Text(Filter==2?"新完成的未读任务会显示在这里":"点击下方工具，查看接入状态",12,V.Muted).Margin(0,5));
            empty.HorizontalAlignment=HorizontalAlignment.Center;
            foreach(FrameworkElement e in empty.Children)e.HorizontalAlignment=HorizontalAlignment.Center;
            list.Children.Add(V.Box(empty,"#1D2630",11,0,35));
        }
        var viewer=new ScrollViewer{Content=list,MaxHeight=MaxList,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,PanningMode=PanningMode.VerticalOnly,Focusable=true};
        View=viewer;
        double startScroll=Scroll;
        var rail=new Canvas{Width=3,HorizontalAlignment=HorizontalAlignment.Right,IsHitTestVisible=false}.Margin(0,0,-7,0);
        var thumb=new Border{Width=3,CornerRadius=new CornerRadius(2),Background=V.B("#536477"),Visibility=Visibility.Collapsed};
        rail.Children.Add(thumb);
        var scrollFrame=new Grid();scrollFrame.Children.Add(viewer);scrollFrame.Children.Add(rail);
        viewer.Loaded+=(o,e)=>viewer.ScrollToVerticalOffset(startScroll);
        viewer.ScrollChanged+=(o,e)=>{
            if(View!=viewer)return;
            Scroll=viewer.VerticalOffset;
            if(viewer.ScrollableHeight<=0){thumb.Visibility=Visibility.Collapsed;return;}
            thumb.Visibility=Visibility.Visible;
            thumb.Height=Math.Max(20,viewer.ViewportHeight*viewer.ViewportHeight/viewer.ExtentHeight);
            Canvas.SetTop(thumb,(viewer.ViewportHeight-thumb.Height)*viewer.VerticalOffset/viewer.ScrollableHeight);
        };
        var sources=new WrapPanel{Orientation=Orientation.Horizontal};
        foreach(string app in Tools){
            string name=app;
            bool ok=s.Notices.ContainsKey(name) && s.Notices[name]=="正常";bool off=s.Notices.ContainsKey(name)&&s.Notices[name]=="已暂停";
            int n=s.Windows.Count(w=>w.App==name);
            var tag=V.H(V.Dot(off?V.Low:ok?V.Mint:V.Gold,5).Margin(0,0,5),V.Text(name,11.5,ok?V.Muted:off?V.Low:V.Gold));
            var pill=V.Click(V.Box(tag,"Transparent",6,4,4),()=>Source(name),name+"  ·  "+(s.Notices.ContainsKey(name)?s.Notices[name]:"检查中")+"  ·  "+n+" 个可见窗口\n点击查看接入详情或切换窗口");
            sources.Children.Add(pill.Margin(0,0,6,0));
        }
        var manage=V.Click(V.Box(V.Text("管理工具",11.5,V.Mint,true),"#203635",7,7,4),()=>{if(Manage!=null)Manage();},"添加、移除或暂停监测");
        sources.Children.Add(manage);
        var separator=new Border{Height=1,Background=V.B("#2B3643")}.Margin(3,6,3,6);
        var stack=V.Col(hdr,tabs,bar,scrollFrame,separator,sources).Margin(14,15,14,9);
        return V.Shell(stack,21);
    }
}
}
