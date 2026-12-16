using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Softbeam
{
    // Repository graphics. No screenshots of the desktop or external fonts are needed.
    internal static class Artwork
    {
        static Brush Ink(string code) { return UI.B(code); }
        static Brush Fade(string a,string b,double angle)
        {
            return new LinearGradientBrush(UI.C(a),UI.C(b),angle);
        }
        static void Glow(DrawingContext dc,double x,double y,double w,double h,string colour)
        {
            Color c=UI.C(colour);
            var brush=new RadialGradientBrush(c,Color.FromArgb(0,c.R,c.G,c.B));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(c.A*0.36),c.R,c.G,c.B),0.50));
            dc.DrawEllipse(brush,null,new Point(x,y),w,h);
        }
        static void Rect(DrawingContext dc,Brush b,double x,double y,double w,double h,double radius)
        {
            dc.DrawRoundedRectangle(b,null,new Rect(x,y,w,h),radius,radius);
        }
        static void Text(DrawingContext dc,string label,double x,double y,double size,string typeface,string color,bool center)
        {
            var font=new Typeface(new FontFamily(typeface),FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
            var text=new FormattedText(label,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,font,size,Ink(color),2.0);
            if (center) x-=text.Width/2;
            dc.DrawText(text,new Point(x,y));
        }
        static void Monitor(DrawingContext dc,double x,double y,double w,Shape shape,int width,int kelvin,int softness,bool webcam)
        {
            dc.PushTransform(new TranslateTransform(x,y));
            double h=w*9/16, k=w/390;
            Glow(dc,w/2,h+42*k,w*0.68,27*k,"#AD000000");
            Rect(dc,Fade("#15151C","#82777D",90),w*0.445,h-2,w*0.11,37*k,1.8*k);
            Rect(dc,Fade("#A49B9D","#393A47",90),w*0.333,h+33*k,w*0.334,7*k,3*k);
            dc.DrawRoundedRectangle(Ink("#101018"),new Pen(Ink("#968588"),1.5*k),new Rect(-9*k,-9*k,w+18*k,h+18*k),17*k,17*k);
            dc.PushClip(new RectangleGeometry(new Rect(0,0,w,h),8*k,8*k));
            Preview.Landscape(dc,w,h);
            var s=new Settings();
            s.SetLight(100,kelvin,width,softness);
            var layer=new DrawingGroup();
            RenderOptions.SetEdgeMode(layer,EdgeMode.Aliased);
            using (var strokes=layer.Open()) Light.Draw(strokes,w,h,s,shape);
            dc.DrawDrawing(layer);
            dc.Pop();
            if (webcam)
            {
                Rect(dc,Ink("#22212A"),w/2-14,-21,28,14,2);
                dc.DrawRoundedRectangle(Fade("#49444E","#15151E",90),new Pen(Ink("#A08B83"),0.9),
                    new Rect(w/2-34,-39,68,28),12,12);
                dc.DrawEllipse(Ink("#101016"),new Pen(Ink("#716876"),1),new Point(w/2,-25),10,10);
                dc.DrawEllipse(Fade("#545A80","#191D34",90),null,new Point(w/2,-25),5,5);
                dc.DrawEllipse(Ink("#FFDD9C"),null,new Point(w/2+21,-25),2.2,2.2);
                dc.DrawEllipse(Ink("#B0E8FF"),null,new Point(w/2-2,-27),1.2,1.2);
            }
            dc.Pop();
        }

        static void Hero(DrawingContext dc)
        {
            dc.PushClip(new RectangleGeometry(new Rect(0,0,1240,420),30,30));
            Rect(dc,Fade("#14141C","#292338",10),0,0,1240,420,0);
            Glow(dc,840,360,540,435,"#A2795188");
            Glow(dc,1012,213,424,345,"#F6FF9A4F");
            Glow(dc,664,190,420,250,"#5E864D7B");
            var rng=new Random(731);
            for (int i=0;i<88;++i)
            {
                double d=rng.NextDouble()+0.3;
                dc.DrawEllipse(Ink("#67FFE7CF"),null,new Point(484+rng.Next(758),rng.Next(306)),d,d);
            }
            var globe=new Pen(Ink("#33FFD6A0"),1);
            for (int i=0;i<4;i++) dc.DrawEllipse(null,globe,new Point(942,213),263+60*i,263+60*i);
            Rect(dc,Fade("#26202D","#17141D",90),0,320,1240,100,0);
            dc.DrawLine(new Pen(Ink("#18FFE4CB"),1),new Point(0,320),new Point(1240,320));
            Glow(dc,945,321,387,81,"#8AFFA064");
            Rect(dc,Fade("#FF17171F","#0017171F",0),0,0,815,420,0);
            var images=BitmapDecoder.Create(new Uri(Path.GetFullPath("obj/Softbeam.ico")),BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            var logo=images.Frames[images.Frames.Count-1];
            dc.DrawImage(logo,new Rect(68,77,64,64));
            Text(dc,"W I N D O W S     /     m a c O S",154,99,16,"Segoe UI Semibold","#FFE0B5",false);
            Text(dc,"Softbeam",64,139,92,"Segoe UI Bold","#FFF9ED",false);
            Text(dc,"Turn your screen into a key light.",70,264,31,"Segoe UI Semibold","#F4E9E6",false);
            Text(dc,"For video calls, lessons and recordings.",71,318,23,"Segoe UI","#BEB7CB",false);
            Monitor(dc,733,88,425,Shape.Frame,15,5100,43,true);
            dc.Pop();
        }

        static void Modes(DrawingContext dc)
        {
            dc.PushClip(new RectangleGeometry(new Rect(0,0,1240,246),26,26));
            Rect(dc,Ink("#191920"),0,0,1240,246,0);
            string[] names={"Frame","Top","Sides","Softbox","Studio"};
            for (int i=0;i<5;i++)
            {
                double x=124+i*248;
                if (i!=0) dc.DrawLine(new Pen(Ink("#FF36353D"),1),new Point(x-124,35),new Point(x-124,211));
                Glow(dc,x,102,133,117,i==2 ? "#565986CC":"#53FFAB65");
                if (i<4)
                    Monitor(dc,x-89,43,178,(Shape)i,i==1 ? 24:17,i==2 ? 7500:5100,25,false);
                else
                {
                    Monitor(dc,x-20,49,121,Shape.Box,16,6000,18,false);
                    Monitor(dc,x-102,74,129,Shape.Frame,18,6000,18,false);
                }
                Text(dc,names[i],x,177,23,"Segoe UI Semibold","#FBF7F1",true);
            }
            dc.Pop();
        }

        static void Download(DrawingContext dc,string label)
        {
            Rect(dc,Fade("#FFD788","#FFA665",15),0,0,286,54,14);
            dc.DrawGeometry(null,new Pen(Ink("#302018"),2.4){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,
                LineJoin=PenLineJoin.Round},Geometry.Parse("M30,15 V30 M23,24 L30,31 L37,24 M20,32 V38 H40 V32"));
            Text(dc,label,167,13,19,"Segoe UI Bold","#2D2017",true);
        }

        static void Render(string name,int w,int h,Action<DrawingContext> draw)
        {
            var visual=new DrawingVisual();
            using (var dc=visual.RenderOpen()) draw(dc);
            var bitmap=new RenderTargetBitmap(2*w,2*h,192,192,PixelFormats.Pbgra32);
            bitmap.Render(visual);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var file=File.Create("docs/"+name+".png")) encoder.Save(file);
        }
        [STAThread]
        public static void Main()
        {
            Directory.CreateDirectory("docs");
            Render("cover",1240,420,Hero);
            Render("shapes",1240,246,Modes);
            Render("download",286,54,dc=>Download(dc,"Download Windows"));
            Render("download-mac",286,54,dc=>Download(dc,"Download macOS"));
        }
    }
}
