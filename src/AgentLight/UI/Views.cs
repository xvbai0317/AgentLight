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
static partial class V {
    static Dictionary<string,SolidColorBrush> palette=new Dictionary<string,SolidColorBrush>();
    public static SolidColorBrush B(string col){
        if(!palette.ContainsKey(col)){
            var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(col));b.Freeze();palette[col]=b;
        }
        return palette[col];
    }
    public static TextBlock Text(string t,double size=13,string color=null,bool strong=false){
        return new TextBlock{Text=t,FontSize=size,FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,
            FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI, Microsoft YaHei"),Foreground=B(color??Ink),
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
            case "back":d="M15,5 L8,12 15,19";break;
            case "grid":d="M3,3H10V10H3Z M14,3H21V10H14Z M3,14H10V21H3Z M14,14H21V21H14Z";break;
            case "search":d="M17,10 A7,7 0 1 1 16.99,9.98 M15,15L21,21";break;
            case "scan":d="M3,8V5Q3,3 5,3H8 M16,3H19Q21,3 21,5V8 M3,16V19Q3,21 5,21H8 M16,21H19Q21,21 21,19V16 M15,11A4,4 0 1 1 14.99,10.99 M14,14L17,17";break;
            case "fork":d="M8,6A2.5,2.5 0 1 1 7.99,5.99 M21,6A2.5,2.5 0 1 1 20.99,5.99 M14.5,18A2.5,2.5 0 1 1 14.49,17.99 M5.5,9Q5.5,12 12,12Q18.5,12 18.5,9 M12,12V15";break;
            case "bot":d="M4,7H20V18H4Z M9,11V14 M15,11V14 M12,4V7";break;
            case "cloud":d="M6,17A4,4 0 0 1 5,10 A7,7 0 0 1 19,9 A4.4,4.4 0 0 1 19,17H18 M8,11L11,14L8,17 M13,17H16";break;
            case "terminal":d="M4,6L11,12L4,18 M13,17H20";break;
            case "buddy":d="M3,6L7,18L12,9L17,18L21,6";break;
            case "star":d="M12,3V21 M3,12H21 M4.2,7.5L19.8,16.5 M7.5,4.2L16.5,19.8 M7.5,19.8L16.5,4.2 M4.2,16.5L19.8,7.5";thickness=2.15;break;
            case "cube":d="M12,2L20.6,7V17L12,22L3.4,17V7Z M3.4,7L12,12L20.6,7 M12,12V22 M3.4,7L20.6,17";break;
            case "spark":d="M12,2Q13,11 22,12Q13,13 12,22Q11,13 2,12Q11,11 12,2Z";break;
            case "arch":d="M3,18Q8,3 12,5Q16,3 21,18 M7,16Q12,12 17,16";break;
            case "chat":d="M4,4H20V17H11L5,21V17H4Z M8,10H16";break;
            case "trash":d="M4,6H20 M9,6V3H15V6 M6,6L7,21H17L18,6 M10,10V17 M14,10V17";break;
            case "mini":d="M3,10H10V3 M10,10L3,3 M14,21V14H21 M14,14L21,21";break;
            case "hide":d="M3,3L21,21 M5,7Q2,10 2,12Q8,22 17,17 M9,6Q17,3 22,12L20,15 M9,10Q7,16 14,15";break;
            case "gear":d="M12,3A9,9 0 1 1 11.99,3 M12,8A4,4 0 1 1 11.99,8";break;
            case "style":d="M12,2A10,10 0 1 1 11.99,2 M12,2V22 M15,4V20 M18,5V19 M20,7V17";break;
            default:d="M4,12 H20";break;
        }
        var frame=new Canvas{Width=24,Height=24};
        frame.Children.Add(new Path{Data=Geometry.Parse(d),Stroke=B(color),StrokeThickness=thickness,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
        return new Viewbox{Child=frame,Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center};
    }
    public static Border Brand(int dim){
        return Tile("logo","#68C9FF","#0965EB",dim);
    }
    public static Border Click(Border b,Action action,string tip,string hover=null){
        var initial=b.Background;b.Cursor=Cursors.Hand;
        if(!string.IsNullOrWhiteSpace(tip)){b.ToolTip=tip;ToolTipService.SetInitialShowDelay(b,400);ToolTipService.SetShowDuration(b,9500);}
        b.MouseEnter+=(s,e)=>b.Background=B(hover??Hover);
        b.MouseLeave+=(s,e)=>b.Background=initial;
        bool down=false;
        b.MouseLeftButtonDown+=(s,e)=>{down=true;e.Handled=true;};
        b.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;if(down){down=false;if(action!=null)action();}};
        b.MouseLeave+=(s,e)=>down=false;
        return b;
    }
    public static Border Button(string icon,string tip,Action action,bool active=false){
        var b=Box(Glyph(icon,active?Blue:Ink,17),active?Active:"Transparent",15);b.Width=30;b.Height=30;
        return Click(b,action,tip);
    }
    public static Button ActionButton(string name,string label,Action action,bool primary=true){
        string fill=primary?Primary:Surface;
        var copy=H(Text(label,12.5,primary?"White":Blue,true));
        if(name=="DetectTools")copy.Children.Insert(0,Glyph("scan",primary?"White":Blue,16).Margin(0,0,6));
        var face=Box(copy,fill,22,primary?18:12,primary?10:7);
        var button=new Button{
            Name=name,Content=face,Cursor=Cursors.Hand,
            Template=new ControlTemplate(typeof(Button)){VisualTree=new FrameworkElementFactory(typeof(ContentPresenter))}
        };
        System.Windows.Automation.AutomationProperties.SetName(button,label);
        button.Click+=(s,e)=>{if(action!=null)action();};
        button.MouseEnter+=(s,e)=>face.Background=B(primary?"#005CCB":Hover);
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
        var face=Box(null,"Transparent",15);face.Width=face.Height=30;
        button.Content=face;
        Action paint=()=>{
            bool on=button.IsChecked==true;
            var icon=Glyph("pin",on?Blue:Ink,18);
            icon.HorizontalAlignment=HorizontalAlignment.Center;
            if(!on){icon.RenderTransformOrigin=new Point(.5,.5);icon.RenderTransform=new RotateTransform(35);}
            face.Child=icon;
            face.Background=B(button.IsMouseOver?Hover:on?Active:"Transparent");
            button.ToolTip=on?"取消固定，点击其他窗口时自动收起":"固定面板，点击其他窗口时保持显示";
        };
        paint();
        button.MouseEnter+=(s,e)=>paint();
        button.MouseLeave+=(s,e)=>paint();
        RoutedEventHandler toggle=(s,e)=>{paint();if(changed!=null)changed(button.IsChecked==true);};
        button.Checked+=toggle;button.Unchecked+=toggle;
        return button;
    }
    public static Border Shell(UIElement child,int radius){
        string a=Dark?"#152137":"#EEF7FF",b=Dark?"#0E1829":"#DBECFA";
        string alpha=Transparent?(Glass.Enabled?"#D9":"#F3"):"#FF";
        var shell=Frame(child,radius);
        shell.Background=new LinearGradientBrush(B(alpha+a.Substring(1)).Color,B(alpha+b.Substring(1)).Color,65);
        shell.Effect=new DropShadowEffect{Opacity=.22,BlurRadius=12,ShadowDepth=3,Direction=270,Color=Colors.Black};
        return shell.Margin(8,7,8,9);
    }
    public static string Accent(Stage stage){
        return stage==Stage.Running?Mint:stage==Stage.Done?Blue:stage==Stage.Error?Red:stage==Stage.Stopped?Muted:Gold;
    }
    public static bool Attention(Item x){return x.State==Stage.Waiting || x.State==Stage.Error || x.State==Stage.Unclear;}
    public static int[] Counts(Snapshot s){return new[]{s.Items.Count(Attention),s.Items.Count(i=>i.State==Stage.Running),s.Items.Count(i=>i.State==Stage.Done && i.PendingResult),s.Items.Count(i=>i.State==Stage.Done && !i.PendingResult)};}
    public static int Priority(Item i){return i.State==Stage.Waiting?0:i.State==Stage.Error?1:i.PendingResult?2:i.State==Stage.Unclear?3:i.State==Stage.Running?4:5;}
    public static string Count(int n){return n>=100?"99+":n.ToString();}
    public static string[] Icons={"wait","run","mail","done"};
    public static string[] Groups={"需关注","执行中","待查看","已结束"};
    public static Border Pill(Snapshot s,bool show,bool mini,bool unread,bool quiet,bool broken,bool setup=false){
        int[] ns=Counts(s);
        var g=H();
        if(setup&&!mini){
            g.Children.Add(Brand(22));g.Children.Add(Text("任务灯",13,Ink,true).Margin(7));
            g.Children.Add(Text("添加工具",12,Muted).Margin(12));
        }else{
            int k=ns[0]>0?0:ns[2]>0?2:ns[1]>0?1:2;
            foreach(int i in mini?new[]{k}:new[]{0,1,2}){
                if(g.Children.Count>0)g.Children.Add(new Border{Height=14,Width=1,Background=B(Line)}.Margin(10,0,10));
                g.Children.Add(Glyph(Icons[i],ns[i]>0?TabColor(i):Low,16));
                g.Children.Add(Text(Count(ns[i]),14,ns[i]>0?Ink:Low,true).Margin(6));
            }
        }
        g.Children.Add(Glyph(quiet?"silent":show?"up":"down",quiet?Gold:Muted,15).Margin(9));
        var outer=new Grid();
        g.HorizontalAlignment=HorizontalAlignment.Center;
        outer.Children.Add(new Viewbox{Child=g,StretchDirection=StretchDirection.DownOnly,Margin=new Thickness(6,2,6,2)});
        if(unread||broken){
            var dot=Dot(broken?Gold:Blue,5).Margin(0,5,7);dot.HorizontalAlignment=HorizontalAlignment.Right;dot.VerticalAlignment=VerticalAlignment.Top;outer.Children.Add(dot);
        }
        var pill=Shell(outer,19);pill.Height=38;
        pill.ToolTip=String.Format("任务灯   需关注 {0}   执行中 {1}   已完成待查看 {2}\n单击展开或收起，拖动移位，右键设置{3}",ns[0],ns[1],ns[2],broken?"\n部分来源或未读记录需要检查":"");
        pill.Cursor=Cursors.Hand;return pill;
    }
    public static string Status(Item x){
        return x.State==Stage.Waiting && x.Hint.Contains("授权")?"待授权":x.PendingResult?"未读":x.Label;
    }
    public static Border Decision(Item x,bool privacy,string title,Action open){
        bool waiting=x.State==Stage.Waiting;
        var badge=(waiting?Tile("fork","#FFB643","#FF7B00",32):Badge(x.App)).Margin(0,0,10);
        badge.VerticalAlignment=VerticalAlignment.Top;
        var link=Box(H(Text(waiting?"去决定":"去查看",12,Blue,true),Glyph("go",Blue,14).Margin(3)),Active,14,9,4);
        var meta=Split(Text(Status(x),12,Accent(x.State),true).Margin(0,0,8),Text(x.App+"  ·  "+Util.Ago(x.At),11.6,Muted),link);
        var col=Col(meta,Text(title,15.5,Ink,true).Margin(0,1));
        if(!privacy && x.Question.Length>0)col.Children.Add(Text(x.Question,12.5,Muted).Margin(0,3));
        var box=Box(Split(badge,col,null),Card,20,13,12);box.Name="Decision";
        return Click(box,open,Tip(x,privacy),Hover);
    }
    static string Tip(Item x,bool privacy){
        return (privacy?x.Label:Util.Clean(x.Short,70)+"\n"+(x.Question==""?"":Util.Clean(x.Question,200)+"\n")+x.Hint)
            +"  ·  "+x.At.ToLocalTime().ToString("MM-dd HH:mm:ss")+"\n"+Navigation.Label(x)+"  ·  右键更多操作";
    }
    public static Border TaskRow(Item x,bool privacy,string title,bool unseen,bool first,bool last,Action open,Action mark){
        string color=x.State==Stage.Done && !x.PendingResult?Muted:Accent(x.State);
        string glyph=x.State==Stage.Stopped?"stop":x.State==Stage.Running?"run":x.PendingResult?"mail":x.State==Stage.Done?"done":"wait";
        string detail=!privacy && x.State==Stage.Running && x.Hint.Contains("步")?x.Hint:Util.Ago(x.At);
        var meta=Text(x.App+"  ·  "+detail,11.5,Muted);
        var copy=Col(Text(title,13.4,Ink,true),meta.Margin(0,3));
        copy.VerticalAlignment=VerticalAlignment.Center;
        var label=H(Glyph(glyph,color,14),Text(Status(x),12,color).Margin(4));
        label.HorizontalAlignment=HorizontalAlignment.Center;
        var status=Box(label,"Transparent",10,3,6);
        if(x.State==Stage.Done){
            status.MinWidth=58;
            status.Name=x.PendingResult?"MarkRead":"MarkUnread";
            Click(status,mark,x.PendingResult?"标为已读，不打开对话":"标为未读，不打开对话",Active);
        }
        var right=H(status,Glyph("next",Low,14).Margin(2));
        if(unseen&&!x.PendingResult)right.Children.Insert(0,Dot(Blue,5).Margin(0,0,4));
        var line=Split(Badge(x.App).Margin(0,0,10),copy.Margin(0,0,5),right);
        var row=GroupRow(line,first,last,56,x.PendingResult?(Dark?"#F22B3C53":"#F8F0F7FF"):Card);
        return Click(row,open,Tip(x,privacy));
    }
    public static Border Alert(string title,string note,string icon,string color,Action dismiss,Item task=null,bool privacy=false,int others=0){
        var close=Button("close","仅收起本次提醒",dismiss).Margin(5,-5,-5);
        close.VerticalAlignment=VerticalAlignment.Top;close.Name="DismissAlert";
        var badge=task==null?Box(Glyph(icon,color,22),"Transparent",0):task.State==Stage.Done?Badge(task.App):Tile(task.State==Stage.Error?"wait":"fork","#FFB643","#FF7B00",32);
        badge.VerticalAlignment=VerticalAlignment.Top;
        var content=Col();
        if(task!=null){
            content.Children.Add(Split(Text(task.Label,12,color,true).Margin(0,0,7),Text(task.App+"  ·  "+Util.Ago(task.At),11.5,Muted),null));
            title=privacy?"任务状态已更新":task.Short;
            note=privacy?"点击查看任务动态":task.State==Stage.Done?"点击查看本次结果":Util.Fallback(task.Question,"点击查看任务");
        }
        content.Children.Add(Text(title,14,Ink,true).Margin(0,task==null?0:6));
        content.Children.Add(Text(note,12,Muted).Margin(0,3));
        if(others>0)content.Children.Add(Text("另有 "+others+" 条动态",11.5,Muted).Margin(0,3));
        return Shell(Split(badge.Margin(0,0,11),content,close).Margin(14,14,14,14),23);
    }
    public static void Save(FrameworkElement e,string path,int width,int height,int scale=2){
        e.Measure(new Size(width,height));e.Arrange(new Rect(0,0,width,height));e.UpdateLayout();
        var bmp=new RenderTargetBitmap(width*scale,height*scale,96*scale,96*scale,PixelFormats.Pbgra32);bmp.Render(e);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
        using(var stream=File.Create(path))png.Save(stream);
    }
}
}
