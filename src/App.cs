using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using Microsoft.Win32;

[assembly: AssemblyTitle("My Garden Planner")]
[assembly: AssemblyProduct("My Garden Planner")]
[assembly: AssemblyVersion(Orchard.App.ReleaseVersion+".0")]
[assembly: AssemblyInformationalVersion(Orchard.App.ReleaseVersion)]

namespace Orchard
{
    public sealed class Row
    {
        public Tree Data {get;set;}
        public string Species {get;set;}
        public string ScientificSuffix {get;set;}
        public string Subtitle {
            get { return String.Join(" · ", new[]{Lang.Variety(Data.Variety), Data.Location}.Where(s=>!String.IsNullOrWhiteSpace(s))); }
        }
        public Brush Dot {get {return Art.Ink(Data.Status=="Planted"?"4B8A53":"DC983A");}}
        internal string Icon;
        public Brush Preview {
            get {
                return new ImageBrush(Art.Fruit(Icon)){Stretch=Stretch.Uniform,Viewport=new Rect(.03,.03,.94,.94)};
            }
        }
        public override string ToString() { return Data.Title; }
    }

    sealed partial class App
    {
        // This project uses the Framework compiler directly. Opt into the
        // operating system's protocol selection before the first HTTP client.
        static App() {
            AppContext.SetSwitch("Switch.System.Net.DontEnableSystemDefaultTlsVersions",false);
            AppContext.SetSwitch("Switch.System.Net.DontEnableSchUseStrongCrypto",false);
        }

