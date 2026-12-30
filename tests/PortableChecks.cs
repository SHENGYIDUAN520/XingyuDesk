using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace Xingyu {
    partial class Preview {
        static bool RejectPreset(string text){
            try{PortableSettings.Decode(text);return false;}catch{return true;}
        }
        static void PortableProfileChecks(){
            string previous=Files.Data;
            var appearance=Files.Validate(new Prefs{Theme=9,ThemeDesignRevision=11,Accent="#1478C2",Blur=41,
                GlobalMotionStyle=7,GlobalMotionSpeed=143,AppLaunchScale=132,EffectsEnabled=true,
                FxMask=(int)(Fx.Snow|Fx.Dock),Density=100,Speed=61,FxOpacity=88,AudioBars=true,AudioStyle=2,
                AudioHeight=72,AudioWidth=92,IslandEnabled=true,IslandCpu=false,IslandSide=1,IslandScale=120,
                DockLabels=false,Gap=35,RandomThemeOnLogin=true,Display=2,CleanDesktop=true,HotKey=false,AutoSync=false});
            appearance.Strengths["Snow"]=95;appearance.ThemeMaterials["0"].Accent="#12ABCD";
            appearance.Pins.Add("exe:private-location");appearance.Manual.Add(@"C:\private\tool.exe");
            appearance.Recent["private-history"]=123;appearance.ThemeLoginKey="private-login-key";
            appearance.ExtraGames.Add(@"C:\secret\games");appearance.Groups["private-entry"]="private-category";
            string raw=PortableSettings.Encode(appearance);
            Check(!raw.Contains("private")&&!raw.Contains("secret")&&!raw.Contains("ThemeLoginKey")&&!raw.Contains("CleanDesktop")&&!raw.Contains("Display"),"portable file excludes machine paths, history, and integration state");
            var imported=PortableSettings.Decode(raw);
            Check(imported.Theme==9&&imported.ThemeMaterials["0"].Accent=="#12ABCD"&&imported.Blur==41,"ten-theme settings round-trip");
            Check(imported.Density==100&&imported.FxOpacity==88&&imported.Strength(Fx.Snow)==95&&imported.EffectsEnabled,"scene settings round-trip");
            Check(imported.GlobalMotionSpeed==143&&imported.AppLaunchScale==132&&imported.AudioHeight==72&&imported.AudioStyle==2,"motion and spectrum settings round-trip");
            Check(imported.IslandEnabled&&!imported.IslandCpu&&imported.IslandSide==1&&imported.IslandScale==120&&!imported.DockLabels,"island and dock settings round-trip");
            Check(PortableSettings.Encode(imported)==raw,"portable record deterministic round-trip");
            Check(RejectPreset("")&&RejectPreset("{\"Schema\":3,\"Pins\":[]}")&&RejectPreset(raw.Substring(0,raw.Length-2)),"reject malformed and native configuration files");
            var envelope=Json.Read<Dictionary<string,object>>(raw);
            envelope["Version"]=2;Check(RejectPreset(Json.Write(envelope)),"reject unsupported format version");
            envelope["Version"]=1;var record=(Dictionary<string,object>)envelope["Settings"];
            record["Manual"]=new[]{"C:\\evil.exe"};Check(RejectPreset(Json.Write(envelope)),"reject injected machine-local fields");
            record.Remove("Manual");record["Theme"]=null;Check(RejectPreset(Json.Write(envelope)),"reject null required field");
            record["Theme"]=9;record["Density"]="100";Check(RejectPreset(Json.Write(envelope)),"reject type coercion");
            record["Density"]=100;record["ThemeDesignRevision"]=999;Check(RejectPreset(Json.Write(envelope)),"reject newer themes");
            record["ThemeDesignRevision"]=11;record["Accent"]="file:///not-a-color";Check(RejectPreset(Json.Write(envelope)),"reject non-color values");
            record["Accent"]="#1478C2";record["Density"]=999;Check(PortableSettings.Decode(Json.Write(envelope)).Density==100,"bound imported intensity");
            Check(RejectPreset(new string('x',300*1024)),"reject oversized portable file");
            try{
                Files.Data=Path.Combine(target,"portable-"+Guid.NewGuid().ToString("N"));
                var local=Files.Validate(Files.Settings());
                local.Theme=3;local.Display=5;local.CleanDesktop=true;local.StartedClean=true;local.Dock=true;local.HotKey=true;
                local.PinsSet=true;local.Pins.Add("local-pin");local.Manual.Add(@"D:\example\local.exe");local.AutoSync=true;local.Recent["local-history"]=99;
                local.AutoUpdateCheck=false;local.UpdateAttemptUtc=22;local.Names["local-pin"]="local-name";
                Check(Files.Save(local),"save isolated original profile");
                string before=PortableSettings.Encode(local);
                string export=Path.Combine(target,"portable-export-"+Guid.NewGuid().ToString("N")+PortableSettings.Extension);
                PortableSettings.Export(export,local);
                Check(PortableSettings.Encode(PortableSettings.Load(export))==before,"actual portable file export and read");
                bool blocked=false;try{PortableSettings.Export(Path.Combine(Files.Data,"bad"+PortableSettings.Extension),local);}catch(IOException){blocked=true;}
                Check(blocked,"refuse export into application recovery directory");
                Prefs applied;
                Check(PortableSettings.Apply(local,imported,"new-local-session",out applied)&&applied.Theme==9,"persist imported profile through real storage");
                Check(applied.Display==5&&applied.CleanDesktop&&applied.StartedClean&&applied.Dock&&applied.HotKey&&applied.Pins.Single()=="local-pin"&&
                    applied.Manual.Single()==@"D:\example\local.exe"&&applied.AutoSync&&applied.Names["local-pin"]=="local-name"&&applied.Recent["local-history"]==99&&
                    !applied.AutoUpdateCheck&&applied.UpdateAttemptUtc==22,"import preserves local integrations, paths, pinned apps, names and recent activity");
                Check(applied.ThemeLoginKey=="new-local-session"&&applied.ThemeShuffle.Count==0,"random theme uses target login session");
                string checkpoint=PortableSettings.LatestBackup();
                Check(checkpoint!=null&&PortableSettings.Encode(PortableSettings.Load(checkpoint))==before,"automatic portable rollback file contains previous profile");
                var reread=Files.Settings();Check(reread.Theme==9&&reread.Pins.Single()=="local-pin","restart persists imported appearance and local catalog choices");
                Prefs undone;
                Check(PortableSettings.Apply(reread,PortableSettings.Load(checkpoint),"new-local-session",out undone)&&PortableSettings.Encode(undone)==before&&undone.Pins.Single()=="local-pin","restore previous appearance through same transaction");
                Check(PortableSettings.LatestBackup()!=checkpoint,"restore preserves earlier checkpoint");
                var last=PortableSettings.LatestBackup();
                File.AppendAllText(Files.Config," ");
                Check(!PortableSettings.Apply(undone,imported,"session",out applied)&&Object.ReferenceEquals(applied,undone)&&PortableSettings.LatestBackup()==last,"external preference change aborts import without losing prior checkpoint");
            }finally{Files.Data=previous;Files.Settings();}
        }
    }
}
