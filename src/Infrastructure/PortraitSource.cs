using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace LoLReady {
    // Riot's public static CDN only. No LCU credentials or API key are sent.
    internal sealed class PortraitSource {
        const string Host="https://ddragon.leagueoflegends.com";
        readonly object indexGate=new object();
        readonly Func<string,int,byte[]> download;
        string[] versions=new string[0];
        readonly Dictionary<string,Dictionary<int,string>> indexes=new Dictionary<string,Dictionary<int,string>>();
        readonly Dictionary<string,DateTime> indexRetry=new Dictionary<string,DateTime>();
        DateTime refreshAfter=DateTime.MinValue;
        public PortraitSource(Func<string,int,byte[]> fetch=null){download=fetch??Download;}
        internal static bool ValidVersion(string value){return value!=null&&Regex.IsMatch(value,@"^[0-9]+\.[0-9]+\.[0-9]+$");}
        internal static Dictionary<int,string> ParseIndex(object data){
            var result=new Dictionary<int,string>();
            foreach(var item in Json.Obj(Json.Get(data,"data")).Values){
                int id=Json.Int(Json.Get(item,"key"));
                string name=Json.Str(Json.Get(Json.Get(item,"image"),"full"));
                if(id>0&&Regex.IsMatch(name,@"^[A-Za-z0-9_]+\.png$"))result[id]=name;
            }
            return result;
        }
        internal static string Locale(string language){
            switch(language){case "tr":return "tr_TR";case "es":return "es_ES";case "pt-BR":return "pt_BR";case "ko":return "ko_KR";case "vi":return "vi_VN";case "pl":return "pl_PL";case "zh-CN":return "zh_CN";case "de":return "de_DE";case "fr":return "fr_FR";case "ja":return "ja_JP";default:return "en_US";}
        }
        internal static Dictionary<int,string> ParseNames(object data){
            var result=new Dictionary<int,string>();
            foreach(var item in Json.Obj(Json.Get(data,"data")).Values){
                int id=Json.Int(Json.Get(item,"key"));string name=Json.Str(Json.Get(item,"name"));
                if(ChampionRoster.IsStandard(id)&&!String.IsNullOrWhiteSpace(name)&&name.Length<=100&&!name.Any(Char.IsControl))result[id]=name;
            }
            return result;
        }
        public Dictionary<int,string> GetNames(string language){
            string locale=Locale(language);
            foreach(string version in Versions()){
                try{var names=ParseNames(ReadJson("/cdn/"+version+"/data/"+locale+"/champion.json",4*1024*1024));if(names.Count>0)return names;}
                catch(FileNotFoundException){}catch(IOException){}
            }
            return new Dictionary<int,string>();
        }
        static byte[] Download(string path,int limit){
            var request=(HttpWebRequest)WebRequest.Create(Host+path);
            request.ServicePoint.ConnectionLimit=8;request.AllowAutoRedirect=false;request.Timeout=6000;request.ReadWriteTimeout=6000;
            try{
                using(var response=(HttpWebResponse)request.GetResponse())
                using(var src=response.GetResponseStream())using(var dst=new MemoryStream()){
                    if(response.StatusCode!=HttpStatusCode.OK||response.ContentLength>limit)throw new IOException("Unexpected asset response.");
                    var buffer=new byte[8192];int n;
                    while((n=src.Read(buffer,0,buffer.Length))>0){if(dst.Length+n>limit)throw new IOException("Asset too large.");dst.Write(buffer,0,n);}
                    return dst.ToArray();
                }
            }catch(WebException ex){
                var response=ex.Response as HttpWebResponse;
                bool missing=response!=null&&response.StatusCode==HttpStatusCode.NotFound;
                if(ex.Response!=null)ex.Response.Close();
                if(missing)throw new FileNotFoundException("CDN asset missing.");
                throw;
            }
        }
        object ReadJson(string path,int limit){
            return new JavaScriptSerializer{MaxJsonLength=4*1024*1024}.DeserializeObject(Encoding.UTF8.GetString(download(path,limit)));
        }
        string[] Versions(){
            lock(indexGate){
                if(DateTime.UtcNow>=refreshAfter){
                    refreshAfter=DateTime.UtcNow.AddSeconds(60);
                    try{
                        var next=Json.Arr(ReadJson("/api/versions.json",65536)).Select(Json.Str).Where(ValidVersion).Distinct().Take(3).ToArray();
                        if(next.Length==0)throw new IOException("Version missing.");
                        foreach(var key in indexes.Keys.Where(x=>!next.Contains(x)).ToArray())indexes.Remove(key);
                        foreach(var key in indexRetry.Keys.Where(x=>!next.Contains(x)).ToArray())indexRetry.Remove(key);
                        versions=next;refreshAfter=DateTime.UtcNow.AddMinutes(15);
                    }catch{if(versions.Length==0)throw;}
                }
                return versions;
            }
        }
        string Filename(string version,int id){
            lock(indexGate){
                Dictionary<int,string> index;DateTime until;
                if(!indexes.TryGetValue(version,out index)){
                    if(indexRetry.TryGetValue(version,out until)&&until>DateTime.UtcNow)return null;
                    try{
                        index=ParseIndex(ReadJson("/cdn/"+version+"/data/en_US/champion.json",4*1024*1024));
                        if(index.Count==0)throw new IOException("Champion index missing.");
                        indexes[version]=index;indexRetry.Remove(version);
                    }catch{indexRetry[version]=DateTime.UtcNow.AddSeconds(60);throw;}
                }
                string file;return index.TryGetValue(id,out file)?file:null;
            }
        }
        public byte[] Get(int id){
            // Earlier patch builds can supply a square image missing from the newest build.
            foreach(string version in Versions()){
                string file;
                try{file=Filename(version,id);}catch(WebException){throw;}catch(IOException){continue;}
                if(file==null)continue;
                try{return download("/cdn/"+version+"/img/champion/"+file,524288);}
                catch(WebException ex){
                    // Only retry another patch for a missing asset; network outages use local fallback.
                    var response=ex.Response as HttpWebResponse;
                    if(response==null||response.StatusCode!=HttpStatusCode.NotFound)throw;
                }
                catch(FileNotFoundException){continue;}
            }
            return null;
        }
    }
}
