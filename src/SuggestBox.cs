using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Data;

namespace Orchard
{
    // Keep the normal editable field. Browsing suggestions never replaces typed text
    // until the user accepts a row with a click, Enter or Tab.
    sealed class SuggestBox
    {
        internal const string ChanceSeedling="Chance seedling";
        static readonly Suggestion seedling=new Suggestion(ChanceSeedling){Category="No named variety"};
        static readonly Suggestion allSpecies=new Suggestion("All fruit species"){Category="All plants"};
        readonly TextBox field,species;
        readonly Button arrow;
        internal void Translate()
        {
            arrow.ToolTip=Lang.T("Browse suggestions (Alt+Down)");
            System.Windows.Automation.AutomationProperties.SetName(arrow,Lang.T(kind=="S"?"Browse species":kind=="V"?"Browse varieties":"Browse rootstocks"));
        }
        readonly string kind;
        readonly Catalog catalog;
        readonly Store store;
        readonly Popup popup=new Popup{Placement=PlacementMode.Bottom,AllowsTransparency=true,StaysOpen=true,VerticalOffset=3};
        readonly ListBox menu=new ListBox{MaxHeight=237,BorderThickness=new Thickness(0),Focusable=false,HorizontalContentAlignment=HorizontalAlignment.Stretch};
        readonly TextBlock hint=new TextBlock{FontSize=12,Margin=new Thickness(9,7,9,7),TextWrapping=TextWrapping.Wrap};
        bool ignore;
        string query;
        readonly Func<string,bool> confirm;
        public bool Visible {get{return popup.IsOpen;}}
        public void Close() {popup.IsOpen=false;}
        public SuggestBox(Palette theme,Window win,TextBox input,TextBox fruit,string type,Store data,Func<string,bool> ask)
        {
            field=input; species=fruit; kind=type; store=data; catalog=data.Catalog; confirm=ask;
            var parent=(Panel)input.Parent;
            int index=parent.Children.IndexOf(input);
            parent.Children.RemoveAt(index);
            var container=new Grid();
            parent.Children.Insert(index,container);
            input.Padding=new Thickness(11,8,input.Name=="SpeciesFilter"?62:35,8);
            container.Children.Add(input);
            arrow=new Button{Focusable=false,HorizontalAlignment=HorizontalAlignment.Right,Width=31,MinHeight=22,
                Margin=new Thickness(0,4,4,4),BorderThickness=new Thickness(0),Padding=new Thickness(0),Background=Brushes.Transparent,
                Content=new TextBlock{FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),Text="\uE70D",FontSize=13},
                ToolTip="Browse suggestions (Alt+Down)"};
            Translate();
            container.Children.Add(arrow);
            var body=new DockPanel();
            DockPanel.SetDock(hint,Dock.Bottom); body.Children.Add(hint); body.Children.Add(menu);
            var frame=new Border{Child=body,Background=theme["Paper"],BorderBrush=theme["PopupEdge"],BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Padding=new Thickness(4)};
            frame.Resources.MergedDictionaries.Add(theme.Resources);
            menu.Background=Brushes.Transparent;
            hint.Foreground=theme["ChoiceHint"];
            popup.Child=frame; popup.PlacementTarget=input;
            bool speciesPicker=input.Name=="SpeciesInput";
            menu.ItemTemplate=(DataTemplate)win.Resources[speciesPicker?"SpeciesChoice":"Choice"];
            if(kind=="S") {
                menu.GroupStyle.Add(new GroupStyle{HeaderTemplate=(DataTemplate)win.Resources["FruitHeading"]});
                menu.MaxHeight=320;
            }
            menu.ItemContainerStyle=(Style)win.Resources[speciesPicker?"SpeciesChoiceItem":"ChoiceItem"];
            ScrollViewer.SetHorizontalScrollBarVisibility(menu,ScrollBarVisibility.Disabled);
            ScrollViewer.SetVerticalScrollBarVisibility(menu,ScrollBarVisibility.Auto);
            VirtualizingStackPanel.SetIsVirtualizing(menu,true);
            VirtualizingStackPanel.SetVirtualizationMode(menu,VirtualizationMode.Recycling);
            menu.PreviewMouseLeftButtonDown+=(s,e)=>{
                var item=ItemsControl.ContainerFromElement(menu,e.OriginalSource as DependencyObject) as ListBoxItem;
                if(item==null) return;
                // Let the trash button receive its click without accepting the row.
                for(var node=e.OriginalSource as Visual;node!=null && node!=item;node=VisualTreeHelper.GetParent(node) as Visual)
                    if(node is Button) return;
                e.Handled=true;
                Accept((Suggestion)item.DataContext);
            };
            menu.AddHandler(Button.ClickEvent,new RoutedEventHandler((s,e)=>{
                var button=e.OriginalSource as Button;
                if(button==null) return;
                e.Handled=true;
                Remove(button.DataContext as Suggestion);
            }));
            arrow.Click+=(s,e)=>{
                if(Visible) { Close(); return; }
                input.Focus(); input.SelectAll(); Open("");
            };
            input.TextChanged+=(s,e)=>{ if(!ignore && input.IsKeyboardFocused && input.IsVisible && input.IsEnabled) Open(input.Text); };
            input.LostKeyboardFocus+=(s,e)=>Close();
            input.IsVisibleChanged+=(s,e)=>{ if(!input.IsVisible) Close(); };
            input.PreviewKeyDown+=(s,e)=>{
                var key=e.Key==Key.System?e.SystemKey:e.Key;
                if(Visible && key==Key.Delete && Keyboard.Modifiers==ModifierKeys.Shift && menu.SelectedItem!=null) {
                    e.Handled=true;
                    Remove(menu.SelectedItem as Suggestion);
                } else if(key==Key.Down || key==Key.Up) {
                    e.Handled=true;
                    if(!Visible || Keyboard.Modifiers==ModifierKeys.Alt) Open(Keyboard.Modifiers==ModifierKeys.Alt?"":input.Text);
                    if(menu.Items.Count==0) return;
                    int i=menu.SelectedIndex;
                    menu.SelectedIndex=key==Key.Down?Math.Min(i+1,menu.Items.Count-1):(i<=0?menu.Items.Count-1:i-1);
                    menu.ScrollIntoView(menu.SelectedItem);
                } else if(Visible && (key==Key.Enter || key==Key.Tab)) {
                    var item=menu.SelectedItem as Suggestion;
                    if(item==null && key==Key.Enter && menu.Items.Count>0) item=(Suggestion)menu.Items[0];
                    if(item!=null) Accept(item); else Close();
                    e.Handled=key==Key.Enter;
                }
            };
            win.PreviewMouseDown+=(s,e)=>{ if(Visible && !container.IsMouseOver) Close(); };
            win.Deactivated+=(s,e)=>Close();
            win.LocationChanged+=(s,e)=>Close();
            win.SizeChanged+=(s,e)=>Close();
            win.Closed+=(s,e)=>Close();
        }
        void Remove(Suggestion choice)
        {
            if(choice==null || !choice.CanRemove || field.Name=="SpeciesFilter") return;
            string search=query;
            Close();
            if(confirm(String.Format(Lang.T("Remove “{0}” from suggestions? Saved plants will not change."),choice.Name))) {
                try { store.RemoveSuggestion(choice); }
                catch(Exception ex) {
                    MessageBox.Show(Window.GetWindow(field),Lang.T("Could not remove the suggestion.")+"\n\n"+ex.Message,
                        "My Garden Planner",MessageBoxButton.OK,MessageBoxImage.Warning);
                }
            }
            if(field.IsVisible && field.IsEnabled) {
                field.Focus();
                Open(search);
            }
        }
        internal void Accept(Suggestion choice)
        {
            ignore=true;
            try { Close(); field.Text=choice==allSpecies?"":choice.DisplayName; field.Focus(); field.CaretIndex=field.Text.Length; }
            finally { ignore=false; }
        }
        internal List<Suggestion> Suggestions(string text)
        {
            if(field.Name=="SpeciesFilter") {
                var options=catalog.OrchardSpecies(text);
                if(String.IsNullOrWhiteSpace(text)) options.Insert(0,allSpecies);
                return options;
            }
            if(kind=="R" && !catalog.ShowsRootstock(species.Text)) return new List<Suggestion>();
            var results=catalog.Search(species.Text,kind,text,store.UserOptions);
            if(kind=="V") {
                int rank=seedling.Rank(Catalog.Fold(text));
                if(rank==0) results.Insert(0,seedling);
                else if(rank<99) results.Add(seedling);
            }
            return results;
        }
        void Open(string text)
        {
            query=text;
            var results=Suggestions(text);
            if(kind=="S" && field.Name!="SpeciesFilter" && String.IsNullOrWhiteSpace(text)) {
                var grouped=new ListCollectionView(results);
                grouped.GroupDescriptions.Add(new PropertyGroupDescription("DisplayCategory"));
                menu.ItemsSource=grouped;
            } else menu.ItemsSource=results;
            menu.SelectedIndex=-1;
            menu.Visibility=results.Count>0?Visibility.Visible:Visibility.Collapsed;
            hint.Text=results.Count==0 ? (field.Name=="SpeciesFilter"?Lang.T("No matching species."):kind!="S" && !catalog.Known(species.Text)?Lang.T("Select a listed species for suggestions, or type your own value."):Lang.T("No matches. You can keep your own text."))
                :Lang.Count(results.Count,"result","results","zadetek","zadetka","zadetki","zadetkov")+Lang.T("   ·   ↑ ↓  Browse    Enter  Select    Esc  Close");
            popup.Width=Math.Max(325,field.ActualWidth);
            popup.IsOpen=true;
            if(results.Count>0) {
                if(kind=="S" && String.IsNullOrWhiteSpace(text)) menu.UpdateLayout();
                menu.ScrollIntoView(results[0]);
            }
        }
    }

    sealed partial class App
    {
        Catalog catalog { get { return db.Catalog; } }
        readonly List<SuggestBox> boxes=new List<SuggestBox>();
        bool CloseSuggestions()
        {
            bool open=false;
            foreach(var box in boxes) {open|=box.Visible;box.Close();}
            return open;
        }
        void SetupCatalog()
        {
            var fruit=Input("SpeciesInput");
            boxes.Add(new SuggestBox(theme,win,Input("SpeciesFilter"),fruit,"S",db,Ask));
            boxes.Add(new SuggestBox(theme,win,fruit,fruit,"S",db,Ask));
            boxes.Add(new SuggestBox(theme,win,Input("VarietyInput"),fruit,"V",db,Ask));
            boxes.Add(new SuggestBox(theme,win,Input("RootInput"),fruit,"R",db,Ask));
            UI<ScrollViewer>("EditScroll").ScrollChanged+=(s,e)=>{if(e.VerticalChange!=0) CloseSuggestions();};
            Click("References",()=>References(true));
            Click("CloseLibrary",()=>References(false));
            Click("Open2022",()=>OpenPDF(2022));
            Click("Open2026",()=>OpenPDF(2026));
            Click("Open1923",()=>OpenPDF(1923));
            foreach(int edition in Library.Earlier) {
                int year=edition;
                Click("Open"+year,()=>OpenPDF(year));
            }
            if(catalog.UsingFallback) win.Loaded+=(s,e)=>Message(Lang.T("The local catalog could not be read. The built-in catalog is in use."),true);
        }
        void References(bool show)
        {
            CloseSuggestions();
            Show("LibraryPanel",show);
            UI<Grid>("Workspace").IsEnabled=!show;
            if(show) UI<Grid>("LibraryPanel").Focus();
            else Btn("References").Focus();
        }
    }
}
