using System;
using System.Windows;
using System.Windows.Controls;

namespace Softbeam
{
    internal sealed partial class Desk
    {
        readonly LoginShortcut startup;
        bool loginFailed;

        void BuildStartup()
        {
            var mode=startup.Read();
            string login=T("При входе в Windows","When I sign in to Windows");
            string manual=T("Обычный запуск","Manual launch");
            string hint=T("Выбери, запускать ли Softbeam при входе в свою учётную запись.",
                          "Choose whether to start Softbeam when you sign in.");
            bool blocked=mode==LoginMode.Conflict || mode==LoginMode.Unavailable;
            if (mode==LoginMode.Window || mode==LoginMode.Tray)
                hint=T("Если перенесёшь Softbeam.exe в другую папку, выбери режим заново.",
                       "Windows will run this copy. If you move the file, select the mode again.");
            if (mode==LoginMode.Moved)
                hint=T("Ярлык ведёт к другой копии Softbeam. Выбери режим, чтобы обновить его.",
                       "The shortcut points to another copy. Select a mode to update it.");
            if (loginFailed || mode==LoginMode.Unavailable)
                hint=T("Не удалось настроить автозапуск. Проверь доступ к папке «Автозагрузка».",
                       "Couldn’t change startup settings. Check access to your Startup folder.");
            if (mode==LoginMode.Conflict)
                hint=T("В «Автозагрузке» уже есть другой ярлык Softbeam.lnk. Переименуй его, чтобы продолжить.",
                       "A different Softbeam.lnk is already in your Startup folder. Rename it to continue.");
            StartupGroup(184,login,UI.Power,hint,loginFailed || blocked || mode==LoginMode.Moved);
            var modes=new[]{LoginMode.Off,LoginMode.Window,LoginMode.Tray};
            var names=new[]{T("Выкл.","Off"),T("С окном","Show panel"),T("В трее","In tray")};
            var hints=new[]{
                T("Не запускать Softbeam при входе в Windows.","Don’t start Softbeam at sign-in."),
                T("Открывать панель при входе в Windows.","Show the panel when you sign in."),
                T("При входе в Windows показывать только значок в трее.","Start with just the tray icon at sign-in.")
            };
            for (int i=0;i<3;i++)
            {
                var choice=modes[i];
                var button=StartupChoice(240,i,3,login,names[i],hints[i],mode==choice,delegate {
                    loginFailed=!startup.Set(choice);
                    Build();
                });
                button.IsEnabled=!blocked;
            }

            StartupGroup(357,manual,UI.Monitor,
                T("Когда запускаешь Softbeam сам. Повторный запуск всегда открывает панель.",
                  "When you open Softbeam yourself. Launch it again to show the panel."),false);
            for (int i=0;i<2;i++)
            {
                bool trayMode=i==1;
                string detail=trayMode ? T("При обычном запуске показывать только значок в трее.",
                                             "Start with just the tray icon when you open the app.") :
                    T("Открывать панель при обычном запуске.","Show the panel when you open the app.");
                StartupChoice(413,i,2,manual,names[i+1],detail,s.LaunchInTray==trayMode,delegate {
                    s.LaunchInTray=trayMode;
                    QueueSave();
                    Build();
                });
            }
            UI.At(root,UI.Icon(UI.Sliders[0],19,UI.Amber),27,547,20,20);
            var info=UI.At(root,UI.Label(T("При запуске свет выключен. Нажми на значок солнца в трее, чтобы открыть панель.",
                "The light starts off. Click the sun in the system tray to open the panel."),14,UI.Sub,false),60,543,367,63);
            info.TextWrapping=TextWrapping.Wrap;
        }

        void StartupGroup(double y,string title,string icon,string text,bool warning)
        {
            UI.At(root,UI.Box("#24242B",15),23,y,414,157);
            UI.At(root,UI.Icon(icon,18,UI.Amber),41,y+18,20,20);
            UI.At(root,UI.Label(title,16,UI.Text,true),71,y+15,340,28);
            UI.At(root,UI.Box("#101014",13),39,y+53,382,43);
            var copy=UI.At(root,UI.Label(text,13,warning ? UI.Amber:UI.Sub,false),41,y+105,377,46);
            copy.TextWrapping=TextWrapping.Wrap;
        }

        Button StartupChoice(double y,int index,int count,string group,string name,string hint,bool current,Action clicked)
        {
            double width=376.0/count;
            var button=UI.At(root,UI.Action(name,hint,clicked),42+width*index,y,width,37);
            button.Background=UI.B(current ? "#3B3027":"Transparent");
            button.Foreground=UI.B(current ? UI.Amber:UI.Sub);
            System.Windows.Automation.AutomationProperties.SetName(button,group+" · "+name);
            if (current) System.Windows.Automation.AutomationProperties.SetItemStatus(button,T("Выбрано","Selected"));
            return button;
        }
    }
}
