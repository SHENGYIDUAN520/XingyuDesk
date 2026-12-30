using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Xingyu {
    // One mouse capture, one commit. Polls can refresh the position or a moving seek
    // window while dragging, but cannot transfer the gesture to a different item.
    sealed class IslandSeekBar:FrameworkElement {
        static readonly DependencyProperty ProgressProperty=DependencyProperty.Register(
            "Progress",typeof(double),typeof(IslandSeekBar),
            new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
        readonly Brush rail,accent;
        readonly Action<double?> preview;
        readonly Action<IslandTrack,long> commit;
        IslandTrack track;
        bool busy;
        double fraction;
        internal bool Dragging{get;private set;}
        internal double? Preview{get;private set;}
        internal bool Interactive{get{return !busy&&track!=null&&track.CanSeek;}}
        public IslandSeekBar(Brush line,Brush fill,Action<double?> show,Action<IslandTrack,long> send){
            rail=line;accent=fill;preview=show;commit=send;
            Height=30;VerticalAlignment=VerticalAlignment.Center;Focusable=false;
            System.Windows.Automation.AutomationProperties.SetName(this,"播放进度");
            IsVisibleChanged+=delegate{if(!IsVisible)Cancel();};
        }
        public void Bind(IslandTrack item,bool waiting){
            bool changed=track!=null&&!track.SameItem(item);
            track=item;busy=waiting;
            if(changed||!Interactive)Cancel();
            else if(Dragging)Drag(fraction);
            Cursor=Interactive?Cursors.Hand:Cursors.Arrow;
            ToolTip=Interactive?"单击或拖动调整进度":busy?null:"播放器未提供可跳转的时间范围";
            if(track==null||!track.Playing)SetPosition(0,0);
            InvalidateVisual();
        }
        public void SetPosition(double elapsed,double secondsAhead){
            bool known=track!=null&&track.HasDuration;
            double position=known?elapsed/track.Duration:0;
            BeginAnimation(ProgressProperty,null);
            SetValue(ProgressProperty,position);
            if(known&&secondsAhead>0&&position<1&&IsVisible&&Motion.Full&&!Dragging&&!busy){
                double end=Math.Min(1,(elapsed+secondsAhead)/track.Duration);
                var move=new DoubleAnimation(position,end,TimeSpan.FromSeconds((end-position)*track.Duration/secondsAhead));
                // Moving a fraction of a pixel each second does not need a
                // display-rate animation. Dragging still follows mouse events.
                double pixels=ActualWidth*VisualTreeHelper.GetDpi(this).DpiScaleX*secondsAhead/track.Duration;
                int rate=Motion.Quality==EffectField.HighRefresh?Motion.RateFor(this):24;
                Timeline.SetDesiredFrameRate(move,Math.Min(rate,(int)Math.Max(4,Math.Min(60,Math.Ceiling(pixels*4)))));
                BeginAnimation(ProgressProperty,move);
            }
        }
        static double Limit(double n){return Math.Min(1,Math.Max(0,n));}
        double At(MouseEventArgs e){return Limit(e.GetPosition(this).X/Math.Max(1,ActualWidth));}
        void Show(double? value){
            if(Preview==value)return;
            Preview=value;preview(value);InvalidateVisual();
        }
        internal bool Begin(double part){
            if(!Interactive||Dragging||Double.IsNaN(part)||Double.IsInfinity(part))return false;
            Dragging=true;Drag(part);return Dragging;
        }
        internal void Drag(double part){
            if(!Dragging)return;
            if(Double.IsNaN(part)||Double.IsInfinity(part)){Cancel();return;}
            long ticks;
            fraction=Limit(part);
            if(!Interactive||!track.Range.Target(fraction*track.Duration,out ticks)){Cancel();return;}
            Show(track.Range.Seconds(ticks));
        }
        internal void Finish(double part){
            if(!Dragging)return;
            Drag(part);
            var target=track;
            long ticks;
            bool valid=Dragging&&Interactive&&Preview.HasValue;
            double value=Preview.GetValueOrDefault();
            Cancel();
            if(valid&&target.SameItem(track)&&Interactive&&track.Range.Target(value,out ticks)&&commit!=null)
                commit(track,ticks);
        }
        internal void Cancel(){
            Dragging=false;Show(null);
            if(IsMouseCaptured)ReleaseMouseCapture();
        }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){
            e.Handled=true;
            if(Interactive&&CaptureMouse()&&!Begin(At(e)))Cancel();
        }
        protected override void OnMouseMove(MouseEventArgs e){
            if(!Dragging)return;
            if(e.LeftButton!=MouseButtonState.Pressed){Cancel();return;}
            Drag(At(e));e.Handled=true;
        }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){
            e.Handled=true;
            if(IsMouseCaptured)Finish(At(e));
        }
        protected override void OnLostMouseCapture(MouseEventArgs e){
            base.OnLostMouseCapture(e);
            if(Dragging)Cancel();
        }
        protected override void OnMouseEnter(MouseEventArgs e){base.OnMouseEnter(e);InvalidateVisual();}
        protected override void OnMouseLeave(MouseEventArgs e){base.OnMouseLeave(e);InvalidateVisual();}
        protected override void OnRender(DrawingContext dc){
            double width=ActualWidth,y=ActualHeight/2;
            if(width<=0||track==null||!track.HasDuration)return;
            dc.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
            bool active=Interactive&&(IsMouseOver||Dragging);
            double h=active?6:4;
            double part=Preview.HasValue?Preview.Value/track.Duration:(double)GetValue(ProgressProperty);
            double end=width*Limit(part);
            dc.DrawRoundedRectangle(rail,null,new Rect(0,y-h/2,width,h),h/2,h/2);
            if(end>0)dc.DrawRoundedRectangle(accent,null,new Rect(0,y-h/2,end,h),h/2,h/2);
            if(Interactive||commit==null&&track.Range.Valid){
                double radius=active?6:4;
                var center=new Point(end,y);
                if(active){dc.PushOpacity(.22);dc.DrawEllipse(accent,null,center,10,10);dc.Pop();}
                dc.DrawEllipse(active?IslandPalette.OnAccent:accent,active?new Pen(accent,2):null,center,radius,radius);
            }
        }
    }
}
