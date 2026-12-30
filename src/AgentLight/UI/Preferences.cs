using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace TaskLight {
partial class Host {
    bool preferences;
    Border Heading(string title){
        return V.SectionTitle(title,BackToTasks,opts.Pinned,SetPinned,ToggleQuiet,Quiet,Preferences,Close,preferences);
    }
    void Preferences(){
        if(preferences && Opened){BackToTasks();return;}
        if(!Opened)Reveal();
        EndManagement();preferences=true;alert.Hide();DrawPanel();
    }
    void ToggleMini(){
        double old=PillWidth;
        opts.Mini=!opts.Mini;pill.Left+=old-PillWidth;
        Clamp(true);Refresh();
    }
    void TogglePrivate(){
        opts.Private=!opts.Private;opts.Save();board.Reset();alert.Hide();Refresh();
    }
    void Appearance(int id){
        opts.Appearance=id;opts.Save();V.Configure(id);alert.Hide();Refresh();
    }
    Border Setting(string glyph,string caption,string hint,bool on,Action change,bool first=false,bool last=false){
        var badge=V.Box(V.Glyph(glyph,V.Blue,18),V.Active,10);badge.Width=badge.Height=32;
        var copy=V.Col(V.Text(caption,13,V.Ink,true),V.Text(hint,11.5,V.Muted).Margin(0,3));
        copy.VerticalAlignment=VerticalAlignment.Center;
        var dot=V.Dot("White",20);
        dot.HorizontalAlignment=on?HorizontalAlignment.Right:HorizontalAlignment.Left;
        var track=V.Box(dot,on?"#27BA60":"#958D97AA",13,2,2);
        track.Height=24;track.Width=40;
        var row=V.GroupRow(V.Split(badge.Margin(0,0,10),copy,track),first,last,62);
        return V.Click(row,change,(on?"关闭":"开启")+caption);
    }
    Border PreferencePanel(double max=0){
        var names=new[]{"跟随系统","浅色","深色"};
        var options=new System.Windows.Controls.Primitives.UniformGrid{Rows=1};
        for(int i=0;i<names.Length;i++){
            int id=i;bool on=i==opts.Appearance;
            var text=V.Text(names[i],12.5,on?V.Blue:V.Ink,on);text.HorizontalAlignment=HorizontalAlignment.Center;
            var tab=V.Box(text,on?V.Card:"Transparent",14,0,7);
            tab.Name="Theme"+id;
            options.Children.Add(V.Click(tab,()=>Appearance(id),names[i]));
        }
        var list=V.Col(V.Text("外观",12,V.Muted,true).Margin(6,4,0,8),V.Box(options,V.Well,17,3,3),
            V.Text("显示与提醒",12,V.Muted,true).Margin(6,14,0,8),
            Setting("mini","仅显示优先状态","浮条只保留最需关注的数字",opts.Mini,ToggleMini,true),
            Setting("hide","隐藏标题和问题","适合共享屏幕时使用",opts.Private,TogglePrivate),
            Setting("silent","静音 30 分钟","浮条继续更新，暂停弹出提醒",Quiet,ToggleQuiet),
            Setting("pin","固定任务面板","点击其他窗口时保持展开",opts.Pinned,()=>SetPinned(!opts.Pinned),false,true));
        list.Children.Add(V.Click(V.GroupRow(V.Split(V.Glyph("grid",V.Blue,19).Margin(6,0,16),V.Text("管理工具",13,V.Ink,true),
            V.H(V.Text("已添加 "+Sources.Length+" 项",12,V.Muted),V.Glyph("next",V.Low,15).Margin(6))),true,false,49),Manage,"管理工具").Margin(0,12));
        list.Children.Add(V.Click(V.GroupRow(V.Split(V.Glyph("gear",V.Blue,19).Margin(6,0,16),V.Text("更多设置",13,V.Ink,true),
            V.Glyph("next",V.Low,15)),false,true,49),()=>Settings(),"全屏隐藏、快捷键、登录时启动与退出"));
        var scroll=new ScrollViewer{Content=list,MaxHeight=max>0?max:Math.Max(96,WorkArea().Height-115),
            VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        return V.Shell(V.Col(Heading("偏好设置"),V.WithScroll(scroll,y=>{})).Margin(14,0,14,14),29);
    }
}
}
