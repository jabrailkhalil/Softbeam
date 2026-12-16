using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Softbeam
{
    internal sealed partial class Desk
    {
        // Keep the question over the same panel and use its DPI and rounded surface.
        readonly Grid panelHost=new Grid { Width=W,Height=H };
        Grid closePrompt;
        bool quitting;

        string CloseHint()
        {
            if (s.OnClose==CloseAction.Tray) return T("Закрыть панель и свернуть в трей","Close panel and hide in the tray");
            if (s.OnClose==CloseAction.Quit) return T("Выключить свет и выйти","Turn off the light and quit");
            return T("Закрыть панель…","Close panel…");
        }

        void SetCloseChoice(CloseAction choice)
        {
            s.OnClose=choice;
            QueueSave();
            Build();
        }

        void ClosePreferences(double y)
        {
            var ask=UI.At(root,UI.Check(T("Спрашивать при закрытии","Ask when closing"),
                T("При нажатии на × выбрать, свернуть Softbeam в трей или выйти.",
                  "When you click ×, choose whether to hide Softbeam in the tray or quit."),
                s.OnClose==CloseAction.Ask),24,y,221,36);
            ask.Click+=delegate { SetCloseChoice(ask.IsChecked==true ? CloseAction.Ask:CloseAction.Tray); };
            UI.At(root,UI.Box("#101014",12),252,y,185,36);
            for (int i=0;i<2;++i)
            {
                bool trayMode=i==0;
                var choice=trayMode ? CloseAction.Tray:CloseAction.Quit;
                string name=trayMode ? T("В трей","To tray"):T("Выйти","Quit");
                string hint=trayMode ?
                    T("Крестик всегда сворачивает панель в трей. Свет остаётся как есть.",
                      "Always hide the panel in the tray when you click ×. Keep the light as it is."):
                    T("Крестик выключает свет и завершает Softbeam без вопроса.",
                      "Always turn off the light and quit Softbeam when you click ×.");
                var button=UI.At(root,UI.Action(name,hint,delegate { SetCloseChoice(choice); }),255+i*89.5,y+3,89.5,30);
                button.Background=UI.B(s.OnClose==choice ? "#3B3027":"Transparent");
                button.Foreground=UI.B(s.OnClose==choice ? UI.Amber:UI.Sub);
            }
        }

        void RequestClose()
        {
            if (closing || quitting || closePrompt!=null || !IsVisible) return;
            if (s.OnClose==CloseAction.Quit || tray==null || !tray.Visible) { Quit(); return; }
            if (s.OnClose==CloseAction.Tray) { ToTray(); return; }
            ShowClosePrompt();
        }

        void ShowClosePrompt()
        {
            if (closePrompt!=null) return;
            closePrompt=new Grid { Width=W,Height=H,Focusable=true };
            KeyboardNavigation.SetTabNavigation(closePrompt,KeyboardNavigationMode.Cycle);
            KeyboardNavigation.SetControlTabNavigation(closePrompt,KeyboardNavigationMode.Cycle);
            KeyboardNavigation.SetDirectionalNavigation(closePrompt,KeyboardNavigationMode.Cycle);
            root.IsEnabled=false;
            panelHost.Children.Add(closePrompt);
            closePrompt.Children.Add(UI.Box("#B408080E",21));
            var card=UI.Box("#24242B",18);
            card.BorderBrush=UI.B("#53535C");
            card.BorderThickness=new Thickness(1);
            card.Width=404;
            card.Height=244;
            var content=new Grid();
            card.Child=content;
            closePrompt.Children.Add(card);
            string title=T("Закрыть Softbeam?","Close Softbeam?");
            System.Windows.Automation.AutomationProperties.SetName(closePrompt,title);
            UI.At(content,UI.Label(title,21,UI.Text,true),22,16,315,34);
            var info=UI.At(content,UI.Label(T("В трее приложение продолжит работать. При выходе подсветка выключится.",
                "Softbeam keeps running in the tray. Quitting turns off the light."),14,UI.Sub,false),22,55,358,47);
            info.TextWrapping=TextWrapping.Wrap;
            var remember=UI.At(content,UI.Check(T("Запомнить выбор","Remember my choice"),
                T("Использовать выбранное действие при каждом нажатии на ×.",
                  "Use this action every time you click ×."),false),22,106,261,32);
            UI.At(content,UI.Label(T("Можно изменить в «Настройки → Общие».",
                "Change this later in Settings → General."),12.5,UI.Sub,false),52,139,337,22);
            string hide=T("Свернуть в трей","Hide in tray");
            var hideButton=UI.At(content,UI.Action(hide,T("Скрыть панель, сохранив текущее состояние света.",
                "Hide the panel and keep the light as it is."),delegate {
                    FinishClose(CloseAction.Tray,remember.IsChecked==true);
                }),22,177,214,44);
            hideButton.Background=UI.B(UI.Amber);
            hideButton.Foreground=UI.B("#291D10");
            hideButton.IsDefault=true;
            var exit=UI.At(content,UI.Action(T("Выйти","Quit"),T("Выключить свет и закрыть Softbeam.",
                "Turn off the light and quit Softbeam."),delegate {
                    FinishClose(CloseAction.Quit,remember.IsChecked==true);
                }),246,177,134,44);
            exit.Background=UI.B("#37373F");
            exit.Foreground=UI.B(UI.Text);
            var cancel=UI.At(content,UI.Action(T("Отмена","Cancel"),
                T("Вернуться к панели без изменений. Esc","Return to the panel without changes. Esc"),
                DismissClose),350,14,36,36);
            cancel.Content=UI.Icon("M5,5 L19,19 M19,5 L5,19",17,UI.Sub);
            if (IsActive) Keyboard.Focus(closePrompt);
        }

        void DismissClose()
        {
            if (closePrompt==null) return;
            panelHost.Children.Remove(closePrompt);
            closePrompt=null;
            root.IsEnabled=true;
            if (IsActive) Keyboard.Focus(root);
        }

        void FinishClose(CloseAction choice,bool remember)
        {
            DismissClose();
            if (remember) SetCloseChoice(choice);
            if (choice==CloseAction.Tray) ToTray();
            else Quit();
        }

        internal void Quit()
        {
            if (quitting || closing) return;
            quitting=true;
            Close();
        }
    }
}
