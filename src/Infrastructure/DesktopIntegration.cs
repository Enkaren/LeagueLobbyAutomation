using System;
using System.Drawing;
using Microsoft.Win32;
using System.Windows.Forms;

namespace LoLReady {
    internal static class DesktopIntegration {
        const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ValueName="LeagueLobbyAutomation";
        internal const string RestoreEvent=@"Local\LoLReady.RestoreWindow.v03";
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
