using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Windows.Controls;
using Screen=System.Windows.Forms.Screen;

namespace Softbeam
{
    internal static class Checks
    {
        [DllImport("user32.dll")]
        static extern IntPtr WindowFromPoint(System.Drawing.Point p);

        static int assertions;
        public static void Check(bool value,string label)
        {
            if (!value) throw new Exception("Failed: "+label);
            assertions++;
        }

        public static void Idle()
        {
            Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
        }
        public static void Write(BitmapSource image,string name)
        {
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using (var stream=File.Create("obj/"+name+".png")) encoder.Save(stream);
        }
        public static BitmapSource Render(Visual visual,double w,double h,double zoom)
        {
            var bitmap=new RenderTargetBitmap((int)Math.Round(w*zoom),(int)Math.Round(h*zoom),96*zoom,96*zoom,PixelFormats.Pbgra32);
            bitmap.Render(visual);
            return bitmap;
        }
        static int Alpha(BitmapSource image,int x,int y)
        {
            var pixel=new byte[4];
            image.CopyPixels(new Int32Rect(x,y,1,1),pixel,4,0);
            return pixel[3];
        }
        static void Profile()
        {
            string path=Path.GetFullPath("obj/sample.ini");
            var s=new Settings { Display=Settings.All,Mode=Shape.Sides,Keys=false,English=true };
            s.SetLight(61,5200,18,64);
            Check(s.Write(path) && s.Write(path),"settings replacement");
            var loaded=Settings.Read(path);
            Check(loaded.Level==61 && loaded.Kelvin==5200 && loaded.Width==18 && loaded.Softness==64,"persist light");
            Check(!loaded.Keys && loaded.English && loaded.Mode==Shape.Sides && loaded.Display==Settings.All,"persist options");
            Check(loaded.ClearTaskbar && loaded.Follow && loaded.Reminders && loaded.Radius==110,"new defaults");
            loaded.ClearTaskbar=false; loaded.Follow=false; loaded.Radius=150;
            loaded.Skipped="v1.10.0"; loaded.NextCheck=DateTime.UtcNow.AddDays(1); loaded.Reminders=false;
            Check(loaded.Write(path),"save reminder and pointer");
            var saved=Settings.Read(path);
            Check(!saved.ClearTaskbar && !saved.Follow && saved.Radius==150,"persist pointer");
            Check(!saved.Reminders && saved.Skipped==loaded.Skipped && saved.NextCheck==loaded.NextCheck,"persist reminder");
            loaded.PreviousLight=loaded.Copy();
            loaded.SetLight(100,6500,24,12);
            Check(loaded.Write(path) && Settings.Read(path).PreviousLight.Kelvin==5200,"recall settings across restarts");
            File.WriteAllText(path,"level=-50\nmode=7\nwidth=47895\nsoftness=40\nkelvin=99999999999999");
            var bad=Settings.Read(path);
            Check(bad.Follow && bad.ClearTaskbar && bad.Reminders,"upgrade without new keys");
            Check(bad.Level==1 && bad.Mode==Shape.Frame && bad.Width==36 && bad.Softness==40 && bad.Kelvin==5600,"invalid values");
            File.Delete(path);
            s.Mode=Shape.Box;
            Check(s.OnScreen("left",false)==Shape.Box && s.OnScreen("main",true)==Shape.Frame,"studio protects primary");
            s.Display="right";
            Check(s.OnScreen("left",false)==null && s.OnScreen("right",false)==Shape.Box,"one monitor");
            s.Validate(new []{ Screen.PrimaryScreen });
            Check(s.Mode==Shape.Frame && s.Display==Screen.PrimaryScreen.DeviceName,"single screen safe fallback");
            Check(Light.Tint(6500)==Colors.White && Light.Tint(2500).B<100 && Light.Tint(8500).R<220,"temperature");
        }
        static void Pixels()
        {
            foreach (Shape mode in Enum.GetValues(typeof(Shape)))
            {
                var s=new Settings();
                s.SetLight(100,6500,24,12);
                var light=new LightSurface { State=s,Mode=mode };
                light.Measure(new Size(640,360));
                light.Arrange(new Rect(0,0,640,360));
                light.UpdateLayout();
                var image=Render(light,640,360,1);
                Write(image,"light-"+mode);
                Check(Alpha(image,320,180)==(mode==Shape.Box ? 255:0),"clear middle "+mode);
                Check(Alpha(image,320,10)==(mode==Shape.Sides ? 0:255),"top "+mode);
                Check(Alpha(image,620,180)==(mode==Shape.Top ? 0:255),"side "+mode);
                Check(Alpha(image,320,330)==(mode==Shape.Box || mode==Shape.Frame ? 255:0),"bottom "+mode);
                if (mode==Shape.Frame)
                {
                    for (int i=0;i<73;i++) Check(Alpha(image,i,i)==255,"corner "+i);
                    Check(Alpha(image,320,75)>Alpha(image,320,81) && Alpha(image,320,81)>Alpha(image,320,86),"inward fade");
                    for (int i=0; i<86; ++i)
                    {
                        int left=Alpha(image,i,180);
                        Check(Math.Abs(left-Alpha(image,639-i,180))<=2,"symmetry across width "+i);
                        Check(Math.Abs(left-Alpha(image,320,i))<=2,"top matches left "+i);
                        Check(Math.Abs(left-Alpha(image,320,359-i))<=2,"bottom matches left "+i);
                    }
                    var memory=new byte[640*360*4];
                    image.CopyPixels(memory,640*4,0);
                    double sum=0;
                    for (int i=3;i<memory.Length;i+=4) sum+=memory[i]/255.0;
                    Console.WriteLine("Max frame, 16:9 / equivalent white area: "+(100*sum/640/360).ToString("F2")+"%");
                }
            }
        }

