using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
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
        internal const string Signature="Softbeam.exe.sig";
        internal const string Archive="Softbeam-Windows.zip";
        internal const string Page="https://github.com/jabrailkhalil/Softbeam/releases";
        internal static readonly Version Current=new Version(typeof(Releases).Assembly.GetName().Version.ToString(3));
        public sealed class FileInfo
        {
            public string name {get;set;}
            public string state {get;set;}
            public string digest {get;set;}
            public long size {get;set;}
            public bool Usable {
                get {
                    return state=="uploaded" && size>0 && size<=UpdatePackage.Limit && digest!=null &&
                        Regex.IsMatch(digest,@"\Asha256:[0-9a-f]{64}\z");
                }
            }
        }
        internal sealed class Offer
        {
            internal readonly Version Version;
            internal readonly FileInfo Exe, Zip, Proof;
            string signedDigest;
            internal Offer(Version version,FileInfo exe,FileInfo zip,FileInfo proof=null)
            {
                Version=version; Exe=exe; Zip=zip; Proof=proof;
            }
            internal bool HasProof {
                get {
                    return Exe!=null && Exe.name==Asset && Exe.Usable && Proof!=null &&
                        Proof.name==Signature && Proof.Usable && Proof.size==64;
                }
            }
            internal void CheckProof(byte[] signature)
            {
                signedDigest=null;
                if (!HasProof || signature==null || signature.Length!=64) return;
                UpdatePackage.Validate(Proof,signature);
                var hash=new byte[32];
                for (int i=0;i<hash.Length;i++) hash[i]=Convert.ToByte(Exe.digest.Substring(7+i*2,2),16);
                if (UpdateKey.Verify(hash,signature)) signedDigest=Exe.digest;
            }
            internal bool CanInstall { get { return HasProof && signedDigest==Exe.digest; } }
            public override string ToString() { return Version.ToString(); }
        }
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

        internal static Offer Decode(string json)
        {
            var info=new JavaScriptSerializer {MaxJsonLength=1024*1024, RecursionLimit=24}.Deserialize<Metadata>(json);
            if (info==null || info.prerelease!=false || info.draft!=false || info.assets==null) return null;
            var version=Parse(info.tag_name);
            var exe=info.assets.Where(x=>x!=null && x.name==Asset).ToArray();
            var zip=info.assets.Where(x=>x!=null && x.name==Archive).ToArray();
            var proof=info.assets.Where(x=>x!=null && x.name==Signature).ToArray();
            if (version==null || exe.Length!=1 || exe[0].state!="uploaded" || zip.Length>1 || proof.Length>1) return null;
            return new Offer(version,exe[0],zip.FirstOrDefault(),proof.FirstOrDefault());
        }

        internal static async Task<Offer> Latest()
        {
            using (var http=new HttpClient(new HttpClientHandler { UseCookies=false,AllowAutoRedirect=false }))
            {
                http.Timeout=TimeSpan.FromSeconds(12);
                http.MaxResponseContentBufferSize=1024*1024;
                http.DefaultRequestHeaders.UserAgent.ParseAdd("Softbeam/"+Current);
                http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
                string json=await http.GetStringAsync(Feed).ConfigureAwait(false);
                var offer=Decode(json);
                if (offer!=null && offer.Version>Current && offer.HasProof)
                {
                    using (var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(12)))
                    {
                        byte[] signature=await UpdatePackage.DownloadAsset(offer.Version,offer.Proof,null,timeout.Token).ConfigureAwait(false);
                        offer.CheckProof(signature);
                    }
                }
                return offer;
            }
        }

        internal static bool Show(Version version,Settings settings,bool manual)
        {
            return version!=null && version>Current && (manual || (settings.Reminders && settings.Skipped!="v"+version));
        }

        // All links are derived from a validated numeric version, never from URL fields in the response.
        internal static string Url(Version version)
        {
            return Page+"/download/v"+version+"/"+Asset;
        }
    }

    internal sealed partial class Desk
    {
        readonly DispatcherTimer updateTimer=new DispatcherTimer { Interval=TimeSpan.FromMinutes(15) };
        bool started,checking,checkedOnce,failedCheck;
        int section;
        Releases.Offer available;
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
            if (closing || checking || updateBusy || ready!=null || (!manual && (!s.Reminders || DateTime.UtcNow<s.NextCheck))) return;
            checking=true;
            if (manual) { failedCheck=false; RefreshNotice(); }
            Releases.Offer candidate=null;
            try { candidate=await Releases.Latest(); }
            catch (Exception) { /* Connectivity and malformed responses cannot interrupt the light. */ }
            checking=false;
            if (closing || updateBusy || ready!=null || (!manual && !s.Reminders)) return;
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
                bool notify=available==null || available.Version!=candidate.Version;
                available=Releases.Show(candidate.Version,s,manual) ? candidate:null;
                updateMessage=null;
                if (available!=null && !manual && notify && !IsVisible && tray!=null)
                    tray.ShowBalloonTip(7000,"Softbeam "+available,
                        T("Вышла новая версия. Нажми, чтобы посмотреть варианты.","Update available. Click to see your options."),
                        Forms.ToolTipIcon.Info);
            }
            RefreshNotice();
        }

        void Later(bool skip)
        {
            if (available==null || updateBusy || ready!=null) return;
            if (skip) s.Skipped="v"+available;
            else if (s.Skipped=="v"+available) s.Skipped="";
            s.NextCheck=DateTime.UtcNow.AddDays(1);
            checkedOnce=false;
            available=null;
            updateMessage=null;
            QueueSave();
            RefreshNotice();
        }

        CancellationTokenSource transfer;
        bool installing,readingLocal;
        long progressSize;
        bool updateBusy { get { return transfer!=null; } }
        UpdatePackage ready;
        string updateMessage;
        int progressValue;
        Border progressFill;
        TextBlock progressText,progressBytes;

        void Browse(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute=true }); }
            catch (Exception) { Warn(T("Не удалось открыть GitHub в браузере.","Could not open GitHub in your browser.")); }
        }

        void ChooseFile()
        {
            if (updateBusy || ready!=null || available==null) return;
            var dialog=new Microsoft.Win32.OpenFileDialog {
                Title=T("Выбрать обновление Softbeam","Choose a Softbeam update"),
                Filter=T("Пакет Softbeam (*.exe, *.zip)|*.exe;*.zip","Softbeam update (*.exe, *.zip)|*.exe;*.zip"),
                Multiselect=false,CheckFileExists=true,RestoreDirectory=true
            };
            if (dialog.ShowDialog(this)==true) FetchUpdate(dialog.FileName);
        }

        void CancelDownload()
        {
            if (installing) return;
            if (transfer!=null) transfer.Cancel();
            else { ready=null; updateMessage=null; RefreshNotice(); }
        }

        void ShowProgress(int value)
        {
            progressValue=value;
            if (progressSize<=0) return;
            if (progressFill!=null) progressFill.Width=376.0*value/progressSize;
            if (progressText!=null) progressText.Text=100L*value/progressSize+"%";
            if (progressBytes!=null) progressBytes.Text=String.Format("{0:0.#} / {1:0.#} "+T("КиБ","KiB"),
                value/1024.0,progressSize/1024.0);
        }

        async void FetchUpdate(string localFile)
        {
            var offer=available;
            if (offer==null || !offer.CanInstall || updateBusy || ready!=null || closing) return;
            var op=new CancellationTokenSource();
            transfer=op;
            readingLocal=localFile!=null;
            progressSize=readingLocal && offer.Zip!=null && String.Equals(Path.GetExtension(localFile),".zip",
                StringComparison.OrdinalIgnoreCase) ? offer.Zip.size : offer.Exe.size;
            progressValue=0;
            updateMessage=null;
            RefreshNotice();
            var progress=new Progress<int>(value=>{
                if (transfer==op && !closing && !op.IsCancellationRequested) ShowProgress(value);
            });
            using (var deadline=CancellationTokenSource.CreateLinkedTokenSource(op.Token))
            {
                deadline.CancelAfter(TimeSpan.FromSeconds(90));
                try
                {
                    var package=await Task.Run(()=>localFile==null ?
                        UpdatePackage.Download(offer,progress,deadline.Token):
                        UpdatePackage.FromFile(offer,localFile,progress,deadline.Token));
                    if (!closing && !deadline.IsCancellationRequested && available==offer) ready=package;
                }
                catch (InvalidDataException) {
                    updateMessage=T("Файл не совпадает с релизом. Выбери EXE или ZIP для Windows именно этой версии.",
                        "This file doesn’t match the release. Choose the Windows EXE or ZIP for this version.");
                }
                catch (Exception) {
                    updateMessage=readingLocal ? T("Не удалось прочитать файл. Выбери другой файл.","Couldn’t read this file. Choose a different file.") :
                        T("Не удалось скачать обновление. Попробуй ещё раз или скачай файл с GitHub.",
                          "Download failed. Try again or download the file from GitHub.");
                }
                finally
                {
                    if (op.IsCancellationRequested) updateMessage=null;
                    else if (deadline.IsCancellationRequested)
                        updateMessage=T("Время ожидания истекло. Попробуй ещё раз.","The request timed out. Try again.");
                    transfer=null;
                    op.Dispose();
                    if (!closing) RefreshNotice();
                }
            }
        }

        async void ApplyUpdate()
        {
            var package=ready;
            if (package==null || package.Release!=available || updateBusy || closing) return;
            var exe=System.Reflection.Assembly.GetExecutingAssembly().Location;
            var op=new CancellationTokenSource();
            transfer=op;
            installing=true;
            ready=null;
            RefreshNotice();
            try
            {
                await package.InstallAsync(exe,Releases.Current,op.Token);
                if (!closing)
                {
                    s.Skipped="";
                    s.NextCheck=DateTime.UtcNow.AddDays(1);
                    QueueSave();
                    Program.RestartAfterUpdate=true;
                    Quit();
                }
            }
            catch (InvalidDataException) {
                updateMessage=T("Версия или содержимое файла не прошли проверку. Установка отменена.",
                    "The version or contents failed verification. Installation cancelled.");
            }
            catch (CryptographicException) {
                updateMessage=T("Windows не подтвердила доверие к файлу или издателю. Установка отменена.",
                    "Windows couldn’t verify the file or its publisher. Installation cancelled.");
            }
            catch (Exception) {
                updateMessage=T("Не удалось заменить файл. Проверь доступ к папке или открой релиз на GitHub.",
                    "Couldn’t replace the file. Check folder permissions or open the release on GitHub.");
            }
            finally
            {
                installing=false;
                transfer=null;
                op.Dispose();
                if (!closing) RefreshNotice();
            }
        }

        Button UpdateButton(string text,string hint,Action click,double x,double y,double width,int emphasis)
        {
            var button=UI.At(root,UI.Action(text,hint,click),x,y,width,42);
            button.Background=UI.B(emphasis==2 ? UI.Amber : emphasis==1 ? "#37373F":"Transparent");
            button.Foreground=UI.B(emphasis==2 ? "#261B12":emphasis==1 ? UI.Text:UI.Sub);
            return button;
        }

        void UpdateCopy(string text,double x,double y,double width,double height,bool warning=false)
        {
            var copy=UI.At(root,UI.Label(text,13,warning ? UI.Amber:UI.Sub,false),x,y,width,height);
            copy.TextWrapping=TextWrapping.Wrap;
        }

        void BuildUpdates()
        {
            progressFill=null;
            progressText=null;
            progressBytes=null;
            Option(190,T("Напоминать о новых версиях","Remind me about updates"),
                T("Проверять GitHub раз в сутки. Скачивание и установка — только по твоему выбору.",
                  "Check GitHub once a day. You decide when to download and install."),
                s.Reminders,delegate {
                    s.Reminders=!s.Reminders;
                    if (!s.Reminders && !updateBusy && ready==null) { available=null; updateMessage=null; }
                    QueueSave(); Build();
                    if (s.Reminders) CheckUpdates(false);
                });
            UI.At(root,UI.Box("#24242B",16),23,280,414,available==null ? 214:264);
            if (available==null)
            {
                string state=checking ? T("Проверяю GitHub…","Checking GitHub…") :
                    failedCheck ? T("GitHub недоступен","GitHub is unavailable") :
                    s.Skipped!="" && Releases.Parse(s.Skipped)>Releases.Current ? T("Пропущена версия ","Skipped ")+s.Skipped:
                    checkedOnce ? T("Установлена последняя версия","You’re up to date") : T("Проверка обновлений","Check for updates");
                UI.At(root,UI.Label(state,18,UI.Text,true),41,298,378,35);
                UpdateCopy(T("Текущая версия   ","Installed version   ")+Releases.Current,41,340,376,25);
                var check=UpdateButton(T("Проверить сейчас","Check now"),T("Показать и пропущенные релизы","Include skipped releases"),
                    delegate { CheckUpdates(true); },41,380,378,1);
                check.Background=UI.B("#3B3027"); check.Foreground=UI.B(UI.Amber);
                check.IsEnabled=!checking;
                UpdateButton(T("Открыть релизы на GitHub","View releases on GitHub"),Releases.Page,
                    delegate { Browse(Releases.Page); },41,433,378,0);
                UpdateCopy(T("Когда выйдет новая версия, её можно будет установить здесь или выбрать скачанный файл.",
                    "When an update is available, install it here or choose a downloaded file."),25,516,410,67);
                return;
            }

            var offer=available;
            string notes=Releases.Page+"/tag/v"+offer.Version;
            string url=Releases.Url(offer.Version);
            UI.At(root,UI.Label("Softbeam "+offer.Version,19,UI.Text,true),41,298,242,35);
            var changes=UpdateButton(T("Что нового","What’s new"),notes,delegate { Browse(notes); },290,292,131,0);
            changes.Foreground=UI.B(UI.Amber);

            if (updateBusy)
            {
                UI.At(root,UI.Label(installing ? T("Проверка Windows и установка…","Verifying and installing…") :
                    readingLocal ? T("Проверяю файл…","Checking file…"):T("Скачиваю обновление…","Downloading update…"),
                    15,UI.Text,true),41,357,313,28);
                if (installing)
                    UpdateCopy(T("Softbeam перезапустится после установки.","Softbeam will restart after installation."),41,402,375,60);
                else
                {
                    progressText=UI.At(root,UI.Label("",15,UI.Amber,true),350,357,67,27);
                    progressBytes=UI.At(root,UI.Label("",13,UI.Sub,false),42,419,371,25);
                    progressText.TextAlignment=TextAlignment.Right;
                    UI.At(root,UI.Box("#43434C",4),42,400,376,8);
                    progressFill=UI.At(root,UI.Box(UI.Amber,4),42,400,0,8);
                    ShowProgress(progressValue);
                    UpdateButton(T("Отмена","Cancel"),T("Остановить загрузку и вернуться к выбору","Cancel and return to update options"),
                        CancelDownload,41,463,378,1);
                }
            }
            else if (ready!=null)
            {
                UI.At(root,UI.Label(T("Подпись Softbeam и SHA-256 проверены","Softbeam signature and SHA-256 verified"),14,UI.Amber,true),41,339,377,27);
                UpdateCopy(T("Softbeam сохранит предыдущий EXE рядом с новым, выключит свет и перезапустится. Настройки сохранятся.",
                    "Softbeam will keep a backup beside the new EXE, turn off the light and restart. Your settings will carry over."),41,373,378,66);
                UpdateButton(T("Установить и перезапустить","Install and restart"),
                    System.Reflection.Assembly.GetExecutingAssembly().Location,ApplyUpdate,41,445,378,2);
                UpdateButton(T("Отмена","Cancel"),T("Отказаться от установки","Discard this update"),CancelDownload,41,494,378,0);
            }
            else
            {
                UpdateCopy(T("Доступно обновление с версии ","Update available from version ")+Releases.Current,41,337,376,29);
                var download=UpdateButton(T("Обновить в приложении","Update in app"),
                    T("Скачать и проверить файл до подтверждения установки.","Download and check the file before confirming installation."),
                    delegate { FetchUpdate(null); },41,378,187,2);
                if (offer.CanInstall)
                    UpdateButton(T("Скачать с GitHub","Download from GitHub"),url,delegate { Browse(url); },236,378,183,1);
                else
                    UpdateButton(T("Открыть релиз","View release"),notes,delegate { Browse(notes); },236,378,183,1);
                var choose=UpdateButton(T("Выбрать файл…","Choose file…"),
                    T("Выбери Softbeam.exe или Softbeam-Windows.zip этой версии.","Choose this version’s Softbeam.exe or Softbeam-Windows.zip."),
                    ChooseFile,41,428,378,1);
                download.IsEnabled=choose.IsEnabled=offer.CanInstall;
                UI.At(root,UI.Box("#3C3C43",0),41,483,378,1);
                UpdateButton(s.Reminders ? T("Напомнить завтра","Remind me tomorrow"):T("Позже","Later"),
                    s.Reminders ? T("Напомнить через сутки","Remind me in 24 hours"):T("Закрыть предложение","Dismiss this update"),
                    delegate { Later(false); },35,490,194,0);
                UpdateButton(T("Пропустить версию","Skip this version"),
                    T("Напомнить только о следующей версии","Only notify me about the next version"),delegate { Later(true); },229,490,195,0);
            }
            string help=updateMessage ?? (!offer.CanInstall ?
                T("Не удалось подтвердить подпись Softbeam. Установка отключена. Проверь сведения о релизе.",
                  "Couldn’t verify the Softbeam signature. Installation is disabled. Check the release details.") :
                ready!=null || installing ?
                T("Windows может дополнительно запросить подтверждение запуска.",
                  "Windows may ask you to confirm the launch.") :
                T("Softbeam проверит подпись и контрольную сумму файла, затем спросит, установить ли его.",
                  "Softbeam checks the signature and checksum, then asks before installing."));
            UpdateCopy(help,25,557,410,60,updateMessage!=null || !offer.CanInstall);
        }
    }
}
