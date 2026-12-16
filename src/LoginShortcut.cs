using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Softbeam
{
    internal enum LoginMode { Off, Window, Tray, Moved, Conflict, Unavailable }

    // The user's Startup folder is the source of truth. Only touch a shortcut
    // created by Softbeam and only when the user explicitly changes this setting.
    internal sealed class LoginShortcut
    {
        const string Marker="Softbeam - Start at sign-in";
        readonly string file, executable;

        public LoginShortcut(string folder,string exe)
        {
            if (!String.IsNullOrEmpty(folder)) file=Path.Combine(folder,"Softbeam.lnk");
            executable=exe;
        }

        public static LoginShortcut CurrentUser()
        {
            return new LoginShortcut(Environment.GetFolderPath(Environment.SpecialFolder.Startup,
                Environment.SpecialFolderOption.DoNotVerify),Assembly.GetExecutingAssembly().Location);
        }

        public LoginMode Read() { return Access(null); }

        public bool Set(LoginMode mode)
        {
            if (mode!=LoginMode.Window && mode!=LoginMode.Tray && mode!=LoginMode.Off) return false;
            return Access(mode)==mode && Read()==mode;
        }

        LoginMode Access(LoginMode? change)
        {
            if (file==null) return LoginMode.Unavailable;
            dynamic shell=null, link=null;
            try
            {
                bool exists=File.Exists(file);
                if (!exists && (!change.HasValue || change==LoginMode.Off)) return LoginMode.Off;
                if (exists && (File.GetAttributes(file) & FileAttributes.ReparsePoint)!=0) return LoginMode.Conflict;
                shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
                link=shell.CreateShortcut(file);
                if (exists)
                {
                    string args=link.Arguments;
                    if ((string)link.Description!=Marker || (args!="--login-tray" && args!="--login-window"))
                        return LoginMode.Conflict;
                    if (!change.HasValue)
                    {
                        if (!String.Equals((string)link.TargetPath,executable,StringComparison.OrdinalIgnoreCase))
                            return LoginMode.Moved;
                        return args=="--login-tray" ? LoginMode.Tray : LoginMode.Window;
                    }
                }
                if (change==LoginMode.Off) File.Delete(file);
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    link.Description=Marker;
                    link.TargetPath=executable;
                    link.WorkingDirectory=Path.GetDirectoryName(executable);
                    link.Arguments=change==LoginMode.Tray ? "--login-tray" : "--login-window";
                    link.Save();
                }
                return change.Value;
            }
            catch (Exception) { return LoginMode.Unavailable; }
            finally
            {
                if (link!=null) Marshal.FinalReleaseComObject((object)link);
                if (shell!=null) Marshal.FinalReleaseComObject((object)shell);
            }
        }
    }
}
