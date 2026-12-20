using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace LoLReady {
    internal sealed class UpdateInfo {
        public string Head, Target, Version;
        public bool Available { get { return Head != Target; } }
    }
    internal static class GitUpdater {
        public const string Version = "0.3.6";
        const string Origin = "https://github.com/Enkaren/LeagueLobbyAutomation.git";
        static readonly Regex Sha = new Regex("^[0-9a-f]{40}$",RegexOptions.CultureInvariant);
        static readonly Regex VersionPattern = new Regex("^[0-9]+\\.[0-9]+\\.[0-9]+$",RegexOptions.CultureInvariant);
        static string Root {get{return Path.GetDirectoryName(Application.ExecutablePath);}}
        static int Run(string file,string arguments,int timeout,out string output) {
            var stdout=new StringBuilder();
            using(var p=new Process()) {
                p.StartInfo=new ProcessStartInfo(file,arguments){WorkingDirectory=Root,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
                p.StartInfo.EnvironmentVariables["GIT_TERMINAL_PROMPT"]="0";
                p.StartInfo.EnvironmentVariables["GCM_INTERACTIVE"]="Never";
                p.OutputDataReceived+=(s,e)=>{if(e.Data!=null)lock(stdout){if(stdout.Length<65536)stdout.AppendLine(e.Data);}};
                p.ErrorDataReceived+=(s,e)=>{};
                p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();
                if(!p.WaitForExit(timeout)){try{p.Kill();}catch{}throw new IOException("Update command timed out.");}
                p.WaitForExit();lock(stdout)output=stdout.ToString().Trim();return p.ExitCode;
            }
        }
        static string Git(string args,int timeout=15000) {
            string output;if(Run("git.exe",args,timeout,out output)!=0)throw new IOException("Git command failed.");return output;
        }
        static bool ValidSha(string value){return value!=null&&Sha.IsMatch(value);}
        internal static bool IsSafeTarget(string current,string target){return ValidSha(current)&&ValidSha(target)&&current!=target;}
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
            if(info==null||!IsSafeTarget(info.Head,info.Target))throw new IOException("Invalid update target.");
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
            int pid;string old=null,target=null;bool merged=false,built=false;
            try {
                if(args.Length!=4||!Int32.TryParse(args[1],out pid)||pid<=0||!IsSafeTarget(args[2],args[3]))throw new IOException("Invalid update arguments.");
                old=args[2];target=args[3];
                try{using(var parent=Process.GetProcessById(pid)){if(!parent.WaitForExit(20000))throw new IOException("Application is still running.");}}catch(ArgumentException){}
                var info=Check();
                if(info.Head!=old||info.Target!=target)throw new IOException("Update changed; check again.");
                Git("merge --ff-only "+target);merged=true;
                string ignored;
                if(Run(Path.Combine(Environment.SystemDirectory,"cmd.exe"),"/d /c Build.bat",180000,out ignored)!=0)throw new IOException("Windows build or tests failed.");
                built=true;
                Process.Start(new ProcessStartInfo(Path.Combine(Root,"LoLReady.exe")){WorkingDirectory=Root,UseShellExecute=false});
                return;
            }catch(Exception){
                bool reverted=false;
                if(merged&&!built&&ValidSha(old)&&ValidSha(target))try{
                    if(Git("rev-parse HEAD")==target&&Git("status --porcelain --untracked-files=no").Length==0){Git("reset --keep "+old);reverted=true;}
                }catch{}
                MessageBox.Show(L.T(built?"Update installed. Start LoLReady.exe manually.":reverted?"Update failed. Source changes were rolled back. Start the app again.":"Update failed. Your settings were preserved. Close the app and use Update.bat to retry."),L.T("Software update"),MessageBoxButtons.OK,MessageBoxIcon.Warning);
                Environment.ExitCode=1;
            }
        }
    }
}
