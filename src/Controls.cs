using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Softbeam
{
    internal static class UI
    {
        public const string Amber = "#FFC374", Text = "#F5F4F2", Sub = "#ACADB8", Dark = "#19191E";
        public static Color C(string code) { return (Color)ColorConverter.ConvertFromString(code); }
        public static SolidColorBrush B(string code)
        {
            var brush = new SolidColorBrush(C(code));
            brush.Freeze();
            return brush;
        }

        public static T At<T>(Panel parent,T child,double x,double y,double w,double h) where T:FrameworkElement
        {
            child.HorizontalAlignment = HorizontalAlignment.Left;
            child.VerticalAlignment = VerticalAlignment.Top;
            child.Margin = new Thickness(x,y,0,0);
            child.Width = w;
            child.Height = h;
            parent.Children.Add(child);
            return child;
        }

        public static TextBlock Label(string text, double size, string colour, bool strong)
        {
            var label = new TextBlock { Text=text, FontSize=size, TextTrimming=TextTrimming.CharacterEllipsis,
                VerticalAlignment=VerticalAlignment.Center, FontWeight=strong ? FontWeights.SemiBold : FontWeights.Normal };
            if (colour!=null) label.Foreground=B(colour);
            return label;
        }

        public static Border Box(string background, double radius)
        {
            return new Border { CornerRadius=new CornerRadius(radius), Background=B(background) };
        }

        public static void Tip(FrameworkElement element,string name,string text)
        {
            AutomationProperties.SetName(element,name);
            if (!String.IsNullOrWhiteSpace(text)) element.ToolTip = text;
            ToolTipService.SetInitialShowDelay(element,500);
            ToolTipService.SetShowDuration(element,8000);
            ToolTipService.SetShowOnDisabled(element,true);
        }

        public static Button Action(string name, string hint, Action fire)
        {
            var button = new Button { Content = name, Padding=new Thickness(0) };
            Tip(button,name,hint);
            button.Click += delegate { fire(); };
            return button;
        }

        public static CheckBox Check(string name,string hint,bool selected)
        {
            var box=new CheckBox { Content=name,IsChecked=selected };
            Tip(box,name,hint);
            return box;
        }

        public static FrameworkElement Icon(string data, double size,string colour)
        {
            var path = new Path { Data=Geometry.Parse(data), Stroke=B(colour), StrokeThickness=1.75,
                StrokeStartLineCap=PenLineCap.Round, StrokeEndLineCap=PenLineCap.Round,
                StrokeLineJoin=PenLineJoin.Round, Width=24,Height=24 };
            return new Viewbox { Width=size,Height=size,Child=path,VerticalAlignment=VerticalAlignment.Center };
        }

        public static StackPanel Pair(string icon,string caption,double iconSize,double size,string colour,bool vertical)
        {
            var group=new StackPanel { Orientation=vertical ? Orientation.Vertical:Orientation.Horizontal,
                HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center };
            group.Children.Add(Icon(icon,iconSize,colour));
            var text=Label(caption,size,colour,true);
            text.Margin=vertical ? new Thickness(0,4,0,0):new Thickness(7,0,0,0);
            text.HorizontalAlignment=HorizontalAlignment.Center;
            group.Children.Add(text);
            return group;
        }

        public const string Monitor = "M4,4 H20 Q22,4 22,6 V16 Q22,18 20,18 H4 Q2,18 2,16 V6 Q2,4 4,4 Z M12,18 V21 M8,21 H16";
        public const string Both = "M9,4 H22 V15 H18 M2,8 H16 V19 H2 Z M6,22 H12 M9,19 V22";
        public const string Power = "M12,2 V12 M6,5 A9,9 0 1 0 18,5";
        public const string SettingsIcon = "M3,6 H7 M11,6 H21 M3,12 H14 M18,12 H21 M3,18 H6 M10,18 H21 M7,6 A2,2 0 1 0 11,6 A2,2 0 1 0 7,6 M14,12 A2,2 0 1 0 18,12 A2,2 0 1 0 14,12 M6,18 A2,2 0 1 0 10,18 A2,2 0 1 0 6,18";
        public const string Reset = "M4,10 A8.5,8.5 0 1 1 5.5,17 M4,4 V10 H10";
        public const string Keyboard = "M3,5 H21 Q23,5 23,7 V17 Q23,19 21,19 H3 Q1,19 1,17 V7 Q1,5 3,5 Z M5,9 H5.2 M9.5,9 H9.7 M14,9 H14.2 M18.5,9 H18.7 M5,12 H5.2 M9.5,12 H9.7 M14,12 H14.2 M18.5,12 H18.7 M8,15.5 H16";
        public const string Flash = "M13.5,2 L4,14 H11 L10,22 L20,9 H13 Z";
        public static readonly string[] Modes = {
            "M2,4 H22 V20 H2 Z M5.5,7.5 H18.5 V16.5 H5.5 Z",
            "M2,4 H22 V20 H2 Z M2,8 H22 M6,12 V13 M12,12 V15 M18,12 V13",
            "M2,4 H22 V20 H2 Z M6,4 V20 M18,4 V20",
            "M2,4 H22 V20 H2 Z M3,10 L9,4 M3,16 L15,4 M5,20 L21,4 M11,20 L22,9 M17,20 L22,15"
        };
        public static readonly string[] Sliders = {
            "M7.5,12 A4.5,4.5 0 1 0 16.5,12 A4.5,4.5 0 1 0 7.5,12 M12,1 V3.5 M12,20.5 V23 M1,12 H3.5 M20.5,12 H23 M4,4 L6,6 M18,18 L20,20 M4,20 L6,18 M18,6 L20,4",
            "M9,14 V5 A3,3 0 0 1 15,5 V14 A5,5 0 1 1 9,14 Z M12,9 V18 M18.5,5 H21 M18.5,9 H20",
            "M2,4 V20 M22,4 V20 M5,12 H19 M9,8 L5,12 L9,16 M15,8 L19,12 L15,16",
            "M12,2 C10,6 5,11 5,15 A7,7 0 0 0 19,15 C19,11 14,6 12,2 Z M8.5,15 Q8.5,18.5 12,18.5",
            "M3,3 L9,20 L12,13 L19,10 Z M12,13 L20,21"
        };
    }

    internal sealed class Dial : Grid
    {
        readonly TextBlock number;
        internal readonly Slider Bar;
        readonly int index;
        public Dial(int kind,string title,string hint,int min,int max,int step,Action<int> change)
        {
            index=kind;
            UI.At(this,UI.Icon(UI.Sliders[kind],18,UI.Sub),0,1,18,18);
            UI.At(this,UI.Label(title,14,UI.Text,true),26,0,250,22);
            number=UI.At(this,UI.Label("",14,UI.Text,true),290,0,120,22);
            number.TextAlignment=TextAlignment.Right;
            Bar=UI.At(this,new Slider { Minimum=min,Maximum=max,TickFrequency=step,SmallChange=step,
                LargeChange=step*5 },0,24,412,28);
            UI.Tip(Bar,title,hint);
            Bar.ValueChanged += delegate { change((int)Math.Round(Bar.Value)); };
            Bar.PreviewMouseWheel += delegate(object sender,MouseWheelEventArgs e) {
                Bar.Value += step*Math.Sign(e.Delta);
                e.Handled=true;
            };
        }

        public void Set(int value,bool enabled,string range=null)
        {
            IsEnabled=enabled;
            Bar.Value=value;
            number.Text=enabled ? (range ?? value.ToString())+(index==1 ? " K":index==4 ? " px":" %"):"—";
            number.Foreground=UI.B(enabled ? UI.Text:UI.Sub);
            var brush=new LinearGradientBrush { StartPoint=new Point(0,0), EndPoint=new Point(1,0) };
            if (index==1)
            {
                for (int k=2500; k<=8500; k+=500)
                    brush.GradientStops.Add(new GradientStop(Light.Tint(k),(k-2500)/6000.0));
            }
            else
            {
                double t=(value-Bar.Minimum)/(Bar.Maximum-Bar.Minimum);
                brush.GradientStops.Add(new GradientStop(UI.C("#FFAA65"),0));
                brush.GradientStops.Add(new GradientStop(UI.C("#FFCF88"),t));
                brush.GradientStops.Add(new GradientStop(UI.C("#3B3B44"),t));
                brush.GradientStops.Add(new GradientStop(UI.C("#3B3B44"),1));
            }
            brush.Freeze();
            Bar.Background=brush;
        }
    }
}
