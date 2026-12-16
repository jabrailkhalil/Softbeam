using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Softbeam
{
    // One immutable, size-bounded candidate for this particular GitHub release.
    // The local file chooser never supplies the destination, URL or expected hash.
    internal sealed class UpdatePackage
    {
        internal const int Limit=32*1024*1024;
        internal readonly Releases.Offer Release;
        readonly byte[] payload;

        UpdatePackage(Releases.Offer release,byte[] data)
        {
            if (!release.CanInstall) throw new InvalidDataException();
            Validate(release.Exe,data);
            Release=release;
            payload=data;
        }

        internal static void Validate(Releases.FileInfo asset,byte[] bytes)
        {
            if (asset==null || !asset.Usable || asset.size!=bytes.Length) throw new InvalidDataException();
            using (var sha=SHA256.Create())
            {
                string hash=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
                if (asset.digest!="sha256:"+hash) throw new InvalidDataException();
            }
        }

        internal static bool DownloadHost(Uri uri)
        {
            return uri!=null && uri.IsAbsoluteUri && uri.Scheme==Uri.UriSchemeHttps && uri.IsDefaultPort &&
                uri.UserInfo.Length==0 && (uri.Host=="github.com" || uri.Host=="release-assets.githubusercontent.com" ||
                uri.Host=="objects.githubusercontent.com");
        }

        internal static async Task<UpdatePackage> Download(Releases.Offer offer,IProgress<int> progress,CancellationToken cancel)
        {
            if (!offer.CanInstall) throw new InvalidDataException();
            byte[] data=await DownloadAsset(offer.Version,offer.Exe,progress,cancel).ConfigureAwait(false);
            return new UpdatePackage(offer,data);
        }

        internal static async Task<byte[]> DownloadAsset(Version version,Releases.FileInfo asset,IProgress<int> progress,CancellationToken cancel)
        {
            if (asset==null || !asset.Usable || (asset.name!=Releases.Asset &&
                (asset.name!=Releases.Signature || asset.size!=64))) throw new InvalidDataException();
            var url=new Uri(Releases.Page+"/download/v"+version+"/"+asset.name);
            using (var client=new HttpClient(new HttpClientHandler { AllowAutoRedirect=false, UseCookies=false }))
            {
                client.DefaultRequestHeaders.UserAgent.ParseAdd("Softbeam/"+Releases.Current);
                for (int i=0;i<4;i++)
                {
                    if (!DownloadHost(url)) throw new InvalidDataException();
                    using (var response=await client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,cancel).ConfigureAwait(false))
                    {
                        if ((int)response.StatusCode>=300 && (int)response.StatusCode<400 && response.Headers.Location!=null)
                        {
                            url=new Uri(url,response.Headers.Location);
                            continue;
                        }
                        if (response.StatusCode!=HttpStatusCode.OK) throw new HttpRequestException();
                        var length=response.Content.Headers.ContentLength;
                        if (length.HasValue && length.Value!=asset.size) throw new InvalidDataException();
                        using (var stream=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using (cancel.Register(stream.Dispose))
                            return await ReadExact(stream,(int)asset.size,progress,cancel).ConfigureAwait(false);
                    }
                }
            }
            throw new HttpRequestException();
        }

        internal static async Task<UpdatePackage> FromFile(Releases.Offer offer,string path,IProgress<int> progress,CancellationToken cancel)
        {
            string extension=Path.GetExtension(path).ToLowerInvariant();
            if (extension!=".zip" && extension!=".exe") throw new InvalidDataException();
            using (var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,32768,true))
                return await Read(offer,stream,extension==".zip",progress,cancel).ConfigureAwait(false);
        }

        internal static async Task<UpdatePackage> Read(Releases.Offer offer,Stream source,bool zip,IProgress<int> progress,CancellationToken cancel)
        {
            var asset=zip ? offer.Zip:offer.Exe;
            if (!offer.CanInstall || asset==null || !asset.Usable || (zip && asset.name!=Releases.Archive))
                throw new InvalidDataException();
            if (source.CanSeek && source.Length!=asset.size) throw new InvalidDataException();
            var data=await ReadExact(source,(int)asset.size,progress,cancel).ConfigureAwait(false);
            if (zip)
            {
                Validate(asset,data);
                // Only consume the root EXE in memory. Never unpack paths from the ZIP onto disk.
                using (var archive=new ZipArchive(new MemoryStream(data,false),ZipArchiveMode.Read))
                {
                    var entries=archive.Entries.Where(x=>String.Equals(x.FullName,Releases.Asset,StringComparison.OrdinalIgnoreCase)).ToArray();
                    if (entries.Length!=1 || entries[0].FullName!=Releases.Asset || entries[0].Length!=offer.Exe.size)
                        throw new InvalidDataException();
                    using (var exe=entries[0].Open())
                        data=await ReadExact(exe,(int)offer.Exe.size,null,cancel).ConfigureAwait(false);
                }
            }
            cancel.ThrowIfCancellationRequested();
            return new UpdatePackage(offer,data);
        }

        static async Task<byte[]> ReadExact(Stream stream,int length,IProgress<int> progress,CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            var buffer=new byte[length];
            for (int offset=0;offset<length;)
            {
                int read=await stream.ReadAsync(buffer,offset,Math.Min(32768,length-offset),cancel).ConfigureAwait(false);
                if (read<=0) throw new InvalidDataException();
                offset+=read;
                if (progress!=null) progress.Report(offset);
            }
            if (await stream.ReadAsync(new byte[1],0,1,cancel).ConfigureAwait(false)!=0) throw new InvalidDataException();
            return buffer;
        }

        static Version ProductVersion(string file)
        {
            var meta=FileVersionInfo.GetVersionInfo(file);
            if (meta.ProductName!="Softbeam" || meta.OriginalFilename!="Softbeam.exe")
                throw new InvalidDataException();
            var parsed=Releases.Parse("v"+meta.ProductVersion);
            if (parsed==null || meta.FileMajorPart!=parsed.Major || meta.FileMinorPart!=parsed.Minor ||
                meta.FileBuildPart!=parsed.Build) throw new InvalidDataException();
            return parsed;
        }

        // Windows Attachment Services is an apartment-threaded COM object.
        internal Task<string> InstallAsync(string program,Version running,CancellationToken cancel)
        {
            var result=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var worker=new Thread(new ThreadStart(delegate {
                try { result.SetResult(Install(program,running,cancel)); }
                catch (Exception ex) { result.SetException(ex); }
            }));
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
            return result.Task;
        }

        string Install(string program,Version running,CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            if (!Release.CanInstall || Release.Version<=running || ProductVersion(program)!=running ||
                (File.GetAttributes(program) & FileAttributes.ReparsePoint)!=0)
                throw new InvalidDataException();
            var directory=Path.GetDirectoryName(program);
            string id=Guid.NewGuid().ToString("N");
            var staging=Path.Combine(directory,"Softbeam-"+id+".exe");
            var backup=program+"."+running+".bak";
            if (File.Exists(backup)) backup=program+"."+running+"."+id+".bak";
            bool created=false;
            try
            {
                using (var file=new FileStream(staging,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    created=true;
                    file.Write(payload,0,payload.Length);
                    file.Flush(true);
                }
                // Respect the same Windows attachment and antivirus policies as a browser download.
                WindowsTrust.SaveAttachment(staging,Releases.Url(Release.Version));
                using (var locked=new FileStream(staging,FileMode.Open,FileAccess.Read,FileShare.Read))
                {
                    if (locked.Length!=payload.Length || ProductVersion(staging)!=Release.Version)
                        throw new InvalidDataException();
                    Validate(Release.Exe,File.ReadAllBytes(staging));
                    WindowsTrust.VerifyUpgrade(program,staging);
                }
                // ReplaceFile needs exclusive write access to the staged file.
                cancel.ThrowIfCancellationRequested();
                File.Replace(staging,program,backup);
                created=false;
                try { Validate(Release.Exe,File.ReadAllBytes(program)); }
                catch
                {
                    File.Replace(backup,program,null);
                    throw;
                }
                return backup;
            }
            finally
            {
                if (created)
                {
                    try { File.Delete(staging); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }
    }
}
