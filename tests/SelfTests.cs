using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LoLReady {
    public static class SelfTests {
        sealed class Fake : IClient {
            public string Phase="ChampSelect",TimerPhase="BAN_PICK",AlternateTimerPhase=null;
            public Dictionary<string,object> Action = new Dictionary<string,object>{{"id",5},{"actorCellId",2},{"type","pick"},{"championId",0},{"completed",false},{"isInProgress",true}};
            public List<object> Other=new List<object>();
            public List<object> Team=new List<object>();
            public List<string> Writes=new List<string>();
            public bool Confirm=true,ApplyHover=true,RequireFullHover,AlternateOnlyHover,WrongAlternateCell;
            public List<string> WritePaths=new List<string>();
            public List<object> Bodies=new List<object>();
            public object BanPool=new object[]{99,103,157};
            public object PickPool=new object[]{99,103,157};
            public int EmptyBanReads,BanPoolReads;
            public Dictionary<string,object> Bans=new Dictionary<string,object>();
            public object Request(string method,string path,object body=null){
                if(method=="GET"){
                    if(path==Engine.PhaseApi)return Phase;
                    if(path==Engine.ReadyApi)return new Dictionary<string,object>{{"state","InProgress"},{"playerResponse","None"},{"timer",1}};
                    if(path==Engine.SessionApi||path==Engine.AltBase+"/session")return new Dictionary<string,object>{{"localPlayerCellId",WrongAlternateCell&&path.StartsWith(Engine.AltBase)?4:2},{"actions",new object[]{new object[]{Action}.Concat(Other).ToArray()}},{"myTeam",Team.ToArray()},{"bans",Bans},{"timer",new Dictionary<string,object>{{"phase",path.StartsWith(Engine.AltBase)&&AlternateTimerPhase!=null?AlternateTimerPhase:TimerPhase}}}};
                    if(path==Engine.Pickable)return PickPool;
                    if(path==Engine.Bannable||path==Engine.AltBase+"/bannable-champion-ids"){
                        BanPoolReads++;if(EmptyBanReads>0){EmptyBanReads--;return new object[0];}
                        return BanPool;
                    }
                    throw new Exception("Unexpected endpoint");
                }
                if(path==Engine.ReadyApi+"/accept"){Writes.Add("accept");return null;}
                int id=Json.Int(Json.Get(body,"championId"));bool complete=Json.True(Json.Get(body,"completed"))||path.EndsWith("/complete");
                Writes.Add(method+":"+id+":"+complete);WritePaths.Add(path);Bodies.Add(body);
                bool full=Json.Int(Json.Get(body,"id"),-1)==Json.Int(Json.Get(Action,"id"))&&Json.Int(Json.Get(body,"actorCellId"),-1)==Json.Int(Json.Get(Action,"actorCellId"))&&Json.Int(Json.Get(body,"duration"),-1)==Json.Int(Json.Get(Action,"duration"),-2)&&Json.True(Json.Get(body,"isAllyAction"))&&Json.True(Json.Get(body,"isInProgress"))&&Json.Int(Json.Get(body,"pickTurn"),-1)==Json.Int(Json.Get(Action,"pickTurn"),-2);
                if(complete||(ApplyHover&&(!RequireFullHover||full)&&(!AlternateOnlyHover||path.StartsWith(Engine.AltBase))))Action["championId"]=id;
                if(complete&&Confirm){Action["completed"]=true;Action["isInProgress"]=false;}
                return null;
            }
        }
        sealed class IdentityFixture : IClient {
            public int Calls;
            public object Request(string method,string path,object body=null){
                if(method!="GET"||path!="/lol-summoner/v1/current-summoner"||body!=null)throw new Exception("Unexpected identity request");
                Calls++;return new Dictionary<string,object>{{"gameName","Example"},{"tagLine","TR1"}};
            }
        }
        static void Check(bool condition,string test){if(!condition)throw new Exception(test);}
        static void ReleaseTests(){
            Check(ReleaseUpdater.MatchesVersion(System.Reflection.Assembly.GetExecutingAssembly().Location,GitUpdater.Version),"embedded executable version");
            var asset=new Dictionary<string,object>{{"name","LoLReady.exe"},{"digest","sha256:"+new string('a',64)},{"size",100},{"state","uploaded"},{"browser_download_url","https://github.com/Enkaren/LeagueLobbyAutomation/releases/download/v1.2.3/LoLReady.exe"}};
            var release=new Dictionary<string,object>{{"tag_name","v1.2.3"},{"draft",false},{"prerelease",false},{"assets",new object[]{asset}}};
            var result=ReleaseUpdater.ParseRelease(release,"1.2.2");
            Check(result.Binary&&result.Version=="1.2.3"&&result.Size==100&&result.Digest==new string('a',64),"release metadata");
            Check(ReleaseUpdater.ParseRelease(release,"1.2.3").Version=="1.2.3"&&ReleaseUpdater.ParseRelease(release,"1.2.4").Digest==null,"no same version or downgrade");
            release["prerelease"]=true;Check(ReleaseUpdater.ParseRelease(release,"1.2.2").Digest==null,"skip prerelease");release["prerelease"]=false;
            release["draft"]=true;Check(ReleaseUpdater.ParseRelease(release,"1.2.2").Digest==null,"skip draft");release["draft"]=false;
            foreach(string key in new[]{"digest","size","state","browser_download_url"}){
                object previous=asset[key];asset[key]="invalid";bool rejected=false;
                try{ReleaseUpdater.ParseRelease(release,"1.2.2");}catch(IOException){rejected=true;}
                Check(rejected,"reject bad release "+key);asset[key]=previous;
            }
            release["assets"]=new object[]{asset,asset};bool duplicate=false;
            try{ReleaseUpdater.ParseRelease(release,"1.2.2");}catch(IOException){duplicate=true;}
            Check(duplicate,"reject duplicate executable");
            Check(!ReleaseUpdater.ValidAsset(new string('a',64),0)&&!ReleaseUpdater.ValidAsset(new string('a',64),21*1024*1024),"asset size bound");
            Check(ReleaseUpdater.AllowedRedirect(new Uri("https://release-assets.githubusercontent.com/a"))&&!ReleaseUpdater.AllowedRedirect(new Uri("http://release-assets.githubusercontent.com/a"))&&!ReleaseUpdater.AllowedRedirect(new Uri("https://release-assets.githubusercontent.com.example.com/a")),"asset redirect allowlist");
            string temp=Path.Combine(Path.GetTempPath(),"LoLReady-release-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
            try{
                string incoming=Path.Combine(temp,"incoming.exe"),current=Path.Combine(temp,"current.exe"),backup=Path.Combine(temp,"old.exe");
                File.WriteAllText(incoming,"new");string digest=ReleaseUpdater.Hash(incoming);
                Check(ReleaseUpdater.VerifyPayload(incoming,digest,3),"valid release hash");
                File.WriteAllText(incoming,"bad");Check(!ReleaseUpdater.VerifyPayload(incoming,digest,3),"tampered release rejected");
                File.WriteAllText(incoming,"new");File.WriteAllText(current,"old");
                ReleaseUpdater.ReplaceExecutable(incoming,current,backup);
                Check(File.ReadAllText(current)=="new"&&File.ReadAllText(backup)=="old","atomic release replacement with backup");
            }finally{Directory.Delete(temp,true);}
        }
        static int CountGoldPixels(System.Drawing.Bitmap bitmap,System.Drawing.Rectangle area){
            int count=0;
            for(int y=area.Top;y<area.Bottom;y++)for(int x=area.Left;x<area.Right;x++){
                var pixel=bitmap.GetPixel(x,y);
                if(pixel.R>145&&pixel.G>105&&pixel.B<160&&pixel.R>pixel.G&&pixel.G>pixel.B)count++;
            }
            return count;
        }
        static void WarningPaintTest(){
            string oldLanguage=L.Language;
            try{
                foreach(string language in new[]{"en","tr"}){
                    L.Language=language;
                    using(var card=new StartupWarningCard())
                    using(var bitmap=new System.Drawing.Bitmap(card.Width,card.Height)){
                        card.DrawToBitmap(bitmap,new System.Drawing.Rectangle(0,0,card.Width,card.Height));
                        Check(CountGoldPixels(bitmap,StartupWarningCard.IconBounds(card.Size))>12,"warning icon paints");
                        Check(CountGoldPixels(bitmap,StartupWarningCard.TitleBounds(card.Size))>12,"warning heading paints in "+language);
                    }
                }
            }finally{L.Language=oldLanguage;}
        }
        public static void Run() {
            var identityClient=new IdentityFixture();
            Check(ClientIdentity.Read(identityClient)=="Example#TR1"&&identityClient.Calls==1,"single read-only identity request");
            Check(ClientIdentity.Parse(new Dictionary<string,object>{{"gameName","Example"},{"tagLine","TR1"},{"puuid","private"}})=="Example#TR1","Riot ID from local response");
            Check(ClientIdentity.Parse(new Dictionary<string,object>{{"gameName","Example"}})=="","no fabricated tagline");
            Check(ClientIdentity.Parse(new Dictionary<string,object>{{"gameName","Example#bad"},{"tagLine","TR1"}})=="","reject malformed identity");
            Check(ClientIdentity.Parse(null)=="","missing identity safe");
            Check(ClientIdentity.Parse(new Dictionary<string,object>{{"gameName","Çağrı"},{"tagLine","TR1"}})=="Çağrı#TR1","Unicode account identity");
            var rosterJson=new System.Web.Script.Serialization.JavaScriptSerializer();
            var mixed=rosterJson.DeserializeObject("[{\"id\":90,\"name\":\"Malzahar\"},{\"id\":60090,\"name\":\"Malzahar\"},{\"id\":60266,\"name\":\"Aatrox\"},{\"id\":266,\"name\":\"Aatrox\"},{\"id\":60020,\"name\":\"Classic only\"},{\"id\":157,\"name\":\"Yasuo\"}]");
            var standard=ChampionRoster.FromClient(mixed);
            Check(standard.Count==3&&standard["Malzahar"]==90&&standard["Aatrox"]==266&&standard["Yasuo"]==157,"standard roster ignores Classic duplicates in either order");
            var repaired=ChampionRoster.RepairCached(new Dictionary<string,int>{{"Malzahar",60090},{"Aatrox",60266},{"Yasuo",157},{"Unknown mode",75000}});
            Check(repaired.Count==3&&repaired["Malzahar"]==90&&repaired["Aatrox"]==266&&repaired["Yasuo"]==157,"legacy roster repairs Classic IDs without changing saved names");
            var duplicates=ChampionRoster.RepairCached(new Dictionary<string,int>{{"malzahar",60090},{"Malzahar",90}});
            Check(duplicates.Count==1&&duplicates["Malzahar"]==90,"canonical cached name wins");
            var owner=new System.Drawing.Rectangle(-1600,100,1000,700);
            var work=new System.Drawing.Rectangle(-1920,0,1920,1040);
            Check(DesktopIntegration.CenterWithin(owner,new System.Drawing.Size(500,300),work)==new System.Drawing.Point(-1350,300),"center on negative monitor");
            Check(DesktopIntegration.CenterWithin(new System.Drawing.Rectangle(-50,0,100,100),new System.Drawing.Size(500,300),work)==new System.Drawing.Point(-500,0),"clamp dialog to work area");
            string cache=Path.Combine(Path.GetTempPath(),"LoLReady-test-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(cache);
            try{
                using(var bitmap=new System.Drawing.Bitmap(16,16))bitmap.Save(Path.Combine(cache,"157.png"),System.Drawing.Imaging.ImageFormat.Png);
                using(var portraitCache=new PortraitCache(cache)){
                    portraitCache.Prefetch(new[]{157});
                    var until=DateTime.UtcNow.AddSeconds(5);
                    while(portraitCache.Get(157)==null&&DateTime.UtcNow<until)System.Threading.Thread.Sleep(20);
                    Check(portraitCache.Get(157)!=null,"cached portrait published before window creation");
                }
            }finally{Directory.Delete(cache,true);}
            using(var icon=DesktopIntegration.LoadBrandIcon(32))Check(icon.Width==32&&icon.Height==32,"embedded brand icon");
            string repair=Path.Combine(Path.GetTempPath(),"LoLReady-repair-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(repair);
            try{
                byte[] image;
                using(var bitmap=new System.Drawing.Bitmap(16,16))using(var stream=new MemoryStream()){
                    bitmap.Save(stream,System.Drawing.Imaging.ImageFormat.Png);image=stream.ToArray();
                }
                File.WriteAllText(Path.Combine(repair,"90.png"),"corrupt");
                int attempts=0;
                using(var portraitCache=new PortraitCache(repair,id=>{System.Threading.Interlocked.Increment(ref attempts);throw new IOException("simulated CDN failure");},id=>image)){
                    portraitCache.RetryMissing(new[]{90});
                    var until=DateTime.UtcNow.AddSeconds(5);
                    while(portraitCache.Get(90)==null&&DateTime.UtcNow<until)System.Threading.Thread.Sleep(20);
                    Check(portraitCache.Get(90)!=null&&portraitCache.CountReady(new[]{90,90})==1&&attempts==1,"corrupt cache repaired from local fallback");
                    Check(File.ReadAllBytes(Path.Combine(repair,"90.png")).SequenceEqual(image),"repaired asset persisted");
                }
                Check(File.ReadAllText(Path.Combine(repair,"portrait-errors.log")).Contains("id=90 Riot CDN IOException"),"safe diagnostic");
                var source=new PortraitSource((path,limit)=>{
                    if(path=="/api/versions.json")return System.Text.Encoding.UTF8.GetBytes("[\"16.24.1\",\"16.23.1\"]");
                    if(path.EndsWith("champion.json"))return System.Text.Encoding.UTF8.GetBytes("{\"data\":{\"Malzahar\":{\"key\":\"90\",\"image\":{\"full\":\"Malzahar.png\"}}}}");
                    if(path.Contains("16.24.1"))throw new FileNotFoundException();
                    if(path=="/cdn/16.23.1/img/champion/Malzahar.png")return image;
                    throw new Exception("Unexpected CDN path.");
                });
                Check(source.Get(90).SequenceEqual(image),"missing current champion image falls back to previous patch");
            }finally{Directory.Delete(repair,true);}
            ReleaseTests();
            Check(GitUpdater.NeedsRebuild("0.4.0","0.3.9"),"source ahead of executable");
            Check(!GitUpdater.NeedsRebuild("0.4.0","0.4.0")&&!GitUpdater.NeedsRebuild("0.3.9","0.4.0"),"do not rebuild same or older versions");
            Check(GitUpdater.ValidPlan(new string('a',40),new string('a',40),"0.4.0","0.3.9"),"same commit repair allowed for older executable");
            Check(!GitUpdater.ValidPlan(new string('a',40),new string('a',40),"0.4.0","0.4.0"),"same commit without version mismatch rejected");
            Check(SwitchRow.Ease(0)==0&&SwitchRow.Ease(1)==1&&SwitchRow.Ease(.5f)==.5f,"switch easing endpoints");
            Check(SwitchRow.Ease(.1f)<.1f&&SwitchRow.Ease(.9f)>.9f,"switch ease in/out");
            Check(PortraitSource.ValidVersion("16.24.1")&&!PortraitSource.ValidVersion("../bad"),"CDN version validation");
            var index=new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject("{\"data\":{\"Yasuo\":{\"key\":\"157\",\"image\":{\"full\":\"Yasuo.png\"}},\"Invalid\":{\"key\":\"999\",\"image\":{\"full\":\"../bad.png\"}}}}");
            var portraits=PortraitSource.ParseIndex(index);
            Check(portraits.Count==1&&portraits[157]=="Yasuo.png","CDN numeric champion mapping and unsafe path rejection");
            Check(DesktopIntegration.StartupCommand(@"C:\Program Files\LoL Ready\LoLReady.exe")=="\"C:\\Program Files\\LoL Ready\\LoLReady.exe\" --startup","quoted startup path");
            Check(DesktopIntegration.ShouldHideOnClose(System.Windows.Forms.CloseReason.UserClosing,true,false),"tray opt-in");
            Check(!DesktopIntegration.ShouldHideOnClose(System.Windows.Forms.CloseReason.UserClosing,false,false),"close defaults to exit");
            Check(!DesktopIntegration.ShouldHideOnClose(System.Windows.Forms.CloseReason.UserClosing,true,true),"explicit exit and update bypass tray");
            Check(!DesktopIntegration.ShouldHideOnClose(System.Windows.Forms.CloseReason.WindowsShutDown,true,false),"Windows shutdown bypasses tray");
            Check(new Saved().CloseToTray,"tray enabled by default");
            WarningPaintTest();
            Check(!new Saved().HideRiotId,"Riot ID shown by default");
            Check(MainForm.AccountHeaderText(true,true,"Example#TR1")==L.T("Riot ID hidden")&&MainForm.AccountHeaderText(false,true,"Example#TR1")=="Example#TR1","privacy masks account identity");
            Check(MainForm.AccountHeaderText(true,false,"Example#TR1")==L.T("Riot ID hidden"),"privacy masks stale disconnected identity");
            Check(MainForm.AccountHeaderText(false,false,"Example#TR1")==L.T("No account connected"),"disconnected header avoids stale Riot ID");
            Check(MainForm.AccountHeaderText(false,true,"")==L.T("Account identity unavailable"),"connected header indicates identity is unavailable");
            Check(MainForm.AccountHeaderText(true,true,"")==L.T("Riot ID hidden"),"privacy remains visible while identity is unavailable");
            Check(Storage.RequiresRiskWarning(new Saved()),"first launch requires risk acknowledgement");
            Check(Storage.RequiresRiskWarning(new Saved{RiskWarningAcknowledged=true}),"clipped legacy warning shown once more");
            var warningSize=new System.Drawing.Size(544,238);
            var iconBounds=StartupWarningCard.IconBounds(warningSize);var titleBounds=StartupWarningCard.TitleBounds(warningSize);
            var messageBounds=StartupWarningCard.MessageBounds(warningSize);var noticeErrorBounds=StartupWarningCard.ErrorBounds(warningSize);
            Check(iconBounds.Right<titleBounds.Left&&titleBounds.Bottom<messageBounds.Top&&messageBounds.Bottom<=noticeErrorBounds.Top,"warning title and icon are not clipped or overlapped");
            Check(noticeErrorBounds.Bottom<=StartupWarningCard.ConfirmBounds(warningSize).Top&&StartupWarningCard.ExitBounds(warningSize).Right<StartupWarningCard.ConfirmBounds(warningSize).Left,"warning text and actions do not overlap");
            Check(ChampionList.MaxScroll(10,338)==84,"scroll extent");
            Check(ChampionList.ClampScroll(-17,10,338)==0&&ChampionList.ClampScroll(999,10,338)==84,"scroll clamp");
            Check(ChampionList.MaxScroll(2,338)==0,"no scrollbar for short list");
            Check(GitUpdater.IsSafeTarget(new string('a',40),new string('b',40)),"distinct commit SHAs");
            Check(!GitUpdater.IsSafeTarget(new string('a',40),"main & calc"),"reject invalid target");
            Check(!GitUpdater.IsSafeTarget(new string('a',40),new string('a',40)),"reject same commit");
            Check(GitUpdater.IsExpectedOrigin("https://github.com/Enkaren/LeagueLobbyAutomation.git"),"allowed origin");
            Check(!GitUpdater.IsExpectedOrigin("https://example.com/other.git"),"reject other origin");
            string[] names={"Yasuo","Yone","Malzahar","LeBlanc","Lissandra"};
            L.Turkish=false;Check(L.T("Dashboard")=="Dashboard","English default");
            L.Turkish=true;Check(L.T("Dashboard")=="Kontrol paneli","Turkish locale");
            Check(L.Log("Champion locked: Yasuo")=="Şampiyon kilitlendi: Yasuo","localized log");
            L.Turkish=false;
            Check(DesktopIntegration.FitToWorkArea(new System.Drawing.Size(1140,815),new System.Drawing.Size(1024,700))==new System.Drawing.Size(1024,700),"fit dashboard to scaled work area");
            Check(DesktopIntegration.FitToWorkArea(new System.Drawing.Size(1140,815),new System.Drawing.Size(1920,1040))==new System.Drawing.Size(1140,815),"keep default size on large work area");
            Check(DesktopIntegration.StartupBounds(new System.Drawing.Rectangle(0,0,1920,1040),new System.Drawing.Size(1140,815))==new System.Drawing.Rectangle(390,112,1140,815),"center startup on primary monitor");
            Check(DesktopIntegration.StartupBounds(new System.Drawing.Rectangle(42,25,1024,700),new System.Drawing.Size(1140,815))==new System.Drawing.Rectangle(42,25,1024,700),"fit startup within offset primary working area");
            Check(DesktopIntegration.TaskbarWindowStyle(0x10000000)==0x100A0000,"taskbar minimize and system menu preserve borderless style");
            Check(DesktopIntegration.TaskbarWindowStyle(0x100A0000)==0x100A0000,"taskbar style is idempotent");
            Check(MainForm.SessionTime(TimeSpan.FromSeconds(90061))=="25:01:01","session duration continues after midnight");
            Check(L.Languages.Length==11&&L.Languages.Select(x=>x.Key).Distinct().Count()==11,"eleven distinct language choices");
            foreach(var locale in L.Languages){
                L.Language=locale.Key;
                Check(locale.Key=="en"||L.T("Enable champion selection first")!="Enable champion selection first","localized lock requirement "+locale.Key);
                Check(L.Language==locale.Key,"locale is selectable");
                if(locale.Key!="en"){
                    Check(L.T("Dashboard")!="Dashboard"&&L.T("Stop all")!="Stop all","translated dashboard and footer");
                    Check(L.T("Hide Riot ID")!="Hide Riot ID"&&L.T("Riot ID hidden")!="Riot ID hidden","translated privacy setting");
                    Check(L.T("Warning")!="Warning"&&L.T("I understand")!="I understand"&&L.T("This project is not endorsed by Riot Games. Using it may result in account penalties, including a ban. Use at your own risk.")!="This project is not endorsed by Riot Games. Using it may result in account penalties, including a ban. Use at your own risk.","translated startup warning");
                    Check(L.Log("Status: In lobby")!="Status: In lobby","translated phase log");
                    Check(L.Log("Champion already picked: Yasuo")!="Champion already picked: Yasuo"&&L.Log("Champion already picked: Yasuo").EndsWith("Yasuo"),"translated pick conflict log");
                    Check(L.Log("Champion locked: Yasuo").EndsWith("Yasuo")&&L.Log("Champion locked: Yasuo")!="Champion locked: Yasuo","champion identity preserved in log");
                }
                Check(!String.IsNullOrWhiteSpace(L.T("No activity yet")),"localized activity empty state");
                Check(L.T("unknown-diagnostic-key")=="unknown-diagnostic-key","safe translation fallback");
            }
            L.Language="unknown";Check(L.Language=="en"&&L.T("Dashboard")=="Dashboard","invalid locale defaults to English");
            var localeRoster=new Dictionary<string,int>{{"Yasuo",157},{"Yone",777}};
            var englishNames=new Dictionary<int,string>{{157,"Yasuo"},{777,"Yone"}};
            var japaneseNames=new Dictionary<int,string>{{157,"ヤスオ"},{777,"ヨネ"}};
            Check(ChampionPreference.Token(new[]{157,0},new[]{"Old","Yone"},0)=="157"&&ChampionPreference.Token(null,new[]{"Yasuo"},0)=="Yasuo","preference IDs and legacy migration");
            Check(ChampionPreference.Resolve("157",localeRoster)==157&&ChampionPreference.Resolve("999",localeRoster)==0&&ChampionPreference.Resolve("Yasuo",localeRoster)==157,"only roster IDs resolve");
            Check(ChampionPreference.ResolveLegacy("ヤスオ",localeRoster,englishNames,japaneseNames)==157,"migrate localized saved name");
            Check(ChampionPreference.ResolveLegacy("ヤスオ",localeRoster,englishNames,new Dictionary<int,string>{{157,"ヤスオ"},{777,"ヤスオ"}})==0,"ambiguous legacy name rejected");
            Check(PortraitSource.Locale("ja")=="ja_JP"&&PortraitSource.Locale("ko")=="ko_KR"&&PortraitSource.Locale("zh-CN")=="zh_CN"&&PortraitSource.Locale("../bad")=="en_US","allowlisted CDN locales");
            var testData=new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject("{\"data\":{\"Yasuo\":{\"key\":\"157\",\"name\":\"ヤスオ\"},\"Classic\":{\"key\":\"60157\",\"name\":\"ヤスオ\"}}}");
            var translated=PortraitSource.ParseNames(testData);
            Check(translated.Count==1&&translated[157]=="ヤスオ","official names by standard champion ID");
            string[] tokens={"157","777"};
            Func<string,string> jp=x=>japaneseNames[Int32.Parse(x)],en=x=>englishNames[Int32.Parse(x)];
            Check(ChampionSearch.Find(tokens,"ヤス",false,jp,en,en).SequenceEqual(new[]{"157"})&&ChampionSearch.Find(tokens,"yas",false,jp,en,en).SequenceEqual(new[]{"157"}),"dual-language search returns same ID");
            Check(ChampionSearch.Find(tokens,"unknown",false,jp,en,en).Length==0,"no invalid search result");
            Check(ChampionSearch.Find(names,"ya",false).SequenceEqual(new[]{"Yasuo"}),"search partial");
            Check(ChampionSearch.Find(names,"LI",false).SequenceEqual(new[]{"Lissandra"}),"search case insensitive");
            Check(ChampionSearch.Find(names,"zz",false).Length==0,"search no match");
            using(var picker=new ChampionPicker()){
                picker.SetChoices(new[]{"157","777"});picker.Text="157";
                int changes=0,warnings=0;picker.TextChanged+=(sender,eventArgs)=>changes++;picker.InvalidChoice+=(sender,eventArgs)=>warnings++;
                var search=picker.Controls.OfType<System.Windows.Forms.TextBox>().Single();
                picker.Size=new System.Drawing.Size(310,62);
                var clearIcon=picker.Controls.OfType<PickerIconButton>().Single(b=>b.IsClear);
                var arrowIcon=picker.Controls.OfType<PickerIconButton>().Single(b=>!b.IsClear);
                Check(clearIcon.Size==arrowIcon.Size&&clearIcon.Right<arrowIcon.Left&&arrowIcon.Right<picker.Width,"aligned integrated picker icons");
                var displayLabel=picker.Controls.OfType<System.Windows.Forms.Label>().Single();
                foreach(int width in new[]{222,310,460}){
                    picker.Size=new System.Drawing.Size(width,width<275?46:64);
                    Check(displayLabel.Width>=85&&displayLabel.Right<clearIcon.Left&&clearIcon.Right<arrowIcon.Left,"compact and wide picker spacing");
                    using(var bitmap=new System.Drawing.Bitmap(width,picker.Height))
                        picker.DrawToBitmap(bitmap,picker.ClientRectangle);
                }
                Check(!arrowIcon.Expanded,"closed chevron state");
                Check(!picker.IsSearching&&!search.Visible,"selected champion is not editable");
                picker.BeginSearch();Check(arrowIcon.Expanded,"open chevron state");search.Text="unknown";
                Check(picker.IsSearching&&picker.Text=="157"&&changes==0,"search does not overwrite committed champion");
                picker.EndEdit(true);
                Check(picker.Text=="157"&&!picker.IsSearching&&!arrowIcon.Expanded&&!search.Visible&&changes==0&&warnings==1,"unmatched search restores previous champion");
                picker.BeginSearch();search.Text="Yon";picker.EndEdit(false);
                Check(picker.Text=="157"&&warnings==1&&changes==0,"escape keeps previous champion");
                picker.BeginSearch();search.Text="777";
                Check(!picker.Choose("invalid")&&picker.Choose("777")&&picker.Text=="777"&&!picker.IsSearching&&!search.Visible&&changes==1,"only explicit valid list choice commits and closes search");
                picker.ClearChoice();Check(picker.Text==""&&changes==2,"explicit clear removes preference");
                picker.BeginSearch();search.Text="unknown";picker.EndEdit(true);
                Check(picker.Text==""&&changes==2&&warnings==2,"invalid search in empty slot remains empty");
            }
            Check(ChampionSearch.Canonical(names,"yas")==null&&ChampionSearch.Canonical(names,"yasuo")=="Yasuo","strict champion validation");
            double time=0;var logs=new List<string>();
            var f=new Fake();var cfg=new Options{Accept=true,Pick=true,Lock=true,Ban=true,Picks=new[]{99,103},Bans=new[]{157}};
            var e=new Engine(logs.Add,id=>id.ToString(),()=>time);
            Action tick=()=>{e.Tick(f,cfg,key=>true);time+=2;};
            tick();Check(f.Writes.SequenceEqual(new[]{"PATCH:99:False"}),"pick priority");
            tick();Check(!logs.Contains("Champion locked: 99"),"premature lock success");
            tick();Check(logs.Contains("Champion locked: 99"),"verified lock");
            Check(f.Writes.Count==2,"duplicate lock");
            // Confirmed enemy pick while waiting for our turn: warn once and never fall back or lock.
            var alerts=new List<string>();
            f=new Fake();f.Action["isInProgress"]=false;
            f.Other.Add(new Dictionary<string,object>{{"id",7},{"actorCellId",4},{"type","pick"},{"championId",99},{"completed",true}});
            e=new Engine(logs.Add,id=>id.ToString(),()=>time,(id,reason)=>alerts.Add(reason+":"+id));
            tick();f.Action["isInProgress"]=true;tick();tick();
            Check(alerts.SequenceEqual(new[]{"Champion already picked:99"})&&f.Writes.Count==0,"confirmed conflict warns once before own turn, no backup");
            f.Action["championId"]=103;tick();Check(f.Writes.Count==0,"manual backup never auto-locked after conflict");
            f.Phase="Lobby";tick();f.Phase="ChampSelect";f.Other.Clear();f.Action["championId"]=0;tick();tick();tick();
            Check(f.Writes.SequenceEqual(new[]{"PATCH:99:False","PATCH:99:True"})&&alerts.Count==1,"normal automation resumes next draft");
            alerts.Clear();f=new Fake();f.Bans["theirTeamBans"]=new object[]{99};
            e=new Engine(logs.Add,id=>id.ToString(),()=>time,(id,reason)=>alerts.Add(reason+":"+id));
            tick();tick();Check(alerts.SequenceEqual(new[]{"Champion already banned:99"})&&f.Writes.Count==0,"confirmed ban warns without replacement");
            alerts.Clear();f=new Fake{PickPool=new object[]{103,157}};
            e=new Engine(logs.Add,id=>id.ToString(),()=>time,(id,reason)=>alerts.Add(reason+":"+id));
            tick();tick();Check(alerts.SequenceEqual(new[]{"Preferred champion unavailable:99"})&&f.Writes.Count==0,"nonempty pool excludes primary, no guessed cause");
            alerts.Clear();f=new Fake{PickPool=new object[0]};
            f.Other.Add(new Dictionary<string,object>{{"id",7},{"actorCellId",4},{"type","pick"},{"championId",99},{"completed",false}});
            e=new Engine(logs.Add,id=>id.ToString(),()=>time,(id,reason)=>alerts.Add(reason+":"+id));
            tick();tick();Check(alerts.Count==0&&f.Writes.Count==0,"empty pool and hover do not prove conflict");
            f.PickPool=new object[]{99,103};tick();Check(f.Writes.SequenceEqual(new[]{"PATCH:99:False"}),"valid primary selected after empty pool recovers");
            f.Other[0]=new Dictionary<string,object>{{"id",7},{"actorCellId",4},{"type","pick"},{"championId",99},{"completed",true}};
            tick();Check(alerts.SequenceEqual(new[]{"Champion already picked:99"})&&f.Writes.Count==1,"conflict after own hover cancels lock");
            f=new Fake{Phase="ReadyCheck"};e=new Engine(logs.Add,id=>id.ToString(),()=>time);tick();tick();Check(f.Writes.SequenceEqual(new[]{"accept"}),"one acceptance");
            f=new Fake();f.Action["type"]="ban";e=new Engine(logs.Add,id=>id.ToString(),()=>time);tick();tick();tick();
            Check(f.Writes.SequenceEqual(new[]{"PATCH:157:True"}),"ban request");Check(logs.Contains("Champion banned: 157"),"verified ban");
            // Live regression: Flex exposed an active ban action while the timer was PLANNING.
            f=new Fake{TimerPhase="PLANNING",BanPool=new object[0]};f.Action["type"]="ban";f.Action["id"]=6;logs.Clear();
            e=new Engine(logs.Add,id=>id.ToString(),()=>time);
            for(int i=0;i<15;i++)tick();
            Check(f.Writes.Count==0&&f.BanPoolReads==0&&logs.Count(x=>x=="Waiting for ban phase.")==1&&!logs.Any(x=>x.Contains("could not be verified")),"planning neither queries ban list nor consumes retries");
            f.TimerPhase="BAN_PICK";f.BanPool=new object[]{157};tick();tick();
            Check(f.Writes.SequenceEqual(new[]{"PATCH:157:True"})&&logs.Contains("Champion banned: 157"),"same action succeeds after planning ends");
            foreach(string waitingPhase in new[]{"FINALIZATION","GAME_STARTING",""}){
                f=new Fake{TimerPhase=waitingPhase};f.Action["type"]="ban";e=new Engine(logs.Add,id=>id.ToString(),()=>time);tick();tick();
                Check(f.Writes.Count==0&&f.BanPoolReads==0,"ban disabled outside actual ban phase "+waitingPhase);
            }
            f=new Fake{TimerPhase="BAN_PICK"};f.Action["type"]="ban";f.Action["isInProgress"]=false;
            e=new Engine(logs.Add,id=>id.ToString(),()=>time);tick();Check(f.Writes.Count==0,"BAN_PICK still requires active local ban action");
            f.Action["isInProgress"]=true;tick();tick();Check(f.Writes.SequenceEqual(new[]{"PATCH:157:True"}),"writes once action activates");
            f=new Fake{BanPool=new object[0],AlternateOnlyHover=true,AlternateTimerPhase="PLANNING"};f.Action["type"]="ban";
            e=new Engine(logs.Add,id=>id.ToString(),()=>time);for(int i=0;i<7;i++)tick();
            Check(f.WritePaths.All(x=>!x.StartsWith(Engine.AltBase))&&f.Writes.All(x=>x=="PATCH:157:False"),"alternate planning action never modified");
            f=new Fake();f.Action["type"]="ban";cfg.Bans=new[]{157,103,99};cfg.Picks=new[]{99};
            f.Team.Add(new Dictionary<string,object>{{"cellId",3},{"championPickIntent",157}});
            e=new Engine(logs.Add,id=>id.ToString(),()=>time);tick();tick();Check(f.Writes.SequenceEqual(new[]{"PATCH:103:True"}),"ban protects hover and picks");
            f=new Fake();f.Action["type"]="ban";f.Confirm=false;cfg.Bans=new[]{157};cfg.Picks=new[]{99};f.Action["championId"]=0;logs.Clear();
            e=new Engine(logs.Add,id=>id.ToString(),()=>time);for(int i=0;i<6;i++)tick();
            Check(f.Writes.Count==3,"bounded ban attempts");Check(!logs.Any(x=>x.StartsWith("Champion banned:"))&&logs.Any(x=>x.Contains("Ban could not be verified")),"unconfirmed ban");
            f=new Fake{EmptyBanReads=2};f.Action["type"]="ban";logs.Clear();
            e=new Engine(logs.Add,id=>id.ToString(),()=>time);tick();
            Check(f.Writes.Count==0&&logs.Contains("Ban list unavailable; retrying."),"empty pool retries without writing");
            tick();tick();Check(f.Writes.SequenceEqual(new[]{"PATCH:157:True"})&&logs.Contains("Champion banned: 157"),"delayed list recovers");
            f=new Fake{BanPool=new object[0]};f.Action["type"]="ban";logs.Clear();
            e=new Engine(logs.Add,id=>id.ToString(),()=>time);tick();tick();
            Check(f.Writes.SequenceEqual(new[]{"PATCH:157:False"})&&!logs.Any(x=>x.StartsWith("Champion banned:")),"missing pool only previews initially");
            tick();tick();Check(f.Writes.SequenceEqual(new[]{"PATCH:157:False","POST:157:True"})&&logs.Contains("Champion banned: 157"),"confirmed preview completes ban");
            // Reproduce a successful HTTP request that is ignored until the proper action metadata is supplied.
            f=new Fake{BanPool=new object[0],RequireFullHover=true};f.Action["type"]="ban";
            f.Action["isAllyAction"]=true;f.Action["pickTurn"]=2;f.Action["duration"]=30000;f.Action["unrelated"]="private";
            e=new Engine(logs.Add,id=>id.ToString(),()=>time);tick();tick();tick();tick();
            Check(f.Writes.SequenceEqual(new[]{"PATCH:157:False","POST:157:True"}),"full payload enables verified preview");
            Check(Json.Int(Json.Get(f.Bodies[0],"duration"))==30000&&Json.Int(Json.Get(f.Bodies[0],"pickTurn"))==2&&!Json.Obj(f.Bodies[0]).ContainsKey("unrelated"),"copy only action metadata");
            f=new Fake{BanPool=new object[0],AlternateOnlyHover=true};f.Action["type"]="ban";logs.Clear();
            e=new Engine(logs.Add,id=>id.ToString(),()=>time);tick();tick();tick();tick();tick();
            Check(f.WritePaths.Count==3&&f.WritePaths[0].StartsWith(Engine.SessionApi)&&f.WritePaths[1].StartsWith(Engine.AltBase)&&f.WritePaths[2].EndsWith("/complete")&&logs.Contains("Champion banned: 157"),"alternate matching action recovers ignored standard hover");
            f=new Fake{BanPool=new object[0],AlternateOnlyHover=true,WrongAlternateCell=true};f.Action["type"]="ban";
            e=new Engine(logs.Add,id=>id.ToString(),()=>time);for(int i=0;i<7;i++)tick();
            Check(f.WritePaths.All(x=>!x.StartsWith(Engine.AltBase))&&f.Writes.All(x=>x=="PATCH:157:False"),"alternate wrong cell never modified or completed");
            f=new Fake{BanPool=new object[0]};f.Action["type"]="ban";f.Action["isAllyAction"]=false;
            e=new Engine(logs.Add,id=>id.ToString(),()=>time);tick();tick();Check(f.Writes.Count==0,"non-ally ban untouched");
            f=new Fake{BanPool=new object[0],ApplyHover=false};f.Action["type"]="ban";logs.Clear();
            e=new Engine(logs.Add,id=>id.ToString(),()=>time);for(int i=0;i<7;i++)tick();
            Check(f.Writes.Count==3&&f.Writes.All(x=>x=="PATCH:157:False")&&logs.Any(x=>x.Contains("Ban could not be verified")),"unconfirmed preview never completes");
            f=new Fake{BanPool=new object[0]};f.Action["type"]="ban";cfg.Bans=new[]{157,103,99};
            f.Bans["myTeamBans"]=new object[]{157};
            f.Team.Add(new Dictionary<string,object>{{"cellId",3},{"championPickIntent",103}});
            e=new Engine(logs.Add,id=>id.ToString(),()=>time);tick();tick();
            Check(f.Writes.Count==0,"missing pool protects completed bans and ally or own picks");
            f=new Fake{BanPool=new object[0]};f.Action["type"]="ban";cfg.Bans=new[]{157};
            e=new Engine(logs.Add,id=>id.ToString(),()=>time);tick();tick();f.Action["championId"]=103;tick();
            Check(f.Writes.SequenceEqual(new[]{"PATCH:157:False"}),"manual override preserved after preview");
            f=new Fake{BanPool=new object[]{103}};f.Action["type"]="ban";
            e=new Engine(logs.Add,id=>id.ToString(),()=>time);tick();tick();Check(f.Writes.Count==0,"nonempty pool respects eligibility");
            f=new Fake{BanPool=new object[0]};f.Action["type"]="ban";e=new Engine(logs.Add,id=>id.ToString(),()=>time);tick();tick();cfg.Ban=false;tick();
            Check(f.Writes.SequenceEqual(new[]{"PATCH:157:False"}),"disabled ban never completes preview");cfg.Ban=true;
            f=new Fake();f.Action["type"]="ban";cfg.Ban=false;e=new Engine(logs.Add,id=>id.ToString(),()=>time);tick();Check(f.Writes.Count==0,"ban disabled");
            f=new Fake();f.Action["actorCellId"]=4;e=new Engine(logs.Add,id=>id.ToString(),()=>time);tick();Check(f.Writes.Count==0,"other actor untouched");
            f=new Fake();f.Confirm=false;cfg.Pick=true;cfg.Lock=true;logs.Clear();e=new Engine(logs.Add,id=>id.ToString(),()=>time);
            for(int i=0;i<7;i++)tick();Check(f.Writes.Count==4,"bounded lock attempts");
            Check(!logs.Any(s=>s.StartsWith("Champion locked:"))&&logs.Any(s=>s.Contains("could not be verified")),"unconfirmed lock");
            f=new Fake();f.Action["championId"]=103;cfg.Picks=new[]{99};e=new Engine(logs.Add,id=>id.ToString(),()=>time);tick();Check(f.Writes.Count==0,"manual choice protected");
            string dir=Path.Combine(Path.GetTempPath(),"LoLReadyTest-"+Guid.NewGuid().ToString("N"));
            try{string file=Path.Combine(dir,"prefs.json");Storage.Save(file,new Saved{Picks=new[]{"Yasuo","Yone","Vladimir"},Bans=new[]{"Zed","",""},Path="C:\\Riot Games"});
                var s=Storage.Load(file);Check(s.Picks[1]=="Yone"&&s.Bans[0]=="Zed","preferences persistence");
                s.Picks[0]="Ahri";Storage.Save(file,s);Check(Storage.Load(file).Picks[0]=="Ahri","preferences replacement");
                Check(!Storage.Load(file).RiskWarningAcknowledged,"unacknowledged preference remains pending");
                Check(Storage.AcknowledgeRisk(file,s)&&!Storage.RequiresRiskWarning(Storage.Load(file))&&Storage.Load(file).Picks[0]=="Ahri","risk acknowledgement persists without losing preferences");
                string legacy=Path.Combine(dir,"legacy.json");File.WriteAllText(legacy,"{}");
                Check(!Storage.Load(legacy).RiskWarningAcknowledged,"existing users see warning once");
                Check(!Storage.Load(legacy).HideRiotId,"legacy privacy default");s.HideRiotId=true;Storage.Save(file,s);Check(Storage.Load(file).HideRiotId,"privacy preference saved");
                var unacknowledged=new Saved();
                Check(!Storage.AcknowledgeRisk(Path.Combine(file,"invalid.json"),unacknowledged)&&Storage.RequiresRiskWarning(unacknowledged),"failed write does not mark risk acknowledged");
            }finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}
        }
    }
}
