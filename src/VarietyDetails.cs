using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Orchard
{
    internal sealed class VarietyNote
    {
        public int Edition, PdfPage;

        // Printed pagination differs from the bundled scans and two-page spreads.
        public static int DocumentPage(int year,string printed)
        {
            int page;
            if(!Int32.TryParse(printed.Split('–','-')[0],out page) || page<1) return 1;
            switch(year) {
                case 1923: return page+8;
                case 1928: return page+4;
                case 2010: return page/2+1;
                case 2014: case 2018: return page+1;
                case 2026: return page+2;
                default: return page;
            }
        }
        public string Citation, Summary, SourceUrl;
    }

    internal sealed partial class Catalog
    {
        readonly Dictionary<string,List<VarietyNote>> descriptions=
            new Dictionary<string,List<VarietyNote>>(StringComparer.OrdinalIgnoreCase);

        void LoadDescriptions(string folder)
        {
            const string file="descriptions.tsv";
            bool embedded=UsingFallback || !File.Exists(Path.Combine(folder,file));
            string[][] rows;
            try { rows=Rows(file,7,embedded).ToArray(); }
            catch(IOException) { rows=Rows(file,7,true).ToArray(); }
            foreach(var r in rows) {
                int year;
                if(!Int32.TryParse(r[2],out year) || String.IsNullOrWhiteSpace(r[6])) continue;
                string key=r[0]+"/V/"+r[1];
                List<VarietyNote> notes;
                if(!descriptions.TryGetValue(key,out notes)) descriptions[key]=notes=new List<VarietyNote>();
                string title=year==1923?"Martin Humek · Praktični sadjar (1923)":Library.Title(year);
                if(r[3]!=r[2]) title+=" (published "+r[3]+")";
                string label=title+" · p. "+r[4]+(r[5]==""?"":" · "+r[5]);
                if(!notes.Any(n=>n.Citation==label && n.Summary==r[6]))
                    notes.Add(new VarietyNote{Edition=year,PdfPage=VarietyNote.DocumentPage(year,r[4]),Citation=label,Summary=r[6]});
            }
            string webFile="variety-details.tsv";
            // Support a pre-0.9.1 local catalog until the new table is installed.
            if(!UsingFallback && !File.Exists(Path.Combine(folder,webFile)) &&
                File.Exists(Path.Combine(folder,"saskatoon-details.tsv"))) webFile="saskatoon-details.tsv";
            embedded=UsingFallback || !File.Exists(Path.Combine(folder,webFile));
            try { rows=Rows(webFile,4,embedded).ToArray(); }
            catch(IOException) { rows=Rows("variety-details.tsv",4,true).ToArray(); }
            foreach(var r in rows) {
                string[] source;
                Uri link;
                if(!sources.TryGetValue(r[2],out source) || String.IsNullOrWhiteSpace(r[3]) ||
                   !Uri.TryCreate(source[3],UriKind.Absolute,out link) || link.Scheme!=Uri.UriSchemeHttps || link.IsUnc) continue;
                string key=r[0]+"/V/"+r[1];
                if(!descriptions.ContainsKey(key))
                    descriptions.Add(key,new List<VarietyNote>{new VarietyNote{Citation=source[1],SourceUrl=link.AbsoluteUri,Summary=r[3]}});
            }
        }

        string VarietyKey(string fruit,string variety,Func<string,bool> hasRecord)
        {
            string spec;
            List<Suggestion> options;
            if(String.IsNullOrWhiteSpace(variety) || !species.TryGetValue(Fold(fruit),out spec) ||
               !groups.TryGetValue(spec+"/V",out options)) return null;
            string name=variety.Trim();
            // Search ranking is deliberately not used to establish identity.
            var comparer=StringComparer.OrdinalIgnoreCase;
            if(!options.Any(x=>comparer.Equals(x.Name,name)) ||
               !hasRecord(spec+"/V/"+name)) {
                var targets=options.Where(x=>x.Aliases.Contains(name,comparer))
                    .Select(x=>x.Name).Distinct(comparer).Take(2).ToList();
                if(targets.Count!=1) return null;
                name=targets[0];
            }
            return spec+"/V/"+name;
        }

        public IEnumerable<VarietyNote> Describe(string fruit,string variety)
        {
            string key=VarietyKey(fruit,variety,descriptions.ContainsKey);
            List<VarietyNote> notes;
            if(key!=null && descriptions.TryGetValue(key,out notes))
                foreach(var note in notes.OrderByDescending(n=>n.Edition)) yield return note;
        }
    }

    sealed partial class App
    {
        string referenceDraft;

        string ManualDescription()
        {
            string value=Input("DescriptionInput").Text;
            return value==referenceDraft || String.IsNullOrWhiteSpace(value) ? "" : value;
        }

        void RefreshDescriptionSource()
        {
            if(UI<StackPanel>("DescriptionEditor").Visibility==Visibility.Visible && ManualDescription()=="") {
                var notes=catalog.Describe(Input("SpeciesInput").Text,Input("VarietyInput").Text).ToList();
                referenceDraft=String.Join(Environment.NewLine+Environment.NewLine,
                    notes.Where(n=>n.Edition==notes[0].Edition).Select(n=>n.Summary).Distinct().Select(s=>Lang.Summary(s)));
                Input("DescriptionInput").Text=referenceDraft;
            } else referenceDraft=null;
            UpdateDraftDetails();
        }

        void UpdateDraftDetails()
        {
            string description=Input("DescriptionInput").Text;
            if(UI<StackPanel>("DescriptionEditor").Visibility==Visibility.Visible && !String.IsNullOrWhiteSpace(description)) {
                Show("DraftVariety",false);
                return;
            }
            ShowDetails("DraftVariety",Input("SpeciesInput").Text,Input("VarietyInput").Text,description);
        }

        void ShowDetails(string target,string species,string variety,string description=null)
        {
            var panel=UI<StackPanel>(target);
            panel.Children.Clear();
            if(!String.IsNullOrWhiteSpace(description)) {
                Show(target,true);
                panel.Children.Add(new TextBlock{Text=Lang.T("Variety description")+" · "+Lang.T("Added by user"),
                    Style=(Style)win.Resources["Label"],TextWrapping=TextWrapping.Wrap});
                panel.Children.Add(new TextBlock{Text=description,TextWrapping=TextWrapping.Wrap,
                    LineHeight=20,Foreground=theme["Description"]});
                return;
            }
            Show(target,!String.IsNullOrWhiteSpace(variety));
            if(String.IsNullOrWhiteSpace(variety)) return;
            if(target!="DraftVariety") panel.Children.Add(new TextBlock{Text=Lang.T("Variety details"),Style=(Style)win.Resources["Label"]});
            var notes=catalog.Describe(species,variety).ToList();
            if(notes.Count==0) {
                panel.Children.Add(new TextBlock{Text=Lang.T("No description available in the references"),
                    TextWrapping=TextWrapping.Wrap,Foreground=theme["Muted"]});
                return;
            }
            var older=new StackPanel();
            foreach(var summary in notes.GroupBy(n=>n.Summary)) {
                var section=summary.First().Edition==notes[0].Edition?panel:older;
                section.Children.Add(new TextBlock{Text=Lang.Summary(summary.Key),TextWrapping=TextWrapping.Wrap,
                    LineHeight=20,Foreground=theme["Description"]});
                foreach(var note in summary) {
                    var source=new DockPanel{Margin=new Thickness(0,4,0,6)};
                    var open=new Button{Content=note.SourceUrl==null?Lang.T("Open PDF"):Lang.T("Open source"),ToolTip=note.SourceUrl??Lang.Citation(note.Citation),FontSize=12,
                        Padding=new Thickness(9,3,9,3),MinHeight=27,Margin=new Thickness(8,0,0,0)};
                    if(note.SourceUrl==null) open.Click+=(s,e)=>OpenPDF(note.Edition,note.PdfPage);
                    else open.Click+=(s,e)=>{
                        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(note.SourceUrl){UseShellExecute=true}); }
                        catch(System.ComponentModel.Win32Exception) { Message(Lang.T("Could not open this source in your browser."),true); }
                    };
                    DockPanel.SetDock(open,Dock.Right);
                    source.Children.Add(open);
                    source.Children.Add(new TextBlock{Text=Lang.Citation(note.Citation),FontSize=12,
                        Foreground=theme["Source"],TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center});
                    section.Children.Add(source);
                }
            }
            if(older.Children.Count>0) panel.Children.Add(new Expander{Header=Lang.T("Earlier references"),
                Content=older,Foreground=theme["Green"],Padding=new Thickness(0,7,0,0)});
        }
    }
}