        static void Updates()
        {
            const string sample="{\"tag_name\":\"v1.10.0\",\"draft\":false,\"prerelease\":false,\"assets\":[{\"name\":\"Softbeam.exe\",\"state\":\"uploaded\"}]}";
            var next=Releases.Decode(sample);
            var prefs=new Settings();
            Check(next==new Version("1.10.0") && Releases.Show(next,prefs,false),"compare numeric versions");
            Check(!Releases.Show(Releases.Current,prefs,true),"no repeat");
            Check(!Releases.Show(new Version("0.9.9"),prefs,false),"no downgrade");
            foreach (string invalid in new[]{"v1","v1.2.3-beta","v1.2.3/evil","v1.2.3\n","v1.2.3.4","v01.1.1","v1.0.0?","","v-1.0.1"})
                Check(Releases.Decode(sample.Replace("v1.10.0",invalid.Replace("\n","\\n")))==null,"reject "+invalid);
            foreach (string field in new[]{"draft","prerelease"})
                Check(Releases.Decode(sample.Replace(field+"\":false",field+"\":true"))==null,"stable only "+field);
            Check(Releases.Decode(sample.Replace("uploaded","empty"))==null,"unfinished upload");
            Check(Releases.Decode(sample.Replace("Softbeam.exe","thirdparty.exe"))==null,"only our executable");
            Check(Releases.Url(next)=="https://github.com/jabrailkhalil/Softbeam/releases/download/v1.10.0/Softbeam.exe","fixed origin");
            prefs.Skipped="v1.10.0";
            Check(!Releases.Show(next,prefs,false) && Releases.Show(next,prefs,true),"manual overrides skip");
            Check(Releases.Show(new Version("1.10.1"),prefs,false),"unskip newer");
            prefs.Reminders=false;
            Check(!Releases.Show(new Version("2.0.0"),prefs,false) && Releases.Show(next,prefs,true),"manual only");
            if (Environment.GetEnvironmentVariable("SOFTBEAM_CHECK_LIVE")=="1") {
                var latest=Releases.Latest().GetAwaiter().GetResult();
                Check(latest!=null,"real GitHub response");
                Console.WriteLine("GitHub latest: "+latest);
            }
        }

        static void Pointer()
        {
            var settings=new Settings { Level=100,Width=24,Softness=0,Radius=100 };
            foreach (Shape mode in Enum.GetValues(typeof(Shape)))
            {
                var surface=new LightSurface { State=settings,Mode=mode };
                surface.Measure(new Size(640,360));
                surface.Arrange(new Rect(0,0,640,360));
                int x=mode==Shape.Sides ? 10:320;
                int y=mode==Shape.Sides ? 180:10;
                surface.Pointer(new Point(x,y));
                foreach (double scale in new[]{1.0,1.25,1.5,2.0}) {
                    var image=Render(surface,640,360,scale);
                    Func<int,int> pick=offset=>Alpha(image,(int)((x+(mode==Shape.Sides ? 0:offset))*scale),
                        (int)((y+(mode==Shape.Sides ? offset:0))*scale));
                    Check(pick(0)==0 && pick(61)==0,"clear core "+mode+scale);
                    Check(pick(80)>50 && pick(80)<200 && pick(101)==255,"soft edge "+mode+scale);
                    if (mode==Shape.Frame && scale==1) Write(image,"pointer");
                }
                surface.Pointer(new Point(1,1));
                Check(Alpha(Render(surface,640,360,1),0,0)==0,"visible corner");
                surface.Pointer(null);
                Check(Alpha(Render(surface,640,360,1),x,y)==255,"restore light");
                settings.Follow=false;
                surface.Pointer(new Point(x,y));
                Check(surface.OpacityMask==null,"disabled");
                settings.Follow=true;
            }
        }

