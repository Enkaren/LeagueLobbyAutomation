using System;
using System.Drawing;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace LoLReady {
    internal static class Palette {
        public static readonly Color Bg=Color.FromArgb(8,13,22), Card=Color.FromArgb(17,26,40),
            Input=Color.FromArgb(13,20,32), Line=Color.FromArgb(43,58,76), Text=Color.FromArgb(237,242,250),
            Muted=Color.FromArgb(150,167,191), Gold=Color.FromArgb(234,196,126), Green=Color.FromArgb(69,224,189), Rose=Color.FromArgb(240,128,145);
        public static Color Blend(Color a,Color b,float t){t=Math.Max(0,Math.Min(1,t));return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));}
        public static void Portrait(Graphics g,Rectangle rect,Image image,Color accent){
            if(rect.Width<2||rect.Height<2)return;
            Rounded(g,rect,8,Color.FromArgb(27,38,52),Color.FromArgb(54,70,89));
            if(image!=null){var state=g.Save();using(var path=Round(rect,8)){g.SetClip(path);g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(image,rect);}g.Restore(state);
                using(var path=Round(rect,8))using(var pen=new Pen(Palette.Blend(Palette.Line,accent,.74f),1.2F))g.DrawPath(pen,path);
                if(rect.Width>=32){var inset=Rectangle.Inflate(rect,-2,-2);using(var path=Round(inset,6))using(var pen=new Pen(Color.FromArgb(75,10,16,24)))g.DrawPath(pen,path);}
            }else{using(var pen=new Pen(Color.FromArgb(91,111,134),1.5F)){int x=rect.X+rect.Width/2,y=rect.Y+rect.Height/2;g.DrawEllipse(pen,x-4,y-8,8,8);g.DrawArc(pen,x-8,y+1,16,12,180,180);}}
        }
        public static GraphicsPath Round(Rectangle r,int radius) {
            int d=Math.Min(radius*2,Math.Min(r.Width,r.Height));var path=new GraphicsPath();
            if(d<=1){path.AddRectangle(r);return path;}
            path.AddArc(r.X,r.Y,d,d,180,90);path.AddArc(r.Right-d,r.Y,d,d,270,90);
            path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.X,r.Bottom-d,d,d,90,90);path.CloseFigure();return path;
        }
        public static void Rounded(Graphics g,Rectangle r,int radius,Color fill,Color border) {
            if(r.Width<=0||r.Height<=0)return;g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var path=Round(r,radius))using(var brush=new SolidBrush(fill)){g.FillPath(brush,path);if(border.A>0)using(var pen=new Pen(border))g.DrawPath(pen,path);}
        }
    }
    internal static class UiGlyph {
        public static void Draw(Graphics g,string kind,Rectangle r,Color color){
            if(String.IsNullOrEmpty(kind)||r.Width<8||r.Height<8)return;
            var state=g.Save();g.TranslateTransform(r.X,r.Y);g.ScaleTransform(r.Width/20f,r.Height/20f);g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var p=new Pen(color,1.6f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
                if(kind=="accept"){g.DrawEllipse(p,2,2,16,16);g.DrawLines(p,new[]{new Point(6,10),new Point(9,13),new Point(14,7)});}
                else if(kind=="pick"){g.DrawEllipse(p,4,4,12,12);g.DrawLine(p,10,1,10,19);g.DrawLine(p,1,10,19,10);}
                else if(kind=="lock"){g.DrawArc(p,6,2,8,10,180,180);g.DrawRectangle(p,3,8,14,10);}
                else if(kind=="ban"){g.DrawEllipse(p,2,2,16,16);g.DrawLine(p,4,16,16,4);}
                else if(kind=="history"){
                    g.DrawArc(p,2,2,16,16,208,304);
                    g.DrawLines(p,new[]{new Point(2,2),new Point(2,7),new Point(7,7)});
                    g.DrawLines(p,new[]{new Point(10,6),new Point(10,10),new Point(13,12)});
                }
                else if(kind=="stop"){g.DrawRectangle(p,5,5,10,10);}
                else if(kind=="copy"){g.DrawRectangle(p,6,5,11,13);g.DrawLines(p,new[]{new Point(13,2),new Point(2,2),new Point(2,15)});}
                else if(kind=="clear"){g.DrawLine(p,3,5,17,5);g.DrawLines(p,new[]{new Point(5,5),new Point(6,18),new Point(14,18),new Point(15,5)});g.DrawLine(p,8,2,12,2);g.DrawLine(p,9,8,9,15);g.DrawLine(p,12,8,12,15);}
                else if(kind=="settings"){g.DrawEllipse(p,6,6,8,8);for(int i=0;i<8;i++){double a=i*Math.PI/4;g.DrawLine(p,10+(float)Math.Cos(a)*7,10+(float)Math.Sin(a)*7,10+(float)Math.Cos(a)*9,10+(float)Math.Sin(a)*9);}g.DrawEllipse(p,3,3,14,14);}
                else if(kind=="folder"){g.DrawLines(p,new[]{new Point(2,5),new Point(8,5),new Point(10,7),new Point(18,7),new Point(18,17),new Point(2,17),new Point(2,5)});}
                else if(kind=="warn"){g.DrawPolygon(p,new[]{new Point(10,2),new Point(18,17),new Point(2,17)});g.DrawLine(p,10,7,10,12);g.DrawLine(p,10,14,10,15);}
                else if(kind=="close"){g.DrawLine(p,5,5,15,15);g.DrawLine(p,15,5,5,15);}
                else{g.DrawEllipse(p,2,2,16,16);g.DrawLine(p,10,9,10,14);g.DrawLine(p,10,6,10,7);}
            }g.Restore(state);
        }
    }
    internal sealed class RoundedCard : TableLayoutPanel {
        Color accent=Color.Empty;
        public Color Accent{get{return accent;}set{if(accent==value)return;accent=value;Invalidate();}}
        public RoundedCard(){DoubleBuffered=true;BackColor=Palette.Card;SetStyle(ControlStyles.ResizeRedraw,true);}
        protected override void OnPaintBackground(PaintEventArgs e){
            e.Graphics.Clear(Parent==null?Palette.Bg:Parent.BackColor);
            var rect=new Rectangle(0,0,Width-1,Height-1);if(rect.Width<=0||rect.Height<=0)return;
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            Color upper=Palette.Card,lower=Palette.Card;
            if(!accent.IsEmpty)upper=Palette.Blend(upper,accent,.045f);
            using(var path=Palette.Round(rect,13))using(Brush fill=accent.IsEmpty?(Brush)new SolidBrush(lower):new LinearGradientBrush(rect,upper,lower,90F)){
                e.Graphics.FillPath(fill,path);using(var pen=new Pen(accent.IsEmpty?Palette.Line:Palette.Blend(Palette.Line,accent,.19f)))e.Graphics.DrawPath(pen,path);
            }
        }
    }
    internal sealed class ActionButton : Button {
        bool hover,down,emphasized;
        public string Glyph{get;set;}
        public Color Accent{get;set;}
        public bool Emphasized{get{return emphasized;}set{if(emphasized==value)return;emphasized=value;Invalidate();}}
        float hoverAmount; readonly Stopwatch motion=new Stopwatch();float fromHover; readonly Timer animation=new Timer{Interval=16};
        public ActionButton(){animation.Tick+=(s,e)=>{float target=hover?1:0;float t=Math.Min(1,(float)motion.Elapsed.TotalMilliseconds/120f);hoverAmount=fromHover+(target-fromHover)*SwitchRow.Ease(t);Invalidate();if(t>=1)animation.Stop();};SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;}
        protected override void OnMouseEnter(EventArgs e){hover=true;fromHover=hoverAmount;motion.Restart();animation.Start();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){hover=false;down=false;fromHover=hoverAmount;motion.Restart();animation.Start();base.OnMouseLeave(e);}
        protected override void OnMouseDown(MouseEventArgs e){down=true;Invalidate();base.OnMouseDown(e);}
        protected override void OnMouseUp(MouseEventArgs e){down=false;Invalidate();base.OnMouseUp(e);}
        protected override void OnPaint(PaintEventArgs e){
            e.Graphics.Clear(Parent is ChampionPicker?Palette.Input:Parent==null?Palette.Card:Parent.BackColor);
            Color accent=Accent.IsEmpty?Palette.Green:Accent;
            Color baseColor=emphasized?Palette.Blend(Color.FromArgb(25,36,49),accent,.16f):Color.FromArgb(25,36,49);
            Color color=down?Palette.Blend(baseColor,accent,.22f):Palette.Blend(baseColor,Palette.Blend(baseColor,accent,.17f),hoverAmount);
            Color border=emphasized?Palette.Blend(Palette.Line,accent,.62f):Palette.Blend(Palette.Line,accent,hoverAmount*.35f);
            if(Focused&&ShowFocusCues)border=Palette.Gold;
            Palette.Rounded(e.Graphics,new Rectangle(0,0,Width-1,Height-1),9,color,border);
            Color fg=Enabled?ForeColor:Palette.Muted;
            if(!String.IsNullOrEmpty(Glyph)&&Width>32){
                int textWidth=TextRenderer.MeasureText(Text,Font).Width;
                int start=Math.Max(7,(Width-Math.Min(Width-14,textWidth+22))/2);
                UiGlyph.Draw(e.Graphics,Glyph,new Rectangle(start,(Height-15)/2,15,15),fg);
                TextRenderer.DrawText(e.Graphics,Text,Font,new Rectangle(start+21,0,Math.Max(1,Width-start-26),Height),fg,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
            }else TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,fg,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        }
        protected override void Dispose(bool disposing){if(disposing){animation.Stop();animation.Dispose();}base.Dispose(disposing);}
    }
    internal sealed class SwitchRow : Control {
        bool active;float progress,from;readonly Stopwatch clock=new Stopwatch();readonly Timer animation=new Timer{Interval=15};
        internal static float Ease(float t){t=Math.Max(0,Math.Min(1,t));return t*t*(3-2*t);}
        public bool Active {get{return active;}set{if(active==value)return;active=value;if(!IsHandleCreated||!Visible){progress=from=value?1f:0f;animation.Stop();clock.Reset();}else{from=progress;clock.Restart();animation.Start();}Invalidate();}}
        public string Subtitle {get;set;}
        public string Kind {get;set;}
        bool hover;
        readonly Font titleFont=new Font("Segoe UI",10F,FontStyle.Bold), detailFont=new Font("Segoe UI",9F);
        public SwitchRow(){animation.Tick+=(s,e)=>{float target=active?1:0;float t=Math.Min(1,(float)clock.Elapsed.TotalMilliseconds/145f);progress=from+(target-from)*Ease(t);Invalidate();if(t>=1){animation.Stop();clock.Stop();}};SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Selectable,true);TabStop=true;Cursor=Cursors.Hand;}
        protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnMouseClick(MouseEventArgs e){if(e.Button==MouseButtons.Left)Focus();base.OnMouseClick(e);}
        protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Space||e.KeyCode==Keys.Enter){OnClick(EventArgs.Empty);e.Handled=true;e.SuppressKeyPress=true;}base.OnKeyDown(e);}
        protected override void OnEnabledChanged(EventArgs e){Invalidate();base.OnEnabledChanged(e);}
        protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}
        protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
        protected override void OnPaint(PaintEventArgs e){
            e.Graphics.Clear(Palette.Card);
            if(Enabled&&(hover||progress>0)){
                Color tint=Palette.Blend(Palette.Card,Palette.Green,progress*.09f+(hover ? .05f : 0f));
                Palette.Rounded(e.Graphics,new Rectangle(1,1,Width-3,Height-3),8,tint,Color.Transparent);
            }
            if(Enabled&&progress>0)
                Palette.Rounded(e.Graphics,new Rectangle(1,Height/2-11,3,22),2,Color.FromArgb((int)(215*progress),Palette.Green),Color.Transparent);
            int right=Width-62;int top=Math.Max(1,(Height-39)/2);
            int iconY=Math.Max(1,(Height-30)/2);Color accent=Kind=="ban"?Palette.Rose:Kind=="lock"?Palette.Gold:Palette.Green;
            Palette.Rounded(e.Graphics,new Rectangle(7,iconY,30,30),8,Palette.Blend(Color.FromArgb(27,42,56),accent,Enabled?progress*.14f:0f),Color.Transparent);
            using(var pen=new Pen(Enabled?accent:Palette.Muted,1.5F)){
                int ix=22,iy=iconY+15;
                if(Kind=="accept"){e.Graphics.DrawEllipse(pen,ix-8,iy-8,16,16);e.Graphics.DrawLines(pen,new[]{new Point(ix-4,iy),new Point(ix-1,iy+4),new Point(ix+5,iy-4)});}
                else if(Kind=="pick"){e.Graphics.DrawEllipse(pen,ix-7,iy-7,14,14);e.Graphics.DrawLine(pen,ix-10,iy,ix+10,iy);e.Graphics.DrawLine(pen,ix,iy-10,ix,iy+10);}
                else if(Kind=="lock"){e.Graphics.DrawArc(pen,ix-5,iy-9,10,12,180,180);e.Graphics.DrawRectangle(pen,ix-7,iy-2,14,10);}
                else if(Kind=="privacy"){
                    e.Graphics.DrawArc(pen,ix-9,iy-8,18,16,205,130);e.Graphics.DrawArc(pen,ix-9,iy-8,18,16,25,130);
                    e.Graphics.DrawEllipse(pen,ix-3,iy-3,6,6);e.Graphics.DrawLine(pen,ix-9,iy+9,ix+9,iy-9);
                }
                else if(Kind=="startup"){e.Graphics.DrawArc(pen,ix-8,iy-8,16,16,-55,290);e.Graphics.DrawLine(pen,ix,iy-10,ix,iy-1);}
                else if(Kind=="tray"){e.Graphics.DrawRectangle(pen,ix-9,iy-7,18,14);e.Graphics.DrawLine(pen,ix,iy-4,ix,iy+3);e.Graphics.DrawLines(pen,new[]{new Point(ix-4,iy),new Point(ix,iy+4),new Point(ix+4,iy)});}
                else{e.Graphics.DrawEllipse(pen,ix-8,iy-8,16,16);e.Graphics.DrawLine(pen,ix-6,iy+6,ix+6,iy-6);}
            }
            var main=new Rectangle(43,top,Math.Max(1,right-43),21);var sub=new Rectangle(43,top+21,Math.Max(1,right-43),17);
            TextRenderer.DrawText(e.Graphics,Text,titleFont,main,Enabled?Palette.Text:Palette.Muted,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(e.Graphics,Subtitle??"",detailFont,sub,Palette.Muted,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
            int x=Width-58,y=(Height-26)/2;float amount=Enabled?progress:0;Color track=Palette.Blend(Color.FromArgb(42,54,70),Color.FromArgb(27,152,122),amount);
            Palette.Rounded(e.Graphics,new Rectangle(x,y,49,26),13,track,Focused&&ShowFocusCues?Palette.Gold:Color.FromArgb(58,75,91));
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;using(var b=new SolidBrush(Palette.Blend(Color.FromArgb(148,158,176),Color.FromArgb(228,255,246),amount)))e.Graphics.FillEllipse(b,x+4+23f*amount,y+4,18,18);
        }
        protected override void Dispose(bool disposing){if(disposing){animation.Stop();animation.Dispose();titleFont.Dispose();detailFont.Dispose();}base.Dispose(disposing);}
    }
    // Fixed, single-surface warning: no nested table layouts can clip the title or icon.
    internal sealed class StartupWarningCard : Panel {
        internal const string MessageKey="This project is not endorsed by Riot Games. Using it may result in account penalties, including a ban. Use at your own risk.";
        readonly Font headingFont=new Font("Segoe UI",17F,FontStyle.Bold);
        readonly Font bodyFont=new Font("Segoe UI",11F);
        readonly Font errorFont=new Font("Segoe UI",9F);
        readonly ActionButton understand,exit;
        string error="";
        internal event EventHandler Acknowledged,ExitRequested;
        internal StartupWarningCard(){
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            Size=new Size(544,238);BackColor=Palette.Card;
            understand=new ActionButton{Text=L.T("I understand"),Font=bodyFont,ForeColor=Palette.Gold,Accent=Palette.Gold,Emphasized=true,TabStop=true};
            exit=new ActionButton{Text=L.T("Exit application"),Font=bodyFont,ForeColor=Palette.Text,TabStop=true};
            understand.Click+=(s,e)=>{var a=Acknowledged;if(a!=null)a(this,EventArgs.Empty);};
            exit.Click+=(s,e)=>{var a=ExitRequested;if(a!=null)a(this,EventArgs.Empty);};
            Controls.Add(understand);Controls.Add(exit);PlaceButtons();
        }
        internal static Rectangle IconBounds(Size size){return new Rectangle(24,20,40,40);}
        internal static Rectangle TitleBounds(Size size){return new Rectangle(78,20,Math.Max(1,size.Width-102),40);}
        internal static Rectangle MessageBounds(Size size){return new Rectangle(26,86,Math.Max(1,size.Width-52),Math.Max(1,size.Height-166));}
        internal static Rectangle ErrorBounds(Size size){return new Rectangle(26,Math.Max(0,size.Height-78),Math.Max(1,size.Width-52),20);}
        internal static Rectangle ConfirmBounds(Size size){return new Rectangle(Math.Max(1,size.Width-188),Math.Max(1,size.Height-54),164,36);}
        internal static Rectangle ExitBounds(Size size){return new Rectangle(Math.Max(1,size.Width-360),Math.Max(1,size.Height-54),164,36);}
        void PlaceButtons(){if(understand==null||exit==null)return;understand.Bounds=ConfirmBounds(ClientSize);exit.Bounds=ExitBounds(ClientSize);}
        protected override void OnResize(EventArgs e){base.OnResize(e);PlaceButtons();}
        internal void FocusExit(){exit.Focus();}
        internal void ShowSaveError(){error=L.T("Could not save preferences.");Invalidate();}
        protected override void OnPaint(PaintEventArgs e){
            e.Graphics.Clear(Parent==null?Palette.Bg:Parent.BackColor);
            Palette.Rounded(e.Graphics,new Rectangle(0,0,Math.Max(1,Width-1),Math.Max(1,Height-1)),13,Palette.Card,Palette.Blend(Palette.Line,Palette.Gold,.32f));
            var icon=IconBounds(ClientSize);
            Palette.Rounded(e.Graphics,icon,9,Palette.Blend(Palette.Card,Palette.Gold,.10f),Color.Transparent);
            UiGlyph.Draw(e.Graphics,"warn",new Rectangle(icon.X+9,icon.Y+9,22,22),Palette.Gold);
            TextRenderer.DrawText(e.Graphics,L.T("Warning"),headingFont,TitleBounds(ClientSize),Palette.Gold,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
            using(var pen=new Pen(Palette.Line))e.Graphics.DrawLine(pen,24,74,Math.Max(24,Width-24),74);
            TextRenderer.DrawText(e.Graphics,L.T(MessageKey),bodyFont,MessageBounds(ClientSize),Palette.Text,TextFormatFlags.Left|TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.TextBoxControl);
            if(error.Length>0)TextRenderer.DrawText(e.Graphics,error,errorFont,ErrorBounds(ClientSize),Palette.Rose,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
        }
        protected override void Dispose(bool disposing){if(disposing){headingFont.Dispose();bodyFont.Dispose();errorFont.Dispose();}base.Dispose(disposing);}
    }
    internal static class SilentDialog {
        // Owner remains enabled so clicking outside a prompt does not cause the Windows modal beep.
        public static Form Open(Form owner,string title,string message,Action confirmed){
            var form=new Form{Text=title,ClientSize=new Size(510,226),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.None,ShowInTaskbar=false,BackColor=Palette.Bg,ForeColor=Palette.Text,Font=new Font("Segoe UI",10F)};
            var card=new RoundedCard{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(22,16,22,16)};
            card.RowStyles.Add(new RowStyle(SizeType.Absolute,40));card.RowStyles.Add(new RowStyle(SizeType.Percent,100));card.RowStyles.Add(new RowStyle(SizeType.Absolute,42));
            card.Controls.Add(new Label{Text=title,Font=new Font("Segoe UI",15F,FontStyle.Bold),ForeColor=Palette.Text,Dock=DockStyle.Fill},0,0);
            card.Controls.Add(new Label{Text=message,ForeColor=Palette.Muted,Dock=DockStyle.Fill},0,1);
            var row=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false};
            var ok=new ActionButton{Text=L.T("Install now"),ForeColor=Palette.Green,Size=new Size(125,34)};
            var cancel=new ActionButton{Text=L.T("Cancel"),ForeColor=Palette.Text,Size=new Size(125,34)};
            ok.Click+=(s,e)=>{form.Close();confirmed();};cancel.Click+=(s,e)=>form.Close();
            row.Controls.Add(ok);row.Controls.Add(cancel);card.Controls.Add(row,0,2);form.Controls.Add(card);form.CancelButton=cancel;form.Show(owner);return form;
        }
        public static bool Show(IWin32Window owner,string title,string message,bool confirm=false){
            using(var form=new Form{Text=title,ClientSize=new Size(510,226),StartPosition=owner==null?FormStartPosition.CenterScreen:FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.None,ShowInTaskbar=owner==null,BackColor=Palette.Bg,ForeColor=Palette.Text,Font=new Font("Segoe UI",10F)}){
                var card=new RoundedCard{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(22,16,22,16)};
                card.RowStyles.Add(new RowStyle(SizeType.Absolute,40));card.RowStyles.Add(new RowStyle(SizeType.Percent,100));card.RowStyles.Add(new RowStyle(SizeType.Absolute,42));
                card.Controls.Add(new Label{Text=title,Font=new Font("Segoe UI",15F,FontStyle.Bold),ForeColor=Palette.Text,Dock=DockStyle.Fill},0,0);
                card.Controls.Add(new Label{Text=message,ForeColor=Palette.Muted,Dock=DockStyle.Fill},0,1);
                var row=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false};
                var ok=new ActionButton{Text=L.T(confirm?"Install now":"OK"),ForeColor=Palette.Green,Size=new Size(125,34),DialogResult=DialogResult.OK};
                row.Controls.Add(ok);if(confirm){var cancel=new ActionButton{Text=L.T("Cancel"),ForeColor=Palette.Text,Size=new Size(125,34),DialogResult=DialogResult.Cancel};row.Controls.Add(cancel);form.CancelButton=cancel;form.ActiveControl=cancel;}else form.CancelButton=ok;
                card.Controls.Add(row,0,2);form.Controls.Add(card);
                return (owner==null?form.ShowDialog():form.ShowDialog(owner))==DialogResult.OK;
            }
        }
    }
    internal sealed class BrandMark : Control {
        readonly Icon mark;
        public BrandMark(){SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);try{mark=DesktopIntegration.LoadBrandIcon(32);}catch{}}
        protected override void OnPaint(PaintEventArgs e){
            e.Graphics.Clear(Palette.Bg);if(mark!=null)e.Graphics.DrawIcon(mark,new Rectangle(12,Math.Max(1,(Height-32)/2),32,32));
        }
        protected override void Dispose(bool disposing){if(disposing&&mark!=null)mark.Dispose();base.Dispose(disposing);}
    }
    internal sealed class ChromeButton : Control {
        public string Glyph {get;set;}
        public bool IsClose {get;set;}
        public bool HasUpdate {get;set;}
        bool selected;public bool Selected{get{return selected;}set{if(selected==value)return;selected=value;Invalidate();}}
        bool hover;
        public ChromeButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.Selectable,true);Cursor=Cursors.Hand;TabStop=true;}
        protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Enter||e.KeyCode==Keys.Space){OnClick(EventArgs.Empty);e.Handled=true;e.SuppressKeyPress=true;}base.OnKeyDown(e);}
        protected override void OnPaint(PaintEventArgs e){
            e.Graphics.Clear(hover?(IsClose?Color.FromArgb(170,52,61):Color.FromArgb(37,44,55)):selected?Color.FromArgb(26,46,53):Palette.Bg);
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            int x=Width/2,y=Height/2;
            using(var pen=new Pen(selected?Palette.Green:Palette.Text,1.4F)){
                if(Glyph=="close"){e.Graphics.DrawLine(pen,x-5,y-5,x+5,y+5);e.Graphics.DrawLine(pen,x+5,y-5,x-5,y+5);}
                else if(Glyph=="refresh"){
                    pen.Width=1.7f;pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
                    e.Graphics.DrawArc(pen,x-8,y-8,16,16,35,295);
                    e.Graphics.DrawLines(pen,new[]{new PointF(x+7.5f,y-9),new PointF(x+7.5f,y-3.5f),new PointF(x+2,y-3.5f)});
                    if(HasUpdate)using(var b=new SolidBrush(Palette.Green))e.Graphics.FillEllipse(b,x+8,y-10,6,6);
                }
                else if(Glyph=="min")e.Graphics.DrawLine(pen,x-6,y+3,x+6,y+3);
                else if(Glyph=="restore"){e.Graphics.DrawRectangle(pen,x-3,y-6,9,9);using(var b=new SolidBrush(hover?Color.FromArgb(37,44,55):Palette.Bg))e.Graphics.FillRectangle(b,x-6,y-3,10,10);e.Graphics.DrawRectangle(pen,x-6,y-3,9,9);}
                else e.Graphics.DrawRectangle(pen,x-5,y-5,10,10);
            }
        }
    }
    internal static class ChampionSearch {
        public static string Canonical(string[] choices,string value){return choices.FirstOrDefault(c=>String.Equals(c,value,StringComparison.OrdinalIgnoreCase));}
        public static string[] Find(string[] choices,string query,bool all){return Find(choices,query,all,x=>x,x=>x,x=>x);}
        public static string[] Find(string[] choices,string query,bool all,Func<string,string> display,Func<string,string> english,Func<string,string> local){
            query=(query??"").Trim();
            return choices.Where(x=>all||new[]{display(x),english(x),local(x)}.Any(n=>n.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0))
                .OrderBy(x=>!new[]{display(x),english(x),local(x)}.Any(n=>n.StartsWith(query,StringComparison.OrdinalIgnoreCase))).ThenBy(display,StringComparer.CurrentCultureIgnoreCase).ToArray();
        }
    }
    // Compact, font-independent actions integrated into a champion preference field.
    internal sealed class PickerIconButton : Button {
        readonly bool clear;
        readonly Timer animation=new Timer{Interval=15};
        readonly Stopwatch clock=new Stopwatch();
        bool hover,down,expanded;
        float hoverAmount,openAmount,fromHover,fromOpen;
        public Color Accent=Palette.Gold;
        internal bool IsClear{get{return clear;}}
        internal bool Expanded{get{return expanded;}set{if(expanded==value)return;expanded=value;Animate();}}
        public PickerIconButton(bool isClear){
            clear=isClear;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;BackColor=Palette.Input;Cursor=Cursors.Hand;TabStop=true;
            animation.Tick+=(s,e)=>{
                float t=Math.Min(1,(float)clock.Elapsed.TotalMilliseconds/115f),ease=SwitchRow.Ease(t);
                hoverAmount=fromHover+((hover?1f:0f)-fromHover)*ease;
                openAmount=fromOpen+((expanded?1f:0f)-fromOpen)*ease;
                Invalidate();if(t>=1)animation.Stop();
            };
        }
        void Animate(){
            if(!IsHandleCreated||!Visible){hoverAmount=hover?1:0;openAmount=expanded?1:0;animation.Stop();Invalidate();return;}
            fromHover=hoverAmount;fromOpen=openAmount;clock.Restart();animation.Start();Invalidate();
        }
        protected override void OnMouseEnter(EventArgs e){hover=true;Animate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){hover=false;down=false;Animate();base.OnMouseLeave(e);}
        protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left){down=true;Invalidate();}base.OnMouseDown(e);}
        protected override void OnMouseUp(MouseEventArgs e){down=false;Invalidate();base.OnMouseUp(e);}
        protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}
        protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
        protected override void OnVisibleChanged(EventArgs e){if(!Visible){hover=down=false;hoverAmount=0;openAmount=expanded?1:0;animation.Stop();}base.OnVisibleChanged(e);}
        protected override void OnPaint(PaintEventArgs e){
            e.Graphics.Clear(Palette.Input);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            Color accent=clear?Palette.Rose:Accent;
            float emphasis=Math.Max(hoverAmount,clear?0:openAmount*.65f);
            if(down)emphasis=1;
            var surface=new Rectangle(2,2,Math.Max(1,Width-4),Math.Max(1,Height-4));
            bool focus=Focused&&ShowFocusCues;
            if(emphasis>.01f||focus)Palette.Rounded(e.Graphics,surface,7,Palette.Blend(Palette.Input,accent,.11f*emphasis),focus?Palette.Blend(Palette.Line,accent,.75f):Color.Transparent);
            Color glyph=Enabled?Palette.Blend(Palette.Muted,accent,Math.Max(down?1:0,Math.Max(hoverAmount,clear?0:openAmount))):Palette.Line;
            var state=e.Graphics.Save();e.Graphics.TranslateTransform(Width/2f,Height/2f);
            using(var pen=new Pen(glyph,1.8f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
                if(clear){e.Graphics.DrawLine(pen,-4.5f,-4.5f,4.5f,4.5f);e.Graphics.DrawLine(pen,4.5f,-4.5f,-4.5f,4.5f);}
                else{
                    e.Graphics.RotateTransform(180f*openAmount);
                    e.Graphics.DrawLines(pen,new[]{new PointF(-5,-2.5f),new PointF(0,2.5f),new PointF(5,-2.5f)});
                }
            }
            e.Graphics.Restore(state);
        }
        protected override void Dispose(bool disposing){if(disposing){animation.Stop();animation.Dispose();}base.Dispose(disposing);}
    }
    // Only explicit list choices (or the dedicated clear button) modify the stored token.
    // Search text exists only while the picker is open.
    internal sealed class ChampionPicker : UserControl, IMessageFilter {
        readonly TextBox input;
        readonly Label summary;
        readonly PickerIconButton arrow,clear;
        readonly ToolTip tip=new ToolTip();
        [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wParam,string lParam);
        void UpdateSearchHint(){if(input.IsHandleCreated)SendMessage(input.Handle,0x1501,new IntPtr(1),L.T("Search champion…"));}
        string[] choices=new string[0], matches=new string[0];
        string committed="";
        bool editing, internalChange, filtering, disposed, selectionQueued;
        int editGeneration;
        ChampionList list;
        Form owner;
        public event EventHandler InvalidChoice;
        public Func<string,Image> PortraitProvider {get;set;}
        public Func<string,string> DisplayName {get;set;}
        public Func<string,string> EnglishName {get;set;}
        public Func<string,string> LocalName {get;set;}
        string Display(string value){return DisplayName==null?value:DisplayName(value);}
        string English(string value){return EnglishName==null?value:EnglishName(value);}
        string Local(string value){return LocalName==null?value:LocalName(value);}
        public void RefreshNames(){RefreshSummary();if(editing&&list!=null)ShowMatches();Invalidate();}
        Color accent=Palette.Gold;
        public Color Accent {get{return accent;}set{accent=value;if(arrow!=null){arrow.Accent=value;arrow.Invalidate();}Invalidate();}}
        public void RefreshLanguage(){
            RefreshSummary();input.AccessibleName=L.T("Search champion…");UpdateSearchHint();
            arrow.AccessibleName=L.T("Search champion…");clear.AccessibleName=L.T("Clear");
            tip.SetToolTip(arrow,arrow.AccessibleName);tip.SetToolTip(clear,clear.AccessibleName);
            if(editing&&list!=null)ShowMatches();Invalidate();
        }
        public void RefreshPortrait(){Invalidate();if(list!=null&&!list.IsDisposed)list.Invalidate();}
        internal bool IsSearching{get{return editing;}}
        public ChampionPicker(){
            SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.ResizeRedraw,true);
            BackColor=Palette.Card;Height=48;MinimumSize=new Size(100,42);Accent=Palette.Gold;TabStop=false;Cursor=Cursors.Hand;
            input=new TextBox{BorderStyle=BorderStyle.None,BackColor=Palette.Input,ForeColor=Palette.Text,Font=new Font("Segoe UI",10.5F),Visible=false,TabStop=false};
            arrow=new PickerIconButton(false){Accent=Accent};
            clear=new PickerIconButton(true){Visible=false};
            summary=new Label{BackColor=Palette.Input,ForeColor=Palette.Text,Font=input.Font,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,UseMnemonic=false,Cursor=Cursors.Hand};
            Controls.Add(input);Controls.Add(arrow);Controls.Add(clear);Controls.Add(summary);
            summary.Click+=(s,e)=>BeginSearch();
            input.HandleCreated+=(s,e)=>UpdateSearchHint();
            input.TextChanged+=(s,e)=>{if(!internalChange&&editing)ShowMatches();};
            input.LostFocus+=(s,e)=>LaterValidate();
            arrow.Click+=(s,e)=>{if(editing)EndEdit(true);else BeginSearch();};
            clear.Click+=(s,e)=>ClearChoice();
            input.KeyDown+=(s,e)=>{
                if(e.KeyCode==Keys.Down||e.KeyCode==Keys.Up){
                    if(list==null)ShowMatches();
                    else if(matches.Length>0){int index=Math.Max(0,list.SelectedIndex);list.SelectedIndex=Math.Max(0,Math.Min(matches.Length-1,index+(e.KeyCode==Keys.Down?1:-1)));}
                    e.Handled=true;e.SuppressKeyPress=true;
                }else if(e.KeyCode==Keys.Enter){
                    if(list!=null&&list.SelectedIndex>=0)ChooseSelected();else EndEdit(true);
                    e.Handled=true;e.SuppressKeyPress=true;
                }else if(e.KeyCode==Keys.Escape){EndEdit(false);e.Handled=true;e.SuppressKeyPress=true;}
            };
            Resize+=(s,e)=>Place();RefreshLanguage();Place();
        }
        public override string Text {get{return input==null?base.Text:committed;}set{
            if(input==null)base.Text=value;
            else if(committed!=(value??"")){committed=value??"";RefreshSummary();Invalidate();}
        }}
        void RefreshSummary(){
            if(summary==null)return;
            summary.Text=committed.Length==0?L.T("Search champion…"):Display(committed);
            summary.ForeColor=committed.Length==0?Palette.Muted:Palette.Text;
            summary.Visible=!editing;clear.Visible=!editing&&committed.Length>0;Place();
        }
        void SetQuery(string value){internalChange=true;try{input.Text=value;}finally{internalChange=false;}}
        internal void BeginSearch(){
            if(disposed||editing)return;
            editing=true;editGeneration++;SetQuery("");summary.Visible=false;clear.Visible=false;
            input.Visible=true;input.TabStop=true;arrow.Expanded=true;Place();
            input.Focus();ShowMatches();Invalidate();
        }
        void FinishSearch(){
            editing=false;editGeneration++;CloseList();
            if(input.Focused&&arrow.CanFocus)arrow.Focus();
            input.TabStop=false;input.Visible=false;SetQuery("");
            arrow.Expanded=false;RefreshSummary();Invalidate();
        }
        internal bool Choose(string value){
            string actual=ChampionSearch.Canonical(choices,value);
            if(!editing||actual==null)return false;
            committed=actual;FinishSearch();OnTextChanged(EventArgs.Empty);return true;
        }
        internal void ClearChoice(){
            if(editing||committed.Length==0)return;
            committed="";if(clear.Focused&&arrow.CanFocus)arrow.Focus();
            RefreshSummary();Invalidate();OnTextChanged(EventArgs.Empty);
        }
        public void SetChoices(string[] values){
            choices=(values??new string[0]).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if(committed.Length>0&&choices.Length>0){
                string actual=ChampionSearch.Canonical(choices,committed);
                // Retain unresolved legacy preferences until roster/name-cache migration.
                if(actual!=null&&actual!=committed){committed=actual;RefreshSummary();OnTextChanged(EventArgs.Empty);}
            }
            if(editing)ShowMatches();
        }
        void OnInvalid(){var handler=InvalidChoice;if(handler!=null)handler(this,EventArgs.Empty);}
        int PortraitSize { get { return Math.Max(24,Math.Min(Width<275?38:50,Height-12)); } }
        void Place(){
            if(input==null||arrow==null||summary==null||clear==null)return;
            int actionSize=Math.Min(32,Math.Max(26,Height-12)),top=(Height-actionSize)/2;
            int arrowX=Math.Max(1,Width-actionSize-7),clearX=Math.Max(1,arrowX-actionSize-4);
            bool hasClear=!editing&&committed.Length>0;
            int right=hasClear?clearX:arrowX,left=PortraitSize+15;
            input.SetBounds(left,Math.Max(5,(Height-input.PreferredHeight)/2),Math.Max(1,arrowX-left-7),input.PreferredHeight);
            summary.SetBounds(left,3,Math.Max(1,right-left-5),Math.Max(1,Height-6));
            arrow.SetBounds(arrowX,top,actionSize,actionSize);
            clear.SetBounds(clearX,top,actionSize,actionSize);
            if(list!=null)PositionList();
        }
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button==MouseButtons.Left&&!editing)BeginSearch();}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            g.Clear(Palette.Card);
            if(Width<3||Height<3)return;
            var bounds=new Rectangle(1,1,Width-2,Height-2);
            bool chosen=committed.Length>0;
            Color border=editing?Accent:Palette.Blend(Palette.Line,Accent,chosen ? .21f:0f);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var path=Palette.Round(bounds,11))
            using(var wash=new LinearGradientBrush(new Rectangle(0,0,PortraitSize+14,Height),
                Palette.Blend(Palette.Input,Accent,chosen ? .19f:.06f),Palette.Input,0f))
            using(var pen=new Pen(border,editing?1.8f:1f)){
                using(var fill=new SolidBrush(Palette.Input))g.FillPath(fill,path);
                var state=g.Save();
                g.SetClip(path,CombineMode.Intersect);
                g.FillRectangle(wash,0,0,PortraitSize+14,Height);
                g.Restore(state);
                g.DrawPath(pen,path);
            }
            int size=PortraitSize;
            Image image=chosen&&PortraitProvider!=null?PortraitProvider(committed):null;
            Palette.Portrait(g,new Rectangle(7,(Height-size)/2,size,size),image,Accent);
            if(!editing&&committed.Length>0&&clear!=null&&arrow!=null&&arrow.Left>clear.Right){
                int x=(clear.Right+arrow.Left)/2,y=Height/2;
                using(var line=new Pen(Palette.Blend(Palette.Input,Palette.Line,.8f)))e.Graphics.DrawLine(line,x,y-9,x,y+9);
            }
        }
        void ShowMatches(){
            if(disposed||!editing||!IsHandleCreated)return;
            string query=input.Text.Trim();matches=ChampionSearch.Find(choices,query,false,Display,English,Local);
            // Keep the current preference at the top when opening an unfiltered list.
            if(query.Length==0&&matches.Contains(committed))matches=new[]{committed}.Concat(matches.Where(x=>x!=committed)).ToArray();
            owner=FindForm();if(owner==null||owner.IsDisposed)return;
            if(list==null){
                list=new ChampionList{PortraitProvider=PortraitProvider,DisplayName=Display,Accent=Accent};
                list.Chosen+=i=>{if(i>=0&&i<matches.Length)QueueChoice(matches[i]);};
                owner.Controls.Add(list);owner.Deactivate+=OwnerDeactivated;owner.Resize+=OwnerResized;
                if(!filtering){Application.AddMessageFilter(this);filtering=true;}
            }
            list.SetItems(matches,choices.Length==0?L.T("Waiting for champion list…"):L.T("No matching champions"));PositionList();list.BringToFront();
        }
        void PositionList(){
            if(owner==null||list==null)return;
            Point p=owner.PointToClient(PointToScreen(new Point(0,Height+3)));
            int height=Math.Min(338,Math.Max(44,Math.Max(1,list.Count)*ChampionList.RowHeight+2));
            if(p.Y+height>owner.ClientSize.Height)p.Y=owner.PointToClient(PointToScreen(new Point(0,0))).Y-height-3;
            p.Y=Math.Max(0,p.Y);p.X=Math.Max(0,Math.Min(p.X,owner.ClientSize.Width-Math.Max(Width,150)));
            list.SetBounds(p.X,p.Y,Math.Min(Math.Max(Width,150),Math.Max(1,owner.ClientSize.Width-p.X)),height);
        }
        void QueueChoice(string value){
            if(selectionQueued)return;
            int generation=editGeneration;selectionQueued=true;
            BeginInvoke((MethodInvoker)(()=>{try{if(!disposed&&editing&&generation==editGeneration)Choose(value);}finally{selectionQueued=false;}}));
        }
        void ChooseSelected(){if(list!=null&&list.SelectedIndex>=0&&list.SelectedIndex<matches.Length)QueueChoice(matches[list.SelectedIndex]);}
        void LaterValidate(){
            if(disposed||!editing||!IsHandleCreated)return;
            int generation=editGeneration;
            try{BeginInvoke((MethodInvoker)(()=>{if(!disposed&&editing&&generation==editGeneration&&!selectionQueued&&!input.Focused&&(list==null||!list.ContainsFocus))EndEdit(true);}));}catch(InvalidOperationException){}
        }
        void OwnerDeactivated(object s,EventArgs e){EndEdit(true);}
        void OwnerResized(object s,EventArgs e){EndEdit(false);}
        internal void EndEdit(bool warn){
            if(!editing){CloseList();return;}
            bool invalid=warn&&!String.IsNullOrWhiteSpace(input.Text);
            FinishSearch();if(invalid)OnInvalid();
        }
        void CloseList(){
            if(filtering){Application.RemoveMessageFilter(this);filtering=false;}
            if(owner!=null){owner.Deactivate-=OwnerDeactivated;owner.Resize-=OwnerResized;}
            if(list!=null){var old=list;list=null;if(owner!=null&&!owner.IsDisposed)owner.Controls.Remove(old);old.Dispose();}
            owner=null;matches=new string[0];
        }
        public bool PreFilterMessage(ref Message m){
            if(list!=null&&m.Msg==0x20A&&(list.RectangleToScreen(list.ClientRectangle).Contains(Cursor.Position)||RectangleToScreen(ClientRectangle).Contains(Cursor.Position))){list.Wheel(unchecked((short)((m.WParam.ToInt64()>>16)&0xffff)));return true;}
            if(list!=null&&(m.Msg==0x201||m.Msg==0x204||m.Msg==0x207||m.Msg==0xA1)){
                Point p=Cursor.Position;
                if(!RectangleToScreen(ClientRectangle).Contains(p)&&!list.RectangleToScreen(list.ClientRectangle).Contains(p))EndEdit(true);
            }
            return false;
        }
        protected override void Dispose(bool disposing){if(disposing){disposed=true;CloseList();tip.Dispose();}base.Dispose(disposing);}
    }
}
