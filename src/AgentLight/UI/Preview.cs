using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace TaskLight {
partial class Host {
    internal Border PreviewConnected(){
        opts=new Options{Added=Agents.All};
        foreach(string app in Agents.All)data.Notices[app]="正常";
        return Manager(572);
    }
    internal Border PreviewPreferences(){opts=new Options{Pinned=true,Added=new[]{"TRAE","Codex",Agents.Claude,Agents.Cursor}};return PreferencePanel(540);}
}
static class PreviewImages {
    static void Render(string folder,string name,FrameworkElement content,int height,int width=452){
        var brush=new LinearGradientBrush(V.B(V.Dark?"#111D42":"#90CAFF").Color,V.B(V.Dark?"#153048":"#539DB4").Color,83);
        brush.GradientStops.Add(new GradientStop(V.B(V.Dark?"#505983":"#EDF3FB").Color,.37));
        var bg=new Grid{Background=brush};
        content.HorizontalAlignment=HorizontalAlignment.Center;content.VerticalAlignment=VerticalAlignment.Center;
        bg.Children.Add(content);
        V.Save(bg,Path.Combine(folder,name+".png"),width,height);
    }
    internal static void Save(string folder){
        Directory.CreateDirectory(folder);
        var snap=new Snapshot();
        var now=DateTime.UtcNow;
        snap.Items.Add(new Item("TRAE","1"){State=Stage.Waiting,At=now.AddMinutes(-1),Title="首页导航改版",Question="移动端用底部导航还是侧边栏？",Hint="需要回复"});
        snap.Items.Add(new Item("Codex","2"){State=Stage.Running,At=now.AddSeconds(-8),Title="修复导出文件的中文乱码"});
        snap.Items.Add(new Item(Agents.Claude,"3"){State=Stage.Running,At=now.AddMinutes(-2),Title="补齐登录页的单元测试"});
        snap.Items.Add(new Item(Agents.Cursor,"4"){State=Stage.Done,At=now.AddMinutes(-4),Title="整理本周会议纪要",PendingResult=true});
        snap.Items.Add(new Item("TRAE","5"){State=Stage.Done,At=now.AddMinutes(-8),Title="核对接口变更清单"});
        foreach(var item in snap.Items)snap.Notices[item.App]="正常";
        foreach(int mode in new[]{1,2}){
            V.Configure(mode);
            var b=new Board{MaxList=391,Pinned=true,Tools=snap.Notices.Keys.ToArray()};
            b.Unseen.Add(snap.Items[3].Key);
            var pill=V.Pill(snap,true,false,false,false,false);pill.Width=198;pill.HorizontalAlignment=HorizontalAlignment.Center;
            var stack=V.Col(pill,b.Create(snap));stack.Width=376;
            Render(folder,mode==1?"preview":"dark",stack,684);
            var connected=new Host(null).PreviewConnected();connected.Width=376;
            Render(folder,mode==1?"connected":"connected-dark",connected,704);
            var host=new Host(null);
            if(mode==1){
                var tools=host.PreviewManager();tools.Width=376;Render(folder,"tools",tools,625);
                var welcome=new Board().Create(new Snapshot());welcome.Width=376;Render(folder,"welcome",welcome,415);
            }else{
                var prefs=host.PreviewPreferences();prefs.Width=376;Render(folder,"settings",prefs,560);
                var alerts=V.Col(V.Alert("","","",V.Gold,null,snap.Items[0]),V.Alert("","","",V.Blue,null,snap.Items[3]));alerts.Width=334;
                Render(folder,"alerts",alerts,280);
            }
        }
        V.Save(V.Brand(64),Path.Combine(folder,"mark.png"),64,64,1);
    }
}
}
