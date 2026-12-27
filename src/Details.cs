using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Win32;
namespace Xingyu {
    static class Management {
        static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
        public static string Id(Package p){
            if(p==null||String.IsNullOrWhiteSpace(p.Key))return "";
            return p.Kind+"|"+(p.CurrentUser?"CU":"LM")+"|"+(p.Bit32?"32":"64")+"|"+p.Key;
        }
        static T Only<T>(System.Collections.Generic.IEnumerable<T> choices) where T:class {
            var a=choices.Take(2).ToArray();return a.Length==1?a[0]:null;
        }
        public static Package Locate(Snapshot data,Package original){
            string id=Id(original);if(id=="")return null;
            return Only(data.Installed.Where(p=>Same(Id(p),id)&&Same(p.Name,original.Name)&&Same(p.Version,original.Version)
                &&Same(p.Publisher,original.Publisher)&&Same(Files.Norm(p.Folder),Files.Norm(original.Folder))));
        }
        static bool ExactFile(Package p,Entry e){
            return Files.LocalPath(p.Icon)&&Same(Files.Norm(p.Icon),Files.Norm(e.Exe));
        }
        static bool AppFolder(string folder){
            if(!Files.LocalPath(folder)||Files.Norm(folder).Length<=4)return false;
            string path=Files.Norm(folder);
            foreach(var special in new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86,
                Environment.SpecialFolder.Windows,Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolder.UserProfile,
                Environment.SpecialFolder.CommonApplicationData,Environment.SpecialFolder.ApplicationData,Environment.SpecialFolder.DesktopDirectory})
                if(Same(path,Files.Norm(Environment.GetFolderPath(special))))return false;
            return !Regex.IsMatch(path,@"(?i)^[a-z]:\\(?:apps|games|software|programs|program files(?: \(x86\))?|软件|游戏)$");
        }
        public static Package Find(Snapshot data,Entry e) {
            if(e==null||String.IsNullOrWhiteSpace(e.Id))return null;
            if(e.Id.StartsWith("steam:")&&Regex.IsMatch(e.Id,@"^steam:\d{1,12}$"))
                return Only(data.Installed.Where(p=>p.Kind=="Steam"&&p.Key=="Steam App "+e.Id.Substring(6)));
            if(e.Id.StartsWith("store:")&&Catalog.AppId(e.Link)&&e.Id=="store:"+e.Link.ToLowerInvariant())
                return Only(data.Installed.Where(p=>p.Kind=="商店应用"&&Same(p.Key,e.Link)));
            if(!Files.LocalPath(e.Exe)||!Same(e.Id,"exe:"+Files.Norm(e.Exe)))return null;
            var candidates=data.Installed.Where(p=>!p.Component&&p.Kind=="桌面软件"&&!String.IsNullOrWhiteSpace(p.Key)).ToArray();
            // A file or registry product ID must agree with the installation path.
            // A shared display name is never an identity, even when it occurs only once.
            var pathMatches=candidates.Where(p=>Files.LocalPath(p.Folder)&&Files.Under(e.Exe,p.Folder)).ToArray();
            if(!String.IsNullOrEmpty(e.ProductId)){
                return Only(pathMatches.Where(p=>Same(Id(p),e.ProductId)&&AppFolder(p.Folder)));
            }
            var byIcon=candidates.Where(p=>ExactFile(p,e)&&(!Files.LocalPath(p.Folder)||Files.Under(e.Exe,p.Folder))).ToArray();
            if(byIcon.Length>0)return Only(byIcon);
            var byFolder=pathMatches.Where(p=>Same(Files.Norm(p.Folder),Files.Norm(Path.GetDirectoryName(e.Exe)))||
                Same(Files.Norm(p.Folder),Files.Norm(e.Folder))).ToArray();
            if(byFolder.Length!=1||!AppFolder(byFolder[0].Folder))return null;
            var match=byFolder[0];
            return Same(TextKey.CleanName(match.Name),e.Name)||Same(TextKey.CleanName(match.Name),Path.GetFileNameWithoutExtension(e.Exe))?match:null;
        }
        public static Entry EntryFor(Snapshot data,Package p){
            if(p==null)return null;
            return Only(data.Entries.Where(item=>Find(data,item)==p));
        }
        static bool RegistryAgrees(RegistryKey k,Package p){
            if(!Same(Files.Val(k,"DisplayName").Trim(),p.Name)||!Same(Files.Val(k,"DisplayVersion"),p.Version)||
                !Same(Files.Val(k,"Publisher"),p.Publisher)||Files.Val(k,"SystemComponent")=="1"||Files.Val(k,"NoRemove")=="1")return false;
            string dir=Files.Expand(Files.Val(k,"InstallLocation")).TrimEnd('\\');
            if(Files.LocalPath(dir)&&!Same(Files.Norm(dir),Files.Norm(p.Folder)))return false;
            if(!String.IsNullOrWhiteSpace(p.Icon)&&!Same(Files.Norm(Files.ExeFromIcon(Files.Val(k,"DisplayIcon"))),Files.Norm(p.Icon)))return false;
            return true;
        }
        public static string StorePage(Package p) {
            if(p==null||p.Kind!="商店应用"||!Catalog.AppId(p.Key))return "";
            return "ms-settings:appsfeatures-app?"+p.Key.Split('!')[0];
        }
        // Never execute a raw uninstall command. Re-read the chosen package and allow only
        // a bare, in-folder vendor uninstaller, a verified MSI product code or a Steam app ID.
        // Only reached after a specific button press and a second confirmation.
        public static ProcessStartInfo Removal(Package p) {
            try{
                if(p==null||p.Component||p.Kind=="商店应用"||p.Key==""||p.Key.Contains("\\")||p.Key.Contains("/"))return null;
                using(var root=RegistryKey.OpenBaseKey(p.CurrentUser?RegistryHive.CurrentUser:RegistryHive.LocalMachine,p.Bit32?RegistryView.Registry32:RegistryView.Registry64))
                using(var k=root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\"+p.Key)){
                    if(k==null||!RegistryAgrees(k,p))return null;
                    string command=Files.Val(k,"UninstallString").Trim();
                    if(p.Kind=="Steam"&&Regex.IsMatch(p.Key,@"^Steam App \d{1,12}$")) {
                        string uri="steam://uninstall/"+p.Key.Substring(10);
                        return command.EndsWith(" "+uri,StringComparison.OrdinalIgnoreCase)?new ProcessStartInfo(uri){UseShellExecute=true}:null;
                    }
                    if(p.Msi&&Files.Val(k,"WindowsInstaller")=="1"&&Regex.IsMatch(p.Key,@"^\{[a-fA-F0-9]{8}-(?:[a-fA-F0-9]{4}-){3}[a-fA-F0-9]{12}\}$")&&command.IndexOf(p.Key,StringComparison.OrdinalIgnoreCase)>=0){
                        string host=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"msiexec.exe");
                        return new ProcessStartInfo(host,"/x "+p.Key+" /norestart"){UseShellExecute=true};
                    }
                    string target=Files.ExeInCommand(command);
                    if(!Files.LocalPath(target)||!File.Exists(target)||!AppFolder(p.Folder)||!Files.Under(target,p.Folder)||Files.Under(target,Environment.GetFolderPath(Environment.SpecialFolder.Windows))||Files.Under(target,Path.GetTempPath()))return null;
                    if(!(Same(command,target)||Same(command,"\""+target+"\"")))return null;
                    if(!Regex.IsMatch(Path.GetFileName(target),@"^(?:[\p{L}0-9 _\-.]{0,58})?(?:unins[0-9]{0,3}|uninst|uninstall(?:er|_complete)?|卸载[\p{L}0-9 _\-\.]{0,58})\.exe$",RegexOptions.IgnoreCase))return null;
                    return new ProcessStartInfo(target){WorkingDirectory=Path.GetDirectoryName(target),UseShellExecute=true};
                }
            }catch{return null;}
        }
    }
    sealed partial class Library {
        Package viewedPackage;
        Entry viewedEntry;
        string returnPage="首页";
        public void Details(Entry app,Package package) {
            if(page!="应用详情")returnPage=page;
            viewedEntry=app;viewedPackage=package;
            Navigate("应用详情");
        }
        void DetailsView(){
            Entry e=viewedEntry==null?null:hub.Data.Entries.FirstOrDefault(x=>x.Id==viewedEntry.Id);
            Package p=viewedPackage==null?Management.Find(hub.Data,e):Management.Locate(hub.Data,viewedPackage);
            TitleLine("应用详情","",SmallLink("返回",()=>Navigate(returnPage),UI.Back));
            if(e==null&&p==null){Empty("已不在本机列表中","应用可能已被移除，按 F5 可重新同步。",UI.Info);return;}
            string display=e==null?p.Name:e.Title(P);
            var panel=UI.Columns(77,-1,0);
            FrameworkElement badge=e==null?UI.Glyph(UI.Apps,36,UI.Blue):UI.AppIcon(e,51);
            UI.Place(panel,UI.Center(badge));
            var title=UI.T(display,21,UI.White,true);title.ToolTip=display;
            var text=UI.Col(title,UI.Margin(UI.T(e!=null?e.Group(P)+"   ·   "+e.Source:p.Kind,13,UI.Soft),0,6));
            text.VerticalAlignment=VerticalAlignment.Center;
            UI.Place(panel,UI.Margin(text,7,0,12),1);
            if(e!=null)UI.Place(panel,UI.Row(UI.LabelBtn(e.Pinned(P)?UI.Unpin:UI.Pin,e.Pinned(P)?"从启动栏移除":"固定到启动栏",()=>hub.Pin(e)),
                UI.Margin(UI.LabelBtn(UI.Launch,"打开",()=>hub.Launch(e),true),10)),2);
            var hero=UI.Box(panel,"#1F3456",15,17,"#394F78");
            content.Children.Add(hero);
            Section("本机信息");
            string folder=e!=null&&e.Folder!=""?e.Folder:p!=null?p.Folder:"";
            string actual=e!=null?e.Exe!=""?e.Exe:e.Link:folder;
            string version=p==null?"":p.Version;
            string org=p==null?"":p.Publisher;
            if(e!=null&&File.Exists(e.Exe))try{
                var info=FileVersionInfo.GetVersionInfo(e.Exe);
                if(version=="")version=info.ProductVersion??"";
                if(org=="")org=info.CompanyName??"";
            }catch{}
            string pathLabel=e!=null&&e.Id.StartsWith("store:")?"应用标识":e!=null?"启动目标":"安装位置";
            var sourceRow=actual==""?null:SettingRow(UI.Folder,pathLabel,actual,SmallLink("复制",delegate{try{Clipboard.SetText(actual);Toast("已复制");}catch{Toast("未能复制");}},UI.Edit));
            content.Children.Add(GroupPanel(
                SettingRow(UI.Info,"版本与发布者",(version==""?"未提供版本":version)+"   ·   "+(org==""?"未提供发布者":org),null),
                sourceRow,
                folder!=""&&Directory.Exists(folder)?SettingRow(UI.Folder,"程序文件夹",folder,SmallLink("打开位置",()=>hub.OpenFolder(folder),UI.External)):null,
                e!=null?SettingRow(UI.Clock,"上次从星屿打开",e.Last(P)>0?Ago(e.Last(P)):"尚无记录",null):null
            ));
            Section("安装管理");
            var remove=hub.Demo?null:Management.Removal(p);
            string dialog=Management.StorePage(p);
            var actions=UI.Row();
            if(dialog!="")actions.Children.Add(UI.Margin(UI.LabelBtn(UI.External,"应用高级选项",()=>OpenSystem(dialog)),0,0,10));
            actions.Children.Add(UI.LabelBtn(UI.External,"Windows 已安装的应用",()=>hub.Quick("已安装的应用")));
            if(remove!=null)actions.Children.Add(UI.Margin(UI.LabelBtn(UI.Delete,"卸载此程序",()=>ConfirmRemove(p)),10));
            content.Children.Add(actions);
            string note=remove!=null?"卸载前需要你确认。完成后，应用库会重新同步。":p==null?"没有对应的卸载记录。可在右键菜单中隐藏这个入口。":"请在 Windows 中管理此项。";
            content.Children.Add(UI.Margin(UI.T(note,12.5,UI.Soft),2,13));
        }
        void OpenSystem(string url){
            if(hub.Demo)return;
            try{using(var p=Process.Start(new ProcessStartInfo(url){UseShellExecute=true})){}}
            catch{hub.Quick("已安装的应用");}
        }
        void ConfirmRemove(Package p){
            if(hub.Demo||p==null)return;
            if(Management.Locate(hub.Data,p)==null){Toast("该安装项已变化，请重新同步。");return;}
            var plan=Management.Removal(p);
            if(plan==null){Toast("安装记录已变化，请重新同步后再试");return;}
            string target=p.Name+"\n"+p.Version+"  "+p.Publisher+"\n"+p.Folder+"\n"+p.Key+"\n"+plan.FileName;
            if(!Prompt.Confirm(this,"确认卸载","将启动下列程序的卸载流程，可能移除它的文件和本地数据。请先保存工作，并核对安装位置和产品标识。",target,"继续卸载",true))return;
            try{
                var current=Management.Removal(p);
                if(Management.Locate(hub.Data,p)==null||current==null||current.FileName!=plan.FileName||current.Arguments!=plan.Arguments){Toast("安装记录已变化，已取消");return;}
                using(var process=Process.Start(current)){}
                Toast("已交给卸载程序，应用库会自动复查");
            }catch{Toast("卸载已取消，或程序未能启动");}
        }
    }
}
