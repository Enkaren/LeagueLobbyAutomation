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
        public string Path {get;set;}
        public Saved(){Picks=new string[3];Bans=new string[3];Path="";}
    }
    public static class Storage {
        public static readonly string Folder=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LoLReady");
        public static readonly string FileName=System.IO.Path.Combine(Folder,"preferences.json");
        public static Saved Load(string file) {
            try { return new JavaScriptSerializer().Deserialize<Saved>(File.ReadAllText(file)) ?? new Saved(); }
            catch {return new Saved();}
        }
        public static void Save(string file,Saved saved) {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
            string tmp=file+".tmp";File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(saved));
            if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
        }
    }
    public sealed class MainForm : Form {
        static readonly Color Bg=Palette.Bg, PanelBg=Palette.Card,
            Line=Color.FromArgb(44,49,59), TextColor=Color.FromArgb(237,240,246),
            Muted=Color.FromArgb(148,157,172), Gold=Color.FromArgb(230,189,116), Green=Color.FromArgb(91,212,173);
        readonly object gate=new object();
        readonly object logGate=new object();
        readonly ManualResetEvent stop=new ManualResetEvent(false);
        readonly System.Windows.Forms.Timer saveTimer=new System.Windows.Forms.Timer();
        readonly ChampionPicker[] picks=new ChampionPicker[3],bans=new ChampionPicker[3];
        readonly Dictionary<string,int> champIds=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<int,string> champNames=new Dictionary<int,string>();
        readonly Dictionary<string,SwitchRow> switches=new Dictionary<string,SwitchRow>();
        ChromeButton maximizeButton;
        bool titleDragging, maximizeQueued; Point dragStart, formStart;
        DateTime lastMaximize=DateTime.MinValue;
        readonly Dictionary<string,bool> toggles=new Dictionary<string,bool>{{"accept",false},{"pick",false},{"lock",false},{"ban",false}};
        readonly Label connection,phase,acceptCount,pickCount,lockCount,banCount,saveLabel,activeCount;
        PortraitCache portraits;
        readonly ListBox logs;
        readonly Saved saved;
        Options options=new Options();
        int accepted,picked,locked,banned;
        bool loading=true,closing=false,selectionWarning=false;

        public MainForm() {
            Text="LoL Ready • v0.3.4"; FormBorderStyle=FormBorderStyle.None; Width=1140; Height=790; MinimumSize=new Size(960,720);
            AutoScaleMode=AutoScaleMode.None;
            BackColor=Bg; ForeColor=TextColor; Font=new Font("Segoe UI",10F); StartPosition=FormStartPosition.CenterScreen;
            ShowIcon=true;ShowInTaskbar=true;try{Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}
            saved=Storage.Load(Storage.FileName);
            var outer=new TableLayoutPanel {Dock=DockStyle.Fill,BackColor=Bg,Padding=new Padding(24,9,24,15),ColumnCount=1,RowCount=3};
            outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            outer.RowStyles.Add(new RowStyle(SizeType.Absolute,64));
            outer.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            outer.RowStyles.Add(new RowStyle(SizeType.Absolute,45));
            Controls.Add(outer);
            var header=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=new Padding(0,0,0,8)};
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,134));header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,194));
            var brand=LabelOf("Kontrol paneli",TextColor,23,true);brand.Dock=DockStyle.Fill;brand.TextAlign=ContentAlignment.MiddleLeft;
            connection=LabelOf("●  İstemci aranıyor",Muted,10,true);connection.Dock=DockStyle.Fill;connection.TextAlign=ContentAlignment.MiddleCenter;
            activeCount=LabelOf("0 / 4 etkin",Muted,10,true);activeCount.TextAlign=ContentAlignment.MiddleCenter;
            var activeChip=new RoundedCard{Dock=DockStyle.Fill,ColumnCount=1,RowCount=1,Margin=new Padding(8,10,0,10),Padding=new Padding(6)};activeChip.Controls.Add(activeCount,0,0);
            var connectionChip=new RoundedCard{Dock=DockStyle.Fill,ColumnCount=1,RowCount=1,Margin=new Padding(8,10,0,10),Padding=new Padding(6)};connectionChip.Controls.Add(connection,0,0);
            header.Controls.Add(brand,0,0);header.Controls.Add(activeChip,1,0);header.Controls.Add(connectionChip,2,0);outer.Controls.Add(header,0,0);
            var chrome=new Panel{Dock=DockStyle.Top,Height=49,BackColor=Bg};
            var mark=new BrandMark{Dock=DockStyle.Left,Width=52};
            var title=LabelOf("LoL Ready   ·   v0.3.4",TextColor,11,true);title.Dock=DockStyle.Fill;
            var closeButton=new ChromeButton{Glyph="close",IsClose=true,Dock=DockStyle.Right,Width=47,AccessibleName="Kapat"};
            maximizeButton=new ChromeButton{Glyph="max",Dock=DockStyle.Right,Width=44,AccessibleName="Büyüt veya geri yükle"};
            var minimizeButton=new ChromeButton{Glyph="min",Dock=DockStyle.Right,Width=44,AccessibleName="Küçült"};
            closeButton.Click+=(s,e)=>Close();maximizeButton.Click+=(s,e)=>QueueMaximize();minimizeButton.Click+=(s,e)=>WindowState=FormWindowState.Minimized;
            foreach(Control c in new Control[]{chrome,mark,title}){c.MouseDown+=TitleDown;c.MouseMove+=TitleMove;c.MouseUp+=TitleUp;c.MouseDoubleClick+=(s,e)=>{if(e.Button==MouseButtons.Left)QueueMaximize();};}
            chrome.Controls.Add(title);chrome.Controls.Add(mark);chrome.Controls.Add(minimizeButton);chrome.Controls.Add(maximizeButton);chrome.Controls.Add(closeButton);
            Controls.Add(chrome);chrome.SendToBack();
            Resize+=(s,e)=>{maximizeButton.Glyph=WindowState==FormWindowState.Maximized?"restore":"max";maximizeButton.Invalidate();};

            var setup=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0,0,0,10)};
            setup.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,322));setup.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            var left=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=new Padding(0,0,9,0)};
            left.RowStyles.Add(new RowStyle(SizeType.Absolute,292));left.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var right=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=new Padding(9,0,0,0)};
            right.RowStyles.Add(new RowStyle(SizeType.Absolute,322));right.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            setup.Controls.Add(left,0,0);setup.Controls.Add(right,1,0);outer.Controls.Add(setup,0,1);
            var automation=Card(5);
            automation.RowStyles.Add(new RowStyle(SizeType.Absolute,32));
            for(int i=0;i<4;i++)automation.RowStyles.Add(new RowStyle(SizeType.Percent,25));
            automation.Controls.Add(LabelOf("Otomasyon",TextColor,12,true),0,0);
            AddToggle(automation,1,"accept","Maç kabulü","Maç bulunduğunda");
            AddToggle(automation,2,"pick","Şampiyon seçimi","Tercih sırasına göre");
            AddToggle(automation,3,"lock","Kilitleme","Seçimi onayla");
            AddToggle(automation,4,"ban","Şampiyon banı","Ban sıran geldiğinde");
            automation.Margin=new Padding(0,0,0,12);left.Controls.Add(automation,0,0);

            var preferences=Card(3);preferences.Margin=new Padding(0,0,0,12);
            preferences.RowStyles.Add(new RowStyle(SizeType.Absolute,32));
            preferences.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            preferences.RowStyles.Add(new RowStyle(SizeType.Absolute,25));
            preferences.Controls.Add(LabelOf("Şampiyon tercihleri",TextColor,12,true),0,0);
            var columns=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0)};
            columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            columns.Controls.Add(PrefColumn("SEÇİM",picks,saved.Picks,Palette.Gold),0,0);
            columns.Controls.Add(PrefColumn("BAN",bans,saved.Bans,Palette.Rose),1,0);
            preferences.Controls.Add(columns,0,1);
            saveLabel=LabelOf("Şampiyonları arayarak listeden seç. Tercihler otomatik kaydedilir.",Muted,9,false);saveLabel.Dock=DockStyle.Fill;preferences.Controls.Add(saveLabel,0,2);
            right.Controls.Add(preferences,0,0);

            var summary=Card(3);
            summary.RowStyles.Add(new RowStyle(SizeType.Absolute,30));summary.RowStyles.Add(new RowStyle(SizeType.Absolute,36));summary.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            summary.Controls.Add(LabelOf("Oturum özeti",TextColor,12,true),0,0);
            phase=LabelOf("Bekleniyor",Gold,16,true);summary.Controls.Add(phase,0,1);
            var stats=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2,BackColor=PanelBg,Margin=new Padding(0,4,0,0)};
            stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            stats.RowStyles.Add(new RowStyle(SizeType.Percent,50));stats.RowStyles.Add(new RowStyle(SizeType.Percent,50));
            acceptCount=MiniStat(stats,0,0,"Kabul");pickCount=MiniStat(stats,1,0,"Seçim");lockCount=MiniStat(stats,0,1,"Kilitleme");banCount=MiniStat(stats,1,1,"Ban");
            summary.Controls.Add(stats,0,2);left.Controls.Add(summary,0,1);

            var history=Card(2);history.RowStyles.Add(new RowStyle(SizeType.Absolute,33));
            history.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var logHeader=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=new Padding(0)};
            logHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));logHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,87));logHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,91));
            logHeader.Controls.Add(LabelOf("İşlem geçmişi",TextColor,12,true),0,0);
            var clear=MakeButton("Temizle");clear.Click+=(s,e)=>logs.Items.Clear();logHeader.Controls.Add(clear,2,0);
            var copy=MakeButton("Kopyala");copy.Click+=(s,e)=>{try{if(logs.Items.Count>0)Clipboard.SetText(String.Join(Environment.NewLine,logs.Items.Cast<object>().Select(x=>x.ToString())));}catch(Exception){}};logHeader.Controls.Add(copy,1,0);
            history.Controls.Add(logHeader,0,0);
            logs=new ListBox {Dock=DockStyle.Fill,BackColor=Color.FromArgb(19,22,27),ForeColor=TextColor,BorderStyle=BorderStyle.None,Font=new Font("Segoe UI",10F),DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=31,IntegralHeight=false,HorizontalScrollbar=true,Margin=new Padding(0,4,0,0)};
            logs.DrawItem+=(s,e)=>{if(e.Index<0)return;string line=logs.Items[e.Index].ToString();bool selected=(e.State&DrawItemState.Selected)!=0;
                using(var brush=new SolidBrush(selected?Color.FromArgb(41,55,73):e.Index%2==0?Color.FromArgb(17,24,34):Color.FromArgb(20,28,40)))e.Graphics.FillRectangle(brush,e.Bounds);
                Color fg=line.Contains("doğrulanamadı")||line.Contains("onay alınamadı")?Color.FromArgb(255,195,130):line.Contains("kilitlendi:")||line.Contains("banlandı:")||line.Contains("kabul edildi")?Green:TextColor;
                string timestamp=line.Length>=8?line.Substring(0,8):"";string message=line.Length>=11?line.Substring(11):line;
                using(var dot=new SolidBrush(fg==TextColor?Palette.Muted:fg))e.Graphics.FillEllipse(dot,e.Bounds.X+9,e.Bounds.Y+13,5,5);
                TextRenderer.DrawText(e.Graphics,timestamp,logs.Font,new Rectangle(e.Bounds.X+22,e.Bounds.Y,76,e.Bounds.Height),Muted,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(e.Graphics,message,logs.Font,new Rectangle(e.Bounds.X+105,e.Bounds.Y,Math.Max(1,e.Bounds.Width-110),e.Bounds.Height),fg,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
            };
            history.Controls.Add(logs,0,1);right.Controls.Add(history,0,1);

            var footer=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=new Padding(0,6,0,0)};
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,145));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,145));
            var note=LabelOf("Riot onayı yoktur; hesap yaptırımı riski vardır.",Muted,9,false);note.Dock=DockStyle.Fill;note.TextAlign=ContentAlignment.MiddleLeft;
            footer.Controls.Add(note,0,0);
            var path=MakeButton("Bağlantı ayarları");path.Click+=(s,e)=>ChoosePath();footer.Controls.Add(path,1,0);
            var halt=MakeButton("Tümünü durdur");halt.ForeColor=Color.FromArgb(255,190,194);halt.Click+=(s,e)=>DisableAll();footer.Controls.Add(halt,2,0);
            outer.Controls.Add(footer,0,2);
            saveTimer.Interval=400;saveTimer.Tick+=(s,e)=>{saveTimer.Stop();Persist();};
            portraits=new PortraitCache(UI,RefreshPortraits);
            LoadCachedRoster();
            loading=false;RefreshToggle();RefreshOptions();
            Shown+=(s,e)=>{var t=new Thread(Work){IsBackground=true};t.Start();};
            FormClosing+=(s,e)=>{closing=true;stop.Set();saveTimer.Stop();Persist();if(portraits!=null)portraits.Dispose();};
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
        static Label LabelOf(string text,Color color,float size,bool bold) {
            return new Label {Text=text,ForeColor=color,BackColor=Color.Transparent,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),AutoSize=false,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Margin=new Padding(0)};
        }
        static TableLayoutPanel Card(int rows) {
            var card=new RoundedCard{Dock=DockStyle.Fill,ColumnCount=1,RowCount=rows,BackColor=PanelBg,Padding=new Padding(16,12,16,12),Margin=new Padding(0)};
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));return card;
        }
        static Button MakeButton(string text) {
            return new ActionButton {Text=text,Dock=DockStyle.Fill,ForeColor=TextColor,Margin=new Padding(4,3,0,3),TabStop=true};
        }
        void AddToggle(TableLayoutPanel container,int row,string key,string title,string desc) {
            var b=new SwitchRow{Text=title,Subtitle=desc,Kind=key,Dock=DockStyle.Fill,Margin=new Padding(0,1,0,1),AccessibleName=title};
            switches[key]=b;b.Click+=(s,e)=>{if(!b.Enabled)return;toggles[key]=!toggles[key];if(!toggles["pick"])toggles["lock"]=false;RefreshToggle();RefreshOptions();Log(title+": "+(toggles[key]?"Açık":"Kapalı"));if(key=="ban"&&toggles[key]){var ids=Resolve(bans);Log("Ban tercihleri: "+(ids.Length==0?"henüz tanınmadı":String.Join(", ",ids.Select(ChampName))));}};
            container.Controls.Add(b,0,row);
        }
        TableLayoutPanel PrefColumn(string title,ChampionPicker[] boxes,string[] values,Color accent) {
            var grid=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=4,ColumnCount=1,Margin=new Padding(3,0,8,0)};
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute,26));
            for(int i=0;i<3;i++)grid.RowStyles.Add(new RowStyle(SizeType.Percent,100f/3));
            grid.Controls.Add(LabelOf(title,accent,10,true),0,0);
            for(int i=0;i<3;i++){
                var row=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0,3,0,3)};
                row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,24));row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                row.Controls.Add(LabelOf((i+1).ToString(),accent,10,true),0,0);
                var box=new ChampionPicker{Dock=DockStyle.Fill,Margin=new Padding(0,2,0,2),AccessibleName=title+" "+(i+1),Accent=accent,PortraitProvider=GetPortrait};
                box.Text=values!=null&&i<values.Length?values[i]??"":"";
                box.TextChanged+=(s,e)=>{if(loading)return;selectionWarning=false;RefreshOptions();saveTimer.Stop();saveTimer.Start();saveLabel.ForeColor=Muted;saveLabel.Text="Kaydediliyor…";};
                box.InvalidChoice+=(s,e)=>{selectionWarning=true;RefreshOptions();saveTimer.Stop();saveTimer.Start();saveLabel.ForeColor=Color.FromArgb(255,191,123);saveLabel.Text="Geçerli bir şampiyonu listeden seçmelisin.";};
                boxes[i]=box;row.Controls.Add(box,1,0);grid.Controls.Add(row,0,i+1);
            }
            return grid;
        }
        Label MiniStat(TableLayoutPanel parent,int col,int row,string title){
            var card=new RoundedCard{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=new Padding(3),Padding=new Padding(10,7,10,7),BackColor=PanelBg};
            card.RowStyles.Add(new RowStyle(SizeType.Absolute,18));card.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            card.Controls.Add(LabelOf(title,Muted,9,false),0,0);var value=LabelOf("0",title=="Ban"?Palette.Rose:title=="Kilitleme"?Gold:Palette.Green,18,true);card.Controls.Add(value,0,1);
            parent.Controls.Add(card,col,row);return value;
        }
        void RefreshToggle(){
            foreach(var kv in switches){kv.Value.Active=toggles[kv.Key];kv.Value.Invalidate();}
            switches["lock"].Enabled=toggles["pick"];int n=toggles.Count(kv=>kv.Value);activeCount.Text=n+" / 4 etkin";activeCount.ForeColor=n>0?Green:Muted;
        }
        int[] Resolve(ChampionPicker[] boxes){return boxes.Select(b=>{int id;string t=b.Text.Trim();return champIds.TryGetValue(t,out id)?id:0;}).Where(i=>i>0).Distinct().Take(3).ToArray();}
        void RefreshOptions(){
            if(loading)return;
            var next=new Options{Accept=toggles["accept"],Pick=toggles["pick"],Lock=toggles["lock"],Ban=toggles["ban"],Picks=Resolve(picks),Bans=Resolve(bans),Path=saved.Path??""};
            lock(gate)options=next;
        }
        void Persist(){
            try{saved.Picks=picks.Select(b=>b.Text.Trim()).ToArray();saved.Bans=bans.Select(b=>b.Text.Trim()).ToArray();Storage.Save(Storage.FileName,saved);if(!closing&&!selectionWarning){saveLabel.ForeColor=Green;saveLabel.Text="Tercihler kaydedildi.";}}
            catch(Exception){if(!closing){saveLabel.ForeColor=Color.FromArgb(255,191,123);saveLabel.Text="Tercihler kaydedilemedi."; }}
        }
        void DisableAll(){foreach(var k in toggles.Keys.ToArray())toggles[k]=false;RefreshToggle();RefreshOptions();Log("Otomatik işlemler durduruldu.");}
        void ChoosePath(){
            using(var dialog=new Form{Text="Bağlantı ayarları",ClientSize=new Size(560,318),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.None,MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,BackColor=Bg,ForeColor=TextColor,Font=new Font("Segoe UI",10F)}){
                dialog.Icon=Icon;string selected=saved.Path??"";
                var shell=new RoundedCard{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(20,12,20,16)};
                shell.RowStyles.Add(new RowStyle(SizeType.Absolute,40));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,44));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,75));shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,43));
                var head=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
                head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));head.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,38));
                head.Controls.Add(LabelOf("Bağlantı ayarları",TextColor,15,true),0,0);
                var close=new ActionButton{Text="×",Dock=DockStyle.Fill,ForeColor=Muted,Margin=new Padding(4,2,0,4)};close.Click+=(s,e)=>dialog.DialogResult=DialogResult.Cancel;head.Controls.Add(close,1,0);
                shell.Controls.Add(head,0,0);
                shell.Controls.Add(LabelOf("LoL kurulumu otomatik bulunamazsa oyun klasörünü seçebilirsin.",Muted,10,false),0,1);
                var mode=new RoundedCard{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(12,7,12,7),Margin=new Padding(0,4,0,4)};
                mode.RowStyles.Add(new RowStyle(SizeType.Absolute,24));mode.RowStyles.Add(new RowStyle(SizeType.Percent,100));
                var modeLabel=LabelOf("",Gold,10,true);mode.Controls.Add(modeLabel,0,0);
                var pathLabel=LabelOf("",TextColor,9,false);pathLabel.AutoEllipsis=true;mode.Controls.Add(pathLabel,0,1);shell.Controls.Add(mode,0,2);
                Action update=()=>{bool auto=String.IsNullOrEmpty(selected);modeLabel.Text=auto?"●  Otomatik algılama":"●  Özel kurulum klasörü";modeLabel.ForeColor=auto?Green:Gold;pathLabel.Text=auto?"İstemci açıldığında kurulum yolu bulunur.":selected;};
                var routeRow=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2,Margin=new Padding(0,8,0,2)};
                routeRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));routeRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
                routeRow.RowStyles.Add(new RowStyle(SizeType.Absolute,39));routeRow.RowStyles.Add(new RowStyle(SizeType.Percent,100));
                var autoButton=MakeButton("Otomatik algıla");autoButton.Click+=(s,e)=>{selected="";update();};routeRow.Controls.Add(autoButton,0,0);
                var browse=MakeButton("Klasör seç…");
                var routeHint=LabelOf("League of Legends kurulum klasörünü seç.",Muted,9,false);
                browse.Click+=(s,e)=>{
                    try{
                        string previous=selected;
                        if(!String.IsNullOrEmpty(previous)&&!Directory.Exists(previous))previous=System.IO.Path.GetDirectoryName(previous);
                        string candidate=ExplorerFolders.Pick(dialog,previous);
                        if(String.IsNullOrEmpty(candidate))return;
                        if(!File.Exists(System.IO.Path.Combine(candidate,"LeagueClient.exe"))&&!File.Exists(System.IO.Path.Combine(candidate,"LeagueClientUx.exe"))&&!File.Exists(System.IO.Path.Combine(candidate,"lockfile"))){
                            routeHint.Text="Bu klasörde LoL istemcisi bulunamadı. Doğru klasörü seç.";routeHint.ForeColor=Color.FromArgb(255,191,123);return;
                        }
                        selected=candidate;routeHint.Text="Kurulum klasörü seçildi.";routeHint.ForeColor=Green;update();
                    }catch(Exception){routeHint.Text="Klasör seçici açılamadı. Otomatik algılamayı kullanabilirsin.";routeHint.ForeColor=Color.FromArgb(255,191,123);}
                };
                routeRow.Controls.Add(browse,1,0);routeRow.Controls.Add(routeHint,0,1);routeRow.SetColumnSpan(routeHint,2);shell.Controls.Add(routeRow,0,3);
                var actions=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=Padding.Empty};
                actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,100));actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,118));
                var cancel=MakeButton("İptal");cancel.DialogResult=DialogResult.Cancel;actions.Controls.Add(cancel,1,0);
                var ok=MakeButton("Kaydet");ok.ForeColor=Green;ok.DialogResult=DialogResult.OK;actions.Controls.Add(ok,2,0);
                shell.Controls.Add(actions,0,4);dialog.Controls.Add(shell);dialog.CancelButton=cancel;dialog.AcceptButton=ok;update();
                dialog.Opacity=.88;using(var fade=new System.Windows.Forms.Timer{Interval=16}){fade.Tick+=(s,e)=>{dialog.Opacity=Math.Min(1,dialog.Opacity+.06);if(dialog.Opacity>=1)fade.Stop();};dialog.Shown+=(s,e)=>fade.Start();
                    if(dialog.ShowDialog(this)==DialogResult.OK){saved.Path=selected;RefreshOptions();Persist();Log("Bağlantı ayarı kaydedildi.");}fade.Stop();}
            }
        }
        void UI(Action action){if(closing||IsDisposed||!IsHandleCreated)return;try{BeginInvoke((MethodInvoker)(()=>{if(!closing)action();}));}catch(InvalidOperationException){}}
        void Log(string msg){
            try{lock(logGate){Directory.CreateDirectory(Storage.Folder);string file=System.IO.Path.Combine(Storage.Folder,"activity.log");if(File.Exists(file)&&new FileInfo(file).Length>262144)File.Delete(file);File.AppendAllText(file,DateTime.Now.ToString("s")+" "+msg+Environment.NewLine);}}catch{}
            UI(()=>{if(msg=="Maç kabul edildi.")acceptCount.Text=(++accepted).ToString();
            else if(msg.StartsWith("Şampiyon seçildi:"))pickCount.Text=(++picked).ToString();
            else if(msg.StartsWith("Şampiyon kilitlendi:"))lockCount.Text=(++locked).ToString();
            else if(msg.StartsWith("Şampiyon banlandı:"))banCount.Text=(++banned).ToString();
            logs.Items.Insert(0,DateTime.Now.ToString("HH:mm:ss")+"   "+msg);while(logs.Items.Count>160)logs.Items.RemoveAt(logs.Items.Count-1);});}
        void Status(bool connected,string status,string p){UI(()=>{connection.Text="●  "+status;connection.ForeColor=connected?Green:Muted;phase.Text=connected?Engine.PhaseName(p):"Bağlı değil";});}
        bool EnabledNow(string key){lock(gate){if(stop.WaitOne(0))return false;return key=="accept"?options.Accept:key=="pick"?options.Pick:key=="lock"?options.Lock:options.Ban;}}
        string ChampName(int id){lock(gate){string n;return champNames.TryGetValue(id,out n)?n:id.ToString();}}
        Image GetPortrait(string name){int id;return portraits!=null&&champIds.TryGetValue(name,out id)?portraits.Get(id):null;}
        void RefreshPortraits(){foreach(var box in picks.Concat(bans))if(box!=null)box.RefreshPortrait();}
        void ApplyRoster(Dictionary<string,int> roster){
            loading=true;champIds.Clear();foreach(var kv in roster)if(kv.Value>0&&kv.Value<100000&&!String.IsNullOrWhiteSpace(kv.Key))champIds[kv.Key]=kv.Value;
            lock(gate){champNames.Clear();foreach(var kv in champIds)champNames[kv.Value]=kv.Key;}
            var names=champIds.Keys.OrderBy(x=>x,StringComparer.CurrentCultureIgnoreCase).ToArray();
            foreach(var box in picks.Concat(bans))box.SetChoices(names);
            loading=false;RefreshOptions();RefreshPortraits();
        }
        void LoadCachedRoster(){
            try{string file=System.IO.Path.Combine(Storage.Folder,"champions.json");
                if(File.Exists(file)&&new FileInfo(file).Length<131072){var roster=new JavaScriptSerializer().Deserialize<Dictionary<string,int>>(File.ReadAllText(file));if(roster!=null&&roster.Count>0)ApplyRoster(roster);}
            }catch{}
        }
        void LoadChampions(object rows){
            var roster=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            foreach(var r in Json.Arr(rows)){string name=Json.Str(Json.Get(r,"name"));int id=Json.Int(Json.Get(r,"id"));if(id>0&&id<100000&&!String.IsNullOrWhiteSpace(name))roster[name]=id;}
            if(roster.Count==0)return;
            try{Directory.CreateDirectory(Storage.Folder);File.WriteAllText(System.IO.Path.Combine(Storage.Folder,"champions.json"),new JavaScriptSerializer().Serialize(roster));}catch{}
            UI(()=>{ApplyRoster(roster);saveTimer.Stop();saveTimer.Start();});
        }
        void Work(){
            IClient client=null;Engine engine=null;string activePath=null;bool loaded=false;
            while(!stop.WaitOne(0)){
                Options opt;lock(gate)opt=options;
                if(opt.Path!=activePath){client=null;if(portraits!=null)portraits.SetClient(null);activePath=opt.Path;}
                try{
                    if(client==null){string file=Lcu.Discover(opt.Path);if(file==null){Status(false,"İstemci bekleniyor","None");stop.WaitOne(1800);continue;}
                        client=new Lcu(file);if(portraits!=null)portraits.SetClient((Lcu)client);UI(RefreshPortraits);engine=new Engine(Log,ChampName);loaded=false;}
                    string p=engine.Tick(client,opt,EnabledNow);Status(true,"İstemciye bağlı",p);
                    if(!loaded){try{var data=client.Request("GET",Engine.Champions);LoadChampions(data);loaded=Json.Arr(data).Any();}catch(WebException){}}
                }catch(WebException e){
                    var resp=e.Response as HttpWebResponse;int code=resp==null?0:(int)resp.StatusCode;if(resp!=null)resp.Close();
                    if(code!=404&&code!=409){client=null;if(portraits!=null)portraits.SetClient(null);Status(false,"Yeniden bağlanılıyor","None");}
                }catch(Exception){client=null;if(portraits!=null)portraits.SetClient(null);Status(false,"Yeniden bağlanılıyor","None");}
                stop.WaitOne(client!=null?800:1800);
            }
        }
    }
    public static class Program {
        [STAThread] public static void Main(string[] args) {
            if(args.Contains("--self-test")) {
                try { SelfTests.Run();File.WriteAllText("test-result.txt","PASS — tüm motor testleri başarılı.");}
                catch(Exception e){File.WriteAllText("test-result.txt","FAIL — "+e.Message);Environment.ExitCode=1;}
                return;
            }
            bool first;
            using(var mutex=new Mutex(true,"Local\\LoLReady.SingleInstance.v03",out first)){
                if(!first){MessageBox.Show("LoL Ready zaten çalışıyor.","LoL Ready");return;}
                ServicePointManager.SecurityProtocol=(SecurityProtocolType)3072;
                Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException+=(sender,eventArgs)=>{try{Directory.CreateDirectory(Storage.Folder);File.AppendAllText(System.IO.Path.Combine(Storage.Folder,"ui-error.log"),DateTime.Now.ToString("s")+" "+eventArgs.Exception.GetType().Name+" "+eventArgs.Exception.StackTrace+Environment.NewLine);}catch{}};
                Application.Run(new MainForm());
            }
        }
    }
}
