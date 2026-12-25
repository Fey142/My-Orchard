using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;

namespace Orchard
{
    // One UI language per process. Persist only the language code, never translated labels.
    internal static class Lang
    {
        sealed class Pack
        {
            internal readonly Dictionary<string,string> Text=new Dictionary<string,string>();
            internal readonly Dictionary<string,string> Fruit=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            internal readonly Dictionary<string,string> Summaries=new Dictionary<string,string>(StringComparer.Ordinal);

            internal Pack(string file,string code)
            {
                var assembly=Assembly.GetExecutingAssembly();
                using(var reader=new StreamReader(assembly.GetManifestResourceStream(file))) {
                    reader.ReadLine();
                    string line;
                    while((line=reader.ReadLine())!=null) {
                        var r=line.Replace("\\s"," ").Replace("\\n","\n").Split('\t');
                        if(r[0].StartsWith("fruit.")) Fruit.Add(r[1],r[2]);
                        else {
                            Text.Add(r[1],r[2]);
                            if(r[0]!="-") resources[r[0]]=r[1];
                        }
                    }
                }
                // An edited summary must never get a translation of a different text.
                using(var reader=new StreamReader(assembly.GetManifestResourceStream("Descriptions."+code+".tsv"))) {
                    reader.ReadLine();
                    string line;
                    while((line=reader.ReadLine())!=null) {
                        var r=line.Split('\t');
                        Summaries.Add(r[0],r[1]);
                    }
                }
            }
        }

        static readonly Dictionary<string,string> resources=new Dictionary<string,string>();
        static readonly Pack slovenian=new Pack("Slovenian.tsv","sl");
        static readonly Pack german=new Pack("German.tsv","de");
        static string code="en";
        public static string Code { get {return code;} set {code=value=="sl"||value=="de"?value:"en";} }
        static Pack Current { get { return Code=="de"?german:slovenian; } }
        public static bool Translated { get { return Code!="en"; } }
        public static CultureInfo Culture { get { return Translated?CultureInfo.GetCultureInfo(Code=="de"?"de-DE":"sl-SI"):CultureInfo.InvariantCulture; } }

        public static string Summary(string english)
        {
            string translated;
            return Translated && Current.Summaries.TryGetValue(english,out translated)?translated:english;
        }
        // Special choices are localized independently of the catalog tables.
        internal static IEnumerable<string> Labels(string english)
        {
            yield return english;
            yield return slovenian.Text[english];
            yield return german.Text[english];
        }
        public static string SlovenianFruit(string name)
        {
            string label;
            return slovenian.Fruit.TryGetValue(name,out label)?label:null;
        }
        public static string GermanFruit(string name)
        {
            string label;
            return german.Fruit.TryGetValue(name,out label)?label:null;
        }
        public static string T(string english)
        {
            string value;
            return Translated && english!=null && Current.Text.TryGetValue(english,out value)?value:english;
        }
        public static string Citation(string value)
        {
            if(!Translated) return value;
            foreach(string phrase in new[]{" · p. "," (published "," · printed p. "," · PDF p. ","Use when the rootstock is not known."})
                value=value.Replace(phrase,T(phrase));
            return value;
        }
        public static string Fruit(string value)
        {
            string name;
            return Translated && value!=null && Current.Fruit.TryGetValue(value,out name)?name:value;
        }
        public static string Variety(string value) { return value==SuggestBox.ChanceSeedling?T(value):value; }
        // Keep the existing catalog value on disk across all interface languages.
        public const string OwnRoots="Lastne korenine";
        public static string Rootstock(string value)
        {
            return value==OwnRoots?T("Own roots")+" "+T("(ungrafted)"):Special(value);
        }
        public static string StoredRootstock(string value)
        {
            if(value==Rootstock(OwnRoots)) return OwnRoots;
            return Stored(Stored(value,SuggestBox.ChanceSeedling),"Unknown");
        }
        public static string Special(string value)
        {
            return value==SuggestBox.ChanceSeedling || value=="Unknown"?T(value):value;
        }
        public static string Stored(string value,string special)
        {
            return Translated && value==T(special)?special:value;
        }
        public static string Status(string value) { return Translated?T(value+" status"):value; }
        public static void Apply(Window win)
        {
            foreach(var pair in resources) win.Resources[pair.Key]=T(pair.Value);
            win.Resources["UiPlantedStatus"]=Status("Planted");
            win.Resources["UiPlannedStatus"]=Status("Planned");
        }
        public static string Day(int day) { return day+(Translated?". ":" "); }
        public static string Date(DateTime date) { return date.ToString(Translated?"d'.' MMM":"d MMM",Culture); }
        public static string Count(int n,string one,string many,string singular,string dual,string few,string plural)
        {
            if(Code=="de") return n+" "+T(n==1 && one=="species"?"species (one)":n==1?one:many);
            var end=n%100;
            return n+" "+(Translated?(end==1?singular:end==2?dual:end==3||end==4?few:plural):(n==1?one:many));
        }
        public static string Plants(int n) { return Count(n,"plant","plants","rastlina","rastlini","rastline","rastlin"); }
        public static string Days(int n) { return Translated?Count(n,"day","days","dan","dneva","dni","dni"):n+" days"; }
    }

