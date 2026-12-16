using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Screen = System.Windows.Forms.Screen;

namespace Softbeam
{
    internal sealed partial class Desk : Window
    {
        const double W=460, H=698;
        readonly Settings s;
        readonly string settingsPath;
        readonly Grid root=new Grid { Width=W,Height=H,Background=Brushes.Transparent,Focusable=true };
        readonly Viewbox fit=new Viewbox { Stretch=Stretch.Uniform };
        readonly Border frame;
        readonly BitmapFrame mark;
        readonly Button[] modes=new Button[4];
        readonly List<Button> monitors=new List<Button>();
        readonly Dial[] dials=new Dial[4];
        readonly string[] shortcutNames={ "Ctrl + Alt + L","Ctrl + Alt + K","Ctrl + Alt + PgUp","Ctrl + Alt + PgDn" };
        Preview preview;
        TextBlock status;
        Border dot;
        Button power,maximum,hotkey;
        bool options,painting;
        Screen[] screens;

        internal Desk(Settings initial,string path=null,LoginShortcut login=null)
        {
            s=initial;
            startup=login ?? LoginShortcut.CurrentUser();
            settingsPath=path ?? Settings.FileName;
            screens=Settings.Monitors();
            InitBacklight();
            s.Validate(screens);
            Title="Softbeam";
            AllowsTransparency=true;
            WindowStyle=WindowStyle.None;
            ResizeMode=ResizeMode.NoResize;
            Background=Brushes.Transparent;
            FontFamily=new FontFamily("Segoe UI");
            Foreground=UI.B(UI.Text);
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            WindowStartupLocation=WindowStartupLocation.Manual;
            Topmost=true;
            Width=W; Height=H;
            fit.Child=panelHost;
            panelHost.Children.Add(root);
            frame=new Border { Background=UI.B(UI.Dark), BorderBrush=UI.B("#46464F"), BorderThickness=new Thickness(1),
                CornerRadius=new CornerRadius(22),Child=fit,ClipToBounds=false };
            Content=frame;
            mark=BitmapFrame.Create(Assembly.GetExecutingAssembly().GetManifestResourceStream("Softbeam.Icon"),
                BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            var decoder=mark.Decoder;
            mark=decoder.Frames.FirstOrDefault(image => image.PixelWidth==96) ?? mark;
            Icon=mark;

            Attach();
            Build();
            PreviewKeyDown += delegate(object sender,KeyEventArgs e) {
                if (e.Key!=Key.Escape) return;
                if (closePrompt!=null) DismissClose();
                else if (options) { options=false; Build(); }
                else if (active) SetActive(false);
                else ToTray();
                e.Handled=true;
            };
            AddHandler(Mouse.PreviewMouseUpEvent,new MouseButtonEventHandler(delegate {
                Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(delegate {
                    if (IsActive && IsKeyboardFocusWithin) Keyboard.Focus(closePrompt ?? root);
                }));
            }),true);
        }

        string T(string ru,string en) { return s.T(ru,en); }

        bool Both { get { return s.Display==Settings.All; } }
        bool Together { get { return s.Target==Settings.All; } }
        Profile Current { get { return s.For(Together ? screens[0].DeviceName:s.Target); } }
        Profile[] Targets
        {
            get { return Together ? screens.Select(x=>s.For(x.DeviceName)).ToArray() : new[]{Current}; }
        }
        static string Range(Profile[] profiles, Func<Profile,int> pick)
        {
            int min=profiles.Min(pick),max=profiles.Max(pick);
            return min==max ? null : min+"–"+max;
        }

        void SelectTarget(string key)
        {
            s.Edit=key;
            s.Validate(screens);
            Build();
            QueueSave();
        }

        void TargetButtons(double y)
        {
            if (!Both) return;
            UI.At(root,UI.Label(T("Настроить","Adjust"),13,UI.Sub,true),24,y+4,111,25);
            UI.At(root,UI.Box("#101014",11),146,y,291,34);
            string hint=T("Меняй только выбранный параметр на всех экранах. Остальные настройки останутся разными.",
                "Adjust a single control across all displays. The other settings stay independent.");
            var common=UI.At(root,UI.Action(T("Вместе","Together"),hint,delegate { SelectTarget(Settings.All); }),149,y+3,103,28);
            common.Background=UI.B(Together ? "#3B3027":"Transparent");
            common.Foreground=UI.B(Together ? UI.Amber:UI.Sub);
            int count=screens.Length>4 ? 1:screens.Length;
            for (int i=0;i<count;i++)
            {
                bool cycle=screens.Length>4;
                int n=cycle ? Array.FindIndex(screens,x=>x.DeviceName==s.Edit):i;
                string key=cycle ? screens[(n+1)%screens.Length].DeviceName:screens[i].DeviceName;
                string label=cycle ? (Together ? T("Выбрать экран","Pick display") : ScreenLabel(n))+"  ›" : "№ "+(i+1);
                bool selected=cycle ? !Together : s.Edit==key;
                string help=cycle ? T("Следующий экран для настройки","Edit the next display"):
                    T("Настроить экран ","Adjust screen ")+(i+1)+T(". Остальные останутся включёнными.",". Other displays stay on.");
                var button=UI.At(root,UI.Action(label,help,delegate { SelectTarget(key); }),252+182.0*i/count,y+3,182.0/count,28);
                button.Background=UI.B(selected ? "#3B3027":"Transparent");
                button.Foreground=UI.B(selected ? UI.Amber:UI.Sub);
            }
        }

