using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Orchard
{
    [DataContract] internal sealed class ReleaseAsset
    {
        [DataMember(Name="name")] public string Name { get; set; }
        [DataMember(Name="browser_download_url")] public string Url { get; set; }
        [DataMember(Name="size")] public long Size { get; set; }
    }
    [DataContract] internal sealed class OrchardRelease
    {
        [DataMember(Name="tag_name")] public string Tag { get; set; }
        [DataMember(Name="draft")] public bool Draft { get; set; }
        [DataMember(Name="prerelease")] public bool Prerelease { get; set; }
        [DataMember(Name="body")] public string Notes { get; set; }
        [DataMember(Name="assets")] public List<ReleaseAsset> Assets { get; set; }
        internal Version Version { get { return OrchardUpdater.VersionOf(Tag); } }
        internal string ZipName { get { return "My-Orchard-"+Tag.TrimStart('v','V')+"-Windows.zip"; } }
        internal string BrandedZipName { get { return "My-Garden-Planner-"+Tag.TrimStart('v','V')+"-Windows.zip"; } }
    }

    internal static partial class OrchardUpdater
    {
        // Use the renamed GitHub repository; preserve the legacy package protocol.
        const string Repo="Fey142/My-Garden-Planner";
        internal const string LegacyExecutable="My Orchard.exe", BrandedExecutable="My Garden Planner.exe";
        internal const string LegacyZipRoot="My Orchard/", BrandedZipRoot="My Garden Planner/";
        internal static bool BrandedInstall { get { return String.Equals(Path.GetFileName(Assembly.GetExecutingAssembly().Location),BrandedExecutable,StringComparison.OrdinalIgnoreCase); } }
        internal static string InstalledName(string logical,bool branded) { return branded&&logical==LegacyExecutable?BrandedExecutable:logical; }
        internal static string LogicalName(string name,bool brandedPackage) {
            if(brandedPackage) { if(name==LegacyExecutable)throw new InvalidDataException("Legacy executable in branded package.");return name==BrandedExecutable?LegacyExecutable:name; }
            if(name==BrandedExecutable)throw new InvalidDataException("Branded executable in legacy package.");return name;
        }
        const string Releases="https://github.com/"+Repo+"/releases/download/";
        internal const string StagePrefix="MyOrchardUpdate-";
        const long MaxArchive=1024L*1024*1024, MaxExpanded=2L*1024*1024*1024;
        // Compile the same distribution list used by both packaging scripts.
        static readonly HashSet<string> Distribution=ReadDistribution();
        static HashSet<string> ReadDistribution()
        {
            var files=new HashSet<string>(StringComparer.Ordinal);
            using(var reader=new StreamReader(typeof(OrchardUpdater).Assembly.GetManifestResourceStream("distribution-files.txt"))) {
                string line;
                while((line=reader.ReadLine())!=null)
                    if(String.IsNullOrWhiteSpace(line) || !files.Add(line))
                        throw new InvalidDataException("Invalid distribution file list.");
            }
            return files;
        }
        internal static IEnumerable<string> DistributionFiles() { return Distribution.ToArray(); }
        internal static Version VersionOf(string value)
        {
            Version v;
            return value!=null && Regex.IsMatch(value,@"^[vV]?\d+\.\d+\.\d+$") &&
                Version.TryParse(value.TrimStart('v','V'),out v)?v:null;
        }
        internal static OrchardRelease ParseRelease(Stream stream)
        {
            var r=(OrchardRelease)new DataContractJsonSerializer(typeof(OrchardRelease)).ReadObject(stream);
            if(r==null || r.Draft || r.Prerelease || r.Version==null) throw new InvalidDataException("Invalid stable release.");
            return r;
        }
        internal static bool IsNewer(OrchardRelease r,string current)
        {
            var v=VersionOf(current);
            return r!=null && r.Version!=null && v!=null && !r.Draft && !r.Prerelease && r.Version>v;
        }
        internal static ReleaseAsset Asset(OrchardRelease r,string name,long max)
        {
            if(r.Assets==null) throw new InvalidDataException("Missing release files.");
            var matches=r.Assets.Where(x=>x!=null && x.Name==name).ToList();
            if(matches.Count!=1 || matches[0].Size<=0 || matches[0].Size>max ||
                matches[0].Url!=Releases+r.Tag+"/"+name)
                throw new InvalidDataException("Unexpected release file: "+name);
            return matches[0];
        }
        static readonly HttpClient Http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromMinutes(10)};
        static bool Trusted(Uri u)
        {
            return u!=null && u.Scheme==Uri.UriSchemeHttps && u.IsDefaultPort && String.IsNullOrEmpty(u.UserInfo) &&
                new[]{"api.github.com","github.com","release-assets.githubusercontent.com","objects.githubusercontent.com","github-releases.githubusercontent.com"}.Contains(u.Host,StringComparer.OrdinalIgnoreCase);
        }
        static async Task<HttpResponseMessage> Open(string url,CancellationToken cancel)
        {
            var uri=new Uri(url);
            for(int i=0;i<6;i++) {
                if(!Trusted(uri)) throw new InvalidDataException("Unexpected download host.");
                using(var request=new HttpRequestMessage(HttpMethod.Get,uri)) {
                    request.Headers.UserAgent.ParseAdd("My-Garden-Planner/"+App.ReleaseVersion);
                    var response=await Http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,cancel).ConfigureAwait(false);
                    if((int)response.StatusCode>=300 && (int)response.StatusCode<400) {
                        var next=response.Headers.Location;
                        response.Dispose();
                        if(next==null) throw new InvalidDataException("Missing redirect.");
                        uri=next.IsAbsoluteUri?next:new Uri(uri,next);
                        continue;
                    }
                    try { response.EnsureSuccessStatusCode();return response; }
                    catch {response.Dispose();throw;}
                }
            }
            throw new InvalidDataException("Too many redirects.");
        }
        static async Task<byte[]> ReadSmall(string url,int max,CancellationToken cancel)
        {
            using(var response=await Open(url,cancel).ConfigureAwait(false))
            using(var s=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
            using(var buffer=new MemoryStream()) {
                var chunk=new byte[8192];int n;
                while((n=await s.ReadAsync(chunk,0,chunk.Length,cancel).ConfigureAwait(false))>0) {
                    if(buffer.Length+n>max)throw new InvalidDataException("Response too large.");
                    buffer.Write(chunk,0,n);
                }
                return buffer.ToArray();
            }
        }
        internal static async Task<OrchardRelease> CheckAsync()
        {
            using(var c=new CancellationTokenSource(TimeSpan.FromSeconds(20))) {
                var bytes=await ReadSmall("https://api.github.com/repos/"+Repo+"/releases/latest",1024*1024,c.Token).ConfigureAwait(false);
                using(var s=new MemoryStream(bytes))return ParseRelease(s);
            }
        }
        internal static string ParseChecksum(string text,string name)
        {
            var matches=Regex.Matches(text,@"(?m)^([a-fA-F0-9]{64})[ \t]+\*?"+Regex.Escape(name)+@"[ \t]*\r?$");
            if(matches.Count!=1)throw new InvalidDataException("Missing or duplicate SHA-256 checksum.");
            return matches[0].Groups[1].Value.ToLowerInvariant();
        }
        internal static string Hash(string path)
        {
            using(var h=SHA256.Create())using(var s=File.OpenRead(path))return BitConverter.ToString(h.ComputeHash(s)).Replace("-","").ToLowerInvariant();
        }
        internal static string CreateStage()
        {
            var path=Path.Combine(Path.GetTempPath(),StagePrefix+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);return path;
        }
        internal static bool Allowed(string name)
        {
            if(String.IsNullOrEmpty(name) || name.Contains("\\") || name.IndexOf(':')>=0 ||
               name.Split('/').Any(s=>s.Length==0 || s=="." || s==".." || s.EndsWith(".") || s.EndsWith(" ")))return false;
            return Distribution.Contains(name);
        }
        static string CheckedPath(string root,string relative)
        {
            string canonical=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
            string full=Path.GetFullPath(Path.Combine(canonical,relative.Replace('/',Path.DirectorySeparatorChar)));
            if(!full.StartsWith(canonical+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Path outside update directory.");
            for(string p=full;p!=null;p=Path.GetDirectoryName(p)) {
                if(File.Exists(p)||Directory.Exists(p))
                    if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Reparse point in update path.");
                if(String.Equals(p,canonical,StringComparison.OrdinalIgnoreCase))break;
            }
            return full;
        }
        internal static List<string> Extract(string zip,string stage,string expectedHash,Version version)
        {
            if(Hash(zip)!=expectedHash)throw new InvalidDataException("SHA-256 mismatch.");
            Directory.CreateDirectory(stage);
            var files=new List<string>();var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using(var input=File.OpenRead(zip))
            using(var archive=new ZipArchive(input,ZipArchiveMode.Read)) {
                long total=0; string prefix=null;
                foreach(var e in archive.Entries) {
                    string entryPrefix=e.FullName.StartsWith(LegacyZipRoot,StringComparison.Ordinal)?LegacyZipRoot:e.FullName.StartsWith(BrandedZipRoot,StringComparison.Ordinal)?BrandedZipRoot:null;
                    if(entryPrefix==null || (prefix!=null&&prefix!=entryPrefix))throw new InvalidDataException("Unexpected or mixed ZIP root.");
                    prefix=entryPrefix;
                    string name=LogicalName(e.FullName.Substring(prefix.Length),prefix==BrandedZipRoot);
                    // The release package contains files only. Reject special entries and Windows aliases.
                    if(!Allowed(name)||!seen.Add(name)||((e.ExternalAttributes>>16)&0xf000)==0xa000||
                       (e.ExternalAttributes&0x400)!=0)
                        throw new InvalidDataException("Unsafe or unexpected ZIP path: "+name);
                    total=checked(total+e.Length);
                    if(total>MaxExpanded)throw new InvalidDataException("Expanded package too large.");
                    string dest=CheckedPath(stage,name);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    using(var from=e.Open())using(var to=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                        var buffer=new byte[65536];long length=0;int n;
                        while((n=from.Read(buffer,0,buffer.Length))>0) {
                            length+=n;if(length>e.Length)throw new InvalidDataException("Expanded entry exceeds declared length.");
                            to.Write(buffer,0,n);
                        }
                    }
                    if(new FileInfo(dest).Length!=e.Length)throw new InvalidDataException("Invalid extracted length.");
                    files.Add(name);
                }
            }
            if(!Distribution.SetEquals(seen))throw new InvalidDataException("Incomplete portable package.");
            var exe=CheckedPath(stage,LegacyExecutable);
            if(VersionOf(FileVersionInfo.GetVersionInfo(exe).ProductVersion)!=version)throw new InvalidDataException("Executable version does not match release.");
            return files;
        }
        sealed class Change
        {
            internal string Dest,Backup;
            internal bool Existed,Applied;
        }
        static void ReplaceFrom(string source,string dest)
        {
            string temp=dest+".update-"+Guid.NewGuid().ToString("N")+".tmp";
            try {
                File.Copy(source,temp,false);
                if(File.Exists(dest))File.Replace(temp,dest,null);else File.Move(temp,dest);
            } finally {if(File.Exists(temp))File.Delete(temp);}
        }
        internal sealed class Transaction
        {
            readonly List<Change> changes=new List<Change>();
            internal void Install(string source,string root,string rollback,IEnumerable<string> paths,int failAfter=-1,bool branded=false)
            {
                if(Directory.Exists(Path.Combine(root,".git"))||File.Exists(Path.Combine(root,".git")))throw new InvalidOperationException("Updates cannot replace a source checkout.");
                Directory.CreateDirectory(rollback);
                // Validate and back up every destination before changing a single file.
                foreach(var name in paths) {
                    if(!Allowed(name))throw new InvalidDataException("Unexpected update path.");
                    string dest=CheckedPath(root,InstalledName(name,branded)),backup=CheckedPath(rollback,name);
                    var c=new Change{Dest=dest,Backup=backup,Existed=File.Exists(dest)};
                    if(c.Existed){Directory.CreateDirectory(Path.GetDirectoryName(backup));File.Copy(dest,backup,false);}
                    changes.Add(c);
                }
                int count=0;
                try {
                    foreach(var name in paths) {
                        var c=changes[count];
                        Directory.CreateDirectory(Path.GetDirectoryName(c.Dest));
                        ReplaceFrom(CheckedPath(source,name),c.Dest);c.Applied=true;count++;
                        if(count==failAfter)throw new IOException("Simulated interruption.");
                    }
                } catch {Rollback();throw;}
            }
            internal void Rollback()
            {
                Exception failure=null;
                for(int i=changes.Count-1;i>=0;i--) {
                    var c=changes[i];if(!c.Applied)continue;
                    try{
                        if(c.Existed)ReplaceFrom(c.Backup,c.Dest);
                        else if(File.Exists(c.Dest))File.Delete(c.Dest);
                        c.Applied=false;
                    }catch(Exception e){failure=e;}
                }
                if(failure!=null)throw new IOException("Rollback incomplete. Backups retained.",failure);
            }
        }
        internal static string Quote(string s) { if(s.Contains(((char)34).ToString()))throw new ArgumentException("Invalid path."); return ((char)34)+s+new string((char)92,s.Length-s.TrimEnd((char)92).Length)+(char)34; }
        internal static void StartHelper(string stage,string install,string expected,Version version,bool patch=false)
        {
            // A copy of the running executable lives outside the installation, so Windows
            // can release its original executable and loaded DLLs before replacement.
            string helper=Path.Combine(stage,"UpdateHelper.exe");
            File.Copy(Assembly.GetExecutingAssembly().Location,helper,false);
            foreach(string dependency in new[]{"Microsoft.Web.WebView2.Core.dll","WebView2Loader.dll"})
                File.Copy(CheckedPath(install,BridgeResources.DistributedRelativePath(install,dependency)),Path.Combine(stage,dependency),false);
            var current=Process.GetCurrentProcess();
            var info=new ProcessStartInfo(helper,"--apply-update "+current.Id+" "+current.StartTime.ToUniversalTime().Ticks+" "+
                Quote(install)+" "+Quote(stage)+" "+expected+" "+version.ToString(3)+(BrandedInstall?" branded":"")+(patch?" patch":"")){UseShellExecute=false,WorkingDirectory=stage,CreateNoWindow=true};
            if(Process.Start(info)==null)throw new IOException("Could not start updater.");
        }
        static Process StartApp(string root,string ready=null,bool branded=false)
        {
            return Process.Start(new ProcessStartInfo(Path.Combine(root,InstalledName(LegacyExecutable,branded)),ready==null?"":"--update-ready "+Quote(ready)){
                UseShellExecute=false,WorkingDirectory=root});
        }
        static bool ValidStage(string stage)
        {
            return Regex.IsMatch(Path.GetFileName(stage),"^"+StagePrefix+"[0-9a-f]{32}$") &&
                Directory.Exists(stage) && (File.GetAttributes(stage)&FileAttributes.ReparsePoint)==0 &&
                String.Equals(Path.GetDirectoryName(Path.GetFullPath(stage)),Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase);
        }
        const string Success="Updated successfully.";
        // Remove only this updater's known files. Never follow a directory link
        // or touch an installation, a journal backup, or an unsuccessful rollback.
        internal static bool CleanStage(string stage,bool beforeHandoff=false)
        {
            try {
                if(!ValidStage(stage)) return false;
                string result=CheckedPath(stage,"result.txt");
                if(!beforeHandoff && (!File.Exists(result) || File.ReadAllText(result)!=Success)) return false;
                if(beforeHandoff && (File.Exists(result) || Directory.Exists(Path.Combine(stage,"rollback")))) return false;
                foreach(string folder in new[]{"payload","rollback"}) {
                    string path=CheckedPath(stage,folder);
                    if(!Directory.Exists(path)) continue;
                    foreach(string name in Distribution) {
                        string file=CheckedPath(path,name);
                        if(File.Exists(file)) File.Delete(file);
                    }
                    var dirs=Distribution.Select(Path.GetDirectoryName).Where(n=>!String.IsNullOrEmpty(n))
                        .Distinct().OrderByDescending(n=>n.Length);
                    foreach(string name in dirs) {
                        string sub=CheckedPath(path,name);
                        if(Directory.Exists(sub)) Directory.Delete(sub);
                    }
                    Directory.Delete(path);
                }
                foreach(string name in new[]{"package.zip","patch.zip","Microsoft.Web.WebView2.Core.dll",
                    "WebView2Loader.dll","UpdateHelper.exe","ready","result.txt"})
                    File.Delete(CheckedPath(stage,name));
                Directory.Delete(stage);
                return true;
            } catch(IOException) { return false; }
              catch(UnauthorizedAccessException) { return false; }
              catch(InvalidDataException) { return false; }
        }
        internal static void Ready(string[] args)
        {
            if(args.Length!=2||args[0]!="--update-ready")return;
            string marker=Path.GetFullPath(args[1]);
            string stage=Path.GetDirectoryName(marker);
            if(Path.GetFileName(marker)!="ready" || !ValidStage(stage)) return;
            File.WriteAllText(marker,"ready");
            // The helper EXE stays locked until it exits. Only clean after it
            // reports success, and retry briefly without blocking the UI.
            Task.Run(async delegate {
                for(int i=0;i<60 && Directory.Exists(stage);i++) {
                    await Task.Delay(500).ConfigureAwait(false);
                    if(CleanStage(stage)) break;
                }
            });
        }
        internal static bool RunHelper(string[] args)
        {
            if(args.Length==0||args[0]!="--apply-update")return false;
            string root=null,stage=null;var tx=new Transaction();bool canRestart=false,branded=false;Process launched=null;
            try {
                bool patch=false; branded=args.Length>=8&&args[7]=="branded";
                if(args.Length==8) { if(!branded&&args[7]!="patch")throw new InvalidDataException("Invalid update arguments."); patch=!branded; }
                else if(args.Length==9&&branded&&args[8]=="patch")patch=true;
                else if(args.Length!=7)throw new InvalidDataException("Invalid update arguments.");
                int pid=int.Parse(args[1],CultureInfo.InvariantCulture);long ticks=long.Parse(args[2],CultureInfo.InvariantCulture);
                root=Path.GetFullPath(args[3]).TrimEnd(Path.DirectorySeparatorChar);stage=Path.GetFullPath(args[4]);
                if(!ValidStage(stage)||Directory.Exists(Path.Combine(root,".git"))||File.Exists(Path.Combine(root,".git"))||!File.Exists(Path.Combine(root,InstalledName(LegacyExecutable,branded))))
                    throw new InvalidDataException("Invalid installation.");
                var version=VersionOf(args[6]);if(version==null||version<=VersionOf(App.ReleaseVersion))throw new InvalidDataException("Not a newer version.");
                string extracted=Path.Combine(stage,"payload");
                try {
                    using(var parent=Process.GetProcessById(pid))
                        if(parent.StartTime.ToUniversalTime().Ticks==ticks && !parent.WaitForExit(60000))throw new IOException("My Garden Planner is still running.");
                }catch(ArgumentException){}
                string session=CheckedPath(root,"Data/session.lock");
                using(var locked=new FileStream(session,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose)) {
                    canRestart=true;
                    var paths=patch?ValidatePatch(Path.Combine(stage,"patch.zip"),root,extracted,args[5],VersionOf(App.ReleaseVersion),version,branded):Extract(Path.Combine(stage,"package.zip"),extracted,args[5],version);
                    tx.Install(extracted,root,Path.Combine(stage,"rollback"),paths,branded:branded);
                }
                string ready=Path.Combine(stage,"ready");
                launched=StartApp(root,ready,branded);
                var timer=Stopwatch.StartNew();
                while(timer.Elapsed<TimeSpan.FromSeconds(60)&&!File.Exists(ready)&&launched!=null&&!launched.HasExited)Thread.Sleep(250);
                if(launched==null||launched.HasExited||!File.Exists(ready))throw new IOException("New version did not start.");
                try {
                    File.WriteAllText(Path.Combine(stage,"result.txt"),Success);
                    CleanStage(stage); // Release large files even if the new app exits immediately.
                } catch(IOException) {} catch(UnauthorizedAccessException) {}
            } catch(Exception e) {
                try {if(launched!=null&&!launched.HasExited){launched.Kill();launched.WaitForExit(10000);}}catch{}
                string error=e.GetBaseException().Message;
                try {tx.Rollback();if(canRestart)StartApp(root,null,branded);}catch(Exception restore){error+="\n"+restore.Message;}
                try {if(stage!=null&&ValidStage(stage))File.WriteAllText(Path.Combine(stage,"result.txt"),error);}catch{}
                MessageBox.Show("Update failed. Previous files were restored where possible.\n"+error+"\nRecovery files: "+stage,"My Garden Planner",MessageBoxButton.OK,MessageBoxImage.Warning);
            }
            return true;
        }
    }

    sealed partial class App
    {
        OrchardRelease updateRelease;
        Func<Task<OrchardRelease>> fetchUpdate=OrchardUpdater.CheckAsync;
        string updateStatus="Check for updates.";
        bool updateChecking,updateWorking,updateAvailable;
        void SetupUpdates()
        {
            Text("UpdateCurrent").Text="v"+ReleaseVersion;
            Click("CheckUpdate",()=>CheckUpdate(false));
            Click("InstallUpdate",InstallUpdate);
            RefreshUpdateStatus();
#if !TEST
            win.Loaded+=(s,e)=>CheckUpdate(true);
#endif
        }
        void RefreshUpdateStatus()
        {
            if(Text("UpdateStatus")==null)return;
            Text("UpdateStatus").Text=Lang.T(updateStatus)+(updateAvailable&&updateRelease!=null?" v"+updateRelease.Version.ToString(3):"");
            Text("UpdateStatus").Foreground=theme[updateAvailable||updateStatus=="You are on the latest version."?"Planted":"Muted"];
            Btn("Settings").ToolTip=Lang.T(updateAvailable?"Update available":"Settings");
            Show("UpdateBadge",updateAvailable);
            Show("InstallUpdate",updateAvailable);
            Btn("CheckUpdate").IsEnabled=!updateChecking&&!updateWorking;
            Btn("InstallUpdate").IsEnabled=!updateChecking&&!updateWorking;
            Btn("CloseSettings").IsEnabled=!updateWorking;
            foreach(string name in new[]{"English","Slovenian","German","DaylightBlaze","MossyMidnight","CharcoalGrove"})
                UI<FrameworkElement>(name).IsEnabled=!updateWorking;
        }
        async void CheckUpdate(bool silent)
        {
            if(updateChecking||updateWorking)return;
            updateChecking=true;updateStatus="Checking for updates...";RefreshUpdateStatus();
            try {
                updateRelease=await fetchUpdate();
                updateAvailable=OrchardUpdater.IsNewer(updateRelease,ReleaseVersion);
                updateStatus=updateAvailable?"Update available":"You are on the latest version.";
            }catch(Exception ex){
                Debug.WriteLine(ex);
                updateStatus=silent?"Check for updates.":"Could not check for updates. Try again.";
            }finally{updateChecking=false;RefreshUpdateStatus();}
        }
        async void InstallUpdate()
        {
            if(updateChecking||updateWorking||!updateAvailable||updateRelease==null)return;
            if(editing||busy){Message(Lang.T("Save or cancel your changes before updating."),true);return;}
            string root=AppDomain.CurrentDomain.BaseDirectory;
            if(Directory.Exists(Path.Combine(root,".git"))||File.Exists(Path.Combine(root,".git"))){Message(Lang.T("Download the release to a separate folder before installing updates."),true);return;}
            var r=updateRelease;
            string stage=null;
            try{
                var a=OrchardUpdater.FullAsset(r); var patch=OrchardUpdater.PatchAsset(r,ReleaseVersion);
                string notes=OrchardUpdater.CompactNotes(r.Notes,r.Version); string size=patch==null?Math.Round(a.Size/1000000.0)+" MB":Math.Round(patch.Size/1000000.0)+" MB; "+Lang.T("full download if needed")+": "+Math.Round(a.Size/1000000.0)+" MB";
                if(!Ask(Lang.T("Install update")+" v"+r.Version.ToString(3)+" ("+size+")?"+(notes.Length==0?"":"\n\n"+notes)))return;
                updateWorking=true;Busy(true);updateStatus="Downloading update...";RefreshUpdateStatus();Show("UpdateProgress",true);
                stage=OrchardUpdater.CreateStage();
                var package=await OrchardUpdater.DownloadUpdateAsync(r,stage,root,ReleaseVersion,new Progress<UpdateTransfer>(p=>{
                    if(!updateWorking || updateStatus=="Preparing update...")return;
                    UI<ProgressBar>("UpdateProgress").Value=p.Percent;
                    updateStatus=p.Full?"Downloading full update...":"Downloading update...";
                    Text("UpdateStatus").Text=Lang.T(updateStatus)+" "+p.Display;
                }));
                updateStatus="Preparing update...";RefreshUpdateStatus();
                // Export the complete journal before the helper can replace application files.
                string backup=Path.Combine(root,"Data","Before update "+DateTime.Now.ToString("yyyy-MM-dd HHmmss-fffffff")+".zip");
                await Task.Run(()=>db.Export(backup));
                OrchardUpdater.StartHelper(stage,root,package.Hash,r.Version,package.Patch);
                stage=null; // The helper now owns the update folder.
                Busy(false);updateWorking=false;win.Close();
            }catch(Exception ex){
                if(stage!=null) OrchardUpdater.CleanStage(stage,true);
                Debug.WriteLine(ex);updateStatus="Update failed. Your data has not been changed.";
                Busy(false);updateWorking=false;Show("UpdateProgress",false);RefreshUpdateStatus();
                Message(Lang.T(updateStatus)+"\n"+ex.GetBaseException().Message,true);
            }
        }
    }
}