        internal const string ReleaseVersion="0.9.1";
        readonly Window win;
        readonly Store db;
        readonly ListBox list;
        static readonly ImageSource panorama=Art.Scene();
        readonly ImageBrush scene=new ImageBrush(panorama){Stretch=Stretch.UniformToFill};
        readonly ImageSource orchardHeader=panorama;
        string filter="All", draftStatus;
        Tree current, original, pendingDeletePlant;
        Button pendingDeleteButton;
        TextBlock pendingDeleteLabel;
        bool changing, editing, busy;
        bool loadingPlant, automaticSeedlingRootstock;
        List<string> paths;
        T UI<T>(string name) where T:class { return (T)win.FindName(name); }
        Button Btn(string name) { return UI<Button>(name); }
        TextBlock Text(string name) { return UI<TextBlock>(name); }
        TextBox Input(string name) { return UI<TextBox>(name); }
        void Show(string name,bool value) { UI<UIElement>(name).Visibility=value ? Visibility.Visible : Visibility.Collapsed; }
        void Click(string name, Action action) { Btn(name).Click+=(s,e)=>action(); }
        static string Value(string s) { return String.IsNullOrWhiteSpace(s)?"—":s; }
        bool Ask(string text) { return MessageBox.Show(win,text,"My Garden Planner",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes; }
        void Message(string text,bool error=false) { MessageBox.Show(win,text,"My Garden Planner",MessageBoxButton.OK,error?MessageBoxImage.Warning:MessageBoxImage.Information); }

        public App(Store store)
        {
            db=store;
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))
                win=(Window)XamlReader.Load(stream);
            SetupSettings();
            SetupUpdates();
            win.Width=Math.Min(win.Width,SystemParameters.WorkArea.Width-24);
            win.Height=Math.Min(win.Height,SystemParameters.WorkArea.Height-20);
            if(win.Width<win.MinWidth || win.Height<win.MinHeight) win.WindowState=WindowState.Maximized;
            UI<Image>("Logo").Source=Art.Logo;
            Text("AppVersion").Text="v"+typeof(App).Assembly.GetName().Version.ToString(3);
            SetupCatalog();
            SetupPdf();
            UI<Grid>("Facts").SizeChanged+=(s,e)=>{ if(e.WidthChanged) ArrangeFacts(); };
            SetupPlantingDate();
            SetupHarvest();
            UI<ScrollViewer>("Reader").SizeChanged+=(s,e)=>SizeWelcomeScene();
            UI<Border>("Banner").SizeChanged+=(s,e)=>PaintHeader();
            Input("RootInput").TextChanged+=(s,e)=>automaticSeedlingRootstock=false;
            Click("ToggleDescription",()=>{
                bool open=UI<StackPanel>("DescriptionEditor").Visibility!=Visibility.Visible;
                if(open) {
                    Show("DescriptionEditor",true);
                    RefreshDescriptionSource();
                    Input("DescriptionInput").Focus();
                    return;
                }
                string manual=ManualDescription();
                referenceDraft=null;
                Input("DescriptionInput").Text=manual;
                Show("DescriptionEditor",false);
                System.Windows.Input.Keyboard.ClearFocus();
                UpdateDraftDetails();
            });
            Input("DescriptionInput").TextChanged+=(s,e)=>UpdateDraftDetails();
            Input("VarietyInput").TextChanged+=(s,e)=>{ UpdateSeedlingRootstock(); RefreshDescriptionSource(); if(!loadingPlant) UpdateRipeningRole(); };
            Input("SpeciesInput").TextChanged+=(s,e)=>{ UpdateRootstock(); RefreshDescriptionSource(); if(!loadingPlant) UpdateRipeningRole(); };
            SetupMap();
            list=UI<ListBox>("List");
            var sort=UI<ComboBox>("PlantSort");
            string savedSort=db.LoadPlantSort();
            if(sort.Items.Cast<ComboBoxItem>().Any(item=>Equals(item.Tag,savedSort)))
                sort.SelectedValue=savedSort;
            sort.SelectionChanged+=(s,e)=>{
                if(changing || e.AddedItems.Count==0) return;
                string order=(string)((ComboBoxItem)e.AddedItems[0]).Tag;
                OrderPlantList(list.Items.Cast<Row>(),current==null?null:current.Id,order);
                db.SavePlantSort(order);
            };
            Input("SpeciesFilter").TextChanged+=(s,e)=>{
                Show("ClearSpecies",Input("SpeciesFilter").Text.Length>0);
                if(!changing) Refresh(current==null?null:current.Id);
            };
            Click("ClearSpecies",()=>{ Input("SpeciesFilter").Clear(); Input("Search").Focus(); });
            list.SelectionChanged+=(s,e)=>{ if(!changing) Display(); };
            Input("Search").TextChanged+=(s,e)=>{
                Show("ClearSearch",Input("Search").Text.Length>0);
                if(!changing) Refresh(current==null?null:current.Id);
            };
            Click("ClearSearch",()=>{ Input("Search").Clear(); Input("Search").Focus(); });
            foreach(var name in new[]{"All","Planted","Planned","Archived"}) {
                string key=name;
                Click(key,()=>{ filter=key; Refresh(current==null?null:current.Id); });
            }
            Click("New",()=>Edit(null));
            Click("Start",()=>{
                if(NoPlannedPlants) Edit(null,"Planned");
                else if(NoPlantedPlants || NoActivePlants) Edit(null,"Planted");
                else if(db.Trees.Count==0) Edit(null);
                else Refresh(null,true);
            });
            Click("Edit",()=>Edit(current));
            Click("BeginArchive",()=>{
                Input("ArchiveReason").Clear();
                Show("ArchiveFooter",false);
                Show("ArchiveForm",true);
                Input("ArchiveReason").Focus();
                UI<Border>("ArchiveForm").BringIntoView();
            });
            Click("CancelArchive",()=>{ Show("ArchiveForm",false); Show("ArchiveFooter",true); });
            Click("ConfirmArchive",()=>ArchivePlant(true));
            Click("RestorePlant",()=>ArchivePlant(false));
            Click("Save",Save);
            Click("Cancel",Cancel);
            SetupDelete("DeleteFromCard","ConfirmCardDelete");
            SetupDelete("Delete","ConfirmEditorDelete",fromEditor:true);
            SetupDelete("DeleteArchived","ConfirmArchiveDelete",archived:true);
            win.PreviewMouseDown+=(s,e)=>{ if(pendingDeleteButton!=null && !pendingDeleteButton.IsMouseOver) CancelDelete(); };
            win.Deactivated+=(s,e)=>CancelDelete();
            Click("SetPlanted",()=>SetStatus("Planted"));
            Click("SetPlanned",()=>SetStatus("Planned"));
            Click("AddPhotos",()=>ChoosePhotos(true));
            win.Closed+=(s,e)=>EndPhotoUndo();
            Click("Backups",()=>BackupPanel(true));
            Click("CloseBackup",()=>BackupPanel(false));
            Click("Export",Export);
            Click("Restore",Restore);
            var drop=UI<WrapPanel>("DraftPhotos");
            drop.DragOver+=(s,e)=>{ e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None; e.Handled=true; };
            drop.Drop+=(s,e)=>{ if(e.Data.GetDataPresent(DataFormats.FileDrop)) AddFiles((string[])e.Data.GetData(DataFormats.FileDrop)); };
            win.Closing+=(s,e)=>{ if(busy || (editing && !MayDiscard())) e.Cancel=true; };
            win.PreviewKeyDown+=(s,e)=>{
                if(pendingDeleteButton!=null && e.Key==Key.Escape) {
                    CancelDelete();
                    e.Handled=true;
                    return;
                }
                if(busy) return;
                if(UI<Grid>("PdfPanel").IsVisible) { PdfKey(e); return; }
                if(UI<Grid>("SettingsPanel").IsVisible) {
                    if(e.Key==Key.Escape) { CloseSettings(); e.Handled=true; }
                    return;
                }
                if(UI<Grid>("RipeningPanel").IsVisible) {
                    if(e.Key==Key.Escape) { CloseRipening(false); e.Handled=true; }
                    return;
                }
                if(UI<Grid>("DatePickerPanel").IsVisible) {
                    if(e.Key==Key.Escape) { CloseDate(false); e.Handled=true; }
                    return;
                }
                if(e.Key==Key.Escape && (ClosePlaces() || CloseSuggestions())) { e.Handled=true; return; }
                if(UI<Grid>("LibraryPanel").IsVisible) {
                    if(e.Key==Key.Escape) References(false);
                    if(e.Key==Key.Tab || e.Key==Key.Escape) e.Handled=true;
                    return;
                }
                if(UI<Grid>("Overlay").IsVisible) { if(e.Key==Key.Escape) BackupPanel(false); return; }
                if(UI<Grid>("BookmarksPanel").IsVisible) {
                    if(e.Key==Key.Escape) { CloseBookmarks(); e.Handled=true; }
                    return;
                }
                if(e.Key==Key.F && Keyboard.Modifiers==ModifierKeys.Control && Input("GoLocation").IsVisible) {
                    Input("GoLocation").Focus();
                    Input("GoLocation").SelectAll();
                    e.Handled=true;
                    return;
                }
                if(picking) {
                    if(e.Key==Key.Escape) { FinishPick(false); e.Handled=true; }
                    return;
                }
                if(Keyboard.Modifiers==ModifierKeys.Control) {
                    if(!editing && e.Key==Key.N) Edit(null);
                    else if(editing && e.Key==Key.S) Save();
                    else if(!editing && e.Key==Key.F) { SelectMap(false); Input("Search").Focus(); Input("Search").SelectAll(); }
                    else return;
                    e.Handled=true;
                } else if(e.Key==Key.Escape) {
                    if(editing) Cancel();
                    else if(OnHarvest && TableDayPinned) ReleaseTableDay();
                    else if(OnHarvest || UI<Border>("MapPage").IsVisible) SelectMap(false);
                    else Input("Search").Clear();
                    e.Handled=true;
                }
            };
            win.SizeChanged+=(s,e)=>Resize();
            Refresh(null);
        }
        void Resize()
        {
            double w=Math.Max(830,win.ActualWidth);
            var tabs=UI<Border>("Tabs");
            bool narrow=w<1050;
            var filters=UI<System.Windows.Controls.Primitives.UniformGrid>("StatusFilters");
            filters.Columns=w<(Lang.Translated?1210:1040)?2:4;
            foreach(Button button in filters.Children) button.FontSize=filters.Columns==4?12:13;
            Text("PlantsHeading").FontSize=Lang.Translated && w<1020?18:22;
            Btn("New").FontSize=Lang.Translated && w<1020?12:13;
            Text("NewLabel").Text=Lang.T(Lang.Code=="de" && w<1110?"Add":"Add plant");
            Grid.SetRow(tabs,narrow?1:0);
            Grid.SetColumn(tabs,narrow?0:1);
            Grid.SetColumnSpan(tabs,narrow?3:1);
            tabs.Margin=new Thickness(0,0,0,narrow?10:0);
            UI<Border>("Header").Padding=new Thickness(w<900?10:30,0,w<900?10:30,0);
            double available=w-Math.Min(382,(w-72)*.31)-72;
            UI<Border>("Banner").MinHeight=Math.Max(154,Math.Min(216,available*.165));
            UI<Grid>("Hero").MinHeight=Math.Min(295,96+available*.125);
            Text("Title").FontSize=w<980?29:36;
        }
        // Both year orders put missing years last. Month and day never break ties.
        int PlantSortKey(Tree plant,string order)
        {
            if(order=="Ripening") return !catalog.IsMalePollinator(plant) && plant.Ripening.HasValue?plant.Ripening.Value.Start:Int32.MaxValue;
            if(order!="Newest" && order!="Oldest") return 0;
            int value;
            if(!Int32.TryParse(plant.Year,out value)) return Int32.MaxValue;
            return order=="Newest" ? -value : value;
        }

