using System;
using System.Drawing;
using System.Windows.Forms;

namespace LoLReady {
    // App-drawn notification; no shell balloon, sound, or foreground activation.
    internal sealed class TrayToast : Form {
        readonly Timer expiry=new Timer{Interval=3400};
        protected override bool ShowWithoutActivation{get{return true;}}
        protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x08000000|0x80;return cp;}}
        public TrayToast(string title,string message,Rectangle work){
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;
            BackColor=Palette.Bg;ClientSize=new Size(350,92);Location=new Point(work.Right-Width-16,work.Bottom-Height-14);
            var card=new RoundedCard{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(16,9,16,9)};
            card.RowStyles.Add(new RowStyle(SizeType.Absolute,26));card.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            card.Controls.Add(new Label{Text=title,Font=new Font("Segoe UI",11F,FontStyle.Bold),ForeColor=Palette.Green,Dock=DockStyle.Fill},0,0);
            card.Controls.Add(new Label{Text=message,Font=new Font("Segoe UI",9F),ForeColor=Palette.Text,Dock=DockStyle.Fill},0,1);
            Controls.Add(card);expiry.Tick+=(s,e)=>Close();Shown+=(s,e)=>expiry.Start();
        }
        protected override void Dispose(bool disposing){if(disposing){expiry.Stop();expiry.Dispose();}base.Dispose(disposing);}
    }
}
