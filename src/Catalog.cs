using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Xingyu {
    sealed partial class Catalog {
        readonly Snapshot data=new Snapshot{Producer=Files.Version};
        readonly Prefs prefs;
        readonly Dictionary<string,Entry> found=new Dictionary<string,Entry>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string,Package> steamInfo=new Dictionary<string,Package>();
        readonly HashSet<string> steamRoots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly List<string> managed=new List<string>();
        readonly HashSet<string> seenDirs=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> visitedLinks=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly List<string> drives=new List<string>();
        dynamic ws;
        static readonly string Common=Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        static readonly string PF=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        static readonly string PF86=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        static readonly string Win=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        static readonly string UserDir=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        static readonly string EpicPath=Path.Combine(Common,@"Epic\EpicGamesLauncher\Data\Manifests");
        readonly bool isolated;
        readonly Func<object> storeShell;
        readonly Func<string,bool> familyRemoved;
        internal bool FullScan {get;private set;}
        public Catalog(Prefs p,bool isolatedSources=false,Func<object> storeShell=null,Func<string,bool> familyRemoved=null){
            prefs=p;isolated=isolatedSources;this.storeShell=storeShell;
            this.familyRemoved=familyRemoved??FamilyRemoved;
        }
        static bool Is(string s,string rx){return Groups.Match(s,rx);}
        static string FileName(string f){return Path.GetFileNameWithoutExtension(f);}
        static bool Same(string a,string b){return string.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
        static void Unique(List<string> list,string s){if(!String.IsNullOrEmpty(s)&&!list.Any(x=>Same(x,s)))list.Add(s);}
        static bool GoodFile(string s){return Files.LocalPath(s)&&File.Exists(s);}
        static bool GoodDir(string s){return Files.LocalPath(s)&&Directory.Exists(s);}
        void Check(string note,Action a){try{a();}catch(Exception ex){Unique(data.Issues,note);Files.Log(note,ex);}}
        void Watch(string dir,bool recurse) { if(GoodDir(dir))Unique(data.Watches,(recurse?"+":"-")+dir.TrimEnd('\\')); }
        void GameRoot(string f){if(GoodDir(f)){Unique(data.GameRoots,f.TrimEnd('\\'));Watch(f,true);}}
        void AppRoot(string f){if(GoodDir(f)){Unique(data.SoftwareRoots,f.TrimEnd('\\'));Watch(f,true);}}
        void SteamRoot(string f){f=Files.Expand(f).TrimEnd('\\');if(GoodDir(f)&&Directory.Exists(Path.Combine(f,"steamapps")))steamRoots.Add(f);}
        static bool BadName(string n) {
            return String.IsNullOrWhiteSpace(n)||Is(n,@"卸载|反安装|安装向导|用户手册|帮助文档|说明书|使用说明|修复工具|更新程序|安全组件|新闻中心|常见问题|在线帮助|问题反馈|检查更新|^安装 |^unins|uninstall|^remove |^install |installer\b|updater\b|^update |check for .*updates?|repair tool|^license|manuals?\b|documentation|module docs|website|readme|release notes|^\s*help\b|^support|^about |^faq|^快捷方式$|^welcome |^sample |^skydive$|^python launcher|troubleshooter|^launch .*safe mode|^"+Files.Brand);
        }
        static bool BadExe(string path) {
            string n=FileName(path);
            return Is(n,@"卸载|安装程序|更新器|崩溃|修复工具|启动修复|卸载程序|unins|setup|^install|installer|vcredist|vc_redist|redist[0-9_]|dxweb|msiexec|unwise|maintenancetool|patcher|autoupdate|^update|updater|crash|errorreport|bugreport|exceptionreport|dump(er)?$|reporter$|unitycrash|cef(sub)?process|^cefsharp|webhelper|helper([._\-]?(x)?(32|64))?$|^assistant$|^backgrounddownloader$|diagnostic|^service|service(32|64)?$|^repair|^shutdown|anti.?cheat|^easyanticheat|^battleye|^directx|redistribut|vc_runtime|^aclient|^tpsvc|^bootstrapper|^inject|^prereq|^oalinst|^7z[ag]?$|^patch$|^dxdiag|^config$|^initsetting|^pcinformation|^bhvc$|^i?esufor|^msedgewebview|^chrome_proxy|^old_|^wscript$|^cscript$|^rundll32$|^regsvr32$|^dllhost$|^mshta$|^conhost$|^cmdhost$|^pythonw?[\d\.]+$|^unpack|^modify$|^benchmark$|^steamerror|^steamservice|^steamweb|^"+Files.Brand);
        }
        static bool BadDir(string dir) {
            string n=Path.GetFileName(dir);
            return Is(n,@"^(\.|__|_commonredist|redist|redists|redistributables|installers?|support|prereq.*|downloads?|downloading|uninst.*|common_apps|directx|vcredist.*|dxsetup|vc_redist.*|cache|temp|logs?|backup|saves?|saved|screenshots?|videos?|movies?|audio|sound|sounds|music|demos?|docs?|manual|mods?|patch(es)?|plugins?|resources?|tools?|assets?|locale[s]?|localization|languages?|crash.*|unity.*|anticheat.*|battl[e]?ye|easyanticheat.*|engine|node_modules|data|userdata|user data|webview.*|cef|packages?|dependencies|webcache|installer2|补丁|安装包|更新包|存档|运行库|游戏运行库|资源|联机补丁|汉化补丁|驱动|公共组件|修改器|截图|攻略|卸载|sdk|shared|steamapps|steamworks shared|workshop|manifest[s]?|backups|launcherdata|common files|windowsapps|system volume information|microsoft.net|internet explorer|reference assemblies)$|_Data$|\b(uninstall|redist|runtime|sdk|anti.cheat)\b|补丁|^\$");
        }
        public Snapshot Run(Snapshot previous=null) {
            if(isolated)throw new InvalidOperationException("示例模式不访问系统应用目录");
            FullScan=true;
            var timer=Stopwatch.StartNew();
            Regex.CacheSize=320;
            try{
                Check("系统快捷方式",delegate{ws=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));});
                Check("本机安装记录",RegistryApps);
                Check("扫描位置",Roots);
                Check("Steam",Steam);
                Check("Epic",Epic);
                Check("GOG",Gog);
                Check("快捷方式",Shortcuts);
                ModernApps(previous);
                Check("Windows 工具",WindowsTools);
                Check("已注册应用",Registered);
                Check("自选入口",Manual);
                foreach(string root in data.GameRoots.ToArray())Check("游戏目录 "+root,delegate{GameDirectory(root);});
                foreach(string root in data.SoftwareRoots.ToArray())Check("软件目录 "+root,delegate{SoftwareDirectory(root);});
            }finally {Files.Release((object)ws);}
            data.Entries=found.Values.OrderBy(x=>x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            data.Installed=data.Installed.OrderBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
            data.Scanned=DateTime.Now; data.ScanMs=(int)timer.ElapsedMilliseconds;
            return data;
        }
        void Roots() {
            foreach(DriveInfo d in DriveInfo.GetDrives())try{
                if(d.DriveType!=DriveType.Fixed||!d.IsReady)continue;
                string root=d.RootDirectory.FullName;
                drives.Add(root);
                foreach(string sub in new[]{"Games","Game","My Games","游戏","我的游戏","单机游戏","网络游戏","WeGameApps","Tencent Games","腾讯游戏","XboxGames","Epic Games","GOG Games","Riot Games","SteamLibrary","Steam","SteamGames","Playnite","GameLibrary","MiHoYo Launcher","HoYoPlay"}) {
                    string f=Path.Combine(root,sub);
                    if(!Directory.Exists(f))continue;
                    if(Directory.Exists(Path.Combine(f,"steamapps"))){SteamRoot(f);continue;}
                    GameRoot(f);
                }
                foreach(string sub in new[]{"Software","Apps","软件","软件安装","应用","PortableApps","Programs","绿色软件","常用软件","应用程序","Program Files","Program Files (x86)"}) {
                    string f=Path.Combine(root,sub);
                    if(!Same(f,PF)&&!Same(f,PF86))AppRoot(f);
                }
                foreach(string sub in new[]{@"Program Files\Steam",@"Program Files (x86)\Steam",@"Games\Steam",@"Games\SteamLibrary",@"Software\Steam",@"游戏\Steam"})SteamRoot(Path.Combine(root,sub));
            }catch{}
            foreach(string root in new[]{PF,PF86,UserDir,Files.Desktop,Path.Combine(UserDir,"Documents"),Files.Local}) {
                foreach(string s in new[]{"Games","WeGameApps","Tencent Games","Epic Games","GOG Games","XboxGames","Riot Games","游戏","单机游戏","miHoYo Games","HoYoPlay\\games","Tencent\\WeGameApps"})
                    GameRoot(Path.Combine(root,s));
            }
            foreach(string sub in new[]{"Software","软件","应用","Apps"})AppRoot(Path.Combine(Files.Desktop,sub));
            AppRoot(Path.Combine(Files.Local,"Programs"));
            foreach(string f in prefs.ExtraGames){
                if(!GoodDir(f)){Unique(data.Issues,"找不到 "+f);continue;}
                if(Directory.Exists(Path.Combine(f,"steamapps")))SteamRoot(f);
                else if(Same(Path.GetFileName(f),"steamapps"))SteamRoot(Path.GetDirectoryName(f));
                else if(Is(f,@"\\steamapps\\common$"))SteamRoot(Path.GetDirectoryName(Path.GetDirectoryName(f)));
                else GameRoot(f);
            }
            foreach(string f in prefs.ExtraTools){if(GoodDir(f))AppRoot(f);else Unique(data.Issues,"找不到 "+f);}
            foreach(string key in new[]{@"HKEY_CURRENT_USER\Software\Valve\Steam",@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam",@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam"}) {
                foreach(string field in new[]{"SteamPath","InstallPath"})try{SteamRoot(Convert.ToString(Registry.GetValue(key,field,"")));}catch{}
            }
            foreach(string root in data.GameRoots.Concat(data.SoftwareRoots).ToList())foreach(string dir in Files.Dirs(root)){
                if(Directory.Exists(Path.Combine(dir,"steamapps")))SteamRoot(dir);
                if(Same(Path.GetFileName(dir),"WeGameApps"))GameRoot(dir);
            }
            foreach(string dir in steamRoots.ToList()) {
                foreach(string rel in new[]{@"steamapps\libraryfolders.vdf",@"config\libraryfolders.vdf"}) {
                    string src=Files.Read(Path.Combine(dir,rel),2*1024*1024);
                    foreach(Match m in Regex.Matches(src,"(?im)^\\s*\"(?:path|\\d+)\"\\s+\"([A-Za-z]:[^\"\\r\\n]+)\""))
                        SteamRoot(m.Groups[1].Value.Replace(@"\\",@"\"));
                }
            }
            foreach(string f in new[]{PF,PF86})Watch(f,false);
            Watch(EpicPath,false);
        }
        void RegistryApps(){
            var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(RegistryHive hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})
            foreach(RegistryView view in new[]{RegistryView.Registry64,RegistryView.Registry32})
            try{
                using(var r=RegistryKey.OpenBaseKey(hive,view))
                using(var k=r.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")) {
                    if(k==null)continue;
                    foreach(string id in k.GetSubKeyNames())try{
                        using(var sub=k.OpenSubKey(id)) {
                            if(sub==null)continue;
                            string name=Files.Val(sub,"DisplayName").Trim();
                            if(name==""||Files.Val(sub,"SystemComponent")=="1"||Files.Val(sub,"ParentKeyName")!=""||Is(id,@"^KB\d+$")||name==Files.Brand)continue;
                            string version=Files.Val(sub,"DisplayVersion");

                            string folder=Files.Expand(Files.Val(sub,"InstallLocation")).TrimEnd('\\');
                            string icon=Files.ExeFromIcon(Files.Val(sub,"DisplayIcon"));
                            string remove=Files.ExeInCommand(Files.Val(sub,"UninstallString"));
                            if(!GoodDir(folder)&&GoodFile(remove)&&!Files.Under(remove,Win)&&!Files.Under(remove,Common)&&!Files.Under(remove,Path.GetTempPath()))folder=Path.GetDirectoryName(remove);
                            if(!GoodDir(folder)&&GoodFile(icon)&&!Files.Under(icon,Win)&&!Files.Under(icon,Common))folder=Path.GetDirectoryName(icon);
                            if(!ids.Add(hive+"|"+id+"|"+name+"|"+version+"|"+Files.Norm(folder)+"|"+Files.Norm(icon)))continue;
                            bool component=Is(name,@"redistribut|runtime|visual c\+\+|driver|驱动程序|声卡驱动|图形驱动|驱动组件|音频驱动|framework|hotfix|^Microsoft \.NET|windows desktop runtime|windows application compatibility|^Windows SDK|^Microsoft Update|directx|sdk|physx|安全组件|anti.?cheat|^python launcher|^Microsoft Windows Desktop|service\b|^asus .*control|^asus motherboard|^aura |^ASUS Hotplug|^VGA$|^rog (font|fan)|^Intel\(R\) Management|^SnDDR|^GameSDK|add.on|^intel chipset|^Microsoft\.NET|^NVIDIA (USBC|HD |PhysX|FrameView)|^Intel.*Components$");
                            Package p=new Package{Name=name,Version=version,Publisher=Files.Val(sub,"Publisher"),Folder=GoodDir(folder)?folder:"",Icon=GoodFile(icon)?icon:"",Key=id,Kind=component?"系统组件":"桌面软件",Component=component};
                            p.CurrentUser=hive==RegistryHive.CurrentUser;p.Bit32=view==RegistryView.Registry32;p.Msi=Files.Val(sub,"WindowsInstaller")=="1";
                            if(Is(name,@"^AI Noise Cancelation Audio Software$|^ROGFontInstaller|^Screen\+$")){p.Kind="系统组件";p.Component=true;}
                            if(Is(id,@"^Steam App \d+$")) {steamInfo[id.Substring(10)]=p;p.Kind="Steam";}
                            if(Same(name,"Steam"))SteamRoot(folder);
                            if(!component&&!String.IsNullOrEmpty(folder)) {
                                Match gamer=Regex.Match(folder,@"(?i)^(.+?\\(?:WeGameApps|XboxGames|GOG Games|Epic Games|Riot Games|SteamLibrary|Tencent Games|miHoYo Games|腾讯游戏|单机游戏|网络游戏))(?:\\|$)");
                                if(gamer.Success)GameRoot(gamer.Groups[1].Value);
                            }
                            data.Installed.Add(p);
                        }
                    }catch{}
                }
            }catch{Unique(data.Issues,"部分安装记录无法读取");}
        }

        static string Acf(string text,string field) {
            return Regex.Match(text,"(?im)^\\s*\""+Regex.Escape(field)+"\"\\s*\"((?:\\\\.|[^\"\\\\\\r\\n])*)\"").Groups[1].Value.Replace("\\\"","\"").Replace(@"\\",@"\");
        }
        void Steam() {
            foreach(string root in steamRoots) {
                Unique(managed,root);
                var folder=Path.Combine(root,"steamapps");
                Watch(folder,false);
                string launcher=Path.Combine(root,"steam.exe");
                if(File.Exists(launcher))FileEntry(launcher,"Steam","游戏平台","",false,"",false);
                foreach(string file in Files.List(folder,"appmanifest_*.acf"))try{
                    string src=Files.Read(file,2*1024*1024);
                    string id=Acf(src,"appid"),title=Acf(src,"name"),sub=Acf(src,"installdir");
                    int flags=0;Int32.TryParse(Acf(src,"StateFlags"),out flags);
                    if(!Is(id,@"^\d{1,12}$")||!Same(Path.GetFileName(file),"appmanifest_"+id+".acf")||String.IsNullOrWhiteSpace(title)||String.IsNullOrWhiteSpace(sub)||sub.Contains("..")||sub.Contains("\\")||sub.Contains("/"))continue;
                    if((flags&4)==0||id=="228980"||Is(title,@"^steam(works| linux|vr .*driver)|dedicated server|redistributable|^proton |compatibility tool|server tools|^steamworks shared|^steam runtime|^steam.*sdk"))continue;
                    string dir=Path.Combine(folder,"common",sub);
                    if(!GoodDir(dir))continue;
                    Package p;
                    string icon="";
                    if(steamInfo.TryGetValue(id,out p)){
                        if(p.Name!=""&&p.Name.Length<100)title=p.Name;
                        icon=p.Icon;
                    }
                    if(id=="431960")title="Wallpaper Engine";
                    if(icon=="")icon=Pick(dir,true,1);
                    string alias=Acf(src,"name")+" "+sub+" "+id+" "+TextKey.Alias(title);
                    string group=Groups.Classify(title,"",dir,true);
                    Entry e=new Entry{Id="steam:"+id,Name=title,Category=group,Source="Steam",Platform="Steam",Link="steam://rungameid/"+id,Folder=dir,Icon=icon,Alias=alias,Date=Files.Birth(dir)};
                    found[e.Id]=e;Unique(managed,dir);
                    Unique(data.GameRoots,Path.Combine(folder,"common"));
                }catch{Unique(data.Issues,"有一项 Steam 安装配置暂时无法读取");}
            }
        }
        static string Key(Dictionary<string,object> o,string key){object val;return o!=null&&o.TryGetValue(key,out val)?Convert.ToString(val):"";}
        void Epic(){
            if(!GoodDir(EpicPath))return;
            foreach(string file in Files.List(EpicPath,"*.item")) try {
                string str=Files.Read(file,4*1024*1024); if(str=="")continue;
                var j=Json.Read<Dictionary<string,object>>(str);
                string folder=Files.Expand(Key(j,"InstallLocation")),title=Key(j,"DisplayName"),id=Key(j,"AppName"),parent=Key(j,"MainGameAppName");
                string exe=Path.Combine(folder,Files.Expand(Key(j,"LaunchExecutable")));
                if(!GoodDir(folder)||!GoodFile(exe)||!Files.Under(exe,folder)||!Same(Path.GetExtension(exe),".exe")||BadName(title)||BadExe(exe)||!Is(id,@"^[A-Za-z0-9_\-.]{1,120}$")||Same(Key(j,"bIsIncompleteInstall"),"true")||(parent!=""&&parent!=id)||Same(Key(j,"bIsDlc"),"true"))continue;
                if(Is(title,"Epic Games Launcher|^Unreal Engine"))continue;
                var e=new Entry{Id="epic:"+id,Name=title,Category=Groups.Game,Source="Epic",Platform="Epic",Link="com.epicgames.launcher://apps/"+id+"?action=launch&silent=true",Folder=folder,Exe=exe,Icon=exe,Date=Files.Birth(folder)};
                found[e.Id]=e;Unique(managed,folder);Watch(folder,false);Unique(data.GameRoots,folder);
            }catch{Unique(data.Issues,"有一项 Epic 配置暂时无法读取");}
        }
        void Gog() {
            foreach(var view in new[]{RegistryView.Registry32,RegistryView.Registry64})
            using(RegistryKey r=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,view))
            using(RegistryKey root=r.OpenSubKey(@"SOFTWARE\GOG.com\Games")) {
                if(root==null)continue;
                foreach(string id in root.GetSubKeyNames())try{
                    using(var game=root.OpenSubKey(id)){
                        string title=Files.Val(game,"gameName"),file=Files.Expand(Files.Val(game,"exe")),dir=Files.Expand(Files.Val(game,"path"));
                        if(!GoodFile(file)||!GoodDir(dir)||BadName(title)||BadExe(file)||!Same(Path.GetExtension(file),".exe"))continue;
                        Entry e=FileEntry(file,title,"GOG","",true,dir,false);
                        if(e!=null){e.Platform="GOG";Unique(managed,dir);Unique(data.GameRoots,dir);Watch(dir,false);}
                    }
                }catch{}
            }
        }
        bool IsGamePath(string f){
            if(Is(f,@"\\(?:WeGameApps|Games?|SteamLibrary|steamapps\\common|GOG Games|XboxGames|Epic Games|Riot Games|单机游戏|我的游戏|游戏|网络游戏|腾讯游戏|miHoYo Games|Ubisoft Game Launcher\\games|HoYoPlay\\games)\\"))return true;
            return prefs.ExtraGames.Any(s=>Files.Under(f,s));
        }
        static string NormalizeTitle(string name,string exe){
            string n=TextKey.CleanName(name);
            string baseName=FileName(exe).ToLowerInvariant();
            if(baseName=="steam")return "Steam";
            if(baseName=="wegame")return "WeGame";
            if(baseName=="uu_launcher")return "UU加速器";
            if(baseName=="weixin"||baseName=="wechat")return "微信";
            if(baseName=="chrome"&&Files.Under(exe,Path.Combine(PF,"Google")))return "Google Chrome";
            if(baseName=="msedge")return "Microsoft Edge";
            if(Is(baseName,@"^tgp_|_(?:chs|zh|sc|tc|cn|zhcn)$")){
                string parent=Path.GetFileName(Path.GetDirectoryName(exe));
                if(parent.Length>0&&parent.Length<70&&!Is(parent,@"^(games?|wegameapps|program|bin|x64|win64|游戏)$"))
                    return Regex.Replace(parent,@"^\[[^\]]{1,30}\]\s*(?=\S)","").Replace(",","，");
            }
            if(baseName=="python")return "Python "+FileVersion(exe);
            if(baseName=="pythonw"&&n.StartsWith("IDLE"))return "IDLE · Python";
            if(baseName=="telegram")return "Telegram";
            if(baseName=="bandizip")return "Bandizip";
            if(baseName=="nvidia app")return "NVIDIA App";
            if(baseName=="tx mascot")return "天选姬";
            if(Is(n,@"^图吧工具箱"))return "图吧工具箱";
            if(Is(n,@"^直播伴侣"))return "直播伴侣";
            if(Is(n,@"^FlClash"))return "FlClash";
            if(Is(n,@"^Microsoft\.Microsoft"))return n.Split('.').Last();
            if(n==""||Same(n,FileName(exe))) {
                n=Regex.Replace(FileName(exe),@"(?i)_exe$","").Replace('_',' ');
                if(IsGameFolder(exe))
                    n=Regex.Replace(n,@"(?<=[a-z])(?=[A-Z0-9])"," ");
            }
            return n.Trim();
        }
        static bool IsGameFolder(string path){
            return Is(path,@"\\(?:games?|wegameapps|单机游戏|游戏|steamapps\\common|xboxgames|epic games)\\");
        }
        static string FileVersion(string exe) {try{var v=FileVersionInfo.GetVersionInfo(exe);return v.FileMajorPart+"."+v.FileMinorPart;}catch{return "";}}
        Entry FileEntry(string file,string name,string source,string link,bool game,string directory,bool manual) {
            if(!GoodFile(file)||!Same(Path.GetExtension(file),".exe")||Same(file,Files.Self)||Same(file,Files.AppExe))return null;
            bool registeredHelper=link!=""&&FileName(file).EndsWith("helper",StringComparison.OrdinalIgnoreCase)
                &&Same(TextKey.CleanName(name),FileName(file))
                &&data.Installed.Any(p=>!p.Component&&Same(p.Icon,file)&&Same(TextKey.CleanName(p.Name),TextKey.CleanName(name)));
            if(!manual&&(BadName(name)||BadExe(file)&&!registeredHelper))return null;
            string id="exe:"+Files.Norm(file);
            Entry e;
            string folder=String.IsNullOrWhiteSpace(directory)?Path.GetDirectoryName(file):directory;
            string title=NormalizeTitle(name,file);
            if(!game&&!found.ContainsKey(id)&&!Files.Under(file,Win)){
                try{
                    string gameDir=Path.GetDirectoryName(file);
                    bool unity=File.Exists(Path.Combine(gameDir,"UnityPlayer.dll"))&&Directory.Exists(Path.Combine(gameDir,FileName(file)+"_Data"));
                    bool engine=File.Exists(Path.Combine(gameDir,"MicrosoftGame.config"))||File.Exists(Path.Combine(gameDir,"GameAssembly.dll"))&&unity||File.Exists(Path.Combine(gameDir,"steam_api64.dll"))||File.Exists(Path.Combine(gameDir,"steam_api.dll"))||Directory.Exists(Path.Combine(gameDir,"Engine"))&&Files.Dirs(gameDir).Any(d=>Directory.Exists(Path.Combine(d,"Binaries","Win64")));
                    game=engine||unity||Is(file,@"\\(?:EA Games|Origin Games|Ubisoft Game Launcher\\games|Battle.net\\Games|Rockstar Games\\[^\\]*|HoYoPlay\\games|steamapps\\common|Blizzard\\Games|米哈游启动器\\games|WeGameApps|腾讯游戏|Riot Games|miHoYo Games)\\");
                }catch{}
            }
            string group=Groups.Classify(title,file,folder,game);
            if(registeredHelper&&group==Groups.Other)group=Groups.System;
            if(group==Groups.Other)try {
                var info=FileVersionInfo.GetVersionInfo(file);
                string desc=(info.FileDescription??"")+" "+(info.ProductName??"");
                if(!Is(desc,@"microsoft® windows® operating system|windows 操作系统|electron|microsoft windows operating"))group=Groups.Classify(desc,file,folder,false);
            }catch{}
            if(found.TryGetValue(id,out e)) {
                if(link!=""&&e.Link=="")e.Link=link;
                if(game&&group==Groups.Game&&e.Category!=Groups.Game)e.Category=group;
                if(group==Groups.Game&&source=="WeGame"){e.Source=e.Platform="WeGame";e.Folder=folder;e.Name=title;}
                if(group==Groups.Game&&source=="本地游戏"&&e.Platform==""){e.Platform="本地";e.Folder=folder;}
                return e;
            }
            if(!manual&&managed.Any(s=>Files.Under(file,s))&&!Same(FileName(file),"steam"))return null;
            if(!manual&&Is(file,@"\\(steamapps\\common|steamapps\\downloading|_commonredist|\.egstore|common_apps)\\"))return null;
            string platform=group==Groups.Game?(Is(file,@"\\WeGameApps\\")?"WeGame":Is(file,@"\\XboxGames\\")?"Xbox":Is(file,@"\\Epic Games\\")?"Epic":source=="GOG"?"GOG":"本地"):"";
            e=new Entry{Id=id,Name=title,Category=group,Source=source,Exe=file,Link=link,Folder=folder,Icon=file,Platform=platform,Alias=name+" "+TextKey.Alias(title),Date=Files.Birth(file)};
            found[id]=e;
            return e;
        }

        void Shortcuts() {
            foreach(var spec in new[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory,Environment.SpecialFolder.Programs,Environment.SpecialFolder.CommonPrograms}) {
                string root=Environment.GetFolderPath(spec); bool desktop=spec==Environment.SpecialFolder.DesktopDirectory||spec==Environment.SpecialFolder.CommonDesktopDirectory;
                if(!GoodDir(root))continue;
                Watch(root,true);
                LinksIn(root,desktop?2:6,desktop,root);
            }
        }
        void LinksIn(string dir,int depth,bool desktop,string origin) {
            if(!visitedLinks.Add(dir)||visitedLinks.Count>1500)return;
            if(desktop&&dir!=origin&&!Is(dir,@"\\(games?|software|快捷方式|应用|应用程序|软件|游戏|常用|apps?|桌面|工具|桌面快捷方式)(\\|$)"))return;
            foreach(string f in Files.List(dir,"*.lnk"))Link(f,desktop?"桌面":"开始菜单",false);
            foreach(string f in Files.List(dir,"*.url")) {
                string line=Files.Read(f,20000);
                Match m=Regex.Match(line,@"(?im)^URL=steam://(?:run|rungameid)/(\d+)\s*$");
                if(!m.Success)continue;
                string id="steam:"+m.Groups[1].Value;
                if(found.ContainsKey(id))found[id].Alias+=" "+FileName(f);
            }
            if(desktop)foreach(string f in Files.List(dir,"*.exe")) {
                if(Is(FileName(f),@"下载器|安装|^setup|update|installer|extract|portable installer|^patch|补丁|unpack"))continue;
                FileEntry(f,FileName(f),"桌面","",IsGamePath(f),"",false);
            }
            if(depth<=0)return;
            foreach(string sub in Files.Dirs(dir)) {
                if(BadDir(sub)||Is(Path.GetFileName(sub),"^startup$|^启动$|^administrative tools$|^windows administrative tools$|^windows tools$|^windows 系统工具$"))continue;
                LinksIn(sub,depth-1,desktop,origin);
            }
        }
        void Link(string f,string source,bool manual) {
            if(ws==null||!GoodFile(f)||Same(f,Files.StartLink)||Same(f,Files.AutoLink))return;
            string raw=FileName(f);if(!manual&&BadName(raw))return;
            dynamic obj=null;
            try {
                obj=ws.CreateShortcut(f);
                string target=Files.Expand((string)obj.TargetPath);
                if(!GoodFile(target)||!Same(Path.GetExtension(target),".exe")){
                    if(manual)Unique(data.Issues,"自选入口目标不可用 · "+Path.GetFileName(f));
                    return;
                }
                if(Files.Under(target,Win)){
                    string key=FileName(target).ToLowerInvariant();
                    if(!manual&&Is(f,@"\\windows powershell \(x86\)|\\windows powershell ise \(x86\)|\\startup\\|\\启动\\"))return;
                    if(!manual&&!Is(key,@"^(taskmgr|control|powershell|powershell_ise|cmd|mstsc|explorer|wmplayer|charmap|regedit|notepad|mspaint|calc|wt)$"))return;
                    if(!manual&&Is(key,"^(cmd|powershell|powershell_ise|explorer|regedit|control)$")&&((string)obj.Arguments??"").Length>0)return;
                    switch(key){
                        case "taskmgr":raw="任务管理器";break;
                        case "cmd":raw="命令提示符";break;
                        case "mstsc":raw="远程桌面连接";break;
                        case "charmap":raw="字符映射表";break;
                        case "wmplayer":raw="Windows Media Player";break;
                        case "regedit":raw="注册表编辑器";break;
                        case "explorer":raw="文件资源管理器";break;
                        case "powershell":raw="Windows PowerShell";break;
                        case "powershell_ise":raw="PowerShell ISE";break;
                    }
                    source="Windows";
                }
                if(!manual&&Is(target,@"\\(common_apps|_commonredist|redist|windows\\installer|package cache|installer2|anti.?cheat[^\\]*)\\"))return;
                bool game=IsGamePath(target)||IsGamePath(f);
                Entry e=FileEntry(target,raw,source,f,game,"",manual);
                if(e!=null&&e.Icon==target){
                    string i=Files.ExeFromIcon((string)obj.IconLocation);
                    if(GoodFile(i)&&Same(Path.GetExtension(i),".ico"))e.Icon=i;
                }
            }catch{}finally{Files.Release((object)obj);}
        }
        public static bool AppId(string s) {return Is(s,@"^[a-z0-9.\-_]{2,200}![a-z0-9.\-_]{1,150}$");}
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern int GetPackagesByPackageFamily(string family,ref uint count,IntPtr names,ref uint length,IntPtr buffer);
        bool FamilyRemoved(string family){
            if(isolated)return false;
            // A size probe only. A nonzero count or an error cannot confirm removal.
            uint count=0,length=0;
            return GetPackagesByPackageFamily(family,ref count,IntPtr.Zero,ref length,IntPtr.Zero)==0&&count==0;
        }
        bool ConfirmEmptyStore(Snapshot previous){
            // At logon AppsFolder can already show Win32 shortcuts while the user's
            // packages are still loading. Cross-check before accepting a complete wipe.
            var ids=previous.Entries.Where(e=>e.Id.StartsWith("store:",StringComparison.OrdinalIgnoreCase)).Select(e=>e.Link)
                .Concat(previous.Installed.Where(p=>p.Kind=="商店应用").Select(p=>p.Key));
            return ids.Select(id=>AppId(id)?id.Split('!')[0]:"").Distinct(StringComparer.OrdinalIgnoreCase)
                .All(family=>family!=""&&familyRemoved(family));
        }
        // A failed or interrupted AppsFolder query is not an uninstall. Commit the two
        // lists together, and keep using the previous records across repeated failures.
        void ModernApps(Snapshot previous) {
            var entries=new Dictionary<string,Entry>(StringComparer.OrdinalIgnoreCase);
            var packages=new List<Package>();
            try{
                ReadStore(entries,packages);
                if(entries.Count==0&&previous!=null&&!ConfirmEmptyStore(previous))
                    throw new InvalidOperationException("AppsFolder 尚未列出已安装的商店应用");
                data.StoreRead=true;
            }catch(Exception ex){
                data.StoreRead=false;
                entries.Clear();packages.Clear();
                if(previous!=null){
                    foreach(var e in previous.Entries)
                        if(e.Id.StartsWith("store:",StringComparison.OrdinalIgnoreCase))entries[e.Id]=e.Copy();
                    packages.AddRange(previous.Installed.Where(p=>p.Kind=="商店应用"));
                }
                Unique(data.Issues,entries.Count+packages.Count>0?"商店暂时未响应，已保留上次结果":"商店应用暂时无法读取");
                Files.Log("商店应用",ex);
            }
            foreach(var item in entries)found[item.Key]=item.Value;
            data.Installed.AddRange(packages);
        }
        void ReadStore(Dictionary<string,Entry> entries,List<Package> packages) {
            dynamic shell=null,ns=null,items=null;
            var names=new HashSet<string>(found.Values.Select(a=>a.Name),StringComparer.OrdinalIgnoreCase);
            try{
                shell=storeShell==null?Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")):storeShell();
                ns=shell.NameSpace("shell:AppsFolder");
                if(ns==null)throw new InvalidOperationException("无法访问 AppsFolder");
                items=ns.Items();
                int size=items==null?0:(int)items.Count;
                if(size<=0)throw new InvalidOperationException("AppsFolder 尚未就绪");
                for(int i=0;i<size;i++) {
                    dynamic item=null;
                    try{
                        item=items.Item(i);
                        string id=item==null?null:(string)item.Path;
                        if(String.IsNullOrWhiteSpace(id))throw new InvalidOperationException("AppsFolder 条目读取不完整");
                        if(!AppId(id))continue;
                        string name=(string)item.Name;
                        if(String.IsNullOrWhiteSpace(name))throw new InvalidOperationException("商店应用名称读取不完整");
                        if(BadName(name))continue;
                        if(Is(id,@"!Skydive$|!ClickToDoApp$|!WebExperienceHost$|!PAD.Troubleshooter$|^microsoft\.getstarted|^microsoft\.windowsfeedbackhub|^microsoft\.gethelp_|^microsoftwindows\.client\.cbs_|^microsoft\.windowsstore\.purchaseapp|^microsoft\.sechealthui_|^microsoft\.windows\.contentdeliverymanager_|^microsoft\.xboxidentity|^microsoft\.xboxgamecallable"))continue;
                        string uid="store:"+id.ToLowerInvariant();
                        if(entries.ContainsKey(uid)||!names.Add(name))continue;
                        string folder="";
                        try {folder=Convert.ToString(item.ExtendedProperty("System.AppUserModel.PackageInstallPath"))??"";}catch{}
                        bool game=Is(id,@"solitaire|\.minecraft|\.casualgames|\.candycrush|roblox|forza|\.ageofempires|\.halo|\.asphalt|\.gameloft.*game|\.mahjong|\.sudoku|\.chess|\.disney.*game|\.games\.|xboxgames\.")||IsGamePath(folder)||(!String.IsNullOrEmpty(folder)&&File.Exists(Path.Combine(folder,"MicrosoftGame.config")));
                        string group=Groups.Classify(name,"",folder,game);
                        if(Is(id,"immersivecontrolpanel|windowsstore|windowsalarms|bingweather|quickassist|powerautomate|windowsbackup"))group=Groups.System;
                        if(Is(id,"windowsnotepad|windowscalculator|screenSketch|microsoft.paint|microsoft.todos|microsoft.photos|OpenAI.Codex"))group=Groups.Work;
                        if(Is(id,"windowsTerminal"))group=Groups.Development;
                        if(Is(id,"windowsSoundRecorder|ZuneMusic|ZuneVideo"))group=Groups.Media;
                        entries[uid]=new Entry{Id=uid,Name=name,Source="Microsoft Store",Category=group,Platform=group==Groups.Game?"商店":"",Link=id,Icon=@"shell:AppsFolder\"+id,Alias=TextKey.Alias(name)+" "+id.Split('_')[0],Date=GoodDir(folder)?Files.Birth(folder):0};
                        string ver="";
                        if(!String.IsNullOrEmpty(folder)){var split=Path.GetFileName(folder).Split('_');if(split.Length>1)ver=split[1];}
                        string publisher=id.Split('_')[0].Split('.')[0];
                        if(Is(publisher,"^Microsoft|^MSTeams|^windows$"))publisher="Microsoft";
                        else if(Is(id,@"^B9ECED6F\."))publisher="ASUS";
                        else if(Is(id,@"^AppUp\.Intel"))publisher="Intel";
                        else if(Is(id,@"^NVIDIACorp"))publisher="NVIDIA";
                        else if(Is(publisher,@"^\d|^[a-f0-9]{6,}$"))publisher="";
                        packages.Add(new Package{Name=name,Version=ver,Kind="商店应用",Key=id,Publisher=publisher,Folder=""});
                    }finally{Files.Release((object)item);}
                }
                if((int)items.Count!=size)throw new InvalidOperationException("读取期间 AppsFolder 已变化");
            }finally{
                Files.Release((object)items);Files.Release((object)ns);Files.Release((object)shell);
            }
        }
        void WindowsTools(){
            foreach(string name in new[]{"explorer.exe",@"System32\control.exe",@"System32\Taskmgr.exe",@"System32\mstsc.exe"}){
                string f=Path.Combine(Win,name);
                string title=Is(name,"explorer")?"文件资源管理器":Is(name,"control")?"控制面板":Is(name,"taskmgr")?"任务管理器":"远程桌面连接";
                Entry e=FileEntry(f,title,"Windows","",false,"",false);
                if(e!=null)e.Category=Groups.System;
            }
        }
        bool HasIn(string folder){return found.Values.Any(x=>x.Exe!=""&&Files.Under(x.Exe,folder));}
        static bool UnsafeRoot(string root){
            if(!GoodDir(root)||root.Length<5||Files.Under(root,Win)||Files.Under(root,Path.Combine(Common,"Package Cache"))||Same(root,PF)||Same(root,PF86)||Same(root,Files.Local)||Same(root,UserDir)||Same(root,Files.Desktop)||Same(root,Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)))return true;
            return Is(root,@"\\(?:WindowsApps|InstallShield Installation Information|Installer2|Common Files|AppData\\Local\\Temp|uninstall|system32|syswow64|ProgramData\\Microsoft)(?:\\|$)");
        }
        void Registered() {
            foreach(Package p in data.Installed.ToList())try{
                if(p.Kind!="桌面软件"||p.Component||BadName(p.Name)||p.Name.Length>130||Is(p.Name,@"^Git$|^Python \d|^Microsoft Office .*language|^Visual Studio Installer|^Microsoft webview|^windows software development|^windows driver|^Microsoft edge webview|^Microsoft OneDriveSetup|^Screen\+$|^gmenu$"))continue;
                string dir=p.Folder;
                if(UnsafeRoot(dir)||managed.Any(d=>Files.Under(dir,d))||Is(dir,@"\\WeGameApps\\|\\steamapps\\|\\steamapps$")||BadDir(dir))continue;
                string cleaned=TextKey.CleanName(p.Name);
                if(found.Values.Any(x=>x.Exe!=""&&Files.Under(x.Exe,dir)))continue;
                bool game=IsGamePath(dir)||Is(p.Publisher,@"Ubisoft|miHoYo|HoYoverse|Riot Games|KRAFTON|Rockstar Games|Epic Games|Blizzard Entertainment|Valve Corporation|Electronic Arts|Bethesda Softworks|Kuro Game|网易游戏|腾讯游戏|米哈游|库洛游戏|完美世界游戏|叠纸游戏|鹰角网络|Seasun Games|Shanghai Hypergryph|Capcom|Konami|Square Enix|Bandai Namco|2K Games|CD Projekt|Gameloft");
                string file=p.Icon;
                if(!GoodFile(file)||!Same(Path.GetExtension(file),".exe")||BadExe(file)||Files.Under(file,Win)||!Files.Under(file,dir))
                    file=Pick(dir,game,game?3:1);
                if(!GoodFile(file))continue;
                if(!game&&Is(file,@"\\(ASUS|NVIDIA Corporation|Intel|Microsoft|Google|Realtek|LightingService)\\")&&!Same(p.Icon,file))continue;
                var created=FileEntry(file,cleaned,"安装记录","",game,dir,false);
                if(created!=null&&data.Installed.Count(x=>!x.Component&&x.Kind=="桌面软件"&&Same(x.Folder,p.Folder))==1)
                    created.ProductId=Management.Id(p);
            }catch{}
        }
        void Manual() {
            foreach(string f in prefs.Manual)try{
                if(Files.LocalPath(f))Watch(Path.GetDirectoryName(f),false);
                if(!GoodFile(f)){Unique(data.Issues,"自选入口已失效 · "+Path.GetFileName(f));continue;}
                if(Same(Path.GetExtension(f),".lnk"))Link(f,"手动添加",true);
                else if(Same(Path.GetExtension(f),".exe"))FileEntry(f,FileName(f),"手动添加","",IsGamePath(f),"",true);
            }catch{}
        }

        bool Managed(string folder){return managed.Any(d=>Files.Under(folder,d))||Files.Under(folder,Files.InstallDir);}
        void GameDirectory(string root) {
            if(Managed(root)||!GoodDir(root)||!seenDirs.Add(root))return;
            if(Is(root,@"\\steamapps\\common$"))return;
            bool we=Same(Path.GetFileName(root),"WeGameApps");
            foreach(string exe in Files.List(root,"*.exe"))try{
                if(!Affected(exe))continue;
                if(BadExe(exe)||Is(FileName(exe),@"(^|[\.\-_ ]+)(wegame|steam|install|updater|setup|repair|patch|update)\b|launcher$|^TGP|^helper|安装包|补丁"))continue;
                FileEntry(exe,FileName(exe),"本地游戏","",true,root,false);
            }catch{}
            foreach(string f in Files.List(root,"*.lnk"))if(Affected(f))Link(f,"游戏目录",false);
            foreach(string dir in Files.Dirs(root))try{
                if(!Affected(dir))continue;
                string name=Path.GetFileName(dir);
                if(Managed(dir)||BadDir(dir)||Is(name,@"^(wegame|wegameapps|steam|steamlibrary|steamgames|steamapps|launcher|epicgameslauncher|epic games launcher|tgp|tencent|epic online services|riot client|steam library|wegameclient|ubisoft game launcher|gog galaxy|xbox app|playnite|steamclient|battle.net|ea desktop|modmanager|wallpaper_engine|xbox|steamvr|mihoyo launcher|taptap|ue(_\d.*)?|xboxgames)$|^\.|^easyanticheat|^directx|^vc\d+$|^redist|^tencent gaming buddy$|^downloading$|^Windows")||Directory.Exists(Path.Combine(dir,"steamapps")))continue;
                if(Is(name,@"^(games|game|单机游戏|游戏|网络游戏|galgame|galgames|gal|模拟器游戏|独立游戏|pc游戏|hoyoplay|steam library|动作游戏|rpg|rpg游戏|offline|online|3a|act|steamgames)$")){
                    if(seenDirs.Count<300)GameDirectory(dir);continue;
                }
                if(HasIn(dir))continue;
                string chosen="";
                if(we){
                    chosen=Files.List(dir,"TGP_*.exe").FirstOrDefault()??"";
                    if(chosen=="")foreach(string rel in new[]{@"WeGameLauncher\launcher.exe",@"TCLS\Client.exe",@"GameLauncher.exe"}) {
                        string a=Path.Combine(dir,rel); if(File.Exists(a)){chosen=a;break;}
                    }
                }
                if(chosen=="")chosen=Pick(dir,true,4);
                if(chosen=="")continue;
                if(Same(Path.GetFileName(root),"XboxGames")&&found.Values.Any(x=>x.Id.StartsWith("store:")&&(TextKey.Clean(x.Name)==TextKey.Clean(name)||TextKey.Clean(x.Name)==TextKey.Clean(FileName(chosen)))))continue;
                string title=Regex.Replace(name,@"(?i)^(?:\[PC\]|【PC】)\s*|(?:\s+v\d+\.\d+.*)$","").Trim();
                title=Regex.Replace(title,@"[_\.]+"," ");
                if(Is(title,@"^(\d+|\w{1,2}|steamrip|release|game)$")||title.Length>50)title=FileName(chosen);
                string source=we?"WeGame":"本地游戏";
                Entry e=FileEntry(chosen,title,source,"",true,dir,false);
                if(e!=null&&we)e.Platform="WeGame";
            }catch{}
        }
        void SoftwareDirectory(string root) {
            if(Managed(root)||!GoodDir(root)||!seenDirs.Add(root))return;
            foreach(string f in Files.List(root,"*.lnk"))if(Affected(f))Link(f,"软件目录",false);
            foreach(string exe in Files.List(root,"*.exe"))try{
                if(!Affected(exe))continue;
                if(BadExe(exe)||Is(FileName(exe),"安装|下载器|补丁|更新|^setup|install|extract|^launch|^update|^unzip"))continue;
                FileEntry(exe,FileName(exe),"便携软件","",false,root,false);
            }catch{}
            foreach(string dir in Files.Dirs(root))try{
                if(!Affected(dir))continue;
                string name=Path.GetFileName(dir);
                if(Managed(dir)||BadDir(dir)||HasIn(dir)||Is(name,@"^(common|common files|node_modules|packages|packages cache|package cache|drivers?|installer|steam|wegameapps|games|游戏|sdk|temp|XingyuDesk|NVIDIA.+|system|microsoft|windows|python launcher|dotnet|runtime|vc\+\+|ASUS|xiaomi|crashpad|amd|support)$"))continue;
                if(data.GameRoots.Any(d=>Same(dir,d)))continue;
                string exe=Pick(dir,false,2);
                if(exe=="")continue;
                string n=name;
                try{
                    string display=FileVersionInfo.GetVersionInfo(exe).ProductName??"";
                    if(display.Length>=2&&display.Length<52&&!Is(display,@"microsoft windows|operating system|electron|windows®|chromium|nwjs|setup|installer|\.net( framework)?|installshield|update|installation|^\s*app\s*$"))n=display.Trim();
                }catch{}
                if(found.Values.Any(x=>Same(x.Name,n)&&Same(FileName(x.Exe),FileName(exe))))continue;
                FileEntry(exe,n,"便携软件","",IsGamePath(exe),dir,false);
            }catch{}
        }
        static string Pick(string root,bool game,int maxDepth) {
            if(UnsafeRoot(root))return "";
            string tag=TextKey.Clean(Path.GetFileName(root));
            int best=Int32.MinValue,checkedDirs=0,checkedFiles=0;string chosen="";
            var dirs=new Queue<KeyValuePair<string,int>>();
            dirs.Enqueue(new KeyValuePair<string,int>(root,0));
            while(dirs.Count>0&&checkedDirs++<(game?120:40)) {
                var item=dirs.Dequeue();
                int depth=item.Value;
                string dir=item.Key;
                if(depth>0&&best>=150)break;
                foreach(string exe in Files.List(dir,"*.exe"))try{
                    if(++checkedFiles>180)break;
                    if(BadExe(exe)||!Same(Path.GetExtension(exe),".exe"))continue;
                    string raw=FileName(exe),n=TextKey.Clean(raw);
                    if(Is(raw,@"(^|[_\-])(server|console|fix|install|test|remote|backup|helper|update|patch|report|browser|editor|telemetry|diagnostics?|host|tool|config|settings?|monitor|benchmark|crash|daemon|unpack)([ _\-.0-9]|$)|^amd|^vc[0-9]|^directx|^dotnet|^msbuild|^php|^steamapi|^createdump|^unrealcef|^gamebar|^dxcpl|^debug|^dxsetup|^dxweb|^regsvr|^cefclient|^webview|^dotnet|^language|^localiz|^epicwebhelper|^tencentevent|^adobearm|^gameguard|^feedback|^minidump|^switch|^gamecenter|^install|^ready|^maintenance|^qthelper|^dxrepair|^chromedriver|^nvidia|^prereq|独立服务器|专用服务器|卸载|安装|补丁|修改器|下载器|设置工具|更新|检测工具|崩溃|助手$|修复|^unins|^test$|^demoeditor|^vc\.|^temp|^cfos|^unrar|^unzip|^tskill|^redist|^oalinst|^unityplayer|^runtime|^backup|^changelog|^ffmpeg|^ffprobe|^adb$|^api-|^QtWebEngine|^llvm-|^pythonw$|^csc$|^exeinfo|^chrome_proxy"))continue;
                    if(game&&Is(raw,@"^windows.*\d|^unity$|^goggalaxy|^steam$|^wegame$|^dedicated|^testrunner|^steamworks|^setup|^bhvc|^esufor|^regist|^startserver|^steamclient|^launcherservice"))continue;
                    long size=new FileInfo(exe).Length;
                    if(size<4096)continue;
                    int score=95-depth*17+(int)Math.Min(26,Math.Max(1,Math.Log(Math.Max(1,size/20000),2)*2.5));
                    if(n==tag)score+=105;
                    else if(n.Length>=3&&(tag.Contains(n)||n.Contains(tag)))score+=62;
                    if(Is(raw,@"^tgp_|^wegame_launcher|^playgame$|^开始游戏$|^game.exe$|^startup$|^launch$|^start game$|^launcher$|^启动游戏$|^.*启动器$|(^|[_ \-])chs$|^.*_cn$|简体中文|^.*汉化版$|_EXE$"))score+=38;
                    if(Is(raw,@"(^|[.\-_ ])(x?64|win64|dx11|directx11|shipping|main|game)(\b|$)"))score+=12;
                    if(Is(dir,@"\\binaries\\win64$|\\win64$|\\bin\\x64$|\\bin$|\\program$|\\application$|\\weGameLauncher$|\\TCLS$"))score+=22;
                    if(Is(raw,@"vr$|32$|^studio|_editor$|^le[0-9]|demo$|sdk|^ue4|setting|profile|debug|^unreal|^playback|^dx9|^console|^data|editor$|^web|^lib|^log|^net|^sub|^oem|safe|^fix|beta$"))score-=38;
                    if(game&&Directory.Exists(Path.Combine(dir,raw+"_Data")))score+=46;
                    if(score>best||(score==best&&String.Compare(exe,chosen,StringComparison.OrdinalIgnoreCase)<0)){chosen=exe;best=score;}
                }catch{}
                if(depth>=maxDepth||checkedFiles>180||best>=130||dirs.Count>180)continue;
                foreach(string d in Files.Dirs(dir).OrderByDescending(x=>Is(Path.GetFileName(x),@"^(binaries|bin|win64|x64|game|program|weGameLauncher|client|application|content|launcher)$")?1:0)){
                    if(BadDir(d)||Is(Path.GetFileName(d),@"^(platforms|libraries|dist|packages|icons|doc|intermediate|extras|modding|network|redistributables|player|tgb|tenprotect|components|web|html|script|script(s)?|cache|assets|screenshot|easyanticheat|3rdparty|thirdparty|browsers|screenshot|editor|dumps|windows|media|res|bin32|runtimes|unrealengine|artwork|cefs|reshade.shaders|shaders|shaderscache|system|_support|library|others|extras|tools|savegames|external|locales|update|versiondata)$"))continue;
                    if(dirs.Count>200)break;
                    dirs.Enqueue(new KeyValuePair<string,int>(d,depth+1));
                }
            }
            return best>30?chosen:"";
        }
    }
}