        void OrderPlantList(IEnumerable<Row> source,string id,string order)
        {
            var names=StringComparer.CurrentCultureIgnoreCase;
            var rows=source.OrderBy(r=>PlantSortKey(r.Data,order))
                .ThenBy(r=>catalog.SpeciesSortName(r.Data.Species),names)
                .ThenBy(r=>r.Data.Variety,names)
                .ThenBy(r=>r.Data.Location,names).ToList();
            changing=true;
            list.ItemsSource=rows;
            list.SelectedItem=rows.FirstOrDefault(x=>x.Data.Id==id)??rows.FirstOrDefault();
            if(list.SelectedItem!=null) list.ScrollIntoView(list.SelectedItem);
            changing=false;
        }

        bool NoPlannedPlants {
            get { return filter=="Planned" && !db.ActivePlants.Any(t=>t.Status=="Planned"); }
        }

        bool NoPlantedPlants { get { return filter=="Planted" && !db.ActivePlants.Any(t=>t.Status=="Planted"); } }
        bool NoActivePlants { get { return filter=="All" && db.Trees.Count>0 && !db.ActivePlants.Any(); } }

        void SizeWelcomeScene()
        {
            var reader=UI<ScrollViewer>("Reader");
            var banner=UI<Border>("Banner");
            // Keep the original banner proportions independently of the source image.
            banner.Height=current==null && reader.ActualWidth>0
                ?Math.Min(reader.ActualWidth*280.0/900,reader.ActualHeight*.52)
                :Double.NaN;
        }

