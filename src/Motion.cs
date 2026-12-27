using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace Xingyu {
    // All interaction clocks are short-lived. Explicit destinations and SnapshotAndReplace
    // let the cursor reverse a transition without accumulating clocks.
    static class Motion {
        public static int Level,Quality=2;
        public static bool Suspended;
        public static bool Enabled {get{return Quality>0&&Level<2&&!Suspended&&SystemParameters.ClientAreaAnimation;}}
        public static bool Full {get{return Level==0&&Enabled;}}
        public static int Duration(int ms){return !Enabled?0:Full?ms:Math.Max(55,(int)(ms*.56));}
        public static IEasingFunction Ease(bool elastic=false) {
            if(elastic&&Full)return new BackEase{Amplitude=.44,EasingMode=EasingMode.EaseOut};
            return new CubicEase{EasingMode=EasingMode.EaseOut};
        }
        public static DoubleAnimation Tween(double from,double to,int ms,int delay=0,bool spring=false) {
            var a=new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(Duration(ms))){
                EasingFunction=Ease(spring),FillBehavior=FillBehavior.Stop};
            if(delay>0&&Full){
                // A key frame at this time supplies the hold in Entrance instead.
                a.BeginTime=TimeSpan.FromMilliseconds(delay);
            }
            return a;
        }
        static DoubleAnimationBase Arrive(double from,double to,int ms,int delay,bool spring) {
            if(!Full||delay<=0)return Tween(from,to,ms,0,spring);
            var a=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
            a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from,KeyTime.FromTimeSpan(TimeSpan.Zero)));
            a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay))));
            a.KeyFrames.Add(new EasingDoubleKeyFrame(to,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay+ms)),Ease(spring)));
            return a;
        }
        public static void Fade(UIElement e,double opacity,int ms) {
            double start=e.Opacity;
            e.BeginAnimation(UIElement.OpacityProperty,null);
            e.Opacity=opacity;
            if(Enabled&&Math.Abs(start-opacity)>.001)
                e.BeginAnimation(UIElement.OpacityProperty,Tween(start,opacity,ms));
        }
        public static void Move(Animatable obj,DependencyProperty key,double to,int ms,bool spring=false){
            double from=(double)obj.GetValue(key);
            obj.BeginAnimation(key,null);
            obj.SetValue(key,to);
            if(Enabled&&Math.Abs(to-from)>.001)obj.BeginAnimation(key,Tween(from,to,ms,0,spring));
        }
        public static void Scale(ScaleTransform scale,double value,int ms,bool spring=false) {
            Move(scale,ScaleTransform.ScaleXProperty,value,ms,spring);
            Move(scale,ScaleTransform.ScaleYProperty,value,ms,spring);
        }
        // RenderTransform leaves hit boxes and the scroll extent in their final layout.
        public static void Entrance(FrameworkElement item,double dy=10,int delay=0,int ms=240,double scale=1){
            if(!Enabled)return;
            item.Opacity=1;
            item.BeginAnimation(UIElement.OpacityProperty,Arrive(0,1,Math.Min(190,ms),delay,false));
            item.RenderTransform=Transform.Identity;
            if(!Full)return;
            var group=new TransformGroup();
            if(scale!=1){
                item.RenderTransformOrigin=new Point(.5,.68);
                var zoom=new ScaleTransform(1,1);
                zoom.BeginAnimation(ScaleTransform.ScaleXProperty,Arrive(scale,1,ms,delay,dy>=12));
                zoom.BeginAnimation(ScaleTransform.ScaleYProperty,Arrive(scale,1,ms,delay,false));
                group.Children.Add(zoom);
            }
            if(dy!=0){
                var shift=new TranslateTransform();
                shift.BeginAnimation(TranslateTransform.YProperty,Arrive(dy,0,ms,delay,dy>=12));
                group.Children.Add(shift);
            }
            item.RenderTransform=group;
        }
        public static void MenuAnimation(){
            EventManager.RegisterClassHandler(typeof(ContextMenu),ContextMenu.OpenedEvent,new RoutedEventHandler(delegate(object sender,RoutedEventArgs args){
                var m=sender as ContextMenu;
                if(m==null||!Enabled)return;
                m.ApplyTemplate();
                var b=m.Template.FindName("flyout",m) as FrameworkElement;
                if(b!=null)Entrance(b,5,0,151,.975);
            }));
            EventManager.RegisterClassHandler(typeof(MenuItem),MenuItem.SubmenuOpenedEvent,new RoutedEventHandler(delegate(object sender,RoutedEventArgs args){
                var item=sender as MenuItem;
                if(item==null||!Enabled||!item.IsSubmenuOpen||args.OriginalSource!=item)return;
                var b=item.Template.FindName("children",item) as FrameworkElement;
                if(b!=null)Entrance(b,4,0,145,.982);
            }));
        }
        public static void Card(Button b){
            TranslateTransform slide=null;
            DropShadowEffect shadow=null;
            Border body=null,sweep=null;
            b.MouseEnter+=delegate{
                if(!Full||b.Template==null)return;
                var face=b.Template.FindName("face",b) as FrameworkElement;
                if(face==null)return;
                if(slide==null){
                    slide=new TranslateTransform();face.RenderTransform=slide;
                    body=b.Template.FindName("body",b) as Border;
                    sweep=b.Template.FindName("sweep",b) as Border;
                }
                Move(slide,TranslateTransform.YProperty,-2.6,205,true);
                if(body!=null){
                    if(shadow==null)shadow=UI.Shadow(9,3,.0);
                    body.Effect=shadow;Move(shadow,DropShadowEffect.OpacityProperty,.19,171);
                }
                if(sweep==null||!UI.Look.Has(Fx.Shine)||UI.Look.Strength(Fx.Shine)<=0)return;
                var ray=new LinearGradientBrush(new GradientStopCollection{
                    new GradientStop(Colors.Transparent,0),new GradientStop(Colors.Transparent,.30),
                    new GradientStop(UI.Parse(UI.IsGlass?"#DEFFFFFF":"#71A4D6FF"),.49),
                    new GradientStop(Colors.Transparent,.72),new GradientStop(Colors.Transparent,1)},23);
                var sheen=new TranslateTransform(-1.2,0);ray.RelativeTransform=sheen;
                sweep.Background=ray;sweep.Opacity=UI.Look.Strength(Fx.Shine)*.0085;
                Move(sheen,TranslateTransform.XProperty,1.5,810);
            };
            b.MouseLeave+=delegate{
                if(slide==null)return;
                Move(slide,TranslateTransform.YProperty,0,193);
                if(shadow!=null){
                    Move(shadow,DropShadowEffect.OpacityProperty,0,156);
                    if(body!=null)body.Effect=null;
                }
                if(sweep!=null){sweep.Opacity=0;sweep.Background=null;}
            };
        }
        public static void Feedback(Button button) {
            // Animate the template child only. Dock tracking and navigation use separate transforms.
            ScaleTransform press=null;
            Action<bool> change=delegate(bool down){
                if(!Full&&press==null)return;
                if(press==null){
                    var child=button.Template==null?null:button.Template.FindName("child",button) as FrameworkElement;
                    if(child==null)return;
                    child.RenderTransformOrigin=new Point(.5,.5);
                    press=new ScaleTransform(1,1);child.RenderTransform=press;
                }
                Scale(press,down&&Full?.945:1,down?82:260,!down);
            };
            button.PreviewMouseLeftButtonDown+=delegate{change(true);};
            button.PreviewMouseLeftButtonUp+=delegate{if(press!=null)change(false);};
            button.LostMouseCapture+=delegate{if(press!=null)change(false);};
            button.MouseLeave+=delegate{if(press!=null)change(false);};
        }
        public static void Hover(FrameworkElement control,FrameworkElement child,double target) {
            var scale=new ScaleTransform(1,1);
            var shift=new TranslateTransform();
            var group=new TransformGroup();group.Children.Add(scale);group.Children.Add(shift);
            child.RenderTransformOrigin=new Point(.5,.55);child.RenderTransform=group;
            Action<bool> step=delegate(bool active){
                bool lift=active&&Full;
                Scale(scale,lift?target:1,lift?230:175,lift);
                Move(shift,TranslateTransform.YProperty,lift?-1.8:0,190);
            };
            control.MouseEnter+=delegate{step(true);};control.MouseLeave+=delegate{step(false);};
        }
        public static void Rotate(FrameworkElement target,bool busy){
            var rotate=target.RenderTransform as RotateTransform;
            if(rotate==null) {rotate=new RotateTransform();target.RenderTransformOrigin=new Point(.5,.5);target.RenderTransform=rotate;}
            if(!busy||!Full){rotate.BeginAnimation(RotateTransform.AngleProperty,null);rotate.Angle=0;return;}
            if(rotate.HasAnimatedProperties)return;
            var spin=new DoubleAnimation(0,360,TimeSpan.FromMilliseconds(1200)){RepeatBehavior=RepeatBehavior.Forever};
            Timeline.SetDesiredFrameRate(spin,30);
            rotate.BeginAnimation(RotateTransform.AngleProperty,spin);
        }
    }
}