        static void NativeLayers()
        {
            foreach (var screen in Settings.Monitors())
            {
                var area=screen.Bounds;
                Console.WriteLine(screen.DeviceName+" "+area+" DPI "+Native.Scale(screen)*96);
                // No light is drawn while the native full-size bounds are verified.
                var layer=new Overlay(area);
                try
                {
                    Idle();
                    Native.Bounds bounds;
                    Native.GetWindowRect(layer.Handle,out bounds);
                    int flags=Native.GetWindowLong(layer.Handle,Native.GWL_EXSTYLE);
                    int pass=Native.WS_EX_NOACTIVATE | Native.WS_EX_TRANSPARENT | Native.WS_EX_LAYERED | Native.WS_EX_TOOLWINDOW;
                    Check((flags & pass)==pass,"native styles");
                    Console.WriteLine("Native bounds: "+bounds.Left+","+bounds.Top+" -> "+bounds.Right+","+bounds.Bottom+
                        " logical "+layer.ActualWidth+"x"+layer.ActualHeight);
                    Check(bounds.Left==area.Left && bounds.Top==area.Top && bounds.Right==area.Right && bounds.Bottom==area.Bottom,"physical monitor bounds");
                    Check(Math.Abs(layer.ActualWidth*Native.GetDpiForWindow(layer.Handle)/96-area.Width)<2,"WPF surface width");
                    layer.Position(screen.WorkingArea);
                    Idle();
                    Native.GetWindowRect(layer.Handle,out bounds);
                    var work=screen.WorkingArea;
                    Console.WriteLine("Work area "+work);
                    Check(bounds.Left==work.Left && bounds.Top==work.Top && bounds.Right==work.Right && bounds.Bottom==work.Bottom,"taskbar clear");
                    layer.Position(new System.Drawing.Rectangle(area.Left+5,area.Top+5,260,150));
                    layer.Update(new Profile { Level=1 },Shape.Frame,true);
                    Idle();
                    layer.Follow(new System.Drawing.Point(area.Left+30,area.Top+10));
                    var brush=((LightSurface)layer.Content).OpacityMask as RadialGradientBrush;
                    Check(brush!=null && Math.Abs(brush.Center.X*Native.Scale(screen)-25)<1,"cursor from physical coordinates");
                    Idle();
                    Check(WindowFromPoint(new System.Drawing.Point(area.Left+30,area.Top+10))!=layer.Handle,"through clear area");
                    layer.Follow(new System.Drawing.Point(area.Left-500,area.Top));
                    Check(((LightSurface)layer.Content).OpacityMask==null,"monitor exit");
                    Idle();
                    Check(WindowFromPoint(new System.Drawing.Point(area.Left+30,area.Top+10))!=layer.Handle,"through light strip");
                    Console.WriteLine("Capture exclusion accepted: "+layer.ExclusionActive);
                    layer.Update(new Profile { Level=1 },Shape.Frame,false);
                    Check(!layer.ExclusionActive,"capture enabled again");
                }
                finally {layer.Close();}
            }
        }

        [STAThread]
        public static int Main()
        {
            try
            {
                var app=Program.Init();
                app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
                Profile();
                Updates();
                Pointer();
                Pixels();
                NativeLayers();
                var desk=new Desk(new Settings { English=false }) { ShowActivated=false };
                try { desk.TestControls(); }
                finally { desk.Close(); }
                Console.WriteLine("OK / "+assertions+" checks");
                app.Shutdown();
                return 0;
            }
            catch(Exception e) { Console.Error.WriteLine(e); return 1; }
        }
    }

