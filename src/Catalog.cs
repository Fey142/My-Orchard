using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace Orchard
{
    internal sealed class Suggestion
    {
        public string Name { get; private set; }
        public string Category {get;set;}
        internal UserOption Option {get;set;}
        public bool CanRemove {get {return Option!=null;}}
        public bool UserAdded {get {return CanRemove || Category=="My species";}}
        public string RemoveLabel {get {return Lang.T("Remove suggestion")+" · "+Name;}}
        public string DisplayCategory { get { return Lang.T(Category); } }
        // Only rootstock rows receive these labels. A variety can share the same name.
        string[] rootstockLabels;
        public void SetRootstockLabels(string[] labels)
        {
            rootstockLabels=labels;
            foreach(string label in labels) AddSearchKey(label);
        }
        public bool IsOwnRoots {get;set;}
        public string DisplayName { get {
            if(IsOwnRoots) return Lang.Rootstock(Lang.OwnRoots);
            if(rootstockLabels!=null) return rootstockLabels[Lang.Code=="sl"?2:Lang.Code=="de"?3:1];
            if(Category=="All plants" || Category=="No named variety" || Priority<0) return Lang.T(Name);
            return ScientificName!=""?Lang.Fruit(Name):Name;
        } }
        public string DisplayPicker { get { return Lang.Translated?DisplayName:PickerName; } }
        public string DisplayAliases { get {
            if(UserAdded) return Lang.T("User added");
            if(!Lang.Translated || DisplayPicker==PickerName) return OtherNames;
            return String.Join(" · ",new[]{PickerName}.Concat(OtherNames.Split(new[]{" · "},StringSplitOptions.RemoveEmptyEntries))
                .Where(a=>!String.Equals(a,DisplayPicker,StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase));
        } }
        public bool Selection {get;private set;}
        internal bool MalePollinator {get;set;}
        string searchPhrase;
        public string SearchNote { get { return searchPhrase==null?null:Lang.T("Also searchable as ")+searchPhrase+Lang.T(" (ambiguous search term only)."); } }
        public void AddSearchKey(string label)
        {
            string key=Catalog.Fold(label);
            if(!keys.Contains(key)) keys.Add(key);
        }
        public void SearchAlso(string phrase) {
            if(String.IsNullOrWhiteSpace(phrase)) return;
            keys.Add(Catalog.Fold(phrase));
            searchPhrase=phrase;
        }
        public string HistoricalPage {get;set;}
        string AliasText { get { return String.Join(" · ",aliases); } }
        public string ChoiceTitle { get { return IsOwnRoots?Lang.T("Own roots"):DisplayName; } }
        public string Subtitle { get {
            if(UserAdded) return Lang.T("User added");
            if(IsOwnRoots) return Lang.T("(ungrafted)");
            if(HistoricalPage!=null) return Lang.T("Historical reference · p. ")+HistoricalPage+
                (Selection?" · "+Editions:"")+(aliases.Count==0?"":" · "+AliasText);
            if(Category!=null) return aliases.Count==0 ? DisplayCategory : (Lang.Translated?DisplayAliases:AliasText);
            if(Selection) return Editions+(aliases.Count==0?"":" · "+AliasText);
            return aliases.Count==0 ? Lang.T(Source) : AliasText;
        } }
        public string Detail { get { return DisplayName + (aliases.Count==0?"":"\n"+AliasText)+(SearchNote==null?"":"\n"+SearchNote)+(citations.Count==0?"":"\n\n"+String.Join("\n",citations.Select(Lang.Citation))); } }
        public string Source { get { return String.Join(" · ",sources); } }
        string Editions {get {return String.Join(" · ",sources.Where(s=>s.StartsWith("SI ")).OrderByDescending(s=>s,StringComparer.Ordinal));}}
        readonly List<string> aliases=new List<string>(), citations=new List<string>(), sources=new List<string>();
        readonly List<string> keys=new List<string>();
        public IEnumerable<string> Keys { get {return keys;} }
        public IEnumerable<string> Aliases { get {return aliases;} }
        public int Priority=3;
        public Suggestion(string name) { Name=PickerName=name; ScientificName=OtherNames=""; keys.Add(Catalog.Fold(name)); }
        // Display only. The first botanical label is shown, the rest identify
        // scientific aliases already present in the unchanged search index.
        public string PickerName {get;private set;}
        public string ScientificName {get;private set;}
        public string OtherNames {get;private set;}
        public void SetSpeciesLabels(string botanicalNames)
        {
            var labels=(botanicalNames ?? "").Split('|');
            ScientificName=labels[0];
            string suffix=" ("+ScientificName+")";
            PickerName=ScientificName!="" && Name.EndsWith(suffix,StringComparison.OrdinalIgnoreCase)
                ? Name.Substring(0,Name.Length-suffix.Length) : Name;
            OtherNames=String.Join(" · ",aliases.Where(a=>!String.Equals(a,PickerName,StringComparison.OrdinalIgnoreCase)
                && !labels.Contains(a,StringComparer.OrdinalIgnoreCase)));
        }
        public void Add(string alias)
        {
            if(String.IsNullOrWhiteSpace(alias) || String.Equals(alias,Name,StringComparison.OrdinalIgnoreCase) || aliases.Contains(alias,StringComparer.OrdinalIgnoreCase)) return;
            aliases.Add(alias);
            keys.Add(Catalog.Fold(alias));
        }
        public void Cite(string id,string label,string detail)
        {
            Selection|=id.StartsWith("SI");
            Priority=Math.Min(Priority,id.StartsWith("SI")?0:id.StartsWith("IMG_")?2:id=="H1923"?3:1);
            if(!sources.Contains(label)) sources.Add(label);
            if(!citations.Contains(detail)) citations.Add(detail);
        }
        public int Rank(string q)
        {
            if(q=="") return 0;
            int best=99;
            if((Lang.Translated || IsOwnRoots || rootstockLabels!=null) && DisplayName!=Name) {
                string display=Catalog.Fold(DisplayName);
                if(display==q) return 0;
                if(display.Contains(q)) best=display.StartsWith(q)?2:4;
            }
            for(int i=0;i<keys.Count;i++) {
                int pos=keys[i].IndexOf(q,StringComparison.Ordinal);
                if(pos<0) continue;
                best=Math.Min(best,(q==keys[i]?0:pos==0?2:4)+(i==0?0:1));
                if(best==0) break;
            }
            return best;
        }
        public override string ToString() { return Name; }
    }

    internal sealed partial class Catalog
    {
        readonly Dictionary<string,string> species=new Dictionary<string,string>();
        readonly Dictionary<string,string> icons=new Dictionary<string,string>();
        readonly Dictionary<string,string> speciesIds=new Dictionary<string,string>();
        readonly HashSet<string> withoutRootstock=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly List<Suggestion> custom=new List<Suggestion>();
        static readonly StringComparer alphabet=StringComparer.Create(CultureInfo.GetCultureInfo("sl-SI"),true);
        readonly Dictionary<string,List<Suggestion>> groups=new Dictionary<string,List<Suggestion>>();
        readonly Dictionary<string,string[]> sources=new Dictionary<string,string[]>();
        readonly List<Suggestion> choices=new List<Suggestion>();
        readonly Dictionary<string,Suggestion> index=new Dictionary<string,Suggestion>();
        readonly Dictionary<string,Suggestion> historical=new Dictionary<string,Suggestion>(StringComparer.OrdinalIgnoreCase);
        static Suggestion OwnRootOption(Suggestion item)
        {
            item.IsOwnRoots=true;
            foreach(string alias in new[]{"Own roots","Own-rooted","Wurzelecht","ungrafted","unveredelt","necepljena"})
                item.AddSearchKey(alias);
            return item;
        }
        readonly Suggestion ownRoots=OwnRootOption(new Suggestion(Lang.OwnRoots));
        readonly Suggestion unknown=new Suggestion("Unknown"){Priority=-1};
        public bool UsingFallback {get;private set;}
        public static string Fold(string raw)
        {
            var s=new StringBuilder();
            foreach(char c in raw.ToLowerInvariant().Normalize(NormalizationForm.FormD)) {
                if(c=='ß') s.Append("ss");
                else if(c=='ł') s.Append('l');
                else if(c=='đ') s.Append('d');
                else if(c=='ø') s.Append('o');
                else if(Char.IsLetterOrDigit(c)) s.Append(c);
            }
            return s.ToString();
        }
        static IEnumerable<string[]> Rows(string file,int min,bool embedded)
        {
            string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Catalog",file);
            using(Stream stream=embedded ? Assembly.GetExecutingAssembly().GetManifestResourceStream(file) : File.OpenRead(path))
            using(var reader=new StreamReader(stream,Encoding.UTF8,true)) {
                reader.ReadLine();
                string line;
                while((line=reader.ReadLine())!=null) {
                    if(String.IsNullOrWhiteSpace(line)) continue;
                    var row=line.Split('\t');
                    if(row.Length<min || row[0].Length==0) throw new InvalidDataException(file);
                    yield return row;
                }
            }
        }
        public Catalog()
        {
            unknown.Cite("","Rootstock not known","Use when the rootstock is not known.");
            string folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Catalog");
            try { Load(!Directory.Exists(folder)); }
            catch(Exception) {
                UsingFallback=true;
                sources.Clear(); species.Clear(); choices.Clear(); groups.Clear(); index.Clear(); historical.Clear(); icons.Clear();
                speciesIds.Clear(); withoutRootstock.Clear();
                Load(true);
            }
            LoadDescriptions(folder);
            // Include aliases and translated labels, even if an older backup predates an entry.
            foreach(var group in groups) {
                int split=group.Key.LastIndexOf('/');
                string id=SpeciesKey(group.Key.Substring(0,split));
                foreach(var option in group.Value)
                    foreach(string key in option.Keys)
                        builtInKeys.Add(id+group.Key.Substring(split)+"/"+key);
            }
            foreach(string label in Lang.Labels(SuggestBox.ChanceSeedling)) {
                builtInKeys.Add("V/"+Fold(label));
                builtInKeys.Add("R/"+Fold(label));
            }
            foreach(string label in Lang.Labels("Unknown").Concat(ownRoots.Keys)
                .Concat(Lang.Labels("Own roots").Zip(Lang.Labels("(ungrafted)"),(name,note)=>name+" "+note)))
                builtInKeys.Add("R/"+Fold(label));
        }
        void AddSpecies(string name,string aliases,string category="Other fruit",string icon="-",string searchOnly="",string botanicalNames="")
        {
            var item=new Suggestion(name){Category=category};
            choices.Add(item);
            icons[name]=icon;
            species[Fold(name)]=name;
            foreach(var alias in aliases.Split('|')) {
                if(String.IsNullOrWhiteSpace(alias)) continue;
                item.Add(alias); species[Fold(alias)]=name;
            }
            string slovenian=Lang.SlovenianFruit(name);
            if(slovenian!=null) {
                species[Fold(slovenian)]=name;
                item.AddSearchKey(slovenian);
            }
            string german=Lang.GermanFruit(name);
            if(german!=null) {
                species[Fold(german)]=name;
                item.AddSearchKey(german);
            }
            item.SearchAlso(searchOnly);
            item.SetSpeciesLabels(botanicalNames);
        }
        public bool ShowsRootstock(string fruit)
        {
            string name,id;
            return !species.TryGetValue(Fold(fruit),out name) ||
                   !speciesIds.TryGetValue(name,out id) || !withoutRootstock.Contains(id);
        }
        public string StoredFruit(string value)
        {
            string canonical;
            return Lang.Translated && species.TryGetValue(Fold(value),out canonical) &&
                   Lang.Fruit(canonical)==value ? canonical : value;
        }
        public Row PlantRow(Tree tree)
        {
            string name;
            var known=species.TryGetValue(Fold(tree.Species),out name)?choices.FirstOrDefault(x=>x.Name==name):null;
            string scientific=known==null?"":known.ScientificName;
            // Only abbreviate lists of taxa that share a genus in the Plants list.
            if(scientific.Contains("·")) {
                var taxa=scientific.Split('·').Select(x=>x.Trim()).ToArray();
                string genus=taxa[0].Split(' ')[0];
                if(genus.Length>1 && taxa.All(x=>x.StartsWith(genus+" ",StringComparison.Ordinal)))
                    scientific=genus+" spp.";
            }
            return new Row {
                Data=tree, Icon=Icon(tree.Species),
                Species=known!=null && tree.Species==known.Name?known.DisplayPicker:Lang.Fruit(tree.Species),
                ScientificSuffix=String.IsNullOrWhiteSpace(scientific)?"":"  "+scientific
            };
        }
        public string SpeciesSortName(string fruit)
        {
            string name;
            return species.TryGetValue(Fold(fruit),out name) ? choices.First(x=>x.Name==name).DisplayPicker : fruit;
        }
        public string Icon(string fruit)
        {
            string spec;
            return species.TryGetValue(Fold(fruit),out spec)?icons[spec]:"-";
        }
        readonly HashSet<string> orchardIds=new HashSet<string>();
        string SpeciesKey(string fruit)
        {
            string folded=Fold(fruit), name, id;
            if(species.TryGetValue(folded,out name))
                return speciesIds.TryGetValue(name,out id) ? id : "catalog:"+name;
            return "custom:"+(folded.Length==0?fruit.Trim():folded);
        }

        // Rebuild from the complete orchard before applying any list filters.
        public bool UpdateOrchardSpecies(IEnumerable<string> names,string selected)
        {
            string previous=SpeciesKey(selected);
            bool existed=orchardIds.Contains(previous);
            orchardIds.Clear();
            custom.Clear();
            foreach(string name in names) {
                if(String.IsNullOrWhiteSpace(name) || !orchardIds.Add(SpeciesKey(name))) continue;
                if(!Known(name)) custom.Add(new Suggestion(name){Category="My species"});
            }
            custom.Sort((x,y)=>alphabet.Compare(x.Name,y.Name));
            return existed && !orchardIds.Contains(previous);
        }
        public List<Suggestion> OrchardSpecies(string query)
        {
            var seen=new HashSet<string>();
            return Search("","S",query).Where(item=>{
                string id=SpeciesKey(item.Name);
                return orchardIds.Contains(id) && seen.Add(id);
            }).ToList();
        }
        public bool Filter(string fruit,string input)
        {
            if(String.IsNullOrWhiteSpace(input)) return true;
            string spec,match,q=Fold(input);
            if(!species.TryGetValue(Fold(fruit),out spec))
                return !species.ContainsKey(q) && (custom.Any(c=>Fold(c.Name)==q)?Fold(fruit)==q:Fold(fruit).Contains(q));
            if(species.TryGetValue(q,out match)) return SpeciesKey(spec)==SpeciesKey(match);
            return choices.First(x=>x.Name==spec).Rank(q)<99;
        }
        // Confirmed spelling in Humek and the 1928 selection. Keep the printed names in citations.
        void LinkBoskopSpellings()
        {
            const string group="Apple/V/";
            Suggestion item;
            if(!index.TryGetValue(group+Fold("Boskopski kosmač"),out item) ||
               item==null || item.Name!="Boskopski kosmač") return;
            const string variant="Boskoopski kosmač";
            string aliasKey=group+Fold(variant);
            Suggestion other;
            if(index.TryGetValue(aliasKey,out other) && other!=item) return;
            item.Add(variant);
            index[aliasKey]=item;
            historical[group+variant]=item;
            historical[group+item.Name]=item;
        }

        void LoadHistorical(bool embedded)
        {
            const string file="Humek1923.tsv";
            bool useResource=embedded || !File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Catalog",file));
            if(!Known("Gooseberry")) AddSpecies("Gooseberry","Kosmulja");
            if(!Known("White currant")) AddSpecies("White currant","Beli ribez");
            var rows=Rows(file,9,useResource).ToList();
            if(rows.Count==0) throw new InvalidDataException(file);
            // Group repeated citations by spelling only. Fold is for searching, never identity.
            foreach(var r in rows) {
                string fruit;
                int page,pdf;
                if(!species.TryGetValue(Fold(r[0]),out fruit) || String.IsNullOrWhiteSpace(r[1]) ||
                    !Int32.TryParse(r[3],out page) || page<1 || !Int32.TryParse(r[4],out pdf) || pdf<1 ||
                    r[6]!="Historical reference" || r[7].Length==0) throw new InvalidDataException(file);
                string group=fruit+"/V",key=group+"/"+r[1];
                Suggestion item;
                if(!historical.TryGetValue(key,out item)) {
                    historical[key]=item=new Suggestion(r[1]){HistoricalPage=r[3]};
                    if(!groups.ContainsKey(group)) groups[group]=new List<Suggestion>();
                    groups[group].Add(item);
                }
                foreach(string alias in r[2].Split('|')) item.Add(alias);
                item.Cite("H1923",r[6],r[7]+" · printed p. "+page+" · PDF p. "+pdf+" · "+r[5]);
            }
        }
        void Load(bool embedded)
        {
            foreach(var r in Rows("sources.tsv",5,embedded)) sources.Add(r[0],r);
            var kinds=Rows("species.tsv",2,embedded).ToList();
            var bundledLabels=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            if(!embedded && kinds.Any(r=>r.Length<8))
                foreach(var r in Rows("species.tsv",8,true)) bundledLabels[r[0]]=r[7];
            // Older local catalogs only have the original icon slug. Use the bundled
            // defaults for those IDs, leaving unknown/custom species visible.
            if(!embedded && kinds.Any(r=>r.Length<7))
                foreach(var r in Rows("species.tsv",7,true))
                    if(r[6]=="false") withoutRootstock.Add(r[5]);
            foreach(var r in kinds) {
                string icon=r.Length>3?r[3]:"-";
                string labels;
                if(r.Length>7) labels=r[7];
                else bundledLabels.TryGetValue(r[0],out labels);
                AddSpecies(r[0],r[1],r.Length>2?r[2]:"Other fruit",icon,r.Length>4?r[4]:"",labels);
                string id=r.Length>5?r[5]:icon;
                if(id=="" || id=="-") continue;
                speciesIds[r[0]]=id;
                if(r.Length>6) {
                    bool show;
                    if(Boolean.TryParse(r[6],out show) && !show) withoutRootstock.Add(id);
                    else withoutRootstock.Remove(id);
                }
            }
            var unique=new Dictionary<string,Suggestion>();
            foreach(var r in Rows("entries.tsv",9,embedded)) {
                if(!species.ContainsKey(Fold(r[0])) || (r[1]!="R" && r[1]!="V") || r[2].Length==0 || r[2].Length>150) throw new InvalidDataException("entries.tsv");
                string group=species[Fold(r[0])]+"/"+r[1],key=group+"/"+Fold(r[2]);
                Suggestion item;
                if(!unique.TryGetValue(key,out item)) {
                    item=unique[key]=new Suggestion(r[2]);
                    if(!groups.ContainsKey(group)) groups[group]=new List<Suggestion>();
                    groups[group].Add(item);
                }
                item.Add(r[8]);
                if(r.Length>9 && r[1]=="V" && r[9]=="MalePollinator") item.MalePollinator=true;
                foreach(string alias in r[3].Split('|')) item.Add(alias);
                var source=sources[r[4]];
                string label=r[4]=="SI22"?"SI 2022":r[4]=="SI26"?"SI 2026":source[1].Split('·')[0].Trim();
                if(r[4]=="RS25") label="Slovenian variety list 2025";
                string loc=r[7]!="" ? "PDF p. "+r[7] : r[6];
                item.Cite(r[4],label,source[1]+" · "+r[5]+" · "+loc+" · "+r[8]);
            }
            if(unique.Count==0) throw new InvalidDataException("Empty catalog");
            // Older local catalog files may not yet carry roles. Retain the verified
            // built-in male roles for matching canonical entries, without adding names.
            if(!embedded) foreach(var r in Rows("entries.tsv",9,true)) {
                if(r.Length<=9 || r[1]!="V" || r[9]!="MalePollinator") continue;
                string canonical;
                Suggestion item;
                if(species.TryGetValue(Fold(r[0]),out canonical) &&
                    unique.TryGetValue(canonical+"/V/"+Fold(r[2]),out item)) item.MalePollinator=true;
            }
            // Ambiguous aliases should not silently identify a saved tree.
            foreach(var pair in groups) foreach(var item in pair.Value) foreach(var token in item.Keys) {
                string key=pair.Key+"/"+token;
                Suggestion prior;
                index[key]=index.TryGetValue(key,out prior) && prior!=item ? null:item;
            }
            foreach(var pair in unique) index[pair.Key]=pair.Value;
            LinkBoskopSpellings();
            LoadHistorical(embedded);
            // Attach earlier editions without re-indexing any pre-existing tree or alias.
            foreach(var r in Rows("selection.tsv",10,embedded)) {
                if((r[1]!="V" && r[1]!="R") || String.IsNullOrWhiteSpace(r[2]) || r[4]!="SI"+r[5] ||
                    !Library.Earlier.Contains(Int32.Parse(r[5])) || r[6]=="" || r[7]=="" || !r[9].StartsWith("https://"))
                    throw new InvalidDataException("selection.tsv");
                string group=species[Fold(r[0])]+"/"+r[1],key=group+"/"+Fold(r[2]);
                Suggestion item;
                if(!unique.TryGetValue(key,out item) && !historical.TryGetValue(group+"/"+r[2],out item)) {
                    item=unique[key]=new Suggestion(r[2]);
                    if(!groups.ContainsKey(group)) groups[group]=new List<Suggestion>();
                    groups[group].Add(item);
                    if(!index.ContainsKey(key)) index[key]=item;
                }
                foreach(string alias in r[3].Split('|')) item.Add(alias);
                item.Cite(r[4],"SI "+r[5],Library.Title(Int32.Parse(r[5]))+" · printed p. "+r[6]+" · PDF p. "+r[7]+" · "+r[8]);
            }
            var labelsByName=Rows("Rootstocks.tsv",4,true).ToDictionary(row=>row[0]);
            foreach(var pair in groups) {
                bool variety=pair.Key.EndsWith("/V");
                if(!variety) foreach(var item in pair.Value) {
                    if(item.Name==Lang.OwnRoots) OwnRootOption(item);
                    string[] labels;
                    if(labelsByName.TryGetValue(item.Name,out labels)) item.SetRootstockLabels(labels);
                }
                pair.Value.Sort((a,b)=>{
                    int rank=variety?b.Selection.CompareTo(a.Selection):a.Priority.CompareTo(b.Priority);
                    if(rank!=0) return rank;
                    int name=alphabet.Compare(a.Name,b.Name);
                    return name!=0?name:a.Priority.CompareTo(b.Priority);
                });
            }
        }
        readonly HashSet<string> builtInKeys=new HashSet<string>();
        bool InCatalog(string id,string kind,string name)
        {
            if(kind=="S") return Known(name);
            string key=kind+"/"+Fold(name);
            return builtInKeys.Contains(key) || builtInKeys.Contains(id+"/"+key);
        }
        static string CleanOption(string value)
        {
            return System.Text.RegularExpressions.Regex.Replace((value??"").Trim(),@"\s+"," ");
        }
        internal void Remember(List<UserOption> saved,Tree tree,Tree previous=null)
        {
            if(String.IsNullOrWhiteSpace(tree.Species)) return;
            string id=SpeciesKey(tree.Species);
            bool sameSpecies=previous!=null && SpeciesKey(previous.Species)==id;
            Action<string,string> add=(kind,raw)=>{
                string name=CleanOption(raw);
                // Editing other fields must not recreate a removed suggestion.
                if(sameSpecies && (kind=="S" || String.Equals(name,CleanOption(kind=="V"?previous.Variety:previous.Rootstock),
                    StringComparison.OrdinalIgnoreCase))) return;
                if(name=="" || saved.Any(o=>o.SpeciesId==id && o.Kind==kind &&
                    (kind=="S" || String.Equals(o.Name,name,StringComparison.OrdinalIgnoreCase)))) return;
                if(InCatalog(id,kind,name)) return;
                saved.Add(new UserOption{SpeciesId=id,Kind=kind,Name=name});
            };
            if(!Known(tree.Species)) add("S",tree.Species);
            add("V",tree.Variety);
            if(ShowsRootstock(tree.Species)) add("R",tree.Rootstock);
        }

        public List<Suggestion> Search(string fruit,string type,string input,List<UserOption> saved=null)
        {
            string spec,query=Fold(input);
            List<Suggestion> rows;
            // The filter reflects existing plants. Editors only offer remembered names.
            if(type=="S") rows=saved==null?choices.Concat(custom).ToList():choices;
            else if(!species.TryGetValue(Fold(fruit),out spec) || !groups.TryGetValue(spec+"/"+type,out rows)) rows=new List<Suggestion>();
            IEnumerable<Suggestion> options=rows;
            if(type=="R") {
                // Reuse a sourced catalog entry where available, including its citations.
                var own=rows.FirstOrDefault(x=>x.IsOwnRoots) ?? ownRoots;
                options=new[]{unknown}.Concat(rows.Where(x=>!x.IsOwnRoots));
                if(ShowsRootstock(fruit)) options=new[]{own}.Concat(options);
            }
            if(saved!=null && saved.Count>0) {
                string id=SpeciesKey(fruit);
                var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var extra=saved.Where(o=>o.Kind==type && (type=="S" || o.SpeciesId==id) &&
                    !InCatalog(o.SpeciesId,type,o.Name) && seen.Add(type=="S"?SpeciesKey(o.Name):CleanOption(o.Name)))
                    .Select(o=>new Suggestion(o.Name){Option=o,Category=type=="S"?"My species":null})
                    .OrderBy(o=>o.Name,alphabet);
                options=options.Concat(extra);
            }
            if(query=="") return options.ToList();
            // Stable ordering retains selection priority and alphabetic order for all partial matches.
            return options.Select(x=>new {Item=x,Rank=x.Rank(query)}).Where(x=>x.Rank<99)
                .OrderBy(x=>type=="V"?Math.Min(2,x.Rank):x.Rank).Select(x=>x.Item).ToList();
        }
        // Match exact labels within the selected species. Search aliases do not rewrite free text.
        public string RootstockLabel(string fruit,string value)
        {
            List<Suggestion> rows;
            string spec;
            if(species.TryGetValue(Fold(fruit),out spec) && groups.TryGetValue(spec+"/R",out rows)) {
                var item=rows.FirstOrDefault(x=>x.Name==value);
                if(item!=null) return item.DisplayName;
            }
            return Lang.Rootstock(value);
        }
        public string StoredRootstock(string fruit,string value)
        {
            List<Suggestion> rows;
            string spec;
            if(species.TryGetValue(Fold(fruit),out spec) && groups.TryGetValue(spec+"/R",out rows)) {
                var matches=rows.Where(x=>x.DisplayName==value).Take(2).ToList();
                if(matches.Count==1) return matches[0].Name;
            }
            return Lang.StoredRootstock(value);
        }
        public bool Known(string name) { return species.ContainsKey(Fold(name)); }
        internal bool IsMalePollinator(string fruit,string variety)
        {
            string canonical;
            Suggestion item;
            return !String.IsNullOrWhiteSpace(fruit) && !String.IsNullOrWhiteSpace(variety) &&
                species.TryGetValue(Fold(fruit),out canonical) &&
                index.TryGetValue(canonical+"/V/"+Fold(variety),out item) && item!=null && item.MalePollinator;
        }
        internal bool IsMalePollinator(Tree plant)
        {
            return plant!=null && IsMalePollinator(plant.Species,plant.Variety);
        }
        public bool Matches(Tree t,string text)
        {
            if(t.Matches(text)) return true;
            string spec;
            var tokens=new List<string>{Fold(t.Species),Fold(t.Variety),Fold(t.Rootstock),Fold(t.Location),Fold(t.Notes),t.Year,Fold(t.Status)};
            if(Lang.Translated) {
                tokens.Add(Fold(Lang.Status(t.Status)));
                tokens.Add(Fold(Lang.Variety(t.Variety)));
            }
            tokens.Add(Fold(RootstockLabel(t.Species,t.Rootstock)));
            if(species.TryGetValue(tokens[0],out spec)) {
                tokens.AddRange(choices.First(x=>x.Name==spec).Keys);
                Suggestion item;
                if(index.TryGetValue(spec+"/V/"+tokens[1],out item) && item!=null) tokens.AddRange(item.Keys);
                if(historical.TryGetValue(spec+"/V/"+t.Variety,out item)) tokens.AddRange(item.Keys);
                if(index.TryGetValue(spec+"/R/"+tokens[2],out item) && item!=null) tokens.AddRange(item.Keys);
            }
            return text.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).Select(Fold).All(q=>q.Length>0 && tokens.Any(tk=>tk.Contains(q)));
        }
    }

    static class Library
    {
        public static readonly int[] Earlier={2018,2014,2010,1928};
        public static string Title(int year) {
            return year==1928?"Sadni izbor za Slovenijo v besedi in sliki (1928)":"Sadni izbor za Slovenijo "+year;
        }
        public static string HistoricalBook(string baseDirectory)
        {
            return Path.Combine(baseDirectory,"references","Praktični sadjar - Martin Humek (1923).pdf");
        }
        public static string Document(int year,string baseDirectory)
        {
            string file;
            switch(year) {
                case 1923: return HistoricalBook(baseDirectory);
                case 1928: case 2010: case 2014: case 2018: file="Sadni izbor "+year+".pdf"; break;
                case 2022: file="Sadni_izbor_2022.pdf"; break;
                case 2026: file="Sadni-izbor-2026_koncna-elektronska-oblika.pdf"; break;
                default: throw new ArgumentOutOfRangeException("year");
            }
            return Path.Combine(baseDirectory,"references",file);
        }
    }
}
