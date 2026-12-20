using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LoLReady {
    // A silent, non-activating notification with a real rounded window and a short eased transition.
    internal sealed class TrayToast : Form {
        readonly Timer animation=new Timer{Interval=15};
        readonly Stopwatch clock=new Stopwatch();
        readonly string title,message;
        readonly Action open;
        readonly Icon brand;
        readonly Font brandFont=new Font("Segoe UI",8.5F,FontStyle.Regular);
        readonly Font titleFont=new Font("Segoe UI",11.5F,FontStyle.Bold);
        readonly Font bodyFont=new Font("Segoe UI",9F);
        readonly Font actionFont=new Font("Segoe UI",9F,FontStyle.Bold);
        readonly Point target;
        readonly Color accent;
        const int Duration=4600;
        bool closeHover,cardHover;
        Rectangle CloseArea{get{return new Rectangle(Width-36,9,26,26);}}
        Rectangle ActionArea{get{return new Rectangle(66,92,Math.Max(1,Width-86),23);}}
        protected override bool ShowWithoutActivation{get{return true;}}
        protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x08000000|0x80;return cp;}}
        public TrayToast(string title,string message,Rectangle work,Action open=null){
            this.title=title;this.message=message;this.open=open;accent=open==null?Palette.Gold:Palette.Green;
            try{brand=DesktopIntegration.LoadBrandIcon(32);}catch{}
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
            AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;
            BackColor=Palette.Card;ClientSize=new Size(Math.Max(280,Math.Min(390,work.Width-32)),open==null?102:130);
            using(var shape=Palette.Round(new Rectangle(0,0,Width,Height),15))Region=new Region(shape);
            target=new Point(work.Right-Width-18,work.Bottom-Height-18);Location=new Point(target.X,target.Y+12);Opacity=.08;
            animation.Tick+=(s,e)=>Tick();Shown+=(s,e)=>{clock.Restart();animation.Start();};
        }
        void Tick(){
            double elapsed=clock.Elapsed.TotalMilliseconds;
            if(elapsed>=Duration){Close();return;}
            float enter=SwitchRow.Ease(Math.Min(1,(float)elapsed/190f)),exit=SwitchRow.Ease(Math.Max(0,(float)(elapsed-Duration+240)/240f));
            Opacity=Math.Max(.02,Math.Min(1,enter*(1-exit)));Location=new Point(target.X,target.Y+(int)(12*(1-enter)+8*exit));Invalidate();
        }
        protected override void OnMouseMove(MouseEventArgs e){
            bool hot=CloseArea.Contains(e.Location);if(closeHover!=hot||!cardHover){closeHover=hot;cardHover=true;Invalidate();}
            Cursor=hot||open!=null?Cursors.Hand:Cursors.Default;base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e){closeHover=cardHover=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnMouseUp(MouseEventArgs e){
            if(e.Button==MouseButtons.Left){if(CloseArea.Contains(e.Location)){Close();return;}if(open!=null){Close();open();return;}}
            base.OnMouseUp(e);
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            var rect=new Rectangle(0,0,Width-1,Height-1);
            using(var shape=Palette.Round(rect,15))
            using(var fill=new LinearGradientBrush(rect,Color.FromArgb(28,40,54),Color.FromArgb(15,23,35),90f))
            using(var edge=new Pen(Color.FromArgb(61,78,96))){
                g.FillPath(fill,shape);g.DrawPath(edge,shape);
            }
            Palette.Rounded(g,new Rectangle(14,18,40,40),10,Color.FromArgb(14,23,35),Color.FromArgb(47,67,84));
            if(brand!=null)g.DrawIcon(brand,new Rectangle(18,22,32,32));
            using(var dot=new SolidBrush(accent))g.FillEllipse(dot,46,49,9,9);
            TextRenderer.DrawText(g,"LoL Ready",brandFont,new Rectangle(66,10,Width-110,18),Palette.Muted,TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g,title,titleFont,new Rectangle(66,29,Width-106,24),Palette.Text,TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g,message,bodyFont,new Rectangle(66,55,Width-83,open==null?37:34),Palette.Muted,TextFormatFlags.WordBreak|TextFormatFlags.NoPadding);
            if(open!=null){
                var action=ActionArea;TextRenderer.DrawText(g,L.T("Open dashboard")+"  ›",actionFont,action,cardHover&&!closeHover?Color.White:accent,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis);
            }
            if(closeHover)Palette.Rounded(g,CloseArea,7,Color.FromArgb(57,68,83),Color.Transparent);
            using(var pen=new Pen(Palette.Muted,1.5f)){pen.StartCap=pen.EndCap=LineCap.Round;int x=CloseArea.X+13,y=CloseArea.Y+13;g.DrawLine(pen,x-4,y-4,x+4,y+4);g.DrawLine(pen,x+4,y-4,x-4,y+4);}
            float remaining=Math.Max(0,1-(float)clock.Elapsed.TotalMilliseconds/Duration);
            var track=new Rectangle(14,Height-7,Width-28,2);using(var brush=new SolidBrush(Color.FromArgb(47,61,75)))g.FillRectangle(brush,track);
            using(var brush=new SolidBrush(accent))g.FillRectangle(brush,track.X,track.Y,track.Width*remaining,track.Height);
        }
        protected override void Dispose(bool disposing){
            if(disposing){animation.Stop();animation.Dispose();if(brand!=null)brand.Dispose();brandFont.Dispose();titleFont.Dispose();bodyFont.Dispose();actionFont.Dispose();}
            base.Dispose(disposing);
        }
    }
}
