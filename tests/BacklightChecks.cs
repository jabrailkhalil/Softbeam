using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace Softbeam
{
    internal sealed partial class Desk
    {
        sealed class MockPort : IBrightnessPort
        {
            public int Value,Reads,Writes,Min,Max=100;
            public bool Offline,Refuse;
            public bool Delay;
            int? pending;
            public bool Read(out int low,out int value,out int high)
            {
                ++Reads; low=Min; high=Max; value=Value;
                if (pending.HasValue) { Value=pending.Value; pending=null; }
                return !Offline;
            }
            public bool Set(int value)
            {
                ++Writes;
                if (Delay) pending=value;
                else if (!Refuse) Value=value;
                return !Refuse;
            }
            public void Dispose() {}
            public int Supported(int requested) { return requested; }
        }

        static void Settle(Desk desk)
        {
            Checks.Check(desk.jobs.Wait(TimeSpan.FromSeconds(8)),"DDC job completes");
            Checks.Idle();
        }

        internal static void TestBacklight()
        {
            const string laptop=@"\\?\DISPLAY#ABC1234#4&f&0&UID42#{guid}";
            Checks.Check(PhysicalDisplays.MatchesInstance(laptop,@"DISPLAY\ABC1234\4&f&0&UID42_0"),"WMI device match");
            Checks.Check(!PhysicalDisplays.MatchesInstance(laptop,@"DISPLAY\ABC1234\4&f&0&UID420_0"),"reject peer display");
            var directory=Path.GetFullPath("obj/backlight-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var path=Path.Combine(directory,"test.ini");
            var a=new MockPort { Value=0 };
            var b=new MockPort { Value=9 };
            string keyA=new string('A',64),keyB=new string('B',64);
            var first=new PanelEndpoint("first","Panel A",keyA,()=>a);
            var second=new PanelEndpoint("second","Panel B",keyB,()=>b);
            var devices=new[]{first,second};
            var sessions=new BacklightSessions(directory);
            var targets=new Dictionary<string,int>();
            sessions.Update(devices,targets,null);
            Checks.Check(a.Reads==0 && b.Reads==0,"no DDC traffic on clean startup");
            targets[keyB]=44;
            var state=sessions.Update(devices,targets,null);
            Checks.Check(a.Reads==0 && b.Value==44 && state[keyB].Original==9,"boost the second monitor only");
            sessions.Update(devices,targets,null);
            Checks.Check(b.Writes==1,"do not repeat DDC writes");
            targets[keyB]=33;
            sessions.Update(devices,targets,null);
            Checks.Check(b.Value==33,"adjust active target");
            b.Offline=true;
            targets.Clear();
            Checks.Check(sessions.Update(devices,targets,null)[keyB].State==PanelStatus.RestorePending,"wait for reconnect");
            b.Offline=false;
            new BacklightSessions(directory).Update(devices,targets,null);
            Checks.Check(b.Value==9 && a.Reads==0,"recover original value after interruption");
            sessions=new BacklightSessions(directory);
            targets[keyB]=47;
            sessions.Update(devices,targets,null);
            b.Value=21;
            Checks.Check(sessions.Update(devices,targets,null)[keyB].State==PanelStatus.Manual,"external change pauses boost");
            targets.Clear();
            sessions.Update(devices,targets,null);
            Checks.Check(b.Value==21,"preserve user adjustment on exit");
            targets[keyB]=10;
            Checks.Check(sessions.Update(devices,targets,null)[keyB].State==PanelStatus.Idle && b.Value==21,"never lower initial brightness");
            b.Value=5;
            Checks.Check(sessions.Update(devices,targets,null)[keyB].State==PanelStatus.Manual && b.Value==5,"respect manual dimming even when idle");
            targets.Clear();
            sessions.Update(devices,targets,null);
            b.Refuse=true;
            targets[keyB]=47;
            Checks.Check(sessions.Update(devices,targets,null)[keyB].State==PanelStatus.Unavailable && b.Value==5,"refused write does not dim desktop");
            int refusedCount=b.Writes;
            sessions.Update(devices,targets,null);
            Checks.Check(b.Writes==refusedCount,"no retry loop for refused writes");
            targets.Clear();
            sessions.Update(devices,targets,null);
            targets[keyB]=47;
            b.Refuse=false;
            b.Delay=true;
            b.Min=10; b.Max=210; b.Value=17;
            state=sessions.Update(devices,targets,null);
            Checks.Check(b.Value==104 && state[keyB].State==PanelStatus.Raised,"normalize range with delayed acknowledgement");
            targets.Clear();
            targets[keyA]=45;
            sessions.Update(devices,targets,null);
            Checks.Check(b.Value==17 && a.Value==45,"switch physical displays");
            b.Delay=false;
            a.Value=32;
            targets.Clear();
            new BacklightSessions(directory).Update(devices,targets,null);
            Checks.Check(a.Value==32,"ignore stale restore after external change");
            b.Min=0; b.Max=100; b.Value=0;
            a.Value=a.Writes=b.Writes=0;
            var settings=new Settings { Keys=false,English=false,Reminders=false,Display=Settings.All };
            var desk=new Desk(settings,path) { Opacity=0,ShowInTaskbar=false,ShowActivated=false };
            try
            {
                new WindowInteropHelper(desk).EnsureHandle();
                Settle(desk);
                Action<string> click=name=>desk.TestButton(desk.root,name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (Environment.GetEnvironmentVariable("SOFTBEAM_READ_DISPLAYS")=="1")
                {
                    click("Монитор");
                    Settle(desk);
                    foreach (var panel in desk.outputs.Values.ToArray())
                    {
                        desk.selectedMonitor=panel.Key;
                        desk.Build();
                        Settle(desk);
                        var reading=desk.readings[panel.Key];
                        Console.WriteLine("Read only: "+panel.Name+" "+reading.State+" "+reading.Value+"%");
                        desk.Snapshot("monitor-detected-"+(1+Array.FindIndex(desk.screens,x=>x.DeviceName==panel.Display)),1.25);
                    }
                }
                desk.outputs.Clear();
                desk.readings.Clear();
                string left=desk.screens[0].DeviceName,right=desk.screens.Last().DeviceName;
                if (left!=right)
                    desk.outputs[left]=new PanelEndpoint(left,"MSI MAG 275QF X32",keyA,()=>a);
                desk.outputs[right]=new PanelEndpoint(right,"LG ULTRAGEAR",keyB,()=>b);
                desk.OpenBacklight();
                Settle(desk);
                if (left!=right) click("Экран "+desk.screens.Length);
                Settle(desk);
                desk.Snapshot("monitor-ru",1);
                Checks.Check(!settings.Hardware(keyB).Enabled && desk.root.Children.OfType<Dial>().All(d=>!d.IsEnabled),"hardware is opt-in");
                click("Усилить свет на этом экране");
                Settle(desk);
                desk.Snapshot("monitor-configured",1.25);
                Checks.Check(b.Writes==0 && !settings.Hardware(keyA).Enabled && settings.Hardware(keyB).Enabled,"no writes before light");
                var layer=new Overlay(new System.Drawing.Rectangle(-32000,-32000,320,180));
                desk.layers[right]=layer;
                layer.Update(new Profile { Level=100 },Shape.Frame,true);
                desk.active=true;
                desk.SyncHardware(false);
                Settle(desk);
                Checks.Check(a.Writes==0 && b.Value==45 && layer.Shade==0,"no desktop shade by default");
                desk.Snapshot("monitor-on",1.5);
                settings.English=true;
                desk.Build();
                desk.Snapshot("monitor-on-en",1.5);
                settings.English=false;
                desk.Build();
                desk.desktopShade.Bar.Value=30;
                Checks.Check(layer.Shade==30,"optional desktop shade");
                click("Усилить свет на этом экране");
                Settle(desk);
                Checks.Check(b.Value==0 && layer.Shade==0 && !desk.monitorPoll.IsEnabled,"opt out during live lighting");
                click("Усилить свет на этом экране");
                Settle(desk);
                Checks.Check(b.Value==45 && layer.Shade==30,"opt back in on one monitor");
                layer.Update(new Profile { Level=100, Kelvin=6500, Softness=0, Width=22 },Shape.Frame,true);
                layer.UpdateLayout();
                var render=Checks.Render(layer,layer.ActualWidth,layer.ActualHeight,1.5);
                Checks.Write(render,"boost-overlay");
                var pixel=new byte[4];
                render.CopyPixels(new Int32Rect(render.PixelWidth/2,render.PixelHeight/2,1,1),pixel,4,0);
                Checks.Check(pixel[0]==0 && Math.Abs(pixel[3]-76)<=1,"actual desktop dim layer");
                render.CopyPixels(new Int32Rect(5,5,1,1),pixel,4,0);
                Checks.Check(pixel.All(c=>c==255),"frame stays at full white over shade");
                var sliders=desk.root.Children.OfType<Dial>().ToArray();
                sliders[0].Bar.Value=55;
                sliders[1].Bar.Value=39;
                desk.monitorDelay.Stop();
                desk.SyncHardware(true);
                Settle(desk);
                Checks.Check(b.Value==55 && layer.Shade==39 && ((SolidColorBrush)layer.Background).Color.A==99,"independent adjustable levels");
                layer.Update(new Profile(),Shape.Box,true);
                desk.ApplyShades();
                Checks.Check(layer.Shade==0,"softbox does not dim desktop");
                layer.Update(new Profile(),Shape.Frame,true);
                settings.English=true;
                desk.Build();
                desk.Snapshot("monitor-en",1.25);
                if (left!=right)
                {
                    click("Display 1");
                    Settle(desk);
                    Checks.Check(!settings.Hardware(keyA).Enabled && a.Writes==0 && b.Value==55,"inspecting peer does not retarget");
                    click("Display "+desk.screens.Length);
                    Settle(desk);
                }
                desk.Save();
                var saved=Settings.Read(path);
                Checks.Check(!saved.Hardware(keyA).Enabled && saved.Hardware(keyB).Enabled && saved.Hardware(keyB).Target==55 &&
                    saved.Hardware(keyB).Shade==39 && !saved.Hardware(new string('C',64)).Enabled,"save only opted-in device");
                b.Value=14;
                desk.SyncHardware(true);
                Settle(desk);
                Checks.Check(layer.Shade==0 && b.Value==14,"external change clears shade");
                desk.Snapshot("monitor-manual",1.25);
                desk.SetActive(false);
                Settle(desk);
                Checks.Check(!desk.monitorPoll.IsEnabled && b.Value==14,"stop polling after power off");
                b.Offline=true;
                desk.SyncHardware(true);
                Settle(desk);
                desk.Snapshot("monitor-unavailable",1);
                b.Offline=false;
                desk.active=true;
                desk.layers[right]=new Overlay(new System.Drawing.Rectangle(-32000,-32000,320,180));
                desk.SyncHardware(true);
                Settle(desk);
                Checks.Check(b.Value==55,"next session gets a new baseline");
            }
            finally { desk.Quit(); }
            Checks.Check(b.Value==14 && a.Writes==0 && Directory.GetFiles(directory,"brightness-*.txt").Length==0,
                "quit restores only the active monitor and clears recovery state");
            File.Delete(path);
            Directory.Delete(directory);
        }
    }
}
