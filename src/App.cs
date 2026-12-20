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

[assembly: AssemblyTitle("My Orchard")]
[assembly: AssemblyVersion("0.3.0.0")]
[assembly: AssemblyInformationalVersion("0.3.0")]

namespace Orchard
{
    public sealed class Row
    {
        public Tree Data {get;set;}
        public string Species { get { return Data.Species; } }
        public string Subtitle {
            get { return String.Join(" · ", new[]{Data.Variety, Data.Location}.Where(s=>!String.IsNullOrWhiteSpace(s))); }
        }
        public Brush Dot {get {return Art.Ink(Data.Status=="Planted"?"4B8A53":"DC983A");}}
        public Store Store;
        internal string Icon;
        public Brush Preview {
            get {
                if(Data.Photos.Count!=0) {
                    try { return new ImageBrush(Store.Picture(Store.Photo(Data.Photos[0]),132)){Stretch=Stretch.UniformToFill}; }
                    catch(Exception) { /* A missing photo must not hide a tree. */ }
                }
                return new ImageBrush(Art.Fruit(Icon)){Stretch=Stretch.Uniform,Viewport=new Rect(.03,.03,.94,.94)};
            }
        }
        public override string ToString() { return Data.Title; }
    }

    sealed partial class App
    {
        readonly Window win;
        readonly Store db;
        readonly ListBox list;
        readonly ImageBrush scene=new ImageBrush(Art.Scene(false)){Stretch=Stretch.Fill};
        readonly ImageSource orchardHeader=Art.Scene(true);
        string filter="All", draftStatus;
        Tree current, original;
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
        bool Ask(string text) { return MessageBox.Show(win,text,"My Orchard",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes; }
        void Message(string text,bool error=false) { MessageBox.Show(win,text,"My Orchard",MessageBoxButton.OK,error?MessageBoxImage.Warning:MessageBoxImage.Information); }

        public App(Store store)
        {
            db=store;
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))
                win=(Window)XamlReader.Load(stream);
            win.Width=Math.Min(win.Width,SystemParameters.WorkArea.Width-24);
            win.Height=Math.Min(win.Height,SystemParameters.WorkArea.Height-20);
            if(win.Width<win.MinWidth || win.Height<win.MinHeight) win.WindowState=WindowState.Maximized;
            UI<Image>("Logo").Source=Art.Logo;
            SetupCatalog();
            SetupPlantingDate();
            SetupHarvest();
            UI<Border>("Banner").SizeChanged+=(s,e)=>PaintHeader();
            Input("RootInput").TextChanged+=(s,e)=>automaticSeedlingRootstock=false;
            Input("VarietyInput").TextChanged+=(s,e)=>{ UpdateSeedlingRootstock(); UpdateDraftDetails(); };
            Input("SpeciesInput").TextChanged+=(s,e)=>{ UpdateRootstock(); UpdateDraftDetails(); };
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
            foreach(var name in new[]{"All","Planted","Planned"}) {
                string key=name;
                Click(key,()=>{ filter=key; Refresh(current==null?null:current.Id); });
            }
            Click("New",()=>Edit(null));
            Click("Start",()=>{ if(db.Trees.Count==0) Edit(null); else Refresh(null,true); });
            Click("Edit",()=>Edit(current));
            Click("Save",Save);
            Click("Cancel",Cancel);
            Click("Delete",Delete);
            Click("SetPlanted",()=>SetStatus("Planted"));
            Click("SetPlanned",()=>SetStatus("Planned"));
            Click("AddPhotos",()=>ChoosePhotos(true));
            Click("Backups",()=>BackupPanel(true));
            Click("CloseBackup",()=>BackupPanel(false));
            Click("Export",Export);
            Click("Restore",Restore);
            var drop=UI<WrapPanel>("DraftPhotos");
            drop.DragOver+=(s,e)=>{ e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None; e.Handled=true; };
            drop.Drop+=(s,e)=>{ if(e.Data.GetDataPresent(DataFormats.FileDrop)) AddFiles((string[])e.Data.GetData(DataFormats.FileDrop)); };
            win.Closing+=(s,e)=>{ if(busy || (editing && !MayDiscard())) e.Cancel=true; };
            win.PreviewKeyDown+=(s,e)=>{
                if(busy) return;
                if(UI<Grid>("RipeningPanel").IsVisible) {
                    if(e.Key==Key.Escape) { CloseRipening(false); e.Handled=true; }
                    return;
                }
                if(UI<Grid>("DatePickerPanel").IsVisible) {
                    if(e.Key==Key.Escape) { CloseDate(false); e.Handled=true; }
                    return;
                }
                if(e.Key==Key.Escape && (ClosePlaces() || CloseSuggestions())) { e.Handled=true; return; }
                if(UI<Grid>("LibraryPanel").IsVisible) { if(e.Key==Key.Escape) References(false); return; }
                if(UI<Grid>("Overlay").IsVisible) { if(e.Key==Key.Escape) BackupPanel(false); return; }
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
                    if(editing) Cancel(); else if(OnHarvest || UI<Border>("MapPage").IsVisible) SelectMap(false); else Input("Search").Clear();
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
            Grid.SetRow(tabs,narrow?1:0);
            Grid.SetColumn(tabs,narrow?0:1);
            Grid.SetColumnSpan(tabs,narrow?3:1);
            tabs.Margin=new Thickness(0,0,0,narrow?10:0);
            UI<Border>("Header").Padding=new Thickness(w<900?10:30,0,w<900?10:30,0);
            double available=w-Math.Min(382,(w-72)*.31)-72;
            UI<Border>("Banner").Height=Math.Max(158,Math.Min(315,available*.293));
            Text("Title").MaxWidth=available*.57;
            Text("Kind").MaxWidth=available*.57;
            Text("Title").FontSize=w<980?29:36;
        }
        // Both year orders put missing years last. Month and day never break ties.
        static int PlantYearKey(string year,string order)
        {
            if(order!="Newest" && order!="Oldest") return 0;
            int value;
            if(!Int32.TryParse(year,out value)) return Int32.MaxValue;
            return order=="Newest" ? -value : value;
        }

