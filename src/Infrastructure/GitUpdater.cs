using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace LoLReady {
    internal sealed class UpdateInfo {
        public string Head, Target, Version;
        public bool Available { get { return GitUpdater.IsSafeTarget(Head,Target)||GitUpdater.NeedsRebuild(Version,GitUpdater.Version); } }
    }
    internal static class GitUpdater {
        public const string Version = "0.4.4";
        internal const string UpdateMutex=@"Local\LoLReady.Update.v04";
        const string Origin = "https://github.com/Enkaren/LeagueLobbyAutomation.git";
        static readonly Regex Sha = new Regex("^[0-9a-f]{40}$",RegexOptions.CultureInvariant);
        static readonly Regex VersionPattern = new Regex("^[0-9]+\\.[0-9]+\\.[0-9]+$",RegexOptions.CultureInvariant);
        static string Root {get{return Path.GetDirectoryName(Application.ExecutablePath);}}
        static int Run(string file,string arguments,int timeout,out string output) {
            var stdout=new StringBuilder();var stderr=new StringBuilder();
            using(var p=new Process()) {
                p.StartInfo=new ProcessStartInfo(file,arguments){WorkingDirectory=Root,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
                p.StartInfo.EnvironmentVariables["GIT_TERMINAL_PROMPT"]="0";
                p.StartInfo.EnvironmentVariables["GCM_INTERACTIVE"]="Never";
                p.OutputDataReceived+=(s,e)=>{if(e.Data!=null)lock(stdout){if(stdout.Length<65536)stdout.AppendLine(e.Data);}};
                p.ErrorDataReceived+=(s,e)=>{if(e.Data!=null)lock(stderr){if(stderr.Length<65536)stderr.AppendLine(e.Data);}};
                p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();
                if(!p.WaitForExit(timeout)){try{p.Kill();}catch{}throw new IOException("Update command timed out.");}
                p.WaitForExit();lock(stdout)output=stdout.ToString().Trim();if(p.ExitCode!=0)lock(stderr)WriteDiagnostic(Path.GetFileName(file)+" exited "+p.ExitCode+": "+stderr.ToString());return p.ExitCode;
            }
        }
        static string Git(string args,int timeout=15000) {
            string output;if(Run("git.exe",args,timeout,out output)!=0)throw new IOException("Git command failed.");return output;
        }
        static bool ValidSha(string value){return value!=null&&Sha.IsMatch(value);}
        internal static bool IsSafeTarget(string current,string target){return ValidSha(current)&&ValidSha(target)&&current!=target;}
        internal static bool NeedsRebuild(string source,string installed){
            System.Version a,b;return VersionPattern.IsMatch(source??"")&&VersionPattern.IsMatch(installed??"")&&System.Version.TryParse(source,out a)&&System.Version.TryParse(installed,out b)&&a.CompareTo(b)>0;
        }
        internal static bool ValidPlan(string current,string target,string source,string installed){return ValidSha(current)&&ValidSha(target)&&(current!=target||NeedsRebuild(source,installed));}
        internal static bool UpdateInProgress(){
            try{using(var mutex=System.Threading.Mutex.OpenExisting(UpdateMutex)){
                bool acquired=false;try{acquired=mutex.WaitOne(0);return !acquired;}catch(System.Threading.AbandonedMutexException){acquired=true;return false;}finally{if(acquired)mutex.ReleaseMutex();}
            }}catch(System.Threading.WaitHandleCannotBeOpenedException){return false;}
        }
        static void WriteDiagnostic(string message){
            try{Directory.CreateDirectory(Storage.Folder);string path=Path.Combine(Storage.Folder,"update.log");if(File.Exists(path)&&new FileInfo(path).Length>262144)File.Delete(path);File.AppendAllText(path,DateTime.Now.ToString("s")+" "+message+Environment.NewLine);}catch{}
        }
        internal static bool IsExpectedOrigin(string url){return String.Equals(url,Origin,StringComparison.OrdinalIgnoreCase);}
        static void ValidateCheckout() {
            if(!Directory.Exists(Path.Combine(Root,".git")))throw new IOException("Not a Git checkout.");
            if(!IsExpectedOrigin(Git("remote get-url origin")))throw new IOException("Unexpected repository origin.");
            if(Git("symbolic-ref --short HEAD")!="main")throw new IOException("Not on the main branch.");
            if(Git("status --porcelain --untracked-files=no").Length!=0)throw new IOException("Local changes must be committed or saved first.");
        }
        public static UpdateInfo Check() {
            ValidateCheckout();
            string head=Git("rev-parse HEAD");
            Git("fetch --no-tags origin refs/heads/main",45000);
            string target=Git("rev-parse FETCH_HEAD");
            if(!ValidSha(head)||!ValidSha(target))throw new IOException("Invalid commit.");
            if(head!=target)Git("merge-base --is-ancestor "+head+" "+target);
            string version="";
            try{version=Git("show "+target+":VERSION");}catch(IOException){}
            if(!VersionPattern.IsMatch(version))version="";
            return new UpdateInfo{Head=head,Target=target,Version=version};
        }
        public static void Launch(UpdateInfo info) {
            if(info==null||!ValidPlan(info.Head,info.Target,info.Version,Version))throw new IOException("Invalid update target.");
            if(UpdateInProgress())throw new IOException("Another update is running.");
            if(!String.Equals(Path.GetFileName(Application.ExecutablePath),"LoLReady.exe",StringComparison.OrdinalIgnoreCase))throw new IOException("Start LoLReady.exe first.");
            string host=Path.Combine(Root,"LoLReady.UpdateHost.exe");
            File.Copy(Application.ExecutablePath,host,true);
            using(var parent=Process.GetCurrentProcess()) {
                Process p=Process.Start(new ProcessStartInfo(host,"--apply-update "+parent.Id+" "+info.Head+" "+info.Target){WorkingDirectory=Root,UseShellExecute=false});
                if(p==null)throw new IOException("Could not start updater.");p.Dispose();
            }
        }
        public static void Apply(string[] args) {
            L.Turkish=Storage.Load(Storage.FileName).Language=="tr";
            int pid;string old=null,target=null;bool merged=false,built=false,acquired=false,reverted=false;
            using(var mutex=new System.Threading.Mutex(false,UpdateMutex)){
                try {
                    try{acquired=mutex.WaitOne(0);}catch(System.Threading.AbandonedMutexException){acquired=true;}
                    if(!acquired)throw new IOException("Another updater is active.");
                    if(args.Length!=4||!Int32.TryParse(args[1],out pid)||pid<=0||!ValidSha(args[2])||!ValidSha(args[3]))throw new IOException("Invalid update arguments.");
                    old=args[2];target=args[3];
                    try{using(var parent=Process.GetProcessById(pid)){if(!parent.WaitForExit(30000))throw new IOException("Application is still running.");}}catch(ArgumentException){}
                    var info=Check();
                    if(info.Head!=old||info.Target!=target||!info.Available||!ValidPlan(old,target,info.Version,Version))throw new IOException("Update changed; check again.");
                    if(old!=target){Git("merge --ff-only "+target);merged=true;}
                    string output;int result=Run(Path.Combine(Environment.SystemDirectory,"cmd.exe"),"/d /c Build.bat",180000,out output);
                    WriteDiagnostic(output);
                    if(result!=0)throw new IOException("Windows build or replacement failed (exit "+result+").");
                    built=true;
                }catch(Exception ex){
                    WriteDiagnostic(ex.GetType().Name+": "+ex.Message);
                    if(merged&&!built&&ValidSha(old)&&ValidSha(target))try{
                        if(Git("rev-parse HEAD")==target&&Git("status --porcelain --untracked-files=no").Length==0){Git("reset --keep "+old);reverted=true;}
                    }catch{}
                }finally{if(acquired)mutex.ReleaseMutex();}
            }
            if(built)try{
                using(var launched=Process.Start(new ProcessStartInfo(Path.Combine(Root,"LoLReady.exe")){WorkingDirectory=Root,UseShellExecute=false})){
                    if(launched==null)throw new IOException("App could not be started.");
                }return;
            }catch(Exception ex){WriteDiagnostic(ex.Message);}
            SilentDialog.Show(null,L.T("Software update"),L.T(built?"Update installed. Start LoLReady.exe manually.":reverted?"Update failed. Source changes were rolled back. Start the app again.":"Update failed. Your settings were preserved. Close the app and use Update.bat to retry."));
            Environment.ExitCode=1;
        }
    }
}
