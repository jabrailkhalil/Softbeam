using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using Screen = System.Windows.Forms.Screen;

namespace Softbeam
{
    internal enum Shape { Frame, Top, Sides, Box }
    internal enum CloseAction { Ask, Tray, Quit }

    internal class Profile
    {
        public int Level = 92, Kelvin = 5600, Width = 16, Softness = 35;
        public Shape Mode = Shape.Frame;
        public bool ClearTaskbar = true, Follow = true;
        public int Radius = 110;
        public Profile PreviousLight;
        public bool IsMax { get { return Level == 100 && Kelvin == 6500 && Width == 24 && Softness == 12; } }

        public Profile Copy()
        {
            return new Profile { Level=Level,Kelvin=Kelvin,Width=Width,Softness=Softness,Mode=Mode,
                ClearTaskbar=ClearTaskbar,Follow=Follow,Radius=Radius };
        }

        public void SetLight(int level, int kelvin, int width, int softness)
        {
            Level = Clamp(level, 1, 100);
            Kelvin = Clamp(kelvin, 2500, 8500);
            Width = Clamp(width, 2, 36);
            Softness = Clamp(softness, 0, 100);
        }
        protected static int Clamp(int value, int lo, int hi) { return Math.Min(hi, Math.Max(lo, value)); }

        public string Encode()
        {
            string value=String.Join(",",Level,Kelvin,Width,Softness,(int)Mode,ClearTaskbar?1:0,Follow?1:0,Radius);
            if (IsMax && PreviousLight!=null)
                value+=","+String.Join(",",PreviousLight.Level,PreviousLight.Kelvin,PreviousLight.Width,PreviousLight.Softness);
            return value;
        }
        public static Profile Decode(string data)
        {
            var parts=data.Split(',');
            if (parts.Length!=8 && parts.Length!=12) return null;
            var values=new int[parts.Length];
            for(int i=0;i<values.Length;i++)
                if (!Int32.TryParse(parts[i],out values[i])) return null;
            var p=new Profile { ClearTaskbar=values[5]!=0,Follow=values[6]!=0,Radius=Clamp(values[7],50,200) };
            p.SetLight(values[0],values[1],values[2],values[3]);
            if (Enum.IsDefined(typeof(Shape),values[4])) p.Mode=(Shape)values[4];
            if (p.IsMax && parts.Length==12)
            {
                p.PreviousLight=new Profile();
                p.PreviousLight.SetLight(values[8],values[9],values[10],values[11]);
            }
            return p;
        }
    }

    internal sealed class Settings : Profile
    {
        readonly Dictionary<string,Profile> profiles=new Dictionary<string,Profile>();
        readonly Dictionary<string,BacklightPreference> backlights=new Dictionary<string,BacklightPreference>();
        public BacklightPreference Hardware(string key)
        {
            BacklightPreference pref;
            if (!backlights.TryGetValue(key,out pref)) backlights[key]=pref=new BacklightPreference();
            return pref;
        }
        public string Display = "";
        public string Edit = All;
        public string Target { get { return Display==All ? Edit:Display; } }
        public bool English = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "ru";
        public bool Exclude = true, Keys = true;
        public bool Reminders = true;
        public CloseAction OnClose = CloseAction.Ask;
        public bool LaunchInTray;
        public string Skipped = "";
        public DateTime NextCheck = DateTime.MinValue;
        public const string All = "*";
        public static string FileName
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Softbeam", "settings.ini"); }
        }

        public Profile For(string id)
        {
            Profile p;
            return profiles.TryGetValue(id,out p) ? p : this;
        }

        // The output selection and the edit target are independent. Changing a single
        // control never copies the rest of the primary screen's settings to its peers.
        public void Modify(Screen[] screens,Action<Profile> action)
        {
            foreach (var screen in screens)
            {
                string key=screen.DeviceName;
                if (Target!=All && Target!=key) continue;
                Profile p;
                if (!profiles.TryGetValue(key,out p))
                {
                    p=Copy();
                    if (PreviousLight!=null) p.PreviousLight=PreviousLight.Copy();
                    profiles.Add(key,p);
                }
                action(p);
                if (screen.Primary && p.Mode==Shape.Box) p.Mode=Shape.Frame;
            }
        }

        public string T(string ru, string en) { return English ? en : ru; }

