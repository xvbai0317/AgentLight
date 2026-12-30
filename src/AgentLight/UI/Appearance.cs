using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace TaskLight {
static partial class V {
    public const string Primary="#0873EB";
    public static bool Dark {get;private set;}
    public static bool Transparent {get;private set;}
    public static void Configure(int appearance){
        bool dark=false,transparent=true;
        try{
            using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")){
                if(key!=null){
                    dark=Convert.ToInt32(key.GetValue("AppsUseLightTheme",1))==0;
                    transparent=Convert.ToInt32(key.GetValue("EnableTransparency",1))!=0;
                }
            }
        }catch(Exception){transparent=false;}
        Dark=appearance==2 || (appearance==0 && dark);
        Transparent=transparent && !SystemParameters.HighContrast;
    }
    public static string Ink {get{return Dark?"#F7F9FF":"#101A28";}}
    public static string Muted {get{return Dark?"#C2CDDB":"#53667A";}}
    public static string Low {get{return Dark?"#96A7BF":"#6A7C90";}}
    public static string Blue {get{return Dark?"#71BCFF":"#0064D6";}}
    public static string Gold {get{return Dark?"#FFBA60":"#AD5200";}}
    public static string Mint {get{return Dark?"#54E3B2":"#007756";}}
    public static string Red {get{return Dark?"#FF9692":"#B42931";}}
    public static string Edge {get{return Dark?"#638DA2BD":"#D9FFFFFF";}}
    public static string Line {get{return Dark?"#25D3E0FF":"#1B183758";}}
    public static string Card {get{return Dark?"#F52A3443":"#F9FFFFFF";}}
    public static string Well {get{return Dark?"#90081020":"#1615365B";}}
    public static string Active {get{return Dark?"#20446A":"#E4F0FF";}}
    public static string Hover {get{return Dark?"#39485C":"#E8F2FE";}}
    public static string Surface {get{return Dark?"#EB253143":"#EFFEFFFF";}}
    public static string TabColor(int i){return i==0?Gold:i==1?Mint:i==2?Blue:Muted;}
    public static Border Frame(UIElement content,int radius,string color=null){
        var b=Box(content,color??Surface,radius);
        b.BorderThickness=new Thickness(1);b.BorderBrush=B(Edge);
        return b;
    }
    public static Border GroupRow(UIElement content,bool first,bool last,int h=56,string bg=null){
        var row=Box(content,bg??Card,0,12,0);
        row.MinHeight=h;
        row.CornerRadius=new CornerRadius(first?19:0,first?19:0,last?19:0,last?19:0);
        if(!first){
            var grid=new Grid();
            var rule=new Border{Height=1,Background=B(Line),VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false}.Margin(42,0,-12);
            row.Child=null;grid.Children.Add(content);grid.Children.Add(rule);row.Child=grid;
        }
        return row;
    }
    public static Border Badge(string app,int size=32){
        string glyph,top,bottom;
        switch(app){
            case "TRAE":glyph="bot";top="#20CB9B";bottom="#058868";break;
            case "Codex":glyph="cloud";top="#58A5FF";bottom="#1163ED";break;
            case "DSH":glyph="terminal";top="#6978FF";bottom="#4741DC";break;
            case "WorkBuddy":glyph="buddy";top="#A26AE5";bottom="#743BB5";break;
            case Agents.Claude:glyph="star";top="#FF9662";bottom="#EF6238";break;
            case Agents.Cursor:glyph="cube";top="#555D6A";bottom="#151923";break;
            case Agents.Gemini:glyph="spark";top="#7E87FF";bottom="#435ADB";break;
            case Agents.Gravity:glyph="arch";top="#37A3E3";bottom="#2B65D1";break;
            case Agents.Raccoon:glyph="chat";top="#FA8F62";bottom="#C93F70";break;
            default:glyph="logo";top="#49C5C3";bottom="#076F95";break;
        }
        return Tile(glyph,top,bottom,size);
    }
    public static Border Tile(string glyph,string top,string bottom,int size){
        var tile=Box(Glyph(glyph,"White",size*.65),top,size/3);
        tile.Background=new LinearGradientBrush(B(top).Color,B(bottom).Color,70);
        tile.Height=tile.Width=size;tile.VerticalAlignment=VerticalAlignment.Center;
        return tile;
    }
    public static Border SectionTitle(string title,Action back,bool pinned,Action<bool> pin,Action quiet,bool muted,Action menu,Action close,bool preferences=false){
        var controls=Frame(H(PinButton(pinned,pin),Button(muted?"silent":"bell",muted?"恢复提醒":"静音 30 分钟",quiet,muted),
            Button("more","偏好设置",menu,preferences),Button("close","收起面板  Esc",close)),20);
        controls.Padding=new Thickness(3);
        controls.VerticalAlignment=VerticalAlignment.Center;
        var name=Text(title,back==null?25:22,Ink,true);
        var head=Split(back==null?null:Button("back","返回任务",back).Margin(-5,0,6),name,controls);
        var header=Box(head,"Transparent",0);header.Height=63;
        return header.Margin(5);
    }
    public static UIElement WithScroll(ScrollViewer viewer,Action<double> changed){
        var rail=new Canvas{Width=3,HorizontalAlignment=HorizontalAlignment.Right,IsHitTestVisible=false}.Margin(0,0,-7,0);
        var thumb=new Border{Width=3,CornerRadius=new CornerRadius(2),Background=B(Low),Opacity=.7,Visibility=Visibility.Collapsed};
        rail.Children.Add(thumb);
        var frame=new Grid();frame.Children.Add(viewer);frame.Children.Add(rail);
        viewer.ScrollChanged+=(o,e)=>{
            changed(viewer.VerticalOffset);
            if(viewer.ScrollableHeight<=0){thumb.Visibility=Visibility.Collapsed;return;}
            thumb.Visibility=Visibility.Visible;
            thumb.Height=Math.Max(20,viewer.ViewportHeight*viewer.ViewportHeight/viewer.ExtentHeight);
            Canvas.SetTop(thumb,(viewer.ViewportHeight-thumb.Height)*viewer.VerticalOffset/viewer.ScrollableHeight);
        };
        return frame;
    }
}
}
