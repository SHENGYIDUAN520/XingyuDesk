using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;

[assembly: AssemblyTitle("星屿桌面")]
[assembly: AssemblyDescription("星屿桌面 · 桌面组件、应用与游戏库（开发版）")]
[assembly: AssemblyProduct("星屿桌面")]
[assembly: AssemblyVersion("2.0.0.0")]
[assembly: AssemblyFileVersion("2.0.0.0")]
[assembly: ComVisible(false)]

namespace Xingyu {
    public class Entry {
        public string Id, Name, Category, Source, Exe, Link, Folder, Icon, Alias, Platform;
        public long Date;
        public string ProductId="",LegacyDisplay="";
        public Entry Copy(){return (Entry)MemberwiseClone();}
        public Entry() { Id=Name=Category=Source=Exe=Link=Folder=Icon=Alias=Platform=""; }
        public string Title(Prefs p) { string n; return p.Names.TryGetValue(Id,out n)?n:!String.IsNullOrWhiteSpace(LegacyDisplay)?LegacyDisplay:Name; }
        public string Group(Prefs p) { string n; return p.Groups.TryGetValue(Id,out n) ? n : Category; }
        public bool Game(Prefs p) { return Group(p)==Groups.Game; }
        public bool Visible(Prefs p) { return !p.Hidden.Contains(Id); }
        public bool Pinned(Prefs p) { return p.Pins.Contains(Id); }
        public long Last(Prefs p) { long n; return p.Recent.TryGetValue(Id,out n)?n:0; }
        public string Index(Prefs p) {
            return TextKey.Clean(Title(p)+" "+Name+" "+TextKey.Initials(Title(p))+" "+Alias+" "+Source+" "+Group(p)+" "+Platform+" "+Path.GetFileNameWithoutExtension(Exe));
        }
    }
    public class Package {
        public string Name="", Version="", Publisher="", Folder="", Icon="", Kind="", Key="";
        public bool Component, Msi, CurrentUser, Bit32;
    }
    public class Snapshot {
        public string Producer="";
        public List<Entry> Entries=new List<Entry>();
        public List<Package> Installed=new List<Package>();
        public List<string> Watches=new List<string>();
        public List<string> GameRoots=new List<string>(), SoftwareRoots=new List<string>();
        public List<string> Issues=new List<string>();
        public DateTime Scanned;
        public int ScanMs;
        public bool StoreRead;
    }
    public class ThemeMaterial {
        public bool Glass=true;
        public int Opacity=86,Blur=30;
        public string Accent="";
    }
    public class Prefs {
        // Crystal keeps its original fields. Other themes each own their glass settings.
        public Dictionary<string,ThemeMaterial> ThemeMaterials=new Dictionary<string,ThemeMaterial>();
        public int ThemeDesignRevision;
        public int Schema=3;
        // Missing fields in old settings deserialize to the classic night theme and full motion.
        public int Theme=0, MotionLevel=0, GlassOpacity=82, Blur=24, Quality=EffectField.HighRefresh;
        public int GlobalMotionStyle=1, GlobalMotionSpeed=100;
        public bool AppLaunchAnimation=true;
        public int AppLaunchStyle=3,AppLaunchScale=100;
        public bool RandomThemeOnLogin=false;
        public string ThemeLoginKey="";
        public List<int> ThemeShuffle=new List<int>();
        public int LastLoginTheme=-1;
        public string Accent="#2562D6", ParticleColor="#98DFFF";
        public bool EffectsEnabled=false;
        public int Density=52, Speed=55, FxOpacity=73; public int PerformanceMode=PerformancePolicy.Smart;
        // Keep individual switches independent of the global quality setting.
        public int FxMask=(int)(Fx.Stars|Fx.Dock|Fx.Shine|Fx.Sky);
        public Dictionary<string,int> Strengths=new Dictionary<string,int>();
        public int Display=-1;
        public WidgetSettings Widgets=new WidgetSettings();
        public bool Has(Fx key){return (FxMask&(int)key)!=0;}
        public int Strength(Fx key){
            int v;return Strengths!=null&&Strengths.TryGetValue(key.ToString(),out v)?Math.Max(0,Math.Min(v,100)):70;
        }
        public bool PinsSet=false, Dock=true, AutoSync=true, HideOnLaunch=true, CleanDesktop=false, HotKey=true, StartedClean=false;
        public bool DockLabels=true, AudioBars=false, AudioCycle=true, AudioTrueSpectrum=false;
        public bool IslandEnabled=false, IslandMedia=true;
        public bool IslandCpu=true, IslandRam=true, IslandGpu=true, IslandTemperature=true;
        public bool IslandNetwork=true, IslandBattery=true;
        public int IslandSide=0, IslandExpandMode=0, IslandScale=0;
        public bool AutoUpdateCheck=true, UpdateCheckFailed=false;
        public long UpdateAttemptUtc,UpdateCheckedUtc;
        public string UpdateLatestVersion="",UpdateNotifiedVersion="";
        public int AudioStyle=0, AudioHeight=56, AudioWidth=96, AudioSensitivity=100;
        public int DockPlayStyle=4, DockPlayStrength=88;
        public int Size=1, Gap=18;
        public string Sort="分类";
        public List<DockFolder> DockFolders=new List<DockFolder>();
        public List<string> Pins=new List<string>(), Stars=new List<string>(), Hidden=new List<string>(), ExtraGames=new List<string>(), ExtraTools=new List<string>(), Manual=new List<string>(), Categories=new List<string>();
        public Dictionary<string,string> Groups=new Dictionary<string,string>(), Names=new Dictionary<string,string>();
        public Dictionary<string,long> Recent=new Dictionary<string,long>(), Added=new Dictionary<string,long>();
        public Prefs Clone() { return Json.Read<Prefs>(Json.Write(this)); }
        public void Update(Snapshot snapshot) {
            Schema=3;
            if(!PinsSet && snapshot.Entries.Count>0) {
                // Seed up to eight pins from distinct categories. Keep every later user edit.
                var choices=snapshot.Entries.Where(e=>e.Visible(this)&&!e.Game(this)
                        &&e.Group(this)!=Xingyu.Groups.System&&e.Group(this)!=Xingyu.Groups.Device)
                    .OrderByDescending(x=>x.Date).ToList();
                var firstByCategory=choices.GroupBy(x=>x.Group(this)).Select(g=>g.First());
                foreach(Entry e in firstByCategory.Concat(choices)){
                    if(Pins.Count>=8)break;
                    if(!Pins.Contains(e.Id))Pins.Add(e.Id);
                }
                PinsSet=true;
            }
            bool initial=Added.Count==0;
            long now=DateTime.Now.Ticks;
            foreach(Entry e in snapshot.Entries) if(!Added.ContainsKey(e.Id)) Added[e.Id]=initial?e.Date:now;
        }
        public long AddedAt(Entry e) {long val; return Added.TryGetValue(e.Id,out val)?val:e.Date;}
    }
    static class Json {
        static JavaScriptSerializer Serializer() { return new JavaScriptSerializer {MaxJsonLength=12*1024*1024,RecursionLimit=30}; }
        public static T Read<T>(string text) {return Serializer().Deserialize<T>(text);}
        public static string Write(object o) { return Serializer().Serialize(o); }
    }
    static partial class Files {
        public const string Brand="星屿桌面", Version="2.0.0";
        public static readonly string Local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        public static readonly string Desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        public static readonly string InstallDir=Path.Combine(Local,"Programs","XingyuDesk");
        public static readonly string AppExe=Path.Combine(InstallDir,Brand+".exe");
        public static readonly string Self=Assembly.GetExecutingAssembly().Location;
        public static readonly string StartLink=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),Brand+".lnk");
        public static readonly string AutoLink=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),Brand+".lnk");
        public static string Data=Path.Combine(Local,"XingyuDesk");
        public static string Config {get{return Path.Combine(Data,"preferences.json");}}
        public static string Cache {get{return Path.Combine(Data,"library.json");}}
        public static void Write(string file,string value,bool backup) {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file)));
            string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            File.WriteAllText(tmp,value,new UTF8Encoding(false));
            if(File.Exists(file))File.Replace(tmp,file,backup?file+".bak":null,true);
            else File.Move(tmp,file);
        }
        public static string Expand(string f) {return Environment.ExpandEnvironmentVariables((f??"").Trim().Trim('"')).Replace('/','\\');}
        public static bool LocalPath(string path) { return !String.IsNullOrWhiteSpace(path)&&path.Length>2&&Char.IsLetter(path[0])&&path[1]==':'&&(path[2]=='\\'||path[2]=='/'); }
        public static string Norm(string f) {
            if(String.IsNullOrWhiteSpace(f))return "";
            try{return Path.GetFullPath(Expand(f)).TrimEnd('\\').ToLowerInvariant();}catch{return "";}
        }
        public static bool Under(string path,string root) {
            string a=Norm(path),b=Norm(root);return b!=""&&(a==b||a.StartsWith(b+"\\",StringComparison.Ordinal));
        }
        public static string[] List(string path,string mask) {try{return Directory.GetFiles(path,mask);}catch{return new string[0];}}
        public static string[] Dirs(string path) {try{return Directory.GetDirectories(path).Where(x=>SafeDir(x)).ToArray();}catch{return new string[0];}}
        public static bool SafeDir(string f) {try{return (File.GetAttributes(f)&(FileAttributes.ReparsePoint|FileAttributes.Hidden|FileAttributes.System))==0;}catch{return false;}}
        public static long Birth(string path){try{return File.GetCreationTime(path).Ticks;}catch{return 0;}}
        public static string Read(string path,int max) {try{if(new FileInfo(path).Length<=max)using(var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var r=new StreamReader(fs,Encoding.UTF8,true))return r.ReadToEnd();}catch{}return "";}
        public static string Val(RegistryKey k,string name){try{return Convert.ToString(k.GetValue(name,""));}catch{return "";}}
        public static void Release(object o) {if(o!=null && Marshal.IsComObject(o))try{Marshal.ReleaseComObject(o);}catch{}}
        public static string ExeFromIcon(string val) {
            if(String.IsNullOrWhiteSpace(val))return "";
            string hold=Regex.Replace(val.Trim(),@",\s*-?\d+\s*$","");
            return Expand(hold);
        }
        public static string ExeInCommand(string s) {
            Match match=Regex.Match(s??"","^\\s*\"?([A-Za-z]:\\\\.*?\\.exe)(?:\"|\\s|$)",RegexOptions.IgnoreCase);
            return match.Success?Expand(match.Groups[1].Value):"";
        }
    }
    static class TextKey {
        static readonly int[] Cut = {1601,1637,1833,2078,2274,2302,2433,2594,2787,3106,3212,3472,3635,3722,3730,3858,4027,4086,4390,4558,4684,4925,5249,5590};
        static readonly string Keys="ABCDEFGHJKLMNOPQRSTWXYZ";
        public static string Initials(string name) {
            StringBuilder sb=new StringBuilder();
            try{Encoding gb=Encoding.GetEncoding(936);
                foreach(char ch in name) {
                    if(ch<128){if(Char.IsLetterOrDigit(ch))sb.Append(ch);continue;}
                    if(ch=='重'){sb.Append('C');continue;}
                    // 浏 is outside the phonetic ranges in the GB2312 table.
                    if(ch=='浏'){sb.Append('L');continue;}
                    byte[] bytes=gb.GetBytes(ch.ToString()); if(bytes.Length!=2)continue;
                    int v=(bytes[0]-160)*100+bytes[1]-160;
                    for(int i=0;i<Keys.Length;i++)if(v>=Cut[i]&&v<Cut[i+1]){sb.Append(Keys[i]);break;}
                }
            }catch{}
            return sb.ToString().ToLowerInvariant();
        }
        public static string Clean(string s){return Regex.Replace((s??"").ToLowerInvariant(),@"[\s_.\-・·®™\(\)（）/\\]+","");}
        public static string CleanName(string raw) {
            string n=Regex.Replace((raw??"").Trim(),@"(?i)(\.exe)?(?:\s*[-–—]\s*(?:快捷方式|shortcut)(?:\s*\(\d+\))?)$","");
            n=Regex.Replace(n,@"(?i)\.exe$| (?:版本|version)\s*[\d\.\+]+$","");
            return n.Trim();
        }
        public static string Alias(string name) {
            switch(name) {
                case "微信":return "wx weixin wechat";
                case "QQ":return "tencent qq 腾讯";
                case "哔哩哔哩":return "bilibili blbl b站 bz";
                case "酷狗音乐":return "kg kgmusic kugou 酷狗 kugouyinyue";
                case "百度网盘":return "baidu baiduwangpan baidunetdisk bdwp";
                case "迅雷":return "xunlei thunder xl";
                case "迅雷影音":return "xunleiyingyin xmp xlyy";
                case "直播伴侣":return "zhibobanlv douyin zbbl 抖音";
                case "豆包":return "doubao db";
                case "夸克":return "quark kuake kk";
                case "Google Chrome":return "google chrome 浏览器 谷歌 guge gg llq";
                case "Chrome": return "浏览器 llq";
                case "Microsoft Edge":return "edge 微软 浏览器 llq";
                case "ChatGPT":return "chatgpt openai codex gpt 人工智能";
                case "Telegram":return "电报 tg db";
                case "UU加速器":return "网易 uu jiasuqi jsq";
                case "Steam":return "蒸汽 平台 st";
                case "WeGame":return "腾讯游戏 wg tgp";
                case "图吧工具箱":return "tuba tb gjx";
                case "Wallpaper Engine":return "壁纸引擎 wallpaper bz bz yq";
                case "Lossless Scaling":return "小黄鸭 无损缩放 xhy";
                case "文件资源管理器":return "explorer wj zyglq 我的电脑";
                case "记事本":return "notepad jsb jishiben";
                case "画图":return "paint huatu";
                case "截图工具":return "snipping tool jietu jt";
                case "计算器":return "calc calculator jisuanqi jsq";
                case "设置":return "settings shezhi sz";
                default:return "";
            }
        }
    }
    static class Groups {
        public const string Game="游戏",Play="游戏工具",Web="网络浏览",Chat="社交通讯",Media="影音娱乐",Work="办公创作",Cloud="下载存储",Development="开发工具",Device="硬件设备",System="系统工具",Other="其他应用";
        public static readonly string[] All={Chat,Web,Media,Work,Cloud,Play,Device,Development,System,Other,Game};
        public static bool Match(string s,string rx) {return Regex.IsMatch(s??"",rx,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);}
        public static string Classify(string name,string file,string context,bool isGame) {
            string s=name+" "+Path.GetFileNameWithoutExtension(file??"");
            if(Match(s,@"^steam(?: client)?(?: bootstrapper)?\s+steam$|^wegame|^tgp\s|^rockstar games launcher|^battle\.net|^blizzard battle|^uplay|^ubisoft game launcher|^epicgameslauncher|^galaxyclient|^game pass\b|^playnite\b|^ea desktop|^ea app|^米哈游启动器|^拳头客户端|^腾讯先锋|^雷神加速|^网易云游戏|^网易游戏启动器|^游戏助手|^tencent wegame|^hoyoplay|^WeGameLauncher|^网易游戏平台|^雷蛇雷云|^小黑盒|^游戏加加|^Nexus Mods|^mod organizer|^vortex\s+vortex$|^steamvr\b"))return Play;
            if(Match(s,@"网盘|云盘|下载器|网盘同步|google drive|onedrive|Dropbox|file transfer|\bcloud disk|^夸克网盘|^115浏览器|下载工具|云存储|云同步|文件同步"))return Cloud;
            if(Match(s,@"notepad\+\+|^visual studio code|^source ?tree|^rider\b|^webstorm\b|^datagrip\b|^devenv\b|^Navicat\b|^PostgreSQL\b|^IntelliJ|^dev-c\+\+|^Eclipse\b|^HBuilder|^微信开发者工具|^微信web开发者|^flutter\b|^rustup\b|^goLand\b|^anaconda|^miniconda|^jupyter|^Android SDK|^Trae\b|^windsurf\b|^dbeaver\b|^OpenSSH\b|^Xshell\b|^MobaXterm\b|^FinalShell\b"))return Development;
            if(Match(s,@"^obs studio|^obs64|^哔哩哔哩直播|^steam streaming|^微信视频号直播|^腾讯视频|^酷我音乐|^酷狗直播|^spotify|^youtube music|^QQ音乐|^哔哩哔哩音频"))return Media;
            if(Match(s,@"^网易有道|^foxit|^office\b|^outlook\b|^Thunderbird|^腾讯文档|^excel\b|^microsoft 365|^affinity |^达芬奇|^Premiere |^剪映|^画世界|^幕布 |^金山文档|^LibreOffice|^ToDesk\s|^flowus|^wps |^为知笔记|^有道云笔记|^draw\.io|^autocad|^solidworks|^blender|^inkscape|^adobe\b|^Wondershare|^Photoshop|^clip studio|^inDesign|^DaVinci|^CapCut|^豆包|^ChatGPT|^Kimi\b|^DeepSeek|^Gemini\b|^Claude\b|^智谱清言|^腾讯元宝|^ollama|^LM Studio|^Cherry Studio|^AnythingLLM|^谷歌翻译|^星火助手"))return Work;
            if(Match(s,@"^微信输入法|^搜狗输入法|^百度输入法|^QQ输入法|^微软输入法|^火绒|^腾讯电脑管家|^360安全|^鲁大师|^向日葵|^RustDesk|^AnyDesk|^TeamViewer|^Parsec\b|^RaiDrive|^快压|^PEAZIP|^spacesniffer|^geek uninstaller|^dism\+\+|^utools\b|^listary\b|^powertoys\b|^Windows Terminal Preview\b|^系统设置|^revo |^everything\b|^screen\+|^windirstat|^wiztree|^snipaste|^pixpin"))return System;
            if(Match(s,@"browser|浏览器|^firefox\b|^Vivaldi|^tor browser|^Arc\b|^proxy|^客户端代理|^网络代理|^wireguard\b|^clash|^tailscale|^Proxifier"))return Web;
            if (Match(s,@"wallpaper\s*engine|壁纸引擎|translucenttb|rainmeter|lively wallpaper|天选姬|桌面美化|桌面整理|fences|小组件"))return System;
            if (Match(s,@"^steam(?:\.exe)?(?:\s+steam)?$|^wegame(\s+wegame)?$|^epic games launcher|^gog galaxy|^ubisoft connect|^battle\.net|^战网|^ea app|^ea desktop|^ea launcher|^xbox( |$)|^game bar|^riot client|^origin |^tap(tap)?( |$)|^taptap|^网易游戏平台|^米哈游启动器|^hoyoplay|加速器|lossless\s*scaling|watt toolkit|steam\+\+|小黑盒|手柄助手|雷电模拟器|mumu模拟器|蓝叠|mod管理|cheat engine|^wegame游戏平台|^腾讯游戏平台|^腾讯手游助手|^网易大神|^游戏中心"))return Play;
            if(isGame||Match(s,@"solitaire|微软纸牌|minecraft|roblox|原神|崩坏|绝区零|鸣潮|明日方舟|逆战|无畏契约|穿越火线|英雄联盟|地下城与勇士|守望先锋|魔兽世界|王者荣耀|第五人格|三角洲行动|暗区突围|和平精英|永劫无间|炉石传说|最终幻想|战地[0-9]|forza|genshin impact|valorant|star rail|wuthering waves|honkai|counter.strike|\bdota 2\b|fortnite|league of legends|\.io game\b|^地平线[45]|^我的世界|^饥荒|^炉石|^梦幻西游"))return Game;
            if(Match(s,@"chatgpt|openai|claude|豆包|deepseek|通义|kimi|copilot|元宝|文心|excel|onenote|powerpoint|word\b|wps|typora|obsidian|notion|notepad|记事本|便笺|to do|todoist|日历|绘图|画图|截图|snip|screen sketch|office|outlook|邮件|日记|笔记|计算器|calculator|^adobe|figma|photoshop|illustrator|canva|剪映|davinci|blender|krita|inkscape|gimp|pdf|福昕|钉钉文档|^quicker|剪贴板|^录音机|相机|photos\b|照片|绘画|翻译|文档|^提示$"))return Work;
            if(Match(s,@"chrome|chromium|msedge|microsoft edge|firefox|brave|opera|vivaldi|浏览器|夸克|quark|waterfox|safari|arc browser|clash|v2ray|surfboard|sing.box|nekoray|proxifier|^tor browser|^edge |vpn\b"))return Web;
            if(Match(s,@"微信|weixin|wechat|(^|\s)qq(\s|$)|^qqnt|^tim |telegram|discord|钉钉|企业微信|飞书|lark|slack|teams|whatsapp|signal |skype|腾讯会议|zoom |kook|^yy语音|^line |微博|钉钉|旺旺|^family |messenger|talk|陌陌"))return Chat;
            if(Match(s,@"哔哩|bilibili|酷狗|kugou|音乐|音频播放器|网易云音乐|qqmusic|spotify|抖音|kugou wave|直播|影音|视频|媒体播放|vlc|mpv|potplayer|爱奇艺|优酷|netflix|youtube|播放器|music|movie|电视|foobar|^obs |obs studio|录屏|handbrake|xmpstart|芒果tv|喜马拉雅|剪辑|^itunes|^动漫"))return Media;
            if(Match(s,@"网盘|百度云|企业云盘|阿里云盘|云盘|下载|迅雷|thunder|bitcomet|bittorrent|qbittorrent|utorrent|motrix|aria2|onedrive|dropbox|百度同步|filezilla|坚果云|internet download manager|^idm |syncthing|磁力|阿里云盘|google drive|夸克网盘"))return Cloud;
            if(Match(s,@"visual studio|^code |vs code|vscode|^cursor |sublime|^git\b|github|gitkraken|python|idle |node\.js|android studio|jetbrains|docker|postman|pycharm|intellij|eclipse|webstorm|powershell|shell\b|终端|terminal|命令提示符|command prompt|ubuntu|wsl|unity hub|notepad\+\+|java |dev home|\.net |rustrover|mysql|dbeaver|编程|^vim |^cmake|^codex |xcode|windows sdk"))return Development;
            if(Match(s,@"nvidia|intel|英特尔|amd software|radeon|asus|华硕|armoury|aura |rog |mouse|键盘|鼠标|图吧工具箱|硬件|显卡|驱动|realtek|logitech|罗技|razer|达尔优|dareu|oppo|glidex|手机连接|互联|屏幕专家|screen\+|g.menu|edifier|fxsound|dolby|dts audio|tempo\s*hub|iot[ _-]manager|锐龙|geforce|msi afterburner|cpu.z|gpu.z|aida64|hwinfo|hdr 校准|音效|音响|audio console|耳机|灯光|蓝牙|打印机|打印|^控制中心|^声卡"))return Device;
            if(Match(s,@"bandizip|zip|rar|解压|压缩|7z|everything|powertoys|远程|windows|电脑管家|清理|管理器|查看器|任务计划|备份|字符映射|时钟|闹钟|天气|工具箱|屏幕键盘|放大镜|防火墙|磁盘|微软商店|microsoft store|设置|控制面板|文件资源|注册表|运行$|录制器|优化|系统|帮助|反馈中心|安全中心|助手|还原|日程|时间|存储空间|^服务\b|monitor|清单|^相机 |recycle bin|^画笔 |^配置|安装程序|quick assist|^语音访问|实时字幕|^讲述人|^单击以执行|^power automate|^远程桌面连接|^windows 工具|^事件|^映射|^高级安全|^组件服务|管理 |^设备|^可靠性|^入门|^性能|^任务|^资源|^步骤|^录音机|^恢复|^安全|explorer|^个性化|^证书|odbc|iscsi|^服务 |^任务栏|^桌面|^内存|^映像|^磁盘|^dism|^run |^打印|^计算机|^本地|^查看|^录制|^defender|控制台"))return System;
            if(Match(context,@"(?:^|\\)(games?|wegameapps|steamapps\\common|xboxgames|epic games|游戏|单机游戏)(?:\\|$)"))return Game;
            return Other;
        }
    }
}