        void Refresh(string id,bool reset=false,Tree saved=null)
        {
            var speciesFilter=Input("SpeciesFilter");
            if(saved!=null) reset=(filter!="All" && filter!=saved.Status) ||
                !catalog.Matches(saved,Input("Search").Text);
            if(reset) {
                changing=true;
                filter="All"; Input("Search").Clear(); Input("SpeciesFilter").Clear();
                changing=false;
            }
            var pool=filter=="Archived"?db.Trees.Where(t=>t.Archived):db.ActivePlants;
            if(catalog.UpdateOrchardSpecies(pool.Select(t=>t.Species),speciesFilter.Text)) {
                changing=true;
                speciesFilter.Clear();
                changing=false;
            }
            foreach(string k in new[]{"All","Planted","Planned","Archived"}) Btn(k).Tag=k==filter ? "active":"";
            string search=Input("Search").Text.Trim();
            string fruit=Input("SpeciesFilter").Text.Trim();
            var rows=pool.Where(t=>(filter=="Archived"||filter=="All"||t.Status==filter) && catalog.Filter(t.Species,fruit) && catalog.Matches(t,search))
                .Select(catalog.PlantRow);
            OrderPlantList(rows,id,(string)UI<ComboBox>("PlantSort").SelectedValue);
            Text("Count").Text=list.Items.Count.ToString();
            Show("ListEmpty",list.Items.Count==0);
            Display();
        }
        void Display()
        {
            CancelDelete();
            var row=list.SelectedItem as Row;
            current=row==null?null:row.Data;
            UI<ScrollViewer>("Reader").ScrollToHome();
            var found=current!=null;
            Show("ArchiveFooter",found && !current.Archived);
            Show("Hero",found); Show("Details",found); Show("Welcome",!found);
            SizeWelcomeScene();
            SelectHeader(current);
            if(!found) {
                bool emptyArchive=filter=="Archived" && !db.Trees.Any(t=>t.Archived);
                Show("Prompt",!emptyArchive);
                Show("Start",!emptyArchive);
                if(emptyArchive) {
                    Text("ListEmpty").Text=Text("Greeting").Text=Lang.T("No archived plants.");
                    return;
                }
                if(NoPlannedPlants || NoPlantedPlants || NoActivePlants) {
                    Text("ListEmpty").Text=Text("Greeting").Text=Lang.T(NoPlannedPlants?"No planned plants.":NoPlantedPlants?"No planted plants.":"No active plants.");
                    Text("Prompt").Text=Lang.T(NoPlannedPlants?"Add the plants you plan to grow.":"Add plants to your garden.");
                    Btn("Start").Content="+   "+Lang.T("Add plants");
                    return;
                }
                bool empty=db.Trees.Count==0;
                Text("ListEmpty").Text=empty?Lang.T("Your plants will appear here."):Lang.T("No matching plants.");
                Text("Greeting").Text=empty?Lang.T("Welcome to My Garden Planner"):Lang.T("No matching plants");
                Text("Prompt").Text=empty?Lang.T("Keep photos, planting details and notes for every plant in your garden. Add a plant to get started."):Lang.T("Try a different search or clear the filters to see all your plants.");
                Btn("Start").Content=empty?Lang.T("+   Add your first plant"):Lang.T("Clear filters");
                return;
            }
            Show("ArchiveForm",false);
            Show("ArchiveInfo",current.Archived);
            Show("Edit",!current.Archived);
            Show("AddPhotos",!current.Archived);
            if(current.Archived) Text("ArchiveSummary").Text=String.Join("  ·  ",new[]{
                Lang.T("Archived plant"),ArchiveDateLabel(current.ArchiveDate),current.CustomArchiveReason?current.ArchiveReason:Lang.T(current.ArchiveReason)
            }.Where(v=>!String.IsNullOrEmpty(v)));
            bool planted=current.Status=="Planted";
            Text("Status").Text=Lang.Status(current.Status);
            Text("Status").Foreground=theme[planted?"Planted":"Planned"];
            UI<Border>("Pill").Background=theme[planted?"PlantedFill":"PlannedFill"];
            UI<System.Windows.Shapes.Ellipse>("Dot").Fill=row.Dot;
            Text("Title").Text=Lang.Fruit(current.Species); Text("Title").ToolTip=Text("Title").Text;
            Text("Kind").Text=Lang.Variety(current.Variety); Text("Kind").ToolTip=Text("Kind").Text;
            ShowDetails("SavedVariety",current.Species,current.Variety,current.VarietyDescription);
            Show("Kind",!String.IsNullOrWhiteSpace(current.Variety));
            Text("PlantingValue").Text=current.Date.ToString();
            Text("RipeningValue").Text=catalog.IsMalePollinator(current)?Lang.T("Pollinator"):current.Ripening.ToString();
            Text("LocationValue").Text=current.Location;
            Text("RootstockValue").Text=catalog.ShowsRootstock(current.Species) && !String.IsNullOrWhiteSpace(current.Rootstock)
                ?catalog.RootstockLabel(current.Species,current.Rootstock):"";
            ArrangeFacts();
            Text("Notes").Text=current.Notes==""?Lang.T("No notes yet."):current.Notes;
            Text("Notes").Foreground=theme[current.Notes==""?"NoteHint":"NoteBody"];
            Gallery(false);
        }

        void ArrangeFacts()
        {
            var grid=UI<Grid>("Facts");
            foreach(string name in new[]{"Planting","Ripening","Location","Rootstock"})
                Show(name+"Fact",!String.IsNullOrWhiteSpace(Text(name+"Value").Text));
            var items=grid.Children.OfType<Border>().Where(b=>b.Visibility==Visibility.Visible).ToArray();
            Show("Facts",items.Length>0);
            if(items.Length==0) return;

            // Use pairs on narrow cards and let a lone final item span the row.
            int columns=items.Length>2 && grid.ActualWidth<items.Length*130?2:items.Length;
            grid.ColumnDefinitions.Clear();
            for(int i=0;i<columns;i++)
                grid.ColumnDefinitions.Add(new ColumnDefinition{
                    Width=new GridLength(columns>=3 && i==1?1.28:1,GridUnitType.Star),
                    MaxWidth=i==columns-1?Double.PositiveInfinity:(i==0?146:180)
                });
            for(int i=0;i<items.Length;i++) {
                var cell=items[i];
                int column=i%columns;
                Grid.SetColumn(cell,column);
                Grid.SetRow(cell,i/columns);
                bool singleLastRow=i>=columns && column==0 && i==items.Length-1;
                Grid.SetColumnSpan(cell,singleLastRow?columns:1);
                cell.Margin=new Thickness(0,i>=columns?9:0,column<columns-1 && !singleLastRow?9:0,0);
                cell.BorderThickness=new Thickness(column==0?0:1,0,0,0);
                cell.Padding=new Thickness(column==0?0:12,0,0,0);
            }
        }

        sealed class RemovedPhoto
        {
            public string PlantId, File;
            public int Slot;
            public bool Draft;
            public readonly System.Windows.Threading.DispatcherTimer Timer=
                new System.Windows.Threading.DispatcherTimer {Interval=TimeSpan.FromSeconds(5)};
        }

        readonly List<RemovedPhoto> removedPhotos=new List<RemovedPhoto>();

        void ExpirePhoto(RemovedPhoto item)
        {
            item.Timer.Stop();
            if(!removedPhotos.Remove(item)) return;
            // Only the expired slot closes. Other notices keep their own deadlines.
            foreach(var other in removedPhotos)
                if(other.PlantId==item.PlantId && other.Slot>item.Slot) other.Slot--;
            var panel=UI<WrapPanel>(item.Draft?"DraftPhotos":"Photos");
            var notice=panel.Children.OfType<Button>().FirstOrDefault(b=>b.Tag==item);
            if(notice!=null) {
                panel.Children.Remove(notice);
                if((item.Draft || current!=null) && !panel.Children.OfType<Grid>().Any() && !panel.Children.OfType<Button>().Any(b=>b.Tag is RemovedPhoto))
                    Gallery(item.Draft);
            }
            if(removedPhotos.Count==0) db.ReleasePhotos();
        }

        void EndPhotoUndo()
        {
            foreach(var item in removedPhotos.ToArray()) ExpirePhoto(item);
        }

