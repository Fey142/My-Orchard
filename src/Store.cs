using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;

namespace Orchard
{
    public sealed class Tree
    {
        public string Id = Guid.NewGuid().ToString("N");
        public double? E, N, Latitude, Longitude;
        public string Species="", Variety="", Rootstock="", Year="", Location="", Notes="", Status="Planted";
        public string VarietyDescription="";
        public bool Archived;
        public string ArchiveDate,ArchiveReason;
        // Only the old preset codes are translated. User text may itself be "Other".
        public bool CustomArchiveReason;
        internal static bool ValidArchiveDate(string value)
        {
            DateTime date;
            return String.IsNullOrEmpty(value) || DateTime.TryParseExact(value,"yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out date);
        }
        public int? PlantingMonth, PlantingDay;
        public RipeningPeriod? Ripening;
        public bool AutomaticSeedlingRootstock;
        internal PlantingDate Date {
            get { return new PlantingDate{Year=Year,Month=PlantingMonth,Day=PlantingDay}; }
            set { Year=value.Year; PlantingMonth=value.Month; PlantingDay=value.Day; }
        }
        public List<string> Photos = new List<string>();
        internal Tree WithPhotos(List<string> photos)
        {
            var copy=(Tree)MemberwiseClone();
            copy.Photos=photos;
            return copy;
        }
        public string Title { get { return String.IsNullOrWhiteSpace(Variety) ? Species : Variety; } }
        public string Subtitle { get { return String.Join("  ·  ", new[]{Variety.Length>0 ? Species : "", Location}.Where(x=>x.Length>0).DefaultIfEmpty(Status)); } }
        public bool Matches(string search)
        {
            string fields=String.Join(" ", Species, Variety, Rootstock, Year, Location, Notes, Status);
            return search.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries)
                .All(word=>fields.IndexOf(word,StringComparison.CurrentCultureIgnoreCase)>=0);
        }
    }

    public sealed class UserOption
    {
        public string SpeciesId, Kind, Name;
    }

    public sealed class MapBookmark
    {
        public string Name;
        public double Latitude, Longitude;
        public int Zoom;
        public double LocalScale;
    }

    public sealed class OrchardFile
    {
        public List<MapBookmark> Bookmarks;
        public List<UserOption> UserOptions;
        public int Version=1;
        public List<Tree> Trees=new List<Tree>();
    }

    internal enum HarvestMode { Individual, Species, Everything }

    [DataContract]
    internal sealed class HarvestView
    {
        [DataMember] public bool Grouped;
        [DataMember] public string Mode;
        [DataMember(EmitDefaultValue=false)] public int? PinnedDay;
        [DataMember(EmitDefaultValue=false)] public bool TableDayLocked;
        [DataMember(EmitDefaultValue=false)] public bool HidePlanned;

        internal HarvestMode SelectedMode {
            get {
                HarvestMode mode;
                if(Enum.TryParse(Mode,out mode) && Enum.IsDefined(typeof(HarvestMode),mode)) return mode;
                // Older preferences only recorded the Group by species checkbox.
                return Grouped ? HarvestMode.Species : HarvestMode.Individual;
            }
        }
        [DataMember(IsRequired=true)] public string[] Expanded=new string[0];
    }

    public sealed class Store : IDisposable
    {
        const int Limit=64*1024*1024;
        readonly string root, manifest, photos;
        readonly FileStream session;
        public List<Tree> Trees { get; private set; }
        internal List<MapBookmark> Bookmarks {get; private set;}
        internal IEnumerable<Tree> ActivePlants { get { return Trees.Where(t=>!t.Archived); } }

        internal void SetArchived(Tree plant,bool archived,string reason=null)
        {
            var next=new List<Tree>(Trees);
            int i=next.IndexOf(plant);
            if(i<0) throw new InvalidOperationException(Lang.T("The plant has changed."));
            var copy=plant.WithPhotos(new List<string>(plant.Photos));
            copy.Archived=archived;
            copy.ArchiveDate=archived?DateTime.Today.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture):null;
            copy.ArchiveReason=archived && !String.IsNullOrWhiteSpace(reason)?reason:null;
            copy.CustomArchiveReason=copy.ArchiveReason!=null;
            next[i]=copy;
            Save(next);
        }
        // Publish a new list only after the combined manifest has been replaced.
        internal List<UserOption> UserOptions {get; private set;}
        readonly Lazy<Catalog> catalog=new Lazy<Catalog>(()=>new Catalog());
        internal Catalog Catalog { get {return catalog.Value;} }
        public bool NeedsRecovery { get; private set; }

