using System;
using System.Windows;
using System.Windows.Controls;

namespace Softbeam
{
    internal sealed partial class Desk
    {
        void BuildOptions()
        {
            UI.At(root,UI.Label(T("Настройки","Settings"),23,UI.Text,true),24,75,405,39);
            UI.At(root,UI.Label(T("Язык","Language"),15,UI.Text,true),24,136,135,28);
            UI.At(root,UI.Box("#101014",13),181,126,256,43);
            for (int i=0;i<2;++i)
            {
                bool en=i==1;
                string name=en ? "English":"Русский";
                var lang=UI.At(root,UI.Action(name,en ? "Use English":"Перейти на русский",delegate {
                    s.English=en;
                    Build();
                    Changed();
                }),184+i*125,129,125,37);
                lang.Background=UI.B(s.English==en ? "#34343D":"Transparent");
                lang.Foreground=UI.B(s.English==en ? UI.Text:UI.Sub);
            }
            Option(193,T("Исключать свет из записи","Exclude light from capture"),
                (s.Exclude && captureFailed) ?
                    T("Windows не удалось скрыть подсветку. Проверь предпросмотр записи.",
                        "Windows could not exclude the light. Check your recording preview.") :
                    T("Работает в совместимых приложениях. Перед показом экрана проверь результат.",
                        "Works in compatible apps. Check the preview before sharing your screen."),
                s.Exclude,delegate { s.Exclude=!s.Exclude; Changed(); Build(); });
            Option(295,T("Горячие клавиши","Global shortcuts"),
                T("Работают и со свёрнутой панелью. Занятые сочетания отмечены в списке.",
                  "Work even with the panel hidden. Conflicts are marked below."),
                s.Keys,delegate { s.Keys=!s.Keys; RegisterKeys(); Changed(); Build(); });
            UI.At(root,UI.Box("#24242B",15),23,395,414,164);
            string[] actions={
                T("Включить или выключить","Toggle light"),
                T("Показать панель","Show panel"),
                T("Ярче на 5 %","Raise by 5%"),
                T("Темнее на 5 %","Lower by 5%")
            };
            for (int i=0;i<4;i++)
            {
                double y=413+i*34;
                string key=shortcutNames[i];
                bool taken=s.Keys && !registered[i];
                if (taken) key+=T(" · занято"," · busy");
                UI.At(root,UI.Label(actions[i],13,UI.Text,false),39,y,192,23);
                UI.At(root,UI.Label(key,13,taken ? "#FF9384":s.Keys ? UI.Amber:UI.Sub,true),230,y,191,23).TextAlignment=TextAlignment.Right;
            }
            var help=UI.At(root,UI.Label(T("В трее левая кнопка открывает панель, правая переключает свет. Esc на панели выключает свет.",
                "In the tray, left-click to open the panel or right-click to toggle the light. Esc on the main panel turns it off."),13,UI.Sub,false),
                24,578,407,58);
            help.TextWrapping=TextWrapping.Wrap;
            UI.At(root,UI.Label("Softbeam   /   1.0.0",13,UI.Sub,true),25,651,199,26);
            var done=UI.At(root,UI.Action(T("Готово","Done"),T("Вернуться к свету","Back to lighting"),delegate {options=false;Build();}),
                304,640,133,41);
            done.Background=UI.B(UI.Amber);
            done.Foreground=UI.B("#261B12");
        }

        void Option(double y,string name,string hint,bool enabled,Action action)
        {
            UI.At(root,UI.Label(name,15,UI.Text,true),24,y,340,26);
            var copy=UI.At(root,UI.Label(hint,13,UI.Sub,false),24,y+31,360,61);
            copy.TextWrapping=TextWrapping.Wrap;
            var button=UI.At(root,UI.Action(name,hint,action),379,y-5,61,40);
            var track=UI.Box(enabled ? UI.Amber:"#43434C",13);
            track.Width=46;
            track.Height=26;
            var thumb=UI.Box(enabled ? "#2D2218":"#F9FAFA",10);
            thumb.Width=thumb.Height=20;
            thumb.HorizontalAlignment=enabled ? HorizontalAlignment.Right:HorizontalAlignment.Left;
            thumb.Margin=new Thickness(3);
            track.Child=thumb;
            button.Content=track;
        }
    }
}
