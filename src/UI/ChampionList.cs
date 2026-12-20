using System;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;

namespace LoLReady {
    // Independent scroll model: selection never changes on scrollbar interaction.
    internal sealed class ChampionList : Control {
        internal const int RowHeight=42;
        const int BarWidth=18;
        string[] items=new string[0];string empty="";
        int selected=-1,hover=-1,dragOffset,pressed=-1;
        bool dragging;
        float scroll,target,origin;
        readonly Timer timer=new Timer{Interval=15};
        readonly Stopwatch clock=new Stopwatch();
        public Func<string,Image> PortraitProvider;
        public Func<string,string> DisplayName;
        public Color Accent=Palette.Gold;
        public event Action<int> Chosen;
        public int Count{get{return items.Length;}}
        internal static int MaxScroll(int count,int height){return Math.Max(0,count*RowHeight-Math.Max(1,height-2));}
        internal static float ClampScroll(float value,int count,int height){return Math.Max(0,Math.Min(MaxScroll(count,height),value));}
        int Limit{get{return MaxScroll(items.Length,Height);}}
        int ContentWidth{get{return Math.Max(1,Width-(Limit>0?BarWidth:0)-1);}}
        Rectangle Track{get{return new Rectangle(Width-BarWidth+3,5,BarWidth-7,Math.Max(1,Height-10));}}
        Rectangle Thumb{
            get{var track=Track;int h=Math.Min(track.Height,Math.Max(30,(int)(track.Height*(Height-2f)/Math.Max(1,items.Length*RowHeight))));
                return new Rectangle(track.X,track.Y+(Limit==0?0:(int)((track.Height-h)*scroll/Limit)),track.Width,h);}
        }
        public int SelectedIndex{get{return selected;}set{selected=items.Length==0?-1:Math.Max(0,Math.Min(items.Length-1,value));if(selected>=0){float y=selected*RowHeight;if(y<target)ScrollTo(y);else if(y+RowHeight>target+Height-2)ScrollTo(y+RowHeight-Height+2);}Invalidate();}}
        public ChampionList(){
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            SetStyle(ControlStyles.Selectable,false);TabStop=false;Font=new Font("Segoe UI",10F);BackColor=Palette.Input;
            timer.Tick+=(s,e)=>{float t=Math.Min(1,(float)clock.Elapsed.TotalMilliseconds/145f);scroll=origin+(target-origin)*(1-(1-t)*(1-t)*(1-t));Invalidate();if(t>=1)timer.Stop();};
        }
        public void SetItems(string[] values,string noResults){
            items=values??new string[0];empty=noResults;selected=items.Length>0?0:-1;hover=pressed=-1;scroll=target=0;timer.Stop();Invalidate();
        }
        void ScrollTo(float value){float next=ClampScroll(value,items.Length,Height);if(next==target)return;origin=scroll;target=next;clock.Restart();timer.Start();}
        public void Wheel(int delta){if(delta!=0)ScrollTo(target-delta/120f*RowHeight*2.5f);}
        protected override void OnMouseWheel(MouseEventArgs e){Wheel(e.Delta);}
        protected override void OnResize(EventArgs e){scroll=ClampScroll(scroll,items.Length,Height);target=ClampScroll(target,items.Length,Height);base.OnResize(e);}
        int Hit(Point p){if(p.X<1||p.X>=ContentWidth||p.Y<1||p.Y>=Height-1)return -1;int i=(int)((p.Y-1+scroll)/RowHeight);return i>=0&&i<items.Length?i:-1;}
        void DragTo(int y){var track=Track;int range=track.Height-Thumb.Height;if(range<=0)return;scroll=target=ClampScroll((y-track.Y-dragOffset)*(float)Limit/range,items.Length,Height);timer.Stop();Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e){
            if(e.Button!=MouseButtons.Left)return;
            if(Limit>0&&e.X>=ContentWidth){dragging=true;timer.Stop();target=scroll;dragOffset=Thumb.Contains(e.Location)?e.Y-Thumb.Y:Thumb.Height/2;Capture=true;DragTo(e.Y);return;}
            int hit=Hit(e.Location);pressed=hit;if(hit>=0){timer.Stop();target=scroll;selected=hit;Invalidate();}
        }
        protected override void OnMouseMove(MouseEventArgs e){if(dragging){DragTo(e.Y);return;}int i=Hit(e.Location);if(i!=hover){hover=i;Invalidate();}}
        protected override void OnMouseLeave(EventArgs e){hover=-1;Invalidate();base.OnMouseLeave(e);}
        protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)dragging=false;base.OnMouseCaptureChanged(e);}
        protected override void OnMouseUp(MouseEventArgs e){if(e.Button!=MouseButtons.Left)return;if(dragging){dragging=false;Capture=false;return;}int i=Hit(e.Location);int prior=pressed;pressed=-1;if(i>=0&&i==prior&&i==selected){var handler=Chosen;if(handler!=null)handler(i);}}
        protected override void OnPaint(PaintEventArgs e){
            e.Graphics.Clear(Palette.Input);
            if(items.Length==0)TextRenderer.DrawText(e.Graphics,empty,Font,new Rectangle(10,0,Math.Max(1,Width-20),Height),Palette.Muted,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
            var prior=e.Graphics.Save();e.Graphics.SetClip(new Rectangle(1,1,Math.Max(1,ContentWidth-1),Math.Max(1,Height-2)));
            int first=Math.Max(0,(int)(scroll/RowHeight));int last=Math.Min(items.Length-1,(int)((scroll+Height)/RowHeight));
            for(int i=first;i<=last;i++){
                int y=1+(int)(i*RowHeight-scroll);var row=new Rectangle(1,y,ContentWidth-1,RowHeight);
                if(i==selected||i==hover){
                    Palette.Rounded(e.Graphics,new Rectangle(4,y+2,Math.Max(1,row.Width-7),RowHeight-4),8,i==selected?Palette.Blend(Palette.Input,Accent,.13f):Color.FromArgb(26,39,52),i==selected?Palette.Blend(Palette.Line,Accent,.42f):Color.Transparent);
                    if(i==selected)Palette.Rounded(e.Graphics,new Rectangle(5,y+8,3,RowHeight-16),2,Accent,Color.Transparent);
                }
                Image image=PortraitProvider==null?null:PortraitProvider(items[i]);Palette.Portrait(e.Graphics,new Rectangle(12,y+4,34,34),image,Accent);
                TextRenderer.DrawText(e.Graphics,DisplayName==null?items[i]:DisplayName(items[i]),Font,new Rectangle(54,y,Math.Max(1,ContentWidth-58),RowHeight),i==selected?Accent:Palette.Text,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
            }
            e.Graphics.Restore(prior);
            if(Limit>0){Palette.Rounded(e.Graphics,Track,5,Color.FromArgb(22,32,45),Color.Transparent);Palette.Rounded(e.Graphics,Thumb,5,dragging?Palette.Green:Color.FromArgb(85,110,131),Color.Transparent);}
            using(var pen=new Pen(Palette.Line))e.Graphics.DrawRectangle(pen,0,0,Math.Max(0,Width-1),Math.Max(0,Height-1));
        }
        protected override void Dispose(bool disposing){if(disposing){timer.Stop();timer.Dispose();Font.Dispose();}base.Dispose(disposing);}
    }
}
