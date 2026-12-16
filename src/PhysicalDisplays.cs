using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Screen=System.Windows.Forms.Screen;

namespace Softbeam
{
    internal sealed class PanelEndpoint
    {
        internal readonly string Display, Name, Key, Protocol;
        internal readonly Func<IBrightnessPort> Open;
        internal PanelEndpoint(string display,string name,string key,Func<IBrightnessPort> open,string protocol="DDC/CI")
        {
            Display=display; Name=name; Key=key; Open=open; Protocol=protocol;
        }
    }

    internal interface IBrightnessPort : IDisposable
    {
        bool Read(out int low,out int value,out int high);
        int Supported(int requested);
        bool Set(int value);
    }

    // Display numbers can change after docking. Bind permission to a Windows target
    // device path, and only open a one-to-one mapping between a desktop and a panel.
    internal static class PhysicalDisplays
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Adapter { public uint Low; public int High; }
        [StructLayout(LayoutKind.Explicit,Size=72)]
        struct PathInfo
        {
            [FieldOffset(0)] public Adapter Source;
            [FieldOffset(8)] public uint SourceId;
            [FieldOffset(20)] public Adapter Target;
            [FieldOffset(28)] public uint TargetId;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Header { public uint Kind,Size; public Adapter Adapter; public uint Id; }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct SourceName
        {
            public Header Header;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;
        }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct TargetName
        {
            public Header Header;
            public uint Flags,Technology;
            public ushort Manufacturer,Model;
            public uint Connector;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=64)] public string Friendly;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string DevicePath;
        }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct Physical
        {
            public IntPtr Handle;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Description;
        }

        [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags,out uint paths,out uint modes);
        [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags,ref uint count,[Out] PathInfo[] paths,
            ref uint modeCount,IntPtr modes,IntPtr topology);
        [DllImport("user32.dll",EntryPoint="DisplayConfigGetDeviceInfo")] static extern int GetSource(ref SourceName source);
        [DllImport("user32.dll",EntryPoint="DisplayConfigGetDeviceInfo")] static extern int GetTarget(ref TargetName target);
        [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor,out uint count);
        [DllImport("dxva2.dll")] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr monitor,uint count,[Out] Physical[] items);
        [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitor(IntPtr handle);
        [DllImport("dxva2.dll")] static extern bool GetMonitorBrightness(IntPtr handle,out int low,out int value,out int high);
        [DllImport("dxva2.dll")] static extern bool SetMonitorBrightness(IntPtr handle,int value);

        static string Hash(string path)
        {
            using (var sha=SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.Unicode.GetBytes(path.ToUpperInvariant()))).Replace("-","");
        }

        internal static Dictionary<string,PanelEndpoint> List()
        {
            var result=new Dictionary<string,PanelEndpoint>(StringComparer.OrdinalIgnoreCase);
            uint count,modes;
            const uint activePaths=2;
            if (GetDisplayConfigBufferSizes(activePaths,out count,out modes)!=0 || count==0 || count>128 || modes>1024) return result;
            var paths=new PathInfo[count];
            var buffer=Marshal.AllocHGlobal(checked((int)modes*64));
            try
            {
                if (QueryDisplayConfig(activePaths,ref count,paths,ref modes,buffer,IntPtr.Zero)!=0) return result;
                var duplicates=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i=0;i<count;i++)
                {
                    var path=paths[i];
                    var src=new SourceName { Header=new Header { Kind=1, Size=(uint)Marshal.SizeOf(typeof(SourceName)),
                        Adapter=path.Source,Id=path.SourceId } };
                    var dst=new TargetName { Header=new Header { Kind=2, Size=(uint)Marshal.SizeOf(typeof(TargetName)),
                        Adapter=path.Target,Id=path.TargetId } };
                    if (GetSource(ref src)!=0 || String.IsNullOrEmpty(src.Name)) continue;
                    string display=src.Name;
                    if (result.ContainsKey(display) || GetTarget(ref dst)!=0 || String.IsNullOrWhiteSpace(dst.DevicePath))
                    {
                        duplicates.Add(display);
                        continue;
                    }
                    string key=Hash(dst.DevicePath);
                    string title=String.IsNullOrWhiteSpace(dst.Friendly) ? display:dst.Friendly;
                    string devicePath=dst.DevicePath;
                    bool embedded=dst.Technology==6 || dst.Technology==11 || dst.Technology==13 || dst.Technology==0x80000000;
                    if (embedded)
                        result[display]=new PanelEndpoint(display,title,key,()=>new LaptopPort(devicePath),"WMI");
                    else
                        result[display]=new PanelEndpoint(display,title,key,()=>Connect(display,key));
                }
                foreach (var duplicate in duplicates) result.Remove(duplicate);
            }
            finally { Marshal.FreeHGlobal(buffer); }
            return result;
        }

        static IBrightnessPort Connect(string display,string key)
        {
            var screen=Screen.AllScreens.FirstOrDefault(x=>x.DeviceName==display);
            if (screen==null) return null;
            var bounds=screen.Bounds;
            var center=new System.Drawing.Point(bounds.Left+bounds.Width/2,bounds.Top+bounds.Height/2);
            IntPtr monitor=Native.MonitorFromPoint(center,0);
            uint count;
            if (monitor==IntPtr.Zero || !GetNumberOfPhysicalMonitorsFromHMONITOR(monitor,out count) || count!=1) return null;
            var items=new Physical[1];
            if (!GetPhysicalMonitorsFromHMONITOR(monitor,1,items)) return null;
            var port=new Port(items[0].Handle);
            PanelEndpoint actual;
            if (List().TryGetValue(display,out actual) && actual.Key==key) return port;
            port.Dispose();
            return null;
        }

        // Never set the first laptop screen returned by WMI. Match the complete PnP instance.
        internal static bool MatchesInstance(string path,string instance)
        {
            if (String.IsNullOrEmpty(instance) || !path.StartsWith(@"\\?\DISPLAY#",StringComparison.OrdinalIgnoreCase)) return false;
            var parts=path.Substring(4).Split('#');
            if (parts.Length!=4) return false;
            string id=String.Join(@"\",parts.Take(3));
            int suffix=instance.LastIndexOf('_');
            if (suffix==id.Length && suffix+1<instance.Length && instance.Substring(suffix+1).All(Char.IsDigit))
                instance=instance.Substring(0,suffix);
            return String.Equals(id,instance,StringComparison.OrdinalIgnoreCase);
        }

        sealed class LaptopPort : IBrightnessPort
        {
            readonly string path;
            string instance;
            byte[] levels;
            internal LaptopPort(string path) { this.path=path; }
            static ManagementObjectSearcher Query(string table)
            {
                var search=new ManagementObjectSearcher(@"root\wmi","SELECT * FROM "+table+" WHERE Active = TRUE");
                search.Options.Timeout=TimeSpan.FromSeconds(2);
                return search;
            }
            public bool Read(out int low,out int current,out int high)
            {
                low=current=0; high=100; instance=null;
                using (var search=Query("WmiMonitorBrightness"))
                using (var list=search.Get())
                    foreach (ManagementObject item in list)
                    using (item)
                    {
                        var name=item["InstanceName"] as string;
                        if (!MatchesInstance(path,name)) continue;
                        if (instance!=null) return false;
                        instance=name;
                        current=(byte)item["CurrentBrightness"];
                        levels=item["Level"] as byte[];
                    }
                return instance!=null && current<=100;
            }
            public int Supported(int requested)
            {
                if (levels==null || levels.Length==0) return requested;
                return levels.Where(v=>v<=100).OrderBy(v=>Math.Abs(v-requested)).Select(v=>(int)v).DefaultIfEmpty(requested).First();
            }
            public bool Set(int value)
            {
                if (instance==null || value<0 || value>100) return false;
                using (var search=Query("WmiMonitorBrightnessMethods"))
                using (var list=search.Get())
                    foreach (ManagementObject item in list)
                    using (item)
                    {
                        if (!String.Equals(instance,item["InstanceName"] as string,StringComparison.OrdinalIgnoreCase)) continue;
                        using (var input=item.GetMethodParameters("WmiSetBrightness"))
                        {
                            input["Timeout"]=0u;
                            input["Brightness"]=(byte)value;
                            using (var result=item.InvokeMethod("WmiSetBrightness",input,null))
                                return result!=null && Convert.ToUInt32(result["ReturnValue"])==0;
                        }
                    }
                return false;
            }
            public void Dispose() {}
        }

        sealed class Port : IBrightnessPort
        {
            IntPtr handle;
            internal Port(IntPtr target) { handle=target; }
            public bool Read(out int low,out int current,out int high)
            {
                return GetMonitorBrightness(handle,out low,out current,out high) &&
                    low>=0 && low<high && high<=65535 && low<=current && current<=high;
            }
            public bool Set(int value) { return SetMonitorBrightness(handle,value); }
            public int Supported(int requested) { return requested; }
            public void Dispose()
            {
                if (handle!=IntPtr.Zero) DestroyPhysicalMonitor(handle);
                handle=IntPtr.Zero;
            }
        }
    }
}
