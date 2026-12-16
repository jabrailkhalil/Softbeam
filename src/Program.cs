using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows;
using System.Windows.Markup;

[assembly: AssemblyTitle("Softbeam")]
[assembly: AssemblyCompany("Jabrail Khalilov")]
[assembly: AssemblyCopyright("© Jabrail Khalilov")]
[assembly: AssemblyDescription("Monitor lighting for video calls")]
[assembly: AssemblyProduct("Softbeam")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]
[assembly: AssemblyInformationalVersion("1.2.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8")]

namespace Softbeam
{
    internal static class Program
    {
        const string Prefix=@"Local\Softbeam.1.";
        static readonly string[] Verbs={"show","tray","on","off","toggle","brighter","dimmer","quit"};

        internal static bool StartHidden(string verb,bool manualTray)
        {
            return verb=="login-tray" || verb=="tray" || (verb=="" && manualTray);
        }

        internal static bool RestartAfterUpdate;

        internal static Application Init()
        {
            AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges",false);
            var app=new Application { ShutdownMode=ShutdownMode.OnMainWindowClose };
            using (var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Softbeam.Theme"))
                app.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(stream));
            return app;
        }

        [STAThread]
        public static int Main(string[] args)
        {
            var file=Assembly.GetExecutingAssembly().Location;
            int result=Run(args);
            // Only restart on explicit confirmation, after the old instance and its mutex are gone.
            if (result==0 && RestartAfterUpdate)
            {
                try { Process.Start(new ProcessStartInfo(file,"--show") { UseShellExecute=true }); }
                catch (Exception ex) {
                    MessageBox.Show(ex.GetBaseException().Message,"Softbeam",MessageBoxButton.OK,MessageBoxImage.Warning);
                    return 1;
                }
            }
            return result;
        }

        static int Run(string[] args)
        {
            string verb="";
            if (args.Length>0)
            {
                if (args.Length!=1 || !args[0].StartsWith("--",StringComparison.Ordinal)) return 2;
                verb=args[0].Substring(2).ToLowerInvariant();
                if (Array.IndexOf(Verbs,verb)<0 && verb!="login-window" && verb!="login-tray") return 2;
            }
            bool first;
            using (var instance=new Mutex(true,Prefix+"main",out first))
            {
                if (!first)
                {
                    // A late login shortcut must not disturb a session the user already opened.
                    if (verb=="login-window" || verb=="login-tray") return 0;
                    if (verb=="") verb="show";
                    for (int i=0;i<30;i++)
                    {
                        EventWaitHandle existing;
                        if (EventWaitHandle.TryOpenExisting(Prefix+verb,out existing))
                        {
                            using (existing) existing.Set();
                            return 0;
                        }
                        Thread.Sleep(50);
                    }
                    return 1;
                }
                if (verb=="quit" || verb=="off") return 0;
                var signals=new List<EventWaitHandle>();
                var listeners=new List<RegisteredWaitHandle>();
                try
                {
                    var app=Init();
                    var prefs=Settings.Read(Settings.FileName);
                    var desk=new Desk(prefs);
                    app.MainWindow=desk;
                    foreach (string command in Verbs)
                    {
                        var signal=new EventWaitHandle(false,EventResetMode.AutoReset,Prefix+command);
                        signals.Add(signal);
                        listeners.Add(ThreadPool.RegisterWaitForSingleObject(signal,delegate(object state,bool timeout) {
                            if (!app.Dispatcher.HasShutdownStarted)
                                app.Dispatcher.BeginInvoke(new Action(delegate { desk.Command((string)state); }));
                        },command,Timeout.Infinite,false));
                    }
                    if (StartHidden(verb,prefs.LaunchInTray))
                    {
                        desk.StartInTray();
                        return app.Run();
                    }
                    desk.Loaded += delegate { desk.StartUpdates(); };
                    if (verb!="" && verb!="show" && verb!="login-window")
                        desk.ContentRendered += delegate { if (verb!="show") { string initial=verb; verb="show"; desk.Command(initial); } };
                    return app.Run(desk);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.GetBaseException().Message,"Softbeam",MessageBoxButton.OK,MessageBoxImage.Error);
                    return 1;
                }
                finally
                {
                    foreach (var listener in listeners) listener.Unregister(null);
                    foreach (var signal in signals) signal.Dispose();
                    instance.ReleaseMutex();
                }
            }
        }
    }
}