    internal sealed partial class Desk
    {
        void Snapshot(string name,double scale)
        {
            frame.Measure(new Size(W,H));
            frame.Arrange(new Rect(0,0,W,H));
            frame.UpdateLayout();
            var image=Checks.Render(frame,W,H,scale);
            Checks.Write(image,name);
            Inspect(root);
        }
        void Inspect(DependencyObject parent)
        {
            for (int i=0;i<VisualTreeHelper.GetChildrenCount(parent);++i)
            {
                var child=VisualTreeHelper.GetChild(parent,i);
                var text=child as TextBlock;
                if (text!=null && text.IsMeasureValid && text.TextWrapping==TextWrapping.NoWrap)
                {
                    double width=text.ActualWidth;
                    Checks.Check(width>0 || text.Text=="","layout "+text.Text);
                    var sample=new TextBlock { Text=text.Text, FontFamily=text.FontFamily, FontWeight=text.FontWeight,
                        FontSize=text.FontSize, FontStyle=text.FontStyle, FontStretch=text.FontStretch };
                    sample.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
                    Checks.Check(sample.DesiredSize.Width<=width+2.0,"truncated "+text.Text+" ("+width+")");
                }
                Inspect(child);
            }
        }
        internal void TestControls()
        {
            // The test window isn't brought to the foreground. Render its own WPF tree only.
            new WindowInteropHelper(this).EnsureHandle();
            Console.WriteLine("Global shortcuts: "+String.Join(", ",registered));
            try
            {
                Snapshot("panel-ru",2);
                Snapshot("panel-125",1.25);
                Snapshot("panel-150",1.5);
                Snapshot("panel-100",1.0);
                s.SetLight(1,2500,2,0); Paint(); Snapshot("minimum",1.5);
                s.SetLight(100,8500,36,100); Paint(); Snapshot("maximum",1.5);
                s.SetLight(92,5600,16,35); Paint();
                options=true; Build(); Snapshot("settings-ru",1.5);
                var radius=root.Children.OfType<Dial>().Single();
                radius.Bar.Value=145;
                Checks.Check(Current.Radius==145,"set radius with slider");
                radius.Bar.Value=110;
                var toggle=root.Children.OfType<Button>().Single(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="Просвет вокруг курсора");
                toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Checks.Check(!Current.Follow && !root.Children.OfType<Dial>().Single().IsEnabled,"turn pointer opening off");
                Snapshot("pointer-off",1.25);
                s.Modify(screens,p=>p.Follow=true);
                var original=Current.Copy();
                var originalDisplay=s.Display;
                s.Display=screens.Length>1 ? Settings.All:screens[0].DeviceName;
                s.Modify(screens,p=>p.SetLight(1,5600,5,50));
                Build();
                SetActive(true);
                Checks.Idle();
                Checks.Check(pointerTimer.IsEnabled && layers.Count==screens.Length,"start cursor timer");
                foreach (var scr in screens) Checks.Check(layers[scr.DeviceName].Area==scr.WorkingArea,"use work area");
                var taskbar=root.Children.OfType<Button>().Single(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="Не закрывать панель задач");
                taskbar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Checks.Idle();
                foreach (var scr in screens) Checks.Check(layers[scr.DeviceName].Area==scr.Bounds,"opt into full display");
                SetActive(false);
                Checks.Check(!pointerTimer.IsEnabled && layers.Count==0,"stop cursor timer");
                if (screens.Length>1)
                {
                    string first=screens[0].DeviceName, second=screens[1].DeviceName;
                    SelectTarget(first);
                    s.Modify(screens,p=>{p.ClearTaskbar=true; p.Radius=85;p.Mode=Shape.Sides;});
                    SelectTarget(second);
                    s.Modify(screens,p=>{p.Follow=false;p.Mode=Shape.Top;});
                    SetActive(true);
                    Checks.Idle();
                    Checks.Check(layers[first].Area==screens[0].WorkingArea && layers[second].Area==screens[1].Bounds,"different live work areas");
                    Checks.Check(((LightSurface)layers[first].Content).Mode==Shape.Sides &&
                        ((LightSurface)layers[second].Content).Mode==Shape.Top,"different live shapes");
                    var secondLayer=layers[second];
                    var firstLayer=layers[first];
                    SelectTarget(first);
                    Checks.Check(active && layers[first]==firstLayer && layers[second]==secondLayer,"re-target without closing either layer");
                    SetActive(false);
                    options=false;
                    Build();
                    dials[0].Bar.Value=34; dials[1].Bar.Value=3500;
                    dials[2].Bar.Value=11; dials[3].Bar.Value=75;
                    SelectTarget(second);
                    dials[0].Bar.Value=87; dials[1].Bar.Value=7200;
                    dials[2].Bar.Value=22; dials[3].Bar.Value=15;
                    Checks.Check(s.For(first).Level==34 && s.For(first).Kelvin==3500 && s.For(first).Width==11 && s.For(first).Softness==75,"independent sliders");
                    Checks.Check(s.For(second).Level==87 && s.For(second).Kelvin==7200 && s.For(second).Width==22 && s.For(second).Softness==15,"secondary sliders");
                    Snapshot("two-ru",1.5);
                    s.English=true;
                    Build(); Snapshot("two-en",1.5);
                    s.English=false;
                    SelectTarget(first);
                    Choose(Shape.Box);
                    Checks.Check(Current.Mode==Shape.Sides && !modes[3].IsEnabled,"keep primary available");
                    SelectTarget(Settings.All);
                    Snapshot("mixed-ru",1.5);
                    dials[2].Bar.Value=24;
                    Checks.Check(s.For(first).Width==24 && s.For(second).Width==24 && s.For(second).Kelvin==7200 &&
                        s.For(first).Kelvin==3500 && s.For(second).Mode==Shape.Top && s.For(first).Mode==Shape.Sides,"joint changes keep other controls");
                    Boost();
                    Checks.Check(Targets.All(p=>p.IsMax),"boost both");
                    Boost();
                    Checks.Check(s.For(first).Level==34 && s.For(second).Level==87,"restore independently");
                    options=true; Build(); Snapshot("mixed-settings",1.25);
                    SelectTarget(second);
                    Snapshot("two-settings",1.5);
                    string path=Path.GetFullPath("obj/dual-test.ini");
                    Checks.Check(s.Write(path),"write dual profiles");
                    var saved=Settings.Read(path);
                    Checks.Check(saved.Edit==second && saved.Display==Settings.All &&
                        saved.For(first).Kelvin==3500 && saved.For(second).Kelvin==7200 && saved.For(first).ClearTaskbar &&
                        !saved.For(second).ClearTaskbar && saved.For(first).Radius==85 && !saved.For(second).Follow,"recover dual profiles");
                    saved.Validate(new[]{screens[0]});
                    Checks.Check(saved.Target==first && saved.For(second).Level==87,"retain detached profile");
                    SelectDisplay(first);
                    Checks.Check(Current.Level==34 && Current.Mode==Shape.Sides,"recall solo");
                    SelectDisplay(Settings.All);
                    Checks.Check(Current.Level==87 && Current.Mode==Shape.Top,"recall edit selection");
                    SelectTarget(Settings.All);
                    s.Modify(screens,p=>{p.Follow=true;p.Mode=Shape.Frame;p.Radius=110;});
                }
                s.Modify(screens,p=>{p.ClearTaskbar=true;p.SetLight(original.Level,original.Kelvin,original.Width,original.Softness);});
                s.Display=originalDisplay;
                section=1; Build(); Snapshot("keys-ru",1.25);
                section=2; Build(); Snapshot("update-idle",1);
                available=new Version("1.10.0"); Build(); Snapshot("updates-ru",1.5);
                Later(true);
                Checks.Check(s.Skipped=="v1.10.0" && available==null && s.NextCheck>DateTime.UtcNow.AddHours(23),"skip action");
                s.English=true;
                available=new Version("1.10.0"); Build(); Snapshot("updates-en",1.25);
                options=false; Build(); Snapshot("badge",1.0);
                options=true; Later(false);
                Checks.Check(s.Skipped=="" && s.NextCheck>DateTime.UtcNow.AddHours(23),"later action");
                section=0;
                Build(); Snapshot("settings",1.5);
                options=false; Build(); Snapshot("panel",2);
                var previous=Current.Copy();
                Boost();
                Checks.Check(Current.IsMax && Current.Level==100 && Current.Kelvin==6500,"max");
                Boost();
                Checks.Check(Current.Width==previous.Width && Current.Level==previous.Level && Current.Kelvin==previous.Kelvin,"restore");
                dials[1].Bar.Value=3200;
                Checks.Check(Current.Kelvin==3200,"slider value change");
                Choose(Shape.Sides); Snapshot("warm",1.5);
                Choose(Shape.Box);
                if (screens.Length>1)
                {
                    Checks.Check(s.Display==screens[1].DeviceName && Current.Mode==Shape.Box,"safe secondary");
                    Snapshot("box",1.5);
                    SelectDisplay(Settings.All);
                    Choose(Shape.Box);
                    Boost();
                    active=true; Paint(); Snapshot("studio",2);
                    active=false;
                }
                s.English=false;
                s.Keys=false; RegisterKeys();
                Build(); Snapshot("no-keys",1.5);
                Checks.Check(!registered.Any(x=>x),"release hotkeys");
                screens=new []{Screen.PrimaryScreen}; s.Validate(screens); Build();
                Snapshot("one-screen",1.25);
                Checks.Check(!modes[3].IsEnabled && s.Mode==Shape.Frame,"one-screen safeguards");
            }
            finally { dirty=false; saveTimer.Stop(); }
        }
    }
}
