using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace Xingyu {
    static class BootTheme {
        [StructLayout(LayoutKind.Sequential)] struct Luid {public uint Low;public int High;}
        [StructLayout(LayoutKind.Sequential)] struct LsaString {public ushort Length,MaximumLength;public IntPtr Buffer;}
        // Only the leading fields are needed. We never dereference the account-name pointers.
        [StructLayout(LayoutKind.Sequential)] struct LogonData {
            public uint Size;
            public Luid LogonId;
            public LsaString UserName,Domain,AuthenticationPackage;
            public uint LogonType,Session;
            public IntPtr Sid;
            public long LogonTime;
        }
        [DllImport("advapi32.dll",SetLastError=true)] static extern bool GetTokenInformation(IntPtr token,int kind,IntPtr buffer,int length,out int needed);
        [DllImport("secur32.dll")] static extern uint LsaGetLogonSessionData(ref Luid id,out IntPtr data);
        [DllImport("secur32.dll")] static extern uint LsaFreeReturnBuffer(IntPtr data);
        // The Windows interactive logon session survives app relaunches and distinguishes
        // a new sign-in after both a full reboot and Fast Startup.
        internal static string CurrentLoginKey(){
            IntPtr buffer=IntPtr.Zero,data=IntPtr.Zero;
            try{
                using(var user=WindowsIdentity.GetCurrent()){
                    int length;GetTokenInformation(user.Token,10,IntPtr.Zero,0,out length);
                    if(length<16||length>4096)return "";
                    buffer=Marshal.AllocHGlobal(length);
                    if(!GetTokenInformation(user.Token,10,buffer,length,out length)||length<16)return "";
                    var auth=(Luid)Marshal.PtrToStructure(IntPtr.Add(buffer,8),typeof(Luid));
                    if(LsaGetLogonSessionData(ref auth,out data)!=0||data==IntPtr.Zero)return "";
                    int offset=Marshal.OffsetOf(typeof(LogonData),"LogonTime").ToInt32();
                    if(Marshal.ReadInt32(data)<offset+8)return "";
                    long stamp=Marshal.ReadInt64(data,offset);
                    if(stamp<=0)return "";
                    return stamp.ToString(CultureInfo.InvariantCulture)+":"+auth.High.ToString(CultureInfo.InvariantCulture)+":"+auth.Low.ToString(CultureInfo.InvariantCulture);
                }
            }catch{return "";}
            finally{if(data!=IntPtr.Zero)LsaFreeReturnBuffer(data);if(buffer!=IntPtr.Zero)Marshal.FreeHGlobal(buffer);}
        }
        internal static void Validate(Prefs p){
            if(p.ThemeLoginKey==null||p.ThemeLoginKey.Length>96)p.ThemeLoginKey="";
            p.ThemeShuffle=(p.ThemeShuffle??new List<int>()).Where(n=>n>=0&&n<UI.Themes.Length).Distinct().ToList();
            if(p.LastLoginTheme<0||p.LastLoginTheme>=UI.Themes.Length)p.LastLoginTheme=-1;
        }
        internal static void SetEnabled(Prefs p,bool on,string currentKey){
            p.RandomThemeOnLogin=on;
            p.ThemeLoginKey=on?(currentKey??""):"";
            p.ThemeShuffle=new List<int>();p.LastLoginTheme=-1;
        }
        internal static bool Apply(Prefs p,bool loginStartup,string loginKey,Random rng){
            if(!loginStartup||!p.RandomThemeOnLogin||String.IsNullOrEmpty(loginKey)||loginKey.Length>96||p.ThemeLoginKey==loginKey||UI.Themes.Length<2)return false;
            Validate(p);
            // A shuffled bag covers all themes rather than starving some through repeated random draws.
            // Exclude the currently visible theme and previous automatic choice whenever possible.
            var choices=p.ThemeShuffle.Where(t=>t!=p.Theme&&t!=p.LastLoginTheme).ToList();
            if(choices.Count==0){
                p.ThemeShuffle=Enumerable.Range(0,UI.Themes.Length).ToList();
                choices=p.ThemeShuffle.Where(t=>t!=p.Theme&&t!=p.LastLoginTheme).ToList();
                if(choices.Count==0)choices=p.ThemeShuffle.Where(t=>t!=p.Theme).ToList();
            }
            int next=choices[rng.Next(choices.Count)];
            p.ThemeShuffle.Remove(next);p.Theme=next;p.LastLoginTheme=next;p.ThemeLoginKey=loginKey;
            return true;
        }
    }
}