        void OrderPlantList(IEnumerable<Row> source,string id,string order)
        {
            var names=StringComparer.CurrentCultureIgnoreCase;
            var rows=source.OrderBy(r=>PlantYearKey(r.Data.Year,order))
                .ThenBy(r=>catalog.SpeciesSortName(r.Data.Species),names)
                .ThenBy(r=>r.Data.Variety,names)
                .ThenBy(r=>r.Data.Location,names).ToList();
            changing=true;
            list.ItemsSource=rows;
            list.SelectedItem=rows.FirstOrDefault(x=>x.Data.Id==id)??rows.FirstOrDefault();
            if(list.SelectedItem!=null) list.ScrollIntoView(list.SelectedItem);
            changing=false;
        }

        void Refresh(string id,bool reset=false)
        {
            if(reset) {
                changing=true;
                filter="All"; Input("Search").Clear(); Input("SpeciesFilter").Clear();
                changing=false;
            }
            catalog.CustomSpecies(db.Trees.Select(t=>t.Species));
            foreach(string k in new[]{"All","Planted","Planned"}) Btn(k).Tag=k==filter ? "active":"";
            string search=Input("Search").Text.Trim();
            string fruit=Input("SpeciesFilter").Text.Trim();
            var rows=db.Trees.Where(t=>(filter=="All"||t.Status==filter) && catalog.Filter(t.Species,fruit) && catalog.Matches(t,search))
                .Select(t=>new Row{ Data=t,Store=db,Icon=catalog.Icon(t.Species) });
            OrderPlantList(rows,id,(string)UI<ComboBox>("PlantSort").SelectedValue);
            Text("Count").Text=list.Items.Count.ToString();
            Text("ListEmpty").Text=db.Trees.Count==0 ? "Your trees will appear here." : "No matching trees.";
            Show("ListEmpty",list.Items.Count==0);
            Display();
        }
        void Display()
        {
            var row=list.SelectedItem as Row;
            current=row==null?null:row.Data;
            UI<ScrollViewer>("Reader").ScrollToHome();
            var found=current!=null;
            Show("Hero",found); Show("Details",found); Show("Welcome",!found);
            SelectHeader(current);
            if(!found) {
                bool empty=db.Trees.Count==0;
                Text("Greeting").Text=empty?"Welcome to My Orchard":"No matching trees";
                Text("Prompt").Text=empty?"Keep photos, planting details and notes for every tree in your orchard. Add a tree to get started.":"Try a different search or clear the filters to see all your trees.";
                Btn("Start").Content=empty?"+   Add your first tree":"Clear filters";
                return;
            }
            bool planted=current.Status=="Planted";
            Text("Status").Text=current.Status;
            Text("Status").Foreground=Art.Ink(planted?"2A653F":"8C581B");
            UI<Border>("Pill").Background=Art.Ink(planted?"DDEED6":"FAEAC7");
            UI<System.Windows.Shapes.Ellipse>("Dot").Fill=row.Dot;
            Text("Title").Text=current.Species; Text("Title").ToolTip=current.Species;
            Text("Kind").Text=current.Variety; Text("Kind").ToolTip=current.Variety;
            ShowDetails("SavedVariety",current.Species,current.Variety);
            Show("Kind",!String.IsNullOrWhiteSpace(current.Variety));
            var facts=UI<Panel>("Facts");
            facts.Children.Clear();
            Fact(facts,null,"Rootstock",current.Rootstock);
            Fact(facts,"\uE787","Planting Date",current.Date.ToString(),false);
            Fact(facts,"\uE81D","Location",current.Location);
            Text("Notes").Text=current.Notes==""?"No notes yet.":current.Notes;
            Text("Notes").Foreground=Art.Ink(current.Notes==""?"758078":"394D40");
            Gallery(false);
        }

