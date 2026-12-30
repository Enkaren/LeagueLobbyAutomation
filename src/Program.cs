using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;

using System.Threading;
using System.Windows.Forms;
using System.Web.Script.Serialization;

namespace LoLReady {
    public sealed class Saved {
        public string[] Picks {get;set;}
        public string[] Bans {get;set;}
        public int[] PickIds {get;set;}
        public int[] BanIds {get;set;}
        public string Path {get;set;}
        public string Language {get;set;}
        public bool CloseToTray {get;set;}
        public bool HideRiotId {get;set;}
        public bool TrayPreferenceInitialized {get;set;}
        public bool RiskWarningAcknowledged {get;set;}
        public int RiskWarningRevision {get;set;}
        public Saved(){Picks=new string[3];Bans=new string[3];Path="";Language="en";CloseToTray=true;TrayPreferenceInitialized=true;}
    }
    public static class Storage {
        public static readonly string Folder=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LoLReady");
        public static readonly string FileName=System.IO.Path.Combine(Folder,"preferences.json");
        public static Saved Load(string file) {
            try { var serializer=new JavaScriptSerializer();string raw=File.ReadAllText(file);var saved=serializer.Deserialize<Saved>(raw)??new Saved();
                if(!Json.Obj(serializer.DeserializeObject(raw)).ContainsKey("TrayPreferenceInitialized"))saved.CloseToTray=true;
                saved.TrayPreferenceInitialized=true;return saved; }
            catch {return new Saved();}
        }
        // Missing acknowledgement in an older preferences file is false by default.
        internal const int CurrentRiskWarningRevision=2;
        internal static bool RequiresRiskWarning(Saved saved){return !saved.RiskWarningAcknowledged||saved.RiskWarningRevision<CurrentRiskWarningRevision;}
        internal static bool AcknowledgeRisk(string file,Saved saved){
            bool previous=saved.RiskWarningAcknowledged;int revision=saved.RiskWarningRevision;
            saved.RiskWarningAcknowledged=true;saved.RiskWarningRevision=CurrentRiskWarningRevision;
            try{Save(file,saved);return true;}
            catch{saved.RiskWarningAcknowledged=previous;saved.RiskWarningRevision=revision;return false;}
        }
        public static void Save(string file,Saved saved) {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
            string tmp=file+".tmp";File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(saved));
            if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
        }
    }
    public sealed class MainForm : Form {
        static readonly Color Bg=Palette.Bg, PanelBg=Palette.Card,
            Line=Palette.Line, TextColor=Palette.Text,
            Muted=Palette.Muted, Gold=Palette.Gold, Green=Palette.Green;
        readonly object gate=new object();
        readonly object logGate=new object();
        readonly ManualResetEvent stop=new ManualResetEvent(false);
        readonly System.Windows.Forms.Timer saveTimer=new System.Windows.Forms.Timer();
        readonly ChampionPicker[] picks=new ChampionPicker[3],bans=new ChampionPicker[3];
        readonly Dictionary<string,int> champIds=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<int,string> champNames=new Dictionary<int,string>();
        Dictionary<int,string> localizedNames=new Dictionary<int,string>(),englishNames=new Dictionary<int,string>();
        readonly AutoResetEvent nameWake=new AutoResetEvent(false);
        volatile string requestedLanguage="en";
        readonly Dictionary<string,Dictionary<int,string>> nameMemory=new Dictionary<string,Dictionary<int,string>>();
        int? lastLayoutWidth,lastLayoutHeight;
        FormWindowState lastChromeState=FormWindowState.Normal;
        readonly Dictionary<string,SwitchRow> switches=new Dictionary<string,SwitchRow>();
        ChromeButton maximizeButton;
        bool titleDragging, maximizeQueued; Point dragStart, formStart;
        DateTime lastMaximize=DateTime.MinValue;
        readonly Dictionary<string,bool> toggles=new Dictionary<string,bool>{{"accept",false},{"pick",false},{"lock",false},{"ban",false}};
        readonly Label connection,phase,acceptCount,pickCount,lockCount,banCount,saveLabel,activeCount,accountLabel;
        RoundedCard activeChip,connectionChip;
        readonly RowStyle phaseRow;
        readonly System.Diagnostics.Stopwatch sessionClock=new System.Diagnostics.Stopwatch();
        ActionButton haltButton,settingsButton,pathButton;
        volatile Lcu identityClient;
        string riotId="";
        volatile bool hideRiotId;
        volatile int identityVisibilityGeneration;
        PortraitCache portraits;
        Label portraitStatus;
        Button retryPortraits;
        readonly ListBox logs;
        readonly Label emptyLog;
        readonly ActionButton clear,copy;
        readonly ToolTip logTip=new ToolTip();
        int logHoverIndex=-1,portraitTotal=-1,portraitReady=-1;
        readonly Saved saved;
        Options options=new Options();
        int accepted,picked,locked,banned;
        bool loading=true,closing=false,selectionWarning=false,checkingUpdate=false;
        ChromeButton updateButton;
        readonly ToolTip updateTip=new ToolTip();
        readonly System.Windows.Forms.Timer updateTimer=new System.Windows.Forms.Timer{Interval=300000};
        bool manualRequested;UpdateInfo pendingUpdate;
        Form settingsWindow,pathWindow,pickWarningWindow;
        RoundedCard updatePanel;
        StartupWarningCard startupWarning;
        bool runtimeStarted;
        Label updateMessage,updateTitle,updateVersions;
        Button updateInstall;
        UpdateInfo offeredUpdate;
        TrayToast toast;
        NotifyIcon trayIcon;
        ContextMenuStrip trayMenu;
        readonly System.Windows.Forms.Timer restoreTimer=new System.Windows.Forms.Timer();
        bool forceExit;
        DateTime nextPrefetch=DateTime.MinValue;
        readonly System.Windows.Forms.Timer portraitRetry=new System.Windows.Forms.Timer{Interval=500};
        string saveKey="Search and choose champions. Preferences are saved automatically.",updateKey="Check updates",statusKey="Looking for client",phaseKey="Waiting";
        bool connectedNow;
        readonly Dictionary<Control,string> localized=new Dictionary<Control,string>();
        sealed class LogEntry {
            readonly string time, message;
            public LogEntry(string msg){message=msg;time=DateTime.Now.ToString("HH:mm:ss");}
            public string Time{get{return time;}}
            public string Message{get{return L.Log(message);}}
            public string Kind{get{
                if(message.StartsWith("Champion already ")||message.StartsWith("Preferred champion unavailable:"))return "warn";
                if(message.IndexOf("could not be verified",StringComparison.OrdinalIgnoreCase)>=0||message.IndexOf("confirmation unavailable",StringComparison.OrdinalIgnoreCase)>=0||message.IndexOf("failed",StringComparison.OrdinalIgnoreCase)>=0)return "warn";
                if(message=="Match accepted.")return "accept";
                if(message.StartsWith("Champion selected:"))return "pick";
                if(message.StartsWith("Champion locked:"))return "lock";
                if(message.StartsWith("Champion banned:"))return "ban";
                if(message=="Automation stopped.")return "stop";
                return "info";
            }}
            public override string ToString(){return time+"   "+L.Log(message);}
        }

        protected override CreateParams CreateParams { get { var cp=base.CreateParams;cp.Style=DesktopIntegration.TaskbarWindowStyle(cp.Style);return cp; } }
        public MainForm(EventWaitHandle restoreEvent) {
            Text="LoL Ready • v"+GitUpdater.Version; FormBorderStyle=FormBorderStyle.None; Width=1140; Height=815;
            var work=Screen.PrimaryScreen.WorkingArea;MinimumSize=DesktopIntegration.FitToWorkArea(new Size(920,620),work.Size);
            AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;
            BackColor=Bg; ForeColor=TextColor; Font=new Font("Segoe UI",10F); StartPosition=FormStartPosition.Manual;
            Bounds=DesktopIntegration.StartupBounds(work,new Size(1140,815));
            Load+=(sender,args)=>{var primary=Screen.PrimaryScreen.WorkingArea;MinimumSize=DesktopIntegration.FitToWorkArea(new Size(920,620),primary.Size);Bounds=DesktopIntegration.StartupBounds(primary,new Size(1140,815));};
            ShowIcon=true;ShowInTaskbar=true;try{Icon=DesktopIntegration.LoadBrandIcon(32);}catch{}
            saved=Storage.Load(Storage.FileName);hideRiotId=saved.HideRiotId;L.Language=saved.Language;requestedLanguage=L.Language;
            var outer=new TableLayoutPanel {Dock=DockStyle.Fill,BackColor=Bg,Padding=new Padding(24,9,24,15),ColumnCount=1,RowCount=3};
            outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            outer.RowStyles.Add(new RowStyle(SizeType.Absolute,76));
            outer.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            outer.RowStyles.Add(new RowStyle(SizeType.Absolute,45));
            var windowLayout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=Padding.Empty,Padding=Padding.Empty,BackColor=Bg};
            windowLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            windowLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,49));
            windowLayout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            outer.Margin=Padding.Empty;windowLayout.Controls.Add(outer,0,1);Controls.Add(windowLayout);
            var header=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0,0,0,8)};
            header.RowStyles.Add(new RowStyle(SizeType.Percent,100));header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,230));
            var identityHeader=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=Padding.Empty};
            identityHeader.RowStyles.Add(new RowStyle(SizeType.Absolute,24));identityHeader.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            accountLabel=LabelOf(AccountHeaderText(hideRiotId,false,""),Muted,10,true);accountLabel.AutoEllipsis=true;accountLabel.UseMnemonic=false;
            var brand=LocalLabel("Dashboard",TextColor,23,true);brand.TextAlign=ContentAlignment.MiddleLeft;
            identityHeader.Controls.Add(accountLabel,0,0);identityHeader.Controls.Add(brand,0,1);
            connection=LabelOf(L.T("●  Looking for client"),Muted,10,true);connection.Dock=DockStyle.Fill;connection.TextAlign=ContentAlignment.MiddleCenter;
            activeCount=LabelOf(L.T("0 / 4 active"),Muted,9,true);activeCount.TextAlign=ContentAlignment.MiddleCenter;
            activeChip=new RoundedCard{Dock=DockStyle.Fill,ColumnCount=1,RowCount=1,Margin=new Padding(4,2,0,2),Padding=new Padding(2)};activeChip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));activeChip.RowStyles.Add(new RowStyle(SizeType.Percent,100));activeChip.Controls.Add(activeCount,0,0);
            connectionChip=new RoundedCard{Dock=DockStyle.Fill,ColumnCount=1,RowCount=1,Margin=new Padding(8,15,0,15),Padding=new Padding(6)};connectionChip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));connectionChip.RowStyles.Add(new RowStyle(SizeType.Percent,100));connectionChip.Controls.Add(connection,0,0);
            header.Controls.Add(identityHeader,0,0);header.Controls.Add(connectionChip,1,0);outer.Controls.Add(header,0,0);
            var chrome=new Panel{Dock=DockStyle.Top,Height=49,BackColor=Bg};
            var mark=new BrandMark{Dock=DockStyle.Left,Width=52};
            var title=LabelOf("LoL Ready   ·   v"+GitUpdater.Version,TextColor,11,true);title.Dock=DockStyle.Fill;
            var closeButton=new ChromeButton{Glyph="close",IsClose=true,Dock=DockStyle.Right,Width=47,AccessibleName=L.T("Close")};
            maximizeButton=new ChromeButton{Glyph="max",Dock=DockStyle.Right,Width=44,AccessibleName=L.T("Maximize or restore")};
            var minimizeButton=new ChromeButton{Glyph="min",Dock=DockStyle.Right,Width=44,AccessibleName=L.T("Minimize")};
            updateButton=new ChromeButton{Glyph="refresh",Dock=DockStyle.Right,Width=44,AccessibleName=L.T("Check updates"),Tag="Check updates"};updateButton.Click+=(s,e)=>ToggleUpdatePanel();updateTip.SetToolTip(updateButton,L.T("Check updates"));
            closeButton.Tag="Close";maximizeButton.Tag="Maximize or restore";minimizeButton.Tag="Minimize";
            closeButton.Click+=(s,e)=>Close();maximizeButton.Click+=(s,e)=>QueueMaximize();minimizeButton.Click+=(s,e)=>WindowState=FormWindowState.Minimized;
            foreach(Control c in new Control[]{chrome,mark,title}){c.MouseDown+=TitleDown;c.MouseMove+=TitleMove;c.MouseUp+=TitleUp;c.MouseDoubleClick+=(s,e)=>{if(e.Button==MouseButtons.Left)QueueMaximize();};}
            chrome.Controls.Add(title);chrome.Controls.Add(mark);chrome.Controls.Add(updateButton);chrome.Controls.Add(minimizeButton);chrome.Controls.Add(maximizeButton);chrome.Controls.Add(closeButton);
            chrome.Dock=DockStyle.Fill;chrome.Margin=Padding.Empty;windowLayout.Controls.Add(chrome,0,0);
            Resize+=(s,e)=>{if(WindowState==FormWindowState.Minimized)return;if(lastChromeState!=WindowState){lastChromeState=WindowState;maximizeButton.Glyph=WindowState==FormWindowState.Maximized?"restore":"max";maximizeButton.Invalidate();}PositionUpdatePanel();PositionStartupWarning();};

            var setup=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0,0,0,10)};
            setup.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,322));setup.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            var left=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=new Padding(0,0,9,0)};
            left.RowStyles.Add(new RowStyle(SizeType.Absolute,306));left.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var right=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=new Padding(9,0,0,0)};
            right.RowStyles.Add(new RowStyle(SizeType.Absolute,342));right.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            setup.Controls.Add(left,0,0);setup.Controls.Add(right,1,0);outer.Controls.Add(setup,0,1);
            var automation=Card(5);
            automation.RowStyles.Add(new RowStyle(SizeType.Absolute,32));
            for(int i=0;i<4;i++)automation.RowStyles.Add(new RowStyle(SizeType.Percent,25));
            var autoTitle=LocalLabel("Automation",TextColor,12,true);
            automation.Controls.Add(TitleRow(autoTitle,activeChip,106),0,0);
            AddToggle(automation,1,"accept","Match acceptance","When a match is found");
            AddToggle(automation,2,"pick","Champion selection","By priority");
            AddToggle(automation,3,"lock","Lock-in","Confirm your selection");
            AddToggle(automation,4,"ban","Champion ban","When it is your turn");
            automation.Margin=new Padding(0,0,0,12);left.Controls.Add(automation,0,0);

            var preferences=Card(3);preferences.Margin=new Padding(0,0,0,12);
            preferences.RowStyles.Add(new RowStyle(SizeType.Absolute,32));
            preferences.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            preferences.RowStyles.Add(new RowStyle(SizeType.Absolute,25));
            var prefHeader=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=Padding.Empty};
            prefHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            prefHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,118));
            prefHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,112));
            prefHeader.Controls.Add(LocalLabel("Champion preferences",TextColor,12,true),0,0);
            portraitStatus=LabelOf("",Muted,9,false);portraitStatus.TextAlign=ContentAlignment.MiddleRight;prefHeader.Controls.Add(portraitStatus,1,0);
            retryPortraits=LocalButton("Retry images");retryPortraits.Font=new Font("Segoe UI",9F);retryPortraits.Visible=false;
            retryPortraits.Click+=(s,e)=>{if(portraits!=null){portraits.RetryMissing(champIds.Values);RefreshPortraits();}};
            prefHeader.Controls.Add(retryPortraits,2,0);preferences.Controls.Add(prefHeader,0,0);
            var columns=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0)};
            columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            columns.Controls.Add(PrefColumn("PICK",picks,saved.Picks,saved.PickIds,Palette.Gold),0,0);
            columns.Controls.Add(PrefColumn("BAN",bans,saved.Bans,saved.BanIds,Palette.Rose),1,0);
            preferences.Controls.Add(columns,0,1);
            saveLabel=LabelOf(L.T("Search and choose champions. Preferences are saved automatically."),Muted,9,false);saveLabel.Dock=DockStyle.Fill;preferences.Controls.Add(saveLabel,0,2);
            right.Controls.Add(preferences,0,0);

            var summary=Card(3);
            summary.RowStyles.Add(new RowStyle(SizeType.Absolute,30));phaseRow=new RowStyle(SizeType.Absolute,0);summary.RowStyles.Add(phaseRow);summary.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var elapsed=LabelOf(SessionTime(TimeSpan.Zero),Muted,9,true);
            elapsed.TextAlign=ContentAlignment.MiddleRight;
            summary.Controls.Add(TitleRow(LocalLabel("Session overview",TextColor,12,true),elapsed,72),0,0);
            portraitRetry.Tick+=(s,e)=>{
                if(!Visible||WindowState==FormWindowState.Minimized)return;
                string stamp=SessionTime(sessionClock.Elapsed);
                if(stamp!=elapsed.Text)elapsed.Text=stamp;
            };
            phase=LabelOf("",Gold,14,true);phase.AutoEllipsis=true;phase.Visible=false;summary.Controls.Add(phase,0,1);
            var stats=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2,BackColor=PanelBg,Margin=new Padding(0,4,0,0)};
            stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            stats.RowStyles.Add(new RowStyle(SizeType.Percent,50));stats.RowStyles.Add(new RowStyle(SizeType.Percent,50));
            acceptCount=MiniStat(stats,0,0,"Accepted");pickCount=MiniStat(stats,1,0,"Picked");lockCount=MiniStat(stats,0,1,"Lock-in");banCount=MiniStat(stats,1,1,"Ban");
            summary.Controls.Add(stats,0,2);left.Controls.Add(summary,0,1);

            var history=Card(2);history.RowStyles.Add(new RowStyle(SizeType.Absolute,33));
            history.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var logHeader=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=new Padding(0)};
            logHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));logHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,106));logHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,106));
            logHeader.Controls.Add(LocalLabel("Activity log",TextColor,12,true),0,0);
            clear=LocalButton("Clear");clear.Glyph="clear";clear.Click+=(s,e)=>{logs.Items.Clear();RefreshLogState();};logHeader.Controls.Add(clear,2,0);
            copy=LocalButton("Copy");copy.Glyph="copy";copy.Click+=(s,e)=>{try{if(logs.Items.Count>0)Clipboard.SetText(String.Join(Environment.NewLine,logs.Items.Cast<object>().Select(x=>x.ToString())));}catch(Exception){}};logHeader.Controls.Add(copy,1,0);
            history.Controls.Add(logHeader,0,0);
            logs=new ListBox {Dock=DockStyle.Fill,BackColor=Palette.Input,ForeColor=TextColor,BorderStyle=BorderStyle.None,Font=new Font("Segoe UI",10F),DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=38,IntegralHeight=false,HorizontalScrollbar=false,Margin=new Padding(0,4,0,0)};
            logs.DrawItem+=(s,e)=>{
                if(e.Index<0)return;var entry=logs.Items[e.Index] as LogEntry;if(entry==null)return;
                bool selected=(e.State&DrawItemState.Selected)!=0;
                using(var brush=new SolidBrush(selected?Color.FromArgb(31,49,62):e.Index%2==0?Palette.Input:Color.FromArgb(17,25,38)))e.Graphics.FillRectangle(brush,e.Bounds);
                Color accent=entry.Kind=="warn"?Gold:entry.Kind=="ban"||entry.Kind=="stop"?Palette.Rose:entry.Kind=="lock"?Gold:entry.Kind=="info"?Muted:Green;
                var tile=new Rectangle(e.Bounds.X+9,e.Bounds.Y+7,24,24);
                if(e.Index<logs.Items.Count-1)using(var separator=new Pen(Palette.Blend(Palette.Input,Palette.Line,.40f)))e.Graphics.DrawLine(separator,e.Bounds.X+42,e.Bounds.Bottom-1,e.Bounds.Right-8,e.Bounds.Bottom-1);
                Palette.Rounded(e.Graphics,tile,6,Palette.Blend(Palette.Input,accent,.13f),Color.Transparent);
                UiGlyph.Draw(e.Graphics,entry.Kind,new Rectangle(tile.X+4,tile.Y+4,16,16),accent);
                TextRenderer.DrawText(e.Graphics,entry.Time,logs.Font,new Rectangle(e.Bounds.X+42,e.Bounds.Y,76,e.Bounds.Height),Muted,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
                TextRenderer.DrawText(e.Graphics,entry.Message,logs.Font,new Rectangle(e.Bounds.X+120,e.Bounds.Y,Math.Max(1,e.Bounds.Width-128),e.Bounds.Height),entry.Kind=="info"?TextColor:accent,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
            };
            var logBody=new Panel{Dock=DockStyle.Fill,BackColor=Palette.Input,Margin=new Padding(0,4,0,0)};
            emptyLog=LocalLabel("No activity yet",Muted,10,false);emptyLog.TextAlign=ContentAlignment.MiddleCenter;
            emptyLog.Resize+=(s,e)=>{
                int space=emptyLog.Height>=90?38:0;
                emptyLog.Padding=new Padding(0,space,0,0);
            };
            emptyLog.Paint+=(s,e)=>{
                if(emptyLog.Height>=90)UiGlyph.Draw(e.Graphics,"history",
                    new Rectangle(emptyLog.Width/2-14,emptyLog.Height/2-25,28,28),Palette.Blend(Muted,Green,.33f));
            };
            RefreshLogState();
            logs.Margin=Padding.Empty;logBody.Controls.Add(logs);logBody.Controls.Add(emptyLog);
            emptyLog.BringToFront();history.Controls.Add(logBody,0,1);right.Controls.Add(history,0,1);
            logs.MouseMove+=(s,e)=>{int index=logs.IndexFromPoint(e.Location);if(index==logHoverIndex)return;logHoverIndex=index;logTip.SetToolTip(logs,index>=0&&index<logs.Items.Count?logs.Items[index].ToString():null);};
            logs.MouseLeave+=(s,e)=>{logHoverIndex=-1;logTip.SetToolTip(logs,null);};
            Action adapt=()=>{if(WindowState==FormWindowState.Minimized)return;int h=ClientSize.Height<755?266:306,w=ClientSize.Width<1030?285:322;
                if(lastLayoutHeight!=h){lastLayoutHeight=h;left.RowStyles[0].Height=h;right.RowStyles[0].Height=h==266?294:342;}
                if(lastLayoutWidth!=w){lastLayoutWidth=w;setup.ColumnStyles[0].Width=w;}
            };
            Resize+=(s,e)=>adapt();adapt();

            var footer=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=4,RowCount=1,Margin=new Padding(0,6,0,0)};
            footer.RowStyles.Add(new RowStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,128));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,185));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,185));
            var note=LocalLabel("Not endorsed by Riot; account penalties are possible.",Muted,9,false);note.Dock=DockStyle.Fill;note.TextAlign=ContentAlignment.MiddleLeft;
            WithGlyph(note,"warn",Muted,15);footer.Controls.Add(note,0,0);
            settingsButton=LocalButton("Settings");settingsButton.Glyph="settings";settingsButton.Click+=(s,e)=>ChooseSettings();footer.Controls.Add(settingsButton,1,0);
            pathButton=LocalButton("Connection settings");pathButton.Glyph="folder";pathButton.Click+=(s,e)=>ChoosePath();footer.Controls.Add(pathButton,2,0);
            haltButton=LocalButton("Stop all");haltButton.Accent=Palette.Rose;haltButton.ForeColor=Muted;haltButton.Click+=(s,e)=>DisableAll();footer.Controls.Add(haltButton,3,0);
            outer.Controls.Add(footer,0,2);
            saveTimer.Interval=400;saveTimer.Tick+=(s,e)=>{saveTimer.Stop();Persist();};
            portraits=new PortraitCache();portraitRetry.Tick+=(s,e)=>{if(Visible&&WindowState!=FormWindowState.Minimized)RefreshPortraits(false);if(DateTime.UtcNow>=nextPrefetch){nextPrefetch=DateTime.UtcNow.AddSeconds(20);portraits.Prefetch(champIds.Values);}};
            LoadCachedRoster();
            loading=false;RefreshToggle();RefreshOptions();
            Shown+=(s,e)=>{
                DesktopIntegration.RefreshExecutableIcons();
                if(Storage.RequiresRiskWarning(saved))ShowStartupWarning(windowLayout);else StartRuntime();
            };
            updateTimer.Tick+=(s,e)=>CheckUpdates(false);
            SetupTray();
            restoreTimer.Interval=250;restoreTimer.Tick+=(s,e)=>{if(restoreEvent.WaitOne(0))RestoreWindow();};restoreTimer.Start();
            FormClosing+=(s,e)=>{
                if(!Storage.RequiresRiskWarning(saved)&&DesktopIntegration.ShouldHideOnClose(e.CloseReason,saved.CloseToTray,forceExit)){
                    e.Cancel=true;saveTimer.Stop();Persist();
                    if(settingsWindow!=null)settingsWindow.Close();if(pathWindow!=null)pathWindow.Close();ClosePickWarning();CloseUpdatePanel();
                    var area=Screen.FromControl(this).WorkingArea;Hide();ShowInTaskbar=false;
                    ShowToast(L.T("Minimized to tray"),L.T("Your enabled automation keeps running."),area,RestoreWindow);
                    return;
                }
                closing=true;stop.Set();restoreTimer.Stop();restoreTimer.Dispose();updateTimer.Stop();updateTimer.Dispose();updateTip.Dispose();logTip.Dispose();if(toast!=null)toast.Close();portraitRetry.Stop();portraitRetry.Dispose();saveTimer.Stop();Persist();
                trayIcon.Visible=false;trayIcon.Dispose();trayMenu.Dispose();
                if(portraits!=null)portraits.Dispose();
            };
        }
        void StartRuntime(){
            if(runtimeStarted||closing||Storage.RequiresRiskWarning(saved))return;
            runtimeStarted=true;sessionClock.Start();portraitRetry.Start();
            var worker=new Thread(Work){IsBackground=true};worker.Start();
            new Thread(IdentityWork){IsBackground=true,Name="Local identity"}.Start();
            new Thread(NameWork){IsBackground=true,Name="Champion names"}.Start();
            nameWake.Set();CheckUpdates(false);updateTimer.Start();
        }
        void PositionStartupWarning(){
            if(startupWarning==null||startupWarning.IsDisposed)return;
            startupWarning.Location=new Point(Math.Max(0,(ClientSize.Width-startupWarning.Width)/2),Math.Max(0,(ClientSize.Height-startupWarning.Height)/2));
        }
        void ShowStartupWarning(Control dashboard){
            if(startupWarning!=null||!Storage.RequiresRiskWarning(saved))return;
            // In-window panel instead of a Windows modal dialog: no system alert sound.
            dashboard.Enabled=false;
            var card=new StartupWarningCard();
            card.ExitRequested+=(s,e)=>{forceExit=true;Close();};
            card.Acknowledged+=(s,e)=>{
                if(!Storage.AcknowledgeRisk(Storage.FileName,saved)){card.ShowSaveError();return;}
                startupWarning=null;Controls.Remove(card);card.Dispose();dashboard.Enabled=true;StartRuntime();
            };
            startupWarning=card;Controls.Add(card);PositionStartupWarning();card.BringToFront();card.FocusExit();
        }
        void ClosePickWarning(){
            if(pickWarningWindow!=null&&!pickWarningWindow.IsDisposed)pickWarningWindow.Close();
        }
        void AlertPickConflict(int champion,string reason){
            UI(()=>{
                if(!EnabledNow("pick"))return;
                RestoreWindow();CloseSettingsPanels();CloseUpdatePanel();ClosePickWarning();
                var dialog=new Form{Text=L.T(reason),ClientSize=new Size(500,240),StartPosition=FormStartPosition.Manual,
                    FormBorderStyle=FormBorderStyle.None,ShowInTaskbar=false,BackColor=Bg,ForeColor=TextColor,Font=Font,Icon=Icon,TopMost=true};
                pickWarningWindow=dialog;
                var shell=new RoundedCard{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(24,16,24,16)};
                shell.RowStyles.Add(new RowStyle(SizeType.Absolute,40));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,48));
                shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,42));
                shell.Controls.Add(LabelOf(L.T(reason),Gold,16,true),0,0);
                shell.Controls.Add(LabelOf(DisplayChampion(champion.ToString()),TextColor,20,true),0,1);
                shell.Controls.Add(LabelOf(L.T("Choose and lock a champion manually in the League client. Automation is paused for this draft."),Muted,10,false),0,2);
                var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Margin=Padding.Empty};
                var ok=MakeButton(L.T("OK"));ok.Dock=DockStyle.None;ok.Size=new Size(116,34);ok.ForeColor=Gold;ok.Click+=(s,e)=>dialog.Close();
                actions.Controls.Add(ok);shell.Controls.Add(actions,0,3);
                dialog.Controls.Add(shell);dialog.AcceptButton=ok;dialog.CancelButton=ok;
                dialog.FormClosed+=(s,e)=>{if(pickWarningWindow==dialog)pickWarningWindow=null;};
                dialog.Location=DesktopIntegration.CenterWithin(Bounds,dialog.Size,Screen.FromControl(this).WorkingArea);
                dialog.Show(this);dialog.Activate();
            });
        }
        void ShowToast(string title,string message,Rectangle area,Action open=null){
            if(toast!=null&&!toast.IsDisposed)toast.Close();
            toast=new TrayToast(title,message,area,open);toast.Show();
        }
        void ToggleUpdatePanel(){
            if(updatePanel!=null||manualRequested){CloseUpdatePanel();return;}
            CloseSettingsPanels();CheckUpdates(true);
        }
        void CloseSettingsPanels(){
            if(settingsWindow!=null&&!settingsWindow.IsDisposed)settingsWindow.Close();
            if(pathWindow!=null&&!pathWindow.IsDisposed)pathWindow.Close();
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
            if(keyData==Keys.Escape&&updatePanel!=null){CloseUpdatePanel();return true;}
            return base.ProcessCmdKey(ref msg,keyData);
        }
        void CheckUpdates(bool manual){
            if(closing)return;
            if(checkingUpdate){if(manual){manualRequested=true;ShowUpdatePanel(L.T("Checking for updates…"),null);}return;}
            if(manual&&pendingUpdate!=null){OfferUpdate(pendingUpdate);return;}
            checkingUpdate=true;manualRequested=manual;SetUpdate("Checking…");if(manual)ShowUpdatePanel(L.T("Checking for updates…"),null);
            var thread=new Thread(()=>{
                UpdateInfo info=null;try{info=GitUpdater.Check();}catch(Exception ex){GitUpdater.WriteDiagnostic("Update check: "+ex.Message);}
                UI(()=>{
                    bool requested=manualRequested;manualRequested=false;checkingUpdate=false;
                    if(info==null){SetUpdate(pendingUpdate==null?"Check updates":"Update available");if(requested&&Visible)ShowUpdatePanel(L.T(GitUpdater.IsSourceCheckout?"Update check unavailable. Use an authenticated, clean Git checkout of main.":"Release check unavailable. Try again later."),null);return;}
                    pendingUpdate=info.Available?info:null;SetUpdate(info.Available?"Update available":"Check updates");
                    // Scheduled checks only update the refresh indicator, never activate a window or install.
                    if(!requested||!Visible)return;
                    if(!info.Available){ShowUpdatePanel(L.T(info.NoRelease?"No public release is available yet.":"You are up to date."),null);return;}
                    OfferUpdate(info);
                });
            }){IsBackground=true,Name="Update check"};thread.Start();
        }
        void OfferUpdate(UpdateInfo info){
            ShowUpdatePanel(L.T(info.Binary?"Install now? Automation will stop, the app will close, update and reopen.":"Install now? Automation will stop, the app will close, build and reopen."),info);
        }
        void CloseUpdatePanel(){
            manualRequested=false;if(updateButton!=null)updateButton.Selected=false;
            if(updatePanel==null)return;
            var panel=updatePanel;updatePanel=null;offeredUpdate=null;Controls.Remove(panel);panel.Dispose();
        }
        void PositionUpdatePanel(){
            if(updatePanel==null)return;
            updatePanel.Location=new Point(Math.Max(8,(ClientSize.Width-updatePanel.Width)/2),Math.Max(42,(ClientSize.Height-updatePanel.Height)/2));
        }
        void ShowUpdatePanel(string message,UpdateInfo info){
            if(closing||!Visible||WindowState==FormWindowState.Minimized)return;
            updateButton.Selected=true;offeredUpdate=info;
            if(updatePanel==null){
                var panel=new RoundedCard{Size=new Size(500,248),Anchor=AnchorStyles.None,ColumnCount=1,RowCount=4,Padding=new Padding(22,16,22,16)};
                panel.RowStyles.Add(new RowStyle(SizeType.Absolute,40));panel.RowStyles.Add(new RowStyle(SizeType.Absolute,52));panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));panel.RowStyles.Add(new RowStyle(SizeType.Absolute,42));
                updateTitle=LabelOf(L.T("Software update"),Green,17,true);panel.Controls.Add(updateTitle,0,0);
                var versionCard=new RoundedCard{Dock=DockStyle.Fill,ColumnCount=1,RowCount=1,Padding=new Padding(10,4,10,4),Margin=new Padding(0,3,0,5)};
                updateVersions=LabelOf("",Gold,12,true);updateVersions.TextAlign=ContentAlignment.MiddleCenter;versionCard.Controls.Add(updateVersions,0,0);panel.Controls.Add(versionCard,0,1);
                updateMessage=LabelOf("",TextColor,10,false);panel.Controls.Add(updateMessage,0,2);
                var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Margin=Padding.Empty};
                updateInstall=MakeButton(L.T("Install now"));updateInstall.Dock=DockStyle.None;updateInstall.Size=new Size(130,34);updateInstall.ForeColor=Green;
                var dismiss=MakeButton(L.T("Close"));dismiss.Dock=DockStyle.None;dismiss.Size=new Size(100,34);dismiss.Click+=(s,e)=>CloseUpdatePanel();
                updateInstall.Click+=(s,e)=>{
                    var candidate=offeredUpdate;if(candidate==null||closing)return;
                    updateInstall.Enabled=false;updateMessage.Text=L.T("Preparing update…");
                    try{DisableAll();Persist();GitUpdater.Launch(candidate);forceExit=true;Close();}
                    catch(Exception){updateInstall.Enabled=true;updateMessage.Text=L.T(candidate.Binary?"Could not launch the updater. Check folder permissions and retry.":"Could not launch the updater. Close the app and run Update.bat.");}
                };
                actions.Controls.Add(updateInstall);actions.Controls.Add(dismiss);panel.Controls.Add(actions,0,3);
                updatePanel=panel;Controls.Add(panel);
            }
            updateTitle.Text=L.T(info==null?"Software update":"Update available");
            updateVersions.Text=L.T("Installed")+": v"+GitUpdater.Version+(info==null?"":"     →     "+L.T("Available")+": "+(String.IsNullOrEmpty(info.Version)?info.Target.Substring(0,7):"v"+info.Version));
            updateMessage.Text=message;updateInstall.Visible=info!=null;updateInstall.Enabled=info!=null;PositionUpdatePanel();updatePanel.BringToFront();
        }
        void TitleDown(object sender,MouseEventArgs e){
            if(e.Button!=MouseButtons.Left)return;
            if(e.Clicks>1){QueueMaximize();return;}
            if(WindowState!=FormWindowState.Normal)return;
            titleDragging=true;dragStart=Cursor.Position;formStart=Location;((Control)sender).Capture=true;
        }
        void TitleMove(object sender,MouseEventArgs e){
            if(!titleDragging||e.Button!=MouseButtons.Left||WindowState!=FormWindowState.Normal)return;
            var p=Cursor.Position;int dx=p.X-dragStart.X,dy=p.Y-dragStart.Y;
            if(Math.Abs(dx)+Math.Abs(dy)>3)Location=new Point(formStart.X+dx,formStart.Y+dy);
        }
        void TitleUp(object sender,MouseEventArgs e){titleDragging=false;((Control)sender).Capture=false;}
        void QueueMaximize(){
            titleDragging=false;
            if(maximizeQueued||closing||DateTime.UtcNow-lastMaximize<TimeSpan.FromMilliseconds(250))return;
            maximizeQueued=true;
            BeginInvoke((MethodInvoker)(()=>{
                try{if(closing)return;lastMaximize=DateTime.UtcNow;SuspendLayout();
                    if(WindowState==FormWindowState.Maximized)WindowState=FormWindowState.Normal;
                    else{MaximizedBounds=Screen.FromControl(this).WorkingArea;WindowState=FormWindowState.Maximized;}
                }finally{ResumeLayout(true);maximizeQueued=false;}
            }));
        }
        internal static string SessionTime(TimeSpan duration){
            return String.Format("{0:00}:{1:00}:{2:00}",(int)duration.TotalHours,duration.Minutes,duration.Seconds);
        }
        static TableLayoutPanel TitleRow(Label title,Control detail,int detailWidth){
            var row=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,ColumnCount=2,RowCount=1};
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,detailWidth));
            row.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            title.AutoEllipsis=true;
            row.Controls.Add(title,0,0);row.Controls.Add(detail,1,0);
            return row;
        }
        static void WithGlyph(Label label,string kind,Color tint,int size){
            label.Padding=new Padding(size+6,0,0,0);
            label.Paint+=(sender,args)=>UiGlyph.Draw(args.Graphics,kind,new Rectangle(1,(label.Height-size)/2,size,size),tint);
        }
        static Label LabelOf(string text,Color color,float size,bool bold) {
            return new Label {Text=text,ForeColor=color,BackColor=Color.Transparent,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),AutoSize=false,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Margin=new Padding(0)};
        }
        static TableLayoutPanel Card(int rows) {
            var card=new RoundedCard{Dock=DockStyle.Fill,ColumnCount=1,RowCount=rows,BackColor=PanelBg,Padding=new Padding(16,12,16,12),Margin=new Padding(0)};
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));return card;
        }
        static ActionButton MakeButton(string text) {
            return new ActionButton {Text=text,Dock=DockStyle.Fill,ForeColor=TextColor,Margin=new Padding(4,3,0,3),TabStop=true};
        }
        Label LocalLabel(string key,Color color,float size,bool bold){var label=LabelOf(L.T(key),color,size,bold);localized[label]=key;return label;}
        ActionButton LocalButton(string key){var button=MakeButton(L.T(key));localized[button]=key;return button;}
        void SetUpdate(string key){updateKey=key;updateButton.HasUpdate=key=="Update available";updateButton.AccessibleName=L.T(key);updateTip.SetToolTip(updateButton,L.T(key));updateButton.Invalidate();}
        void SetSave(string key){saveKey=key;saveLabel.Text=L.T(key);}
        internal static string AccountHeaderText(bool hidden,bool connected,string identity){
            if(hidden)return L.T("Riot ID hidden");
            return connected&&!String.IsNullOrEmpty(identity)?identity:L.T(connected?"Account identity unavailable":"No account connected");
        }
        void SetHideRiotId(bool hidden){
            if(hideRiotId==hidden)return;
            hideRiotId=hidden;saved.HideRiotId=hidden;identityVisibilityGeneration++;
            riotId="";RefreshStatus();Persist();
        }
        void RefreshStatus(){
            connection.Text="●  "+L.T(statusKey);connection.ForeColor=connectedNow?Green:Muted;connectionChip.Accent=connectedNow?Green:Color.Empty;
            int phaseHeight=connectedNow?30:0;
            if(phaseRow.Height!=phaseHeight){
                phaseRow.Height=phaseHeight;phase.Visible=connectedNow;
            }
            phase.Text=connectedNow?L.T(phaseKey):"";
            string account=AccountHeaderText(hideRiotId,connectedNow,riotId);
            if(accountLabel.Text!=account)accountLabel.Text=account;
            accountLabel.ForeColor=!hideRiotId&&connectedNow&&riotId.Length>0?Green:Muted;
        }
        void ApplyLanguage(string language){
            CloseUpdatePanel();L.Language=language;saved.Language=L.Language;requestedLanguage=L.Language;localizedNames=new Dictionary<int,string>();nameWake.Set();
            SuspendLayout();
            try{
                foreach(var pair in localized)pair.Key.Text=L.T(pair.Value);
                foreach(var row in switches.Values){var keys=(string[])row.Tag;row.Text=L.T(keys[0]);row.Subtitle=L.T(keys[1]);row.AccessibleName=row.Text;row.Invalidate();}
                for(int i=0;i<3;i++){picks[i].AccessibleName=L.T("PICK")+" "+(i+1);bans[i].AccessibleName=L.T("BAN")+" "+(i+1);picks[i].RefreshLanguage();bans[i].RefreshLanguage();picks[i].RefreshNames();bans[i].RefreshNames();}
                foreach(var control in Controls.Cast<Control>().SelectMany(Descendants).OfType<ChromeButton>())if(control.Tag is string)control.AccessibleName=L.T((string)control.Tag);
                RefreshStatus();RefreshToggle();SetSave(saveKey);SetUpdate(updateKey);RefreshPortraits();RefreshLogState();logs.Invalidate();
                trayMenu.Items[0].Text=L.T("Open dashboard");trayMenu.Items[1].Text=L.T("Stop all");trayMenu.Items[3].Text=L.T("Exit application");
            }finally{ResumeLayout(true);}
            Persist();
        }
        static IEnumerable<Control> Descendants(Control root){yield return root;foreach(Control child in root.Controls)foreach(var c in Descendants(child))yield return c;}
        void AddToggle(TableLayoutPanel container,int row,string key,string title,string desc) {
            var b=new SwitchRow{Text=L.T(title),Subtitle=L.T(desc),Tag=new[]{title,desc},Kind=key,Dock=DockStyle.Fill,Margin=new Padding(0,1,0,1),AccessibleName=L.T(title)};
            switches[key]=b;b.Click+=(s,e)=>{if(!b.Enabled)return;toggles[key]=!toggles[key];if(!toggles["pick"])toggles["lock"]=false;RefreshToggle();RefreshOptions();Log(title+": "+(toggles[key]?"On":"Off"));if(key=="ban"&&toggles[key]){var ids=Resolve(bans);Log("Ban preferences: "+(ids.Length==0?"not recognized yet":String.Join(", ",ids.Select(ChampName))));}};
            container.Controls.Add(b,0,row);
        }
        TableLayoutPanel PrefColumn(string title,ChampionPicker[] boxes,string[] values,int[] ids,Color accent) {
            var grid=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=4,ColumnCount=1,Margin=new Padding(3,0,8,0)};
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute,26));
            for(int i=0;i<3;i++)grid.RowStyles.Add(new RowStyle(SizeType.Percent,100f/3));
            var heading=LocalLabel(title,accent,10,true);
            WithGlyph(heading,title=="BAN"?"ban":"pick",accent,16);
            grid.Controls.Add(heading,0,0);
            for(int i=0;i<3;i++){
                var row=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0,3,0,3)};
                row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,24));row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                var rank=LabelOf((i+1).ToString(),accent,9,true);
                rank.TextAlign=ContentAlignment.MiddleCenter;
                rank.Margin=new Padding(0,0,4,0);
                row.Controls.Add(rank,0,0);
                var box=new ChampionPicker{Dock=DockStyle.Fill,Margin=new Padding(0,2,0,2),AccessibleName=L.T(title)+" "+(i+1),Accent=accent,PortraitProvider=GetPortrait,DisplayName=DisplayChampion,EnglishName=EnglishChampion,LocalName=LocalChampion};
                box.Text=ChampionPreference.Token(ids,values,i);
                box.TextChanged+=(s,e)=>{if(loading)return;selectionWarning=false;RefreshOptions();saveTimer.Stop();saveTimer.Start();saveLabel.ForeColor=Muted;SetSave("Saving…");};
                box.InvalidChoice+=(s,e)=>{selectionWarning=true;saveLabel.ForeColor=Color.FromArgb(255,191,123);SetSave("Please choose a valid champion from the list.");};
                boxes[i]=box;row.Controls.Add(box,1,0);grid.Controls.Add(row,0,i+1);
            }
            return grid;
        }
        Label MiniStat(TableLayoutPanel parent,int col,int row,string title){
            var card=new RoundedCard{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=new Padding(3),Padding=new Padding(10,7,10,7),BackColor=PanelBg,Accent=title=="Ban"?Palette.Rose:title=="Lock-in"?Gold:Green};
            card.RowStyles.Add(new RowStyle(SizeType.Absolute,18));card.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var caption=LocalLabel(title,Muted,9,false);caption.AutoEllipsis=true;
            card.Controls.Add(caption,0,0);
            var value=LabelOf("0",card.Accent,17,true);
            string glyph=row==0?(col==0?"accept":"pick"):(col==0?"lock":"ban");
            value.Paint+=(sender,args)=>{
                if(value.Height>=22&&value.Width>=90&&value.Text.Length<=4)
                    UiGlyph.Draw(args.Graphics,glyph,new Rectangle(value.Width-22,(value.Height-20)/2,20,20),Palette.Blend(PanelBg,card.Accent,.65f));
            };
            card.Controls.Add(value,0,1);
            parent.Controls.Add(card,col,row);return value;
        }
        void RefreshToggle(){
            foreach(var kv in switches){kv.Value.Active=toggles[kv.Key];kv.Value.Invalidate();}
            switches["lock"].Enabled=toggles["pick"];
            switches["lock"].Subtitle=L.T(toggles["pick"]?"Confirm your selection":"Enable champion selection first");
            int n=toggles.Count(kv=>kv.Value);activeCount.Text=n+L.T(" / 4 active");activeCount.ForeColor=n>0?Green:Muted;activeChip.Accent=n>0?Green:Color.Empty;haltButton.Enabled=n>0;haltButton.Emphasized=n>0;haltButton.ForeColor=n>0?Palette.Rose:Muted;haltButton.Invalidate();
        }
        int[] Resolve(ChampionPicker[] boxes){return boxes.Select(b=>ChampionPreference.Resolve(b.Text,champIds)).Where(i=>i>0).Distinct().Take(3).ToArray();}
        void RefreshOptions(){
            if(loading)return;
            var next=new Options{Accept=toggles["accept"],Pick=toggles["pick"],Lock=toggles["lock"],Ban=toggles["ban"],Picks=Resolve(picks),Bans=Resolve(bans),Path=saved.Path??""};
            lock(gate)options=next;
        }
        void Persist(){
            try{saved.PickIds=picks.Select(b=>ChampionPreference.StoredId(b.Text)).ToArray();saved.BanIds=bans.Select(b=>ChampionPreference.StoredId(b.Text)).ToArray();saved.Picks=picks.Select(b=>LocalChampion(b.Text)).ToArray();saved.Bans=bans.Select(b=>LocalChampion(b.Text)).ToArray();Storage.Save(Storage.FileName,saved);if(!closing&&!selectionWarning){saveLabel.ForeColor=Green;SetSave("Preferences saved.");}}
            catch(Exception){if(!closing){saveLabel.ForeColor=Color.FromArgb(255,191,123);SetSave("Could not save preferences."); }}
        }
        void DisableAll(){foreach(var k in toggles.Keys.ToArray())toggles[k]=false;RefreshToggle();RefreshOptions();Log("Automation stopped.");}
        void SetupTray(){
            trayMenu=new ContextMenuStrip{BackColor=PanelBg,ForeColor=TextColor,ShowImageMargin=false,Font=Font};
            trayMenu.Items.Add(L.T("Open dashboard"),null,(s,e)=>RestoreWindow());
            trayMenu.Items.Add(L.T("Stop all"),null,(s,e)=>DisableAll());
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add(L.T("Exit application"),null,(s,e)=>{forceExit=true;Close();});
            trayIcon=new NotifyIcon{Icon=Icon??SystemIcons.Application,Text="LoL Ready",ContextMenuStrip=trayMenu,Visible=saved.CloseToTray};
            trayIcon.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)RestoreWindow();};
        }
        void RestoreWindow(){
            if(closing)return;
            if(toast!=null&&!toast.IsDisposed)toast.Close();if(!ShowInTaskbar)ShowInTaskbar=true;if(!Visible)Show();
            if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
            Activate();
        }
        void ChooseSettings(){
            if(settingsWindow!=null&&!settingsWindow.IsDisposed){settingsWindow.Close();return;}
            CloseSettingsPanels();CloseUpdatePanel();settingsButton.Emphasized=true;
            var dialog=new Form{Text=L.T("Settings"),ClientSize=new Size(570,576),StartPosition=FormStartPosition.Manual,FormBorderStyle=FormBorderStyle.None,MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,BackColor=Bg,ForeColor=TextColor,Font=Font};settingsWindow=dialog;
                var shell=new RoundedCard{Dock=DockStyle.Fill,ColumnCount=1,RowCount=8,Padding=new Padding(22,14,22,14)};
                foreach(int height in new[]{44,202,32,58,58,32,58,48})shell.RowStyles.Add(new RowStyle(SizeType.Absolute,height));
                var header=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
                header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,38));
                var heading=LabelOf(L.T("Settings"),TextColor,16,true);header.Controls.Add(heading,0,0);
                var dismiss=new ActionButton{Text="×",Dock=DockStyle.Fill,ForeColor=Muted,AccessibleName=L.T("Close"),Margin=new Padding(4,2,0,4)};dismiss.Click+=(s,e)=>dialog.Close();header.Controls.Add(dismiss,1,0);shell.Controls.Add(header,0,0);
                int langRows=(L.Languages.Length+2)/3;
                var langGrid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=langRows+1,Margin=Padding.Empty};
                langGrid.RowStyles.Add(new RowStyle(SizeType.Absolute,26));
                for(int i=0;i<langRows;i++)langGrid.RowStyles.Add(new RowStyle(SizeType.Percent,100f/langRows));
                for(int i=0;i<3;i++)langGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/3));
                var langTitle=LabelOf(L.T("Language"),Muted,10,true);langGrid.Controls.Add(langTitle,0,0);langGrid.SetColumnSpan(langTitle,3);
                var languageButtons=new Dictionary<string,ActionButton>();
                for(int i=0;i<L.Languages.Length;i++){
                    string code=L.Languages[i].Key;
                    var button=MakeButton(L.Languages[i].Value);button.Tag=code;button.Margin=new Padding(2,2,2,3);
                    languageButtons.Add(code,button);langGrid.Controls.Add(button,i%3,1+i/3);
                }
                shell.Controls.Add(langGrid,0,1);
                var section=LabelOf(L.T("Windows integration"),Gold,11,true);shell.Controls.Add(section,0,2);
                bool starts=false,startupReadable=true;try{starts=DesktopIntegration.StartsWithWindows();}catch{startupReadable=false;}
                var start=new SwitchRow{Kind="startup",Active=starts,Enabled=startupReadable,Dock=DockStyle.Fill};
                var tray=new SwitchRow{Kind="tray",Active=saved.CloseToTray,Dock=DockStyle.Fill};
                start.Click+=(s,e)=>{if(start.Enabled)start.Active=!start.Active;};tray.Click+=(s,e)=>tray.Active=!tray.Active;
                shell.Controls.Add(start,0,3);shell.Controls.Add(tray,0,4);
                var privacyTitle=LabelOf(L.T("Privacy"),Gold,11,true);shell.Controls.Add(privacyTitle,0,5);
                var privacy=new SwitchRow{Kind="privacy",Active=hideRiotId,Dock=DockStyle.Fill};
                privacy.Click+=(s,e)=>{privacy.Active=!privacy.Active;SetHideRiotId(privacy.Active);};
                shell.Controls.Add(privacy,0,6);
                var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Margin=Padding.Empty};
                var ok=MakeButton(L.T("Save"));ok.Dock=DockStyle.None;ok.Size=new Size(112,36);ok.ForeColor=Green;ok.Emphasized=true;
                var cancel=MakeButton(L.T("Cancel"));cancel.Dock=DockStyle.None;cancel.Size=new Size(112,36);cancel.Click+=(s,e)=>dialog.Close();
                actions.Controls.Add(ok);actions.Controls.Add(cancel);shell.Controls.Add(actions,0,7);
                Action refresh=()=>{dialog.Text=heading.Text=L.T("Settings");langTitle.Text=L.T("Language");section.Text=L.T("Windows integration");privacyTitle.Text=L.T("Privacy");foreach(var item in languageButtons){bool active=item.Key==L.Language;item.Value.ForeColor=active?Green:TextColor;item.Value.Emphasized=active;item.Value.Invalidate();}dismiss.AccessibleName=L.T("Close");
                    start.Text=L.T("Start with Windows");start.Subtitle=L.T("Launch at sign-in");tray.Text=L.T("Close to system tray");tray.Subtitle=L.T("Keep running when the window closes");start.AccessibleName=start.Text;tray.AccessibleName=tray.Text;privacy.Text=L.T("Hide Riot ID");privacy.Subtitle=L.T("Hide your account name on the dashboard");privacy.AccessibleName=privacy.Text;start.Invalidate();tray.Invalidate();privacy.Invalidate();ok.Text=L.T("Save");cancel.Text=L.T("Cancel");};
                foreach(var item in languageButtons){string code=item.Key;item.Value.Click+=(s,e)=>{if(L.Language!=code)ApplyLanguage(code);refresh();};}refresh();
                ok.Click+=(s,e)=>{
                    try{if(startupReadable&&start.Active!=starts)DesktopIntegration.SetStartup(start.Active);}
                    catch{ShowToast(L.T("Settings"),L.T("Startup setting could not be changed."),Screen.FromControl(dialog).WorkingArea);return;}
                    saved.CloseToTray=tray.Active;trayIcon.Visible=saved.CloseToTray;Persist();dialog.Close();
                };
                dialog.Controls.Add(shell);dialog.AcceptButton=ok;dialog.CancelButton=cancel;dialog.FormClosed+=(s,e)=>{settingsWindow=null;settingsButton.Emphasized=false;};dialog.Location=DesktopIntegration.CenterWithin(Bounds,dialog.Size,Screen.FromControl(this).WorkingArea);DesktopIntegration.ShowPanel(dialog,this);
        }
        void ChoosePath(){
            if(pathWindow!=null&&!pathWindow.IsDisposed){pathWindow.Close();return;}
            CloseSettingsPanels();CloseUpdatePanel();pathButton.Emphasized=true;
            var dialog=new Form{Text=L.T("Connection settings"),ClientSize=new Size(560,318),StartPosition=FormStartPosition.Manual,FormBorderStyle=FormBorderStyle.None,MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,BackColor=Bg,ForeColor=TextColor,Font=new Font("Segoe UI",10F)};pathWindow=dialog;
                dialog.Icon=Icon;string selected=saved.Path??"";
                var shell=new RoundedCard{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(20,12,20,16)};
                shell.RowStyles.Add(new RowStyle(SizeType.Absolute,40));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,44));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,75));shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,43));
                var head=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
                head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));head.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,38));
                head.Controls.Add(LabelOf(L.T("Connection settings"),TextColor,15,true),0,0);
                var close=new ActionButton{Text="×",Dock=DockStyle.Fill,ForeColor=Muted,Margin=new Padding(4,2,0,4)};close.Click+=(s,e)=>dialog.Close();head.Controls.Add(close,1,0);
                shell.Controls.Add(head,0,0);
                shell.Controls.Add(LabelOf(L.T("Choose the game folder if automatic detection fails."),Muted,10,false),0,1);
                var mode=new RoundedCard{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(12,7,12,7),Margin=new Padding(0,4,0,4)};
                mode.RowStyles.Add(new RowStyle(SizeType.Absolute,24));mode.RowStyles.Add(new RowStyle(SizeType.Percent,100));
                var modeLabel=LabelOf("",Gold,10,true);mode.Controls.Add(modeLabel,0,0);
                var pathLabel=LabelOf("",TextColor,9,false);pathLabel.AutoEllipsis=true;mode.Controls.Add(pathLabel,0,1);shell.Controls.Add(mode,0,2);
                Action update=()=>{bool auto=String.IsNullOrEmpty(selected);modeLabel.Text=auto?L.T("●  Automatic detection"):L.T("●  Custom installation folder");modeLabel.ForeColor=auto?Green:Gold;pathLabel.Text=auto?L.T("The installation is detected when the client opens."):selected;};
                var routeRow=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2,Margin=new Padding(0,8,0,2)};
                routeRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));routeRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
                routeRow.RowStyles.Add(new RowStyle(SizeType.Absolute,39));routeRow.RowStyles.Add(new RowStyle(SizeType.Percent,100));
                var autoButton=MakeButton(L.T("Auto detect"));autoButton.Click+=(s,e)=>{selected="";update();};routeRow.Controls.Add(autoButton,0,0);
                var browse=MakeButton(L.T("Browse folder…"));browse.Glyph="folder";
                var routeHint=LabelOf(L.T("Select the League of Legends installation folder."),Muted,9,false);
                browse.Click+=(s,e)=>{
                    try{
                        string previous=selected;
                        if(!String.IsNullOrEmpty(previous)&&!Directory.Exists(previous))previous=System.IO.Path.GetDirectoryName(previous);
                        string candidate=ExplorerFolders.Pick(dialog,previous);
                        if(String.IsNullOrEmpty(candidate))return;
                        if(!File.Exists(System.IO.Path.Combine(candidate,"LeagueClient.exe"))&&!File.Exists(System.IO.Path.Combine(candidate,"LeagueClientUx.exe"))&&!File.Exists(System.IO.Path.Combine(candidate,"lockfile"))){
                            routeHint.Text=L.T("No League client found in this folder. Choose the correct folder.");routeHint.ForeColor=Color.FromArgb(255,191,123);return;
                        }
                        selected=candidate;routeHint.Text=L.T("Installation folder selected.");routeHint.ForeColor=Green;update();
                    }catch(Exception){routeHint.Text=L.T("Could not open folder picker. Try automatic detection.");routeHint.ForeColor=Color.FromArgb(255,191,123);}
                };
                routeRow.Controls.Add(browse,1,0);routeRow.Controls.Add(routeHint,0,1);routeRow.SetColumnSpan(routeHint,2);shell.Controls.Add(routeRow,0,3);
                var actions=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=Padding.Empty};
                actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,100));actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,118));
                var cancel=MakeButton(L.T("Cancel"));cancel.Click+=(s,e)=>dialog.Close();actions.Controls.Add(cancel,1,0);
                var ok=MakeButton(L.T("Save"));ok.ForeColor=Green;ok.Emphasized=true;ok.Click+=(s,e)=>{saved.Path=selected;RefreshOptions();Persist();Log("Connection settings saved.");dialog.Close();};actions.Controls.Add(ok,2,0);
                shell.Controls.Add(actions,0,4);dialog.Controls.Add(shell);dialog.CancelButton=cancel;dialog.AcceptButton=ok;update();
                dialog.FormClosed+=(s,e)=>{pathWindow=null;pathButton.Emphasized=false;};dialog.Location=DesktopIntegration.CenterWithin(Bounds,dialog.Size,Screen.FromControl(this).WorkingArea);DesktopIntegration.ShowPanel(dialog,this);
        }
        void UI(Action action){if(closing||IsDisposed||!IsHandleCreated)return;try{BeginInvoke((MethodInvoker)(()=>{if(!closing)action();}));}catch(InvalidOperationException){}}
        void RefreshLogState(){copy.Enabled=clear.Enabled=logs.Items.Count>0;emptyLog.Visible=logs.Items.Count==0;logHoverIndex=-1;logTip.SetToolTip(logs,null);}
        void Log(string msg){
            try{lock(logGate){Directory.CreateDirectory(Storage.Folder);string file=System.IO.Path.Combine(Storage.Folder,"activity.log");if(File.Exists(file)&&new FileInfo(file).Length>262144)File.Delete(file);File.AppendAllText(file,DateTime.Now.ToString("s")+" "+msg+Environment.NewLine);}}catch{}
            UI(()=>{if(msg=="Match accepted.")acceptCount.Text=(++accepted).ToString();
            else if(msg.StartsWith("Champion selected:"))pickCount.Text=(++picked).ToString();
            else if(msg.StartsWith("Champion locked:"))lockCount.Text=(++locked).ToString();
            else if(msg.StartsWith("Champion banned:"))banCount.Text=(++banned).ToString();
            logs.Items.Insert(0,new LogEntry(msg));while(logs.Items.Count>160)logs.Items.RemoveAt(logs.Items.Count-1);RefreshLogState();});}
        void Status(bool connected,string status,string p){UI(()=>{connectedNow=connected;statusKey=status;phaseKey=connected?Engine.PhaseName(p):"Disconnected";if(!connected||p!="ChampSelect")ClosePickWarning();RefreshStatus();});}
        bool EnabledNow(string key){lock(gate){if(stop.WaitOne(0))return false;return key=="accept"?options.Accept:key=="pick"?options.Pick:key=="lock"?options.Lock:options.Ban;}}
        string ChampName(int id){lock(gate){string n;return champNames.TryGetValue(id,out n)?n:id.ToString();}}
        Image GetPortrait(string token){int id=ChampionPreference.Resolve(token,champIds);return portraits!=null&&id>0?portraits.Get(id):null;}
        string LocalChampion(string token){int id=ChampionPreference.StoredId(token);string name;if(id>0){lock(gate){if(champNames.TryGetValue(id,out name))return name;}if(englishNames.TryGetValue(id,out name))return name;}return token;}
        string EnglishChampion(string token){string name;return englishNames.TryGetValue(ChampionPreference.StoredId(token),out name)?name:LocalChampion(token);}
        string DisplayChampion(string token){string name;return localizedNames.TryGetValue(ChampionPreference.StoredId(token),out name)?name:L.Language=="en"?EnglishChampion(token):LocalChampion(token);}
        void ApplyNameMaps(string language,Dictionary<int,string> english,Dictionary<int,string> names){
            UI(()=>{if(L.Language!=language)return;englishNames=english;localizedNames=names;
                bool migrated=false;loading=true;
                try{foreach(var box in picks.Concat(bans)){
                    if(ChampionPreference.StoredId(box.Text)==0){int id=ChampionPreference.ResolveLegacy(box.Text,champIds,english,names);if(id>0){box.Text=id.ToString();migrated=true;}}
                    box.RefreshNames();
                }}finally{loading=false;}
                if(migrated){RefreshOptions();saveTimer.Stop();saveTimer.Start();}
            });
        }
        Dictionary<int,string> ReadNameCache(string language){
            Dictionary<int,string> names;if(nameMemory.TryGetValue(language,out names))return names;
            try{string file=System.IO.Path.Combine(Storage.Folder,"names-"+PortraitSource.Locale(language)+".json");if(File.Exists(file)&&new FileInfo(file).Length<131072){
                var raw=new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(File.ReadAllText(file));
                if(raw!=null)return raw.Where(x=>ChampionPreference.StoredId(x.Key)>0&&!String.IsNullOrWhiteSpace(x.Value)&&x.Value.Length<=100&&!x.Value.Any(Char.IsControl)).GroupBy(x=>ChampionPreference.StoredId(x.Key)).ToDictionary(x=>x.Key,x=>x.First().Value);
            }}catch{}
            return new Dictionary<int,string>();
        }
        Dictionary<int,string> FetchNames(PortraitSource source,string language,Dictionary<int,string> fallback){
            Dictionary<int,string> names;if(nameMemory.TryGetValue(language,out names))return names;
            try{names=source.GetNames(language);if(names.Count>0){nameMemory[language]=names;try{Directory.CreateDirectory(Storage.Folder);File.WriteAllText(System.IO.Path.Combine(Storage.Folder,"names-"+PortraitSource.Locale(language)+".json"),new JavaScriptSerializer().Serialize(names.ToDictionary(x=>x.Key.ToString(),x=>x.Value)));}catch{}return names;}}catch{}
            return fallback;
        }
        void NameWork(){
            var source=new PortraitSource();var waits=new WaitHandle[]{stop,nameWake};
            while(WaitHandle.WaitAny(waits)==1){
                string language=requestedLanguage;var english=ReadNameCache("en");var names=language=="en"?english:ReadNameCache(language);
                ApplyNameMaps(language,english,names);
                if(stop.WaitOne(0))return;
                english=FetchNames(source,"en",english);
                if(requestedLanguage!=language)continue;
                names=language=="en"?english:FetchNames(source,language,names);
                ApplyNameMaps(language,english,names);
            }
        }
        void RefreshPortraits(){RefreshPortraits(true);}
        void RefreshPortraits(bool force){
            if(portraits==null||portraitStatus==null)return;
            int total=champIds.Values.Distinct().Count(),count=portraits.CountReady(champIds.Values);
            if(!force&&portraitTotal==total&&portraitReady==count)return;
            portraitReady=count;portraitTotal=total;
            foreach(var box in picks.Concat(bans))if(box!=null)box.RefreshPortrait();
            string value=total==0||count==total?"":L.T("Images")+" "+count+"/"+total;
            if(portraitStatus.Text!=value)portraitStatus.Text=value;
            portraitStatus.ForeColor=total>0&&count==total?Green:Muted;
            retryPortraits.Visible=total>0&&count<total;
        }
        void ApplyRoster(Dictionary<string,int> roster){
            loading=true;
            foreach(var box in picks.Concat(bans)){int id=ChampionPreference.Resolve(box.Text,champIds);if(id>0)box.Text=id.ToString();}
            champIds.Clear();foreach(var kv in roster)if(ChampionRoster.IsStandard(kv.Value)&&!String.IsNullOrWhiteSpace(kv.Key))champIds[kv.Key]=kv.Value;
            lock(gate){champNames.Clear();foreach(var kv in champIds)champNames[kv.Value]=kv.Key;}
            var tokens=champIds.Values.Distinct().Select(id=>id.ToString()).ToArray();
            foreach(var box in picks.Concat(bans)){
                int id=ChampionPreference.ResolveLegacy(box.Text,champIds,englishNames,localizedNames);if(id>0)box.Text=id.ToString();
                box.SetChoices(tokens);box.RefreshNames();
            }
            loading=false;RefreshOptions();RefreshPortraits();if(portraits!=null)portraits.Prefetch(champIds.Values);
        }
        void LoadCachedRoster(){
            try{string file=System.IO.Path.Combine(Storage.Folder,"champions.json");
                if(File.Exists(file)&&new FileInfo(file).Length<131072){var roster=new JavaScriptSerializer().Deserialize<Dictionary<string,int>>(File.ReadAllText(file));var repaired=ChampionRoster.RepairCached(roster);if(repaired.Count>0)ApplyRoster(repaired);}
            }catch{}
        }
        void LoadChampions(object rows){
            var roster=ChampionRoster.FromClient(rows);
            if(roster.Count==0)return;
            try{Directory.CreateDirectory(Storage.Folder);File.WriteAllText(System.IO.Path.Combine(Storage.Folder,"champions.json"),new JavaScriptSerializer().Serialize(roster));}catch{}
            UI(()=>{ApplyRoster(roster);saveTimer.Stop();saveTimer.Start();});
        }
        void SetIdentityClient(Lcu value){
            identityClient=value;
            UI(()=>{if(!Object.ReferenceEquals(identityClient,value))return;riotId="";RefreshStatus();});
        }
        void IdentityWork(){
            Lcu last=null;DateTime next=DateTime.MinValue;int lastVisibility=-1;
            while(!stop.WaitOne(0)){
                var current=identityClient;
                int visibility=identityVisibilityGeneration;
                if(!Object.ReferenceEquals(last,current)||lastVisibility!=visibility){last=current;lastVisibility=visibility;next=DateTime.MinValue;}
                if(!hideRiotId&&current!=null&&DateTime.UtcNow>=next){
                    string identity="";
                    try{identity=ClientIdentity.Read(current);}
                    catch(WebException e){if(e.Response!=null)e.Response.Close();}
                    catch(Exception){}
                    next=DateTime.UtcNow.AddSeconds(identity.Length>0?5:4);
                    string display=identity;
                    UI(()=>{if(!hideRiotId&&identityVisibilityGeneration==visibility&&Object.ReferenceEquals(identityClient,current)){riotId=display;RefreshStatus();}});
                }
                stop.WaitOne(500);
            }
        }
        void Work(){
            IClient client=null;Engine engine=null;string activePath=null;bool loaded=false;
            while(!stop.WaitOne(0)){
                Options opt;lock(gate)opt=options;
                if(opt.Path!=activePath){client=null;SetIdentityClient(null);if(portraits!=null)portraits.SetClient(null);activePath=opt.Path;}
                try{
                    if(client==null){string file=Lcu.Discover(opt.Path);if(file==null){Status(false,"Waiting for client","None");stop.WaitOne(1800);continue;}
                        client=new Lcu(file);SetIdentityClient(((Lcu)client).CreatePeer());if(portraits!=null)portraits.SetClient((Lcu)client);UI(RefreshPortraits);engine=new Engine(Log,ChampName,null,AlertPickConflict);loaded=false;}
                    string p=engine.Tick(client,opt,EnabledNow);Status(true,"Client connected",p);
                    if(!loaded){try{var data=client.Request("GET",Engine.Champions);((Lcu)client).SetPortraitPaths(data);if(portraits!=null)portraits.SetClient((Lcu)client);LoadChampions(data);loaded=Json.Arr(data).Any();}catch(WebException){}}
                }catch(WebException e){
                    var resp=e.Response as HttpWebResponse;int code=resp==null?0:(int)resp.StatusCode;if(resp!=null)resp.Close();
                    if(code!=404&&code!=409){client=null;SetIdentityClient(null);if(portraits!=null)portraits.SetClient(null);Status(false,"Reconnecting","None");}
                }catch(Exception){client=null;SetIdentityClient(null);if(portraits!=null)portraits.SetClient(null);Status(false,"Reconnecting","None");}
                stop.WaitOne(client!=null?800:1800);
            }
        }
    }
    public static class Program {
        [STAThread] public static void Main(string[] args) {
            if(args.Length>0&&args[0]=="--apply-release"){ReleaseUpdater.Apply(args);return;}
            if(args.Length>0&&args[0]=="--apply-update"){GitUpdater.Apply(args);return;}
            if(args.Contains("--self-test")) {
                try { SelfTests.Run();File.WriteAllText("test-result.txt","PASS - all self-tests passed.");}
                catch(Exception e){File.WriteAllText("test-result.txt","FAIL - "+e.Message);Environment.ExitCode=1;}
                return;
            }
            if(GitUpdater.UpdateInProgress())return;
            bool first;
            using(var mutex=new Mutex(true,"Local\\LoLReady.SingleInstance.v03",out first)){
                if(!first){
                    if(!args.Contains("--startup"))try{using(var signal=EventWaitHandle.OpenExisting(DesktopIntegration.RestoreEvent))signal.Set();}catch(WaitHandleCannotBeOpenedException){}
                    return;
                }
                ServicePointManager.SecurityProtocol=(SecurityProtocolType)3072;
                Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException+=(sender,eventArgs)=>{try{Directory.CreateDirectory(Storage.Folder);File.AppendAllText(System.IO.Path.Combine(Storage.Folder,"ui-error.log"),DateTime.Now.ToString("s")+" "+eventArgs.Exception.GetType().Name+" "+eventArgs.Exception.StackTrace+Environment.NewLine);}catch{}};
                using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,DesktopIntegration.RestoreEvent))Application.Run(new MainForm(signal));
            }
        }
    }
}
