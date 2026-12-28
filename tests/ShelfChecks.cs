using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Xingyu {
    // Inspect the same controls and transforms as the running shelf. No on-screen
    // window, system DPI change, installed program or personal profile is needed.
    sealed partial class Shelf {
        internal Grid AttachForLayout(double dpi){
            Content=null;
            var root=new Grid{UseLayoutRounding=true,SnapsToDevicePixels=true};
            root.Children.Add(surface);
            VisualTreeHelper.SetRootDpi(root,new DpiScale(dpi,dpi));
            return root;
        }
        static Rect BoundsIn(FrameworkElement item,Visual parent){
            return item.TransformToAncestor(parent).TransformBounds(new Rect(item.RenderSize));
        }
        internal void CheckLayout(Grid root,double dpi,double available){
            RefreshShelf();FitToWidth(available);
            VisualTreeHelper.SetRootDpi(root,new DpiScale(dpi,dpi));
            root.Measure(new Size(Width,Height));root.Arrange(new Rect(0,0,Width,Height));root.UpdateLayout();
            if(Width>available||Math.Abs(VisualTreeHelper.GetDpi(surface).DpiScaleX-dpi)>.001||
               cells.Any(c=>Math.Abs(VisualTreeHelper.GetDpi(c.Glyph).DpiScaleX-dpi)>.001))
                throw new InvalidOperationException("Unexpected dock width "+Width+" / "+available+" or DPI "+VisualTreeHelper.GetDpi(surface).DpiScaleX+" / "+dpi);
            var resting=cells.Select(c=>BoundsIn(c.Glyph,root)).ToArray();
            var slots=cells.Select(c=>BoundsIn(c.Slot,root)).ToArray();
            double step=pinRow.ActualWidth/cells.Count;
            foreach(int strength in new[]{0,70,100}){
                hub.P.Strengths["Dock"]=strength;
                // Sweep cell centers, transitions, and both ends of the row.
                for(int n=0;n<=cells.Count*4;n++){
                    PointAt(n*step/4,true);
                    var glass=BoundsIn(surface,root);
                    double right=glass.Left;
                    for(int j=0;j<cells.Count;j++){
                        var c=cells[j];var icon=BoundsIn(c.Glyph,root);
                        if((icon.Top-glass.Top)*dpi<1.95||(glass.Bottom-icon.Bottom)*dpi<1.95||
                           (icon.Left-right)*dpi<.95||icon.Right>glass.Right||BoundsIn(c.Slot,root)!=slots[j])
                            throw new InvalidOperationException("Dock icon out of bounds "+dpi+" size="+hub.P.Size+" pin="+j+" icon="+icon+" glass="+glass);
                        if(strength==0&&icon!=resting[j])throw new InvalidOperationException("Zero strength moved an icon");
                        if(n==4*j+2&&strength>0&&(icon.Width<resting[j].Width*1.1||icon.Top>=resting[j].Top))
                            throw new InvalidOperationException("Missing magnification "+dpi+" size="+hub.P.Size);
                        right=icon.Right;
                    }
                }
            }
            int center=cells.Count/2;
            PointAt((center+.5)*step,true);
            CheckPixels(root,dpi);
            PointAt(-1,true);
            for(int j=0;j<cells.Count;j++)
                if(BoundsIn(cells[j].Glyph,root)!=resting[j])throw new InvalidOperationException("Dock did not reset");
        }
        static int LabelCount(DependencyObject root){
            int count=0;var t=root as TextBlock;
            if(t!=null&&(t.Text=="应用库"||t.Text=="游戏"))count++;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)count+=LabelCount(VisualTreeHelper.GetChild(root,i));
            return count;
        }
        internal bool CheckDockLabels(Grid root,double dpi){
            hub.P.DockLabels=true;CheckLayout(root,dpi,2560/dpi);
            double wide=designedWidth;int count=LabelCount(root);
            hub.P.DockLabels=false;CheckLayout(root,dpi,2560/dpi);
            bool compact=designedWidth<wide&&LabelCount(root)==0;
            hub.P.DockLabels=true;CheckLayout(root,dpi,2560/dpi);
            return count==2&&compact&&LabelCount(root)==2;
        }
        internal bool CheckAnimation(Grid root){
            if(!Motion.Full)return true;
            var c=cells[cells.Count/2];
            Point center=c.Slot.TranslatePoint(new Point(c.Slot.ActualWidth/2,c.Slot.ActualHeight/2),pinRow);
            var glass=BoundsIn(surface,root);
            var rest=BoundsIn(c.Glyph,root);
            double peak=rest.Width;
            var sw=System.Diagnostics.Stopwatch.StartNew();
            int phase=0;
            PointAt(center.X);
            bool escaped=false;
            bool finished=Preview.Until(delegate{
                double t=sw.Elapsed.TotalMilliseconds;
                Rect b=BoundsIn(c.Glyph,root);
                if(!glass.Contains(b))escaped=true;
                peak=Math.Max(peak,b.Width);
                if(phase==0&&t>85){PointAt(-1);phase++;}
                else if(phase==1&&t>145){PointAt(center.X);phase++;}
                else if(phase==2&&t>395){PointAt(-1);phase++;}
                return phase==3&&t>685&&b==rest;
            },1600);
            return finished&&!escaped&&peak>rest.Width*1.1;
        }
        void CheckPixels(Grid root,double dpi){
            var image=new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth*dpi),(int)Math.Ceiling(root.ActualHeight*dpi),
                96*dpi,96*dpi,PixelFormats.Pbgra32);
            image.Render(root);
            int stride=image.PixelWidth*4;
            var pixels=new byte[stride*image.PixelHeight];image.CopyPixels(pixels,stride,0);
            foreach(var cell in cells){
                Rect b=BoundsIn(cell.Glyph,root);
                foreach(int x in new[]{(int)Math.Ceiling(b.Left*dpi)+1,(int)Math.Floor(b.Right*dpi)-2})
                foreach(int y in new[]{(int)Math.Ceiling(b.Top*dpi)+1,(int)Math.Floor(b.Bottom*dpi)-2}){
                    int k=y*stride+x*4;
                    if(pixels[k]<210||pixels[k+1]>45||pixels[k+2]<210){
                        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
                        using(var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"dock-failure.png")))png.Save(file);
                        for(FrameworkElement p=cell.Glyph;p!=null&&p!=root;p=VisualTreeHelper.GetParent(p) as FrameworkElement){
                            var clip=VisualTreeHelper.GetClip(p);
                            Console.WriteLine(p.GetType().Name+" size="+p.RenderSize+" rect="+BoundsIn(p,root)+" clip="+(clip==null?"none":clip.Bounds.ToString()));
                        }
                        throw new InvalidOperationException("Clipped dock corner: dpi="+dpi+" size="+hub.P.Size+" cell="+cells.IndexOf(cell)+" at "+x+","+y+" rect="+b);
                    }
                }
            }
        }
    }
    partial class Preview {
        static void ShelfChecks(){
            Check(Shelf.MinimizeRequest(0x112,0xf020)&&Shelf.MinimizeRequest(0x112,0xf023)&&
                !Shelf.MinimizeRequest(0x112,0xf060)&&!Shelf.MinimizeRequest(0x18,0xf020),
                "only the dock minimize command is consumed, including low system bits");
            Check(Json.Read<Prefs>("{\"Schema\":3}").DockLabels&&!Json.Read<Prefs>(Json.Write(new Prefs{DockLabels=false})).DockLabels,"dock labels default visible and persist when hidden");
            Files.Data=Path.Combine(target,"shelf-"+Guid.NewGuid().ToString("N"));
            using(var h=new Hub(true){Data=new Snapshot(),P=new Prefs{Theme=3,PinsSet=true,Quality=EffectField.HighRefresh}}){
                UI.ApplyLook(h.P);
                var pixels=new byte[64*64*4];
                for(int i=0;i<pixels.Length;i+=4)pixels[i]=pixels[i+2]=pixels[i+3]=255;
                var tile=BitmapSource.Create(64,64,96,96,PixelFormats.Pbgra32,null,pixels,64*4);
                tile.Freeze();Icons.Images["check-dock-square"]=tile;
                for(int i=0;i<12;i++)h.Data.Entries.Add(new Entry{Id="test-"+i,Name="Pin "+i,Icon="check-dock-square"});
                foreach(int percent in new[]{100,125,150,175,200,225,250,300,350,400}){
                    double dpi=percent/100d;
                    var dock=new Shelf(h);
                    var root=dock.AttachForLayout(dpi);
                    foreach(int size in new[]{0,1,2}){
                        h.P.Size=size;
                        foreach(int pins in new[]{1,8,12}){
                            h.P.Pins=h.Data.Entries.Take(pins).Select(e=>e.Id).ToList();
                            h.P.Gap=pins==1?8:pins==8?60:18;
                            dock.CheckLayout(root,dpi,(pins==12?1024:2560)/dpi);
                            if(percent==125&&pins==8&&Motion.Full)
                                Check(dock.CheckAnimation(root),"in-flight reversal and return at 125%, size "+size);
                        }
                        Check(true,"dock bounds, fixed slots and rendered corners at "+percent+"%, size "+size+" with 1/8/12 pins");
                    }
                    if(percent==125||percent==200){h.P.Size=1;h.P.Pins=h.Data.Entries.Take(8).Select(e=>e.Id).ToList();Check(dock.CheckDockLabels(root,dpi),"dock text toggles without removing icons or clipping at "+percent+"%");}
                    dock.Close();
                }
            }
        }
    }
}
