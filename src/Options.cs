using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Softbeam
{
    internal sealed partial class Desk
    {
        void BuildOptions()
        {
            UI.At(root,UI.Label(T("Настройки","Settings"),23,UI.Text,true),24,75,405,39);
            UI.At(root,UI.Box("#101014",13),23,120,414,43);
            string[] labels={ T("Общие","General"),T("Клавиши","Shortcuts"),T("Обновления","Updates"),T("Запуск","Startup"),T("Экран","Display") };
            int[] order={0,4,3,1,2};
            int[] sizes={73,70,72,87,106};
            int x=26;
            for (int i=0;i<order.Length;i++)
            {
                int tab=order[i];
                var button=UI.At(root,UI.Action(labels[tab],labels[tab],delegate { section=tab; loginFailed=false; Build(); }),x,123,sizes[i],37);
                x+=sizes[i];
                button.Background=UI.B(section==tab ? "#34343D":"Transparent");
                button.Foreground=UI.B(section==tab ? UI.Text:tab==2 && available!=null ? UI.Amber:UI.Sub);
            }
            if (section==0) BuildGeneral();
            else if (section==1) BuildShortcuts();
            else if (section==3) BuildStartup();
            else if (section==4) BuildBacklight();
            else BuildUpdates();
            UI.At(root,UI.Box("#303037",0),24,621,412,1);
            UI.At(root,UI.Label("Softbeam   /   "+Releases.Current,13,UI.Sub,true),25,648,238,26);
            var done=UI.At(root,UI.Action(T("Готово","Done"),T("Вернуться к свету","Back to lighting"),delegate {options=false;Build();}),
                304,640,133,41);
            done.Background=UI.B(UI.Amber);
            done.Foreground=UI.B("#261B12");
        }

        void BuildGeneral()
        {
            UI.At(root,UI.Label(T("Язык","Language"),15,UI.Text,true),24,179,135,28);
            UI.At(root,UI.Box("#101014",13),181,172,256,40);
            for (int i=0;i<2;++i)
            {
                bool en=i==1;
                string name=en ? "English":"Русский";
                var lang=UI.At(root,UI.Action(name,en ? "Use English":"Перейти на русский",delegate {
                    s.English=en;
                    Build();
                    Changed();
                }),184+i*125,175,125,34);
                lang.Background=UI.B(s.English==en ? "#34343D":"Transparent");
                lang.Foreground=UI.B(s.English==en ? UI.Text:UI.Sub);
            }
            ClosePreferences(222);
            TargetButtons(270);
            var targets=Targets;
            bool taskbar=targets.All(p=>p.ClearTaskbar), follow=targets.All(p=>p.Follow);
            bool anyFollow=targets.Any(p=>p.Follow);
            Option(Both ? 314:280,T("Не закрывать панель задач","Keep the taskbar clear"),
                T("Свет доходит до панели задач. Отключи, чтобы продлить его до края экрана.",
                  "Stop at the taskbar. Turn this off to extend the light all the way to the screen edge."),
                taskbar,delegate { s.Modify(screens,p=>p.ClearTaskbar=!taskbar); Changed(); Build(); },
                !taskbar && targets.Any(p=>p.ClearTaskbar));
            Option(Both ? 393:370,T("Просвет вокруг курсора","Clear area around pointer"),
                T("Свет отступает от указателя, чтобы было видно, куда нажать.",
                  "The light fades around the pointer so you can see what you’re clicking."),
                follow,delegate { s.Modify(screens,p=>p.Follow=!follow); Changed(); Build(); },!follow && anyFollow);
            Dial radius=null;
            radius=UI.At(root,new Dial(4,T("Радиус просвета","Clear area radius"),
                T("Размер прозрачной области с мягким краем в точках экрана.",
                  "Size of the clear area including its soft edge, in display-independent units."),
                50,200,5,delegate(int value) {
                    if (value==Current.Radius) return;
                    s.Modify(screens,p=>p.Radius=value);
                    radius.Set(value,anyFollow);
                    Changed();
                }),24,Both ? 470:455,412,56);
            radius.Set(Current.Radius,anyFollow,Range(targets,p=>p.Radius));
            radius.Opacity=anyFollow ? 1:0.55;
            Option(535,T("Исключать свет из записи","Exclude light from capture"),
                (s.Exclude && captureFailed) ?
                    T("Windows не удалось скрыть подсветку. Проверь предпросмотр записи.",
                        "Windows could not exclude the light. Check your recording preview.") :
                    T("Работает в совместимых приложениях. Перед показом экрана проверь результат.",
                        "Works in compatible apps. Check the preview before sharing your screen."),
                s.Exclude,delegate { s.Exclude=!s.Exclude; Changed(); Build(); });
        }

        void BuildShortcuts()
        {
            Option(193,T("Горячие клавиши","Global shortcuts"),
                T("Работают и со свёрнутой панелью. Занятые сочетания отмечены в списке.",
                  "Work even with the panel hidden. Conflicts are marked below."),
                s.Keys,delegate { s.Keys=!s.Keys; RegisterKeys(); Changed(); Build(); });
            UI.At(root,UI.Box("#24242B",15),23,298,414,164);
            string[] actions={
                T("Включить или выключить","Toggle light"),
                T("Показать панель","Show panel"),
                T("Ярче на 5 %","Raise by 5%"),
                T("Темнее на 5 %","Lower by 5%")
            };
            for (int i=0;i<4;i++)
            {
                double y=315+i*34;
                string key=shortcutNames[i];
                bool taken=s.Keys && !registered[i];
                if (taken) key+=T(" · занято"," · busy");
                UI.At(root,UI.Label(actions[i],13,UI.Text,false),39,y,192,23);
                UI.At(root,UI.Label(key,13,taken ? "#FF9384":s.Keys ? UI.Amber:UI.Sub,true),230,y,191,23).TextAlignment=TextAlignment.Right;
            }
            var help=UI.At(root,UI.Label(T("В трее левая кнопка открывает панель, правая открывает меню, средняя переключает свет. Esc на главной панели выключает свет.",
                "In the tray, left-click to show the panel, right-click for the menu or middle-click to toggle the light. Esc on the main panel turns the light off."),13,UI.Sub,false),
                24,481,407,84);
            help.TextWrapping=TextWrapping.Wrap;
        }

        Button Option(double y,string name,string hint,bool enabled,Action action,bool mixed=false)
        {
            UI.At(root,UI.Label(name,15,UI.Text,true),24,y,340,26);
            var copy=UI.At(root,UI.Label(hint,13,UI.Sub,false),24,y+28,351,section==0 ? 48:55);
            copy.TextWrapping=TextWrapping.Wrap;
            if (mixed) hint=T("На экранах разные настройки. Нажми, чтобы включить на всех.",
                "Displays have different settings. Click to enable on all displays.");
            var button=UI.At(root,UI.Action(name,hint,action),379,y-5,61,40);
            var track=UI.Box(enabled ? UI.Amber:"#43434C",13);
            track.Width=46;
            track.Height=26;
            var thumb=UI.Box(mixed ? UI.Amber:enabled ? "#2D2218":"#F9FAFA",10);
            thumb.Width=thumb.Height=20;
            thumb.HorizontalAlignment=mixed ? HorizontalAlignment.Center:enabled ? HorizontalAlignment.Right:HorizontalAlignment.Left;
            thumb.Margin=new Thickness(3);
            track.Child=thumb;
            button.Content=track;
            return button;
        }
    }
}
