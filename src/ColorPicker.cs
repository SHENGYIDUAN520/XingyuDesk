using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Xingyu {
    // Mouse/keyboard picker. Draft values never mutate preferences until the Apply button.
    sealed class ColorField:FrameworkElement {
        readonly bool hue;
        readonly Func<double[]> state;
        readonly Action<double,double> choose;
        public ColorField(bool hueBand,Func<double[]> read,Action<double,double> select){
            hue=hueBand;state=read;choose=select;Focusable=true;
            Cursor=Cursors.Cross;Width=368;Height=hue?25:172;
            System.Windows.Automation.AutomationProperties.SetName(this,hue?"色相，方向键调整":"饱和度和亮度，方向键调整");
            ToolTip=hue?"点击或拖动选择色相":"左右调饱和度，上下调亮度";
        }
        protected override void OnRender(DrawingContext d){
            if(ActualWidth<2||ActualHeight<2)return;
            var rect=new Rect(0,0,ActualWidth,ActualHeight);
            d.PushClip(new RectangleGeometry(rect,8,8));
            var v=state();
            if(hue){
                var stops=new GradientStopCollection();
                for(int n=0;n<=6;n++)stops.Add(new GradientStop(ColorPicker.Hsv(n*60,1,1),n/6d));
                d.DrawRectangle(new LinearGradientBrush(stops,new Point(0,0.5),new Point(1,0.5)),null,rect);
                double x=Math.Max(3,Math.Min(ActualWidth-3,v[0]/360*ActualWidth));
                d.DrawRoundedRectangle(null,new Pen(Brushes.Black,3),new Rect(x-3,2,6,ActualHeight-4),3,3);
                d.DrawRoundedRectangle(null,new Pen(Brushes.White,1.6),new Rect(x-3,2,6,ActualHeight-4),3,3);
            }else{
                var full=ColorPicker.Hsv(v[0],1,1);
                d.DrawRectangle(new LinearGradientBrush(Colors.White,full,new Point(0,.5),new Point(1,.5)),null,rect);
                d.DrawRectangle(new LinearGradientBrush(Color.FromArgb(0,0,0,0),Colors.Black,new Point(.5,0),new Point(.5,1)),null,rect);
                double x=Math.Max(7,Math.Min(ActualWidth-7,v[1]*ActualWidth));
                double y=Math.Max(7,Math.Min(ActualHeight-7,(1-v[2])*ActualHeight));
                d.DrawEllipse(null,new Pen(Brushes.Black,3.5),new Point(x,y),6,6);
                d.DrawEllipse(null,new Pen(Brushes.White,1.8),new Point(x,y),6,6);
            }
            d.Pop();
            d.DrawRoundedRectangle(null,new Pen(IsKeyboardFocused?UI.B(UI.Blue):UI.Paint(UI.Parse("#70AAB5C3")),IsKeyboardFocused?1.8:1),new Rect(.5,.5,ActualWidth-1,ActualHeight-1),8,8);
        }
        internal void ChooseNormalized(double x,double y){choose(ColorPicker.Clamp(x),ColorPicker.Clamp(y));InvalidateVisual();}
        void Pick(Point pt){ChooseNormalized(pt.X/Math.Max(1,ActualWidth),pt.Y/Math.Max(1,ActualHeight));}
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){
            base.OnMouseLeftButtonDown(e);Focus();CaptureMouse();Pick(e.GetPosition(this));e.Handled=true;
        }
        protected override void OnMouseMove(MouseEventArgs e){
            base.OnMouseMove(e);if(IsMouseCaptured&&e.LeftButton==MouseButtonState.Pressed){Pick(e.GetPosition(this));e.Handled=true;}
        }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){
            base.OnMouseLeftButtonUp(e);if(IsMouseCaptured){Pick(e.GetPosition(this));ReleaseMouseCapture();e.Handled=true;}
        }
        protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e){base.OnGotKeyboardFocus(e);InvalidateVisual();}
        protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e){base.OnLostKeyboardFocus(e);InvalidateVisual();}
        protected override void OnKeyDown(KeyEventArgs e){
            base.OnKeyDown(e);var v=state();double step=(Keyboard.Modifiers&ModifierKeys.Shift)!=0?.06:.015;
            double x=hue?v[0]/360:v[1],y=hue?0:1-v[2];
            if(e.Key==Key.Left)x-=step;else if(e.Key==Key.Right)x+=step;else if(e.Key==Key.Up){if(hue)x+=step;else y-=step;}
            else if(e.Key==Key.Down){if(hue)x-=step;else y+=step;}else return;
            ChooseNormalized(x,y);e.Handled=true;
        }
    }
    sealed class ColorPicker:StackPanel {
        double h,s,v;
        bool writing;
        string code;
        readonly Border sample;
        readonly TextBlock sampleText,notice;
        internal readonly ColorField Plane,Hue;
        internal readonly TextBox HexInput;
        internal readonly Button SaveButton,CancelButton;
        public string Selected {get{return code;}}
        public bool Valid {get;private set;}
        internal static double Clamp(double n){return Double.IsNaN(n)?0:Math.Max(0,Math.Min(1,n));}
        internal static Color Hsv(double hue,double sat,double val){
            hue=((hue%360)+360)%360;sat=Clamp(sat);val=Clamp(val);
            double c=val*sat,x=c*(1-Math.Abs((hue/60)%2-1)),m=val-c,r=0,g=0,b=0;
            if(hue<60){r=c;g=x;}else if(hue<120){r=x;g=c;}else if(hue<180){g=c;b=x;}else if(hue<240){g=x;b=c;}else if(hue<300){r=x;b=c;}else{r=c;b=x;}
            return Color.FromRgb((byte)Math.Round((r+m)*255),(byte)Math.Round((g+m)*255),(byte)Math.Round((b+m)*255));
        }
        internal static double[] ToHsv(Color col){
            double r=col.R/255d,g=col.G/255d,b=col.B/255d,max=Math.Max(r,Math.Max(g,b)),min=Math.Min(r,Math.Min(g,b)),delta=max-min,hue=0;
            if(delta>0){if(max==r)hue=60*((g-b)/delta%6);else if(max==g)hue=60*((b-r)/delta+2);else hue=60*((r-g)/delta+4);}
            if(hue<0)hue+=360;return new[]{hue,max==0?0:delta/max,max};
        }
        static string Hex(Color c){return "#"+c.R.ToString("X2")+c.G.ToString("X2")+c.B.ToString("X2");}
        double[] State(){return new[]{h,s,v};}
        public ColorPicker(string initial,Action<string> apply,Action cancel){
            Width=368;
            code=UI.Hex(initial,"#2562D6");var cv=ToHsv(UI.Parse(code));h=cv[0];s=cv[1];v=cv[2];
            Children.Add(UI.T("自定义颜色",20,UI.White,true));
            Children.Add(UI.Margin(UI.T("拖动色相与色板，或直接点击推荐颜色。",12.5,UI.Soft),0,6,0,13));
            Plane=new ColorField(false,State,delegate(double x,double y){s=x;v=1-y;Update(true);});
            Plane.Name="ColorPickerPlane";Children.Add(Plane);
            Hue=new ColorField(true,State,delegate(double x,double y){h=Math.Min(359.999,x*360);Update(true);});
            Hue.Name="ColorPickerHue";Children.Add(UI.Margin(Hue,0,8,0,12));
            var palette=UI.Row();
            foreach(string val in new[]{"#42CBB5","#73BDF3","#92A2F7","#D2B5F7","#F49EBE","#FFB994","#F9DC8B","#354A66"}){
                string color=val;var chip=UI.Size(UI.Box(null,null,10),29,29);chip.Background=UI.Paint(UI.Parse(color));
                var sw=UI.Btn(chip,()=>SetColor(color,true),color);sw.BorderThickness=new Thickness(1);sw.BorderBrush=UI.Paint(UI.Parse("#80FFFFFF"));palette.Children.Add(UI.Margin(sw,0,0,12));
            }
            Children.Add(UI.Margin(palette,0,1,0,14));
            var info=UI.Columns(-1,13,-1);
            sampleText=UI.T("颜色预览",13,UI.White,true);sampleText.HorizontalAlignment=HorizontalAlignment.Center;
            sample=UI.Box(sampleText,null,9);sample.Height=41;UI.Place(info,sample);
            HexInput=new TextBox{Text=code,MaxLength=7,FontSize=15,FontFamily=UI.Numbers,Foreground=UI.B(UI.White),Background=Brushes.Transparent,BorderThickness=new Thickness(0),VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(8,3,8,3),CaretBrush=UI.B(UI.Blue)};
            HexInput.Name="ColorPickerHex";System.Windows.Automation.AutomationProperties.SetName(HexInput,"HEX 六位颜色值");
            var hexBox=UI.Box(HexInput,"#0C1A32",9,3,"#587ABA");hexBox.Height=41;
            UI.Place(info,hexBox,2);Children.Add(info);
            notice=UI.T("HEX 可选填，选色后会自动更新。",12,UI.Soft);
            Children.Add(UI.Margin(notice,0,6,0,13));
            CancelButton=UI.LabelBtn(null,"取消",cancel);CancelButton.Name="ColorPickerCancel";
            SaveButton=UI.LabelBtn(UI.Check,"应用颜色",delegate{if(Valid)apply(Selected);},true);SaveButton.Name="ColorPickerApply";
            Children.Add(UI.End(UI.Row(CancelButton,UI.Margin(SaveButton,9))));
            HexInput.TextChanged+=delegate{
                if(writing)return;
                string text=HexInput.Text.Trim(),parsed=UI.Hex(text.StartsWith("#")?text:"#"+text,"");
                if(parsed==""){Valid=false;SaveButton.IsEnabled=false;notice.Text="请输入 6 位十六进制颜色，或直接拖动选色。";return;}
                SetColor(parsed,false);
            };
            SetColor(code,true);
        }
        internal void SetColor(string value,bool updateHex){
            var normalized=UI.Hex(value,"");if(normalized=="")return;
            var cv=ToHsv(UI.Parse(normalized));h=cv[0];s=cv[1];v=cv[2];Update(updateHex);
        }
        void Update(bool updateHex){
            var c=Hsv(h,s,v);code=Hex(c);Valid=true;
            if(updateHex){writing=true;HexInput.Text=code;writing=false;}
            sample.Background=UI.Paint(c);
            sampleText.Foreground=(.2126*c.R+.7152*c.G+.0722*c.B)>145?Brushes.Black:Brushes.White;
            notice.Text="HEX 可选填，选色后会自动更新。";SaveButton.IsEnabled=true;
            Plane.InvalidateVisual();Hue.InvalidateVisual();
        }
    }
    sealed partial class Library {
        void PickColor(string initial,Action<string> save){
            if(ask)return;
            ask=true;modal=UI.Layers();modal.Background=UI.B("#B6050C1D");
            Action cancel=delegate{stage.Children.Remove(modal);modal=null;ask=false;query.Focus();};
            var picker=new ColorPicker(initial,delegate(string value){cancel();save(value);},cancel);
            picker.Name="ColorPickerPanel";
            var surface=UI.Box(picker,"#1A2943",18,24,"#516588");surface.Effect=UI.Shadow();
            modal.Children.Add(UI.Center(surface));stage.Children.Add(modal);Motion.PageIn(surface);
            KeyboardNavigation.SetTabNavigation(modal,KeyboardNavigationMode.Cycle);
            modal.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.Key==Key.Escape){e.Handled=true;cancel();}
                else if(e.Key==Key.Enter&&picker.HexInput.IsKeyboardFocused&&picker.Valid){e.Handled=true;picker.SaveButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
            };
            picker.Plane.Focus();
        }
    }
}