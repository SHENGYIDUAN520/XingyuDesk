using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Effects;
using System.Windows.Media.Animation;
using System.Windows.Markup;
using System.Reflection;
using System.Linq;
using System.Globalization;
using System.Windows.Threading;

namespace Xingyu {
    static partial class UI {
        public const string White="#F4F7FF",Ink="#DDE8FE",Soft="#A5B4D1",Mute="#899BBE",Pale="#C5D5F3",Blue="#91C6FF",Mint="#66E7CF",Purple="#B1A8FF",Surface="#1A2944",Line="#31415F",Panel="#16233C",Yellow="#FBD487";
        public const string Home="\uE80F",Apps="\uE8A9",Star="\uE734",StarFull="\uE735",Clock="\uE81C",Settings="\uE713",Folder="\uE8B7",Arrow="\uE76C",Refresh="\uE72C",Search="\uE721",Plus="\uE710",Close="\uE8BB",Check="\uE73E",Pin="\uE718",Unpin="\uE77A",Game="\uE7FC",Eye="\uE890",Hide="\uED1A",Menu="\uE712",Down="\uE70D",List="\uE8FD",Back="\uE72B",Delete="\uE74D",External="\uE8A7",Edit="\uE70F",Info="\uE946",Sort="\uE8CB",Right="\uE72A",Desktop="\uE7F4",GridIcon="\uECA5",Filter="\uE71C",Launch="\uE768",AddFolder="\uE8F4";
        public static readonly FontFamily Han=new FontFamily("Microsoft YaHei UI, Microsoft YaHei, Segoe UI");
        public static readonly FontFamily Numbers=new FontFamily("Segoe UI Variable Display, Segoe UI, Microsoft YaHei UI");
        static readonly FontFamily IconsFont=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        static readonly Dictionary<string,SolidColorBrush> brushes=new Dictionary<string,SolidColorBrush>();
        public static SolidColorBrush B(string c){
            if(c==null||c=="")return Brushes.Transparent;
            SolidColorBrush b;
            if(!brushes.TryGetValue(c,out b)){
                b=new SolidColorBrush(Tint(c,Theme));brushes[c]=b;
            }
            return b;
        }
        public static void Start(){
            Motion.MenuAnimation();
            var r=Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xaml");
            using(r)Application.Current.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(r));
            ToolTipService.InitialShowDelayProperty.OverrideMetadata(typeof(FrameworkElement),new FrameworkPropertyMetadata(330));
            ToolTipService.ShowDurationProperty.OverrideMetadata(typeof(FrameworkElement),new FrameworkPropertyMetadata(16000));
        }
        public static LinearGradientBrush Gradient(string from,string to,double deg=0){
            string key=from+"|"+to+"|"+deg.ToString(CultureInfo.InvariantCulture);
            LinearGradientBrush b;
            if(!gradients.TryGetValue(key,out b)){
                b=new LinearGradientBrush(B(from).Color,B(to).Color,deg);
                gradients[key]=b;
            }
            return b;
        }
        public static TextBlock T(string s,double size=14,string color=White,bool bold=false) {
            return new TextBlock {Text=s??"",FontFamily=Han,FontSize=size,Foreground=B(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
                VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap};
        }
        public static TextBlock Num(string s,double size=14,string color=White,bool bold=false) {
            var t=T(s,size,color,bold);t.FontFamily=Numbers;return t;
        }
        public static TextBlock G(string glyph,double size=16,string color=Soft) {
            var t=T(glyph,size,color);t.FontFamily=IconsFont;t.TextAlignment=TextAlignment.Center;t.HorizontalAlignment=HorizontalAlignment.Center;t.TextTrimming=TextTrimming.None;return t;
        }
        public static FrameworkElement Glyph(string code,double size=16,string color=Soft) {
            if(code==Game) {
                var v=new Viewbox{Width=size*1.13,Height=size,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
                var canvas=new Canvas{Width=26,Height=22};
                var p=new System.Windows.Shapes.Path {Data=Geometry.Parse("M 9,4 Q 13,5.1 17,4 C 21,3 23,5.3 24.25,13.7 Q 25.9,23 20.7,18.8 L 17.1,15.35 L 8.9,15.35 L 5.3,18.8 Q .1,23 1.75,13.7 C 3,5.3 5,3 9,4 Z M 6.1,9.95 L 10.1,9.95 M 8.1,7.95 L 8.1,11.95"),Stroke=B(color),StrokeThickness=1.75,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round};
                canvas.Children.Add(p);
                foreach(var pt in new[]{new Point(17,11.2),new Point(19.8,8.6)}){
                    var dot=new Ellipse{Width=2.6,Height=2.6,Fill=B(color)};Canvas.SetLeft(dot,pt.X-1.3);Canvas.SetTop(dot,pt.Y-1.3);canvas.Children.Add(dot);
                }
                v.Child=canvas;return v;
            }
            return G(code,size,color);
        }
        public static StackPanel Row(params UIElement[] items){var p=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};foreach(var i in items)if(i!=null)p.Children.Add(i);return p;}
        public static StackPanel Col(params UIElement[] items){var p=new StackPanel{Orientation=Orientation.Vertical};foreach(var i in items)if(i!=null)p.Children.Add(i);return p;}
        public static T Margin<T>(T el,double left,double top=0,double right=0,double bottom=0)where T:FrameworkElement{el.Margin=new Thickness(left,top,right,bottom);return el;}
        public static T Size<T>(T el,double width,double height=Double.NaN)where T:FrameworkElement{el.Width=width;el.Height=height;return el;}
        public static T Center<T>(T el)where T:FrameworkElement{el.VerticalAlignment=VerticalAlignment.Center;el.HorizontalAlignment=HorizontalAlignment.Center;return el;}
        public static T End<T>(T el)where T:FrameworkElement{el.HorizontalAlignment=HorizontalAlignment.Right;el.VerticalAlignment=VerticalAlignment.Center;return el;}
        public static Border Box(UIElement child,string bg,double radius=12,double pad=0,string border=null) {
            return new Border{Child=child,Background=B(bg),CornerRadius=new CornerRadius(radius),Padding=new Thickness(pad),BorderBrush=B(border),BorderThickness=new Thickness(border==null?0:1)};
        }
        public static Grid Layers(params UIElement[] items){var g=new Grid();foreach(var i in items)if(i!=null)g.Children.Add(i);return g;}
        public static Grid Columns(params double[] widths){
            Grid g=new Grid();
            foreach(double w in widths)g.ColumnDefinitions.Add(new ColumnDefinition{Width=w>0?new GridLength(w):w<0?new GridLength(-w,GridUnitType.Star):GridLength.Auto});
            return g;
        }
        public static Grid Rows(params double[] heights){
            Grid g=new Grid();
            foreach(double h in heights)g.RowDefinitions.Add(new RowDefinition{Height=h>0?new GridLength(h):h<0?new GridLength(-h,GridUnitType.Star):GridLength.Auto});
            return g;
        }
        public static T Place<T>(Grid grid,T item,int col=0,int row=0)where T:UIElement {Grid.SetColumn(item,col);Grid.SetRow(item,row);grid.Children.Add(item);return item;}
        public static Border Rule(bool vert=false,string color="#253653",double gap=0) {
            var b=Box(null,color,0);if(vert){b.Width=1;b.Margin=new Thickness(gap,0,gap,0);}else{b.Height=1;b.Margin=new Thickness(0,gap,0,gap);}return b;
        }
        public static Button Btn(UIElement content,Action click,string hint=null,string bg=null) {
            var b=new Button{Content=content,Padding=new Thickness(0),Background=B(bg),ToolTip=hint,FontFamily=Han,Focusable=true,IsTabStop=true};
            if(hint!=null)System.Windows.Automation.AutomationProperties.SetName(b,hint.Split('\n')[0]);
            Motion.Feedback(b);
            if(click!=null)b.Click+=delegate{click();};
            return b;
        }
        public static Button IconBtn(string code,string hint,Action click,double dimension=36,string fg=Pale,string bg=null) {
            return Size(Btn(Glyph(code,16,fg),click,hint,bg),dimension,dimension);
        }
        public static Button LabelBtn(string code,string label,Action click,bool primary=false){
            var text=T(label,13,primary?White:Pale,true);
            var row=Row(code==null?null:Margin(Glyph(code,14,primary?White:Blue),0,0,8),text);
            var b=Btn(Center(row),click,null,primary?"#536FEA":"#243553");
            if(primary&&IsGlass){
                text.Foreground=Brushes.White;
                if(row.Children.Count>1&&row.Children[0] is TextBlock)((TextBlock)row.Children[0]).Foreground=Brushes.White;
            }
            if(primary){b.Background=Gradient("#416FD9","#6850D5",16);b.BorderBrush=B("#7FA1C4FF");}
            b.Padding=new Thickness(13,0,13,0);b.Height=35;return b;
        }
        public static Border Tag(string s,string fg=Blue,string bg="#263858"){
            var o=Box(T(s,11.5,fg,true),bg,7);o.Padding=new Thickness(8,3,8,3);o.VerticalAlignment=VerticalAlignment.Center;return o;
        }
        public static ScrollViewer Scroll(UIElement child){
            return new ScrollViewer{Content=child,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false,PanningMode=PanningMode.VerticalOnly,Focusable=false};
        }
        public static MenuItem Item(string text,string icon,Action action,string color=Blue){
            var item=new MenuItem{Header=T(text,13,Ink),Icon=String.IsNullOrEmpty(icon)?null:Glyph(icon,14,color)};
            if(action!=null)item.Click+=delegate(object s,RoutedEventArgs e){e.Handled=true;action();};
            return item;
        }
        public static void Split(ContextMenu m){
            var s=new Separator{Height=1,Margin=new Thickness(8,5,8,5),Background=B("#3B4D69")};
            var f=new FrameworkElementFactory(typeof(Border));f.SetValue(Border.BackgroundProperty,B("#3B4D69"));
            s.Template=new ControlTemplate(typeof(Separator)){VisualTree=f};m.Items.Add(s);
        }
        public static void Open(ContextMenu menu,FrameworkElement at,bool above=false){
            menu.PlacementTarget=at;menu.Placement=above?PlacementMode.Top:PlacementMode.Bottom;
            menu.VerticalOffset=above?-6:6;menu.IsOpen=true;
        }
        public static void Context(FrameworkElement el,Func<ContextMenu> create) {
            el.PreviewMouseRightButtonUp+=delegate(object sender,MouseButtonEventArgs e){
                e.Handled=true;var menu=create();menu.PlacementTarget=el;menu.Placement=PlacementMode.MousePoint;menu.IsOpen=true;
            };
            el.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if((e.Key==Key.Apps)||(e.Key==Key.F10&&Keyboard.Modifiers==ModifierKeys.Shift)){e.Handled=true;Open(create(),el);}
            };
        }
        public static DropShadowEffect Shadow(double blur=24,double depth=6,double alpha=.36) {
            return new DropShadowEffect{BlurRadius=blur,ShadowDepth=depth,Direction=270,Color=B("#00081F").Color,Opacity=alpha,RenderingBias=RenderingBias.Performance};
        }
        public static string ColorFor(string g) {
            switch(g){
              case Groups.Chat:return "#60DCC2";case Groups.Media:return "#FF9FBE";case Groups.Web:return "#75C9FF";case Groups.Device:return "#93ACFF";
              case Groups.Cloud:return "#75DBF9";case Groups.Play:return "#D5A4FF";case Groups.Game:return "#A7A3FF";case Groups.Work:return "#F6C38D";
              case Groups.Development:return "#69DCC9";case Groups.System:return "#AFC5E7";default:return "#B6B6EE";
            }
        }
        public static string Symbol(string g){
            switch(g){
              case Groups.Chat:return "\uE8BD";case Groups.Web:return "\uE774";case Groups.Media:return "\uE8D6";case Groups.Device:return "\uE7F4";
              case Groups.Cloud:return "\uE896";case Groups.Play:return "\uE90F";case Groups.Game:return Game;case Groups.Work:return "\uE70F";
              case Groups.Development:return "\uE943";case Groups.System:return "\uE713";default:return Folder;
            }
        }
        public static FrameworkElement AppIcon(Entry e,double size) {
            return Icons.For(e,size);
        }
        public static void Animate(FrameworkElement control,FrameworkElement child,double target) {
            Motion.Hover(control,child,target);
        }
    }
}
