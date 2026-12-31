using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Diagnostics;

namespace Xingyu {
    // Only the desktop view's FWF_NOICONS bit is changed. No files or positions are moved.
    static class DesktopView {
        [ComImport,Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"),InterfaceType(ComInterfaceType.InterfaceIsDual)]
        interface IShellWindows {
            void getCount(); void Item(); void NewEnum(); void Register(); void RegisterPending(); void Revoke(); void OnNavigate(); void OnActivated();
            [PreserveSig]int FindWindowSW([In,MarshalAs(UnmanagedType.Struct)]ref object loc,[In,MarshalAs(UnmanagedType.Struct)]ref object empty,int cls,out int hwnd,int opts,[MarshalAs(UnmanagedType.IDispatch)]out object disp);
        }
        [ComImport,Guid("6D5140C1-7436-11CE-8034-00AA006009FA"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IServiceProvider {
            [PreserveSig]int QueryService(ref Guid sid,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out IShellBrowser sb);
        }
        [ComImport,Guid("000214E2-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellBrowser {
            void GetWindow();void ContextSensitiveHelp();void InsertMenusSB();void SetMenuSB();void RemoveMenusSB();void SetStatusTextSB();
            void EnableModelessSB();void TranslateAcceleratorSB();void BrowseObject();void GetViewStateStream();void GetControlWindow();void SendControlMsg();
            [PreserveSig]int QueryActiveShellView([MarshalAs(UnmanagedType.IUnknown)]out object view);
        }
        [ComImport,Guid("1AF3A467-214F-4298-908E-06B03E0B39F9"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFolderView2 {
            void GetCurrentViewMode();void SetCurrentViewMode();void GetFolder();void Item();void ItemCount();void Items();void GetSelectionMarkedItem();
            void GetFocusedItem();void GetItemPosition();void GetSpacing();void GetDefaultSpacing();void GetAutoArrange();void SelectItem();void SelectAndPositionItems();
            void SetGroupBy();void GetGroupBy();void SetViewProperty();void GetViewProperty();void SetTileViewProperties();void SetExtendedTileViewProperties();void SetText();
            [PreserveSig]int SetCurrentFolderFlags(uint mask,uint flags);
            [PreserveSig]int GetCurrentFolderFlags(out uint flags);
        }
        [StructLayout(LayoutKind.Sequential,Size=64)]struct ShellState {public uint flags;}
        [DllImport("shell32.dll")]static extern void SHGetSetSettings(ref ShellState state,uint mask,[MarshalAs(UnmanagedType.Bool)]bool set);
        // SHELLSTATE.fHideIcons is bit 12. Only read the fallback setting. The live
        // folder view and the lease own temporary changes, including during logout.
        static bool Saved() {ShellState st=new ShellState();SHGetSetSettings(ref st,0x4000,false);return (st.flags&0x1000)!=0;}
        static uint Flags(bool? hide) {
            object o=null,dispatch=null,view=null;
            IShellBrowser browser=null;
            try{
                o=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")));
                var windows=(IShellWindows)o;
                object loc=0,empty=null;int hwnd=0;
                int hr=windows.FindWindowSW(ref loc,ref empty,8,out hwnd,1,out dispatch);
                if(hr!=0||dispatch==null||hwnd==0)throw new InvalidOperationException("未找到 Windows 桌面视图。");
                var provider=(IServiceProvider)dispatch;
                var sid=new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837");
                var iid=typeof(IShellBrowser).GUID;
                Marshal.ThrowExceptionForHR(provider.QueryService(ref sid,ref iid,out browser));
                Marshal.ThrowExceptionForHR(browser.QueryActiveShellView(out view));
                var folder=(IFolderView2)view;
                uint flags;
                Marshal.ThrowExceptionForHR(folder.GetCurrentFolderFlags(out flags));
                if(hide.HasValue&&((flags&0x1000)!=0)!=hide.Value){
                    Marshal.ThrowExceptionForHR(folder.SetCurrentFolderFlags(0x1000,hide.Value?0x1000u:0u));
                    Marshal.ThrowExceptionForHR(folder.GetCurrentFolderFlags(out flags));
                }
                return flags;
            }finally{Files.Release(view);Files.Release(browser);Files.Release(dispatch);Files.Release(o);}
        }
        public static bool TryHidden(out bool value){
            try{value=(Flags(null)&0x1000)!=0;return true;}catch{value=false;return false;}
        }
        public static bool Hidden() {try{return (Flags(null)&0x1000)!=0;}catch{return Saved();}}
        public static bool Set(bool hide) {try{return ((Flags(hide)&0x1000)!=0)==hide;}catch(Exception ex){Files.Log("桌面图标",ex);return false;}}
        public static string Status() {
            try{return "flags=0x"+Flags(null).ToString("X")+" hidden="+Hidden()+" persistent="+Saved();}
            catch(Exception ex){return "shell error="+ex.Message+" persistent="+Saved();}
        }
    }
    static class Startup {
        public static bool Enabled {get{return Mode!=LoginMode.Off;}}
        public static LoginMode Mode {
            get {
                try{if(new LoginTask().Enabled)return LoginMode.Priority;}
                catch(Exception e){Files.Log("读取优先启动",e);}
                return LinkMode(Files.AutoLink);
            }
        }
        internal static LoginMode LinkMode(string link){
            if(!LinkEnabled(link))return LoginMode.Off;
            try{return Arguments(link)=="--tray --priority-start"?LoginMode.Priority:LoginMode.Normal;}
            catch{return LoginMode.Normal;}
        }
        public static bool PriorityByShortcut {get{return LinkMode(Files.AutoLink)==LoginMode.Priority;}}
        static bool LinkEnabled(string link){
            if(!OurTarget(link))return false;
            try{
                var val=Registry.GetValue(@"HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder",Path.GetFileName(link),null) as byte[];
                if(val!=null&&val.Length>0&&(val[0]==3||val[0]==7))return false;
            }catch{}
            return true;
        }
        public static string Target(string path){
            if(!File.Exists(path))return "";
            dynamic ws=null,shortcut=null;
            try {
                ws=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                shortcut=ws.CreateShortcut(path);
                return Convert.ToString(shortcut.TargetPath);
            }finally{Files.Release((object)shortcut);Files.Release((object)ws);}
        }
        internal static string Arguments(string path){
            if(!File.Exists(path))return "";
            dynamic ws=null,shortcut=null;
            try{
                ws=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                shortcut=ws.CreateShortcut(path);
                return Convert.ToString(shortcut.Arguments);
            }finally{Files.Release((object)shortcut);Files.Release((object)ws);}
        }
        static bool OurTarget(string path){
            try{
                var target=Target(path);
                return String.Equals(target,Files.Self,StringComparison.OrdinalIgnoreCase)||String.Equals(target,Files.AppExe,StringComparison.OrdinalIgnoreCase);
            }catch{return false;}
        }
        static void Shortcut(string path,string exe,string args) {
            if(File.Exists(path)&&!String.Equals(Target(path),exe,StringComparison.OrdinalIgnoreCase))throw new IOException("该位置已有同名快捷方式，已保留原文件。");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            dynamic ws=null,shortcut=null;
            try {
                ws=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                shortcut=ws.CreateShortcut(path);
                if(File.Exists(path)&&String.Equals(Convert.ToString(shortcut.TargetPath),exe,StringComparison.OrdinalIgnoreCase)
                    &&Convert.ToString(shortcut.Arguments)==args)return;
                shortcut.TargetPath=exe;
                shortcut.Arguments=args;
                shortcut.WorkingDirectory=Path.GetDirectoryName(exe);
                shortcut.Description="打开星屿桌面，搜索本机软件和游戏";
                shortcut.IconLocation=exe+",0";
                shortcut.Save();
            }finally{Files.Release((object)shortcut);Files.Release((object)ws);}
        }
        public static void Enable(bool on){SetMode(on&&Mode==LoginMode.Priority?LoginMode.Priority:on?LoginMode.Normal:LoginMode.Off);}
        public static void SetMode(LoginMode mode){Configure(mode,new LoginTask(),Files.AutoLink);}
        internal static void Configure(LoginMode mode,ILoginTask task,string link){
            // Verify the new launch method before removing the old one.
            if(mode==LoginMode.Priority){
                bool active=task.Enabled;
                try{task.Set(true);}
                catch(LoginTaskRegistrationDenied e){
                    if(active||task.Enabled)throw;
                    bool existed=OurTarget(link);
                    string old=existed?Arguments(link):"";
                    string exe=existed?Target(link):Files.Self;
                    try{
                        Shortcut(link,exe,"--tray --priority-start");
                        if(LinkMode(link)!=LoginMode.Priority)throw new IOException("请在 Windows 启动应用中允许星屿桌面，再选择优先启动。");
                    }catch{
                        if(existed&&OurTarget(link))Shortcut(link,exe,old);
                        else if(!existed&&OurTarget(link))File.Delete(link);
                        throw;
                    }
                    Files.Log("优先启动采用当前用户快捷方式兼容模式",e);
                    return;
                }
                try{if(OurTarget(link))File.Delete(link);}
                catch{if(!active)task.Set(false);throw;}
                return;
            }
            if(mode==LoginMode.Normal){
                bool existed=OurTarget(link);
                string old=existed?Arguments(link):"";
                string exe=existed?Target(link):Files.Self;
                Shortcut(link,exe,"--tray");
                try{
                    if(!LinkEnabled(link))throw new IOException("请在 Windows 启动应用中允许星屿桌面，再切换到普通启动。");
                    task.Set(false);
                }catch{
                    if(existed&&OurTarget(link))Shortcut(link,exe,old);
                    else if(!existed&&OurTarget(link))File.Delete(link);
                    throw;
                }
                return;
            }
            task.Set(false);
            if(OurTarget(link))File.Delete(link);
        }
        public static void StartMenu(){Shortcut(Files.StartLink,Files.AppExe,"");}
        public static void RemoveOurMenu(){
            if(File.Exists(Files.StartLink)&&String.Equals(Target(Files.StartLink),Files.AppExe,StringComparison.OrdinalIgnoreCase))File.Delete(Files.StartLink);
        }
    }
}
