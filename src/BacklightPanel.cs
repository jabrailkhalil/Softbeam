using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Softbeam
{
    internal sealed partial class Desk
    {
        Dictionary<string,PanelEndpoint> outputs=new Dictionary<string,PanelEndpoint>();
        readonly Dictionary<string,PanelReport> readings=new Dictionary<string,PanelReport>();
        readonly DispatcherTimer monitorPoll=new DispatcherTimer { Interval=TimeSpan.FromSeconds(4) };
        readonly DispatcherTimer monitorDelay=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(280) };
        BacklightSessions hardware;
        Task jobs=Task.FromResult(0);
        string selectedMonitor,requestKey="",probing;
        int sequence;
        TextBlock monitorState,monitorHelp;
        Button boostToggle;
        Dial boostLevel,desktopShade;
        bool hardwareWarning;

        void InitBacklight()
        {
            hardware=new BacklightSessions(Path.GetDirectoryName(settingsPath));
            monitorDelay.Tick+=delegate { monitorDelay.Stop(); SyncHardware(true); };
            monitorPoll.Tick+=delegate { if (jobs.IsCompleted && !monitorDelay.IsEnabled) SyncHardware(true); };
        }

        void RefreshHardware(bool reconcile)
        {
            try { outputs=PhysicalDisplays.List(); }
            catch (Exception) { outputs.Clear(); }
            readings.Clear();
            probing=null;
            if (reconcile) SyncHardware(true);
        }

        void StopHardware()
        {
            monitorDelay.Stop();
            monitorPoll.Stop();
            ScheduleHardware(new Dictionary<string,int>(),!closing && options && section==4 ? selectedMonitor:null);
            requestKey="";
        }

        void FinishHardware()
        {
            // The final restore runs independently of the WPF message loop.
            try { jobs.Wait(TimeSpan.FromSeconds(3)); }
            catch (AggregateException) { }
        }

        void SyncHardware(bool refresh)
        {
            if (closing) return;
            var requests=new Dictionary<string,int>();
            if (active)
                foreach (var panel in outputs.Values)
                {
                    var setting=s.Hardware(panel.Key);
                    if (setting.Enabled && layers.ContainsKey(panel.Display))
                        requests[panel.Key]=setting.Target;
                }
            monitorPoll.IsEnabled=requests.Count>0;
            ApplyShades();
            string key=String.Join(";",requests.OrderBy(x=>x.Key).Select(x=>x.Key+"="+x.Value));
            if (!refresh && key==requestKey && !(options && section==4 &&
                selectedMonitor!=null && probing!=selectedMonitor && !readings.ContainsKey(selectedMonitor))) return;
            requestKey=key;
            string probe=options && section==4 ? selectedMonitor:null;
            ScheduleHardware(requests,probe);
        }

        void ScheduleHardware(Dictionary<string,int> requests,string probe)
        {
            int number=++sequence;
            var devices=outputs.Values.ToArray();
            probing=probe;
            jobs=jobs.ContinueWith(delegate {
                Dictionary<string,PanelReport> result;
                try { result=hardware.Update(devices,requests,probe); }
                catch (Exception) { result=new Dictionary<string,PanelReport>(); }
                if (Dispatcher.HasShutdownStarted) return;
                Dispatcher.BeginInvoke(new Action(delegate {
                    if (closing || sequence!=number) return;
                    probing=null;
                    foreach (var panel in devices)
                    {
                        PanelReport report;
                        if (result.TryGetValue(panel.Key,out report)) readings[panel.Key]=report;
                        else if (!requests.ContainsKey(panel.Key)) readings.Remove(panel.Key);
                    }
                    ApplyShades();
                    bool failed=result.Values.Any(r=>r.State==PanelStatus.RestorePending);
                    if (failed && !hardwareWarning)
                        Warn(T("Монитор не ответил. Проверь яркость в Monitorian.",
                               "The monitor didn’t respond. Check its brightness in Monitorian."));
                    hardwareWarning=failed;
                    if (options && section==4) UpdateMonitorStatus();
                }));
            },TaskScheduler.Default);
        }

        void ApplyShades()
        {
            foreach (var layer in layers)
            {
                PanelEndpoint device;
                PanelReport report;
                int shade=0;
                if (outputs.TryGetValue(layer.Key,out device) && readings.TryGetValue(device.Key,out report) &&
                    report.State==PanelStatus.Raised && s.Hardware(device.Key).Enabled &&
                    ((LightSurface)layer.Value.Content).Mode!=Shape.Box)
                    shade=s.Hardware(device.Key).Shade;
                layer.Value.DimDesktop(shade);
            }
        }

        void OpenBacklight()
        {
            selectedMonitor=null;
            options=true;
            section=4;
            Build();
        }

        void UpdateMonitorStatus()
        {
            if (monitorState==null || monitorHelp==null) return;
            PanelReport report;
            var device=outputs.Values.FirstOrDefault(x=>x.Key==selectedMonitor);
            if (device==null) return;
            var setting=s.Hardware(device.Key);
            string info;
            string note=T("Настройки действуют только на выбранный монитор. Изменения через Monitorian сохранятся.",
                          "These settings apply to this monitor only. Adjustments in Monitorian are preserved.");
            bool alert=false;
            if (!readings.TryGetValue(device.Key,out report))
                info=T("Проверяю управление яркостью…","Checking brightness controls…");
            else if (report.State==PanelStatus.Unavailable || report.State==PanelStatus.RestorePending)
            {
                alert=true;
                info=report.State==PanelStatus.RestorePending ?
                    T("Не удалось вернуть яркость. Проверь её в Monitorian.","Couldn’t restore brightness. Check Monitorian.") :
                    device.Protocol=="WMI" ? T("Windows не предоставила управление яркостью этого дисплея.","Windows did not provide brightness control for this panel.") :
                    T("Монитор не ответил по DDC/CI. Проверь настройки монитора.","No DDC/CI response. Check the monitor’s settings.");
                note=setting.Enabled ?
                    T("Рамка работает без затемнения. Для повтора выключи и снова включи усиление.",
                      "The light works without dimming. Turn boost off and on to retry.") :
                    T("Рамка работает без затемнения. Выбери экран ещё раз для повторной проверки.",
                      "The light works without dimming. Select the display again to retry.");
            }
            else if (report.State==PanelStatus.Manual)
            {
                info=T("Яркость изменена вручную. Сохраню ","Manual adjustment. Keeping ")+report.Value+"%.";
                note=T("Чтобы вернуть усиление, выключи и снова включи его на этом экране.",
                       "To resume, turn the boost off and on again for this display.");
            }
            else if (report.State==PanelStatus.Raised)
            {
                info=T("Сейчас ","Now ")+report.Value+T("%. После выключения света вернётся ","%. Turning off the light restores ")+report.Original+"%.";
                note=T("Если изменить яркость через Monitorian, Softbeam оставит выбранное тобой значение.",
                       "If you change brightness in Monitorian, Softbeam will keep your new setting.");
            }
            else
            {
                info=T("Сейчас ","Currently ")+report.Value+"%.";
                if (!setting.Enabled)
                    info+=T(" Усиление выключено."," Boost is off.");
                else if (report.Value<setting.Target)
                    info+=T(" Со светом яркость поднимется до "," With the light on, brightness will rise to ")+setting.Target+"%.";
                if (setting.Enabled && !s.OnScreen(device.Display,device.Display==screens[0].DeviceName).HasValue)
                    note=T("Включи свет на этом экране на главной панели, чтобы применить усиление.",
                           "Select this display for lighting on the main panel to apply the boost.");
                else if (setting.Enabled && report.Value>=setting.Target)
                    note=T("Яркость уже не ниже заданной. Softbeam оставит монитор и рабочий стол без изменений.",
                           "Brightness is already at or above the target. No boost or dimming is needed.");
            }
            monitorState.Text=info;
            monitorState.Foreground=UI.B(alert ? UI.Amber:UI.Sub);
            monitorHelp.Text=note;
            boostToggle.IsEnabled=setting.Enabled || (report!=null && report.State==PanelStatus.Idle);
            bool editable=setting.Enabled && (report==null || report.State!=PanelStatus.Manual);
            foreach (var dial in new[]{boostLevel,desktopShade})
            {
                dial.IsEnabled=editable;
                dial.Opacity=editable ? 1:0.55;
            }
        }

        void BuildBacklight()
        {
            var list=screens.Where(x=>outputs.ContainsKey(x.DeviceName)).Select(x=>outputs[x.DeviceName]).ToArray();
            if (list.Length==0)
            {
                var error=UI.At(root,UI.Label(T("Не удалось определить отдельный монитор. Проверь подключение. Если экраны дублируются, выбери режим расширения рабочего стола.",
                    "No individual display found. Check the connection and use an extended desktop if displays are mirrored."),14,UI.Sub,false),25,207,405,155);
                error.TextWrapping=TextWrapping.Wrap;
                return;
            }
            var choice=list.FirstOrDefault(p=>p.Key==selectedMonitor) ?? list.FirstOrDefault(p=>p.Display==s.Target) ?? list[0];
            selectedMonitor=choice.Key;
            var setting=s.Hardware(choice.Key);
            UI.At(root,UI.Box("#101014",13),23,179,414,42);
            int count=list.Length>3 ? 1:list.Length;
            for (int i=0;i<count;i++)
            {
                bool cycle=list.Length>3;
                int index=cycle ? Array.IndexOf(list,choice):i;
                var panel=list[index];
                var next=cycle ? list[(index+1)%list.Length]:panel;
                string name=T("Экран ","Display ")+(1+Array.FindIndex(screens,x=>x.DeviceName==panel.Display))+(cycle ? "   ›":"");
                var button=UI.At(root,UI.Action(name,cycle ? T("Следующий экран","Next display"):panel.Name,delegate {
                    selectedMonitor=next.Key;
                    PanelReport existing;
                    if (readings.TryGetValue(selectedMonitor,out existing) && existing.State!=PanelStatus.Raised)
                        readings.Remove(selectedMonitor);
                    Build();
                }),26+408.0*i/count,182,408.0/count,36);
                button.Background=UI.B(panel==choice ? "#3B3027":"Transparent");
                button.Foreground=UI.B(panel==choice ? UI.Amber:UI.Sub);
            }
            var title=UI.At(root,UI.Label(choice.Name,16,UI.Text,true),25,236,319,29);
            UI.Tip(title,choice.Name,choice.Name);
            UI.At(root,UI.Label(choice.Protocol,13,UI.Sub,true),350,239,84,24).TextAlignment=TextAlignment.Right;
            monitorState=UI.At(root,UI.Label("",13,UI.Sub,false),25,267,407,45);
            monitorState.TextWrapping=TextWrapping.Wrap;
            boostToggle=Option(320,T("Усилить свет на этом экране","Boost light on this display"),
                T("Временно поднять яркость монитора. Оставь затемнение на 0%, чтобы сохранить рабочий стол светлым.",
                  "Temporarily raise monitor brightness. Leave dimming at 0% to keep the desktop clear."),setting.Enabled,delegate {
                    setting.Enabled=!setting.Enabled;
                    QueueSave();
                    SyncHardware(true);
                    Build();
                });
            bool init=true;
            boostLevel=UI.At(root,new Dial(0,T("Яркость монитора","Monitor brightness"),
                T("Только повышает яркость. Более высокое значение останется как есть.",
                  "Only raises brightness. A higher setting is left alone."),1,100,1,delegate(int value) {
                    if (init) return;
                    setting.Target=value;
                    boostLevel.Set(value,true);
                    UpdateMonitorStatus();
                    QueueSave();
                    monitorDelay.Stop();
                    monitorDelay.Start();
                }),24,399,412,54);
            desktopShade=UI.At(root,new Dial(0,T("Затемнение рабочего стола","Desktop dimming"),
                T("Приглушает рабочую область, сохраняя свет рамки. Не влияет на софтбокс.",
                  "Dims the desktop without dimming the light. Does not affect Softbox."),0,70,1,delegate(int value) {
                    if (init) return;
                    setting.Shade=value;
                    desktopShade.Set(value,true);
                    QueueSave();
                    ApplyShades();
                }),24,469,412,54);
            boostLevel.Set(setting.Target,setting.Enabled);
            desktopShade.Set(setting.Shade,setting.Enabled);
            init=false;
            monitorHelp=UI.At(root,UI.Label("",13,UI.Sub,false),25,545,410,67);
            monitorHelp.TextWrapping=TextWrapping.Wrap;
            UpdateMonitorStatus();
            if (!readings.ContainsKey(choice.Key) && probing!=choice.Key) SyncHardware(true);
        }
    }
}
