using System;
using System.IO;
using System.Linq;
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
            loaded.PreviousLight=loaded.Copy();
            loaded.SetLight(100,6500,24,12);
            Check(loaded.Write(path) && Settings.Read(path).PreviousLight.Kelvin==5200,"recall settings across restarts");
            File.WriteAllText(path,"level=-50\nmode=7\nwidth=47895\nsoftness=40\nkelvin=99999999999999");
            var bad=Settings.Read(path);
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
                    layer.Position(new System.Drawing.Rectangle(area.Left+5,area.Top+5,260,150));
                    layer.Update(new Settings { Level=1, Exclude=true },Shape.Frame);
                    Idle();
                    Console.WriteLine("Capture exclusion accepted: "+layer.ExclusionActive);
                    layer.Update(new Settings { Level=1, Exclude=false },Shape.Frame);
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
                s.English=true;
                Build(); Snapshot("settings",1.5);
                options=false; Build(); Snapshot("panel",2);
                var previous=s.Copy();
                Boost();
                Checks.Check(s.IsMax && s.Level==100 && s.Kelvin==6500,"max");
                Boost();
                Checks.Check(s.Width==previous.Width && s.Level==previous.Level && s.Kelvin==previous.Kelvin,"restore");
                dials[1].Bar.Value=3200;
                Checks.Check(s.Kelvin==3200,"slider value change");
                Choose(Shape.Sides); Snapshot("warm",1.5);
                Choose(Shape.Box);
                if (screens.Length>1)
                {
                    Checks.Check(s.Display==screens[1].DeviceName && s.Mode==Shape.Box,"safe secondary");
                    Snapshot("box",1.5);
                    SelectDisplay(Settings.All);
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
