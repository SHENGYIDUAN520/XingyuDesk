using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Area=System.Drawing.Rectangle;

namespace Xingyu {
    // Tool windows sit above Explorer's desktop, below ordinary applications.
    // Direct manipulation uses only WPF capture; no cursor polling or input hooks.
    sealed partial class WidgetWindow:Window {
        readonly DesktopWidget module;
        readonly Viewbox scaleBox;
        Area bounds,travel;
        double dpi;
        bool closing,dragging,pendingRefresh;
        FrameworkElement grip;
        Point start;
        Area before;
        IntPtr handle;
        internal Area Bounds {get{return bounds;}}
        internal int Draws {get;private set;}
        [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr h,int how);

        internal WidgetWindow(DesktopWidget owner){
            module=owner;Title="星屿组件 · "+owner.Name;
            WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
            AllowsTransparency=true;Background=Brushes.Transparent;
            ShowActivated=false;Focusable=false;ShowInTaskbar=false;Topmost=false;
            UseLayoutRounding=true;SnapsToDevicePixels=true;
            WindowStartupLocation=WindowStartupLocation.Manual;
            scaleBox=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.Both};
            Content=scaleBox;
            SourceInitialized+=delegate{
                handle=new WindowInteropHelper(this).Handle;
                int style=Displays.GetWindowLong(handle,-20);
                Displays.SetWindowLong(handle,-20,(style|0x08000080)&~0x40000);
                Displays.SetWindowLong(handle,-16,Displays.GetWindowLong(handle,-16)&~0x20000);
                HwndSource.FromHwnd(handle).AddHook(Protect);
            };
            DpiChanged+=delegate{module.Hub.Widgets.InvalidateLayout();};
            Closing+=delegate(object s,System.ComponentModel.CancelEventArgs e){
                if(!closing&&!module.Hub.Ending)e.Cancel=true;
            };
            Closed+=delegate{handle=IntPtr.Zero;};
        }
        static IntPtr Protect(IntPtr h,int message,IntPtr w,IntPtr l,ref bool handled){
            if(message==0x21){handled=true;return new IntPtr(3);} // MA_NOACTIVATE
            if(Shelf.MinimizeRequest(message,w.ToInt64()))handled=true;
            return IntPtr.Zero;
        }
        internal void Present(Area box,Area movement,double scale){
            if(closing)return;
            if(grip!=null&&movement!=travel)EndDrag(false);
            if(grip==null){
                bounds=box;travel=movement;dpi=scale;
                Width=box.Width/scale;Height=box.Height/scale;
                Displays.Position(this,box,scale);
            }
            if(!IsVisible){
                Refresh();Show();Displays.Position(this,bounds,dpi);
            }
            if(IsIconic(handle))ShowWindow(handle,4); // SW_SHOWNOACTIVATE
            if(!Displays.AboveDesktop(handle))
                Displays.SetWindowPos(handle,new IntPtr(1),0,0,0,0,0x0213);
        }
        internal void Refresh(){
            if(closing)return;
            // A weather reply or date rollover must not break mouse capture.
            if(grip!=null){pendingRefresh=true;return;}
            pendingRefresh=false;
            scaleBox.Child=module.Card(this);
            Draws++;
        }
        internal void AttachGrip(FrameworkElement bar,bool locked){
            bar.ToolTip=locked?"位置已锁定，右键可解锁":"拖动标题调整位置，右键管理";
            if(locked)return;
            bar.Cursor=Cursors.SizeAll;
            bar.PreviewMouseLeftButtonDown+=delegate(object o,MouseButtonEventArgs e){
                if(grip!=null||closing||!bar.CaptureMouse())return;
                grip=bar;before=bounds;start=bar.PointToScreen(e.GetPosition(bar));e.Handled=true;
            };
            bar.PreviewMouseMove+=delegate(object o,MouseEventArgs e){
                if(grip!=bar)return;
                if(e.LeftButton!=MouseButtonState.Pressed){EndDrag(false);return;}
                DragTo(bar.PointToScreen(e.GetPosition(bar)));e.Handled=true;
            };
            bar.PreviewMouseLeftButtonUp+=delegate(object o,MouseButtonEventArgs e){
                if(grip!=bar)return;
                DragTo(bar.PointToScreen(e.GetPosition(bar)));EndDrag(true);e.Handled=true;
            };
            bar.LostMouseCapture+=delegate{if(grip==bar)EndDrag(false);};
            bar.PreviewMouseRightButtonDown+=delegate(object o,MouseButtonEventArgs e){
                if(grip==bar){EndDrag(false);e.Handled=true;}
            };
        }
        void DragTo(Point position){
            Vector delta=position-start;
            if(!dragging&&Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance*dpi&&
                Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance*dpi)return;
            dragging=true;
            var next=WidgetLayout.Move(travel,before,before.X+(int)Math.Round(delta.X),before.Y+(int)Math.Round(delta.Y));
            if(bounds==next)return;
            bounds=next;Displays.Position(this,bounds,dpi);
        }
        void EndDrag(bool save){
            if(grip==null)return;
            var bar=grip;grip=null;
            bool moved=dragging&&before!=bounds;dragging=false;
            if(bar.IsMouseCaptured)bar.ReleaseMouseCapture();
            if(moved){
                int x=WidgetLayout.Fraction(bounds.Left-travel.Left,travel.Width-bounds.Width);
                int y=WidgetLayout.Fraction(bounds.Top-travel.Top,travel.Height-bounds.Height);
                if(!save||!module.Hub.Widgets.Change(s=>{var item=s.Edit(module.Id);item.X=x;item.Y=y;},false)){
                    bounds=before;Displays.Position(this,bounds,dpi);
                }
            }
            if(pendingRefresh&&IsVisible)Refresh();
        }
        internal void Pause(){pendingRefresh=false;EndDrag(false);Hide();}
        internal void Shutdown(){
            if(closing)return;
            closing=true;pendingRefresh=false;EndDrag(false);scaleBox.Child=null;Close();
        }
    }
}
