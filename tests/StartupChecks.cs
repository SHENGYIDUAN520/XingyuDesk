using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows.Threading;
using System.Xml.Linq;

namespace Xingyu {
    partial class Preview {
        const string TestSignalPrefix=@"Local\XingyuDesk.Tests.";
        static int SendTestCommand(string[] args){
            Guid id;
            if(!Guid.TryParseExact(args[1],"N",out id))return 3;
            using(var gate=new InstanceGate(TestSignalPrefix+id.ToString("N"))){
                if(gate.Primary)return 2;
                gate.Forward(args.Skip(2).ToArray());return 0;
            }
        }
        static void InstanceChecks(){
            var id=Guid.NewGuid().ToString("N");
            Action<string> send=delegate(string args){
                using(var child=Process.Start(new ProcessStartInfo(Files.Self,"signal-test "+id+" "+args){
                    UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden})){
                    if(!child.WaitForExit(8000)||child.ExitCode!=0)throw new Exception("Second instance did not forward "+args);
                }
            };
            var dispatcher=Dispatcher.CurrentDispatcher;
            using(var gate=new InstanceGate(TestSignalPrefix+id)){
                Check(gate.Primary,"first process owns the isolated instance mutex");
                int show=0,games=0,exit=0,reset=0;
                // The second process must exit BEFORE the main process starts listening.
                send("");send("--games");
                gate.Bind("show",dispatcher,()=>show++);
                gate.Bind("games",dispatcher,()=>games++);
                gate.Bind("exit",dispatcher,()=>exit++);
                gate.Bind("reset",dispatcher,()=>reset++);
                Check(Until(()=>show==1&&games==1,3000),"retain early open and games requests across process exit");
                send("--tray");
                Check(!Until(()=>show!=1||games!=1||reset+exit!=0,250),"repeated tray launch stays silent");
                send("");send("--exit");send("--restore");
                Check(Until(()=>show==2&&exit==1&&reset==1,3000),"forward later activations and both shutdown verbs");
            }
            using(var gate=new InstanceGate(TestSignalPrefix+id))
                Check(gate.Primary,"instance ownership released after shutdown");
        }
        sealed class TestLoginTask:ILoginTask {
            public bool Enabled{get;private set;}
            public bool Block, DenyCreate;
            public void Set(bool on){
                if(on&&DenyCreate&&!Enabled)throw new LoginTaskRegistrationDenied(new UnauthorizedAccessException());
                if(Block)throw new UnauthorizedAccessException();
                Enabled=on;
            }
        }
        static void LoginChecks(){
            const string user="S-1-5-21-10-20-30-1001",exe=@"C:\Test & Demo\星屿桌面.exe";
            string xml=LoginTask.Definition(user,exe);
            var root=XElement.Parse(xml);var ns=root.Name.Namespace;
            var settings=root.Element(ns+"Settings");
            Check(LoginTask.Ready(xml)&&!LoginTask.Ready(xml.Replace("<Enabled>true","<Enabled>false"))
                &&!LoginTask.Ready(xml.Replace("<Delay>PT0S","<Delay>PT30S"))&&!LoginTask.Ready(xml.Replace("<Priority>1","<Priority>3"))
                &&!LoginTask.Ready(xml.Replace("<Priority>1","<Priority>0")),
                "disabled, delayed or demoted tasks cannot replace active shortcuts");
            Check(LoginTask.Owns(xml,user,exe)&&root.Descendants(ns+"LogonTrigger").Single().Element(ns+"Delay").Value=="PT0S"
                &&root.Descendants(ns+"Arguments").Single().Value=="--tray --priority-start",
                "priority startup targets the current user at logon with no delay and escaped executable path");
            Check(root.Descendants(ns+"RunLevel").Single().Value=="LeastPrivilege"&&
                root.Descendants(ns+"LogonType").Single().Value=="InteractiveToken"&&
                settings.Element(ns+"Priority").Value=="1"&&settings.Element(ns+"ExecutionTimeLimit").Value=="PT0S"&&
                settings.Element(ns+"StopIfGoingOnBatteries").Value=="false","interactive login task requests High priority without elevation or a runtime cutoff");
            Check(!LoginTask.Owns(xml,user+"1",exe)&&!LoginTask.Owns(xml,user,exe+".other")&&
                !LoginTask.Owns(xml.Replace("--tray","--setup"),user,exe)&&
                !LoginTask.Owns(xml.Replace("LeastPrivilege","HighestAvailable"),user,exe),
                "same-name foreign login tasks are not modified");
            var task=new TestLoginTask();
            string link=Path.Combine(target,"example-"+Guid.NewGuid().ToString("N")+".lnk");
            try{
                Startup.Configure(LoginMode.Normal,task,link);Startup.Configure(LoginMode.Normal,task,link);
                Check(!task.Enabled&&Startup.Target(link)==Files.Self,"ordinary startup remains idempotent");
                task.Block=true;
                try{Startup.Configure(LoginMode.Priority,task,link);}catch(UnauthorizedAccessException){}
                Check(!task.Enabled&&Startup.Target(link)==Files.Self,"task registration failure leaves ordinary launch intact");
                task.Block=false;task.DenyCreate=true;
                Startup.Configure(LoginMode.Priority,task,link);
                Check(!task.Enabled&&Startup.LinkMode(link)==LoginMode.Priority&&Startup.Arguments(link)=="--tray --priority-start","denied new task falls back to a single high-priority user shortcut");
                Startup.Configure(LoginMode.Priority,task,link);
                Check(!task.Enabled&&Startup.LinkMode(link)==LoginMode.Priority,"repeated fallback remains idempotent");
                task.Block=true;
                try{Startup.Configure(LoginMode.Normal,task,link);}catch(UnauthorizedAccessException){}
                Check(Startup.LinkMode(link)==LoginMode.Priority,"failed task removal restores original priority shortcut");
                task.Block=false;Startup.Configure(LoginMode.Normal,task,link);
                Check(!task.Enabled&&Startup.LinkMode(link)==LoginMode.Normal,"switch from fallback to normal restores tray-only arguments");
                Startup.Configure(LoginMode.Priority,task,link);Startup.Configure(LoginMode.Off,task,link);
                Check(!task.Enabled&&!File.Exists(link),"off removes priority fallback without creating a task");
                task.DenyCreate=false;
                Startup.Configure(LoginMode.Priority,task,link);Startup.Configure(LoginMode.Priority,task,link);
                Check(task.Enabled&&!File.Exists(link),"priority launch replaces only its own shortcut");
                task.Block=true;
                try{Startup.Configure(LoginMode.Normal,task,link);}catch(UnauthorizedAccessException){}
                Check(task.Enabled&&!File.Exists(link),"task removal failure rolls back a new shortcut");
                task.Block=false;Startup.Configure(LoginMode.Normal,task,link);
                Check(!task.Enabled&&Startup.Target(link)==Files.Self,"switch back to ordinary launch without duplication");
                Startup.Configure(LoginMode.Off,task,link);
                Check(!File.Exists(link)&&!task.Enabled,"disable ordinary startup");
                Startup.Configure(LoginMode.Priority,task,link);Startup.Configure(LoginMode.Off,task,link);
                Check(!File.Exists(link)&&!task.Enabled,"restore disables priority startup");
                File.WriteAllText(link,"unrelated");
                Startup.Configure(LoginMode.Off,task,link);
                Check(File.ReadAllText(link)=="unrelated","leave unrelated startup links untouched");
                task.DenyCreate=true;
                try{Startup.Configure(LoginMode.Priority,task,link);}catch(IOException){}
                Check(File.ReadAllText(link)=="unrelated"&&!task.Enabled,"access denied fallback never replaces a foreign shortcut");
            }finally{if(File.Exists(link))File.Delete(link);}
        }
    }
}
