using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace LoLReady {
    public interface IClient { object Request(string method, string path, object body = null); }
    public static class Json {
        public static Dictionary<string, object> Obj(object value) { return value as Dictionary<string, object> ?? new Dictionary<string, object>(); }
        public static object Get(object value, string key) { object result; return Obj(value).TryGetValue(key, out result) ? result : null; }
        public static IEnumerable<object> Arr(object value) { var a = value as IEnumerable; return a == null || value is string || value is IDictionary ? Enumerable.Empty<object>() : a.Cast<object>(); }
        public static string Str(object value) { return value == null ? "" : Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture); }
        public static int Int(object value, int fallback = 0) { int n; return Int32.TryParse(Str(value), out n) ? n : fallback; }
        public static bool True(object value) { return value is bool && (bool)value; }
        public static Dictionary<string, object> Body(int id, bool? completed = null) {
            var d = new Dictionary<string, object> { {"championId", id} };
            if (completed.HasValue) d["completed"] = completed.Value;
            return d;
        }
    }
    // The standard roster contains base IDs, while Classic variants may share display names.
    // Do not let variant rows overwrite the IDs used by normal pick/ban preferences.
    internal static class ChampionRoster {
        internal static bool IsStandard(int id){return id>0&&id<10000;}
        internal static Dictionary<string,int> FromClient(object rows){
            var roster=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            foreach(var row in Json.Arr(rows)){
                string name=Json.Str(Json.Get(row,"name"));int id=Json.Int(Json.Get(row,"id"));
                if(IsStandard(id)&&!String.IsNullOrWhiteSpace(name))roster[name]=id;
            }
            return roster;
        }
        internal static Dictionary<string,int> RepairCached(Dictionary<string,int> previous){
            var roster=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            if(previous==null)return roster;
            // Older releases wrote Classic IDs (60000 + base ID) under the regular champion name.
            // Keep names/preferences while recovering those known legacy IDs; live data replaces them.
            foreach(var pair in previous)
                if(!String.IsNullOrWhiteSpace(pair.Key)&&pair.Value>=60001&&pair.Value<=60999)
                    roster[pair.Key]=pair.Value-60000;
            foreach(var pair in previous)
                if(!String.IsNullOrWhiteSpace(pair.Key)&&IsStandard(pair.Value))roster[pair.Key]=pair.Value;
            return roster;
        }
    }
    internal static class ChampionPreference {
        internal static int StoredId(string token){int id;return Int32.TryParse(token,out id)&&ChampionRoster.IsStandard(id)?id:0;}
        internal static string Token(int[] ids,string[] names,int index){
            if(ids!=null&&index<ids.Length&&ChampionRoster.IsStandard(ids[index]))return ids[index].ToString();
            return names!=null&&index<names.Length?names[index]??"":"";
        }
        internal static int Resolve(string token,Dictionary<string,int> roster){
            int id=StoredId(token);if(id>0)return roster.Values.Contains(id)?id:0;
            return roster.TryGetValue(token??"",out id)&&ChampionRoster.IsStandard(id)?id:0;
        }
        internal static int ResolveLegacy(string token,Dictionary<string,int> roster,Dictionary<int,string> english,Dictionary<int,string> localized){
            int id=Resolve(token,roster);if(id>0||StoredId(token)>0||String.IsNullOrWhiteSpace(token))return id;
            var matches=english.Concat(localized).Where(x=>String.Equals(x.Value,token,StringComparison.OrdinalIgnoreCase)&&roster.Values.Contains(x.Key)).Select(x=>x.Key).Distinct().Take(2).ToArray();
            return matches.Length==1?matches[0]:0;
        }
    }
    public sealed class Lcu : IClient {
        readonly int port;
        readonly string authorization;
        readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };
        public Lcu(string file) {
            string[] parts;
            using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var sr = new StreamReader(fs, Encoding.UTF8)) parts = sr.ReadToEnd().Trim().Split(':');
            int p, pid;
            if (parts.Length != 5 || !(parts[0].Equals("LeagueClient", StringComparison.OrdinalIgnoreCase) || parts[0].Equals("LeagueClientUx", StringComparison.OrdinalIgnoreCase)) ||
                !Int32.TryParse(parts[1], out pid) || pid <= 0 || !Int32.TryParse(parts[2], out p) || p <= 0 || p > 65535 || parts[3].Length == 0 || parts[4] != "https")
                throw new InvalidDataException("Invalid lockfile.");
            port = p;
            authorization = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("riot:" + parts[3]));
        }
        // Separate serializer and request context for the read-only identity worker.
        Lcu(int port,string authorization){this.port=port;this.authorization=authorization;}
        internal Lcu CreatePeer(){return new Lcu(port,authorization);}
        internal int LastStatusCode {get;private set;}
        public object Request(string method, string path, object body = null) {
            LastStatusCode=0;
            // Request-scoped acceptance of Riot's self-signed LCU certificate.
            // Fixed loopback host only; no proxy, no redirects.
            var req = (HttpWebRequest)WebRequest.Create("https://127.0.0.1:" + port + path);
            req.Method = method; req.Proxy = null; req.AllowAutoRedirect = false;
            req.Timeout = 2200; req.ReadWriteTimeout = 2200;
            req.ServerCertificateValidationCallback = (s,c,ch,e) => true;
            req.Headers[HttpRequestHeader.Authorization] = authorization;
            req.Accept = "application/json";
            if (body != null || method == "POST" || method == "PATCH") {
                byte[] bytes = body == null ? new byte[0] : Encoding.UTF8.GetBytes(json.Serialize(body));
                req.ContentType = "application/json"; req.ContentLength = bytes.Length;
                if (bytes.Length > 0) using (var stream = req.GetRequestStream()) stream.Write(bytes,0,bytes.Length);
            }
            using(var response = (HttpWebResponse)req.GetResponse()) {
                LastStatusCode=(int)response.StatusCode;
                if ((int)response.StatusCode < 200 || (int)response.StatusCode >= 300) throw new IOException("LCU HTTP " + (int)response.StatusCode);
                using(var stream = new StreamReader(response.GetResponseStream(), Encoding.UTF8)) {
                    string raw = stream.ReadToEnd();
                    return String.IsNullOrWhiteSpace(raw) ? null : json.DeserializeObject(raw);
                }
            }
        }
        volatile Dictionary<int,string> portraitPaths=new Dictionary<int,string>();
        public void SetPortraitPaths(object rows){
            var paths=new Dictionary<int,string>();
            foreach(var row in Json.Arr(rows)){
                int id=Json.Int(Json.Get(row,"id"));string path=Json.Str(Json.Get(row,"squarePortraitPath"));
                if(id>0&&path.StartsWith("/lol-game-data/assets/",StringComparison.OrdinalIgnoreCase)&&path.IndexOf("..",StringComparison.Ordinal)<0&&path.IndexOfAny(new[]{'?', '#', '\\'})<0)paths[id]=path;
            }
            portraitPaths=paths;
        }
        public byte[] ChampionPortrait(int id){
            if(id<=0||id>100000)throw new ArgumentOutOfRangeException("id");
            string actual;portraitPaths.TryGetValue(id,out actual);
            var candidates=new[]{actual,"/lol-game-data/assets/v1/champion-icons/"+id+".png","/lol-game-data/assets/champion-icons/"+id+".png"};
            foreach(string path in candidates.Where(x=>!String.IsNullOrEmpty(x)).Distinct()){
                try{
                    var req=(HttpWebRequest)WebRequest.Create("https://127.0.0.1:"+port+path);
                    req.Method="GET";req.Proxy=null;req.AllowAutoRedirect=false;req.Timeout=3500;req.ReadWriteTimeout=3500;
                    req.ServerCertificateValidationCallback=(s,c,ch,e)=>true;req.Headers[HttpRequestHeader.Authorization]=authorization;req.Accept="image/png,image/jpeg,image/*";
                    using(var response=(HttpWebResponse)req.GetResponse()){
                        if((int)response.StatusCode!=200||response.ContentLength>524288)continue;
                        using(var src=response.GetResponseStream())using(var dst=new MemoryStream()){
                            byte[] buffer=new byte[8192];int n;
                            while((n=src.Read(buffer,0,buffer.Length))>0){if(dst.Length+n>524288)throw new InvalidDataException("Portrait too big");dst.Write(buffer,0,n);}
                            var raw=dst.ToArray();if(raw.Length>=8&&((raw[0]==137&&raw[1]==80&&raw[2]==78&&raw[3]==71)||(raw[0]==255&&raw[1]==216&&raw[2]==255)))return raw;
                        }
                    }
                }catch(WebException ex){if(ex.Response!=null)ex.Response.Close();}
                catch(IOException){}
            }
            throw new IOException("Portrait unavailable");
        }
        public static string Discover(string custom) {
            if (!String.IsNullOrWhiteSpace(custom)) {
                var path = custom.Trim().Trim('"');
                if (path.StartsWith(@"\\") || path.StartsWith("//")) return null;
                if (Directory.Exists(path)) path = Path.Combine(path, "lockfile");
                return File.Exists(path) ? path : null;
            }
            foreach (string name in new[]{"LeagueClientUx","LeagueClient"}) {
                foreach (Process process in Process.GetProcessesByName(name)) {
                    using (process) {
                        try {
                            string path = Path.Combine(Path.GetDirectoryName(process.MainModule.FileName), "lockfile");
                            if (File.Exists(path)) return path;
                        } catch (Exception) {}
                    }
                }
            }
            foreach (var drive in DriveInfo.GetDrives()) {
                try {
                    if (drive.DriveType != DriveType.Fixed) continue;
                    string path = Path.Combine(drive.RootDirectory.FullName, @"Riot Games\League of Legends\lockfile");
                    if (File.Exists(path)) return path;
                } catch (Exception) {}
            }
            return null;
        }
    }
    public sealed class Options {
        public bool Accept, Pick, Lock, Ban;
        public int[] Picks = new int[0], Bans = new int[0];
        public string Path = "";
    }
    public sealed class Engine {
        public const string PhaseApi = "/lol-gameflow/v1/gameflow-phase";
        public const string ReadyApi = "/lol-matchmaking/v1/ready-check";
        public const string SessionApi = "/lol-champ-select/v1/session";
        public const string Pickable = "/lol-champ-select/v1/pickable-champion-ids";
        public const string Bannable = "/lol-champ-select/v1/bannable-champion-ids";
        public const string AltBase = "/lol-lobby-team-builder/champ-select/v1";
        public const string Champions = "/lol-game-data/assets/v1/champion-summary.json";
        readonly Action<string> log;
        readonly Func<int,string> name;
        readonly Func<double> clock;
        readonly Action<int,string> pickWarning;
        bool pickPaused;
        string phase = "";
        bool accepted;
        double readyTimer = -1;
        double lastAction = -100;
        readonly HashSet<int> finished = new HashSet<int>();
        readonly HashSet<int> banNotices = new HashSet<int>();
        readonly Dictionary<int,int> banPoolMisses = new Dictionary<int,int>();
        string banWaitPhase;
        readonly Dictionary<int, Pending> pending = new Dictionary<int, Pending>();
        sealed class Pending { public int Target, Attempts; public string Kind; public double Sent; }
        public Engine(Action<string> logger, Func<int,string> names, Func<double> time = null, Action<int,string> onPickWarning = null) {
            log=logger; name=names; pickWarning=onPickWarning; var sw=Stopwatch.StartNew(); clock=time ?? (()=>sw.Elapsed.TotalSeconds);
        }
        static string S(object o,string k) { return Json.Str(Json.Get(o,k)); }
        static int I(object o,string k,int f=0) { return Json.Int(Json.Get(o,k),f); }
        static bool B(object o,string k) { return Json.True(Json.Get(o,k)); }
        static IEnumerable<object> Actions(object session) { return Json.Arr(Json.Get(session,"actions")).SelectMany(Json.Arr); }
        static HashSet<int> Ids(object raw) { return new HashSet<int>(Json.Arr(raw).Select(x=>Json.Int(x)).Where(x=>x>0)); }
        public static string PhaseName(string p) {
            switch(p) { case "None":return "Idle"; case "Lobby":return "In lobby"; case "Matchmaking":return "Finding match";
                case "ReadyCheck":return "Match found"; case "ChampSelect":return "Champion selection"; case "GameStart":return "Game starting";
                case "InProgress":return "In game"; case "Reconnect":return "Reconnect"; case "PreEndOfGame":case "EndOfGame":return "End of game";
                default:return p; }
        }
        public string Tick(IClient api, Options opt, Func<string,bool> enabled) {
            string p = Json.Str(api.Request("GET",PhaseApi));
            if (p!=phase) {
                if (pending.Values.Any(x=>x.Kind!="select")) log("Previous action was not verified by the client.");
                pending.Clear();finished.Clear();banNotices.Clear();banPoolMisses.Clear();banWaitPhase=null;pickPaused=false;accepted=false;readyTimer=-1;lastAction=-100;phase=p;
                log("Status: "+PhaseName(p));
            }
            double now=clock();
            if (p=="ReadyCheck" && opt.Accept) {
                var r=api.Request("GET",ReadyApi);
                double timer;
                if (Double.TryParse(Json.Str(Json.Get(r,"timer")), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture,out timer)) {
                    if (readyTimer>=0 && timer<readyTimer-2) accepted=false;
                    readyTimer=timer;
                }
                if (!accepted && S(r,"state")=="InProgress" && S(r,"playerResponse")=="None" && enabled("accept")) {
                    api.Request("POST",ReadyApi+"/accept"); accepted=true; log("Match accepted.");
                }
            } else if (p=="ChampSelect" && (pending.Count>0 || opt.Pick || opt.Ban)) {
                var session=api.Request("GET",SessionApi);
                int cell=I(session,"localPlayerCellId",-1);
                if(cell<0)return p;
                string timerPhase=S(Json.Get(session,"timer"),"phase");
                var all=Actions(session).ToList();
                var mine=all.Where(a=>I(a,"actorCellId",-1)==cell && (S(a,"type")=="pick" || S(a,"type")=="ban") && I(a,"id",-1)>=0).ToList();
                // A confirmed conflict can appear before our own turn or after a hover.
                // Never auto-replace or lock a different champion after such a conflict.
                int primary=opt.Picks.FirstOrDefault(x=>x>0);
                if(!pickPaused&&opt.Pick&&primary>0&&enabled("pick")) {
                    foreach(var action in mine.Where(a=>S(a,"type")=="pick"&&!B(a,"completed"))) {
                        int current=I(action,"championId");
                        if(current>0&&current!=primary)continue; // preserve manual choices
                        string reason=PickConflict(session,all,cell,primary);
                        if(reason!=null){PausePick(mine,primary,reason);break;}
                    }
                }
                foreach(var action in mine) {
                    int aid=I(action,"id"); Pending old;
                    if(!pending.TryGetValue(aid,out old))continue;
                    int current=I(action,"championId");
                    if((old.Kind=="select" || old.Kind=="banSelect") && current==old.Target) {
                        pending.Remove(aid);
                        if(old.Kind=="banSelect"){
                            if(B(action,"completed")){finished.Add(aid);log("Champion banned: "+name(current));}
                            else log("Champion hovered for ban: "+name(current));
                        }else log("Champion selected: "+name(current));
                    } else if(old.Kind=="banSelect" && (current>0 || B(action,"completed"))) {
                        // The client or player chose something else; do not overwrite it.
                        pending.Remove(aid);finished.Add(aid);log("Manual selection preserved.");
                    } else if((old.Kind=="lock"||old.Kind=="ban") && B(action,"completed")) {
                        pending.Remove(aid);finished.Add(aid);
                        if(current==old.Target)log((old.Kind=="ban"?"Champion banned: ":"Champion locked: ")+name(current));
                        else log("Action completed with a different champion.");
                    } else if((old.Kind=="lock" || old.Kind=="ban") && current>0 && current!=old.Target) {
                        pending.Remove(aid);log("Selection changed; previous lock-in cancelled.");
                    } else if(old.Attempts>=3 && now-old.Sent>=1.8) {
                        pending.Remove(aid);finished.Add(aid);log((old.Kind=="ban"||old.Kind=="banSelect"?"Ban":"Action")+" could not be verified; complete manually in the client.");
                    }
                }
                if(now-lastAction<0.8)return p;
                foreach(var action in mine.Where(a=>B(a,"isInProgress")&&!B(a,"completed"))) {
                    int id=I(action,"id"), current=I(action,"championId"); string type=S(action,"type");
                    if(finished.Contains(id))continue;
                    Pending old; pending.TryGetValue(id,out old);
                    if(old!=null && (now-old.Sent<1.8 || old.Attempts>=3))continue;
                    if(old!=null&&(old.Kind=="ban"||old.Kind=="banSelect"))log("Ban not yet verified: action="+id+", champion="+current+", completed="+B(action,"completed")+".");
                    string url=SessionApi+"/actions/"+id;
                    if(type=="ban" && opt.Ban && enabled("ban")) {
                        if(Json.Get(action,"isAllyAction")!=null&&!B(action,"isAllyAction"))continue;
                        // An action may already be marked in progress during PLANNING.
                        // Only BAN_PICK permits ban writes or consumes the ban retry budget.
                        if(timerPhase!="BAN_PICK"){
                            if(banWaitPhase!=timerPhase){
                                banWaitPhase=timerPhase;
                                log("Waiting for ban phase.");
                                log("Ban diagnostics: waiting timer="+(timerPhase.Length==0?"unknown":timerPhase)+".");
                            }
                            continue;
                        }
                        banWaitPhase=null;
                        if(opt.Bans.Length==0){if(banNotices.Add(id))log("Ban preference empty or unknown; ban manually.");continue;}
                        if(banNotices.Add(id)){
                            log("Your ban turn; checking available preferences.");
                            log("Ban diagnostics: action="+id+", cell="+cell+", preferences="+String.Join(",",opt.Bans)+", timer="+timerPhase+".");
                        }
                        HashSet<int> allowed=new HashSet<int>();
                        if(current==0){
                            allowed=ReadBanPool(api);
                            if(allowed.Count==0){
                                int misses;banPoolMisses.TryGetValue(id,out misses);
                                banPoolMisses[id]=++misses;
                                if(misses==1){
                                    log("Ban list unavailable; retrying.");
                                    lastAction=now;continue;
                                }
                                if(old!=null&&old.Kind=="ban"){
                                    pending.Remove(id);finished.Add(id);
                                    log("Ban could not be verified; complete manually in the client.");continue;
                                }
                            }else if(old==null)banPoolMisses.Remove(id);
                        }
                        // Don't take away a teammate's hovered champion or our own pick preference.
                        var protectedIds=new HashSet<int>(opt.Picks);
                        foreach(var a in all.Where(a=>B(a,"completed")&&S(a,"type")=="ban"&&I(a,"id",-1)!=id))
                            protectedIds.Add(I(a,"championId"));
                        var bans=Json.Get(session,"bans");
                        protectedIds.UnionWith(Ids(Json.Get(bans,"myTeamBans")));
                        protectedIds.UnionWith(Ids(Json.Get(bans,"theirTeamBans")));
                        foreach(var a in all.Where(a=>S(a,"type")=="pick" && I(a,"actorCellId",-1)!=cell)) {
                            int ally=I(a,"actorCellId",-1);
                            if(Json.Arr(Json.Get(session,"myTeam")).Any(t=>I(t,"cellId",-2)==ally)) protectedIds.Add(I(a,"championId"));
                        }
                        foreach(var t in Json.Arr(Json.Get(session,"myTeam"))) {
                            if(I(t,"cellId",-1)!=cell) { protectedIds.Add(I(t,"championId")); protectedIds.Add(I(t,"championPickIntent")); }
                        }
                        bool needsPreview=current==0&&allowed.Count==0;
                        int target=current>0 && opt.Bans.Contains(current) && !protectedIds.Contains(current) ? current : current>0 ? 0 :
                            opt.Bans.FirstOrDefault(x=>x>0&&(needsPreview||allowed.Contains(x))&&!protectedIds.Contains(x));
                        if(old!=null&&old.Kind=="banSelect"&&current==0){
                            // Keep a single candidate until the client confirms or rejects the preview.
                            target=opt.Bans.Contains(old.Target)&&!protectedIds.Contains(old.Target)&&(needsPreview||allowed.Contains(old.Target))?old.Target:0;
                            needsPreview=true;
                        }
                        if(target<=0){if(!finished.Contains(id)){log("No eligible ban preference or teammate selection protected; ban manually.");finished.Add(id);}continue;}
                        if(!enabled("ban"))continue;
                        if(needsPreview){
                            if(old==null)log("Ban list unavailable; checking preference with client.");
                            SendBanPreview(api,action,cell,id,target,old,now);
                        }else SendBan(api,action,cell,id,target,old,now);
                        break;
                    }
                    if(type=="pick" && !pickPaused && opt.Pick && primary>0 && enabled("pick")) {
                        if(current==0) {
                            var allowed=Ids(api.Request("GET",Pickable));
                            // An empty list is not proof that the champion is unavailable.
                            if(allowed.Count==0||!enabled("pick"))continue;
                            if(!allowed.Contains(primary)){PausePick(mine,primary,"Preferred champion unavailable");continue;}
                            Send(api,url,id,primary,"select",old,now);break;
                        }
                        if(!opt.Picks.Contains(current)) { if(old!=null)pending.Remove(id);finished.Add(id);log("Manual selection preserved.");continue; }
                        if(opt.Lock && enabled("lock") && enabled("pick")) { Send(api,url,id,current,"lock",old,now);break; }
                    }
                }
            }
            return p;
        }
        static string PickConflict(object session,List<object> all,int cell,int champion){
            if(all.Any(a=>S(a,"type")=="pick"&&B(a,"completed")&&I(a,"actorCellId",-1)!=cell&&I(a,"championId")==champion))
                return "Champion already picked";
            var bans=Json.Get(session,"bans");
            if(all.Any(a=>S(a,"type")=="ban"&&B(a,"completed")&&I(a,"championId")==champion)||
               Ids(Json.Get(bans,"myTeamBans")).Contains(champion)||Ids(Json.Get(bans,"theirTeamBans")).Contains(champion))
                return "Champion already banned";
            return null;
        }
        void PausePick(IEnumerable<object> mine,int champion,string reason){
            pickPaused=true;
            foreach(var action in mine.Where(a=>S(a,"type")=="pick")) {
                int id=I(action,"id");pending.Remove(id);finished.Add(id);
            }
            log(reason+": "+name(champion));
            if(pickWarning!=null)pickWarning(champion,reason);
        }
        HashSet<int> ReadBanPool(IClient api){
            foreach(string route in new[]{Bannable,AltBase+"/bannable-champion-ids"}){
                try{
                    object raw=api.Request("GET",route);var ids=Ids(raw);
                    log("Ban diagnostics: "+(route==Bannable?"standard":"alternate")+" pool="+ids.Count+", "+(raw==null?"null":raw is IDictionary?"object":raw is IEnumerable&&!(raw is string)?"array":"scalar")+HttpStatus(api)+".");
                    if(ids.Count>0){if(route!=Bannable)log("Ban list retrieved from alternate LCU route.");return ids;}
                }
                catch(WebException ex){var resp=ex.Response as HttpWebResponse;if(resp==null)throw;int code=(int)resp.StatusCode;resp.Close();if(code==401||code==403)throw;log("Ban list response HTTP "+code+".");}
            }
            return new HashSet<int>();
        }
        static string HttpStatus(IClient api){
            var lcu=api as Lcu;return lcu!=null&&lcu.LastStatusCode>0?", HTTP "+lcu.LastStatusCode:"";
        }
        // Preserve the actual action metadata; never invent a cell, turn, duration or ally flag.
        internal static Dictionary<string,object> BanActionBody(object action,int target,bool completed){
            var body=new Dictionary<string,object>();
            foreach(string key in new[]{"id","actorCellId","type","isAllyAction","isInProgress","pickTurn","duration"}){
                object value=Json.Get(action,key);if(value!=null)body[key]=value;
            }
            body["championId"]=target;body["completed"]=completed;
            return body;
        }
        object AlternateBanAction(IClient api,int cell,int id,int current){
            try{
                var alt=api.Request("GET",AltBase+"/session");
                if(S(Json.Get(alt,"timer"),"phase")!="BAN_PICK"){log("Ban diagnostics: alternate timer is not BAN_PICK.");return null;}
                if(I(alt,"localPlayerCellId",-1)!=cell){log("Ban diagnostics: alternate local cell does not match.");return null;}
                var same=Actions(alt).FirstOrDefault(a=>I(a,"id",-1)==id&&I(a,"actorCellId",-2)==cell&&S(a,"type")=="ban");
                if(same==null){log("Ban diagnostics: alternate action unavailable.");return null;}
                log("Ban diagnostics: alternate action="+id+", champion="+I(same,"championId")+", active="+B(same,"isInProgress")+", completed="+B(same,"completed")+".");
                return B(same,"isInProgress")&&!B(same,"completed")&&I(same,"championId")==current&&(Json.Get(same,"isAllyAction")==null||B(same,"isAllyAction"))?same:null;
            }catch(WebException ex){
                var resp=ex.Response as HttpWebResponse;if(resp==null)throw;
                int status=(int)resp.StatusCode;resp.Close();
                log("Ban diagnostics: alternate session HTTP "+status+".");
                if(status==401||status==403)throw;
                return null;
            }
        }
        void SendBanPreview(IClient api,object action,int cell,int id,int target,Pending old,double now){
            int attempts=old!=null&&old.Kind=="banSelect"&&old.Target==target?old.Attempts+1:1;
            if(attempts>3)return;
            pending[id]=new Pending{Target=target,Attempts=attempts,Kind="banSelect",Sent=now};
            lastAction=now;
            string route=SessionApi+"/actions/"+id;
            object snapshot=action;
            try{
                if(attempts==2){
                    var alternate=AlternateBanAction(api,cell,id,I(action,"championId"));
                    if(alternate!=null){snapshot=alternate;route=AltBase+"/session/actions/"+id;}
                }
                // Never complete an unverified preview. Try the full action before a minimal hover.
                bool full=attempts<3&&(attempts==1||route.StartsWith(AltBase));
                api.Request("PATCH",route,full?BanActionBody(snapshot,target,false):Json.Body(target));
                log("Ban diagnostics: preview "+attempts+"/3, "+(route.StartsWith(AltBase)?"alternate":"standard")+", "+(full?"full":"minimal")+", champion="+target+HttpStatus(api)+".");
            }catch(WebException ex){
                var resp=ex.Response as HttpWebResponse;if(resp==null)throw;
                int status=(int)resp.StatusCode;resp.Close();
                log("Ban diagnostics: preview "+attempts+"/3 HTTP "+status+".");
                if(status==401||status==403)throw;
                if(status>=400&&status<500){
                    pending.Remove(id);finished.Add(id);
                    log("Ban could not be verified; complete manually in the client.");
                }
            }
        }
        void SendBan(IClient api,object action,int cell,int id,int target,Pending old,double now){
            int attempts=old!=null&&old.Target==target&&old.Kind=="ban"?old.Attempts+1:1;
            if(attempts>3)return;
            pending[id]=new Pending{Target=target,Attempts=attempts,Kind="ban",Sent=now};
            lastAction=now;
            string route=SessionApi+"/actions/"+id;
            object snapshot=action;
            try{
                if(attempts==2){
                    var alternate=AlternateBanAction(api,cell,id,I(action,"championId"));
                    if(alternate!=null){snapshot=alternate;route=AltBase+"/session/actions/"+id;}
                }
                // The separate completion endpoint is used only after the selected champion is observed.
                if((attempts==1||attempts==3)&&I(action,"championId")==target){
                    api.Request("POST",route+"/complete",Json.Body(target));
                    log("Ban "+attempts+"/3: completion request sent ("+name(target)+").");
                }else{
                    api.Request("PATCH",route,BanActionBody(snapshot,target,true));
                    log("Ban "+attempts+"/3: "+(route.StartsWith(AltBase)?"alternate":"standard")+" confirmation request ("+name(target)+").");
                }
                log("Ban diagnostics: confirmation "+attempts+"/3, "+(route.StartsWith(AltBase)?"alternate":"standard")+", champion="+target+HttpStatus(api)+".");
            }catch(WebException ex){
                var resp=ex.Response as HttpWebResponse;if(resp==null)throw;int status=(int)resp.StatusCode;resp.Close();
                log("Ban "+attempts+"/3: HTTP "+status+"; confirmation unavailable.");
                if(status==401||status==403)throw;
                if(status>=400&&status<500){
                    pending.Remove(id);finished.Add(id);
                    log("Ban could not be verified; complete manually in the client.");
                }
            }
        }
        void Send(IClient api,string url,int id,int target,string kind,Pending old,double now) {
            int attempts=old!=null&&old.Target==target&&old.Kind==kind?old.Attempts+1:1;
            if(attempts>3)return;
            pending[id]=new Pending {Target=target,Attempts=attempts,Kind=kind,Sent=now};
            lastAction=now;
            try {
                if(kind=="banSelect" && attempts==2) api.Request("PATCH",url,Json.Body(target,true));
                else if(kind=="select"||kind=="banSelect") api.Request("PATCH",url,Json.Body(target));
                else if(attempts==2) api.Request("POST",url+"/complete",Json.Body(target));
                else api.Request("PATCH",url,Json.Body(target,true));
                if(kind=="lock"||kind=="ban") log((kind=="ban"?"Ban":"Lock-in")+" request sent ("+attempts+"/3); awaiting confirmation.");
            } catch(WebException e) {
                var resp=e.Response as HttpWebResponse;
                if(resp==null)throw;
                int status=(int)resp.StatusCode;resp.Close();
                log("Action response HTTP "+status+"; confirmation unavailable.");
                if(status==401||status==403)throw;
            }
        }
    }
}
