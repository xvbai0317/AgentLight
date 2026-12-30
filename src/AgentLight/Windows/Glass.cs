using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace TaskLight {
// Only ask the compositor for the background. No desktop capture or polling.
static class Glass {
    [StructLayout(LayoutKind.Sequential)]
    struct Accent { public int State,Flags,Color,Animation; }
    [StructLayout(LayoutKind.Sequential)]
    struct AttributeData { public int Attribute; public IntPtr Data; public int Size; }
    [DllImport("user32.dll")] static extern bool SetWindowCompositionAttribute(IntPtr hwnd,ref AttributeData data);
    [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr hwnd,IntPtr region,bool redraw);
    [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int x,int y,int right,int bottom,int w,int h);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    public static bool Enabled {get;private set;}
    static bool Apply(IntPtr hwnd,bool enable){
        int bytes=Marshal.SizeOf(typeof(Accent));
        var p=Marshal.AllocHGlobal(bytes);
        try{
            // WCA_ACCENT_POLICY, ACCENT_ENABLE_BLURBEHIND. Unsupported hosts retain the WPF tint.
            Marshal.StructureToPtr(new Accent{State=enable?3:0},p,false);
            var a=new AttributeData{Attribute=19,Data=p,Size=bytes};
            return SetWindowCompositionAttribute(hwnd,ref a);
        }catch(EntryPointNotFoundException){return false;}
        finally{Marshal.FreeHGlobal(p);}
    }
    public static void Attach(Window w,int radius){
        bool enabled=false;
        Action clip=()=>{
            if(!enabled || w.ActualHeight<20 || w.ActualWidth<20)return;
            var source=PresentationSource.FromVisual(w);
            if(source==null)return;
            double d=source.CompositionTarget.TransformToDevice.M11;
            int diameter=(int)Math.Round(radius*2*d);
            var region=CreateRoundRectRgn((int)(8*d),(int)(7*d),(int)Math.Ceiling((w.ActualWidth-8)*d)+1,
                (int)Math.Ceiling((w.ActualHeight-9)*d)+1,diameter,diameter);
            if(region!=IntPtr.Zero && SetWindowRgn(new WindowInteropHelper(w).Handle,region,true)==0)DeleteObject(region);
        };
        Action sync=()=>{
            var h=new WindowInteropHelper(w).Handle;
            if(h==IntPtr.Zero)return;
            if(!V.Transparent){
                if(enabled){Apply(h,false);SetWindowRgn(h,IntPtr.Zero,true);}
                enabled=Enabled=false;return;
            }
            enabled=Enabled=Apply(h,true);
            clip();
        };
        w.SourceInitialized+=(s,e)=>sync();
        w.SizeChanged+=(s,e)=>clip();
        w.IsVisibleChanged+=(s,e)=>{if(w.IsVisible && enabled!=V.Transparent)sync();};
        var src=new WindowInteropHelper(w);
        w.SourceInitialized+=(s,e)=>HwndSource.FromHwnd(src.Handle).AddHook(delegate(IntPtr window,int message,IntPtr wp,IntPtr lp,ref bool handled){
            if(message==0x1a || message==0x320 || message==0x2e0)w.Dispatcher.BeginInvoke(sync);
            return IntPtr.Zero;
        });
    }
}
}
