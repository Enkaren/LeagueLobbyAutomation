using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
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
    // Cached portraits come only from the user's local client. Network reads occur
    // on a separate worker so champion-select/ready-check polling stays responsive.
    internal sealed class PortraitCache : IDisposable {
        readonly string folder=Path.Combine(Storage.Folder,"portraits");
        readonly ConcurrentQueue<int> jobs=new ConcurrentQueue<int>();
        readonly AutoResetEvent wake=new AutoResetEvent(false);
        readonly object gate=new object();
        readonly HashSet<int> pending=new HashSet<int>();
        readonly Dictionary<int,DateTime> failures=new Dictionary<int,DateTime>();
        readonly Dictionary<int,Bitmap> images=new Dictionary<int,Bitmap>();
        readonly Action<Action> post;
        readonly Action changed;
        readonly PortraitSource fallback=new PortraitSource();
        volatile Lcu client;
        volatile bool stopped;
        public PortraitCache(Action<Action> ui,Action invalidate){post=ui;changed=invalidate;var thread=new Thread(Work){IsBackground=true,Name="LoL Ready portraits"};thread.Start();}
        public void SetClient(Lcu value){client=value;lock(gate)failures.Clear();}
        public Image Get(int id){
            if(stopped||id<=0)return null;
            Bitmap bmp;if(images.TryGetValue(id,out bmp))return bmp;
            lock(gate){DateTime until;if(failures.TryGetValue(id,out until)&&until>DateTime.UtcNow)return null;if(!pending.Add(id))return null;jobs.Enqueue(id);}
            wake.Set();return null;
        }
        void Work(){
            while(!stopped){
                int id;if(!jobs.TryDequeue(out id)){wake.WaitOne(500);continue;}
                Bitmap bitmap=null;
                try{
                    string path=Path.Combine(folder,id+".png");byte[] raw=null;
                    if(File.Exists(path)&&new FileInfo(path).Length<=524288)raw=File.ReadAllBytes(path);
                    if(raw!=null)try{bitmap=Decode(raw);}catch{try{File.Delete(path);}catch{}}
                    if(bitmap==null){
                        var current=client;
                        if(current!=null)try{raw=current.ChampionPortrait(id);bitmap=Decode(raw);}catch{}
                        if(bitmap==null)try{raw=fallback.Get(id);if(raw!=null)bitmap=Decode(raw);}catch{}
                        if(bitmap!=null)try{Directory.CreateDirectory(folder);File.WriteAllBytes(path,raw);}catch{}
                    }
                }catch{}
                if(stopped){if(bitmap!=null)bitmap.Dispose();break;}
                if(bitmap==null){lock(gate){pending.Remove(id);failures[id]=DateTime.UtcNow.AddSeconds(15);}continue;}
                Bitmap picture=bitmap;int key=id;
                post(()=>{lock(gate)pending.Remove(key);if(stopped){picture.Dispose();return;}Bitmap previous;if(images.TryGetValue(key,out previous))previous.Dispose();images[key]=picture;changed();});
            }
        }
        static Bitmap Decode(byte[] bytes){
            using(var stream=new MemoryStream(bytes))using(var source=Image.FromStream(stream,true,true)){
                if(source.Width<1||source.Height<1||source.Width>1024||source.Height>1024)throw new InvalidDataException("Portrait size");
                var bitmap=new Bitmap(72,72);using(var g=Graphics.FromImage(bitmap)){g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(source,0,0,72,72);}return bitmap;
            }
        }
        public void Dispose(){stopped=true;wake.Set();foreach(var b in images.Values)b.Dispose();images.Clear();}
    }
}
