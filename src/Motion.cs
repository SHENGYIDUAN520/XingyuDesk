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
        public static int Level,Quality=EffectField.HighRefresh,Profile=1,Speed=100;
        public static readonly string[] Profiles={"轻盈淡入","弹性浮动","横向滑移","聚合缩放","随机过渡","纵向浮入","旋转轻展","宽窄舒展","对角滑入"};
        static readonly Random motionRandom=new Random();
        static readonly int[] randomProfiles={0,1,2,3,5,6,7,8};
        static int randomNext=randomProfiles.Length,lastProfile=1;
        internal static int NormalizeProfile(int profile){return profile<0?0:profile>=Profiles.Length?4:profile;}
        internal static int ChooseProfile(){
            int p=NormalizeProfile(Profile);if(p!=4){randomNext=randomProfiles.Length;return lastProfile=p;}
            if(randomNext>=randomProfiles.Length){
                for(int i=randomProfiles.Length-1;i>0;i--){
                    int j=motionRandom.Next(i+1),v=randomProfiles[i];randomProfiles[i]=randomProfiles[j];randomProfiles[j]=v;
                }
                // Every eight transitions cover all concrete styles, with no adjacent repeat across reshuffles.
                if(randomProfiles[0]==lastProfile){
                    int j=motionRandom.Next(1,randomProfiles.Length),v=randomProfiles[0];randomProfiles[0]=randomProfiles[j];randomProfiles[j]=v;
                }
                randomNext=0;
            }
            return lastProfile=randomProfiles[randomNext++];
        }
        public static bool Suspended;
        public static bool Enabled {get{return Quality>0&&Level<2&&!Suspended&&SystemParameters.ClientAreaAnimation;}}
        public static bool Full {get{return Level==0&&Enabled;}}
        // A grid can start dozens of timelines in one layout pass. Query the
        // driver once for that burst, still resolving the window's screen each time.
        [ThreadStatic]static string rateDevice;
        [ThreadStatic]static int rateStamp,rateValue;
        internal static void ResetRate(){rateDevice=null;}
        internal static int RateFor(Visual target){
            var screen=Displays.ScreenOf(target);
            int now=Environment.TickCount;
            if(rateDevice!=screen.DeviceName||unchecked((uint)(now-rateStamp))>=500){
                rateValue=EffectField.Fps(EffectField.HighRefresh,Displays.RefreshRate(screen));
                rateDevice=screen.DeviceName;rateStamp=now;
            }
            return rateValue;
        }
        internal static void Pace(Timeline timeline,int rate){
            if(Quality==EffectField.HighRefresh&&rate>0)Timeline.SetDesiredFrameRate(timeline,rate);
        }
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
        static DoubleAnimationBase Arrive(double from,double to,int ms,int delay,bool spring,int rate) {
            if(!Full||delay<=0){
                var direct=Tween(from,to,ms,0,spring);Pace(direct,rate);return direct;
            }
            var a=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
            Pace(a,rate);
            a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from,KeyTime.FromTimeSpan(TimeSpan.Zero)));
            a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay))));
            a.KeyFrames.Add(new EasingDoubleKeyFrame(to,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay+ms)),Ease(spring)));
            return a;
        }
        public static void Fade(UIElement e,double opacity,int ms,int rate=0) {
            double start=e.Opacity;
            e.BeginAnimation(UIElement.OpacityProperty,null);
            e.Opacity=opacity;
            if(Enabled&&Math.Abs(start-opacity)>.001){
                var a=Tween(start,opacity,ms);Pace(a,rate);
                e.BeginAnimation(UIElement.OpacityProperty,a);
            }
        }
        public static void Move(Animatable obj,DependencyProperty key,double to,int ms,bool spring=false,int rate=0){
            double from=(double)obj.GetValue(key);
            obj.BeginAnimation(key,null);
            obj.SetValue(key,to);
            if(Enabled&&Math.Abs(to-from)>.001){
                var a=Tween(from,to,ms,0,spring);Pace(a,rate);obj.BeginAnimation(key,a);
            }
        }
        public static void Scale(ScaleTransform scale,double value,int ms,bool spring=false,int rate=0) {
            Move(scale,ScaleTransform.ScaleXProperty,value,ms,spring,rate);
            Move(scale,ScaleTransform.ScaleYProperty,value,ms,spring,rate);
        }
        // RenderTransform leaves hit boxes and the scroll extent in their final layout.
        public static void Entrance(FrameworkElement item,double dy=10,int delay=0,int ms=240,double scale=1){
            if(!Enabled)return;
            item.Opacity=1;
            int rate=Quality==EffectField.HighRefresh?RateFor(item):0;
            item.BeginAnimation(UIElement.OpacityProperty,Arrive(0,1,Math.Min(190,ms),delay,false,rate));
            item.RenderTransform=Transform.Identity;
            if(!Full)return;
            var group=new TransformGroup();
            if(scale!=1){
                item.RenderTransformOrigin=new Point(.5,.68);
                var zoom=new ScaleTransform(1,1);
                zoom.BeginAnimation(ScaleTransform.ScaleXProperty,Arrive(scale,1,ms,delay,dy>=12,rate));
                zoom.BeginAnimation(ScaleTransform.ScaleYProperty,Arrive(scale,1,ms,delay,false,rate));
                group.Children.Add(zoom);
            }
            if(dy!=0){
                var shift=new TranslateTransform();
                shift.BeginAnimation(TranslateTransform.YProperty,Arrive(dy,0,ms,delay,dy>=12,rate));
                group.Children.Add(shift);
            }
            item.RenderTransform=group;
        }
        // The new app-level transitions use only bounded transforms and opacity.
        // Each visual owns one cancellable transition; a rapid open/reopen invalidates
        // its old completion, and an exit timer is a bounded fallback.
        sealed class TransitionState {
            public int Version;public System.Windows.Threading.DispatcherTimer Timer;public TransitionState(){}
        }
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FrameworkElement,TransitionState> transitions=
            new System.Runtime.CompilerServices.ConditionalWeakTable<FrameworkElement,TransitionState>();
        internal struct TransitionPose {
            public double X,Y,Scale,ScaleY,Angle;
            public TransitionPose(double x,double y,double scale,double scaleY=Double.NaN,double angle=0){
                X=x;Y=y;Scale=scale;ScaleY=Double.IsNaN(scaleY)?scale:scaleY;Angle=angle;
            }
        }
        internal static TransitionPose Pose(int style,bool window,bool outgoing,int direction,bool full){
            if(!full||style==0)return new TransitionPose(0,0,1);
            double sign=direction<0?-1:1;
            if(style==2)return new TransitionPose(sign*(window?28:24)*(outgoing?-1:1),0,window?.97:1);
            if(style==3)return new TransitionPose(0,0,window?(outgoing?.86:.88):.95);
            if(style==5)return new TransitionPose(0,(window?46:29)*(outgoing?-1:1),1);
            if(style==6)return new TransitionPose(0,window?9:5,window?.95:.975,Double.NaN,sign*(outgoing?3.2:-4.5));
            if(style==7)return new TransitionPose(0,0,window?.77:.85,window?.97:.99);
            if(style==8)return new TransitionPose(sign*(window?34:24)*(outgoing?-1:1),(window?23:15)*(outgoing?-1:1),window?.96:.985);
            return new TransitionPose(0,window?20:11,window?(outgoing?.91:.93):.985);
        }
        internal static int TransitionDuration(bool window,bool outgoing){
            int ms=window?(outgoing?230:330):(outgoing?170:240);
            return Duration(Math.Max(90,(int)(ms*100d/Math.Max(60,Math.Min(160,Speed)))));
        }
        public static void ResetTransition(FrameworkElement item){
            if(item==null)return;
            var state=transitions.GetOrCreateValue(item);state.Version++;
            if(state.Timer!=null){state.Timer.Stop();state.Timer=null;}
            item.BeginAnimation(UIElement.OpacityProperty,null);item.Opacity=1;
            item.RenderTransform=Transform.Identity;
        }
        static DoubleAnimation TransitionValue(double from,double to,int ms,bool outgoing){
            return new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(ms)){
                EasingFunction=outgoing?(IEasingFunction)new CubicEase{EasingMode=EasingMode.EaseIn}
                    :new CubicEase{EasingMode=EasingMode.EaseOut},
                FillBehavior=FillBehavior.HoldEnd};
        }
        static void Transit(FrameworkElement item,bool window,bool outgoing,int direction,Action done){
            if(item==null){if(done!=null)done();return;}
            // An outgoing animation starts from the current displayed opacity;
            // resetting the former animation cannot create a fully opaque flash.
            double previousOpacity=outgoing?item.Opacity:0;var prior=item.RenderTransform==null?Matrix.Identity:item.RenderTransform.Value;
            ResetTransition(item);
            if(!Enabled){if(done!=null)done();return;}
            var state=transitions.GetOrCreateValue(item);int token=++state.Version;
            int style=ChooseProfile();var pose=Pose(style,window,outgoing,direction,Full);
            int ms=TransitionDuration(window,outgoing);
            var scale=new ScaleTransform(1,1);var shift=new TranslateTransform();
            var group=new TransformGroup();group.Children.Add(scale);
            // Decompose the displayed scale/rotation before reversing an unfinished transition.
            double priorX=Math.Sqrt(prior.M11*prior.M11+prior.M12*prior.M12);
            double priorY=Math.Sqrt(prior.M21*prior.M21+prior.M22*prior.M22);
            double priorAngle=Math.Atan2(prior.M12,prior.M11)*180/Math.PI;
            RotateTransform rotate=null;
            if(pose.Angle!=0||(outgoing&&Full&&Math.Abs(priorAngle)>.01)){rotate=new RotateTransform();group.Children.Add(rotate);}
            group.Children.Add(shift);
            item.RenderTransformOrigin=new Point(.5,.5);item.RenderTransform=group;
            int rate=Quality==EffectField.HighRefresh?RateFor(item):0;
            Func<double,double,double,DoubleAnimation> make=(from,to,current)=>{
                var animation=TransitionValue(outgoing?current:from,outgoing?from:to,ms,outgoing);
                Pace(animation,rate);return animation;
            };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,make(pose.Scale,1,Full?priorX:1));
            scale.BeginAnimation(ScaleTransform.ScaleYProperty,make(pose.ScaleY,1,Full?priorY:1));
            if(rotate!=null)rotate.BeginAnimation(RotateTransform.AngleProperty,make(pose.Angle,0,Full?priorAngle:0));
            shift.BeginAnimation(TranslateTransform.XProperty,make(pose.X,0,Full?prior.OffsetX:0));
            if(!outgoing&&Full&&style==1){
                var settle=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.HoldEnd};
                Pace(settle,rate);
                settle.KeyFrames.Add(new DiscreteDoubleKeyFrame(pose.Y,KeyTime.FromTimeSpan(TimeSpan.Zero)));
                settle.KeyFrames.Add(new EasingDoubleKeyFrame(window?-2.5:-1.5,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms*.78)),Ease()));
                settle.KeyFrames.Add(new EasingDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms)),Ease()));
                shift.BeginAnimation(TranslateTransform.YProperty,settle);
            }else shift.BeginAnimation(TranslateTransform.YProperty,make(pose.Y,0,Full?prior.OffsetY:0));
            var fade=TransitionValue(outgoing?previousOpacity:0,outgoing?0:1,ms,outgoing);
            Pace(fade,rate);
            bool complete=false;
            Action finish=delegate{
                if(complete||state.Version!=token)return;
                complete=true;
                if(state.Timer!=null){state.Timer.Stop();state.Timer=null;}
                if(outgoing){if(done!=null)done();}
                else ResetTransition(item);
            };
            fade.Completed+=delegate{finish();};
            var timer=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background){
                Interval=TimeSpan.FromMilliseconds(ms+120)};
            timer.Tick+=delegate{timer.Stop();finish();};
            state.Timer=timer;timer.Start();
            item.BeginAnimation(UIElement.OpacityProperty,fade);
        }
        public static void WindowIn(FrameworkElement item){Transit(item,true,false,1,null);}
        public static void PageIn(FrameworkElement item,int direction=1){Transit(item,false,false,direction,null);}
        public static void WindowOut(FrameworkElement item,Action done){Transit(item,true,true,1,done);}
        public static void PageOut(FrameworkElement item,Action done){Transit(item,false,true,1,done);}
        public static void MenuAnimation(){
            EventManager.RegisterClassHandler(typeof(ContextMenu),ContextMenu.OpenedEvent,new RoutedEventHandler(delegate(object sender,RoutedEventArgs args){
                var m=sender as ContextMenu;
                if(m==null||!Enabled)return;
                m.ApplyTemplate();
                var b=m.Template.FindName("flyout",m) as FrameworkElement;
                if(b!=null)PageIn(b);
            }));
            EventManager.RegisterClassHandler(typeof(MenuItem),MenuItem.SubmenuOpenedEvent,new RoutedEventHandler(delegate(object sender,RoutedEventArgs args){
                var item=sender as MenuItem;
                if(item==null||!Enabled||!item.IsSubmenuOpen||args.OriginalSource!=item)return;
                var popup=item.Template.FindName("PART_Popup",item) as System.Windows.Controls.Primitives.Popup;var b=popup==null?null:popup.Child as FrameworkElement;
                if(b!=null)PageIn(b);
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
                int rate=Quality==EffectField.HighRefresh?RateFor(b):0;
                Move(slide,TranslateTransform.YProperty,-2.6,205,true,rate);
                if(body!=null){
                    if(shadow==null)shadow=UI.Shadow(9,3,.0);
                    body.Effect=shadow;Move(shadow,DropShadowEffect.OpacityProperty,.19,171,false,rate);
                }
                if(sweep==null||!UI.Look.Has(Fx.Shine)||UI.Look.Strength(Fx.Shine)<=0)return;
                var ray=new LinearGradientBrush(new GradientStopCollection{
                    new GradientStop(Colors.Transparent,0),new GradientStop(Colors.Transparent,.30),
                    new GradientStop(UI.Parse(UI.IsLightPalette?"#DEFFFFFF":"#71A4D6FF"),.49),
                    new GradientStop(Colors.Transparent,.72),new GradientStop(Colors.Transparent,1)},23);
                var sheen=new TranslateTransform(-1.2,0);ray.RelativeTransform=sheen;
                sweep.Background=ray;sweep.Opacity=UI.Look.Strength(Fx.Shine)*.0085;
                Move(sheen,TranslateTransform.XProperty,1.5,810,false,rate);
            };
            b.MouseLeave+=delegate{
                if(slide==null)return;
                int rate=Quality==EffectField.HighRefresh?RateFor(b):0;
                Move(slide,TranslateTransform.YProperty,0,193,false,rate);
                if(shadow!=null){
                    Move(shadow,DropShadowEffect.OpacityProperty,0,156,false,rate);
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
                int chosen=Profile==4?lastProfile:Profile;double compressed=chosen==1?.89:chosen==2?.94:chosen==3?.86:chosen==6?.92:chosen==8?.93:.96;
                int rate=Quality==EffectField.HighRefresh?RateFor(button):0;
                if(chosen==7){Move(press,ScaleTransform.ScaleXProperty,down&&Full?.88:1,down?76:225,false,rate);Move(press,ScaleTransform.ScaleYProperty,down&&Full?.98:1,down?76:225,false,rate);}
                else Scale(press,down&&Full?compressed:1,down?76:225,!down&&chosen==1,rate);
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
                int rate=Quality==EffectField.HighRefresh?RateFor(control):0;
                Scale(scale,lift?target:1,lift?230:175,lift,rate);
                Move(shift,TranslateTransform.YProperty,lift?-1.8:0,190,false,rate);
            };
            control.MouseEnter+=delegate{step(true);};control.MouseLeave+=delegate{step(false);};
        }
        public static void Rotate(FrameworkElement target,bool busy){
            var rotate=target.RenderTransform as RotateTransform;
            if(rotate==null) {rotate=new RotateTransform();target.RenderTransformOrigin=new Point(.5,.5);target.RenderTransform=rotate;}
            if(!busy||!Full){rotate.BeginAnimation(RotateTransform.AngleProperty,null);rotate.Angle=0;return;}
            if(rotate.HasAnimatedProperties)return;
            var spin=new DoubleAnimation(0,360,TimeSpan.FromMilliseconds(1200)){RepeatBehavior=RepeatBehavior.Forever};
            Timeline.SetDesiredFrameRate(spin,Quality==EffectField.HighRefresh?RateFor(target):30);
            rotate.BeginAnimation(RotateTransform.AngleProperty,spin);
        }
    }
}