        public Store(string folder)
        {
            root=Path.GetFullPath(folder);
            manifest=Path.Combine(root,"orchard.json");
            photos=Path.Combine(root,"Photos");
            Directory.CreateDirectory(photos);
            try { session=new FileStream(Path.Combine(root,"session.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose); }
            catch(IOException) { throw new IOException(Lang.T("My Garden Planner may already be open. Close the other window and try again.")); }
            try {
                Trees=new List<Tree>();
                Bookmarks=new List<MapBookmark>();
                UserOptions=new List<UserOption>();
                if(File.Exists(manifest)) using(var f=File.OpenRead(manifest)) {
                    try { var data=Read(f); Trees=data.Trees; UserOptions=data.UserOptions; Bookmarks=data.Bookmarks; }
                    catch(System.Runtime.Serialization.SerializationException) { NeedsRecovery=true; }
                    catch(System.Xml.XmlException) { NeedsRecovery=true; }
                    catch(InvalidDataException) { NeedsRecovery=true; }
                }
            } catch { Dispose(); throw; }
        }
        public void Dispose() { ReleasePhotos(); session.Dispose(); }
        public string Photo(string name) { return Path.Combine(photos,name); }
        static IEnumerable<string> Names(IEnumerable<Tree> trees) { return trees.SelectMany(t=>t.Photos).Distinct(); }
        public static bool ValidYear(string year) { return year!=null && (year=="" || Regex.IsMatch(year,@"\A[1-9][0-9]{3}\z")); }
        static void Validate(List<Tree> list)
        {
            var ids=new HashSet<string>();
            if(list==null) throw new InvalidDataException(Lang.T("Missing plant list."));
            foreach(Tree t in list) {
                Guid id;
                if(t==null || !Guid.TryParseExact(t.Id,"N",out id) || !ids.Add(t.Id) ||
                   t.E.HasValue!=t.N.HasValue || (t.E.HasValue && (!Finite(t.E.Value) || !Finite(t.N.Value))) ||
                   t.Latitude.HasValue!=t.Longitude.HasValue ||
                   (t.Latitude.HasValue && (t.E.HasValue || !MapProjection.OnWorldMap(
                       new System.Windows.Point(t.Longitude.Value,t.Latitude.Value)))) ||
                   String.IsNullOrWhiteSpace(t.Species) || t.Species.Length>100 ||
                   t.Variety==null || t.Variety.Length>150 || t.Rootstock==null || t.Rootstock.Length>150 ||
                   (t.VarietyDescription!=null && t.VarietyDescription.Length>100000) ||
                   t.Location==null || t.Location.Length>300 || t.Notes==null || t.Notes.Length>100000 ||
                   (t.Ripening.HasValue && !t.Ripening.Value.IsValid) ||
                   !Tree.ValidArchiveDate(t.ArchiveDate) ||
                   (t.ArchiveReason!=null && t.ArchiveReason.Length>100000) ||
                   !t.Date.IsValid || (t.Status!="Planted" && t.Status!="Planned") || t.Photos==null ||
                   t.Photos.Any(p=>p==null || !Regex.IsMatch(p,@"\A[a-f0-9]{64}\.(jpg|png|gif|bmp)\z")))
                    throw new InvalidDataException(Lang.T("The garden contains an invalid plant or photo reference."));
            }
        }
        static bool Finite(double value) { return !Double.IsNaN(value) && !Double.IsInfinity(value); }
        OrchardFile Read(Stream s)
        {
            var obj=(OrchardFile)new DataContractJsonSerializer(typeof(OrchardFile)).ReadObject(s);
            if(obj==null || obj.Version!=1) throw new InvalidDataException(Lang.T("Unsupported backup version."));
            Validate(obj.Trees);
            if(obj.Bookmarks==null) obj.Bookmarks=new List<MapBookmark>();
            ValidateBookmarks(obj.Bookmarks);
            // Older orchards and backups do not have a per-plant description.
            foreach(var tree in obj.Trees) if(tree.VarietyDescription==null) tree.VarietyDescription="";
            if(obj.UserOptions==null) {
                // Older backups only record the choices still attached to saved plants.
                obj.UserOptions=new List<UserOption>();
                foreach(var tree in obj.Trees) Catalog.Remember(obj.UserOptions,tree);
            } else if(obj.UserOptions.Any(x=>x==null || String.IsNullOrWhiteSpace(x.SpeciesId) ||
                x.SpeciesId.Length>512 || (x.Kind!="S" && x.Kind!="V" && x.Kind!="R") ||
                String.IsNullOrWhiteSpace(x.Name) || x.Name.Length>(x.Kind=="S"?100:150)))
                throw new InvalidDataException(Lang.T("The garden contains an invalid plant or photo reference."));
            return obj;
        }
        static void ValidateBookmarks(List<MapBookmark> bookmarks)
        {
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var b in bookmarks)
                if(b==null || String.IsNullOrWhiteSpace(b.Name) || b.Name.Length>80 || !names.Add(b.Name.Trim()) ||
                    !MapProjection.OnWorldMap(new System.Windows.Point(b.Longitude,b.Latitude)) ||
                    b.Zoom<0 || b.Zoom>22 || !Finite(b.LocalScale) || b.LocalScale<0 || b.LocalScale>100000)
                    throw new InvalidDataException(Lang.T("Invalid map bookmark."));
        }
        static void Write(Stream s,List<Tree> trees,List<UserOption> options,List<MapBookmark> bookmarks)
        {
            new DataContractJsonSerializer(typeof(OrchardFile)).WriteObject(s,new OrchardFile{ Trees=trees,UserOptions=options,Bookmarks=bookmarks });
        }
        static void Replace(string temp,string dest)
        {
            if(File.Exists(dest)) File.Replace(temp,dest,null);
            else File.Move(temp,dest);
        }
        static void Cleanup(string path)
        {
            try { File.Delete(path); } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
        // Keep this local view preference separate from plant records and backups.
        string PlantSortPath { get { return Path.Combine(root,"plant-sort.txt"); } }
        internal string LoadPlantSort()
        {
            try {
                var file=new FileInfo(PlantSortPath);
                if(file.Exists && file.Length<=64) return File.ReadAllText(file.FullName).Trim();
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
            return null;
        }
        internal void SavePlantSort(string order)
        {
            string temp=Path.Combine(root,Guid.NewGuid().ToString("N")+".tmp");
            try {
                File.WriteAllText(temp,order);
                Replace(temp,PlantSortPath);
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
            finally { Cleanup(temp); }
        }
        // This preference belongs to the local view, not the orchard or its backups.
        string ThemePath { get { return Path.Combine(root,"theme.txt"); } }
        internal ColorPalette LoadPalette()
        {
            try {
                var file=new FileInfo(ThemePath);
                if(file.Exists && file.Length<=32) {
                    switch(File.ReadAllText(file.FullName).Trim()) {
                        case "Dark": case "MossyMidnight": return ColorPalette.MossyMidnight;
                        case "CharcoalGrove": return ColorPalette.CharcoalGrove;
                        case "Light": case "DaylightBlaze": return ColorPalette.DaylightBlaze;
                    }
                }
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
            return ColorPalette.DaylightBlaze;
        }
        internal string LoadLanguage()
        {
            try {
                var file=new FileInfo(Path.Combine(root,"language.txt"));
                string code=file.Exists && file.Length<=16?File.ReadAllText(file.FullName).Trim():"en";
                return code=="sl" || code=="de"?code:"en";
            } catch(IOException) { return "en"; } catch(UnauthorizedAccessException) { return "en"; }
        }
        internal bool SaveLanguage(string code) { return SavePreference(Path.Combine(root,"language.txt"),code); }
        internal bool SavePalette(ColorPalette choice) { return SavePreference(ThemePath,choice.ToString()); }
        bool SavePreference(string path,string value)
        {
            string temp=Path.Combine(root,Guid.NewGuid().ToString("N")+".tmp");
            try {
                File.WriteAllText(temp,value);
                Replace(temp,path);
                return true;
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
            finally { Cleanup(temp); }
            return false;
        }

        string HarvestViewPath { get { return Path.Combine(root,"harvest-view.json"); } }

        internal HarvestView LoadHarvestView()
        {
            try {
                var file=new FileInfo(HarvestViewPath);
                if(file.Exists && file.Length<=1024*1024) using(var stream=file.OpenRead()) {
                    var view=(HarvestView)new DataContractJsonSerializer(typeof(HarvestView)).ReadObject(stream);
                    if(view!=null && view.Expanded!=null && view.Expanded.All(s=>!String.IsNullOrWhiteSpace(s)))
                        return view;
                }
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
            catch(SerializationException) {} catch(System.Xml.XmlException) {}
            return new HarvestView();
        }

        internal void SaveHarvestView(HarvestMode mode,IEnumerable<string> expanded,int? pinnedDay,bool tableDayLocked,bool hidePlanned)
        {
            string temp=Path.Combine(root,Guid.NewGuid().ToString("N")+".tmp");
            try {
                var view=new HarvestView{
                    Mode=mode.ToString(),Grouped=mode==HarvestMode.Species,PinnedDay=pinnedDay,TableDayLocked=tableDayLocked,
                    HidePlanned=hidePlanned,
                    Expanded=expanded.OrderBy(s=>s,StringComparer.OrdinalIgnoreCase).ToArray()
                };
                using(var stream=File.Create(temp))
                    new DataContractJsonSerializer(typeof(HarvestView)).WriteObject(stream,view);
                Replace(temp,HarvestViewPath);
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
            finally { Cleanup(temp); }
        }

        // A removed photo stays on disk while its Undo action is offered.
        // Only managed names from saved records can enter this set.
        readonly HashSet<string> retainedPhotos=new HashSet<string>();

        internal void ChangePhotos(Tree tree,List<string> photos)
        {
            var next=new List<Tree>(Trees);
            int index=next.IndexOf(tree);
            if(index<0) throw new InvalidOperationException(Lang.T("The plant has changed."));
            next[index]=tree.WithPhotos(photos);
            var held=tree.Photos.Except(photos).Where(retainedPhotos.Add).ToList();
            try { Save(next); }
            catch { retainedPhotos.ExceptWith(held); throw; }
        }

        internal void ReleasePhotos()
        {
            if(retainedPhotos.Count==0) return;
            foreach(string name in retainedPhotos.Except(Names(Trees))) Cleanup(Photo(name));
            retainedPhotos.Clear();
        }

        public void Save(List<Tree> next) { Save(next,UserOptions); }
        internal void SaveBookmarks(List<MapBookmark> bookmarks) { Save(Trees,UserOptions,bookmarks); }
        void Save(List<Tree> next,List<UserOption> options,List<MapBookmark> bookmarks=null)
        {
            bookmarks=bookmarks??Bookmarks;
            ValidateBookmarks(bookmarks);
            if(NeedsRecovery) throw new InvalidDataException(Lang.T("Restore a valid backup before saving changes."));
            Validate(next);
            var unused=Names(Trees).Except(Names(next)).ToList();
            string tmp=Path.Combine(root,Guid.NewGuid().ToString("N")+".tmp");
            try {
                using(var f=File.Create(tmp)) {
                    Write(f,next,options,bookmarks);
                    if(f.Length>Limit) throw new InvalidDataException(Lang.T("Plant data exceeds 64 MB."));
                    f.Flush(true);
                }
                Replace(tmp,manifest);
                Trees=next;
                UserOptions=options;
                Bookmarks=bookmarks;
            } finally { Cleanup(tmp); }
            foreach(string name in unused.Except(retainedPhotos)) Cleanup(Photo(name));
        }
        static string Hash(string path)
        {
            using(var f=File.OpenRead(path))
            using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").ToLowerInvariant();
        }
        public static BitmapSource Picture(string path,int width)
        {
            using(var file=File.OpenRead(path)) {
                if(file.Length>Limit) throw new InvalidDataException(Lang.T("Choose a photo smaller than 64 MB."));
                var decoder=BitmapDecoder.Create(file,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
                var frame=decoder.Frames[0];
                if((long)frame.PixelWidth*frame.PixelHeight>100000000) throw new InvalidDataException(Lang.T("Choose a photo under 100 megapixels."));
                int orientation=1;
                if(decoder is JpegBitmapDecoder) {
                    try {
                        var meta=frame.Metadata as BitmapMetadata;
                        if(meta!=null) orientation=Convert.ToInt32(meta.GetQuery("/app1/ifd/{ushort=274}"));
                    } catch(NotSupportedException) {}
                }
                file.Position=0;
                var image=new BitmapImage();
                image.BeginInit();
                image.StreamSource=file;
                image.CacheOption=BitmapCacheOption.OnLoad;
                if(frame.PixelWidth>=frame.PixelHeight) image.DecodePixelWidth=Math.Min(frame.PixelWidth,width);
                else image.DecodePixelHeight=Math.Min(frame.PixelHeight,width);
                image.Rotation=orientation==6 ? Rotation.Rotate90 : orientation==3 ? Rotation.Rotate180 : orientation==8 ? Rotation.Rotate270 : Rotation.Rotate0;
                image.EndInit();
                image.Freeze();
                return image;
            }
        }

        // Copy selected files only on Save. Backups and imports use the same content checks.
        string Import(Stream input,string extension,string expected,Dictionary<string,string> pending=null)
        {
            string tmp=Photo(Guid.NewGuid().ToString("N")+".tmp");
            try {
                using(var dest=File.Create(tmp)) {
                    byte[] buffer=new byte[81920];
                    int n;
                    while((n=input.Read(buffer,0,buffer.Length))>0) {
                        if(dest.Length+n>Limit) throw new InvalidDataException(Lang.T("Photo exceeds 64 MB."));
                        dest.Write(buffer,0,n);
                    }
                }
                string digest=Hash(tmp), name=digest+extension;
                if(expected!=null && expected!=name) throw new InvalidDataException(Lang.T("A photo in this backup is damaged."));
                Picture(tmp,240);
                string target=Photo(name);
                if(!File.Exists(target) || Hash(target)!=digest) {
                    if(pending==null) Replace(tmp,target);
                    else {
                        // Defer all replacements until the ZIP and the safety copy are complete.
                        pending.Add(name,tmp);
                        tmp=null;
                    }
                }
                return name;
            } finally { if(tmp!=null) Cleanup(tmp); }
        }

        public void Upsert(Tree tree,IEnumerable<string> paths)
        {
            var next=new List<Tree>(Trees);
            int i=next.FindIndex(t=>t.Id==tree.Id);
            var added=new HashSet<string>();
            var existing=new HashSet<string>(Names(Trees));
            try {
                tree.Photos=new List<string>();
                foreach(string path in paths) {
                    string name=Path.GetFileName(path);
                    if(!existing.Contains(name) || !String.Equals(path,Photo(name),StringComparison.OrdinalIgnoreCase)) {
                        string ext=Path.GetExtension(path).ToLowerInvariant();
                        if(ext==".jpeg") ext=".jpg";
                        if(!new[]{".jpg",".png",".gif",".bmp"}.Contains(ext)) throw new InvalidDataException(Lang.T("Choose a JPG, PNG, GIF or BMP photo."));
                        using(var f=File.OpenRead(path)) name=Import(f,ext,null);
                        if(!existing.Contains(name)) added.Add(name);
                    }
                    if(!tree.Photos.Contains(name)) tree.Photos.Add(name);
                }
                if(i<0) next.Add(tree); else next[i]=tree;
                var options=new List<UserOption>(UserOptions);
                Catalog.Remember(options,tree,i<0?null:Trees[i]);
                Save(next,options);
            } catch { foreach(string name in added) Cleanup(Photo(name)); throw; }
        }
        internal bool RemoveSuggestion(Suggestion choice)
        {
            if(choice==null || !choice.CanRemove) return false;
            var options=new List<UserOption>(UserOptions);
            if(!options.Remove(choice.Option)) return false;
            Save(Trees,options);
            return true;
        }

        public void Export(string file) { WriteBackup(file,null); }

        // Only a pre-restore safety copy may omit broken links. Manual exports
        // and the mandatory backup before an update always remain strict.
        void WriteBackup(string file,Func<bool> confirmRecovery)
        {
            if(!file.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(Lang.T("Use a .zip file name."));
            string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                using(var stream=File.Create(temp))
                using(var zip=new ZipArchive(stream,ZipArchiveMode.Create)) {
                    var unavailable=new HashSet<string>();
                    foreach(var name in Names(Trees)) {
                        string path=Photo(name);
                        bool exists=File.Exists(path);
                        bool valid=exists && name.StartsWith(Hash(path),StringComparison.Ordinal);
                        if(!valid) {
                            if(confirmRecovery==null) {
                                var tree=Trees.First(t=>t.Photos.Contains(name));
                                throw new InvalidDataException(Lang.T("A photo for ")+tree.Title+Lang.T(" is missing or damaged. Remove or replace it in Edit plant before exporting."));
                            }
                            if(unavailable.Count==0 && !confirmRecovery()) throw new OperationCanceledException();
                            unavailable.Add(name);
                            if(!exists) continue;
                        }
                        string entry=(valid?"Photos/":"Recovery/Photos/")+name;
                        using(var s=zip.CreateEntry(entry,CompressionLevel.NoCompression).Open())
                        using(var input=File.OpenRead(path)) input.CopyTo(s);
                    }
                    var snapshot=Trees;
                    if(unavailable.Count!=0) {
                        // Retain original references and any damaged bytes separately.
                        using(var s=zip.CreateEntry("Recovery/original-orchard.json").Open())
                            Write(s,Trees,UserOptions,Bookmarks);
                        snapshot=Trees.Select(t=>t.WithPhotos(t.Photos.Where(n=>!unavailable.Contains(n)).ToList())).ToList();
                    }
                    using(var s=zip.CreateEntry("orchard.json").Open()) Write(s,snapshot,UserOptions,Bookmarks);
                }
                Replace(temp,file);
            } finally { Cleanup(temp); }
        }

        public string Restore(string file,Func<bool> confirmRecovery=null)
        {
            var imported=new List<string>();
            var pending=new Dictionary<string,string>();
            try {
                OrchardFile next;
                using(var stream=File.OpenRead(file))
                using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)) {
                    var item=zip.GetEntry("orchard.json");
                    if(item==null || item.Length>Limit) throw new InvalidDataException(Lang.T("This is not a valid My Garden Planner backup."));
                    using(var s=item.Open()) next=Read(s);
                    foreach(string name in Names(next.Trees)) {
                        var photo=zip.GetEntry("Photos/"+name);
                        if(photo==null || photo.Length>Limit) throw new InvalidDataException(Lang.T("A photo is missing or too large."));
                        using(var s=photo.Open()) Import(s,Path.GetExtension(name),name,pending);
                    }
                }
                string previous=null;
                if(NeedsRecovery) {
                    previous=Path.Combine(root,"Unreadable orchard "+DateTime.Now.ToString("yyyy-MM-dd HHmmss-fffffff")+".json");
                    File.Copy(manifest,previous);
                } else if(Trees.Count>0 || UserOptions.Count>0 || Bookmarks.Count>0) {
                    previous=Path.Combine(root,"Before restore "+DateTime.Now.ToString("yyyy-MM-dd HHmmss-fffffff")+".zip");
                    WriteBackup(previous,confirmRecovery);
                }
                foreach(var pair in pending) {
                    string target=Photo(pair.Key);
                    bool added=!File.Exists(target);
                    Replace(pair.Value,target);
                    if(added) imported.Add(pair.Key);
                }
                bool wasRecovering=NeedsRecovery;
                NeedsRecovery=false;
                try { Save(next.Trees,next.UserOptions,next.Bookmarks); }
                catch { NeedsRecovery=wasRecovering; throw; }
                return previous;
            } catch { foreach(var name in imported) Cleanup(Photo(name)); throw; }
            finally { foreach(var path in pending.Values) Cleanup(path); }
        }
    }
}