        Button PhotoNotice(RemovedPhoto item)
        {
            var content=new StackPanel();
            content.Children.Add(new TextBlock{Text=Lang.T("Photo removed"),FontSize=item.Draft?11:13,
                HorizontalAlignment=HorizontalAlignment.Center,Foreground=theme["Text"]});
            var action=new Border{Background=theme["Green"],CornerRadius=new CornerRadius(7),
                Padding=new Thickness(12,4,12,4),Margin=new Thickness(0,6,0,0),HorizontalAlignment=HorizontalAlignment.Center,
                Child=new TextBlock{Text=Lang.T("Undo"),FontSize=13,Foreground=theme["OnAccent"]}};
            content.Children.Add(action);
            var button=new Button{Content=content,Tag=item,Width=item.Draft?102:148,Height=item.Draft?78:110,
                Template=(ControlTemplate)win.Resources["PhotoNoticeTemplate"],
                Margin=new Thickness(0,3,10,4),Padding=new Thickness(0),Background=theme["PhotoArea"],BorderBrush=theme["HoverEdge"]};
            System.Windows.Automation.AutomationProperties.SetName(button,Lang.T("Photo removed. Undo"));
            System.Windows.Automation.AutomationProperties.SetLiveSetting(button,System.Windows.Automation.AutomationLiveSetting.Polite);
            button.Click+=(s,e)=>UndoPhoto(item);
            return button;
        }

        bool ChangeSavedPhotos(Tree plant,List<string> photos)
        {
            try { db.ChangePhotos(plant,photos); }
            catch(Exception ex) { Message(Lang.T("Could not update photos.\n\n")+ex.Message,true); return false; }
            var reader=UI<ScrollViewer>("Reader");
            double scroll=reader.VerticalOffset;
            Refresh(current==null?null:current.Id);
            reader.ScrollToVerticalOffset(scroll);
            return true;
        }

        void RemovePhoto(bool draft,int index,int slot)
        {
            var plant=draft?original:current;
            var files=draft?paths:new List<string>(plant.Photos);
            var item=new RemovedPhoto{PlantId=plant.Id,File=files[index],Slot=slot,Draft=draft};
            files.RemoveAt(index);
            removedPhotos.Add(item);
            if(draft) Gallery(true);
            else if(!ChangeSavedPhotos(plant,files)) { removedPhotos.Remove(item); return; }
            item.Timer.Tick+=(s,e)=>ExpirePhoto(item);
            item.Timer.Start();
        }

        void UndoPhoto(RemovedPhoto item)
        {
            if(busy || !removedPhotos.Remove(item)) return;
            item.Timer.Stop();
            // The stored photo list omits the open slots before this one.
            int index=item.Slot-removedPhotos.Count(p=>p.PlantId==item.PlantId && p.Slot<item.Slot);
            if(item.Draft) {
                paths.RemoveAll(p=>String.Equals(p,item.File,StringComparison.OrdinalIgnoreCase));
                paths.Insert(Math.Min(index,paths.Count),item.File);
                Gallery(true);
            } else {
                var plant=db.Trees.Single(t=>t.Id==item.PlantId);
                var files=new List<string>(plant.Photos);
                files.Insert(index,item.File);
                if(!ChangeSavedPhotos(plant,files)) {
                    removedPhotos.Add(item);
                    item.Timer.Start();
                    return;
                }
            }
            if(removedPhotos.Count==0) db.ReleasePhotos();
        }

