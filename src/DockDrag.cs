using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Xingyu {
    // All drags stay inside the application. Never put paths on the clipboard
    // or start an OLE drag. Normal Button clicks still work below drag slop.
    sealed partial class DockDrag {
        sealed class Tile {
            public DockSlot Slot;
            public FrameworkElement Frame;
            public Button Grip;
            public Border Marker;
        }
        readonly Hub hub;
        readonly string parent;
        readonly DockDrag outer;
        readonly List<Tile> tiles=new List<Tile>();
        Tile pressed,hover,pending;
        DockState original;
        Point origin;
        bool dragging,external,armed;
        DispatcherTimer dwell;
        internal enum Drop { None,Before,After,Inside,Group,Merge,Full }
        Drop action;
        public DockDrag(Hub owner,string group=null,DockDrag outside=null){hub=owner;parent=group;outer=outside;}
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
        internal void Target(DockSlot item,FrameworkElement frame,Border marker){
            tiles.Add(new Tile{Slot=item,Frame=frame,Marker=marker});
        }
        public void Attach(DockSlot item,FrameworkElement frame,Button grip,Border marker){
            var tile=new Tile{Slot=item,Frame=frame,Grip=grip,Marker=marker};
            tiles.Add(tile);grip.Tag=this;
            bool cancelMenu=false;
            grip.PreviewMouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs args){
                if(pressed!=null)Cancel();
                pressed=tile;origin=args.GetPosition(frame);
            };
            grip.PreviewMouseMove+=delegate(object sender,MouseEventArgs args){
                if(pressed!=tile)return;
                if(args.LeftButton!=MouseButtonState.Pressed||!grip.IsMouseCaptured){Reset();return;}
                if(!dragging&&!Changed(origin,args.GetPosition(frame)))return;
                Pointer(args);args.Handled=true;
            };
            grip.PreviewMouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs args){
                if(pressed!=tile)return;
                if(!dragging&&!Changed(origin,args.GetPosition(frame))){Reset();return;}
                args.Handled=true;Pointer(args);
                if(pressed==tile)Finish();
            };
            grip.LostMouseCapture+=delegate{if(pressed==tile)Reset();};
            grip.Unloaded+=delegate{if(pressed==tile)Cancel();};
            grip.PreviewKeyDown+=delegate(object sender,KeyEventArgs args){
                if(dragging&&args.Key==Key.Escape){args.Handled=true;Cancel();return;}
                if(!dragging&&Shortcut(tile,args.Key,Keyboard.Modifiers))args.Handled=true;
            };
            grip.PreviewMouseRightButtonDown+=delegate(object sender,MouseButtonEventArgs args){
                cancelMenu=dragging;
                if(dragging){args.Handled=true;Cancel();}
            };
            grip.PreviewMouseRightButtonUp+=delegate(object sender,MouseButtonEventArgs args){
                if(cancelMenu){args.Handled=true;cancelMenu=false;}
            };
        }
        bool Shortcut(Tile tile,Key key,ModifierKeys modifiers){
            if(key==Key.F2&&modifiers==ModifierKeys.None&&tile.Slot.Grouped){
                hub.AskFolder(null,tile.Slot.Folder);return true;
            }
            if(modifiers!=ModifierKeys.Control)return false;
            int step=key==Key.Left?-1:key==Key.Right?1:key==Key.Home?-tiles.Count:key==Key.End?tiles.Count:0;
            if(step==0)return false;
            var owner=Window.GetWindow(tile.Grip);
            int index=Math.Min(tiles.Count-1,Math.Max(0,tiles.IndexOf(tile)+step));
            string name=tiles[index].Grip.Name;
            if(hub.EditDock(x=>x.Move(parent,tile.Slot.Key,step),parent)&&owner!=null&&owner.IsActive){
                owner.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(delegate{
                    var replacement=LogicalTreeHelper.FindLogicalNode(owner,name) as Button;
                    if(owner.IsActive&&replacement!=null&&replacement.IsVisible)replacement.Focus();
                }));
            }
            return true;
        }
        // A Popup has a different presentation source from its home row. A
        // screen point is the common coordinate system, also on mixed DPI.
        void Pointer(MouseEventArgs args){
            try{
                var frame=pressed.Frame;
                var screen=frame.PointToScreen(args.GetPosition(frame));
                Move(element=>((FrameworkElement)element).PointFromScreen(screen));
            }catch(InvalidOperationException){Cancel();} // Target detached during a refresh.
        }
        static Tile Hit(List<Tile> row,Func<IInputElement,Point> locate,out double fraction){
            Tile gap=null;double edge=0,best=Double.MaxValue;
            foreach(var tile in row){
                var frame=tile.Frame;
                if(frame.ActualWidth<=0||frame.ActualHeight<=0)continue;
                Point p=locate(frame);
                if(p.X<0||p.Y<0||p.X>frame.ActualWidth||p.Y>frame.ActualHeight){
                    // The two-column editor leaves a 10 x 8 DIP gutter around
                    // cards. Accept its nearest edge, never a centre action.
                    if(tile.Grip==null||tile.Grip==frame)continue;
                    double dx=Math.Max(0,Math.Max(-p.X,p.X-frame.ActualWidth));
                    double dy=Math.Max(0,Math.Max(-p.Y,p.Y-frame.ActualHeight));
                    if(dx<=5.1&&dy<=4.1&&dx+dy<best){
                        gap=tile;best=dx+dy;edge=(dx>0?p.X<0:p.Y<0)?0:1;
                    }
                    continue;
                }
                fraction=p.X/frame.ActualWidth;return tile;
            }
            fraction=edge;return gap;
        }
        void Move(Func<IInputElement,Point> locate){
            if(!dragging){
                dragging=true;original=new DockState(hub.P);hub.DockGesture=this;
                pressed.Frame.Opacity=.55;pressed.Grip.Cursor=Cursors.SizeAll;
                ToolTipService.SetIsEnabled(pressed.Grip,false);
            }
            double x;
            var target=Hit(tiles,locate,out x);
            bool outside=target==null&&outer!=null;
            if(outside)target=Hit(outer.tiles,locate,out x);
            if(target==pressed)target=null;
            var source=pressed.Slot;
            bool centre=target!=null&&x>=.30&&x<=.70;
            // Passing over an ordinary icon still sorts. Only a deliberate
            // dwell, with a visible change of badge, creates or merges folders.
            var candidate=parent==null&&centre&&source.Grouped==target.Slot.Grouped?target:null;
            if(pending!=candidate){
                StopDwell();
                if(candidate!=null){
                    pending=candidate;
                    dwell=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(420)};
                    dwell.Tick+=Arm;dwell.Start();
                }
            }
            var drop=Drop.None;
            if(target!=null){
                var slot=target.Slot;
                bool ownGroup=outside&&slot.Grouped&&slot.Folder.Id==parent;
                drop=Destination(false,!source.Grouped&&slot.Grouped&&!ownGroup,x);
                if(armed)drop=source.Grouped?Drop.Merge:Drop.Group;
                if((drop==Drop.Inside||drop==Drop.Merge)&&
                    slot.Folder.Members.Count+(drop==Drop.Merge?source.Folder.Members.Count:1)>DockLayout.Limit)
                    drop=Drop.Full;
                if(outside&&drop!=Drop.Inside&&outer.tiles.Count>=DockLayout.Limit&&tiles.Count>1)
                    drop=Drop.Full;
            }
            Highlight(target,drop,outside);
        }
        void Arm(object sender,EventArgs e){
            if(dwell!=null)dwell.Stop();
            if(!dragging||pending==null||pending!=hover)return;
            armed=true;
            var drop=Drop.Group;
            if(pressed.Slot.Grouped)drop=pressed.Slot.Folder.Members.Count+pending.Slot.Folder.Members.Count>
                DockLayout.Limit?Drop.Full:Drop.Merge;
            Highlight(pending,drop,false);
        }
        void StopDwell(){
            if(dwell!=null){dwell.Stop();dwell.Tick-=Arm;dwell=null;}
            pending=null;armed=false;
        }
        void Highlight(Tile target,Drop drop,bool outside){
            if(action==drop&&hover==target&&external==outside)return;
            if(hover!=null){hover.Marker.Visibility=Visibility.Collapsed;hover.Marker.Child=null;}
            action=drop;hover=target;external=outside;
            if(hover==null)return;
            var mark=target.Marker;
            bool edge=drop==Drop.Before||drop==Drop.After;
            var accent=drop==Drop.Full&&!UI.IsLightPalette?UI.Yellow:UI.Blue;
            mark.BorderBrush=UI.B(accent);
            mark.BorderThickness=!edge?new Thickness(2):drop==Drop.Before?new Thickness(3,0,0,0):new Thickness(0,0,3,0);
            mark.Background=edge?Brushes.Transparent:UI.Paint(UI.Alpha(UI.B(accent).Color,48));
            if(!edge){
                string text=drop==Drop.Group?"建组":drop==Drop.Merge?"合并":drop==Drop.Full?"已满":"移入";
                var badge=UI.Box(UI.Margin(UI.T(text,12,accent,true),6,3,6,3),"#192A44",8);
                mark.Child=UI.Center(new Viewbox{Child=badge,StretchDirection=StretchDirection.DownOnly});
            }
            mark.Visibility=Visibility.Visible;
        }
        void Finish(){
            var source=pressed.Slot;var target=hover==null?null:hover.Slot;
            var drop=action;bool outside=external;var state=original;Cancel();
            if(target==null||hub.Ending||!state.Matches(hub.P))return;
            if(drop==Drop.Full){hub.Notice("位置不足，请先整理启动栏或文件夹");return;}
            hub.EditDock(layout=>{
                if(!layout.Level(parent).Any(s=>s.Key==source.Key))return false;
                if(!layout.Level(outside?null:parent).Any(s=>s.Key==target.Key))return false;
                if(drop==Drop.Inside)return layout.MoveInto(source.Items[0],target.Folder.Id);
                if(drop==Drop.Merge)return layout.Merge(source.Folder.Id,target.Folder.Id);
                if(drop==Drop.Group){
                    var a=target.Items[0];var b=source.Items[0];
                    string name=hub.SuggestedFolderName(a.Group(hub.P)==b.Group(hub.P)?a.Group(hub.P):"常用工具");
                    return layout.AddSelection(new[]{a.Id,b.Id},hub.Visible,null,name);
                }
                if(outside)return layout.TakeOut(parent,source.Key,target.Key,drop==Drop.After);
                return layout.Reorder(parent,source.Key,target.Key,drop==Drop.After);
            },outside?null:parent);
        }
        void Reset(){
            StopDwell();
            if(pressed!=null&&dragging){
                pressed.Frame.Opacity=1;pressed.Grip.ClearValue(FrameworkElement.CursorProperty);
                ToolTipService.SetIsEnabled(pressed.Grip,true);
            }
            Highlight(null,Drop.None,false);
            if(hub.DockGesture==this)hub.DockGesture=null;
            pressed=null;dragging=false;original=null;
        }
        internal void Cancel(){
            var source=pressed;Reset();
            if(source!=null&&source.Grip.IsMouseCaptured)source.Grip.ReleaseMouseCapture();
        }
    }
}
