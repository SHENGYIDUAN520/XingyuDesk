using System;
using System.Collections.Generic;
using System.Linq;

namespace Xingyu {
    // Keep just the local layout in memory. Other preferences, the application
    // catalogue and the user's launch history must survive undo and redo.
    sealed class DockState {
        readonly bool seeded;
        readonly List<string> pins;
        readonly List<DockFolder> folders;
        public DockState(Prefs p){
            seeded=p.PinsSet;pins=new List<string>(p.Pins);
            folders=p.DockFolders.Select(f=>f.Copy()).ToList();
        }
        public bool Matches(Prefs p){
            if(seeded!=p.PinsSet||!pins.SequenceEqual(p.Pins)||folders.Count!=p.DockFolders.Count)return false;
            for(int i=0;i<folders.Count;i++){
                var a=folders[i];var b=p.DockFolders[i];
                if(a.Id!=b.Id||a.Name!=b.Name||!a.Members.SequenceEqual(b.Members))return false;
            }
            return true;
        }
        public void CopyTo(Prefs p){
            p.PinsSet=seeded;p.Pins=new List<string>(pins);
            p.DockFolders=folders.Select(f=>f.Copy()).ToList();
        }
    }

    sealed class DockHistory {
        const int MaxEdits=20;
        readonly List<DockState> states=new List<DockState>();
        int current=-1;
        public void Record(DockState before,Prefs after){
            if(before.Matches(after))return;
            if(current>=0)states.RemoveRange(current+1,states.Count-current-1);
            if(current<0){states.Add(before);current=0;}
            states.Add(new DockState(after));current++;
            if(current>MaxEdits){states.RemoveAt(0);current--;}
        }
        public void Check(Prefs p){
            if(current<0||states[current].Matches(p))return;
            states.Clear();current=-1;
        }
        public bool Can(Prefs p,bool redo){
            Check(p);
            return current>=0&&(redo?current+1<states.Count:current>0);
        }
        public bool Restore(Prefs p,IEnumerable<Entry> entries,bool redo,Func<Prefs,bool> save,out string error){
            error="";
            if(!Can(p,redo))return false;
            int next=current+(redo?1:-1);
            var candidate=p.Clone();
            states[next].CopyTo(candidate);
            // Previously offline pins may have returned since the last edit.
            if(new DockLayout(candidate,entries).Root().Count>Math.Max(DockLayout.Limit,new DockLayout(p,entries).Root().Count)){
                error="恢复后会超过 12 个位置，请先整理启动栏";return false;
            }
            if(save!=null&&!save(candidate)){error="未能保存，原布局仍然可用";return false;}
            states[next].CopyTo(p);current=next;
            return true;
        }
    }
}
