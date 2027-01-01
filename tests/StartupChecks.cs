using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading.Tasks;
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
            public LoginTaskState Current,OnDenied;
            public LoginTaskState State {get{if(ReadError)throw new UnauthorizedAccessException();return Current;}}
            public bool Enabled{get{return Current==LoginTaskState.Active;}}
            public bool Block, DenyCreate, ReadError, IgnoreCreate;
            public int Writes;
            public void Set(bool on){
                if(Current==LoginTaskState.Foreign){
                    if(on)throw new IOException("foreign");
                    return;
                }
                if(on&&Current==LoginTaskState.Changed)throw new IOException("changed");
                if(on&&DenyCreate&&!Enabled){
                    Current=OnDenied;
                    throw new LoginTaskRegistrationDenied(new UnauthorizedAccessException());
                }
                if(Block)throw new UnauthorizedAccessException();
                if(on&&IgnoreCreate)return;
                Writes++;Current=on?LoginTaskState.Active:LoginTaskState.Missing;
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
                bool denied=false;
                try{Startup.Configure(LoginMode.Priority,task,link);}catch(LoginTaskRegistrationDenied){denied=true;}
                Check(denied&&Startup.LinkMode(link)==LoginMode.Normal,"a denied registration leaves normal startup intact pending a user choice");
                Startup.Configure(LoginMode.Compatible,task,link);
                Check(!task.Enabled&&Startup.LinkMode(link)==LoginMode.Compatible&&Startup.Arguments(link)=="--tray --priority-start","explicit fallback uses a single high-priority user shortcut");
                Startup.Configure(LoginMode.Compatible,task,link);
                Check(!task.Enabled&&Startup.LinkMode(link)==LoginMode.Compatible,"repeated fallback remains idempotent");
                task.Block=true;
                try{Startup.Configure(LoginMode.Normal,task,link);}catch(UnauthorizedAccessException){}
                Check(Startup.LinkMode(link)==LoginMode.Compatible,"failed task removal restores original priority shortcut");
                task.Block=false;Startup.Configure(LoginMode.Normal,task,link);
                Check(!task.Enabled&&Startup.LinkMode(link)==LoginMode.Normal,"switch from fallback to normal restores tray-only arguments");
                Startup.Configure(LoginMode.Compatible,task,link);Startup.Configure(LoginMode.Off,task,link);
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
                try{Startup.Configure(LoginMode.Compatible,task,link);}catch(IOException){}
                Check(File.ReadAllText(link)=="unrelated"&&!task.Enabled,"access denied fallback never replaces a foreign shortcut");
            }finally{if(File.Exists(link))File.Delete(link);}
            LoginApprovalChecks(user,exe,xml);
        }
        sealed class TestApproval {
            public TestLoginTask TaskState=new TestLoginTask();
            public int Questions,Requests;
            public string Link;
            public Func<bool> Explain=()=>true;
            public Func<Task<bool>> Approve;
            public TestApproval(){
                Link=Path.Combine(target,"consent-"+Guid.NewGuid().ToString("N")+".lnk");
                Approve=delegate{TaskState.Current=LoginTaskState.Active;return Task.FromResult(true);};
            }
            public Task<bool> Start(LoginMode mode){
                return Startup.Select(mode,TaskState,Link,delegate{Questions++;return Explain();},
                    delegate{Requests++;return Approve();});
            }
            public bool Choose(LoginMode mode){return Start(mode).GetAwaiter().GetResult();}
            public bool Rejected(){
                try{Choose(LoginMode.Priority);return false;}
                catch(IOException){return true;}
                catch(UnauthorizedAccessException){return true;}
            }
        }
        static void LoginApprovalChecks(string user,string exe,string xml){
            var normal=LoginTaskState.Active;
            Check(LoginTask.Classify(xml,user,exe,true)==normal&&
                LoginTask.Classify(xml,user,exe,false)==LoginTaskState.Disabled&&
                LoginTask.Classify(xml.Replace("PT0S","PT5S"),user,exe,true)==LoginTaskState.Changed&&
                LoginTask.Classify(xml,user,exe+"x",true)==LoginTaskState.Foreign,
                "login verification distinguishes active, disabled, delayed and foreign entries");
            var defaults=xml.Replace("<Delay>PT0S</Delay>","").Replace("<RunLevel>LeastPrivilege</RunLevel>","");
            Check(LoginTask.Classify(defaults,user,exe,true)==normal&&
                LoginTask.Classify(xml.Replace("<WorkingDirectory>","<WorkingDirectory>other"),user,exe,true)==LoginTaskState.Foreign&&
                !LoginTask.Ready(xml.Replace("<Settings>","<Settings><Hidden>true</Hidden>"))&&
                !LoginTask.Ready(xml.Replace("<LogonTrigger>","<LogonTrigger><Repetition/>")),
                "Windows may omit default values but altered working directories, hidden or repeating tasks are rejected");
            var request=new LoginTask().ApprovalRequest();
            Check(request.FileName==Files.Self&&request.WorkingDirectory==Environment.SystemDirectory&&
                request.UseShellExecute&&request.Verb=="runas"&&request.Arguments.StartsWith(LoginTask.RegisterCommand+" S-1-")&&
                request.Arguments.Split(' ').Length==2,"one-shot registration runs only this executable with a fixed verb and account identifier");
            var args=new[]{LoginTask.RegisterCommand,user};
            Check(LoginTask.ValidRequest(args,user,true,exe)&&!LoginTask.ValidRequest(args,user,false,exe)&&
                !LoginTask.ValidRequest(args,user+"1",true,exe)&&!LoginTask.ValidRequest(args,user,true,@"\\server\tool.exe")&&
                !LoginTask.ValidRequest(new[]{LoginTask.RegisterCommand,user,exe},user,true,exe)&&
                !LoginTask.ValidRequest(new[]{"--setup",user},user,true,exe),
                "registration rejects other accounts, network paths, unapproved tokens and injected actions");
            Check(Bootstrap.Main(new[]{LoginTask.RegisterCommand})==2&&
                Bootstrap.Main(new[]{"--restore",LoginTask.RegisterCommand,"--exit"})==2,
                "invalid helper requests exit before recovery, startup or command forwarding");
            Check(Startup.High(LoginMode.Priority)&&Startup.High(LoginMode.Compatible)&&
                !Startup.High(LoginMode.Normal)&&!Startup.High(LoginMode.Off)&&
                Library.LoginNote(LoginMode.Compatible).Contains("启动文件夹")&&
                Library.LoginNote(LoginMode.Compatible).Contains("Windows")&&
                Library.LoginNote(LoginMode.Priority).Contains("登录时触发"),
                "settings distinguish trigger timing from main-process priority");
            var flow=new TestApproval();var task=flow.TaskState;string link=flow.Link;
            try{
                flow.Choose(LoginMode.Normal);
                Check(flow.Choose(LoginMode.Priority)&&task.Enabled&&!File.Exists(link)&&flow.Questions==0&&flow.Requests==0,
                    "normal task creation removes the verified shortcut without prompting");
                int writes=task.Writes;
                Check(flow.Choose(LoginMode.Priority)&&task.Writes==writes&&flow.Questions==0,
                    "reselecting verified priority startup does not write or prompt");
                flow.Choose(LoginMode.Normal);task.DenyCreate=true;
                byte[] original=File.ReadAllBytes(link);
                flow.Explain=()=>false;
                Check(!flow.Choose(LoginMode.Priority)&&flow.Questions==1&&flow.Requests==0&&File.ReadAllBytes(link).SequenceEqual(original),
                    "declining the explanation never launches a helper or changes the current link");
                flow.Explain=()=>true;flow.Approve=()=>Task.FromResult(false);
                Check(!flow.Choose(LoginMode.Priority)&&flow.Questions==2&&flow.Requests==1&&
                    !Startup.Changing&&File.ReadAllBytes(link).SequenceEqual(original),
                    "cancelled system approval retains the original shortcut byte for byte");
                flow.Approve=delegate{throw new UnauthorizedAccessException();};
                Check(flow.Rejected()&&flow.Requests==2&&!Startup.Changing&&File.ReadAllBytes(link).SequenceEqual(original),
                    "failed authorization preserves the normal entry and releases the change guard");
                flow.Approve=()=>Task.FromResult(true);
                Check(flow.Rejected()&&flow.Requests==3&&File.ReadAllBytes(link).SequenceEqual(original),
                    "a success exit without a registered entry cannot retire the previous shortcut");
                flow.Approve=delegate{throw new IOException("system registration unavailable");};
                Check(flow.Rejected()&&flow.Requests==4&&File.ReadAllBytes(link).SequenceEqual(original),
                    "a registration exception never loops into a second authorization");
                flow.Approve=delegate{task.Current=LoginTaskState.Disabled;return Task.FromResult(true);};
                Check(flow.Rejected()&&File.ReadAllBytes(link).SequenceEqual(original),
                    "a disabled returned task cannot retire the original shortcut");
                task.Current=LoginTaskState.Missing;
                flow.Approve=delegate{task.Current=LoginTaskState.Foreign;return Task.FromResult(true);};
                Check(flow.Rejected()&&task.Current==LoginTaskState.Foreign&&File.ReadAllBytes(link).SequenceEqual(original),
                    "a foreign task created during consent remains untouched");
                int questions=flow.Questions,requests=flow.Requests;
                writes=task.Writes;
                Check(flow.Rejected()&&flow.Questions==questions&&flow.Requests==requests&&task.Writes==writes,
                    "a preexisting foreign task cannot trigger approval or be overwritten");
                task.Current=LoginTaskState.Missing;task.OnDenied=LoginTaskState.Foreign;
                Check(flow.Rejected()&&flow.Questions==questions&&flow.Requests==requests&&File.ReadAllBytes(link).SequenceEqual(original),
                    "a competing task discovered after access denial blocks the explanation and helper");
                task.Current=task.OnDenied=LoginTaskState.Missing;
                flow.Explain=delegate{task.Current=LoginTaskState.Foreign;return true;};
                Check(flow.Rejected()&&flow.Requests==requests&&task.Current==LoginTaskState.Foreign&&File.ReadAllBytes(link).SequenceEqual(original),
                    "a competing task appearing during the explanation blocks the helper");
                task.Current=LoginTaskState.Missing;flow.Explain=()=>true;
                task.DenyCreate=false;task.Block=true;questions=flow.Questions;
                Check(flow.Rejected()&&flow.Questions==questions&&flow.Requests==requests,
                    "unrelated access errors do not offer elevation");
                task.Block=false;task.ReadError=true;
                Check(flow.Rejected()&&flow.Questions==questions&&flow.Requests==requests,
                    "inaccessible task state never counts as an available task name");
                task.ReadError=false;task.IgnoreCreate=true;
                Check(flow.Rejected()&&flow.Questions==questions&&File.ReadAllBytes(link).SequenceEqual(original),
                    "direct creation also requires a fresh active-task read");
                task.IgnoreCreate=false;task.DenyCreate=true;
                Check(flow.Choose(LoginMode.Compatible)&&Startup.LinkMode(link)==LoginMode.Compatible&&!task.Enabled&&flow.Requests==requests,
                    "choosing compatibility after denial produces exactly one working entry without elevation");
                original=File.ReadAllBytes(link);
                var completion=new TaskCompletionSource<bool>();flow.Approve=()=>completion.Task;
                var pending=flow.Start(LoginMode.Priority);
                Check(Startup.Changing&&!pending.IsCompleted&&flow.Rejected()&&flow.Requests==requests+1&&
                    File.ReadAllBytes(link).SequenceEqual(original),"a pending request blocks reentry and leaves the previous startup working");
                task.Current=LoginTaskState.Active;completion.SetResult(true);
                Check(Until(()=>pending.IsCompleted,2000)&&pending.GetAwaiter().GetResult()&&!Startup.Changing&&!File.Exists(link)&&task.Enabled,
                    "one approved registration replaces compatibility only after normal-user verification");
                Check(flow.Choose(LoginMode.Priority)&&flow.Requests==requests+1&&task.Enabled&&!File.Exists(link),
                    "a repeated selection after successful approval never re-prompts");
                Check(flow.Choose(LoginMode.Off)&&!File.Exists(link)&&!task.Enabled&&flow.Requests==requests+1,
                    "disabling approved priority startup removes its sole entry without another prompt");
                flow.Explain=()=>false;
                Check(!flow.Choose(LoginMode.Priority)&&!File.Exists(link)&&!task.Enabled,
                    "declining a first-time request preserves off instead of silently enabling compatibility");
                task.DenyCreate=false;flow.Choose(LoginMode.Normal);
                var originalAttributes=File.GetAttributes(link);
                try{
                    File.SetAttributes(link,originalAttributes|FileAttributes.ReadOnly);
                    Check(flow.Rejected()&&!task.Enabled&&Startup.LinkMode(link)==LoginMode.Normal,
                        "if retiring the old shortcut fails, a newly created task is rolled back");
                }finally{File.SetAttributes(link,originalAttributes);}
                task.Current=LoginTaskState.Disabled;
                Check(flow.Choose(LoginMode.Priority)&&!File.Exists(link)&&task.Enabled&&flow.Requests==requests+1,
                    "an owned disabled login task can be enabled without a registration prompt");
                flow.Choose(LoginMode.Compatible);
                Check(!task.Enabled&&Startup.LinkMode(link)==LoginMode.Compatible&&flow.Requests==requests+1,
                    "switching from a live task to compatibility keeps one launch method");
                dynamic shell=null,custom=null;
                try{
                    shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                    custom=shell.CreateShortcut(link);custom.Arguments="--games";custom.Save();
                }finally{Files.Release((object)custom);Files.Release((object)shell);}
                original=File.ReadAllBytes(link);
                flow.Choose(LoginMode.Priority);flow.Choose(LoginMode.Off);
                bool refused=false;
                try{flow.Choose(LoginMode.Normal);}catch(IOException){refused=true;}
                Check(refused&&!task.Enabled&&File.ReadAllBytes(link).SequenceEqual(original),
                    "a custom shortcut targeting the same application is never rewritten or deleted");
            }finally{if(File.Exists(link))File.Delete(link);}
        }
        static void InspectLogin(){
            // Read only. No simulated or actual logon, approval or registration.
            Check(new LoginTask().InspectInstalled()==LoginTaskState.Active,
                "installed executable has a verified enabled current-user zero-delay priority task");
            Check(!File.Exists(Files.AutoLink),"no additional legacy startup shortcut is present");
        }
    }
}
