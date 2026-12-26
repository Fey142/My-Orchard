using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Orchard
{
    internal sealed class UpdateTransfer
    {
        internal long Received, Total;
        internal double Seconds;
        internal bool Full;
        internal int Percent { get {return Total<=0?0:(int)(Received*100/Total); } }
        internal string Display {
            get {
                var c=Lang.Culture;
                string result=(Received/1000000.0).ToString("0.0",c)+" / "+(Total/1000000.0).ToString("0.0",c)+" MB";
                return Seconds>=1?result+" ("+(Received/1000000.0/Seconds).ToString("0.0",c)+" MB/s)":result;
            }
        }
    }
    internal sealed class UpdatePackage { internal string Hash; internal bool Patch; }

    internal static partial class OrchardUpdater
    {
        const string PatchManifest="patch-manifest.tsv";
        internal const string OptionalAssetPack="My Orchard.assets.zip";
        // Future split packages can coexist with the original full ZIP for older updaters.
        internal static ReleaseAsset FullAsset(OrchardRelease release)
        {
            // Branded packages are preferred; old releases and the transition patch remain valid.
            try { return Asset(release,release.BrandedZipName,MaxArchive); }
            catch(InvalidDataException){}
            string split="My-Orchard-"+release.Version.ToString(3)+"-Windows-split.zip";
            try { return Asset(release,split,MaxArchive); }
            catch(InvalidDataException){return Asset(release,release.ZipName,MaxArchive);}
        }
        internal static string PatchName(string current,Version target)
        {
            var v=VersionOf(current);
            if(v==null||target==null||v>=target)return null;
            return "My-Orchard-"+v.ToString(3)+"-to-"+target.ToString(3)+"-Update.zip";
        }
        internal static ReleaseAsset PatchAsset(OrchardRelease release,string current)
        {
            string name=PatchName(current,release.Version);
            if(name==null)return null;
            try {
                var full=FullAsset(release);
                var patch=Asset(release,name,MaxArchive);
                return patch.Size<full.Size?patch:null;
            }catch(InvalidDataException){return null;}
        }

        static async Task<string> DownloadAssetAsync(ReleaseAsset asset,string checksum,string file,IProgress<UpdateTransfer> progress,bool full)
        {
            string expected=ParseChecksum(checksum,asset.Name);
            using(var cancel=new CancellationTokenSource(TimeSpan.FromMinutes(10))) {
                long total=0;var timer=Stopwatch.StartNew();long last=-1000;
                progress.Report(new UpdateTransfer{Total=asset.Size,Full=full});
                using(var response=await Open(asset.Url,cancel.Token).ConfigureAwait(false))
                using(var input=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                    var bytes=new byte[65536];int n;
                    while((n=await input.ReadAsync(bytes,0,bytes.Length,cancel.Token).ConfigureAwait(false))>0) {
                        total+=n;if(total>asset.Size)throw new InvalidDataException("Download exceeds expected size.");
                        await output.WriteAsync(bytes,0,n,cancel.Token).ConfigureAwait(false);
                        if(total==asset.Size||timer.ElapsedMilliseconds-last>=250){
                            last=timer.ElapsedMilliseconds;
                            progress.Report(new UpdateTransfer{Received=total,Total=asset.Size,Seconds=timer.Elapsed.TotalSeconds,Full=full});
                        }
                    }
                    if(total!=asset.Size)throw new InvalidDataException("Incomplete download.");
                }
                if(Hash(file)!=expected)throw new InvalidDataException("SHA-256 mismatch.");
                return expected;
            }
        }
        internal static async Task<UpdatePackage> DownloadUpdateAsync(OrchardRelease release,string stage,string install,string current,IProgress<UpdateTransfer> progress)
        {
            var full=FullAsset(release);
            var sum=Asset(release,"SHA256SUMS.txt",16384);
            string checksum;
            using(var cancel=new CancellationTokenSource(TimeSpan.FromSeconds(30)))
                checksum=Encoding.UTF8.GetString(await ReadSmall(sum.Url,16384,cancel.Token).ConfigureAwait(false));
            var patch=PatchAsset(release,current);
            if(patch!=null){
                try {
                    string path=Path.Combine(stage,"patch.zip");
                    string hash=await DownloadAssetAsync(patch,checksum,path,progress,false).ConfigureAwait(false);
                    // Validate change list, content and unchanged local files before closing the app.
                    ValidatePatch(path,install,null,hash,VersionOf(current),release.Version,BrandedInstall);
                    return new UpdatePackage{Hash=hash,Patch=true};
                }catch(Exception e) {
                    if(!(e is IOException || e is InvalidDataException || e is HttpRequestException || e is OperationCanceledException || e is UnauthorizedAccessException || e is CryptographicException || e is DecoderFallbackException))throw;
                    Debug.WriteLine(e); // Fall back to the verified full archive.
                }
            }
            return new UpdatePackage{Hash=await DownloadAssetAsync(full,checksum,Path.Combine(stage,"package.zip"),progress,true).ConfigureAwait(false)};
        }
        sealed class PatchFile
        {
            internal string Name,Hash;
            internal long Length;
            internal bool Changed;
        }
        internal static string[] DistributionFiles()
        {
            return RootFiles.Concat(CatalogFiles.Select(n=>"Catalog/"+n)).Concat(ReferenceFiles.Select(n=>"references/"+n)).ToArray();
        }
        static bool RegularZipEntry(ZipArchiveEntry entry)
        {
            return ((entry.ExternalAttributes>>16)&0xf000)!=0xa000&&(entry.ExternalAttributes&0x400)==0;
        }
        // payload==null preflights a verified patch without touching the installation.
        // The helper repeats validation after the original app exits, and extracts changed files only.
        internal static List<string> ValidatePatch(string zip,string install,string payload,string expected,Version basis,Version target,bool branded=false)
        {
            if(basis==null||target==null||basis>=target||Hash(zip)!=expected)throw new InvalidDataException("Invalid patch version or checksum.");
            if(VersionOf(FileVersionInfo.GetVersionInfo(CheckedPath(install,InstalledName(LegacyExecutable,branded))).ProductVersion)!=basis)
                throw new InvalidDataException("Patch does not match the installed executable.");
            if(payload!=null)Directory.CreateDirectory(payload);
            using(var stream=File.OpenRead(zip))
            using(var archive=new ZipArchive(stream,ZipArchiveMode.Read)) {
                if(archive.Entries.Count<2||archive.Entries.Count>DistributionFiles().Length+2)throw new InvalidDataException("Unexpected patch entries.");
                var entries=new Dictionary<string,ZipArchiveEntry>(StringComparer.Ordinal);
                foreach(var e in archive.Entries) {
                    if(!RegularZipEntry(e)||entries.ContainsKey(e.FullName))throw new InvalidDataException("Unsafe patch entry.");
                    if(e.FullName!=PatchManifest&&(!e.FullName.StartsWith("My Orchard/",StringComparison.Ordinal)||!Allowed(e.FullName.Substring(11))))throw new InvalidDataException("Unsafe patch path.");
                    entries.Add(e.FullName,e);
                }
                ZipArchiveEntry manifest;
                if(!entries.TryGetValue(PatchManifest,out manifest)||manifest.Length>32768)throw new InvalidDataException("Invalid patch manifest.");
                string text;
                using(var s=manifest.Open())using(var buffer=new MemoryStream()){
                    var bytes=new byte[4096];int n;
                    while((n=s.Read(bytes,0,bytes.Length))>0){if(buffer.Length+n>32768)throw new InvalidDataException("Manifest too large.");buffer.Write(bytes,0,n);}
                    text=new UTF8Encoding(false,true).GetString(buffer.ToArray());
                }
                var rows=text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
                if((rows.Length<DistributionFiles().Length+1||rows.Length>DistributionFiles().Length+2)||rows[0]!="my-orchard-patch-v1\t"+basis.ToString(3)+"\t"+target.ToString(3))throw new InvalidDataException("Patch targets another version.");
                var files=new Dictionary<string,PatchFile>(StringComparer.Ordinal);
                long expanded=0;
                foreach(string row in rows.Skip(1)){
                    var b=row.Split('\t');long length;
                    if(b.Length!=4||!Regex.IsMatch(b[0],"^[a-f0-9]{64}$")||!Int64.TryParse(b[1],NumberStyles.None,CultureInfo.InvariantCulture,out length)||length<0||
                        (b[2]!="0"&&b[2]!="1")||!Allowed(b[3])||files.ContainsKey(b[3]))throw new InvalidDataException("Malformed patch manifest.");
                    if(length>MaxExpanded-expanded)throw new InvalidDataException("Patch too large.");expanded+=length;
                    files.Add(b[3],new PatchFile{Name=b[3],Hash=b[0],Length=length,Changed=b[2]=="1"});
                }
                if(!DistributionFiles().All(files.ContainsKey)||!files["My Orchard.exe"].Changed||
                    entries.Count!=1+files.Values.Count(f=>f.Changed))throw new InvalidDataException("Incomplete patch.");
                var changed=new List<string>();
                foreach(var f in files.Values.OrderBy(x=>x.Name,StringComparer.Ordinal)){
                    ZipArchiveEntry entry;
                    bool present=entries.TryGetValue("My Orchard/"+f.Name,out entry);
                    if(present!=f.Changed)throw new InvalidDataException("Patch entry mismatch.");
                    if(!f.Changed){
                        string relative=BridgeResources.IsBridge(f.Name)?BridgeResources.DistributedRelativePath(install,f.Name):f.Name==OptionalAssetPack&&!File.Exists(CheckedPath(install,f.Name))?"Data/"+OptionalAssetPack:InstalledName(f.Name,branded); string local=CheckedPath(install,relative);
                        if(!File.Exists(local)||new FileInfo(local).Length!=f.Length||Hash(local)!=f.Hash)throw new InvalidDataException("Local distribution differs from patch base.");
                        continue;
                    }
                    if(entry.Length!=f.Length)throw new InvalidDataException("Patch length mismatch.");
                    string dest=payload==null?null:CheckedPath(payload,f.Name);
                    if(dest!=null)Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    using(var from=entry.Open())
                    using(var to=dest==null?Stream.Null:new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    using(var hash=SHA256.Create()){
                        var bytes=new byte[65536];int n;long length=0;
                        while((n=from.Read(bytes,0,bytes.Length))>0){
                            length+=n;if(length>f.Length)throw new InvalidDataException("Expanded entry exceeds manifest.");
                            hash.TransformBlock(bytes,0,n,bytes,0);to.Write(bytes,0,n);
                        }
                        hash.TransformFinalBlock(new byte[0],0,0);
                        if(length!=f.Length||BitConverter.ToString(hash.Hash).Replace("-","").ToLowerInvariant()!=f.Hash)
                            throw new InvalidDataException("Patch file checksum mismatch.");
                    }
                    changed.Add(f.Name);
                }
                if(payload!=null&&VersionOf(FileVersionInfo.GetVersionInfo(CheckedPath(payload,"My Orchard.exe")).ProductVersion)!=target)
                    throw new InvalidDataException("Patch executable version mismatch.");
                return changed;
            }
        }

        internal static string CompactNotes(string notes,Version target)
        {
            if(String.IsNullOrWhiteSpace(notes))return "";
            var lines=notes.Replace("\r","").Split('\n');
            var output=new List<string>();bool seenTarget=false;
            bool versioned=lines.Any(x=>Regex.IsMatch(x,@"^#{1,2}\s+\[?[vV]?\d+\.\d+\.\d+"));
            foreach(string raw in lines){
                string line=raw.Trim();
                var version=Regex.Match(line,@"^#{1,2}\s+\[?[vV]?(\d+\.\d+\.\d+)");
                if(version.Success){
                    if(seenTarget)break;
                    seenTarget=target!=null&&version.Groups[1].Value==target.ToString(3);continue;
                }
                if(versioned&&!seenTarget)continue;
                if(Regex.IsMatch(line,@"^#{1,6}\s+.*\b(download|installation|installing|upgrade|upgrading|checksum|instructions)\b",RegexOptions.IgnoreCase)||
                    Regex.IsMatch(line,@"^(\*\*)?(upgrading\?|upgrading from|extract |download the|windows download|installation instructions)",RegexOptions.IgnoreCase))break;
                if(line.StartsWith("[")&&line.Contains("](http"))continue;
                line=Regex.Replace(line,@"\[([^\]]+)\]\(https?://[^)]+\)","$1");
                line=Regex.Replace(line,@"^#{1,6}\s+","").Replace("**","").Replace("`","");
                if(line.Length==0){if(output.Count>0&&output[output.Count-1]!="")output.Add("");}
                else output.Add(line);
            }
            string compact=String.Join("\n",output).Trim();
            if(compact.Length>650){
                int last=compact.LastIndexOf('\n',650);
                compact=compact.Substring(0,last>300?last:650).TrimEnd()+"…";
            }
            return compact;
        }
    }
}
