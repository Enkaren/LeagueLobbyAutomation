using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace LoLReady {
    // Vista+ Common Item Dialog: Explorer folder picker, no imposed disk root.
    internal static class ExplorerFolders {
        [ComImport,Guid("42F85136-DB7E-439C-85F1-E4075D135FC8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileDialog {
            [PreserveSig] int Show(IntPtr parent);
            void SetFileTypes(uint count,IntPtr specs);
            void SetFileTypeIndex(uint index);
            void GetFileTypeIndex(out uint index);
            void Advise(IntPtr events,out uint cookie);
            void Unadvise(uint cookie);
            void SetOptions(uint options);
            void GetOptions(out uint options);
            void SetDefaultFolder(IShellItem item);
            void SetFolder(IShellItem item);
            void GetFolder(out IShellItem item);
            void GetCurrentSelection(out IShellItem item);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)]string name);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)]out string name);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)]string title);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)]string label);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)]string label);
            void GetResult(out IShellItem item);
            void AddPlace(IShellItem item,uint alignment);
            void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)]string ext);
            void Close(int hr);
            void SetClientGuid(ref Guid guid);
            void ClearClientData();
            void SetFilter(IntPtr filter);
        }
        [ComImport,Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItem {
            void BindToHandler(IntPtr bind,ref Guid handler,ref Guid iid,out IntPtr result);
            void GetParent(out IShellItem item);
            void GetDisplayName(uint kind,out IntPtr name);
            void GetAttributes(uint mask,out uint attrs);
            void Compare(IShellItem item,uint hint,out int order);
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=true)]
        static extern int SHCreateItemFromParsingName(string path,IntPtr bind,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out IShellItem item);
        public static string Pick(IWin32Window parent,string previous) {
            IFileDialog dialog=null;IShellItem start=null,result=null;
            try {
                dialog=(IFileDialog)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")));
                uint options;dialog.GetOptions(out options);dialog.SetOptions((options|0x20|0x40|0x800|0x8)&~0x200u);
                dialog.SetTitle(L.T("Select the League of Legends installation folder"));
                dialog.SetOkButtonLabel(L.T("Select folder"));
                if(!String.IsNullOrWhiteSpace(previous)&&Directory.Exists(previous)){
                    Guid iid=new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");
                    if(SHCreateItemFromParsingName(previous,IntPtr.Zero,ref iid,out start)==0&&start!=null)dialog.SetDefaultFolder(start);
                }
                int hr=dialog.Show(parent==null?IntPtr.Zero:parent.Handle);
                if(hr==unchecked((int)0x800704C7))return null;
                Marshal.ThrowExceptionForHR(hr);dialog.GetResult(out result);
                IntPtr path;result.GetDisplayName(0x80058000u,out path);
                try{return Marshal.PtrToStringUni(path);}finally{Marshal.FreeCoTaskMem(path);}
            }finally{if(result!=null)Marshal.ReleaseComObject(result);if(start!=null)Marshal.ReleaseComObject(start);if(dialog!=null)Marshal.ReleaseComObject(dialog);}
        }
    }
    // Read-only local account identity. Never persist or log the response.
    internal static class ClientIdentity {
        internal const string Endpoint="/lol-summoner/v1/current-summoner";
        internal static string Parse(object data){
            string name=Json.Get(data,"gameName") as string,tag=Json.Get(data,"tagLine") as string;
            if(String.IsNullOrWhiteSpace(name)||String.IsNullOrWhiteSpace(tag))return "";
            name=name.Trim();tag=tag.Trim();
            if(name.Length>64||tag.Length>16||name.Contains("#")||tag.Contains("#")||name.Any(Char.IsControl)||tag.Any(Char.IsControl))return "";
            return name+"#"+tag;
        }
        internal static string Read(IClient client){return Parse(client.Request("GET",Endpoint));}
    }
    // Prefetch the complete roster with bounded parallelism; visible picks take priority.
    internal sealed class PortraitCache : IDisposable {
        readonly string folder;
        readonly Queue<int> urgent=new Queue<int>(),background=new Queue<int>();
        readonly object gate=new object();
        readonly HashSet<int> queued=new HashSet<int>(),prequeued=new HashSet<int>(),inFlight=new HashSet<int>(),ready=new HashSet<int>();
        readonly Dictionary<int,DateTime> failures=new Dictionary<int,DateTime>();
        readonly Dictionary<int,Bitmap> images=new Dictionary<int,Bitmap>();
        readonly Func<int,byte[]> publicSource,localSource;
        readonly object logGate=new object();
        volatile Lcu client;
        volatile bool stopped;
        public PortraitCache(string cacheFolder=null,Func<int,byte[]> publicLoader=null,Func<int,byte[]> localLoader=null){folder=cacheFolder??Path.Combine(Storage.Folder,"portraits");publicSource=publicLoader??new Func<int,byte[]>(new PortraitSource().Get);localSource=localLoader;for(int i=0;i<4;i++){var thread=new Thread(Work){IsBackground=true,Name="LoL Ready portraits "+i};thread.Start();}}
        public void SetClient(Lcu value){client=value;lock(gate){failures.Clear();Monitor.PulseAll(gate);}}
        public int CountReady(IEnumerable<int> ids){lock(gate)return ids.Distinct().Count(id=>ready.Contains(id));}
        public void RetryMissing(IEnumerable<int> ids){lock(gate){foreach(int id in ids)failures.Remove(id);}Prefetch(ids);}
        void Diagnostic(int id,string source,Exception ex){
            try{lock(logGate){
                Directory.CreateDirectory(folder);string path=Path.Combine(folder,"portrait-errors.log");
                if(File.Exists(path)&&new FileInfo(path).Length>131072)File.Delete(path);
                var web=ex as WebException;
                string reason=ex==null?"No image":ex.GetType().Name+(web==null?"":" "+web.Status);
                File.AppendAllText(path,DateTime.Now.ToString("s")+" id="+id+" "+source+" "+reason+Environment.NewLine);
            }}catch{}
        }
        public void Prefetch(IEnumerable<int> ids){
            lock(gate){foreach(int id in ids){DateTime until;if(id>0&&!ready.Contains(id)&&!inFlight.Contains(id)&&!queued.Contains(id)&&(!failures.TryGetValue(id,out until)||until<=DateTime.UtcNow)&&prequeued.Add(id))background.Enqueue(id);}Monitor.PulseAll(gate);}
        }
        public Image Get(int id){
            if(id<=0)return null;
            lock(gate){if(stopped)return null;Bitmap bmp;if(images.TryGetValue(id,out bmp))return bmp;DateTime until;if(failures.TryGetValue(id,out until)&&until>DateTime.UtcNow)return null;
                if(!ready.Contains(id)&&!inFlight.Contains(id)&&queued.Add(id)){urgent.Enqueue(id);Monitor.Pulse(gate);}}
            return null;
        }
        bool Take(out int id){
            lock(gate){
                while(!stopped){
                    bool high=urgent.Count>0;
                    if(!high&&background.Count==0){Monitor.Wait(gate,500);continue;}
                    id=high?urgent.Dequeue():background.Dequeue();
                    if(high)queued.Remove(id);else prequeued.Remove(id);
                    DateTime until;if(ready.Contains(id)||inFlight.Contains(id)||(!high&&queued.Contains(id))||(failures.TryGetValue(id,out until)&&until>DateTime.UtcNow))continue;
                    inFlight.Add(id);return true;
                }
            }
            id=0;return false;
        }
        void Work(){
            int id;
            while(Take(out id)){
                Bitmap bitmap=null;
                string path=Path.Combine(folder,id+".png");byte[] raw=null;
                try{
                    if(File.Exists(path)){
                        if(new FileInfo(path).Length>524288)throw new InvalidDataException("Cached asset too large.");
                        raw=File.ReadAllBytes(path);bitmap=Decode(raw);
                    }
                }catch(Exception ex){Diagnostic(id,"cache",ex);try{File.Delete(path);}catch{}}
                if(bitmap==null){
                    try{raw=publicSource(id);if(raw!=null)bitmap=Decode(raw);else Diagnostic(id,"Riot CDN",null);}
                    catch(Exception ex){Diagnostic(id,"Riot CDN",ex);}
                    var current=client;
                    if(bitmap==null&&(localSource!=null||current!=null)){
                        try{raw=localSource!=null?localSource(id):current.ChampionPortrait(id);if(raw!=null)bitmap=Decode(raw);else Diagnostic(id,"LCU",null);}
                        catch(Exception ex){Diagnostic(id,"LCU",ex);}
                    }
                    if(bitmap!=null)try{Directory.CreateDirectory(folder);File.WriteAllBytes(path,raw);}catch(Exception ex){Diagnostic(id,"cache write",ex);}
                }
                lock(gate){
                    inFlight.Remove(id);
                    if(stopped){if(bitmap!=null)bitmap.Dispose();break;}
                    if(bitmap==null)failures[id]=DateTime.UtcNow.AddSeconds(15);
                    else{images[id]=bitmap;ready.Add(id);}
                }
            }
        }
        static Bitmap Decode(byte[] bytes){
            using(var stream=new MemoryStream(bytes))using(var source=Image.FromStream(stream,true,true)){
                if(source.Width<1||source.Height<1||source.Width>1024||source.Height>1024)throw new InvalidDataException("Portrait size");
                var bitmap=new Bitmap(72,72);using(var g=Graphics.FromImage(bitmap)){g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(source,0,0,72,72);}return bitmap;
            }
        }
        public void Dispose(){lock(gate){stopped=true;Monitor.PulseAll(gate);foreach(var b in images.Values)b.Dispose();images.Clear();}}
    }
}
