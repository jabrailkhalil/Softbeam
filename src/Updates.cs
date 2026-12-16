using System;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace Softbeam
{
    internal static class Releases
    {
        internal const string Feed="https://api.github.com/repos/jabrailkhalil/Softbeam/releases/latest";
        internal const string Asset="Softbeam.exe";
        internal static readonly Version Current=new Version(typeof(Releases).Assembly.GetName().Version.ToString(3));
        public sealed class FileInfo { public string name {get;set;} public string state {get;set;} }
        public sealed class Metadata
        {
            public string tag_name {get;set;}
            public bool? draft {get;set;}
            public bool? prerelease {get;set;}
            public FileInfo[] assets {get;set;}
        }

        internal static Version Parse(string tag)
        {
            Version version;
            return tag!=null && Regex.IsMatch(tag,@"\Av(0|[1-9][0-9]{0,5})(\.(0|[1-9][0-9]{0,5})){2}\z")
                && Version.TryParse(tag.Substring(1),out version) ? version : null;
        }

        internal static Version Decode(string json)
        {
            var info=new JavaScriptSerializer {MaxJsonLength=1024*1024, RecursionLimit=24}.Deserialize<Metadata>(json);
            if (info==null || info.prerelease!=false || info.draft!=false || info.assets==null ||
                !info.assets.Any(x=>x!=null && x.name==Asset && x.state=="uploaded")) return null;
            return Parse(info.tag_name);
        }

        internal static async Task<Version> Latest()
        {
            using (var http=new HttpClient(new HttpClientHandler { UseCookies=false,AllowAutoRedirect=false }))
            {
                http.Timeout=TimeSpan.FromSeconds(12);
                http.MaxResponseContentBufferSize=1024*1024;
                http.DefaultRequestHeaders.UserAgent.ParseAdd("Softbeam/"+Current);
                http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
                string json=await http.GetStringAsync(Feed).ConfigureAwait(false);
                return Decode(json);
            }
        }

        internal static bool Show(Version version,Settings settings,bool manual)
        {
            return version!=null && version>Current && (manual || (settings.Reminders && settings.Skipped!="v"+version));
        }

        // No server-supplied link is ever executed. The browser only opens this HTTPS GitHub asset.
        internal static string Url(Version version)
        {
            return "https://github.com/jabrailkhalil/Softbeam/releases/download/v"+version+"/"+Asset;
        }
    }

    internal sealed partial class Desk
    {
        readonly DispatcherTimer updateTimer=new DispatcherTimer { Interval=TimeSpan.FromMinutes(15) };
        bool started,checking,checkedOnce,failedCheck;
        int section;
        Version available;
        Button updateBadge;

        internal void StartUpdates()
        {
            if (started) return;
            started=true;
            updateTimer.Tick+=delegate { CheckUpdates(false); };
            updateTimer.Start();
            tray.BalloonTipClicked+=delegate { if (available!=null) OpenUpdates(); };
            CheckUpdates(false);
        }

        void OpenUpdates()
        {
            DismissClose();
            options=true;
            section=2;
            Build();
            OpenPanel();
        }

        void RefreshNotice()
        {
            if (options && section==2) Build();
            else if (!options && updateBadge!=null)
                updateBadge.Visibility=available!=null ? Visibility.Visible:Visibility.Collapsed;
        }

        async void CheckUpdates(bool manual)
        {
            if (closing || checking || (!manual && (!s.Reminders || DateTime.UtcNow<s.NextCheck))) return;
            checking=true;
            if (manual) { failedCheck=false; RefreshNotice(); }
            Version candidate=null;
            try { candidate=await Releases.Latest(); }
            catch (Exception) { /* Connectivity and malformed responses cannot interrupt the light. */ }
            checking=false;
            if (closing || (!manual && !s.Reminders)) return;
            s.NextCheck=DateTime.UtcNow.AddHours(candidate==null ? 1:24);
            QueueSave();
            if (candidate==null)
            {
                if (manual) failedCheck=true;
            }
            else
            {
                checkedOnce=true;
                failedCheck=false;
                bool notify=available!=candidate;
                available=Releases.Show(candidate,s,manual) ? candidate:null;
                if (available!=null && !manual && notify && !IsVisible && tray!=null)
                    tray.ShowBalloonTip(7000,"Softbeam "+available,
                        T("Вышла новая версия. Нажми, чтобы посмотреть варианты.","Update available. Click to see your options."),
                        Forms.ToolTipIcon.Info);
            }
            RefreshNotice();
        }

        void Later(bool skip)
        {
            if (available==null) return;
            if (skip) s.Skipped="v"+available;
            else if (s.Skipped=="v"+available) s.Skipped="";
            s.NextCheck=DateTime.UtcNow.AddDays(1);
            checkedOnce=false;
            available=null;
            QueueSave();
            RefreshNotice();
        }

        void Download()
        {
            if (available==null) return;
            try
            {
                Process.Start(new ProcessStartInfo(Releases.Url(available)) {UseShellExecute=true});
                Later(false);
            }
            catch (Exception)
            {
                Warn(T("Не удалось открыть GitHub в браузере.","Could not open GitHub in your browser."));
            }
        }

        void BuildUpdates()
        {
            Option(193,T("Напоминать о новых версиях","Remind me about updates"),
                T("Раз в сутки Softbeam проверяет релизы на GitHub. Загрузку и установку запускаешь только ты.",
                  "Softbeam checks GitHub once a day. You choose when to download and install."),
                s.Reminders,delegate {
                    s.Reminders=!s.Reminders;
                    if (!s.Reminders) available=null;
                    QueueSave(); Build();
                    if (s.Reminders) CheckUpdates(false);
                });
            UI.At(root,UI.Box("#24242B",16),23,302,414,available!=null ? 226:177);
            if (available!=null)
            {
                UI.At(root,UI.Label(T("Доступна версия ","Update available  ")+available,19,UI.Text,true),41,317,378,35);
                var hint=UI.At(root,UI.Label(T("Браузер скачает Softbeam.exe. Для замены файла сначала закрой Softbeam.",
                    "Your browser will download Softbeam.exe. Quit Softbeam before replacing the file."),13,UI.Sub,false),41,358,370,49);
                hint.TextWrapping=TextWrapping.Wrap;
                var dl=UI.At(root,UI.Action(T("Скачать с GitHub","Download from GitHub"),Releases.Url(available),Download),41,417,378,43);
                dl.Foreground=UI.B("#261B12"); dl.Background=UI.B(UI.Amber);
                UI.At(root,UI.Action(T("Напомнить завтра","Remind me tomorrow"),T("Напомнить через сутки","Remind me in 24 hours"),
                    delegate { Later(false); }),35,471,194,41);
                UI.At(root,UI.Action(T("Пропустить версию","Skip this version"),
                    T("Напомнить только о следующей версии","Only notify me about the next version"),delegate { Later(true); }),229,471,195,41);
            }
            else
            {
                string state=checking ? T("Проверяю GitHub…","Checking GitHub…") :
                    failedCheck ? T("GitHub недоступен","GitHub is unavailable") :
                    s.Skipped!="" && Releases.Parse(s.Skipped)>Releases.Current ? T("Пропущена версия ","Skipped ")+s.Skipped:
                    checkedOnce ? T("Установлена последняя версия","You’re up to date") : T("Проверка обновлений","Check for updates");
                UI.At(root,UI.Label(state,18,UI.Text,true),41,318,378,35);
                UI.At(root,UI.Label(T("Текущая версия   ","Installed version   ")+Releases.Current,14,UI.Sub,false),41,355,378,26);
                string title=T("Проверить сейчас","Check now");
                var check=UI.At(root,UI.Action(title,T("Проверить и пропущенные релизы","Check even skipped releases"),
                    delegate { CheckUpdates(true); }),41,410,378,43);
                check.Background=UI.B("#3B3027"); check.Foreground=UI.B(UI.Amber);
                check.IsEnabled=!checking;
            }
            var help=UI.At(root,UI.Label(T("При ручной проверке можно скачать и пропущенную версию.",
                "A manual check also shows releases you’ve skipped."),13,UI.Sub,false),24,551,408,52);
            help.TextWrapping=TextWrapping.Wrap;
        }
    }
}
