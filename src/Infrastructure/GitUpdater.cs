using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyFileVersion(LoLReady.GitUpdater.Version+".0")]

namespace LoLReady {
    internal sealed class UpdateInfo {
        public string Head, Target, Version, Digest;
        public bool Binary, NoRelease;
        public long Size;
        public bool Available { get { return Binary ? GitUpdater.NeedsRebuild(Version,GitUpdater.Version)&&ReleaseUpdater.ValidAsset(Digest,Size) : GitUpdater.IsSafeTarget(Head,Target)||GitUpdater.NeedsRebuild(Version,GitUpdater.Version); } }
    }
    internal static class GitUpdater {
        public const string Version = "0.4.10";
        internal const string UpdateMutex=@"Local\LoLReady.Update.v04";
        const string Origin = "https://github.com/Enkaren/LeagueLobbyAutomation.git";
        static readonly Regex Sha = new Regex("^[0-9a-f]{40}$",RegexOptions.CultureInvariant);
        static readonly Regex VersionPattern = new Regex("^[0-9]+\\.[0-9]+\\.[0-9]+$",RegexOptions.CultureInvariant);
        internal static string Root {get{return Path.GetDirectoryName(Application.ExecutablePath);}}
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
        internal static void WriteDiagnostic(string message){
            try{Directory.CreateDirectory(Storage.Folder);string path=Path.Combine(Storage.Folder,"update.log");if(File.Exists(path)&&new FileInfo(path).Length>262144)File.Delete(path);File.AppendAllText(path,DateTime.Now.ToString("s")+" "+message+Environment.NewLine);}catch{}
        }
        internal static bool IsExpectedOrigin(string url){return String.Equals(url,Origin,StringComparison.OrdinalIgnoreCase);}
        static void ValidateCheckout() {
            if(!IsSourceCheckout)throw new IOException("Not a Git checkout.");
            if(!IsExpectedOrigin(Git("remote get-url origin")))throw new IOException("Unexpected repository origin.");
            if(Git("symbolic-ref --short HEAD")!="main")throw new IOException("Not on the main branch.");
            if(Git("status --porcelain --untracked-files=no").Length!=0)throw new IOException("Local changes must be committed or saved first.");
        }
        internal static bool IsSourceCheckout { get { return Directory.Exists(Path.Combine(Root,".git")) || File.Exists(Path.Combine(Root,".git")); } }
        public static UpdateInfo Check() {
            if(!IsSourceCheckout)return ReleaseUpdater.Check();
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
            if(info!=null&&info.Binary){ReleaseUpdater.Launch(info);return;}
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
            L.Language=Storage.Load(Storage.FileName).Language;
            int pid;string old=null,target=null;bool merged=false,built=false,acquired=false,reverted=false;
            using(var mutex=new System.Threading.Mutex(false,UpdateMutex)){
                try {
                    try{acquired=mutex.WaitOne(0);}catch(System.Threading.AbandonedMutexException){acquired=true;}
                    if(!acquired)throw new IOException("Another updater is active.");
                    if(args.Length!=4||!Int32.TryParse(args[1],out pid)||pid<=0||!ValidSha(args[2])||!ValidSha(args[3]))throw new IOException("Invalid update arguments.");
                    old=args[2];target=args[3];
                    try{using(var parent=Process.GetProcessById(pid)){if(!parent.WaitForExit(30000))throw new IOException("Application is still running.");}}catch(ArgumentException){}
                    if(!IsSourceCheckout)throw new IOException("Source checkout missing.");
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
    internal static class ReleaseUpdater {
        const string Api="https://api.github.com/repos/Enkaren/LeagueLobbyAutomation/releases/latest";
        const string Downloads="https://github.com/Enkaren/LeagueLobbyAutomation/releases/download/";
        const long MaxAsset=20*1024*1024;
        static readonly Regex Hex=new Regex(@"\A[0-9a-f]{64}\z",RegexOptions.CultureInvariant);
        static readonly Regex Tag=new Regex(@"\Av(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\z",RegexOptions.CultureInvariant);
        internal static bool ValidAsset(string digest,long size){return digest!=null&&Hex.IsMatch(digest)&&size>0&&size<=MaxAsset;}
        static bool ValidVersion(string version){
            System.Version v;return Tag.IsMatch("v"+version)&&System.Version.TryParse(version,out v)&&v.Major<=65535&&v.Minor<=65535&&v.Build<=65535;
        }
        static string AssetUrl(string version){return Downloads+"v"+version+"/LoLReady.exe";}
        internal static UpdateInfo ParseRelease(object data,string installed){
            var none=new UpdateInfo{Binary=true,Version=installed};
            if(!(Json.Get(data,"draft") is bool)||!(Json.Get(data,"prerelease") is bool))throw new IOException("Invalid release metadata.");
            if(Json.True(Json.Get(data,"draft"))||Json.True(Json.Get(data,"prerelease")))return none;
            string tag=Json.Str(Json.Get(data,"tag_name"));
            if(!Tag.IsMatch(tag)||!ValidVersion(tag.Substring(1)))throw new IOException("Invalid release tag.");
            string version=tag.Substring(1);
            if(!GitUpdater.NeedsRebuild(version,installed))return none;
            UpdateInfo result=null;
            foreach(var asset in Json.Arr(Json.Get(data,"assets"))){
                if(Json.Str(Json.Get(asset,"name"))!="LoLReady.exe")continue;
                if(result!=null)throw new IOException("Duplicate executable asset.");
                string hash=Json.Str(Json.Get(asset,"digest"));
                long size=Json.Int(Json.Get(asset,"size"));
                if(!hash.StartsWith("sha256:",StringComparison.Ordinal)||!ValidAsset(hash.Substring(7),size)||
                    Json.Str(Json.Get(asset,"state"))!="uploaded"||
                    Json.Str(Json.Get(asset,"browser_download_url"))!=AssetUrl(version))throw new IOException("Invalid release asset metadata.");
                result=new UpdateInfo{Binary=true,Version=version,Digest=hash.Substring(7),Size=size};
            }
            if(result==null)throw new IOException("Release executable missing.");
            return result;
        }
        static HttpWebRequest Request(Uri url,string accept){
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            var r=(HttpWebRequest)WebRequest.Create(url);
            r.UserAgent="LoLReady/"+GitUpdater.Version;r.Accept=accept;r.AllowAutoRedirect=false;
            r.Timeout=15000;r.ReadWriteTimeout=15000;
            return r;
        }
        static void CopyBounded(Stream input,Stream output,long max){
            byte[] buffer=new byte[32768];long total=0;int read;
            var elapsed=Stopwatch.StartNew();
            while((read=input.Read(buffer,0,buffer.Length))>0){
                total+=read;if(total>max||elapsed.ElapsedMilliseconds>120000)throw new IOException("Download exceeded limits.");
                output.Write(buffer,0,read);
            }
        }
        internal static UpdateInfo Check(){
            try{
                using(var response=(HttpWebResponse)Request(new Uri(Api),"application/vnd.github+json").GetResponse())
                using(var input=response.GetResponseStream())
                using(var buffer=new MemoryStream()){
                    if(response.StatusCode!=HttpStatusCode.OK)throw new IOException("Unexpected release response.");
                    CopyBounded(input,buffer,1024*1024);
                    return ParseRelease(new JavaScriptSerializer().DeserializeObject(Encoding.UTF8.GetString(buffer.ToArray())),GitUpdater.Version);
                }
            }catch(WebException ex){
                using(var response=ex.Response as HttpWebResponse){
                    if(response!=null&&response.StatusCode==HttpStatusCode.NotFound)return new UpdateInfo{Binary=true,Version=GitUpdater.Version,NoRelease=true};
                }
                throw;
            }
        }
        internal static bool AllowedRedirect(Uri url){
            return url!=null&&url.IsAbsoluteUri&&url.Scheme=="https"&&url.Port==443&&String.IsNullOrEmpty(url.UserInfo)&&
                (url.Host=="release-assets.githubusercontent.com"||url.Host=="objects.githubusercontent.com"||url.Host=="github-releases.githubusercontent.com");
        }
        static void Download(UpdateInfo info,string path){
            Uri url=new Uri(AssetUrl(info.Version));
            for(int i=0;i<5;i++){
                using(var response=(HttpWebResponse)Request(url,"application/octet-stream").GetResponse()){
                    int code=(int)response.StatusCode;
                    if(code==301||code==302||code==303||code==307||code==308){
                        Uri next;if(!Uri.TryCreate(url,response.Headers["Location"],out next)||!AllowedRedirect(next))throw new IOException("Untrusted asset redirect.");
                        url=next;continue;
                    }
                    if(code!=200||(response.ContentLength>=0&&response.ContentLength!=info.Size))throw new IOException("Unexpected asset response.");
                    using(var input=response.GetResponseStream())
                    using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))CopyBounded(input,file,info.Size);
                    return;
                }
            }
            throw new IOException("Too many asset redirects.");
        }
        internal static string Hash(string path){
            using(var sha=SHA256.Create())using(var file=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","").ToLowerInvariant();
        }
        internal static bool VerifyPayload(string path,string digest,long size){
            return ValidAsset(digest,size)&&File.Exists(path)&&new FileInfo(path).Length==size&&Hash(path)==digest;
        }
        internal static bool MatchesVersion(string path,string expected){
            var f=FileVersionInfo.GetVersionInfo(path);
            return new System.Version(f.FileMajorPart,f.FileMinorPart,f.FileBuildPart).ToString()==expected&&f.FilePrivatePart==0;
        }
        static void TestExecutable(string path,string stage){
            using(var p=Process.Start(new ProcessStartInfo(path,"--self-test"){WorkingDirectory=stage,UseShellExecute=false,CreateNoWindow=true})){
                if(p==null)throw new IOException("Self-test could not start.");
                if(!p.WaitForExit(90000)){try{p.Kill();}catch{}throw new IOException("Self-test timed out.");}
                string report=Path.Combine(stage,"test-result.txt");
                if(p.ExitCode!=0||!File.Exists(report)||File.ReadAllText(report)!="PASS - all self-tests passed.")throw new IOException("Release self-test failed.");
            }
        }
        internal static void ReplaceExecutable(string staged,string installed,string backup){
            for(int i=0;;i++){
                try{File.Replace(staged,installed,backup);return;}
                catch(IOException){if(i>=7||!File.Exists(staged)||!File.Exists(installed))throw;}
                catch(UnauthorizedAccessException){if(i>=7||!File.Exists(staged)||!File.Exists(installed))throw;}
                System.Threading.Thread.Sleep(750);
            }
        }
        internal static void Launch(UpdateInfo info){
            if(GitUpdater.IsSourceCheckout||info==null||!info.Binary||!info.Available||!ValidVersion(info.Version)||GitUpdater.UpdateInProgress())throw new IOException("Invalid release update.");
            if(!String.Equals(Path.GetFileName(Application.ExecutablePath),"LoLReady.exe",StringComparison.OrdinalIgnoreCase))throw new IOException("Start LoLReady.exe first.");
            string host=Path.Combine(GitUpdater.Root,"LoLReady.UpdateHost.exe");
            File.Copy(Application.ExecutablePath,host,true);
            using(var parent=Process.GetCurrentProcess())
            using(var p=Process.Start(new ProcessStartInfo(host,"--apply-release "+parent.Id+" "+info.Version+" "+info.Digest+" "+info.Size){WorkingDirectory=GitUpdater.Root,UseShellExecute=false})){
                if(p==null)throw new IOException("Could not start release updater.");
            }
        }
        internal static void Apply(string[] args){
            L.Language=Storage.Load(Storage.FileName).Language;
            bool acquired=false,installed=false,replacing=false;string stage=null;
            string target=Path.Combine(GitUpdater.Root,"LoLReady.exe"),backup=Path.Combine(GitUpdater.Root,"LoLReady.previous.exe");
            using(var mutex=new System.Threading.Mutex(false,GitUpdater.UpdateMutex)){
                try{
                    try{acquired=mutex.WaitOne(0);}catch(System.Threading.AbandonedMutexException){acquired=true;}
                    int pid;long size;
                    if(!acquired||GitUpdater.IsSourceCheckout||args.Length!=5||!Int32.TryParse(args[1],out pid)||pid<=0||
                        !ValidVersion(args[2])||!GitUpdater.NeedsRebuild(args[2],GitUpdater.Version)||!Int64.TryParse(args[4],out size)||!ValidAsset(args[3],size))throw new IOException("Invalid update arguments.");
                    try{using(var parent=Process.GetProcessById(pid)){if(!parent.WaitForExit(30000))throw new IOException("Application is still running.");}}catch(ArgumentException){}
                    if(!File.Exists(target)||!MatchesVersion(target,GitUpdater.Version))throw new IOException("Installed executable changed.");
                    var info=Check();
                    if(!info.Available||info.Version!=args[2]||info.Digest!=args[3]||info.Size!=size)throw new IOException("Release changed; check again.");
                    stage=Path.Combine(GitUpdater.Root,".lolready-update-"+Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(stage);string payload=Path.Combine(stage,"LoLReady.exe");
                    Download(info,payload);
                    if(!VerifyPayload(payload,info.Digest,info.Size)||!MatchesVersion(payload,info.Version))throw new IOException("Release integrity or version check failed.");
                    TestExecutable(payload,stage);
                    if(!VerifyPayload(payload,info.Digest,info.Size))throw new IOException("Release changed after self-test.");
                    replacing=true;ReplaceExecutable(payload,target,backup);installed=true;
                }catch(Exception ex){
                    GitUpdater.WriteDiagnostic("Release update: "+ex.GetType().Name+": "+ex.Message);
                    if(replacing&&!installed&&!File.Exists(target)&&File.Exists(backup))try{File.Move(backup,target);}catch(Exception restore){GitUpdater.WriteDiagnostic("Restore: "+restore.Message);}
                }finally{
                    if(stage!=null)try{Directory.Delete(stage,true);}catch{}
                    if(acquired)mutex.ReleaseMutex();
                }
            }
            if(installed)try{
                using(var p=Process.Start(new ProcessStartInfo(target){WorkingDirectory=GitUpdater.Root,UseShellExecute=false})){if(p==null)throw new IOException("App could not be started.");}
                return;
            }catch(Exception ex){GitUpdater.WriteDiagnostic(ex.Message);}
            SilentDialog.Show(null,L.T("Software update"),L.T(installed?"Update installed. Start LoLReady.exe manually.":"Update failed. Settings were preserved. Check update.log and retry."));
            Environment.ExitCode=1;
        }
    }
}