        void Fact(Panel facts,string icon,string label,string value,bool showDash=true)
        {
            var box=new StackPanel{Margin=new Thickness(0,0,10,0)};
            var line=new StackPanel{Orientation=Orientation.Horizontal};
            if(icon==null) {
                line.Children.Add(new System.Windows.Shapes.Path{
                    Data=Geometry.Parse("M8 16 V9 C8 3 12 2 16 2 C16 7 14 9 8 9 M8 12 C3 12 1 10 1 5 C6 5 8 8 8 12"),
                    Stroke=Art.Ink("558260"),StrokeThickness=1.5,Margin=new Thickness(0,0,9,0)
                });
            } else line.Children.Add(new TextBlock{Text=icon,Style=(Style)win.Resources["Glyph"],Foreground=Art.Ink("558260")});
            line.Children.Add(new TextBlock{Text=label,Foreground=Art.Ink("637269"),FontSize=13});
            box.Children.Add(line);
            box.Children.Add(new TextBlock{Text=showDash?Value(value):value,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,7,0,0),FontWeight=FontWeights.SemiBold,FontSize=16});
            facts.Children.Add(box);
        }
        void Gallery(bool draft)
        {
            var panel=UI<WrapPanel>(draft?"DraftPhotos":"Photos");
            panel.Children.Clear();
            var files=draft?paths:current.Photos.Select(db.Photo).ToList();
            if(!draft) Text("PhotosHeading").Text="Photos"+(files.Count>0?"  ("+files.Count+")":"");
            for(int i=0;i<files.Count;i++) {
                int index=i;
                string path=files[i];
                var cell=new Grid{Width=draft?102:148,Height=draft?78:110,Margin=new Thickness(0,3,10,4)};
                var tile=new Button{Padding=new Thickness(0),ToolTip="View photo",Background=Art.Ink("F3F4EC")};
                try { tile.Background=new ImageBrush(Store.Picture(path,370)){Stretch=Stretch.UniformToFill}; }
                catch(Exception) { tile.Content="Unavailable"; }
                tile.Click+=(s,e)=>ViewPhoto(files,index);
                cell.Children.Add(tile);
                if(draft) {
                    var remove=new Button{Content="×",Width=25,Height=25,FontSize=17,MinHeight=0,Padding=new Thickness(0),ToolTip="Remove photo",VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(4)};
                    remove.Click+=(s,e)=>{ paths.RemoveAt(index); Gallery(true); };
                    cell.Children.Add(remove);
                }
                panel.Children.Add(cell);
            }
            if(draft || files.Count==0) {
                var button=new Button{Height=draft?78:103,Padding=new Thickness(12,6,12,6),Margin=new Thickness(0,3,0,4),Background=Art.Ink("F7F9F4"),BorderBrush=Art.Ink("D8E3D3")};
                if(files.Count==0) {
                    button.SetBinding(FrameworkElement.WidthProperty,new System.Windows.Data.Binding("ActualWidth"){ Source=panel });
                } else button.Width=106;
                var content=new StackPanel();
                content.Children.Add(new TextBlock{Text="\uEB9F",Style=(Style)win.Resources["Glyph"],FontSize=23,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,0,0,7)});
                content.Children.Add(new TextBlock{Text=files.Count>0?"Add more":draft?"Choose photos or drop them here":"Add the first photo of this tree",FontSize=13,HorizontalAlignment=HorizontalAlignment.Center});
                button.Content=content;
                button.Click+=(s,e)=>ChoosePhotos(!draft);
                panel.Children.Add(button);
            }
        }
        void ViewPhoto(List<string> photos,int index)
        {
            var viewer=new Window{Owner=win,Width=win.ActualWidth*.90,Height=win.ActualHeight*.9,Background=Art.Ink("182520"),WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false};
            var layout=new DockPanel();
            var tools=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(10)};
            DockPanel.SetDock(tools,Dock.Bottom); layout.Children.Add(tools);
            var pic=new Image{Stretch=Stretch.Uniform,Margin=new Thickness(6)};
            layout.Children.Add(pic); viewer.Content=layout;
            Action<int> move=delta=>{
                index=(index+delta+photos.Count)%photos.Count;
                viewer.Title="My Orchard   ·   Photo "+(index+1)+" of "+photos.Count;
                try { pic.Source=Store.Picture(photos[index],3600); }
                catch(Exception) { pic.Source=null; viewer.Title="Photo unavailable"; }
            };
            foreach(string label in new[]{"Previous","Next","Close"}) {
                if(photos.Count==1 && label!="Close") continue;
                var b=new Button{Content=label,Style=(Style)win.Resources[typeof(Button)],Margin=new Thickness(4)};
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
            var dialog=new OpenFileDialog{Title="Add photos",Multiselect=true,Filter="Photos (*.jpg, *.png, *.gif, *.bmp)|*.jpg;*.jpeg;*.png;*.gif;*.bmp"};
            if(dialog.ShowDialog(win)!=true) return;
            if(quick) Edit(current);
            if(AddFiles(dialog.FileNames) && quick) Save();
        }
        bool AddFiles(IEnumerable<string> files)
        {
            var more=files.Except(paths,StringComparer.OrdinalIgnoreCase).ToList();
            try {
                foreach(string file in more) {
                    if(!new[]{".jpg",".jpeg",".png",".gif",".bmp"}.Contains(Path.GetExtension(file).ToLowerInvariant())) throw new InvalidDataException("Choose a JPG, PNG, GIF or BMP photo.");
                    Store.Picture(file,120);
                }
                paths.AddRange(more);
                Gallery(true);
                return true;
            } catch(Exception ex) { Message("Could not add these photos.\n\n"+ex.Message,true); return false; }
        }
        void SetStatus(string status)
        {
            draftStatus=status;
            Btn("SetPlanned").Tag=status=="Planned"?"active":"";
            Btn("SetPlanted").Tag=status=="Planted"?"active":"";
        }
        void Mode(bool edit)
        {
            CloseSuggestions();
            editing=edit;
            UI<Border>("Tabs").IsEnabled=!edit;
            if(edit) SelectMap(false);
            Show("Reader",!edit); Show("Editor",edit);
            UI<Border>("Sidebar").IsEnabled=Btn("Backups").IsEnabled=Btn("New").IsEnabled=!edit;
            Text("Foot").Text=edit?"Editing tree":"Saved on this device";
            if(!edit && returnToHarvest) {
                returnToHarvest=false;
                ShowHarvest(original.Id);
            }
        }
        void UpdateSeedlingRootstock()
        {
            if(loadingPlant) return;
            var root=Input("RootInput");
            bool seedling=String.Equals(Input("VarietyInput").Text.Trim(),SuggestBox.ChanceSeedling,StringComparison.OrdinalIgnoreCase);
            if(seedling && catalog.ShowsRootstock(Input("SpeciesInput").Text)) {
                if(root.Text!=SuggestBox.ChanceSeedling) {
                    root.Text=SuggestBox.ChanceSeedling;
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
        void Edit(Tree source)
        {
            returnToHarvest=OnHarvest;
            Mode(true);
            original=source??new Tree();
            draftPoint=TreePoint(original);
            UpdatePin();
            Show("Delete",source!=null);
            Text("EditTitle").Text=source==null?"Add plant":"Edit plant";
            Btn("Save").Content=source==null?"Save tree":"Save changes";
            loadingPlant=true;
            try {
                Input("SpeciesInput").Text=original.Species;
                Input("VarietyInput").Text=original.Variety;
                UpdateRootstock();
                Input("RootInput").Text=catalog.ShowsRootstock(original.Species)?original.Rootstock:"";
                automaticSeedlingRootstock=original.AutomaticSeedlingRootstock && Input("RootInput").Text==SuggestBox.ChanceSeedling;
            } finally { loadingPlant=false; }
            SetDraftDate(original.Date);
            SetRipening(original.Ripening);
            Input("PlaceInput").Text=original.Location;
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
            string fruit=Input("SpeciesInput").Text.Trim();
            bool showRootstock=catalog.ShowsRootstock(fruit);
            // Editing a period must not reproject an unchanged geographic location.
            bool useGrid=draftPoint.HasValue && draftPoint.Value.Grid.HasValue &&
                !(original.Latitude==draftPoint.Value.Geo.Y && original.Longitude==draftPoint.Value.Geo.X);
            return new Tree { Id=original.Id,Species=fruit, Variety=Input("VarietyInput").Text.Trim(),
                Rootstock=showRootstock?Input("RootInput").Text.Trim():"",
                AutomaticSeedlingRootstock=showRootstock && automaticSeedlingRootstock,
                Date=draftDate,Ripening=draftRipening,Location=Input("PlaceInput").Text.Trim(),
                E=useGrid?(double?)draftPoint.Value.Grid.Value.X:null,
                N=useGrid?(double?)draftPoint.Value.Grid.Value.Y:null,
                Latitude=draftPoint.HasValue && !useGrid?(double?)draftPoint.Value.Geo.Y:null,
                Longitude=draftPoint.HasValue && !useGrid?(double?)draftPoint.Value.Geo.X:null,
                Notes=Input("NotesInput").Text.Trim(),Status=draftStatus };
        }
        bool MayDiscard()
        {
            Tree t=Draft();
            if(t.Species==original.Species && t.Variety==original.Variety && t.Date.Equals(original.Date) && Nullable.Equals(t.Ripening,original.Ripening) &&
                (!catalog.ShowsRootstock(t.Species) || (t.Rootstock==original.Rootstock &&
                    t.AutomaticSeedlingRootstock==original.AutomaticSeedlingRootstock)) &&
                t.Location==original.Location && t.E==original.E && t.N==original.N &&
                t.Latitude==original.Latitude && t.Longitude==original.Longitude && t.Status==original.Status && t.Notes==original.Notes && paths.SequenceEqual(original.Photos.Select(db.Photo))) return true;
            return Ask("Discard unsaved changes?");
        }
        void Cancel() { if(MayDiscard()) Mode(false); }
        void Delete()
        {
            if(!Ask("Delete "+original.Title+" and its photos from this orchard?")) return;
            try {
                db.Save(db.Trees.Where(t=>t.Id!=original.Id).ToList());
                Mode(false); Refresh(null);
            } catch(Exception e) { Message("Could not delete the tree.\n\n"+e.Message,true); }
        }
        void Busy(bool value)
        {
            CloseSuggestions();
            busy=value;
            UI<Grid>("Workspace").IsEnabled=!value && !UI<Grid>("Overlay").IsVisible;
            UI<Grid>("Overlay").IsEnabled=!value;
            Mouse.OverrideCursor=value?Cursors.Wait:null;
            win.Title=value?"My Orchard   ·   Working...":"My Orchard";
        }
        async void Save()
        {
            if(busy) return;
            Tree t=Draft();
            if(t.Species.Length==0) { Message("Enter the fruit species.",true); Input("SpeciesInput").Focus(); return; }
            Busy(true);
            try {
                await Task.Run(()=>db.Upsert(t,paths));
                Mode(false);
                if(OnHarvest) Refresh(current==null?null:current.Id);
                else Refresh(t.Id,(filter!="All" && filter!=t.Status) || !catalog.Filter(t.Species,Input("SpeciesFilter").Text.Trim()) || !catalog.Matches(t,Input("Search").Text));
            } catch(Exception e) { Message("Could not save this tree.\n\n"+e.Message,true); }
            finally { Busy(false); }
        }

        void BackupPanel(bool show)
        {
            Show("Overlay",show); UI<Grid>("Workspace").IsEnabled=!show;
            if(show) Btn("Export").Focus(); else Btn("Backups").Focus();
        }
        async void Export()
        {
            var picker=new SaveFileDialog{Title="Export backup",Filter="My Orchard backup (*.zip)|*.zip",DefaultExt=".zip",FileName="My Orchard "+DateTime.Now.ToString("yyyy-MM-dd")+".zip"};
            if(picker.ShowDialog(win)!=true) return;
            Busy(true);
            try {
                string file=picker.FileName;
                await Task.Run(()=>db.Export(file));
                BackupPanel(false); Message("Backup exported to\n"+file);
            } catch(Exception e) { Message("Could not export a backup.\n\n"+e.Message,true); }
            finally { Busy(false); }
        }
        async void Restore()
        {
            var picker=new OpenFileDialog{Title="Restore backup",Filter="My Orchard backup (*.zip)|*.zip"};
            if(picker.ShowDialog(win)!=true || !Ask("Replace all current trees and photos with the contents of "+picker.SafeFileName+"?\n\nA copy of your current orchard will be kept in the Data folder.")) return;
            Busy(true);
            try {
                string file=picker.FileName;
                string copy=await Task.Run(()=>db.Restore(file));
                SelectMap(false); BackupPanel(false); Refresh(null,true);
                Message("Backup restored. Trees in this orchard: "+db.Trees.Count+(copy==null?"":"\n\nPrevious orchard saved to\n"+copy));
            } catch(Exception e) { Message("Could not restore this backup.\n\n"+e.Message,true); }
            finally { Busy(false); }
        }

#if !TEST
        [STAThread] public static void Main()
        {
            try {
                var application=new Application();
                using(var store=new Store(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Data"))) {
                    if(store.NeedsRecovery) {
                        if(MessageBox.Show("The local tree file could not be read. Restore from a My Orchard backup? The unreadable file will be kept in the Data folder.",
                            "My Orchard",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
                        var picker=new OpenFileDialog{Title="Restore backup",Filter="My Orchard backup (*.zip)|*.zip"};
                        if(picker.ShowDialog()!=true) return;
                        store.Restore(picker.FileName);
                    }
                    var app=new App(store);
                    application.Run(app.win);
                }
            } catch(Exception ex) {
                MessageBox.Show("Could not open My Orchard.\n\n"+ex.GetBaseException().Message,"My Orchard",MessageBoxButton.OK,MessageBoxImage.Error);
            }
        }
#endif
    }
}

