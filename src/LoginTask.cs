using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Xml;
using System.Xml.Linq;

namespace Xingyu {
    enum LoginMode { Off, Normal, Priority }
    interface ILoginTask {
        bool Enabled {get;}
        void Set(bool enable);
    }

    // Only raised if task creation was denied and no same-name task exists.
    sealed class LoginTaskRegistrationDenied : IOException {
        internal LoginTaskRegistrationDenied(Exception inner):base("Windows 拒绝注册当前用户的优先启动任务。",inner){}
    }

    // Only the user's explicit "priority" choice creates a task. No credentials,
    // elevation, boot trigger, service, or system-wide startup policy change.
    sealed class LoginTask:ILoginTask {
        const string Source="XingyuDesk.Logon.3020D252", Arguments="--tray --priority-start";
        // Task Scheduler priority 1 maps to HIGH_PRIORITY_CLASS. Never use realtime (0).
        const int Create=2,InteractiveToken=3,HighPriority=1;
        static readonly XNamespace Ns="http://schemas.microsoft.com/windows/2004/02/mit/task";
        readonly string sid;
        public LoginTask(){
            using(var identity=WindowsIdentity.GetCurrent())sid=identity.User.Value;
        }
        internal static string Definition(string user,string path){
            var ns=Ns;
            var root=new XElement(ns+"Task",new XAttribute("version","1.2"),
                new XElement(ns+"RegistrationInfo",
                    new XElement(ns+"Source",Source),
                    new XElement(ns+"Description","星屿桌面 · 当前用户登录时以高优先级启动。可在星屿设置中关闭。")),
                new XElement(ns+"Triggers",new XElement(ns+"LogonTrigger",
                    new XElement(ns+"Enabled",true),new XElement(ns+"UserId",user),new XElement(ns+"Delay","PT0S"))),
                new XElement(ns+"Principals",new XElement(ns+"Principal",new XAttribute("id","User"),
                    new XElement(ns+"UserId",user),new XElement(ns+"LogonType","InteractiveToken"),
                    new XElement(ns+"RunLevel","LeastPrivilege"))),
                new XElement(ns+"Settings",
                    new XElement(ns+"MultipleInstancesPolicy","IgnoreNew"),
                    new XElement(ns+"DisallowStartIfOnBatteries",false),new XElement(ns+"StopIfGoingOnBatteries",false),
                    new XElement(ns+"Enabled",true),new XElement(ns+"ExecutionTimeLimit","PT0S"),
                    new XElement(ns+"Priority",HighPriority)),
                new XElement(ns+"Actions",new XAttribute("Context","User"),new XElement(ns+"Exec",
                    new XElement(ns+"Command",path),new XElement(ns+"Arguments",Arguments),
                    new XElement(ns+"WorkingDirectory",Path.GetDirectoryName(path)))));
            return root.ToString(SaveOptions.DisableFormatting);
        }
        static bool MatchesUser(string identity,string user){
            if(String.Equals(identity,user,StringComparison.OrdinalIgnoreCase))return true;
            if(String.IsNullOrEmpty(identity)||identity.StartsWith("S-1-",StringComparison.OrdinalIgnoreCase))return false;
            try{return new NTAccount(identity).Translate(typeof(SecurityIdentifier)).Value==user;}
            catch{return false;}
        }
        internal static bool Owns(string xml,string user,string path){
            var root=XElement.Parse(xml);var ns=Ns;
            var cmd=root.Element(ns+"Actions");var triggers=root.Element(ns+"Triggers");
            var principal=root.Descendants(ns+"Principal").SingleOrDefault();
            var exec=cmd==null?null:cmd.Element(ns+"Exec");
            var trigger=triggers==null?null:triggers.Element(ns+"LogonTrigger");
            return (string)root.Descendants(ns+"Source").SingleOrDefault()==Source&&
                exec!=null&&cmd.Elements().Count()==1&&trigger!=null&&triggers.Elements().Count()==1&&
                MatchesUser((string)trigger.Element(ns+"UserId"),user)&&principal!=null&&
                MatchesUser((string)principal.Element(ns+"UserId"),user)&&
                (string)principal.Element(ns+"LogonType")=="InteractiveToken"&&
                ((string)principal.Element(ns+"RunLevel")??"LeastPrivilege")=="LeastPrivilege"&&
                String.Equals((string)exec.Element(ns+"Command"),path,StringComparison.OrdinalIgnoreCase)&&
                (string)exec.Element(ns+"Arguments")==Arguments;
        }
        internal static bool Ready(string xml){
            var root=XElement.Parse(xml);
            var trigger=root.Descendants(Ns+"LogonTrigger").Single();
            return ((bool?)trigger.Element(Ns+"Enabled")??true)&&
                XmlConvert.ToTimeSpan((string)trigger.Element(Ns+"Delay")??"PT0S")==TimeSpan.Zero&&
                (int?)root.Descendants(Ns+"Priority").SingleOrDefault()==HighPriority;
        }
        public bool Enabled {get{return Access(null);}}
        public void Set(bool enable){Access(enable);}
        bool Access(bool? enable){
            dynamic service=null,folder=null,task=null;
            string name="XingyuDesk.Logon."+sid;
            try{
                service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
                service.Connect();folder=service.GetFolder("\\");
                try{task=folder.GetTask(name);}
                catch(Exception e){
                    if(e.HResult!=unchecked((int)0x80070002)&&e.HResult!=unchecked((int)0x80070003))throw;
                }
                if(task!=null){
                    string xml=(string)task.Xml;
                    if(!Owns(xml,sid,Files.Self)){
                        if(enable==true)throw new IOException("已有同名计划任务，已保留。请先在原安装位置关闭优先启动。");
                        return false;
                    }
                    if(enable==false){folder.DeleteTask(name,0);return false;}
                    if(!Ready(xml)){
                        if(enable==true)throw new IOException("优先启动任务已被修改，请先关闭登录启动，再重新选择优先启动。");
                        return false;
                    }
                    if(enable==true&&!(bool)task.Enabled)task.Enabled=true;
                }else if(enable==true){
                    try{task=folder.RegisterTask(name,Definition(sid,Files.Self),Create,sid,null,InteractiveToken,null);}
                    catch(Exception ex){
                        if(ex.HResult!=unchecked((int)0x80070005))throw;
                        // Do not fall back if the task was created or ownership cannot be checked.
                        try{task=folder.GetTask(name);}
                        catch(Exception missing){
                            if(missing.HResult==unchecked((int)0x80070002)||missing.HResult==unchecked((int)0x80070003))
                                throw new LoginTaskRegistrationDenied(ex);
                            throw;
                        }
                        throw;
                    }
                }
                bool active=task!=null&&(bool)task.Enabled&&Ready((string)task.Xml);
                if(enable==true&&!active)throw new IOException("优先启动任务未能启用。");
                return active;
            }finally{Files.Release((object)task);Files.Release((object)folder);Files.Release((object)service);}
        }
        public static bool SetProcessPriority(bool high){
            try{
                using(var process=Process.GetCurrentProcess()){
                    if(high&&process.PriorityClass!=ProcessPriorityClass.High)process.PriorityClass=ProcessPriorityClass.High;
                    if(!high&&process.PriorityClass==ProcessPriorityClass.High)process.PriorityClass=ProcessPriorityClass.Normal;
                    process.Refresh();
                    return !high||process.PriorityClass==ProcessPriorityClass.High;
                }
            }catch(Exception e){Files.Log("设置进程优先级",e);return false;}
        }
    }
}
