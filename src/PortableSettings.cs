using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Xingyu {
    // A portable preset is deliberately not a preferences.json replacement.
    // Machine-local executable paths, app IDs, recent history, session keys and system
    // integration switches never enter the file, even if a user edits it by hand.
    static class PortableSettings {
        const string Format="XingyuDesk.Appearance";
        const int Version=1, MaxBytes=256*1024;
        public const string Extension=".xingyu.json";
        static readonly string[] Names={
            "Theme","ThemeMaterials","ThemeDesignRevision","Accent","GlassOpacity","Blur","RandomThemeOnLogin",
            "MotionLevel","Quality","GlobalMotionStyle","GlobalMotionSpeed","AppLaunchAnimation","AppLaunchStyle","AppLaunchScale",
            "EffectsEnabled","FxMask","Strengths","Density","Speed","FxOpacity","ParticleColor","PerformanceMode",
            "DockLabels","Size","Gap","DockPlayStyle","DockPlayStrength","AudioBars","AudioCycle","AudioStyle","AudioHeight","AudioWidth","AudioSensitivity",
            "IslandEnabled","IslandMedia","IslandCpu","IslandRam","IslandGpu","IslandTemperature","IslandNetwork","IslandBattery",
            "IslandSide","IslandExpandMode","IslandScale","HideOnLaunch"
        };
        static readonly FieldInfo[] Fields=Names.Select(n=>typeof(Prefs).GetField(n)).ToArray();
        static Dictionary<string,object> Record(Prefs p){
            return Fields.ToDictionary(f=>f.Name,f=>f.GetValue(p),StringComparer.Ordinal);
        }
        public static string Encode(Prefs source){
            var p=Files.Validate(source.Clone());
            var allowed=new HashSet<string>(Enum.GetNames(typeof(Fx)),StringComparer.Ordinal);
            foreach(string key in p.Strengths.Keys.ToArray())if(!allowed.Contains(key))p.Strengths.Remove(key);else p.Strengths[key]=Math.Max(0,Math.Min(100,p.Strengths[key]));
            return Json.Write(new Dictionary<string,object>{{"Format",Format},{"Version",Version},{"Settings",Record(p)}});
        }
        static InvalidDataException Invalid(){return new InvalidDataException("无法识别此星屿外观配置，原设置未更改。");}
        static Dictionary<string,object> Map(object value){
            var d=value as Dictionary<string,object>;if(d==null)throw Invalid();return d;
        }
        static object Need(Dictionary<string,object> map,string key){
            object v;if(!map.TryGetValue(key,out v)||v==null)throw Invalid();return v;
        }
        static bool Color(object value){return value is string&&Regex.IsMatch((string)value,@"^#[0-9a-fA-F]{6}$");}
        static void CheckField(FieldInfo f,object value){
            if(f.FieldType==typeof(int)){if(!(value is int))throw Invalid();return;}
            if(f.FieldType==typeof(bool)){if(!(value is bool))throw Invalid();return;}
            if(f.FieldType==typeof(string)){if(!Color(value))throw Invalid();return;}
            var d=Map(value);
            if(f.Name=="ThemeMaterials"){
                foreach(var kv in d){
                    if(!UI.MaterialThemes.Any(n=>n.ToString(CultureInfo.InvariantCulture)==kv.Key))throw Invalid();
                    var m=Map(kv.Value);
                    if(m.Count!=4||!(Need(m,"Glass") is bool)||!(Need(m,"Opacity") is int)||!(Need(m,"Blur") is int)||!Color(Need(m,"Accent")))throw Invalid();
                }
            }else if(f.Name=="Strengths"){
                var fx=new HashSet<string>(Enum.GetNames(typeof(Fx)),StringComparer.Ordinal);
                foreach(var kv in d)if(!fx.Contains(kv.Key)||!(kv.Value is int))throw Invalid();
            }else throw Invalid();
        }
        public static Prefs Decode(string raw){
            if(String.IsNullOrWhiteSpace(raw)||System.Text.Encoding.UTF8.GetByteCount(raw)>MaxBytes)throw Invalid();
            var root=Json.Read<Dictionary<string,object>>(raw);
            if(root==null||root.Count!=3||!Object.Equals(Need(root,"Format"),Format))throw Invalid();
            if(!Object.Equals(Need(root,"Version"),Version))throw new InvalidDataException("此配置格式版本暂不支持，请使用兼容版本的星屿桌面。");
            var settings=Map(Need(root,"Settings"));
            if(settings.Count!=Names.Length)throw Invalid();
            foreach(var f in Fields)CheckField(f,Need(settings,f.Name));
            var p=Json.Read<Prefs>(Json.Write(settings));
            int supported=Files.Validate(new Prefs()).ThemeDesignRevision;
            if(p.ThemeDesignRevision>supported)throw new InvalidDataException("配置中的主题来自更新版本，请先更新星屿桌面。");
            // Refuse stale/incomplete theme palettes; the format starts at current revision.
            if(p.ThemeDesignRevision!=supported||p.ThemeMaterials.Count!=UI.MaterialThemes.Length)throw Invalid();
            var valid=Files.Validate(p);
            foreach(string key in valid.Strengths.Keys.ToArray())valid.Strengths[key]=Math.Max(0,Math.Min(100,valid.Strengths[key]));
            return valid;
        }
        public static Prefs Load(string path){
            if(!path.EndsWith(Extension,StringComparison.OrdinalIgnoreCase))throw Invalid();
            return Decode(Files.Read(path,MaxBytes));
        }
        public static void Export(string path,Prefs current){
            if(!path.EndsWith(Extension,StringComparison.OrdinalIgnoreCase))throw Invalid();
            // Users must not overwrite the app's own cache or rollback history.
            if(Files.Under(path,Files.Data))throw new IOException("请选择本机数据目录以外的位置保存配置。");
            string raw=Encode(current);Decode(raw);Files.Write(path,raw,false);
        }
        public static Prefs Merge(Prefs current,Prefs preset,string loginKey){
            var candidate=current.Clone();var verified=Files.Validate(preset.Clone());
            foreach(var f in Fields)f.SetValue(candidate,f.GetValue(verified));
            if(current.RandomThemeOnLogin!=candidate.RandomThemeOnLogin)
                BootTheme.SetEnabled(candidate,candidate.RandomThemeOnLogin,loginKey);
            return candidate;
        }
        static string History {get{return Path.Combine(Files.Data,"appearance-backups");}}
        public static string LatestBackup(){
            return Files.List(History,"before-*"+Extension).OrderByDescending(x=>Path.GetFileName(x),StringComparer.Ordinal).FirstOrDefault();
        }
        public static bool Apply(Prefs current,Prefs preset,string loginKey,out Prefs candidate){
            candidate=Merge(current,preset,loginKey);
            // Save the previous portable profile before touching the live preference file.
            // Use a unique file, so an aborted import never overwrites an earlier rollback.
            var before=Path.Combine(History,"before-"+DateTime.UtcNow.ToString("yyyyMMddHHmmssfffffff",CultureInfo.InvariantCulture)+"-"+Guid.NewGuid().ToString("N")+Extension);
            Files.Write(before,Encode(current),false);
            if(Files.Save(candidate))return true;
            try{File.Delete(before);}catch{}
            candidate=current;return false;
        }
    }
}
