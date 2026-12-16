using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Softbeam
{
    internal static class WindowsTrust
    {
        [ComImport,Guid("73db1241-1e85-4581-8e4f-a81e1d0f8c57"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAttachmentExecute
        {
            void SetClientTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
            void SetClientGuid(ref Guid guid);
            void SetLocalPath([MarshalAs(UnmanagedType.LPWStr)] string path);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
            void SetSource([MarshalAs(UnmanagedType.LPWStr)] string url);
            void SetReferrer([MarshalAs(UnmanagedType.LPWStr)] string url);
            [PreserveSig] int CheckPolicy();
            void Prompt(IntPtr owner,int prompt,out int action);
            [PreserveSig] int Save();
        }

        internal static void SaveAttachment(string file,string source)
        {
            var service=Type.GetTypeFromCLSID(new Guid("4125DD96-E03A-4103-8F70-E0597D803B9C"),true);
            var attachment=(IAttachmentExecute)Activator.CreateInstance(service);
            try
            {
                attachment.SetLocalPath(file);
                attachment.SetSource(source);
                if (attachment.Save()!=0) throw new CryptographicException();
            }
            finally { Marshal.FinalReleaseComObject(attachment); }
            MarkInternetDownload(file,source);
        }

        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr security,
            uint creation,uint attributes,IntPtr template);

        static void MarkInternetDownload(string file,string source)
        {
            // Attachment Services may scan a file without marking it. Add Internet origin
            // only if missing. CREATE_NEW cannot overwrite an existing Zone.Identifier.
            const uint write=0x40000000, createNew=1;
            using (var handle=CreateFile(file+":Zone.Identifier",write,0,IntPtr.Zero,createNew,0,IntPtr.Zero))
            {
                if (handle.IsInvalid)
                {
                    int error=Marshal.GetLastWin32Error();
                    if (error==80 || error==183) return; // file already exists
                    throw new Win32Exception(error);
                }
                var bytes=Encoding.ASCII.GetBytes("[ZoneTransfer]\r\nZoneId=3\r\nHostUrl="+source+"\r\n");
                using (var stream=new FileStream(handle,FileAccess.Write))
                    stream.Write(bytes,0,bytes.Length);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct TrustFile
        {
            public int Size;
            public IntPtr Path,Handle,Subject;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct TrustData
        {
            public int Size;
            public IntPtr Policy,Client;
            public int UI,Revocation,Choice;
            public IntPtr File;
            public int Action;
            public IntPtr State,Url;
            public int Flags,Context;
            public IntPtr Signature;
        }

        [DllImport("wintrust.dll",ExactSpelling=true)]
        static extern int WinVerifyTrust(IntPtr window,ref Guid action,ref TrustData data);

        internal static string Publisher(string path)
        {
            var action=new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE"); // WINTRUST_ACTION_GENERIC_VERIFY_V2
            var file=new TrustFile { Size=Marshal.SizeOf(typeof(TrustFile)) };
            var data=new TrustData {
                Size=Marshal.SizeOf(typeof(TrustData)),
                UI=2, Revocation=1, Choice=1, Action=1 // no UI, whole chain, file, verify
            };
            try
            {
                file.Path=Marshal.StringToCoTaskMemUni(path);
                data.File=Marshal.AllocCoTaskMem(file.Size);
                Marshal.StructureToPtr(file,data.File,false);
                var result=WinVerifyTrust(new IntPtr(-1),ref action,ref data);
                if (result==unchecked((int)0x800B0100)) return null; // TRUST_E_NOSIGNATURE
                if (result!=0) throw new CryptographicException(result);
                using (var signer=X509Certificate.CreateFromSignedFile(path)) return signer.Subject;
            }
            finally
            {
                if (data.State!=IntPtr.Zero)
                {
                    data.Action=2; // WTD_STATEACTION_CLOSE
                    WinVerifyTrust(new IntPtr(-1),ref action,ref data);
                }
                Marshal.FreeCoTaskMem(data.File);
                Marshal.FreeCoTaskMem(file.Path);
            }
        }

        internal static void VerifyUpgrade(string installed,string candidate)
        {
            // An unsigned installation can accept a GitHub-verified first signed release.
            // From then on, require a trusted signature from the same publisher.
            string current=Publisher(installed);
            string next=Publisher(candidate);
            if (current!=null && !String.Equals(current,next,StringComparison.Ordinal))
                throw new CryptographicException();
        }
    }
}
