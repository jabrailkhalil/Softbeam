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
        internal Settings State;
        internal Shape Mode;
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

        public void Update(Settings s, Shape mode)
        {
            if (excluded != s.Exclude)
            {
                bool supported = Environment.OSVersion.Version.Build >= 19041;
                ExclusionActive = supported && Native.SetWindowDisplayAffinity(Handle,s.Exclude ? 0x11u : 0u) && s.Exclude;
                excluded = s.Exclude;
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