        void Build()
        {
            root.Children.Clear();
            monitors.Clear();
            var drag=UI.At(root,new Border { Background=Brushes.Transparent },0,0,W-156,62);
            drag.MouseLeftButtonDown += delegate(object sender,MouseButtonEventArgs e) {
                if (e.LeftButton==MouseButtonState.Pressed)
                {
                    DragMove();
                    KeepVisible();
                }
            };
            var logo=UI.At(root,new Image { Source=mark,IsHitTestVisible=false },22,15,34,34);
            RenderOptions.SetBitmapScalingMode(logo,BitmapScalingMode.HighQuality);
            UI.At(root,UI.Label("Softbeam",21,UI.Text,true),66,16,190,34).IsHitTestVisible=false;
            IconButton(313,options ? "M20,12 H4 M11,5 L4,12 L11,19" : UI.SettingsIcon,
                options ? T("Назад","Back"):T("Настройки","Settings"),delegate { options=!options; section=0; Build(); });
            IconButton(355,"M5,12 H19",T("Свернуть в трей","Hide in the system tray"),ToTray);
            IconButton(397,"M5,5 L19,19 M19,5 L5,19",CloseHint(),RequestClose);
            if (options) { BuildOptions(); return; }
            updateBadge=UI.At(root,UI.Action(T("Обновление","Update"),T("Доступна новая версия Softbeam","A new version is available"),
                OpenUpdates),184,15,125,34);
            updateBadge.Foreground=UI.B(UI.Amber);
            updateBadge.Background=UI.B("#3B3027");
            RefreshNotice();
            preview=UI.At(root,new Preview { State=s,Monitors=screens,IsHitTestVisible=false },23,65,414,140);
            dot=UI.At(root,UI.Box("#BBBBBE",5),44,98,8,8);
            status=UI.At(root,UI.Label("",15,UI.Text,true),61,90,150,25);
            power=UI.At(root,UI.Action("","",delegate { SetActive(!active); }),43,126,150,47);
            ScreenButtons();
            TargetButtons(265);

            UI.At(root,UI.Label(T("Форма света","Light shape"),15,UI.Text,true),24,Both ? 307:277,205,27);
            maximum=UI.At(root,UI.Action("","",Boost),305,Both ? 303:272,132,34);
            string[] names = { T("Рамка","Frame"),T("Сверху","Top"),T("По бокам","Sides"),T("Софтбокс","Softbox") };
            string[] tips = {
                T("Свет по четырём краям. Центр экрана остаётся свободным.","Light all four edges and keep the centre clear."),
                T("Широкая полоса над рабочим окном.","A light strip above your workspace."),
                T("Две вертикальные полосы слева и справа.","Two vertical light strips, left and right."),
                screens.Length==1 ? T("Для софтбокса подключи второй экран.","Connect a second screen to use Softbox."):
                Both && s.Edit==screens[0].DeviceName ? T("Для софтбокса выбери дополнительный экран.","Select a secondary display for Softbox."):
                T("Заполняет один экран светом. В «Студии» основной экран сохраняет рамку, остальные светятся целиком.",
                  "Fill one screen with light. Studio keeps a frame on the main screen and fills the others.")
            };
            for (int i=0;i<4;i++)
            {
                int n=i;
                Button b=UI.At(root,UI.Action(names[i],tips[i],delegate { Choose((Shape)n); }),23+106*i,Both ? 341:314,96,Both ? 52:66);
                b.IsEnabled=i!=3 || (screens.Length>1 && !(Both && s.Edit==screens[0].DeviceName));
                b.Tag=names[i];
                modes[i]=b;
            }
            dials[0]=AddDial(0,T("Яркость","Brightness"),T("Непрозрачность света. 100 % даёт плотную заливку.",
                "Light opacity. Use 100% for a solid fill."),1,100,1);
            dials[1]=AddDial(1,T("Температура","Temperature"),T("От тёплого оттенка к холодному. 6500 K даёт чистый белый.",
                "Warm to cool. 6500 K uses the display's pure white."),2500,8500,100);
            dials[2]=AddDial(2,T("Ширина","Width"),T("Доля короткой стороны экрана. Чем шире, тем больше света.",
                "A fraction of the shorter side. Wider strips produce more light."),2,36,1);
            dials[3]=AddDial(3,T("Мягкость","Softness"),T("Какая часть полосы плавно сходит на нет у внутреннего края.",
                "How much of the strip fades out along its inner edge."),0,100,1);

            UI.At(root,UI.Box("#303037",0),24,638,412,1);
            hotkey=UI.At(root,UI.Action(T("Горячие клавиши","Shortcuts"),T("Открыть настройки горячих клавиш",
                "Open keyboard shortcut settings"),delegate { options=true; section=1; Build(); }),14,649,189,37);
            var monitor=UI.At(root,UI.Action(T("Монитор","Monitor"),T("Временная яркость монитора и затемнение рабочего стола.",
                "Adjust temporary monitor brightness and desktop dimming."),OpenBacklight),204,649,120,37);
            monitor.Content=UI.Pair(UI.Monitor,T("Монитор","Monitor"),17,13,UI.Sub,false);
            var reset=UI.At(root,UI.Action(T("Сбросить","Reset"),T("Вернуть начальную форму, яркость, оттенок и ширину.",
                "Restore the original light shape and values."),delegate {
                    var defaults=new Profile();
                    s.Modify(screens,p=>{
                        p.PreviousLight=null;
                        p.Mode=defaults.Mode;
                        p.SetLight(defaults.Level,defaults.Kelvin,defaults.Width,defaults.Softness);
                    });
                    Changed();
                }),326,649,119,37);
            reset.Content=UI.Pair(UI.Reset,T("Сбросить","Reset"),16,13,UI.Sub,false);
            Paint();
        }

