using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Windows;

namespace Orchard
{
    sealed partial class App
    {
        static void CheckUpdater(string root)
        {
            string folder=Path.Combine(root,"updater-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            byte[] json=Encoding.UTF8.GetBytes("{\"tag_name\":\"0.10.0\",\"draft\":false,\"prerelease\":false,\"body\":\"Test\",\"assets\":[{\"name\":\"My-Orchard-0.10.0-Windows.zip\",\"browser_download_url\":\"https://github.com/Fey142/My-Garden-Planner/releases/download/0.10.0/My-Orchard-0.10.0-Windows.zip\",\"size\":123}]}");
            OrchardRelease release;
            using(var s=new MemoryStream(json))release=OrchardUpdater.ParseRelease(s);
            Check(OrchardUpdater.IsNewer(release,"0.9.9")&&!OrchardUpdater.IsNewer(release,"0.10.0")&&!OrchardUpdater.IsNewer(release,"1.0.0"),"update numeric version comparison");
            Check(OrchardUpdater.Asset(release,release.ZipName,4096).Size==123,"update exact GitHub asset");
            release.Assets[0].Url="https://example.com/fake.zip";
            bool rejected=false;try{OrchardUpdater.Asset(release,release.ZipName,4096);}catch(InvalidDataException){rejected=true;}
            Check(rejected,"update rejects untrusted assets");
            release.Assets[0].Url="https://github.com/Fey142/Other-Repository/releases/download/0.10.0/"+release.ZipName;
            rejected=false;try{OrchardUpdater.Asset(release,release.ZipName,4096);}catch(InvalidDataException){rejected=true;}
            Check(rejected,"update rejects another GitHub repository");
            release.Prerelease=true;Check(!OrchardUpdater.IsNewer(release,"0.8.1"),"ignore prerelease");
            release.Prerelease=false;release.Draft=true;Check(!OrchardUpdater.IsNewer(release,"0.8.1"),"ignore draft");
            Check(OrchardUpdater.VersionOf("v1.0.0")==new Version(1,0,0)&&OrchardUpdater.VersionOf("1.0.0-beta")==null,"reject malformed and prerelease version");
            Check(OrchardUpdater.Quote(@"C:\My Orchard\")=="\"C:\\My Orchard\\\\\"","quote Windows folder with trailing separator");
            string sha=new string('a',64);
            Check(OrchardUpdater.ParseChecksum(sha+"  "+release.ZipName+"\r\n",release.ZipName)==sha,"parse exact SHA-256");
            rejected=false;try{OrchardUpdater.ParseChecksum(sha+" other.zip",release.ZipName);}catch(InvalidDataException){rejected=true;}
            Check(rejected,"reject missing checksum");
            foreach(string path in new[]{"../Data/orchard.json","Data/orchard.json","Catalog/../x","C:/test.exe","Catalog\\entries.tsv","My Orchard.exe:evil","references/local.tif","references/fruit-icons/LICENSE.md/","Catalog//entries.tsv","Catalog/entries.tsv."})
                Check(!OrchardUpdater.Allowed(path),"update rejects unsafe path "+path);
            Check(OrchardUpdater.Allowed("Catalog/entries.tsv")&&OrchardUpdater.Allowed("My Orchard.exe"),"accept known distributed files");
            Check(OrchardUpdater.LogicalName(OrchardUpdater.BrandedExecutable,true)==OrchardUpdater.LegacyExecutable &&
                OrchardUpdater.InstalledName(OrchardUpdater.LegacyExecutable,true)==OrchardUpdater.BrandedExecutable &&
                OrchardUpdater.InstalledName(OrchardUpdater.LegacyExecutable,false)==OrchardUpdater.LegacyExecutable,
                "branded executable maps to the stable update protocol without aliasing user files");
            rejected=false;try{OrchardUpdater.LogicalName(OrchardUpdater.LegacyExecutable,true);}catch(InvalidDataException){rejected=true;}
            Check(rejected,"reject legacy executable in branded package");
            rejected=false;try{OrchardUpdater.LogicalName(OrchardUpdater.BrandedExecutable,false);}catch(InvalidDataException){rejected=true;}
            Check(rejected,"reject branded executable in legacy package");
            foreach(bool branded in new[]{false,true}) {
                string sampleZip=Path.Combine(folder,branded?"branded.zip":"legacy.zip");
                string samplePayload=Path.Combine(folder,branded?"branded-payload":"legacy-payload");
                using(var stream=File.Create(sampleZip))using(var a=new ZipArchive(stream,ZipArchiveMode.Create)) {
                    foreach(var name in OrchardUpdater.DistributionFiles()) {
                        var entry=a.CreateEntry((branded?OrchardUpdater.BrandedZipRoot:OrchardUpdater.LegacyZipRoot)+OrchardUpdater.InstalledName(name,branded));
                        using(var output=entry.Open()) {
                            if(name==OrchardUpdater.LegacyExecutable) {
                                using(var input=File.OpenRead(typeof(App).Assembly.Location))input.CopyTo(output);
                            } else output.WriteByte(42);
                        }
                    }
                }
                var files=OrchardUpdater.Extract(sampleZip,samplePayload,OrchardUpdater.Hash(sampleZip),OrchardUpdater.VersionOf(ReleaseVersion));
                Check(files.Contains(OrchardUpdater.LegacyExecutable)&&File.Exists(Path.Combine(samplePayload,OrchardUpdater.LegacyExecutable)),
                    "both full archive layouts normalize to a verified executable: "+branded);
            }
            string mixedZip=Path.Combine(folder,"mixed.zip");
            using(var stream=File.Create(mixedZip))using(var a=new ZipArchive(stream,ZipArchiveMode.Create)) {
                using(var w=new StreamWriter(a.CreateEntry(OrchardUpdater.BrandedZipRoot+"Instructions.txt").Open()))w.Write("new");
                using(var w=new StreamWriter(a.CreateEntry(OrchardUpdater.LegacyZipRoot+"CHANGELOG.md").Open()))w.Write("old");
            }
            rejected=false;try{OrchardUpdater.Extract(mixedZip,Path.Combine(folder,"mixed"),OrchardUpdater.Hash(mixedZip),OrchardUpdater.VersionOf(ReleaseVersion));}catch(InvalidDataException){rejected=true;}
            Check(rejected,"reject mixed legacy and branded roots");

            Check(new System.Collections.Generic.HashSet<string>(OrchardUpdater.DistributionFiles(),StringComparer.Ordinal)
                .SetEquals(File.ReadAllLines("distribution-files.txt")) &&
                OrchardUpdater.Allowed("Catalog/variety-details.tsv") &&
                !OrchardUpdater.Allowed("Catalog/saskatoon-details.tsv"),"shared release manifest and current catalog filename");
            string stage=OrchardUpdater.CreateStage();
            string rollback=Path.Combine(stage,"rollback","Catalog");
            Directory.CreateDirectory(rollback);
            string preserved=Path.Combine(rollback,"entries.tsv");
            File.WriteAllText(preserved,"previous");
            File.WriteAllText(Path.Combine(stage,"result.txt"),"Failed");
            Check(!OrchardUpdater.CleanStage(stage) && !OrchardUpdater.CleanStage(stage,true) &&
                  File.Exists(preserved),"retain rollback files on update failure");
            File.WriteAllText(Path.Combine(stage,"result.txt"),"Updated successfully.");
            File.WriteAllText(Path.Combine(stage,"package.zip"),"download");
            File.WriteAllText(Path.Combine(stage,"UpdateHelper.exe"),"running");
            using(var locked=File.OpenRead(Path.Combine(stage,"UpdateHelper.exe"))) {
                Check(!OrchardUpdater.CleanStage(stage) && !File.Exists(preserved) &&
                    !File.Exists(Path.Combine(stage,"package.zip")),"successful update releases large files before helper exits");
            }
            Check(OrchardUpdater.CleanStage(stage) && !Directory.Exists(stage),"clean completed stage after helper exits");
            stage=OrchardUpdater.CreateStage();
            File.WriteAllText(Path.Combine(stage,"patch.zip"),"partial");
            Check(OrchardUpdater.CleanStage(stage,true) && !Directory.Exists(stage),"clean incomplete download before install");
            Check(!OrchardUpdater.CleanStage(folder,true) && Directory.Exists(folder),"cleanup ignores other directories");

            string zip=Path.Combine(folder,"bad.zip");
            using(var s=File.Create(zip))using(var a=new ZipArchive(s,ZipArchiveMode.Create))using(var w=new StreamWriter(a.CreateEntry("My Orchard/../Data/orchard.json").Open()))w.Write("bad");
            rejected=false;try{OrchardUpdater.Extract(zip,Path.Combine(folder,"bad-hash"),sha,new Version(0,9,0));}catch(InvalidDataException){rejected=true;}
            Check(rejected,"update rejects checksum mismatch before extraction");
            rejected=false;try{OrchardUpdater.Extract(zip,Path.Combine(folder,"bad-path"),OrchardUpdater.Hash(zip),new Version(0,9,0));}catch(InvalidDataException){rejected=true;}
            Check(rejected&&!File.Exists(Path.Combine(folder,"Data","orchard.json")),"update rejects traversal");
            string src=Path.Combine(folder,"source"),dest=Path.Combine(folder,"app");
            Directory.CreateDirectory(src);Directory.CreateDirectory(dest);Directory.CreateDirectory(Path.Combine(dest,"Data"));
            File.WriteAllText(Path.Combine(dest,"Data","orchard.json"),"fictional plant");
            File.WriteAllText(Path.Combine(dest,"Data","theme.txt"),"CharcoalGrove");
            File.WriteAllText(Path.Combine(dest,"Instructions.txt"),"old instructions");
            File.WriteAllText(Path.Combine(dest,"CHANGELOG.md"),"old changelog");
            File.WriteAllText(Path.Combine(src,"Instructions.txt"),"new instructions");
            File.WriteAllText(Path.Combine(src,"CHANGELOG.md"),"new changelog");
            var list=new[]{"Instructions.txt","CHANGELOG.md"};
            var tx=new OrchardUpdater.Transaction();
            rejected=false;try{tx.Install(src,dest,Path.Combine(folder,"interrupted"),list,1);}catch(IOException){rejected=true;}
            Check(rejected&&File.ReadAllText(Path.Combine(dest,"Instructions.txt"))=="old instructions"&&File.ReadAllText(Path.Combine(dest,"CHANGELOG.md"))=="old changelog","update rollback after interrupted replacement");
            tx=new OrchardUpdater.Transaction();tx.Install(src,dest,Path.Combine(folder,"backup"),list);
            Check(File.ReadAllText(Path.Combine(dest,"Instructions.txt"))=="new instructions"&&File.ReadAllText(Path.Combine(dest,"Data","orchard.json"))=="fictional plant"&&File.ReadAllText(Path.Combine(dest,"Data","theme.txt"))=="CharcoalGrove","update preserves journal and settings");
            tx.Rollback();Check(File.ReadAllText(Path.Combine(dest,"Instructions.txt"))=="old instructions","rollback previous files");
            string newExe=Path.Combine(dest,OrchardUpdater.BrandedExecutable);
            File.WriteAllText(newExe,"old branded binary");
            File.WriteAllText(Path.Combine(src,OrchardUpdater.LegacyExecutable),"new binary");
            tx=new OrchardUpdater.Transaction();
            tx.Install(src,dest,Path.Combine(folder,"branded-backup"),new[]{OrchardUpdater.LegacyExecutable},branded:true);
            Check(File.ReadAllText(newExe)=="new binary"&&!File.Exists(Path.Combine(dest,OrchardUpdater.LegacyExecutable)) &&
                  File.ReadAllText(Path.Combine(dest,"Data","orchard.json"))=="fictional plant","branded install changes only its executable");
            tx.Rollback();
            Check(File.ReadAllText(newExe)=="old branded binary","branded rollback restores previous executable");
            var next=new OrchardRelease{Tag="0.9.0",Assets=new System.Collections.Generic.List<ReleaseAsset>{
                new ReleaseAsset{Name="My-Orchard-0.9.0-Windows.zip",Size=500,Url="https://github.com/Fey142/My-Garden-Planner/releases/download/0.9.0/My-Orchard-0.9.0-Windows.zip"},
                new ReleaseAsset{Name="My-Orchard-0.8.2-to-0.9.0-Update.zip",Size=120,Url="https://github.com/Fey142/My-Garden-Planner/releases/download/0.9.0/My-Orchard-0.8.2-to-0.9.0-Update.zip"}}};
            Check(OrchardUpdater.PatchAsset(next,"0.8.2").Size==120,"prefer compatible smaller patch");
            Check(OrchardUpdater.Allowed("My Orchard.assets.zip")&&!OrchardUpdater.Allowed("Assets/unknown.dll"),"allow only the distributed asset pack");
            Check(OrchardUpdater.FullAsset(next).Name==next.ZipName,"legacy full release remains supported");
            next.Assets.Add(new ReleaseAsset{Name=next.BrandedZipName,Size=500,Url="https://github.com/Fey142/My-Garden-Planner/releases/download/0.9.0/"+next.BrandedZipName});
            Check(OrchardUpdater.FullAsset(next).Name==next.BrandedZipName,"new branded full archive preferred");
            next.Assets.RemoveAt(next.Assets.Count-1);
            next.Assets.Add(new ReleaseAsset{Name="My-Orchard-0.9.0-Windows-split.zip",Size=499,Url="https://github.com/Fey142/My-Garden-Planner/releases/download/0.9.0/My-Orchard-0.9.0-Windows-split.zip"});
            Check(OrchardUpdater.FullAsset(next).Name.EndsWith("-split.zip"),"prefer compatible split distribution over legacy full ZIP");
            next.Assets.RemoveAt(2);
            Check(OrchardUpdater.PatchAsset(next,"0.8.1")==null,"skipped release uses full ZIP without intermediate upgrades");
            next.Assets[1].Url="https://example.com/patch.zip";
            Check(OrchardUpdater.PatchAsset(next,"0.8.2")==null,"untrusted optional patch falls back to full release");
            next.Assets[1].Url="https://github.com/Fey142/My-Garden-Planner/releases/download/0.9.0/My-Orchard-0.8.2-to-0.9.0-Update.zip";next.Assets[1].Size=501;
            Check(OrchardUpdater.PatchAsset(next,"0.8.2")==null,"larger patch falls back to full release");
            Check(OrchardUpdater.CompactNotes("### Plants\n- **Fixed** filters.\n\n### Windows download\nExtract ZIP.\n[Guide](https://example.com)",new Version(0,9,0))=="Plants\n- Fixed filters.","update dialog omits installation instructions and links");
            Check(OrchardUpdater.CompactNotes("## 0.9.0\n- New\n## 0.8.2\n- Old",new Version(0,9,0))=="- New","update dialog excludes older version notes");
            Check(new UpdateTransfer{Received=1250000,Total=2500000,Seconds=1}.Percent==50,"real byte download progress");
            using(var store=new Store(Path.Combine(folder,"ui-data"))) {
                var app=new App(store);
                Check(app.win.Title=="My Garden Planner" && app.Text("BrandTitle").Text=="My Garden Planner" &&
                    app.Text("AppVersion").Text=="v"+ReleaseVersion,"branded title, header and version");
                foreach(var language in new[]{"en","sl","de"}){
                    Lang.Code=language;app.ShowLanguage();
                    Check(Lang.T("Welcome to My Garden Planner").Contains("My Garden Planner"),"localized branded welcome "+language);
                }
                Lang.Code="en";app.ShowLanguage();
                Check(app.UI<FrameworkElement>("UpdateBadge").Visibility==Visibility.Collapsed&&app.Text("UpdateCurrent").Text=="v"+ReleaseVersion,"no badge at startup until check");
                app.updateRelease=new OrchardRelease{Tag="99.0.0"};app.updateAvailable=true;app.updateStatus="Update available";
                foreach(var language in new[]{"en","sl","de"}){
                    Lang.Code=language;app.ShowLanguage();app.RefreshUpdateStatus();
                    Check(app.UI<FrameworkElement>("UpdateBadge").Visibility==Visibility.Visible&&app.Btn("InstallUpdate").Visibility==Visibility.Visible&&app.Text("UpdateStatus").Text==Lang.T("Update available")+" v99.0.0","localized update badge "+language);
                }
                var badge=app.UI<System.Windows.Controls.Border>("UpdateBadge");
                var arrow=(System.Windows.Shapes.Path)badge.Child;
                foreach(ColorPalette palette in Enum.GetValues(typeof(ColorPalette))) {
                    app.UI<System.Windows.Controls.RadioButton>(palette.ToString()).IsChecked=true;
                    Check(badge.Width==18&&badge.Height==18&&badge.CornerRadius.TopLeft==9&&badge.BorderThickness.Left==1.5&&
                        ((System.Windows.Media.SolidColorBrush)badge.BorderBrush).Color==((System.Windows.Media.SolidColorBrush)app.theme["Trash"]).Color&&
                        ((System.Windows.Media.SolidColorBrush)arrow.Stroke).Color==((System.Windows.Media.SolidColorBrush)badge.BorderBrush).Color&&
                        arrow.HorizontalAlignment==HorizontalAlignment.Center&&arrow.VerticalAlignment==VerticalAlignment.Center,
                        "red circular update badge "+palette);
                }
                app.updateAvailable=false;app.updateStatus="You are on the latest version.";app.RefreshUpdateStatus();
                Check(app.UI<FrameworkElement>("UpdateBadge").Visibility==Visibility.Collapsed,"hide badge when current");
                Lang.Code="en";
                var offline=new System.Threading.Tasks.TaskCompletionSource<OrchardRelease>();
                offline.SetException(new IOException("Offline fixture"));
                app.fetchUpdate=()=>offline.Task;
                app.CheckUpdate(true);
                Check(app.updateStatus=="Check for updates."&&!app.updateAvailable,"silent offline check");
                app.CheckUpdate(false);
                Check(app.updateStatus=="Could not check for updates. Try again.","manual offline check");
            }
        }
    }
}
