using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Windows.Forms;

namespace LoLReady {
    internal static class DesktopIntegration {
        const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ValueName="LeagueLobbyAutomation";
        internal const string RestoreEvent=@"Local\LoLReady.RestoreWindow.v03";
        internal const string IconResource="LoLReady.Brand.ico";
        internal static Icon LoadBrandIcon(int size=32){
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(IconResource)){
                if(stream==null)throw new InvalidOperationException("Embedded application icon missing.");
                using(var icon=new Icon(stream,size,size))return (Icon)icon.Clone();
            }
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
        static extern void SHChangeNotify(uint eventId,uint flags,string path,IntPtr unused);
        internal static void RefreshExecutableIcons(){
            try{
                string root=Path.GetDirectoryName(Application.ExecutablePath);
                foreach(string name in new[]{"LoLReady.exe","LoLReady.previous.exe","LoLReady.UpdateHost.exe"}){
                    string path=Path.Combine(root,name);
                    if(File.Exists(path))SHChangeNotify(0x00002000,0x0005,path,IntPtr.Zero);
                }
            }catch{}
        }
        internal static int TaskbarWindowStyle(int style){return style|0x00020000|0x00080000;}
        internal static string StartupCommand(string path) {
            if(String.IsNullOrWhiteSpace(path)||path.Contains("\""))throw new ArgumentException("Invalid executable path.");
            return "\""+path+"\" --startup";
        }
        internal static Point CenterWithin(Rectangle owner,Size dialog,Rectangle work){
            int x=owner.Left+(owner.Width-dialog.Width)/2,y=owner.Top+(owner.Height-dialog.Height)/2;
            return new Point(Math.Max(work.Left,Math.Min(x,work.Right-dialog.Width)),Math.Max(work.Top,Math.Min(y,work.Bottom-dialog.Height)));
        }
        internal static bool ShouldHideOnClose(CloseReason reason,bool closeToTray,bool forceExit) {
            return reason==CloseReason.UserClosing&&closeToTray&&!forceExit;
        }
        internal static bool StartsWithWindows() {
            using(var key=Registry.CurrentUser.OpenSubKey(RunKey)){
                return key!=null&&String.Equals(key.GetValue(ValueName) as string,StartupCommand(Application.ExecutablePath),StringComparison.OrdinalIgnoreCase);
            }
        }
        internal static void SetStartup(bool enabled) {
            using(var key=Registry.CurrentUser.CreateSubKey(RunKey)){
                if(key==null)throw new InvalidOperationException("Startup registry key unavailable.");
                if(enabled)key.SetValue(ValueName,StartupCommand(Application.ExecutablePath),RegistryValueKind.String);
                else key.DeleteValue(ValueName,false);
            }
        }
    }
}
