using System;
using System.Collections.Generic;
using System.Linq;
using Area=System.Drawing.Rectangle;

namespace Xingyu {
    // Coordinates are fractions of the available travel, not desktop pixels.
    // -1 means automatic placement. A monitor unplug never overwrites the saved choice.
    public sealed class WidgetPlacement {
        public bool Enabled,Locked;
        public int X=-1,Y=-1,Scale=100;
        public string Screen="";
        internal void Reset(){X=Y=-1;}
        internal void Normalize(){
            if(X<0||Y<0||X>10000||Y>10000)Reset();
            if(Scale!=85&&Scale!=100&&Scale!=115)Scale=100;
            if(String.IsNullOrWhiteSpace(Screen)||Screen.Length>80||Screen.Any(Char.IsControl))Screen="";
        }
    }
    public sealed class WidgetSettings {
        public Dictionary<string,WidgetPlacement> Layout=new Dictionary<string,WidgetPlacement>();
        public bool SundayFirst,HideTodoMarks;
        public WeatherCity City;
        public bool Fahrenheit;
        internal static WidgetSettings Validate(WidgetSettings settings){
            var s=settings??new WidgetSettings();
            s.City=WeatherCity.Validate(s.City);
            if(s.Layout==null)s.Layout=new Dictionary<string,WidgetPlacement>();
            foreach(var item in s.Layout.ToArray()){
                if(item.Value==null||String.IsNullOrWhiteSpace(item.Key)||item.Key.Length>64)s.Layout.Remove(item.Key);
                else item.Value.Normalize();
            }
            return s;
        }
        internal WidgetPlacement Edit(string id){
            WidgetPlacement entry;
            if(!Layout.TryGetValue(id,out entry))Layout[id]=entry=new WidgetPlacement();
            return entry;
        }
    }

    static class WidgetLayout {
        internal const int Width=328;
        internal sealed class Item {
            internal readonly WidgetPlacement Setting;
            internal readonly int Height;
            internal Area Bounds;
            internal Item(WidgetPlacement setting,int height){Setting=setting;Height=height;}
        }
        internal static Area Available(Area work,double dpi,Prefs prefs){
            // Keep room for the island, taskbar, shelf and audio strip on
            // smaller work areas as well. All coordinates here are physical.
            int edge=Math.Min(Math.Min(work.Width,work.Height)/24,(int)Math.Round(18*dpi));
            int top=prefs.IslandEnabled?Math.Min(work.Height/5,(int)Math.Round(86*dpi)):edge;
            int bottom=prefs.Dock?Math.Min(work.Height/4,(int)Math.Round((92+prefs.Gap+
                (prefs.AudioBars?prefs.AudioHeight:0))*dpi)):edge;
            return new Area(work.Left+edge,work.Top+top,Math.Max(1,work.Width-2*edge),Math.Max(1,work.Height-top-bottom));
        }
        static int Clamp(int value,int low,int high){return Math.Min(high,Math.Max(low,value));}
        internal static Area Move(Area work,Area bounds,int x,int y){
            return new Area(Clamp(x,work.Left,work.Right-bounds.Width),
                Clamp(y,work.Top,work.Bottom-bounds.Height),bounds.Width,bounds.Height);
        }
        internal static int Fraction(int offset,int travel){
            return travel<=0?0:Clamp((int)Math.Round(offset*10000d/travel),0,10000);
        }
        static Area Sized(Area work,Item item,double dpi,double fit){
            double scale=Math.Min(dpi*item.Setting.Scale/100d*fit,
                Math.Min(work.Width/(double)Width,work.Height/(double)item.Height));
            int w=Math.Max(1,(int)Math.Round(Width*scale)),h=Math.Max(1,(int)Math.Round(item.Height*scale));
            return new Area(work.Left+(int)Math.Round((work.Width-w)*Math.Max(0,item.Setting.X)/10000d),
                work.Top+(int)Math.Round((work.Height-h)*Math.Max(0,item.Setting.Y)/10000d),w,h);
        }
        static bool Pack(Area work,Item item,double dpi,double fit,List<Area> occupied){
            var box=Sized(work,item,dpi,fit);
            int gap=Math.Max(2,(int)Math.Round(12*dpi*fit));
            var rightEdges=new List<int>{work.Right};
            var topEdges=new List<int>{work.Top};
            foreach(var used in occupied){
                rightEdges.Add(used.Left-gap);
                topEdges.Add(used.Bottom+gap);
            }
            foreach(int right in rightEdges.OrderByDescending(x=>x)){
                foreach(int top in topEdges.OrderBy(y=>y)){
                    var candidate=new Area(right-box.Width,top,box.Width,box.Height);
                    if(!work.Contains(candidate)||occupied.Any(o=>Area.Inflate(o,gap,gap).IntersectsWith(candidate)))continue;
                    occupied.Add(candidate);item.Bounds=candidate;return true;
                }
            }
            return false;
        }
        internal static void Arrange(Area work,double dpi,IList<Item> items){
            // Pack from the top right downwards. A user-placed card keeps its
            // chosen size and position while automatic neighbours fit around it.
            var manual=items.Where(x=>x.Setting.X>=0).ToList();
            var auto=items.Where(x=>x.Setting.X<0).ToList();
            foreach(var item in manual)item.Bounds=Sized(work,item,dpi,1);
            // A narrow portrait screen at 250–400% can require less than half
            // the requested size, even with no manual cards in the way.
            for(int step=20;step>=3;step--){
                var used=manual.Select(x=>x.Bounds).ToList();
                if(auto.All(x=>Pack(work,x,dpi,step/20d,used)))return;
            }
            // A manually placed card may occupy the entire work area. Stagger
            // the remaining titles without persisting a forced resize.
            for(int i=0;i<auto.Count;i++){
                var card=Sized(work,auto[i],dpi,.5);
                auto[i].Bounds=Move(work,card,work.Right-card.Width-i*24,work.Top+i*38);
            }
        }
    }
}