        void Gallery(bool draft)
        {
            var panel=UI<WrapPanel>(draft?"DraftPhotos":"Photos");
            panel.Children.Clear();
            var files=draft?paths:current.Photos.Select(db.Photo).ToList();
            if(!draft) Text("PhotosHeading").Text=Lang.T("Photos")+(files.Count>0?"  ("+files.Count+")":"");
            for(int i=0;i<files.Count;i++) {
                int index=i;
                string path=files[i];
                var cell=new Grid{Width=draft?102:148,Height=draft?78:110,Margin=new Thickness(0,3,10,4)};
                var tile=new Button{Padding=new Thickness(0),ToolTip=Lang.T("View photo"),Background=theme["Tile"]};
                try { tile.Background=new ImageBrush(Store.Picture(path,370)){Stretch=Stretch.UniformToFill}; }
                catch(Exception) { tile.Content=Lang.T("Unavailable"); }
                tile.Click+=(s,e)=>ViewPhoto(files,index);
                cell.Children.Add(tile);
                var remove=new Button{Style=(Style)win.Resources["ClosePanel"],Width=28,Height=28,MinHeight=28,
                    Foreground=theme["Trash"],ToolTip=Lang.T("Remove photo"),VerticalAlignment=VerticalAlignment.Top,
                    HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(4)};
                System.Windows.Automation.AutomationProperties.SetName(remove,Lang.T("Remove photo"));
                remove.Click+=(s,e)=>RemovePhoto(draft,index,panel.Children.IndexOf(cell));
                if(draft || !current.Archived) cell.Children.Add(remove);
                panel.Children.Add(cell);
            }
            string plantId=draft?original.Id:current.Id;
            foreach(var item in removedPhotos.Where(p=>p.PlantId==plantId && p.Draft==draft).OrderBy(p=>p.Slot))
                panel.Children.Insert(item.Slot,PhotoNotice(item));
            bool empty=panel.Children.Count==0;
            if(!draft) {
                panel.Margin=new Thickness(0,0,0,empty?0:14);
                return;
            }
            var button=new Button{Height=78,Padding=new Thickness(12,6,12,6),Margin=new Thickness(0,3,0,4),Background=theme["PhotoArea"],BorderBrush=theme["PhotoEdge"]};
            if(empty) {
                button.SetBinding(FrameworkElement.WidthProperty,new System.Windows.Data.Binding("ActualWidth"){ Source=panel });
            } else button.Width=106;
            var content=new StackPanel();
            content.Children.Add(new TextBlock{Text="\uEB9F",Style=(Style)win.Resources["Glyph"],FontSize=23,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,0,0,7)});
            content.Children.Add(new TextBlock{Text=empty?Lang.T("Choose photos or drop them here"):Lang.T("Add more"),FontSize=13,HorizontalAlignment=HorizontalAlignment.Center});
            button.Content=content;
            button.Click+=(s,e)=>ChoosePhotos(false);
            panel.Children.Add(button);
        }
        void ViewPhoto(List<string> photos,int index)
        {
            var viewer=new Window{Owner=win,Width=win.ActualWidth*.90,Height=win.ActualHeight*.9,Background=theme["PhotoViewer"],WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false};
            var layout=new DockPanel();
            var tools=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(10)};
            DockPanel.SetDock(tools,Dock.Bottom); layout.Children.Add(tools);
            var pic=new Image{Stretch=Stretch.Uniform,Margin=new Thickness(6)};
            layout.Children.Add(pic); viewer.Content=layout;
            Action<int> move=delta=>{
                index=(index+delta+photos.Count)%photos.Count;
                viewer.Title=Lang.T("My Garden Planner   ·   Photo ")+(index+1)+Lang.T(" of ")+photos.Count;
                try { pic.Source=Store.Picture(photos[index],3600); }
                catch(Exception) { pic.Source=null; viewer.Title=Lang.T("Photo unavailable"); }
            };
            foreach(string label in new[]{"Previous","Next","Close"}) {
                if(photos.Count==1 && label!="Close") continue;
                var b=new Button{Content=Lang.T(label),Style=(Style)win.Resources[typeof(Button)],Margin=new Thickness(4)};
                b.Click+=(s,e)=>{ if(label=="Close") viewer.Close(); else move(label=="Next"?1:-1); };
                tools.Children.Add(b);
            }
            viewer.PreviewKeyDown+=(s,e)=>{
                if(e.Key==Key.Escape) viewer.Close();
                if(e.Key==Key.Left || e.Key==Key.Right) { move(e.Key==Key.Left?-1:1); e.Handled=true; }
            };
            move(0); viewer.ShowDialog();
        }

        void ChoosePhotos(bool quick)
        {
            var dialog=new OpenFileDialog{Title=Lang.T("Add photos"),Multiselect=true,Filter=Lang.T("Photos")+" (*.jpg, *.png, *.gif, *.bmp)|*.jpg;*.jpeg;*.png;*.gif;*.bmp"};
            if(dialog.ShowDialog(win)!=true) return;
            if(quick) Edit(current);
            if(AddFiles(dialog.FileNames) && quick) Save();
        }
        bool AddFiles(IEnumerable<string> files)
        {
            var more=files.Except(paths,StringComparer.OrdinalIgnoreCase).ToList();
            try {
                foreach(string file in more) {
                    if(!new[]{".jpg",".jpeg",".png",".gif",".bmp"}.Contains(Path.GetExtension(file).ToLowerInvariant())) throw new InvalidDataException(Lang.T("Choose a JPG, PNG, GIF or BMP photo."));
                    Store.Picture(file,120);
                }
                paths.AddRange(more);
                Gallery(true);
                return true;
            } catch(Exception ex) { Message(Lang.T("Could not add these photos.\n\n")+ex.Message,true); return false; }
        }
        void SetStatus(string status)
        {
            draftStatus=status;
            Btn("SetPlanned").Tag=status=="Planned"?"active":"";
            Btn("SetPlanted").Tag=status=="Planted"?"active":"";
        }
        void Mode(bool edit)
        {
            CancelDelete();
            EndPhotoUndo();
            CloseSuggestions();
            editing=edit;
            UI<Border>("Tabs").IsEnabled=!edit;
            if(edit) SelectMap(false);
            Show("CardReader",!edit); Show("Editor",edit);
            UI<Border>("Sidebar").IsEnabled=Btn("Backups").IsEnabled=Btn("New").IsEnabled=!edit;
            Text("Foot").Text=edit?Lang.T("Editing plant"):Lang.T("Saved on this device");
            if(!edit && returnToHarvest) {
                returnToHarvest=false;
                ShowHarvest(original.Id);
            }
        }
        void UpdateSeedlingRootstock()
        {
            if(loadingPlant) return;
            var root=Input("RootInput");
            bool seedling=String.Equals(Lang.Stored(Input("VarietyInput").Text.Trim(),SuggestBox.ChanceSeedling),SuggestBox.ChanceSeedling,StringComparison.OrdinalIgnoreCase);
            if(seedling && catalog.ShowsRootstock(Input("SpeciesInput").Text)) {
                if(root.Text!=Lang.T(SuggestBox.ChanceSeedling)) {
                    root.Text=Lang.T(SuggestBox.ChanceSeedling);
                    // TextChanged clears the flag on any edit, including the assignment above.
                    automaticSeedlingRootstock=true;
                }
            } else if(automaticSeedlingRootstock) root.Clear();
        }
        void UpdateRootstock()
        {
            bool show=catalog.ShowsRootstock(Input("SpeciesInput").Text);
            bool wasShown=UI<StackPanel>("RootstockSection").Visibility==Visibility.Visible;
            Show("RootstockSection",show);
            if(show!=wasShown && (!show || Input("RootInput").Text=="")) UpdateSeedlingRootstock();
            var year=UI<StackPanel>("YearSection");
            Grid.SetColumn(year,show?2:0);
            Grid.SetColumnSpan(year,show?1:3);
        }
        void Edit(Tree source,string initialStatus="Planted")
        {
            returnToHarvest=OnHarvest;
            Mode(true);
            original=source??new Tree{Status=initialStatus};
            draftPoint=TreePoint(original);
            UpdatePin();
            Show("Delete",source!=null);
            Text("EditTitle").Text=source==null?Lang.T("Add plant"):Lang.T("Edit plant");
            Btn("Save").Content=source==null?Lang.T("Save plant"):Lang.T("Save changes");
            loadingPlant=true;
            try {
                Input("SpeciesInput").Text=Lang.Fruit(original.Species);
                Input("VarietyInput").Text=Lang.Variety(original.Variety);
                UpdateRootstock();
                Input("RootInput").Text=catalog.ShowsRootstock(original.Species)?catalog.RootstockLabel(original.Species,original.Rootstock):"";
                automaticSeedlingRootstock=original.AutomaticSeedlingRootstock && Input("RootInput").Text==Lang.T(SuggestBox.ChanceSeedling);
            } finally { loadingPlant=false; }
            SetDraftDate(original.Date);
            SetRipening(catalog.IsMalePollinator(original)?null:original.Ripening);
            Input("PlaceInput").Text=original.Location;
            Show("DescriptionEditor",false);
            referenceDraft=null;
            Input("DescriptionInput").Text=original.VarietyDescription;
            UpdateDraftDetails();
            Input("NotesInput").Text=original.Notes;
            SetStatus(original.Status);
            paths=original.Photos.Select(db.Photo).ToList();
            Gallery(true);
            UI<ScrollViewer>("EditScroll").ScrollToHome();
            win.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input,new Action(()=>{
                if(editing && win.IsActive && !UI<Grid>("LibraryPanel").IsVisible) Input("SpeciesInput").Focus();
            }));
        }
        Tree Draft()
        {
            string fruit=catalog.StoredFruit(Input("SpeciesInput").Text.Trim());
            string variety=Lang.Stored(Input("VarietyInput").Text.Trim(),SuggestBox.ChanceSeedling);
            string root=catalog.StoredRootstock(fruit,Input("RootInput").Text.Trim());
            // Keep the exact original spelling when the displayed value was not edited.
            if(Input("SpeciesInput").Text==Lang.Fruit(original.Species)) fruit=original.Species;
            if(Input("VarietyInput").Text==Lang.Variety(original.Variety)) variety=original.Variety;
            if(Input("RootInput").Text==catalog.RootstockLabel(original.Species,original.Rootstock)) root=original.Rootstock;
            bool showRootstock=catalog.ShowsRootstock(fruit);
            // Editing a period must not reproject an unchanged geographic location.
            bool useGrid=draftPoint.HasValue && draftPoint.Value.Grid.HasValue &&
                !(original.Latitude==draftPoint.Value.Geo.Y && original.Longitude==draftPoint.Value.Geo.X);
            return new Tree { Id=original.Id,Species=fruit, Variety=variety,
                Rootstock=showRootstock?root:"",
                AutomaticSeedlingRootstock=showRootstock && automaticSeedlingRootstock,
                Date=draftDate,Ripening=catalog.IsMalePollinator(fruit,variety)?null:draftRipening,Location=Input("PlaceInput").Text.Trim(),
                E=useGrid?(double?)draftPoint.Value.Grid.Value.X:null,
                N=useGrid?(double?)draftPoint.Value.Grid.Value.Y:null,
                Latitude=draftPoint.HasValue && !useGrid?(double?)draftPoint.Value.Geo.Y:null,
                Longitude=draftPoint.HasValue && !useGrid?(double?)draftPoint.Value.Geo.X:null,
                VarietyDescription=ManualDescription(),
                Notes=Input("NotesInput").Text.Trim(),Status=draftStatus };
        }
        bool MayDiscard()
        {
            Tree t=Draft();
            if(t.Species==original.Species && t.Variety==original.Variety && t.Date.Equals(original.Date) && Nullable.Equals(t.Ripening,catalog.IsMalePollinator(original)?null:original.Ripening) &&
                (!catalog.ShowsRootstock(t.Species) || (t.Rootstock==original.Rootstock &&
                    t.AutomaticSeedlingRootstock==original.AutomaticSeedlingRootstock)) &&
                t.Location==original.Location && t.E==original.E && t.N==original.N &&
                t.Latitude==original.Latitude && t.Longitude==original.Longitude && t.Status==original.Status && t.Notes==original.Notes &&
                t.VarietyDescription==original.VarietyDescription && paths.SequenceEqual(original.Photos.Select(db.Photo))) return true;
            return Ask(Lang.T("Discard unsaved changes?"));
        }
        void Cancel() { if(MayDiscard()) Mode(false); }
        static string ArchiveDateLabel(string stored)
        {
            if(String.IsNullOrEmpty(stored)) return "";
            var culture=System.Globalization.CultureInfo.InvariantCulture;
            return DateTime.ParseExact(stored,"yyyy-MM-dd",culture).ToString("dd-MM-yyyy",culture);
        }

        void ArchivePlant(bool archive)
        {
            if(current==null || current.Archived==archive) return;
            string id=current.Id;
            try {
                db.SetArchived(current,archive,archive?Input("ArchiveReason").Text:null);
            } catch(Exception e) { Message(Lang.T("Could not save this plant.\n\n")+e.Message,true); return; }
            EndPhotoUndo();
            Refresh(archive?null:id,!archive);
        }

        void SetupDelete(string name,string label,bool fromEditor=false,bool archived=false)
        {
            var button=Btn(name);
            button.Click+=(s,e)=>{
                var plant=fromEditor?original:current;
                if(busy || editing!=fromEditor || plant==null || plant.Archived!=archived || button.Visibility!=Visibility.Visible) return;
                bool confirmed=pendingDeleteButton==button && pendingDeletePlant==plant;
                CancelDelete();
                if(confirmed) {
                    DeletePlant(plant,fromEditor);
                    return;
                }
                pendingDeletePlant=plant;
                pendingDeleteButton=button;
                button.Tag="confirm";
                pendingDeleteLabel=Text(label);
                pendingDeleteLabel.Visibility=Visibility.Visible;
            };
            button.LostKeyboardFocus+=(s,e)=>{ if(pendingDeleteButton==button) CancelDelete(); };
            button.IsVisibleChanged+=(s,e)=>{ if(!button.IsVisible && pendingDeleteButton==button) CancelDelete(); };
        }

        void CancelDelete()
        {
            if(pendingDeleteButton==null) return;
            pendingDeleteButton.Tag=null;
            pendingDeleteLabel.Visibility=Visibility.Collapsed;
            pendingDeleteLabel=null;
            pendingDeleteButton=null;
            pendingDeletePlant=null;
        }

        void DeletePlant(Tree plant,bool fromEditor)
        {
            try {
                db.Save(db.Trees.Where(t=>t.Id!=plant.Id).ToList());
                if(fromEditor) Mode(false);
                Refresh(null);
            } catch(Exception e) { Message(Lang.T("Could not delete the plant.\n\n")+e.Message,true); }
        }
        void Busy(bool value)
        {
            CloseSuggestions();
            if(value) EndPhotoUndo();
            busy=value;
            UI<Grid>("Workspace").IsEnabled=!value && !UI<Grid>("Overlay").IsVisible;
            UI<Grid>("Overlay").IsEnabled=!value;
            Mouse.OverrideCursor=value?Cursors.Wait:null;
            win.Title=value?Lang.T("My Garden Planner   ·   Working..."):"My Garden Planner";
        }
        async void Save()
        {
            if(busy) return;
            Tree t=Draft();
            if(t.Species.Length==0) { Message(Lang.T("Enter the fruit species."),true); Input("SpeciesInput").Focus(); return; }
            Busy(true);
            try {
                await Task.Run(()=>db.Upsert(t,paths));
                Mode(false);
                if(OnHarvest) Refresh(current==null?null:current.Id);
                else Refresh(t.Id,saved:t);
            } catch(Exception e) { Message(Lang.T("Could not save this plant.\n\n")+e.Message,true); }
            finally { Busy(false); }
        }

        void BackupPanel(bool show)
        {
            Show("Overlay",show); UI<Grid>("Workspace").IsEnabled=!show;
            if(show) UI<Grid>("Overlay").Focus(); else Btn("Backups").Focus();
        }
        async void Export()
        {
            var picker=new SaveFileDialog{Title=Lang.T("Export backup"),Filter=Lang.T("My Garden Planner backup (*.zip)")+"|*.zip",DefaultExt=".zip",FileName="My Garden Planner "+DateTime.Now.ToString("yyyy-MM-dd")+".zip"};
            if(picker.ShowDialog(win)!=true) return;
            Busy(true);
            try {
                string file=picker.FileName;
                await Task.Run(()=>db.Export(file));
                BackupPanel(false); Message(Lang.T("Backup exported to\n")+file);
            } catch(Exception e) { Message(Lang.T("Could not export a backup.\n\n")+e.Message,true); }
            finally { Busy(false); }
        }
        async void Restore()
        {
            var picker=new OpenFileDialog{Title=Lang.T("Restore backup"),Filter=Lang.T("My Garden Planner backup (*.zip)")+"|*.zip"};
            if(picker.ShowDialog(win)!=true || !Ask(Lang.T("Replace all current plants, photos and map bookmarks with the contents of ")+picker.SafeFileName+Lang.T("?\n\nA copy of your current garden will be kept in the Data folder."))) return;
            Busy(true);
            try {
                string file=picker.FileName;
                Func<bool> confirmRecovery=()=>win.Dispatcher.Invoke(()=>Ask(Lang.T(
                    "Some photos in the current garden are missing or damaged. Continue restoring? A safety copy will keep all plant records and available photos. Missing or damaged photos will not be linked in that copy.")));
                string copy=await Task.Run(()=>db.Restore(file,confirmRecovery));
                SelectMap(false); BackupPanel(false); Refresh(null,true);
                Message(Lang.T("Backup restored. Plants in this garden: ")+db.Trees.Count+(copy==null?"":Lang.T("\n\nPrevious garden saved to\n")+copy));
            } catch(OperationCanceledException) { /* The current garden stays open. */ }
            catch(Exception e) { Message(Lang.T("Could not restore this backup.\n\n")+e.Message,true); }
            finally { Busy(false); }
        }

