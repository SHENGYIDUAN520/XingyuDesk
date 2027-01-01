using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Xml;
using System.Xml.Linq;

namespace Xingyu {
    enum LoginMode { Off, Normal, Priority, Compatible }
    enum LoginTaskState { Missing, Active, Disabled, Changed, Foreign }
    interface ILoginTask {
        LoginTaskState State {get;}
        void Set(bool enable);
    }

    // Only raised if task creation was denied and no same-name task exists.
    sealed class LoginTaskRegistrationDenied : IOException {
        internal LoginTaskRegistrationDenied(Exception inner):base("Windows 拒绝注册当前用户的优先启动任务。",inner){}
    }

    // Registration can require consent. The actual logon task always runs
    // interactively as the current user, with no elevated execution level.
    sealed class LoginTask:ILoginTask {
        const string Source="XingyuDesk.Logon.3020D252", Arguments="--tray --priority-start";
        internal const string RegisterCommand="--register-priority-task";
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
            return root.Name==ns+"Task"&&(string)root.Descendants(ns+"Source").SingleOrDefault()==Source&&
                exec!=null&&cmd.Elements().Count()==1&&trigger!=null&&triggers.Elements().Count()==1&&
                MatchesUser((string)trigger.Element(ns+"UserId"),user)&&principal!=null&&
                MatchesUser((string)principal.Element(ns+"UserId"),user)&&
                (string)principal.Element(ns+"LogonType")=="InteractiveToken"&&
                ((string)principal.Element(ns+"RunLevel")??"LeastPrivilege")=="LeastPrivilege"&&
                String.Equals((string)exec.Element(ns+"Command"),path,StringComparison.OrdinalIgnoreCase)&&
                String.Equals((string)exec.Element(ns+"WorkingDirectory"),Path.GetDirectoryName(path),StringComparison.OrdinalIgnoreCase)&&
                (string)exec.Element(ns+"Arguments")==Arguments;
        }
        internal static bool Ready(string xml){
            var root=XElement.Parse(xml);
            var trigger=root.Descendants(Ns+"LogonTrigger").Single();
            var settings=root.Element(Ns+"Settings");
            return settings!=null&&((bool?)trigger.Element(Ns+"Enabled")??true)&&
                trigger.Element(Ns+"Repetition")==null&&trigger.Element(Ns+"EndBoundary")==null&&
                !((bool?)settings.Element(Ns+"Hidden")??false)&&
                XmlConvert.ToTimeSpan((string)trigger.Element(Ns+"Delay")??"PT0S")==TimeSpan.Zero&&
                (int?)settings.Element(Ns+"Priority")==HighPriority;
        }
        internal static LoginTaskState Classify(string xml,string user,string path,bool enabled){
            if(!Owns(xml,user,path))return LoginTaskState.Foreign;
            if(!Ready(xml))return LoginTaskState.Changed;
            return enabled?LoginTaskState.Active:LoginTaskState.Disabled;
        }
        public LoginTaskState State {get{return Access(null,Files.Self,false);}}
        public void Set(bool enable){Access(enable,Files.Self,false);}
        internal LoginTaskState InspectInstalled(){return Access(null,Files.AppExe,false);}
        static object Find(object folder,string name){
            try{return ((dynamic)folder).GetTask(name);}
            catch(Exception e){
                if(e.HResult==unchecked((int)0x80070002)||e.HResult==unchecked((int)0x80070003))return null;
                throw;
            }
        }
        LoginTaskState Access(bool? enable,string path,bool createOnly){
            dynamic service=null,folder=null,task=null;
            string name="XingyuDesk.Logon."+sid;
            try{
                service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
                service.Connect();folder=service.GetFolder("\\");
                task=Find((object)folder,name);
                if(task!=null){
                    var state=Classify((string)task.Xml,sid,path,(bool)task.Enabled);
                    if(!enable.HasValue||createOnly)return state;
                    if(state==LoginTaskState.Foreign){
                        if(enable.Value)throw new IOException("已保留同名任务。若是旧版星屿，请先在原位置关闭登录启动。");
                        return state;
                    }
                    if(!enable.Value){folder.DeleteTask(name,0);return LoginTaskState.Missing;}
                    if(state==LoginTaskState.Changed)throw new IOException("优先启动任务已被修改，请先关闭登录启动，再重新选择优先启动。");
                    if(state==LoginTaskState.Disabled)task.Enabled=true;
                }else if(enable==true){
                    // TASK_CREATE only. A task appearing during consent must never be updated.
                    try{task=folder.RegisterTask(name,Definition(sid,path),Create,sid,null,InteractiveToken,null);}
                    catch(Exception ex){
                        if(createOnly||ex.HResult!=unchecked((int)0x80070005))throw;
                        task=Find((object)folder,name);
                        if(task==null)throw new LoginTaskRegistrationDenied(ex);
                        throw;
                    }
                }else return LoginTaskState.Missing;
                if(task==null||Classify((string)task.Xml,sid,path,(bool)task.Enabled)!=LoginTaskState.Active)
                    throw new IOException("未能验证当前用户的优先启动任务。");
                return LoginTaskState.Active;
            }finally{Files.Release((object)task);Files.Release((object)folder);Files.Release((object)service);}
        }
        // A short-lived, single-purpose copy returns before the WPF host, icon
        // guard, user preferences and command forwarding are initialized. It
        // accepts no path, task name, XML, action, or alternate account.
        internal static bool ValidRequest(string[] args,string user,bool administrator,string exe){
            return args.Length==2&&args[0]==RegisterCommand&&args[1]==user&&administrator&&Files.LocalPath(exe);
        }
        internal static int RegisterApproved(string[] args){
            try{
                using(var identity=WindowsIdentity.GetCurrent()){
                    var principal=new WindowsPrincipal(identity);
                    if(!ValidRequest(args,identity.User.Value,principal.IsInRole(WindowsBuiltInRole.Administrator),Files.Self))
                        return 2;
                }
                return new LoginTask().Access(true,Files.Self,true)==LoginTaskState.Active?0:3;
            }catch{return 4;}
        }
        internal ProcessStartInfo ApprovalRequest(){
            if(!Files.LocalPath(Files.Self))throw new IOException("请把星屿放在本地磁盘，或选择兼容启动。");
            return new ProcessStartInfo(Files.Self,RegisterCommand+" "+sid){
                WorkingDirectory=Environment.SystemDirectory,UseShellExecute=true,Verb="runas"
            };
        }
        internal bool RequestApproval(){
            try{
                using(var helper=Process.Start(ApprovalRequest())){
                    if(helper==null||!helper.WaitForExit(30000))
                        throw new IOException("尚未确认注册结果。请稍后检查登录启动方式。");
                    if(helper.ExitCode==2)throw new IOException("需使用当前账户授权。已保留原入口，也可选择兼容启动。");
                    if(helper.ExitCode!=0)throw new IOException("Windows 未能登记优先启动，已保留原入口。可选择兼容启动。");
                    return true;
                }
            }catch(Win32Exception e){
                if(e.NativeErrorCode==1223)return false; // ERROR_CANCELLED
                throw new IOException("无法请求授权。已保留原入口，也可选择兼容启动。",e);
            }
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
