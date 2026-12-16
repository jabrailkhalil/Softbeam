using System;
using System.Windows;
using System.Windows.Media;

namespace Softbeam
{
    // All artwork is drawn in logical pixels, including the little landscape.
    internal sealed class Preview : FrameworkElement
    {
        public Settings State;
        public bool Active;

        static Color C(string code) { return (Color)ColorConverter.ConvertFromString(code); }
        static Brush B(string code) { return new SolidColorBrush(C(code)); }
        static Brush Glow(Color c, byte alpha)
        {
            return new RadialGradientBrush(Color.FromArgb(alpha,c.R,c.G,c.B),Color.FromArgb(0,c.R,c.G,c.B));
        }
        internal static void Landscape(DrawingContext dc, double w, double h)
        {
            dc.PushTransform(new ScaleTransform(w/180,h/100));
            var sky = new LinearGradientBrush(C("#272B52"), C("#FFBE7F"), 90);
            sky.GradientStops.Add(new GradientStop(C("#84567B"),0.36));
            sky.GradientStops.Add(new GradientStop(C("#E38A72"),0.56));
            dc.DrawRectangle(sky,null,new Rect(0,0,180,100));
            for (int i=0; i<26; ++i)
                dc.DrawEllipse(B("#A6FFF8E3"),null,new Point((i*73+11)%179, (i*i*3+13)%39),0.60,0.60);
            dc.DrawEllipse(Glow(C("#FFAC59"),230),null,new Point(103,56),54,41);
            dc.DrawEllipse(B("#FFF4BB"),null,new Point(103,54),13,13);
            dc.DrawGeometry(B("#916078"),null,Geometry.Parse("M0,60 L25,48 46,58 67,51 87,63 106,63 131,52 156,42 180,58 180,100 0,100Z"));
            dc.DrawGeometry(B("#5D476A"),null,Geometry.Parse("M0,38 L26,50 34,55 44,54 76,70 103,66 137,52 151,55 180,42 180,100 0,100Z"));
            dc.DrawGeometry(B("#393759"),null,Geometry.Parse("M0,49 L16,54 30,62 41,63 83,75 107,70 144,59 153,61 180,49 180,100 0,100Z"));
            dc.DrawGeometry(B("#22253F"),null,Geometry.Parse("M0,53 Q25,60 40,68 L78,78 105,75 133,69 145,67 180,54 180,100 0,100Z"));
            dc.DrawGeometry(B("#151829"),null,Geometry.Parse("M0,88 Q93,90 136,75 L152,72 180,65 180,100 0,100Z"));
            dc.Pop();
        }

        void Monitor(DrawingContext dc, double x,double y,double w,Shape mode)
        {
            double h = w*9.0/16.0;
            dc.PushTransform(new TranslateTransform(x,y));
            dc.DrawEllipse(B("#4A000000"),null,new Point(w/2,h+17),w*0.32,3.8);
            dc.DrawRectangle(new LinearGradientBrush(C("#121117"),C("#656068"),90),null,new Rect(w*0.445,h,w*0.11,15));
            dc.DrawRoundedRectangle(new LinearGradientBrush(C("#888188"),C("#383539"),90), null,new Rect(w*0.34,h+14,w*0.32,3.5),2,2);
            dc.DrawRoundedRectangle(B("#19181D"),new Pen(B("#88FAF0E7"),0.9),new Rect(-4,-4,w+8,h+8),7,7);
            dc.PushClip(new RectangleGeometry(new Rect(0,0,w,h),3.0,3.0));
            Landscape(dc,w,h);
            var sheet=new DrawingGroup();
            RenderOptions.SetEdgeMode(sheet,EdgeMode.Aliased);
            using (var strokes=sheet.Open()) Light.Draw(strokes,w,h,State,mode);
            dc.DrawDrawing(sheet);
            dc.Pop();
            dc.Pop();
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (State == null) return;
            double w = ActualWidth,h = ActualHeight;
            var bounds = new Rect(0,0,w,h);
            var ambient = Light.Tint(State.Kelvin);
            Color tint = Light.Blend(C(State.Kelvin < 6400 ? "#FF9852":"#95B8F4"),ambient,0.4);
            dc.PushClip(new RectangleGeometry(bounds,17,17));
            dc.DrawRectangle(new LinearGradientBrush(C("#24242A"),C("#302F3C"),-20),null,bounds);
            dc.DrawEllipse(Glow(tint,(byte)((Active ? 60 : 32)+State.Level*0.93)),null,new Point(w-101,57),174,130);
            dc.DrawEllipse(Glow(C("#9E87DE"),50),null,new Point(w*0.56,h+12),135,110);
            dc.DrawRectangle(new LinearGradientBrush(C("#12000000"),C("#60000000"),90),null,new Rect(0,h-24,w,24));
            dc.DrawLine(new Pen(B("#11FFFFFF"),1),new Point(0,h-24),new Point(w,h-24));
            bool both = State.Display == Settings.All;
            if (both)
            {
                Monitor(dc,w-135,27,112,State.Mode == Shape.Box ? Shape.Box:State.Mode);
                Monitor(dc,w-229,42,115, State.Mode==Shape.Box ? Shape.Frame:State.Mode);
            }
            else Monitor(dc,w-196,18,162,State.Mode);
            dc.Pop();
            dc.DrawRoundedRectangle(null,new Pen(B("#18FFFFFF"),1),new Rect(0.5,0.5,w-1,h-1),17,17);
        }
    }
}