#if !TEST
        internal static void Run(string[] args)
        {
            try {
                var application=new Application();
                using(var store=new Store(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Data"))) {
                    Lang.Code=store.LoadLanguage();
                    if(store.NeedsRecovery) {
                        if(MessageBox.Show(Lang.T("The local plant file could not be read. Restore from a My Garden Planner backup? The unreadable file will be kept in the Data folder."),
                            "My Garden Planner",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
                        var picker=new OpenFileDialog{Title=Lang.T("Restore backup"),Filter=Lang.T("My Garden Planner backup (*.zip)")+"|*.zip"};
                        if(picker.ShowDialog()!=true) return;
                        store.Restore(picker.FileName);
                    }
                    var app=new App(store);
                    app.win.Loaded+=(s,e)=>{
                        try {
                            OrchardUpdater.Ready(args);
                            // Do not relocate a staged update asset before the helper receives its ready marker.
                            if(args.Length==0 || (args.Length==2&&args[0]=="--update-ready"&&File.Exists(args[1])))
                            {
                                AssetResources.RelocatePack(AppDomain.CurrentDomain.BaseDirectory);
                                BridgeResources.RelocateAfterReady();
                            }
                        }catch(Exception ex){System.Diagnostics.Trace.WriteLine(ex);}
                    };
                    application.Run(app.win);
                }
            } catch(Exception ex) {
                MessageBox.Show(Lang.T("Could not open My Garden Planner.\n\n")+ex.GetBaseException().Message,"My Garden Planner",MessageBoxButton.OK,MessageBoxImage.Error);
            }
        }
#endif
    }
}

