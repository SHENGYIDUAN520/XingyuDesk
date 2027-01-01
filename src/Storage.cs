using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Xingyu {
    static partial class Files {
        public static string Warning="";
        static string loadedAt="",lastRead="";
        static bool recovered,disabled;
        static Dictionary<string,object> extra;
        static readonly object logGate=new object();
        static string lastError="";
        static DateTime lastLogged;
        static int Limit(int v,int low,int high){return Math.Max(low,Math.Min(v,high));}
        static List<string> CleanList(List<string> items){
            return (items??new List<string>()).Where(s=>!String.IsNullOrWhiteSpace(s)).Distinct().ToList();
        }
        public static Prefs Validate(Prefs p){
            if(p==null)throw new InvalidDataException("配置为空");
            p.Pins=CleanList(p.Pins);p.Stars=CleanList(p.Stars);p.Hidden=CleanList(p.Hidden);
            DockLayout.Validate(p);
            p.Widgets=WidgetSettings.Validate(p.Widgets);
            p.ExtraGames=CleanList(p.ExtraGames);p.ExtraTools=CleanList(p.ExtraTools);
            p.Manual=CleanList(p.Manual);p.Categories=CleanList(p.Categories);
            p.Groups=p.Groups??new Dictionary<string,string>();p.Names=p.Names??new Dictionary<string,string>();
            foreach(var map in new[]{p.Groups,p.Names})
                foreach(string k in map.Where(x=>String.IsNullOrWhiteSpace(x.Value)).Select(x=>x.Key).ToArray())map.Remove(k);
            p.Recent=p.Recent??new Dictionary<string,long>();p.Added=p.Added??new Dictionary<string,long>();
            foreach(var map in new[]{p.Recent,p.Added})
                foreach(string k in map.Where(x=>x.Value<0||x.Value>DateTime.MaxValue.Ticks).Select(x=>x.Key).ToArray())map.Remove(k);
            p.Strengths=p.Strengths??new Dictionary<string,int>();
            p.Theme=p.Schema<2?3:Limit(p.Theme,0,UI.Themes.Length-1);
            BootTheme.Validate(p);
            p.MotionLevel=Limit(p.MotionLevel,0,2);p.Size=Limit(p.Size,0,2);p.Gap=Limit(p.Gap,3,160);
            // The old master-off grade must survive a theme change. Invalid legacy
            // values stay safely off until the user explicitly enables animation.
            if(p.Quality<=0||p.Quality>EffectField.HighRefresh){p.Quality=0;p.MotionLevel=2;}
            else p.Quality=EffectField.HighRefresh;
            p.GlassOpacity=Limit(p.GlassOpacity,64,98);p.Blur=Limit(p.Blur,0,48);
            UI.ValidateMaterials(p);
            p.AudioStyle=Limit(p.AudioStyle,0,2);p.AudioHeight=Limit(p.AudioHeight,18,80);
            p.GlobalMotionStyle=Motion.NormalizeProfile(p.GlobalMotionStyle);p.AppLaunchStyle=LaunchCue.Normalize(p.AppLaunchStyle);p.GlobalMotionSpeed=Limit(p.GlobalMotionSpeed,60,160);
            p.AppLaunchScale=Limit(p.AppLaunchScale,80,150);
            p.UpdateLatestVersion=ReleaseChecker.StableVersion(p.UpdateLatestVersion);
            p.UpdateNotifiedVersion=ReleaseChecker.StableVersion(p.UpdateNotifiedVersion);
            if(p.UpdateAttemptUtc<0||p.UpdateAttemptUtc>DateTime.UtcNow.Ticks)p.UpdateAttemptUtc=0;
            if(p.UpdateCheckedUtc<0||p.UpdateCheckedUtc>DateTime.UtcNow.Ticks)p.UpdateCheckedUtc=0;
            p.AudioWidth=Limit(p.AudioWidth,35,100);p.AudioSensitivity=Limit(p.AudioSensitivity,50,200);
            p.DockPlayStyle=Limit(p.DockPlayStyle,0,4);p.DockPlayStrength=Limit(p.DockPlayStrength,0,100);
            if(p.IslandSide<0||p.IslandSide>2)p.IslandSide=0;
            if(p.IslandExpandMode<0||p.IslandExpandMode>2)p.IslandExpandMode=0;
            p.IslandScale=IslandSize.Normalize(p.IslandScale);
            p.Accent=UI.Hex(p.Accent,"#2562D6");p.ParticleColor=UI.Hex(p.ParticleColor,"#98DFFF");
            p.PerformanceMode=PerformancePolicy.Normalize(p.PerformanceMode);p.Density=Limit(p.Density,1,100);p.Speed=Limit(p.Speed,1,100);p.FxOpacity=Limit(p.FxOpacity,0,100);
            p.FxMask&=(int)(Atmosphere.World|Fx.Dock|Fx.Shine|Fx.Sky);
            if(String.IsNullOrWhiteSpace(p.Sort))p.Sort="分类";
            return p;
        }
        static Prefs ReadPrefs(string raw){
            var fields=Json.Read<Dictionary<string,object>>(raw);
            if(fields==null||!fields.ContainsKey("Schema")&&!fields.ContainsKey("Pins"))throw new InvalidDataException("无法识别配置格式");
            var pref=Validate(Json.Read<Prefs>(raw));
            foreach(var f in typeof(Prefs).GetFields())fields.Remove(f.Name);
            extra=fields;
            return pref;
        }
        public static Prefs Settings(){
            Warning="";loadedAt=Config;lastRead="";extra=null;recovered=disabled=false;
            foreach(string f in new[]{Config,Config+".bak"})try{
                if(!File.Exists(f))continue;
                string raw=Read(f,12*1024*1024);
                if(f==Config)lastRead=raw;
                var p=ReadPrefs(raw);
                if(p.Schema>3){disabled=true;Warning="设置来自更新版本，已保护原配置，本次修改不会写入";}
                if(f!=Config){recovered=true;Warning="已载入上次可用的设置备份，原文件会单独保留";}
                return p;
            }catch(Exception ex){
                recovered=true;Warning="配置未能读取，已使用默认设置并保留原文件";Log("读取偏好",ex);
            }
            return new Prefs{Theme=3};
        }
        public static bool Save(Prefs p){
            try{
                bool same=Config==loadedAt;
                if(same&&disabled)return false;
                bool exists=File.Exists(Config);
                if(same&&exists&&Read(Config,12*1024*1024)!=lastRead){
                    Warning="配置已在其他位置更改，为保护修改请重新启动星屿桌面";
                    return false;
                }
                string value=Json.Write(p);
                if(same&&extra!=null&&extra.Count!=0){
                    var bag=Json.Read<Dictionary<string,object>>(value);
                    foreach(var kv in extra)if(!bag.ContainsKey(kv.Key))bag.Add(kv.Key,kv.Value);
                    value=Json.Write(bag);
                }
                if(same&&!recovered&&exists&&lastRead==value)return true;
                if(same&&recovered&&exists){
                    string held=Path.Combine(Data,"preferences.recovery-"+DateTime.UtcNow.ToString("yyyyMMddHHmmssfff")+".json");
                    File.Copy(Config,held,false);
                }
                if(same&&!recovered&&exists&&!File.Exists(Config+".pre-1.2.0")){
                    var before=Json.Read<Prefs>(lastRead);
                    if(before!=null&&before.Schema<3)File.Copy(Config,Config+".pre-1.2.0",false);
                }
                Write(Config,value,!recovered);lastRead=value;loadedAt=Config;recovered=false;return true;
            }catch(Exception ex){Log("保存偏好",ex);return false;}
        }
        static bool ValidSnapshot(Snapshot s){
            if(s==null||s.Entries==null||s.Installed==null||s.Watches==null||s.Issues==null||s.GameRoots==null||s.SoftwareRoots==null)return false;
            if(s.Entries.Any(e=>e==null||String.IsNullOrWhiteSpace(e.Id)||String.IsNullOrWhiteSpace(e.Name)||
                e.Category==null||e.Exe==null||e.Icon==null||e.Link==null||e.Folder==null||e.Platform==null))return false;
            if(s.Installed.Any(a=>a==null||a.Name==null||a.Key==null||a.Folder==null||a.Icon==null||a.Kind==null))return false;
            if(s.Entries.Select(e=>e.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=s.Entries.Count)return false;
            return true;
        }
        public static Snapshot Cached(){
            foreach(var f in new[]{Cache,Cache+".bak"})try{
                if(!File.Exists(f))continue;
                var s=Json.Read<Snapshot>(Read(f,12*1024*1024));
                if(!ValidSnapshot(s))throw new InvalidDataException("应用索引未通过检查");
                s.Watches=s.Watches.Where(x=>x!=null&&x.Length>4&&LocalPath(x.Substring(1))).ToList();
                return s;
            }catch(Exception ex){Log("读取索引",ex);if(Warning=="")Warning="应用缓存异常，将从本机重新同步";}
            return new Snapshot();
        }
        public static void Log(string where,Exception ex){
            try{
                lock(logGate){
                    string headline=where+"  "+ex.GetType().Name+"  "+ex.Message;
                    if(lastError==headline&&(DateTime.UtcNow-lastLogged).TotalSeconds<60)return;
                    lastError=headline;lastLogged=DateTime.UtcNow;
                    Directory.CreateDirectory(Data);
                    string path=Path.Combine(Data,"errors.log");
                    if(File.Exists(path)&&new FileInfo(path).Length>256*1024){
                        File.Copy(path,path+".prev",true);File.WriteAllText(path,"");
                    }
                    File.AppendAllText(path,DateTime.Now.ToString("s")+" "+headline+Environment.NewLine+ex.StackTrace+Environment.NewLine);
                }
            }catch{}
        }
    }
}