        public static Settings Read(string path)
        {
            var s = new Settings();
            if (!File.Exists(path)) return s;
            try
            {
                var map = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (string line in File.ReadAllLines(path))
                {
                    int i = line.IndexOf('=');
                    if (i > 0) map[line.Substring(0, i)] = line.Substring(i+1);
                }
                Func<string,int,int> get = (key, fallback) => {
                    int value;
                    return map.ContainsKey(key) && Int32.TryParse(map[key], out value) ? value : fallback;
                };
                s.SetLight(get("level",s.Level), get("kelvin",s.Kelvin), get("width",s.Width), get("softness",s.Softness));
                if (s.IsMax && map.ContainsKey("previousLevel"))
                {
                    s.PreviousLight=new Settings();
                    s.PreviousLight.SetLight(get("previousLevel",92),get("previousKelvin",5600),
                        get("previousWidth",16),get("previousSoftness",35));
                }
                int mode = get("mode",0);
                if (Enum.IsDefined(typeof(Shape), mode)) s.Mode = (Shape)mode;
                if (map.ContainsKey("screen")) s.Display = map["screen"];
                if (map.ContainsKey("edit")) s.Edit = map["edit"];
                foreach (var entry in map.Where(m=>m.Key.StartsWith("profile.",StringComparison.Ordinal)))
                {
                    string key=entry.Key.Substring(8);
                    var p=Profile.Decode(entry.Value);
                    if (key.Length>0 && key!=All && p!=null) s.profiles[key]=p;
                }
                if (map.ContainsKey("language")) s.English = map["language"] == "en";
                foreach (var entry in map.Where(m=>m.Key.StartsWith("backlight.",StringComparison.Ordinal)))
                {
                    string key=entry.Key.Substring(10);
                    var option=BacklightPreference.Parse(entry.Value);
                    if (key.Length==64 && key.All(Uri.IsHexDigit) && option!=null) s.backlights[key]=option;
                }
                s.Keys = get("keys",1) != 0;
                s.Exclude = get("exclude",1) != 0;
                s.ClearTaskbar = get("clearTaskbar",1) != 0;
                s.Follow = get("follow",1) != 0;
                s.Radius = Clamp(get("radius",110),50,200);
                s.Reminders = get("reminders",1) != 0;
                s.LaunchInTray = get("launchInTray",0)==1;
                string close;
                if (map.TryGetValue("onClose",out close))
                {
                    if (close=="tray") s.OnClose=CloseAction.Tray;
                    if (close=="quit") s.OnClose=CloseAction.Quit;
                }
                if (map.ContainsKey("skipped") && Releases.Parse(map["skipped"])!=null) s.Skipped = map["skipped"];
                DateTime due;
                if (map.ContainsKey("nextCheck") && DateTime.TryParseExact(map["nextCheck"],"o",
                    CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out due) && due<=DateTime.UtcNow.AddDays(2))
                    s.NextCheck=due.ToUniversalTime();
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return s;
        }

        public bool Write(string path)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temp = path + ".tmp";
                var lines=new List<string> { "level="+Level, "kelvin="+Kelvin, "width="+Width, "softness="+Softness,
                    "mode="+(int)Mode, "screen="+Display, "language="+(English ? "en":"ru"),
                    "keys="+(Keys ? 1:0), "exclude="+(Exclude ? 1:0),
                    "onClose="+OnClose.ToString().ToLowerInvariant(),
                    "launchInTray="+(LaunchInTray ? 1:0),
                    "clearTaskbar="+(ClearTaskbar ? 1:0), "follow="+(Follow ? 1:0), "radius="+Radius,
                    "reminders="+(Reminders ? 1:0), "skipped="+Skipped,
                    "nextCheck="+NextCheck.ToString("o",CultureInfo.InvariantCulture) };
                lines.Add("edit="+Edit);
                foreach (var entry in profiles.OrderBy(x=>x.Key))
                    lines.Add("profile."+entry.Key+"="+entry.Value.Encode());
                foreach (var entry in backlights.OrderBy(x=>x.Key))
                    if (entry.Value.Enabled || entry.Value.Target!=45 || entry.Value.Shade!=0)
                        lines.Add("backlight."+entry.Key+"="+entry.Value);
                if (IsMax && PreviousLight!=null)
                {
                    lines.Add("previousLevel="+PreviousLight.Level);
                    lines.Add("previousKelvin="+PreviousLight.Kelvin);
                    lines.Add("previousWidth="+PreviousLight.Width);
                    lines.Add("previousSoftness="+PreviousLight.Softness);
                }
                File.WriteAllLines(temp, lines, new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        // Match a display by Windows device name, not by its left-to-right position.
        public static Screen[] Monitors()
        {
            return Screen.AllScreens.OrderByDescending(x => x.Primary).ThenBy(x => x.Bounds.Left)
                .ThenBy(x => x.Bounds.Top).ToArray();
        }

        public void Validate(Screen[] screens)
        {
            if ((Display != All || screens.Length < 2) && !screens.Any(x => x.DeviceName == Display))
                Display = screens[Mode==Shape.Box && screens.Length>1 ? 1:0].DeviceName;
            if (Mode == Shape.Box && screens.Length < 2) Mode = Shape.Frame;
            if (Edit!=All && !screens.Any(x=>x.DeviceName==Edit)) Edit=All;
            Profile primary;
            if (Mode==Shape.Box && !profiles.ContainsKey(screens[0].DeviceName))
            {
                var legacy=Copy();
                legacy.Mode=Shape.Frame;
                if (PreviousLight!=null) legacy.PreviousLight=PreviousLight.Copy();
                profiles.Add(screens[0].DeviceName,legacy);
            }
            if (profiles.TryGetValue(screens[0].DeviceName,out primary) && primary.Mode==Shape.Box) primary.Mode=Shape.Frame;
        }

        public Shape? OnScreen(string device, bool primary)
        {
            if (Display != All && Display != device) return null;
            var mode=For(device).Mode;
            return primary && mode==Shape.Box ? Shape.Frame:mode;
        }
    }

    internal static class Light
    {
        // Relative sRGB values, normalised so at least one channel always runs at full scale.
        // Screen white is the neutral point. Kelvin is a visual approximation, not calibration.
        static readonly int[] kelvins = {2500,3200,4000,4800,5600,6500,7500,8500};
        static readonly Color[] colours = {
            Color.FromRgb(255,154,73), Color.FromRgb(255,184,122), Color.FromRgb(255,207,166),
            Color.FromRgb(255,225,199),Color.FromRgb(255,240,225),Color.FromRgb(255,255,255),
            Color.FromRgb(228,239,255),Color.FromRgb(210,228,255)
        };

        public static Color Tint(int k)
        {
            int i = 1;
            while (i < kelvins.Length - 1 && k > kelvins[i]) i++;
            double t = Math.Max(0,Math.Min(1, (k-kelvins[i-1]) / (double)(kelvins[i]-kelvins[i-1])));
            return Blend(colours[i-1],colours[i],t);
        }

        public static Color Blend(Color a,Color b,double t)
        {
            return Color.FromRgb((byte)Math.Round(a.R+(b.R-a.R)*t), (byte)Math.Round(a.G+(b.G-a.G)*t),
                (byte)Math.Round(a.B+(b.B-a.B)*t));
        }

        // A trapezoid for each edge. Adjacent edges meet on the angle bisector:
        // feathering never doubles the opacity where two light strips meet.
        static void Band(DrawingContext dc, Point p1, Point p2, Point p3, Point p4, Brush brush)
        {
            var path = new StreamGeometry();
            using (var ctx = path.Open())
            {
                ctx.BeginFigure(p1,true,true);
                ctx.LineTo(p2,false,false);
                ctx.LineTo(p3,false,false);
                ctx.LineTo(p4,false,false);
            }
            path.Freeze();
            dc.DrawGeometry(brush,null,path);
        }

        static Brush Strip(Color c, double fade, double angle)
        {
            if (fade <= 0) return new SolidColorBrush(c);
            // Explicit endpoints also work for the two reversed gradients. A negative
            // vector starting at the origin would put the fade outside the surface.
            var start = new Point(angle==180 ? 1:0,angle==270 ? 1:0);
            var end = new Point(angle==0 ? 1:0, angle==90 ? 1:0);
            var brush = new LinearGradientBrush(c, Color.FromArgb(0,c.R,c.G,c.B), start, end);
            brush.GradientStops.Add(new GradientStop(c, 1-fade));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(c.A*0.84),c.R,c.G,c.B),1-fade*0.70));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(c.A*0.16),c.R,c.G,c.B),1-fade*0.30));
            brush.Freeze();
            return brush;
        }

        public static void Draw(DrawingContext dc, double w, double h, Profile s, Shape mode)
        {
            if (w <= 0 || h <= 0) return;
            Color c = Tint(s.Kelvin);
            c.A = (byte)Math.Round(s.Level * 2.55);
            if (mode == Shape.Box)
            {
                dc.DrawRectangle(new SolidColorBrush(c),null,new Rect(0,0,w,h));
                return;
            }
            double d = Math.Max(1, Math.Round(Math.Min(w,h)*s.Width/100.0));
            double f = s.Softness/100.0;
            if (mode == Shape.Top)
            {
                dc.DrawRectangle(Strip(c,f,90),null,new Rect(0,0,w,d));
            }
            else if (mode == Shape.Sides)
            {
                dc.DrawRectangle(Strip(c,f,0),null,new Rect(0,0,d,h));
                dc.DrawRectangle(Strip(c,f,180),null,new Rect(w-d,0,d,h));
            }
            else
            {
                Band(dc,new Point(0,0),new Point(w,0),new Point(w-d,d),new Point(d,d),Strip(c,f,90));
                Band(dc,new Point(w,0),new Point(w,h),new Point(w-d,h-d),new Point(w-d,d),Strip(c,f,180));
                Band(dc,new Point(w,h),new Point(0,h),new Point(d,h-d),new Point(w-d,h-d),Strip(c,f,270));
                Band(dc,new Point(0,h),new Point(0,0),new Point(d,d),new Point(d,h-d),Strip(c,f,0));
            }
        }
    }
}
