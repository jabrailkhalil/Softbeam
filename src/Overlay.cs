using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Screen = System.Windows.Forms.Screen;

namespace Softbeam
{
    internal static class Native
    {
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80,
            WS_EX_NOACTIVATE = 0x08000000, WS_EX_LAYERED = 0x80000;
        public static readonly IntPtr Topmost = new IntPtr(-1);
        public const uint NoActivate = 0x10, NoSize = 1, NoMove = 2;

        [DllImport("user32.dll", EntryPoint="GetWindowLongW")]
        public static extern int GetWindowLong(IntPtr hwnd,int index);
        [DllImport("user32.dll", EntryPoint="SetWindowLongW", SetLastError=true)]
        public static extern int SetWindowLong(IntPtr hwnd,int index,int value);
        [DllImport("user32.dll", SetLastError=true)]
        public static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
        [DllImport("user32.dll", SetLastError=true)]
        public static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
        [DllImport("user32.dll")]
        public static extern bool UnregisterHotKey(IntPtr hwnd,int id);
        [DllImport("user32.dll")]
        public static extern bool SetWindowDisplayAffinity(IntPtr hwnd,uint affinity);
        [DllImport("user32.dll")]
        public static extern uint GetDpiForWindow(IntPtr hwnd);
        [DllImport("shcore.dll")]
        public static extern int GetDpiForMonitor(IntPtr monitor,int kind,out uint dx,out uint dy);
        [DllImport("user32.dll")]
        public static extern IntPtr MonitorFromPoint(System.Drawing.Point p, uint flags);
        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hwnd,out Bounds rect);
        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out System.Drawing.Point p);
        [StructLayout(LayoutKind.Sequential)]
        public struct Bounds { public int Left, Top, Right, Bottom; }
        public static double Scale(Screen screen)
        {
            uint x,y;
            if (GetDpiForMonitor(MonitorFromPoint(screen.Bounds.Location,2),0,out x,out y) != 0 || x == 0) return 1;
            return x/96.0;
        }
    }

    internal sealed class LightSurface : FrameworkElement
    {
        internal Profile State;
        internal Shape Mode;
        readonly RadialGradientBrush clear = new RadialGradientBrush {
            MappingMode=BrushMappingMode.Absolute, SpreadMethod=GradientSpreadMethod.Pad,
            GradientStops=new GradientStopCollection {
                new GradientStop(Colors.Transparent,0),
                new GradientStop(Colors.Transparent,0.65),
                new GradientStop(Colors.White,1)
            }
        };
        internal void Pointer(Point? position)
        {
            if (position==null || State==null || !State.Follow)
            {
                if (OpacityMask!=null) OpacityMask=null;
                return;
            }
            Point p=position.Value;
            double r=State.Radius, w=ActualWidth, h=ActualHeight;
            double reach=Math.Min(w,h)*State.Width/100.0+r+1;
            double x=Math.Min(p.X,w-p.X), y=Math.Min(p.Y,h-p.Y);
            // Nothing needs repainting when the pointer is in the clear centre.
            if (x < -r || y < -r || (Mode==Shape.Frame && Math.Min(x,y)>reach) ||
                (Mode==Shape.Top && p.Y>reach) || (Mode==Shape.Sides && x>reach))
            {
                if (OpacityMask!=null) OpacityMask=null;
                return;
            }
            if (OpacityMask==clear && clear.Center==p && clear.RadiusX==r) return;
            clear.RadiusX=clear.RadiusY=r;
            clear.Center=clear.GradientOrigin=p;
            if (OpacityMask==null) OpacityMask=clear;
        }
        public LightSurface() { RenderOptions.SetEdgeMode(this, EdgeMode.Aliased); }
        protected override void OnRender(DrawingContext dc)
        {
            if (State != null) Light.Draw(dc,ActualWidth,ActualHeight,State,Mode);
        }
    }

    internal sealed class Overlay : Window
    {
        readonly LightSurface surface = new LightSurface();
        internal readonly IntPtr Handle;
        internal int Shade { get; private set; }
        internal void DimDesktop(int percent)
        {
            if (percent==Shade) return;
            Shade=percent;
            // The pointer mask only cuts through the light, not the dim desktop beneath it.
            Background=percent==0 ? Brushes.Transparent:
                new SolidColorBrush(Color.FromArgb((byte)Math.Round(255.0*percent/100),0,0,0));
        }
        internal System.Drawing.Rectangle Area { get; private set; }
        bool? excluded;
        public bool ExclusionActive { get; private set; }

        public Overlay(System.Drawing.Rectangle area)
        {
            Title = "Softbeam • Light";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Focusable = false;
            IsHitTestVisible = false;
            Topmost = true;
            SizeToContent = SizeToContent.Manual;
            Width = Height = 1;
            Content = surface;

            Handle = new WindowInteropHelper(this).EnsureHandle();
            int ex = Native.GetWindowLong(Handle,Native.GWL_EXSTYLE);
            int flags = Native.WS_EX_TOOLWINDOW | Native.WS_EX_LAYERED |
                Native.WS_EX_TRANSPARENT | Native.WS_EX_NOACTIVATE;
            Native.SetWindowLong(Handle, Native.GWL_EXSTYLE, ex | flags);
            HwndSource.FromHwnd(Handle).AddHook(Filter);
            if ((Native.GetWindowLong(Handle,Native.GWL_EXSTYLE) & flags) != flags)
                throw new InvalidOperationException("Windows could not create a click-through layer.");
            Show();
            Position(area);
        }

        public void Position(System.Drawing.Rectangle area)
        {
            Area=area;
            // Moving onto a different DPI display can trigger synchronous WM_DPICHANGED.
            // Re-apply the physical bounds if Windows picked a different suggested size.
            for (int attempt=0; attempt<2; ++attempt)
            {
                Native.SetWindowPos(Handle, Native.Topmost, area.Left,area.Top,area.Width,area.Height, Native.NoActivate);
                Native.Bounds r;
                if (Native.GetWindowRect(Handle,out r) && r.Left==area.Left && r.Top==area.Top &&
                    r.Right==area.Right && r.Bottom==area.Bottom) break;
            }
        }

        internal void Follow(System.Drawing.Point? cursor)
        {
            if (!cursor.HasValue) { surface.Pointer(null); return; }
            var p=cursor.Value;
            var dpi=VisualTreeHelper.GetDpi(surface);
            surface.Pointer(new Point((p.X-Area.Left)/dpi.DpiScaleX,(p.Y-Area.Top)/dpi.DpiScaleY));
        }

        public void Update(Profile s, Shape mode, bool exclude)
        {
            if (excluded != exclude)
            {
                bool supported = Environment.OSVersion.Version.Build >= 19041;
                ExclusionActive = supported && Native.SetWindowDisplayAffinity(Handle,exclude ? 0x11u : 0u) && exclude;
                excluded = exclude;
            }
            surface.State = s;
            surface.Mode = mode;
            surface.InvalidateVisual();
        }

        static IntPtr Filter(IntPtr window,int message,IntPtr w,IntPtr l,ref bool handled)
        {
            if (message==0x84) { handled=true; return new IntPtr(-1); } // HTTRANSPARENT
            if (message==0x21) { handled=true; return new IntPtr(3); }  // MA_NOACTIVATE
            return IntPtr.Zero;
        }
    }
}