    sealed partial class App
    {
        void ShowLanguage()
        {
            Lang.Apply(win);
            foreach(string name in new[]{"English","Slovenian","German"}) {
                var button=Btn(name);
                bool selected=(name=="Slovenian"?"sl":name=="German"?"de":"en")==Lang.Code;
                button.Tag=selected?"active":"";
                System.Windows.Automation.AutomationProperties.SetItemStatus(button,selected?Lang.T("Selected"):"");
            }
        }

        void ChangeLanguage(string code)
        {
            if(code==Lang.Code) return;
            if(!db.SaveLanguage(code)) { Message(Lang.T("Could not save language."),true); return; }
            var filterBox=Input("SpeciesFilter");
            string filtered=catalog.StoredFruit(filterBox.Text);
            // Switch only recognized labels. Do not trim free text or lose a hidden rootstock draft.
            string species=Input("SpeciesInput").Text, variety=Input("VarietyInput").Text, root=Input("RootInput").Text;
            bool automatic=automaticSeedlingRootstock;
            if(editing) {
                species=species==Lang.Fruit(original.Species)?original.Species:catalog.StoredFruit(species);
                variety=variety==Lang.Variety(original.Variety)?original.Variety:Lang.Stored(variety,SuggestBox.ChanceSeedling);
                root=root==catalog.RootstockLabel(original.Species,original.Rootstock)?original.Rootstock:catalog.StoredRootstock(species,root);
            }
            Lang.Code=code;
            ShowLanguage();
            RefreshUpdateStatus();
            Resize();
            foreach(var box in boxes) box.Translate();
            changing=true;
            if(catalog.Known(filtered)) filterBox.Text=Lang.Fruit(filtered);
            changing=false;
            Refresh(current==null?null:current.Id);
            foreach(string grid in new[]{"RipenMonths","DateMonths"}) {
                var months=UI<Panel>(grid);
                for(int i=0;i<months.Children.Count;i++)
                    ((Button)months.Children[i]).Content=PlantingDate.MonthName(i+1);
            }
            Text("Foot").Text=Lang.T(editing?"Editing plant":"Saved on this device");
            if(editing) {
                bool adding=Btn("Delete").Visibility!=Visibility.Visible;
                Text("EditTitle").Text=Lang.T(adding?"Add plant":"Edit plant");
                Btn("Save").Content=Lang.T(adding?"Save plant":"Save changes");
                loadingPlant=true;
                try {
                    Input("SpeciesInput").Text=Lang.Fruit(species);
                    Input("VarietyInput").Text=Lang.Variety(variety);
                    Input("RootInput").Text=catalog.RootstockLabel(species,root);
                    automaticSeedlingRootstock=automatic;
                } finally { loadingPlant=false; }
                SetDraftDate(draftDate);
                SetRipening(draftRipening);
                UpdateDraftDetails();
                Gallery(true);
            }
            if(OnHarvest) RenderHarvest();
            if(UI<Border>("MapPage").Visibility==Visibility.Visible) {
                DrawMarkers();
                if(online) { UpdateLayer(); RenderTiles(); }
                if(!clickedPoint.HasValue && !candidate.HasValue)
                    Text("Coordinates").Text=Lang.T(picking?"Click the plant location":"Click for coordinates");
            }
        }
    }
}
