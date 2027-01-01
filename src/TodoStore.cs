using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Xingyu {
    // Dates are local calendar days. They must not move when the time zone changes.
    sealed class TodoItem {
        internal readonly string Id,Text;
        internal readonly DateTime? Due;
        internal readonly bool Done;
        internal TodoItem(string id,string text,DateTime? due,bool done){
            Id=id;Text=text;Due=due.HasValue?due.Value.Date:(DateTime?)null;Done=done;
        }
        internal static string Day(DateTime? date){
            return date.HasValue?date.Value.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture):"";
        }
        internal static bool ParseDay(string text,out DateTime? result){
            result=null;
            if(text=="")return true;
            DateTime day;
            if(!DateTime.TryParseExact(text,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out day)
                ||!CalendarCursor.Supported(day))return false;
            result=day;return true;
        }
    }

    sealed class TodoStore {
        internal const int MaxLength=120,MaxItems=500;
        const int FileLimit=768*1024;
        static readonly Encoding StrictUtf8=new UTF8Encoding(false,true);
        readonly string path;
        string loaded;
        List<TodoItem> items;
        internal string Problem {get;private set;}
        internal bool CanRecover {get;private set;}
        internal bool Loaded {get{return items!=null;}}
        internal IList<TodoItem> Items {
            get{if(!Loaded)Reload();return items.AsReadOnly();}
        }
        internal TodoStore(string file){path=file;Problem="";}
        internal static bool ValidText(string value){
            if(String.IsNullOrWhiteSpace(value)||value.Length>MaxLength||value.Any(Char.IsControl)||
                value.IndexOf('\u2028')>=0||value.IndexOf('\u2029')>=0)return false;
            try{StrictUtf8.GetByteCount(value);return true;}catch(EncoderFallbackException){return false;}
        }
        static string Read(string file){
            try{
                using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
                    if(stream.Length>FileLimit)throw new InvalidDataException();
                    using(var reader=new StreamReader(stream,StrictUtf8,false))return reader.ReadToEnd();
                }
            }catch(FileNotFoundException){return null;}
            catch(DirectoryNotFoundException){return null;}
        }
        static string Encode(IEnumerable<TodoItem> rows){
            return Json.Write(new{Version=1,Items=rows.Select(t=>new{t.Id,t.Text,Due=TodoItem.Day(t.Due),t.Done}).ToArray()});
        }
        static List<TodoItem> Decode(string raw){
            var data=Json.Read<Dictionary<string,object>>(raw);
            if(data==null||!data.ContainsKey("Version")||!(data["Version"] is int))throw new InvalidDataException();
            if(!Object.Equals(data["Version"],1))throw new NotSupportedException();
            if(data.Count!=2||!data.ContainsKey("Items"))throw new InvalidDataException();
            var rows=data["Items"] as IList;
            if(rows==null||rows.Count>MaxItems)throw new InvalidDataException();
            var output=new List<TodoItem>();var seen=new HashSet<Guid>();
            foreach(var value in rows){
                var row=value as Dictionary<string,object>;
                if(row==null||row.Count!=4)throw new InvalidDataException();
                string id=row["Id"] as string,title=row["Text"] as string;
                DateTime? due;Guid key;
                if(!Guid.TryParseExact(id,"N",out key)||!seen.Add(key)||!ValidText(title)||!(row["Done"] is bool)||
                    !TodoItem.ParseDay(row["Due"] as string,out due))throw new InvalidDataException();
                output.Add(new TodoItem(id,title,due,(bool)row["Done"]));
            }
            return output;
        }
        internal void Reload(){
            if(items==null)items=new List<TodoItem>();
            if(path==null)return;
            CanRecover=false;Problem="";
            try{
                loaded=Read(path);
                if(loaded==null&&File.Exists(path+".bak"))throw new InvalidDataException();
                items=loaded==null?new List<TodoItem>():Decode(loaded);
            }catch(NotSupportedException){
                Problem="待办文件版本不兼容，已保护原文件";
            }catch(IOException){
                Problem="暂时无法读取待办，请稍后重试";
            }catch(UnauthorizedAccessException){
                Problem="无法访问待办，请检查文件权限";
            }catch{
                Problem="待办文件异常，已保护原文件";
                try{Decode(Read(path+".bak"));CanRecover=true;}catch{}
            }
        }
        // Compare before publishing. Never update the displayed list until the atomic write succeeds.
        string Publish(List<TodoItem> next,bool recovery=false){
            if(path!=null)try{
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using(var gate=new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,
                    FileShare.None,1,FileOptions.DeleteOnClose)){
                    if(Read(path)!=loaded){
                        CanRecover=false;
                        return Problem="待办已在其他位置更改，请重新加载";
                    }
                    string content=Encode(next);
                    if(recovery&&loaded!=null)File.Copy(path,path+".recovery-"+DateTime.UtcNow.Ticks,false);
                    Files.Write(path,content,!recovery);
                    loaded=content;
                }
            }catch{return "待办保存失败，请检查文件权限或磁盘空间";}
            items=next;CanRecover=false;Problem="";
            return "";
        }
        internal string Recover(){
            if(!CanRecover)return "没有可用备份";
            try{return Publish(Decode(Read(path+".bak")),true);}
            catch{return "无法读取备份，已保留原文件";}
        }
        internal string Save(TodoItem original,string title,DateTime? due,bool done){
            title=(title??"").Trim();
            if(!ValidText(title))return "请输入 1 至 120 个字符的单行内容";
            if(due.HasValue&&!CalendarCursor.Supported(due.Value))return "日期需在 1900 至 2199 年之间";
            if(!Loaded)Reload();
            if(Problem!="")return Problem;
            var next=new List<TodoItem>(items);
            if(original==null){
                if(items.Count>=MaxItems)return "已有 500 条待办，请先清理已完成的事项";
                next.Insert(0,new TodoItem(Guid.NewGuid().ToString("N"),title,due,done));
            }else{
                int index=items.IndexOf(original);
                if(index<0)return "这条待办已更改，请重新打开";
                next[index]=new TodoItem(original.Id,title,due,done);
            }
            return Publish(next);
        }
        internal string Remove(TodoItem original){
            if(Problem!="")return Problem;
            var next=new List<TodoItem>(Items);
            if(!next.Remove(original))return "这条待办已更改，请重新打开";
            return Publish(next);
        }
    }
}