        void IconButton(double x,string icon,string text,Action action)
        {
            var button=UI.At(root,UI.Action(text,text,action),x,13,38,38);
            button.Content=UI.Icon(icon,19,UI.Sub);
        }

        Dial AddDial(int index,string name,string hint,int min,int max,int step)
        {
            return UI.At(root,new Dial(index,name,hint,min,max,step,delegate(int value) {
                if (painting) return;
                s.Modify(screens,p=>{
                    switch (index)
                    {
                        case 0:p.Level=value;break;
                        case 1:p.Kelvin=value;break;
                        case 2:p.Width=value;break;
                        case 3:p.Softness=value;break;
                    }
                });
                Changed();
            }),24,397+index*60,412,54);
        }

        void ScreenButtons()
        {
            UI.At(root,UI.Box("#101014",13),23,217,414,42);
            if (screens.Length>3)
            {
                Button cycle=UI.At(root,UI.Action(T("Экран","Screen"),T("Нажми для выбора следующего монитора.",
                    "Click to select the next display."),delegate {
                        int n=Array.FindIndex(screens,x => x.DeviceName==s.Display);
                        SelectDisplay(n+1==screens.Length ? Settings.All:screens[n+1].DeviceName);
                    }),26,220,408,36);
                monitors.Add(cycle);
                return;
            }
            int count=screens.Length==1 ? 1:screens.Length+1;
            double size=408.0/count;
            for (int i=0;i<count;i++)
            {
                bool all=i==screens.Length;
                string tag=all ? Settings.All:screens[i].DeviceName;
                string label=all ? T(count==3 ? "Оба экрана":"Все",count==3 ? "Both":"All"):ScreenLabel(i);
                string hint=all ? T("Свет на всех мониторах одновременно.","Light all connected screens at once."):
                    label+"  ·  "+screens[i].Bounds.Width+" × "+screens[i].Bounds.Height+
                    (screens[i].Primary ? T("  ·  Основной","  ·  Main"):"");
                Button b=UI.At(root,UI.Action(label,hint,delegate { SelectDisplay(tag); }),26+size*i,220,size,36);
                b.Tag=tag;
                monitors.Add(b);
            }
        }

        string ScreenLabel(int i)
        {
            return T("Экран ","Screen ")+(i+1)+(screens.Length==1 ? "   ·   "+screens[0].Bounds.Width+" × "+screens[0].Bounds.Height:"");
        }

