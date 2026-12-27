using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace Xingyu {
    // Stackable fixed-height row virtualization for mixed hero, section and list content.
    // Keep a single scrolling surface for headings, keyboard navigation and grouped results.
    sealed class ViewportRows:Canvas,IDisposable {
        readonly ScrollViewer owner;
        readonly FrameworkElement content;
        readonly int length;
        readonly double stride;
        readonly Func<int,FrameworkElement> build;
        readonly Action<int> release;
        readonly Dictionary<int,FrameworkElement> realized=new Dictionary<int,FrameworkElement>();
        bool detached;
        public int Count {get{return realized.Count;}}
        public ViewportRows(ScrollViewer scroll,FrameworkElement root,int count,double height,Func<int,FrameworkElement> factory,Action<int> clear){
            owner=scroll;content=root;length=count;stride=height;build=factory;release=clear;
            Height=count*stride;HorizontalAlignment=HorizontalAlignment.Stretch;
            owner.ScrollChanged+=Scrolled;SizeChanged+=Resized;
            Loaded+=delegate{Refresh();};
        }
        void Scrolled(object o,ScrollChangedEventArgs args){if(args.OriginalSource==owner)Refresh();}
        void Resized(object o,SizeChangedEventArgs args){Refresh();}
        double Origin {get{return TranslatePoint(new Point(0,0),content).Y;}}
        void Realize(int index){
            if(detached||index<0||index>=length)return;
            FrameworkElement row;
            if(!realized.TryGetValue(index,out row)){
                row=build(index);row.Height=stride;
                SetTop(row,index*stride);SetLeft(row,0);
                // Keep tab order consistent even after scrolling in reverse.
                KeyboardNavigation.SetTabIndex(row,index);
                int at=realized.Keys.Count(x=>x<index);
                realized.Add(index,row);Children.Insert(at,row);
            }
            if(ActualWidth>0&&row.Width!=ActualWidth)row.Width=ActualWidth;
        }
        public void Refresh(){
            if(detached||ActualWidth<=0||!IsDescendantOf(content))return;
            double offset=owner.VerticalOffset-Origin,view=owner.ViewportHeight;
            if(view<=0)view=644;
            int min=Math.Max(0,(int)Math.Floor(offset/stride)-1);
            int max=Math.Min(length-1,(int)Math.Ceiling((offset+view)/stride));
            foreach(int index in realized.Keys.Where(i=>i<min||i>max).ToArray()){
                if(realized[index].IsKeyboardFocusWithin)continue;
                if(release!=null)release(index);
                Children.Remove(realized[index]);realized.Remove(index);
            }
            for(int i=min;i<=max;i++)Realize(i);
        }
        public void Reveal(int index){
            if(detached||index<0||index>=length||!IsDescendantOf(content))return;
            double begin=Origin+index*stride,end=begin+stride;
            if(begin<owner.VerticalOffset)owner.ScrollToVerticalOffset(begin);
            else if(end>owner.VerticalOffset+owner.ViewportHeight)owner.ScrollToVerticalOffset(Math.Max(0,end-owner.ViewportHeight));
            Realize(index);
        }
        public void Dispose(){
            if(detached)return;
            detached=true;owner.ScrollChanged-=Scrolled;SizeChanged-=Resized;
            Children.Clear();realized.Clear();
        }
    }
    sealed partial class Library {
        sealed class RowTarget {public ViewportRows Panel;public int Index;}
        readonly List<RowTarget> targets=new List<RowTarget>();
        readonly List<ViewportRows> lists=new List<ViewportRows>();
        readonly DispatcherTimer debounce=new DispatcherTimer(DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(125)};
        readonly Dictionary<Entry,string> appIndex=new Dictionary<Entry,string>();
        readonly Dictionary<Package,string> packageIndex=new Dictionary<Package,string>();
        bool resultsOpen;
        TextBlock searchCount;
        internal int QueryRuns;
        internal int RealizedRows{get{return lists.Sum(x=>x.Count);}}
        internal void ClearIndex(){appIndex.Clear();packageIndex.Clear();}
        string IndexFor(Entry e){
            string key;if(!appIndex.TryGetValue(e,out key)){key=e.Index(P);appIndex[e]=key;}return key;
        }
        string IndexFor(Package p){
            string key;if(!packageIndex.TryGetValue(p,out key)){
                key=TextKey.Clean(p.Name+" "+p.Version+" "+p.Publisher+" "+TextKey.Initials(p.Name));
                packageIndex[p]=key;
            }
            return key;
        }
        void ReleaseRows(){
            foreach(var list in lists)list.Dispose();
            lists.Clear();targets.Clear();current.Clear();currentButtons.Clear();highlighted=-1;columns=4;
        }
        void QueueSearch(){
            debounce.Stop();
            if(!Finding){RunSearch();return;}
            scroller.IsHitTestVisible=false;debounce.Start();
        }
        void FlushSearch(){if(debounce.IsEnabled)RunSearch();}
        void RunSearch(){
            debounce.Stop();scroller.IsHitTestVisible=true;QueryRuns++;
            if(page=="安装清单"&&searchCount!=null&&content.Children.Count>=2){
                ReleaseRows();scroller.ScrollToTop();
                while(content.Children.Count>2)content.Children.RemoveAt(content.Children.Count-1);
                PackageRows();
                if(!hub.Demo&&Motion.Enabled&&content.Children.Count>2)
                    Motion.Entrance((FrameworkElement)content.Children[2],4,0,133);
                return;
            }
            if(!Finding||!resultsOpen){
                Rebuild(false);return;
            }
            ReleaseRows();scroller.ScrollToTop();
            while(content.Children.Count>1)content.Children.RemoveAt(content.Children.Count-1);
            SearchItems();
        }
        void SearchItems(){
            if(searchCount==null){
                searchCount=UI.T("",13,UI.Soft);
                var top=UI.Col(UI.T("搜索结果",24.5,UI.White,true),UI.Margin(searchCount,0,6));
                content.Children.Add(UI.Margin(top,1,4,0,20));
            }
            resultsOpen=true;
            string q=TextKey.Clean(query.Text);
            var list=hub.Visible.Where(e=>IndexFor(e).Contains(q))
                .OrderBy(e=>TextKey.Clean(e.Title(P))==q?0:TextKey.Clean(e.Title(P)).StartsWith(q)?1:TextKey.Initials(e.Title(P)).StartsWith(q)?2:e.Pinned(P)?3:4)
                .ThenByDescending(e=>e.Last(P)).ToList();
            searchCount.Text="找到 "+list.Count+" 项    ·    按 Enter 打开首项，方向键切换";
            if(list.Count==0)Empty("没有匹配的应用","试试应用名称、英文名或拼音首字母。",UI.Search,UI.LabelBtn(UI.Plus,"添加应用",hub.ChooseFile));
            else Cards(list,4,false);
            if(!hub.Demo&&Motion.Enabled&&content.Children.Count>1)
                Motion.Entrance((FrameworkElement)content.Children[content.Children.Count-1],4,0,133);
        }
        void SelectResult(int index){
            if(index<0||index>=targets.Count)return;
            int previous=Math.Max(0,highlighted);
            if(previous<currentButtons.Count&&currentButtons[previous]!=null)currentButtons[previous].BorderBrush=UI.B("#2A3B57");
            highlighted=index;
            var target=targets[index];
            target.Panel.Reveal(target.Index);
            if(currentButtons[index]!=null)currentButtons[index].BorderBrush=UI.B("#99CAFF");
        }
        void Cards(IEnumerable<Entry> sequence,int cols,bool game){
            int first=current.Count;var data=sequence.ToArray();
            if(data.Length==0)return;
            columns=cols;
            var panel=new ViewportRows(scroller,content,(data.Length+cols-1)/cols,game?90:77,delegate(int row){
                var box=new UniformGrid{Columns=cols,Rows=1};
                for(int i=row*cols;i<Math.Min(data.Length,(row+1)*cols);i++){
                    int index=first+i;
                    var button=MakeCard(data[i],index,game);
                    if(highlighted==index||(Finding&&highlighted<0&&index==0))button.BorderBrush=UI.B("#759BE6");
                    currentButtons[index]=button;box.Children.Add(UI.Margin(button,5,5,5,5));
                }
                return box;
            },delegate(int row){
                for(int i=row*cols;i<Math.Min(data.Length,(row+1)*cols);i++)currentButtons[first+i]=null;
            });
            for(int i=0;i<data.Length;i++){
                current.Add(data[i]);currentButtons.Add(null);targets.Add(new RowTarget{Panel=panel,Index=i/cols});
            }
            panel.Margin=new Thickness(-5,0,-5,0);
            lists.Add(panel);content.Children.Add(panel);
        }
    }
}
