using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Xingyu {
    // Local WPF capture only. No application paths on OLE, the clipboard or a
    // system hook. The button's normal click is suppressed only after drag slop.
    sealed partial class DockDrag {
        sealed class Tile {
            public DockSlot Slot;
            public FrameworkElement Frame;
            public Button Grip;
            public Border Marker;
        }
        readonly Hub hub;
        readonly string parent;
        readonly List<Tile> tiles=new List<Tile>();
        Tile pressed,hover;
        Point origin;
        bool dragging;
        internal enum Drop { None,Before,After,Inside }
        Drop action;
        public DockDrag(Hub owner,string group=null){hub=owner;parent=group;}
        internal static Drop Destination(bool same,bool canJoin,double fraction){
            if(same||!(fraction>=0&&fraction<=1))return Drop.None;
            if(canJoin&&fraction>=.22&&fraction<=.78)return Drop.Inside;
            return fraction<.5?Drop.Before:Drop.After;
        }
        internal static bool Changed(Point start,Point here){
            return Math.Abs(here.X-start.X)>=SystemParameters.MinimumHorizontalDragDistance||
                Math.Abs(here.Y-start.Y)>=SystemParameters.MinimumVerticalDragDistance;
        }
        internal static Border Marker(){
            return new Border{IsHitTestVisible=false,Visibility=Visibility.Collapsed,CornerRadius=new CornerRadius(10),
                BorderBrush=UI.B(UI.Blue),Margin=new Thickness(1,3,1,3)};
        }
        partial void Track(Button grip);
        public void Attach(DockSlot item,FrameworkElement frame,Button grip,Border marker){
            var tile=new Tile{Slot=item,Frame=frame,Grip=grip,Marker=marker};
            tiles.Add(tile);Track(grip);
            grip.PreviewMouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs args){
                if(pressed!=null)Cancel();
                pressed=tile;origin=args.GetPosition(frame);
            };
            grip.PreviewMouseMove+=delegate(object sender,MouseEventArgs args){
                if(pressed!=tile)return;
                if(args.LeftButton!=MouseButtonState.Pressed||!grip.IsMouseCaptured){Reset();return;}
                if(!dragging&&!Changed(origin,args.GetPosition(frame)))return;
                Move(args.GetPosition);
                args.Handled=true;
            };
            grip.PreviewMouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs args){
                if(pressed!=tile)return;
                if(!dragging){Reset();return;}
                args.Handled=true;Move(args.GetPosition);Finish();
            };
            grip.LostMouseCapture+=delegate{if(pressed==tile)Reset();};
            grip.Unloaded+=delegate{if(pressed==tile)Cancel();};
            grip.PreviewKeyDown+=delegate(object sender,KeyEventArgs args){
                if(dragging&&args.Key==Key.Escape){args.Handled=true;Cancel();}
            };
            grip.PreviewMouseRightButtonDown+=delegate(object sender,MouseButtonEventArgs args){
                if(dragging){args.Handled=true;Cancel();}
            };
        }
        void Move(Func<IInputElement,Point> locate){
            if(!dragging){
                dragging=true;pressed.Frame.Opacity=.55;pressed.Grip.Cursor=Cursors.SizeAll;
                ToolTipService.SetIsEnabled(pressed.Grip,false);
            }
            Tile target=null;Drop drop=Drop.None;
            foreach(var tile in tiles){
                var frame=tile.Frame;
                Point p=locate(frame);
                if(frame.ActualWidth<=0||p.X<0||p.Y<0||p.X>frame.ActualWidth||p.Y>frame.ActualHeight)continue;
                drop=Destination(tile==pressed,!pressed.Slot.Grouped&&tile.Slot.Grouped,p.X/frame.ActualWidth);
                if(drop!=Drop.None)target=tile;
                break;
            }
            if(action==drop&&hover==target)return;
            if(hover!=null)hover.Marker.Visibility=Visibility.Collapsed;
            action=drop;hover=target;
            if(hover==null)return;
            var mark=target.Marker;
            mark.BorderThickness=drop==Drop.Inside?new Thickness(2):
                drop==Drop.Before?new Thickness(3,0,0,0):new Thickness(0,0,3,0);
            mark.Background=drop==Drop.Inside?UI.Paint(UI.Alpha(UI.B(UI.Blue).Color,48)):Brushes.Transparent;
            mark.Visibility=Visibility.Visible;
        }
        void Finish(){
            var source=pressed.Slot;var target=hover==null?null:hover.Slot;
            var drop=action;Cancel();
            if(target==null||hub.Ending)return;
            if(drop==Drop.Inside)hub.EditDock(x=>x.MoveInto(source.Items[0],target.Folder.Id));
            else hub.EditDock(x=>x.Reorder(parent,source.Key,target.Key,drop==Drop.After),parent);
        }
        void Reset(){
            if(pressed!=null&&dragging){
                pressed.Frame.Opacity=1;pressed.Grip.ClearValue(FrameworkElement.CursorProperty);
                ToolTipService.SetIsEnabled(pressed.Grip,true);
            }
            if(hover!=null)hover.Marker.Visibility=Visibility.Collapsed;
            hover=pressed=null;dragging=false;action=Drop.None;
        }
        void Cancel(){
            var source=pressed;Reset();
            if(source!=null&&source.Grip.IsMouseCaptured)source.Grip.ReleaseMouseCapture();
        }
    }
}