        void Paint()
        {
            if (options) return;
            painting=true;
            preview.Active=active;
            preview.InvalidateVisual();
            status.Text=active ? T("Свет включён","Light on"):T("Свет выключен","Light off");
            dot.Background=UI.B(active ? "#8DE8AD":"#AAAAB6");
            string action=active ? T("Выключить","Turn off"):T("Включить","Turn on");
            power.Content=UI.Pair(UI.Power,action,19,15,active ? UI.Text:"#291D10",false);
            power.Background=active ? (Brush)UI.B("#514745"):new LinearGradientBrush(UI.C("#FFD788"),UI.C("#FFA969"),17);
            power.BorderBrush=UI.B(active ? "#9A8171":"#35FFFFFF");
            UI.Tip(power,action,action+(registered[0] ? "   ·   "+shortcutNames[0]:""));
            var profiles=Targets;
            var light=profiles[0];
            bool boosted=profiles.All(p=>p.IsMax);
            string max=boosted ? T("Вернуть","Restore"):T("Максимум","Max light");
            maximum.Content=UI.Pair(boosted ? UI.Reset:UI.Flash,max,16,13,UI.Amber,false);
            maximum.Background=UI.B("#332A24");
            UI.Tip(maximum,max,boosted ? T("Вернуть параметры до усиления.","Recall the previous light settings."):
                T("100 % яркости, белый цвет и широкая полоса с узким плавным краем.",
                  "100% brightness, pure white and a wide strip with a short fade."));
            var selectedShape=Together && profiles.Skip(1).All(p=>p.Mode==Shape.Box) &&
                (light.Mode==Shape.Frame || light.Mode==Shape.Box) ? Shape.Box :
                profiles.All(p=>p.Mode==light.Mode) ? light.Mode : (Shape?)null;
            for (int i=0;i<modes.Length;++i)
            {
                bool selected=selectedShape==(Shape)i;
                var b=modes[i];
                b.Background=UI.B(selected ? "#3B3027":"#24242B");
                b.BorderBrush=UI.B(selected ? "#E3A55D":"#323239");
                string title=(string)b.Tag;
                if (i==3 && Together) title=T("Студия","Studio");
                System.Windows.Automation.AutomationProperties.SetName(b,title);
                b.Content=UI.Pair(UI.Modes[i],title,22,12.5,selected ? UI.Amber:"#C4C4CF",true);
            }
            int current=Array.FindIndex(screens,x => x.DeviceName==s.Display);
            for (int i=0;i<monitors.Count;i++)
            {
                var b=monitors[i];
                bool cycle=screens.Length>3;
                bool selected=cycle || (string)b.Tag==s.Display;
                bool all=cycle ? current<0 : i==screens.Length;
                string text=all ? T(screens.Length==2 ? "Оба экрана":"Все",screens.Length==2 ? "Both":"All"):
                    ScreenLabel(cycle ? current:i);
                if (cycle) text+="   ›";
                System.Windows.Automation.AutomationProperties.SetName(b,text);
                b.Background=UI.B(selected ? "#33333C":"Transparent");
                b.Content=UI.Pair(all ? UI.Both:UI.Monitor,text,17,13,selected ? UI.Text:UI.Sub,false);
            }
            bool strips=light.Mode!=Shape.Box || Together;
            dials[0].Set(light.Level,true,Range(profiles,p=>p.Level));
            dials[1].Set(light.Kelvin,true,Range(profiles,p=>p.Kelvin));
            dials[2].Set(light.Width,strips,Range(profiles,p=>p.Width));
            dials[3].Set(light.Softness,strips,Range(profiles,p=>p.Softness));
            string key=s.Keys ? (registered[0] ? shortcutNames[0]:T("Клавиши заняты","Shortcut busy")):
                T("Клавиши отключены","Shortcuts off");
            hotkey.Content=UI.Pair(UI.Keyboard,key,18,13,UI.Sub,false);
            painting=false;
        }

        internal void Choose(Shape shape)
        {
            if (shape==Shape.Box && (screens.Length<2 || (Both && s.Edit==screens[0].DeviceName))) return;
            if (shape==Shape.Box && s.Display==screens[0].DeviceName)
                s.Display=screens[1].DeviceName;
            s.Modify(screens,p=>p.Mode=shape);
            Changed();
        }

        internal void SelectDisplay(string device)
        {
            bool previous=Both;
            s.Display=device;
            s.Validate(screens);
            if (previous!=Both) Build();
            Changed();
        }

        internal void Boost()
        {
            bool restore=Targets.All(p=>p.IsMax);
            s.Modify(screens,p=>{
                if (restore)
                {
                    var old=p.PreviousLight ?? new Profile();
                    p.SetLight(old.Level,old.Kelvin,old.Width,old.Softness);
                    p.PreviousLight=null;
                }
                else if (!p.IsMax)
                {
                    p.PreviousLight=p.Copy();
                    p.SetLight(100,6500,24,12);
                }
            });
            Changed();
        }
    }
}
