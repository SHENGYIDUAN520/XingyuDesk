using System;
using System.Collections.Generic;
using System.Linq;

namespace Xingyu {
    // Pins remains the ordered list of application IDs. Folders are an overlay,
    // never directory paths, synthetic application IDs, or library categories.
    public sealed class DockFolder {
        public string Id="",Name="";
        public List<string> Members=new List<string>();
    }
    sealed class DockSlot {
        public readonly DockFolder Folder;
        public readonly Entry[] Items;
        public DockSlot(DockFolder folder,params Entry[] items){Folder=folder;Items=items;}
        public bool Grouped{get{return Folder!=null;}}
        public string Key{get{return Grouped?"g:"+Folder.Id:"a:"+Items[0].Id;}}
        public string Title(Prefs p){return Grouped?Folder.Name:Items[0].Title(p);}
        public string Description(Prefs p){return Title(p)+(Grouped?"  ·  "+Items.Length+" 个应用":"");}
    }

    // Each operation works on separate lists. Validate and persist once, then
    // install just the changed fields. A failed save leaves the live dock intact.
    sealed class DockLayout {
        public const int Limit=12;
        public readonly List<string> Pins;
        public readonly List<DockFolder> Folders;
        readonly Dictionary<string,Entry> visible;
        readonly int slots;
        public string Error="";
        public static void Validate(Prefs p){
            var folders=new List<DockFolder>();
            var allowed=new HashSet<string>(p.Pins);
            var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var names=new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
            foreach(var group in p.DockFolders??new List<DockFolder>()){
                if(group==null||group.Members==null||String.IsNullOrWhiteSpace(group.Name))continue;
                Guid id;
                string name=Clean(group.Name);
                if(!Guid.TryParseExact(group.Id,"N",out id)||id==Guid.Empty||name==""||
                    ids.Contains(group.Id)||names.Contains(name))continue;
                // Each pin can belong to one folder. Unknown members never
                // cause applications to be pinned just by reading settings.
                var members=group.Members.Where(x=>allowed.Contains(x)).Distinct().Take(Limit).ToList();
                if(members.Count==0)continue;
                allowed.ExceptWith(members);ids.Add(group.Id);names.Add(name);
                folders.Add(new DockFolder{Id=group.Id,Name=name,Members=members});
            }
            p.DockFolders=folders;
        }
        public DockLayout(Prefs p,IEnumerable<Entry> entries){
            Pins=new List<string>(p.Pins);
            Folders=p.DockFolders.Select(f=>new DockFolder{Id=f.Id,Name=f.Name,Members=new List<string>(f.Members)}).ToList();
            if(Folders.Count!=0)Pins=Flatten();
            var wanted=new HashSet<string>(Pins);
            visible=new Dictionary<string,Entry>();
            foreach(var app in entries)if(wanted.Contains(app.Id)&&app.Visible(p))visible[app.Id]=app;
            slots=Root().Count;
        }
        static string Clean(string name){
            return new string((name??"").Where(c=>!Char.IsControl(c)).ToArray()).Trim();
        }
        bool Reject(string explanation){Error=explanation;return false;}
        public DockFolder ById(string id){return Folders.FirstOrDefault(f=>f.Id==id);}
        public DockFolder Owner(string app){return Folders.FirstOrDefault(f=>f.Members.Contains(app));}
        public List<DockSlot> Root(){
            var result=new List<DockSlot>();
            var placed=new HashSet<string>();
            foreach(string id in Pins){
                var f=Owner(id);
                if(f!=null){
                    if(!placed.Add(f.Id))continue;
                    var apps=f.Members.Where(visible.ContainsKey).Select(x=>visible[x]).ToArray();
                    if(apps.Length>0)result.Add(new DockSlot(f,apps));
                }else if(visible.ContainsKey(id))result.Add(new DockSlot(null,visible[id]));
            }
            return result;
        }
        // An empty parent means the dock. Children never contain more folders.
        public List<DockSlot> Level(string parent){
            if(String.IsNullOrEmpty(parent))return Root();
            var f=ById(parent);
            return f==null?new List<DockSlot>():f.Members.Where(visible.ContainsKey).Select(x=>new DockSlot(null,visible[x])).ToList();
        }
        bool AcceptName(string name,string exclude){
            if(String.IsNullOrWhiteSpace(name)||name.Length>24)return Reject("文件夹名称请使用 1 到 24 个字符");
            if(Folders.Any(x=>x.Id!=exclude&&String.Equals(x.Name,name,StringComparison.CurrentCultureIgnoreCase)))
                return Reject("已有同名文件夹，请换一个名称");
            return true;
        }
        public bool Create(string name,Entry app){
            name=Clean(name);
            if(app==null||!AcceptName(name,null))return false;
            if(Owner(app.Id)!=null)return Reject("请先将应用移出原文件夹");
            if(!Pins.Contains(app.Id))Pins.Add(app.Id);
            visible[app.Id]=app;
            Folders.Add(new DockFolder{Id=Guid.NewGuid().ToString("N"),Name=name,Members=new List<string>{app.Id}});
            return true;
        }
        public bool Rename(string id,string name){
            var f=ById(id);name=Clean(name);
            if(f==null||f.Name==name||!AcceptName(name,id))return false;
            f.Name=name;return true;
        }
        void Detach(DockFolder f,string app){
            if(f==null)return;
            f.Members.Remove(app);
            if(f.Members.Count==0)Folders.Remove(f);
        }
        public bool Toggle(Entry app){
            if(Pins.Remove(app.Id))Detach(Owner(app.Id),app.Id);
            else{Pins.Add(app.Id);visible[app.Id]=app;}
            return true;
        }
        public bool MoveInto(Entry app,string target){
            var from=Owner(app.Id);
            var to=target==null?null:ById(target);
            if(target!=null&&to==null||from==to)return false;
            if(to!=null&&to.Members.Count>=Limit)return Reject("文件夹最多放 12 个应用");
            visible[app.Id]=app;
            Detach(from,app.Id);
            if(to==null){
                // Put the detached item next to its old folder, even if the
                // item previously supplied the folder's anchor position.
                if(from.Members.Count==0)return true;
                Pins.Remove(app.Id);
                int at=Pins.FindIndex(from.Members.Contains);
                Pins.Insert(at+1,app.Id);
            }else{
                // Moving a pin into a folder must not move the target folder.
                Pins.Remove(app.Id);
                int at=Pins.FindIndex(to.Members.Contains);
                Pins.Insert(at+1,app.Id);
                to.Members.Add(app.Id);
            }
            return true;
        }
        public bool Dissolve(string id){
            var group=ById(id);
            if(group==null)return false;
            int index=Pins.FindIndex(group.Members.Contains);
            Pins.RemoveAll(group.Members.Contains);Pins.InsertRange(index,group.Members);
            Folders.Remove(group);return true;
        }
        static List<string> Block(DockSlot slot){
            return slot.Grouped?slot.Folder.Members:new List<string>{slot.Items[0].Id};
        }
        public bool Reorder(string parent,string dragged,string target,bool after){
            var level=Level(parent);
            var source=level.FirstOrDefault(s=>s.Key==dragged);
            var destination=level.FirstOrDefault(s=>s.Key==target);
            if(source==null||destination==null||source==destination)return false;
            var order=String.IsNullOrEmpty(parent)?Pins:ById(parent).Members;
            var moved=Block(source);var anchor=Block(destination);
            int original=level.IndexOf(source);
            int expected=level.IndexOf(destination)+(after?1:0);
            if(expected>original)expected--;
            if(original==expected)return false;
            order.RemoveAll(moved.Contains);
            int index=after?order.FindLastIndex(anchor.Contains)+1:order.FindIndex(anchor.Contains);
            order.InsertRange(index,moved);
            return true;
        }
        public bool Move(string parent,string key,int delta){
            var level=Level(parent);
            int i=level.FindIndex(x=>x.Key==key);
            if(i<0||delta==0)return false;
            int j=Math.Max(0,Math.Min(level.Count-1,i+delta));
            return i!=j&&Reorder(parent,key,level[j].Key,j>i);
        }
        List<string> Flatten(){
            var result=new List<string>(Pins.Count);
            var placed=new HashSet<string>();
            foreach(var id in Pins){
                var f=Owner(id);
                if(f==null)result.Add(id);
                else if(placed.Add(f.Id))result.AddRange(f.Members);
            }
            return result;
        }
        public bool Apply(Prefs p,Func<Prefs,bool> save){
            if(Error!="")return false;
            if(Root().Count>Math.Max(Limit,slots))return Reject("启动栏最多放 12 项，请先腾出位置或加入文件夹");
            var flat=Flatten();
            if(flat.Count!=Pins.Count||!new HashSet<string>(flat).SetEquals(Pins))
                return Reject("固定入口已变化，请刷新后重试");
            var candidate=p.Clone();
            candidate.Pins=flat;candidate.DockFolders=Folders;candidate.PinsSet=true;
            if(save!=null&&!save(candidate))return Reject("未能保存，已保留原来的启动栏布局");
            p.Pins=candidate.Pins;p.DockFolders=candidate.DockFolders;p.PinsSet=true;
            return true;
        }
    }
}
