using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace LoLReady {
    // Public static Riot CDN only. No local LCU credentials or API key are sent.
    internal sealed class PortraitSource {
        const string Host="https://ddragon.leagueoflegends.com";
        readonly object indexGate=new object();
        string version;
        Dictionary<int,string> files=new Dictionary<int,string>();
        DateTime retryAfter=DateTime.MinValue;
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
        static byte[] Download(string path,int limit){
            var request=(HttpWebRequest)WebRequest.Create(Host+path);
            request.ServicePoint.ConnectionLimit=4;request.AllowAutoRedirect=false;request.Timeout=3000;request.ReadWriteTimeout=3000;
            using(var response=(HttpWebResponse)request.GetResponse())
            using(var src=response.GetResponseStream())using(var dst=new MemoryStream()){
                if(response.StatusCode!=HttpStatusCode.OK||response.ContentLength>limit)throw new IOException("Unexpected asset response.");
                var buffer=new byte[8192];int n;
                while((n=src.Read(buffer,0,buffer.Length))>0){if(dst.Length+n>limit)throw new IOException("Asset too large.");dst.Write(buffer,0,n);}
                return dst.ToArray();
            }
        }
        public byte[] Get(int id){
            string vNow,file;
            lock(indexGate){
            if(version==null){
                if(DateTime.UtcNow<retryAfter)return null;
                try{
                    var serializer=new JavaScriptSerializer{MaxJsonLength=4*1024*1024};
                    var versions=serializer.DeserializeObject(Encoding.UTF8.GetString(Download("/api/versions.json",65536)));
                    var v=Json.Arr(versions).Select(Json.Str).FirstOrDefault(ValidVersion);
                    if(v==null)throw new IOException("Version missing.");
                    var index=ParseIndex(serializer.DeserializeObject(Encoding.UTF8.GetString(Download("/cdn/"+v+"/data/en_US/champion.json",4*1024*1024))));
                    if(index.Count==0)throw new IOException("Champion index missing.");
                    files=index;version=v;
                }catch{retryAfter=DateTime.UtcNow.AddSeconds(60);return null;}
            }
            if(!files.TryGetValue(id,out file))return null;vNow=version;
            }
            return Download("/cdn/"+vNow+"/img/champion/"+file,524288);
        }
    }
}
