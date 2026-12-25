using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Orchard
{
    // Only the four components are serialized. A leap year supplies a stable
    // calendar for annual ranges, including 29 February, regardless of today.
    public struct RipeningPeriod
    {
        public int StartMonth, StartDay, EndMonth, EndDay;
        internal const int Days=366;
        internal static int MonthLength(int month) { return DateTime.DaysInMonth(2000,month); }
        internal static int Index(int month,int day) { return new DateTime(2000,month,day).DayOfYear-1; }
        internal int Start { get { return Index(StartMonth,StartDay); } }
        internal int End { get { return Index(EndMonth,EndDay); } }
        internal int Length { get { return (End-Start+Days)%Days+1; } }
        internal bool IsValid {
            get {
                return StartMonth>=1 && StartMonth<=12 && StartDay>=1 && StartDay<=MonthLength(StartMonth) &&
                    EndMonth>=1 && EndMonth<=12 && EndDay>=1 && EndDay<=MonthLength(EndMonth);
            }
        }
        internal static RipeningPeriod Week(int month,int day)
        {
            var end=new DateTime(2000,1,1).AddDays((Index(month,day)+6)%Days);
            return new RipeningPeriod {StartMonth=month,StartDay=day,EndMonth=end.Month,EndDay=end.Day};
        }
        internal bool Contains(int index) { return (index-Start+Days)%Days<Length; }
        internal string First { get { return Lang.Day(StartDay)+PlantingDate.MonthName(StartMonth); } }
        internal string Last { get { return Lang.Day(EndDay)+PlantingDate.MonthName(EndMonth); } }
        public override string ToString()
        {
            return StartMonth==EndMonth && StartDay<=EndDay ? StartDay+(Lang.Translated?".–":"–")+Last : First+" – "+Last;
        }
    }

    internal sealed partial class Catalog
    {
        internal string HarvestVarietyKey(Tree tree)
        {
            string name=tree.Variety.Trim();
            if(name.Length==0 || String.Equals(name,SuggestBox.ChanceSeedling,StringComparison.OrdinalIgnoreCase))
                return null;
            // Accept only exact names and confirmed, unambiguous aliases.
            return HarvestSpeciesKey(tree.Species)+"\u001f"+(VarietyKey(tree.Species,name,key=>true) ?? "custom:"+name);
        }

        internal string HarvestSpeciesKey(string fruit)
        {
            string name,id;
            return species.TryGetValue(Fold(fruit),out name) && speciesIds.TryGetValue(name,out id)
                ? "id:"+id : "name:"+SpeciesSortName(fruit);
        }
    }

    // The full range is for the date column only. Draw actual coverage by day.
    sealed class HarvestGroup
    {
        public readonly string Species;
        public readonly Tree[] Plants;
        public readonly RipeningPeriod Range;
        public readonly bool[] Active=new bool[RipeningPeriod.Days];
        public readonly bool[] Planted=new bool[RipeningPeriod.Days];
        public readonly bool[] Planned=new bool[RipeningPeriod.Days];
        public readonly bool[] Overlap=new bool[RipeningPeriod.Days];
        public readonly string CountLabel;

        public HarvestGroup(Catalog catalog,string species,IEnumerable<Tree> plants)
        {
            Species=species;
            Plants=plants.ToArray();
            var varieties=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var firstVariety=new string[RipeningPeriod.Days];
            bool wraps=false;
            foreach(var tree in Plants) {
                var period=tree.Ripening.Value;
                var statusDays=tree.Status=="Planned"?Planned:Planted;
                string variety=catalog.HarvestVarietyKey(tree);
                if(variety!=null) varieties.Add(variety);
                int start=period.Start, length=period.Length;
                wraps|=period.End<start;
                for(int i=0;i<length;i++) {
                    int day=(start+i)%Active.Length;
                    statusDays[day]=true;
                    Active[day]=true;
                    if(variety==null) continue;
                    if(firstVariety[day]==null) firstVariety[day]=variety;
                    else if(!String.Equals(firstVariety[day],variety,StringComparison.OrdinalIgnoreCase))
                        Overlap[day]=true;
                }
            }
            CountLabel=varieties.Count==Plants.Length?Lang.Count(Plants.Length,"variety","varieties","sorta","sorti","sorte","sort"):Lang.Plants(Plants.Length);
            int first=Array.IndexOf(Active,true),last=Array.LastIndexOf(Active,true);
            // A December–January period covers both edges of the calendar.
            // Cut the annual cycle in the longest empty gap, not at New Year.
            if(wraps) {
                int gap=0,longest=0;
                for(int i=0;i<Active.Length;i++) {
                    if(!Active[i]) { gap++; continue; }
                    if(gap>longest) { longest=gap; first=i; last=i-gap-1; }
                    gap=0;
                }
            }
            var jan=new DateTime(2000,1,1);
            var from=jan.AddDays(first);
            var to=jan.AddDays(last);
            Range=new RipeningPeriod{StartMonth=from.Month,StartDay=from.Day,EndMonth=to.Month,EndDay=to.Day};
        }

        public string Hint(int day)
        {
            if(!Active[day]) return "";
            var date=new DateTime(2000,1,1).AddDays(day);
            var text=Species+" · "+Lang.Date(date)+
                (Overlap[day]?Lang.T(" · Overlapping varieties"):"");
            return text+"\n"+String.Join("\n",Plants.Where(t=>t.Ripening.Value.Contains(day)).Select(t=>
                (String.IsNullOrWhiteSpace(t.Variety)?Lang.Fruit(t.Species):Lang.Variety(t.Variety))+" · "+t.Ripening.Value.ToString()));
        }
    }

    sealed partial class App
    {
        RipeningPeriod? draftRipening, pendingRipening;
        int calendarMonth;
        const int MaxRipeningDays=100;
        bool choosingEnd, returnToHarvest, ripeningSwapped;
        bool RipeningTooLong { get { return pendingRipening.HasValue && pendingRipening.Value.Length>MaxRipeningDays; } }

        HarvestMode harvestMode;
        int? pinnedDay;
        bool tableDayLocked;
        bool TableDayPinned { get { return tableDayLocked && inspectedHarvest!=null; } }
        HarvestGroup inspectedHarvest;
        HarvestTimeline harvestScale;
        int selectedDay,restingDay;

        // One scale spans the entire plot, including gaps and expanded groups.
        // Leave row hit testing alone so the existing band tooltips keep working.
        void SetupHarvestCursor()
        {
            var plot=UI<Grid>("HarvestPlot");
            plot.SizeChanged+=(s,e)=>PositionHarvestMarker();
            UI<ScrollViewer>("HarvestPage").ScrollChanged+=(s,e)=>PositionHarvestMarker();
            plot.PreviewMouseMove+=(s,e)=>InspectPosition(e.GetPosition(plot),false);
            plot.MouseLeave+=(s,e)=>InspectDay(restingDay,false);
            plot.PreviewMouseLeftButtonDown+=(s,e)=>{
                if(!InspectPosition(e.GetPosition(plot),true)) return;
                plot.Focus();
                e.Handled=true;
            };
            // Group toggles already handle QueryCursor with a hand. Override it only on the date tracks.
            plot.AddHandler(Mouse.QueryCursorEvent,new QueryCursorEventHandler((s,e)=>{
                if(DayInPlot(e.GetPosition(plot))<0) return;
                e.Cursor=Cursors.Cross;
                e.Handled=true;
            }),true);
            plot.KeyDown+=(s,e)=>{
                if(!plot.IsKeyboardFocused || (e.Key!=Key.Left && e.Key!=Key.Right)) return;
                InspectDay((selectedDay+(e.Key==Key.Right?1:-1)+RipeningPeriod.Days)%RipeningPeriod.Days,true);
                e.Handled=true;
            };
        }

        int DayInPlot(Point point)
        {
            var plot=UI<Grid>("HarvestPlot");
            if(harvestScale==null || harvestScale.ActualWidth<=0 || point.Y>=plot.ActualHeight) return -1;
            var p=plot.TranslatePoint(point,harvestScale);
            return p.Y<harvestScale.ActualHeight || p.X<0 || p.X>=harvestScale.ActualWidth ? -1 : harvestScale.DayAt(p.X);
        }

        bool InspectPosition(Point point,bool pin)
        {
            int day=DayInPlot(point);
            if(pin && day<0) return false;
            if(TableDayPinned) {
                if(!pin) return day>=0;
                if(day==pinnedDay) {
                    ReleaseTableDay();
                    return true;
                }
            }
            InspectDay(day<0?restingDay:day,pin);
            return day>=0;
        }

        void ReleaseTableDay()
        {
            // Keep the last day as the default when leaving the timeline.
            tableDayLocked=false;
            Show("HarvestPin",false);
            SaveHarvestView();
        }

        void InspectDay(int day,bool pin)
        {
            if(inspectedHarvest==null) return;
            if(selectedDay!=day) {
                selectedDay=day;
                PositionHarvestMarker();
                ShowRipeningPlants(inspectedHarvest,day);
            }
            if(pin && (day!=pinnedDay || !tableDayLocked)) {
                tableDayLocked=true;
                Show("HarvestPin",true);
                pinnedDay=restingDay=day;
                SaveHarvestView();
            }
        }

        void PositionHarvestMarker()
        {
            if(harvestScale==null || harvestScale.ActualWidth<=0) return;
            var marker=UI<Grid>("HarvestMarker");
            var plot=UI<Grid>("HarvestPlot");
            var origin=harvestScale.TranslatePoint(new Point(0,harvestScale.ActualHeight),plot);
            double x=origin.X+(selectedDay+.5)*harvestScale.ActualWidth/RipeningPeriod.Days;
            marker.Margin=new Thickness(0,origin.Y,0,0);
            marker.RenderTransform=new TranslateTransform(x-marker.Width/2,0);

            // A long table can put the regular date readout below the viewport.
            var page=UI<ScrollViewer>("HarvestPage");
            double bottom=page.TranslatePoint(new Point(0,page.ViewportHeight),plot).Y;
            bool clipped=bottom>origin.Y+36 && bottom<plot.ActualHeight+34;
            Show("HarvestEdgeDate",clipped);
            if(clipped) {
                var badge=UI<Border>("HarvestEdgeDate");
                Canvas.SetLeft(badge,Math.Max(0,Math.Min(plot.ActualWidth-badge.Width,x-badge.Width/2)));
                Canvas.SetTop(badge,Math.Min(bottom,plot.ActualHeight)-34);
            }
        }

        bool IncludePlanned { get { return UI<CheckBox>("ShowPlannedHarvest").IsChecked==true; } }

        void SaveHarvestView()
        {
            db.SaveHarvestView(harvestMode,expandedSpecies,pinnedDay,tableDayLocked,!IncludePlanned);
        }

        void ChangeHarvestMode(HarvestMode mode)
        {
            if(mode==harvestMode) return;
            harvestMode=mode;
            SaveHarvestView();
            RenderHarvest();
        }

        void SetupHarvest()
        {
            SetupHarvestCursor();
            Click("HarvestTab",()=>ShowHarvest());
            var view=db.LoadHarvestView();
            harvestMode=view.SelectedMode;
            if(view.PinnedDay>=0 && view.PinnedDay<RipeningPeriod.Days) pinnedDay=view.PinnedDay;
            tableDayLocked=pinnedDay.HasValue && view.TableDayLocked;
            expandedSpecies.UnionWith(view.Expanded);
            var planned=UI<CheckBox>("ShowPlannedHarvest");
            planned.IsChecked=!view.HidePlanned;
            RoutedEventHandler filterChanged=(s,e)=>{ SaveHarvestView(); RenderHarvest(); };
            planned.Checked+=filterChanged;
            planned.Unchecked+=filterChanged;
            Click("IndividualHarvest",()=>ChangeHarvestMode(HarvestMode.Individual));
            Click("GroupHarvest",()=>ChangeHarvestMode(HarvestMode.Species));
            Click("AllHarvest",()=>ChangeHarvestMode(HarvestMode.Everything));
            Click("PickRipening",OpenRipening);
            Click("RipenCancel",()=>CloseRipening(false));
            Click("RipenConfirm",()=>CloseRipening(true));
            Click("RipenClear",()=>{ pendingRipening=null; CloseRipening(true); });
            Click("RipenStart",()=>{ choosingEnd=false; RenderRipening(pendingRipening.HasValue?pendingRipening.Value.StartMonth:calendarMonth); });
            Click("RipenEnd",()=>{ choosingEnd=true; RenderRipening(pendingRipening.Value.EndMonth); });
            Click("RipenPrev",()=>RenderRipening(calendarMonth==1?12:calendarMonth-1));
            Click("RipenNext",()=>RenderRipening(calendarMonth%12+1));
            for(int i=1;i<=12;i++) {
                int month=i;
                var cell=DateButton(PlantingDate.MonthName(month));
                cell.Click+=(s,e)=>RenderRipening(month);
                UI<UniformGrid>("RipenMonths").Children.Add(cell);
            }
        }

        bool DraftIsMalePollinator()
        {
            return catalog.IsMalePollinator(Input("SpeciesInput").Text,Input("VarietyInput").Text);
        }

        void UpdateRipeningRole()
        {
            bool male=DraftIsMalePollinator();
            var field=Btn("PickRipening");
            field.Content=male?Lang.T("Pollinator"):draftRipening.ToString();
            field.IsEnabled=!male;
            field.ToolTip=male?Lang.T("Male pollinators do not produce fruit."):
                Lang.T("Choose a start day and an optional later end day");
        }

        void SetRipening(RipeningPeriod? period)
        {
            draftRipening=period;
            UpdateRipeningRole();
        }

        void OpenRipening()
        {
            if(DraftIsMalePollinator()) return;
            CloseSuggestions();
            pendingRipening=draftRipening;
            ripeningSwapped=false;
            choosingEnd=pendingRipening.HasValue;
            RenderRipening(pendingRipening.HasValue?pendingRipening.Value.StartMonth:DateTime.Today.Month);
            UI<Grid>("Workspace").IsEnabled=false;
            Show("RipeningPanel",true);
            Btn(choosingEnd?"RipenEnd":"RipenStart").Focus();
        }

        void CloseRipening(bool accept)
        {
            if(accept && RipeningTooLong) return;
            if(accept && !DraftIsMalePollinator()) SetRipening(pendingRipening);
            Show("RipeningPanel",false);
            UI<Grid>("Workspace").IsEnabled=true;
            Btn("PickRipening").Focus();
        }

        void PickRipeningDay(int month,int day)
        {
            if(!choosingEnd) {
                ripeningSwapped=false;
                pendingRipening=RipeningPeriod.Week(month,day);
                choosingEnd=true;
                calendarMonth=month;
            } else {
                var range=pendingRipening.Value;
                range.EndMonth=month;
                range.EndDay=day;
                if(!range.IsValid) return;
                // Reverse only on an explicit end selection, never on redraw or load.
                ripeningSwapped=range.Length>MaxRipeningDays;
                if(ripeningSwapped) {
                    range=new RipeningPeriod { StartMonth=month, StartDay=day,
                        EndMonth=range.StartMonth, EndDay=range.StartDay };
                    calendarMonth=month;
                }
                pendingRipening=range;
            }
            RenderRipening(calendarMonth);
        }

        void RenderRipening(int month)
        {
            calendarMonth=month;
            var range=pendingRipening.GetValueOrDefault();
            bool selected=pendingRipening.HasValue;
            Btn("RipenStart").Content=Lang.T("Start    ")+(selected?range.First:"—");
            Btn("RipenEnd").Content=Lang.T("End    ")+(selected?range.Last:"—");
            Btn("RipenStart").Tag=choosingEnd?null:"active";
            Btn("RipenEnd").Tag=choosingEnd?"active":null;
            Btn("RipenEnd").IsEnabled=Btn("RipenClear").IsEnabled=selected;
            Btn("RipenConfirm").IsEnabled=selected && !RipeningTooLong;
            Text("RipenLength").Text=selected?Lang.Days(range.Length)+(range.End<range.Start?Lang.T("  ·  Next year"):""):"";
            var hint=Text("RipenHint");
            hint.SetResourceReference(TextBlock.ForegroundProperty,RipeningTooLong?"Danger":choosingEnd && ripeningSwapped?"Green":"Muted");
            if(RipeningTooLong)
                hint.Text=Lang.T("Maximum ")+MaxRipeningDays+Lang.T(" days. Choose a closer end date or select Start to begin again.");
            else if(!choosingEnd)
                hint.Text=Lang.T("Choose the first day. The next six days will be included automatically.");
            else
                hint.Text=ripeningSwapped?Lang.T("Start and end dates swapped."):Lang.T("Choose a later end date to extend the range, or select Start to begin again.");
            var months=UI<UniformGrid>("RipenMonths");
            for(int i=0;i<12;i++) ((Button)months.Children[i]).Tag=i+1==month?"active":null;
            DrawMonth("First",month==1?12:month-1);
            DrawMonth("Second",month);
            DrawMonth("Third",month%12+1);
        }

        void DrawMonth(string key,int month)
        {
            Text(key+"Month").Text=Lang.Culture.DateTimeFormat.GetMonthName(month);
            var grid=UI<UniformGrid>(key+"Days");
            grid.Children.Clear();
            for(int i=1;i<=RipeningPeriod.MonthLength(month);i++) {
                int day=i;
                int index=RipeningPeriod.Index(month,day);
                var cell=DateButton(day.ToString(CultureInfo.InvariantCulture));
                System.Windows.Automation.AutomationProperties.SetName(cell,Lang.Day(day)+PlantingDate.MonthName(month));
                if(pendingRipening.HasValue) {
                    var range=pendingRipening.Value;
                    if(index==range.Start || index==range.End) cell.Tag="active";
                    else if(range.Contains(index)) cell.Background=theme["DateRange"];
                    if(choosingEnd && (index-range.Start+RipeningPeriod.Days)%RipeningPeriod.Days<6)
                        cell.IsHitTestVisible=cell.Focusable=false;
                }
                cell.Click+=(s,e)=>PickRipeningDay(month,day);
                grid.Children.Add(cell);
            }
        }

        bool OnHarvest { get { return UI<ScrollViewer>("HarvestPage").Visibility==Visibility.Visible; } }

        void ShowHarvest(string revealId=null)
        {
            CloseSuggestions();
            SelectMap(false);
            Show("TreePage",false);
            Btn("TreesTab").Tag=null;
            Btn("HarvestTab").Tag="active";
            Show("HarvestPage",true);
            RenderHarvest(revealId);
        }

        void RenderHarvest(string revealId=null)
        {
            bool grouped=harvestMode==HarvestMode.Species, combined=harvestMode==HarvestMode.Everything;
            Btn("IndividualHarvest").Tag=harvestMode==HarvestMode.Individual?"active":null;
            Btn("GroupHarvest").Tag=grouped?"active":null;
            Btn("AllHarvest").Tag=combined?"active":null;
            var names=StringComparer.CurrentCultureIgnoreCase;
            bool includePlanned=IncludePlanned;
            Show("HarvestPlannedSwatch",includePlanned);
            Show("HarvestPlannedLabel",includePlanned);
            var eligible=db.ActivePlants.Where(t=>!catalog.IsMalePollinator(t)).ToList();
            var all=eligible.Where(t=>includePlanned || t.Status=="Planted")
                .OrderBy(t=>t.Ripening.HasValue?t.Ripening.Value.Start:Int32.MaxValue)
                .ThenBy(t=>catalog.SpeciesSortName(t.Species),names).ThenBy(t=>t.Variety,names)
                .ThenBy(t=>t.Location,names).ToList();
            var dated=UI<StackPanel>("HarvestRows");
            var missing=UI<StackPanel>("UndatedRows");
            harvestScale=null;
            inspectedHarvest=null;
            dated.Children.Clear();
            missing.Children.Clear();
            var withDates=all.Where(t=>t.Ripening.HasValue).ToList();
            bool hasDates=withDates.Count>0;
            Show("HarvestSummary",combined && hasDates);
            Show("HarvestPinHint",hasDates);
            Show("HarvestMarker",hasDates);
            Show("HarvestEdgeDate",false);
            Show("HarvestFooter",hasDates);
            var plot=UI<Grid>("HarvestPlot");
            plot.Focusable=hasDates;
            System.Windows.Automation.AutomationProperties.SetName(plot,Lang.T("Inspect ripening by day"));
            UI<StackPanel>("SummaryTimeline").Children.Clear();
            UI<WrapPanel>("SummaryPlants").Children.Clear();
            if(!combined) dated.Children.Add(HarvestRow(null,true));
            if(hasDates) {
                inspectedHarvest=new HarvestGroup(catalog,Lang.T("All plants"),withDates);
                harvestScale=combined?RenderSummary(inspectedHarvest):
                    ((Grid)dated.Children[0]).Children.OfType<HarvestTimeline>().Single();
                harvestScale.SizeChanged+=(s,e)=>PositionHarvestMarker();
                var today=DateTime.Today;
                int first=RipeningPeriod.Index(today.Month,today.Day);
                if(!inspectedHarvest.Active[first]) first=Array.IndexOf(inspectedHarvest.Overlap,true);
                restingDay=pinnedDay ?? (first<0?inspectedHarvest.Range.Start:first);
                selectedDay=-1;
                InspectDay(restingDay,false);
            }
            Show("HarvestPin",TableDayPinned);
            if(grouped) {
                var groups=withDates.GroupBy(t=>catalog.SpeciesSortName(t.Species),StringComparer.OrdinalIgnoreCase)
                    .Select(g=>new HarvestGroup(catalog,g.Key,g)).OrderBy(g=>g.Range.Start).ThenBy(g=>g.Species,names);
                foreach(var group in groups) AddHarvestGroup(dated,group,revealId);
            } else if(!combined) {
                foreach(var tree in withDates) AddHarvestPlant(dated,tree,revealId);
            }
            foreach(var tree in all.Where(t=>!t.Ripening.HasValue)) AddHarvestPlant(missing,tree,revealId);
            int count=withDates.Count;
            int total=all.Count;
            string entries=Lang.Code=="sl" ? (total%100==1?"vnosa":"vnosov") :
                Lang.Code=="de" ? (total==1?"Eintrag":"Einträgen") : (total==1?"entry":"entries");
            Text("HarvestCount").Text=Lang.T("With ripening period")+": "+count+Lang.T(" of ")+total+" "+entries;
            Text("UndatedCount").Text=missing.Children.Count.ToString(CultureInfo.InvariantCulture);
            Show("HarvestEmpty",count==0);
            Text("HarvestEmpty").Text=all.Count==0 && !includePlanned && eligible.Count>0
                ?Lang.T("Planned plants are hidden."):all.Count==0
                ?Lang.T(db.ActivePlants.Any()?"No fruit-bearing plants in the calendar.":"Add a plant to start your harvest calendar."):
                Lang.T("Edit a plant below to add its ripening period.");
            Show("UndatedEmpty",missing.Children.Count==0);
            if(missing.Children.Count>0) missing.Children.Insert(0,HarvestRow(null,false));
        }

        HarvestTimeline RenderSummary(HarvestGroup group)
        {
            int species=group.Plants.Select(t=>catalog.HarvestSpeciesKey(t.Species)).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            int count=group.Plants.Length;
            Text("SummaryCounts").Text=Lang.Plants(count)+" · "+Lang.Count(species,"species","species","vrsta","vrsti","vrste","vrst");
            Text("SummaryRange").Text=group.Range.ToString();
            var timeline=UI<StackPanel>("SummaryTimeline");
            var scale=new HarvestTimeline(theme,null);
            timeline.Children.Add(scale);
            timeline.Children.Add(new HarvestTimeline(theme,group.Range,group,true));
            return scale;
        }

        void ShowRipeningPlants(HarvestGroup group,int day)
        {
            Text("SummaryDate").Text=Lang.Date(new DateTime(2000,1,1).AddDays(day));
            var items=UI<WrapPanel>("SummaryPlants");
            items.Children.Clear();
            if(!group.Active[day]) {
                items.Children.Add(new Border{MinHeight=items.MinHeight,Child=new TextBlock{Text=Lang.T("No plants ripening"),Foreground=theme["SummaryFooterText"],FontSize=11.5,VerticalAlignment=VerticalAlignment.Center}});
                return;
            }
            foreach(var plant in group.Plants.Where(t=>t.Ripening.Value.Contains(day))) {
                string species=catalog.SpeciesSortName(plant.Species);
                var item=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,
                    ToolTip=Lang.T("Edit plant")+" · "+species+" · "+plant.Ripening.Value.ToString()};
                item.Children.Add(new Image{Source=Art.Fruit(catalog.Icon(plant.Species)),Width=20,Height=20,Stretch=Stretch.Uniform});
                item.Children.Add(new TextBlock{Text=String.IsNullOrWhiteSpace(plant.Variety)?species:Lang.Variety(plant.Variety),
                    Margin=new Thickness(5,0,0,0),VerticalAlignment=VerticalAlignment.Center,MaxWidth=260,
                    FontSize=11.5,Foreground=theme["SummaryFooterText"],TextWrapping=TextWrapping.Wrap});
                var link=new Button{Content=item,Tag=plant,Margin=new Thickness(0,1,6,1),
                    Style=(Style)win.Resources["HarvestSummaryLink"],ToolTip=item.ToolTip,VerticalAlignment=VerticalAlignment.Center};
                System.Windows.Automation.AutomationProperties.SetName(link,Lang.T("Edit plant")+": "+species+
                    (String.IsNullOrWhiteSpace(plant.Variety)?"":" · "+Lang.Variety(plant.Variety)));
                link.Click+=(sender,e)=>Edit(plant);
                items.Children.Add(link);
            }
        }

        void AddHarvestPlant(Panel parent,Tree tree,string revealId,bool member=false)
        {
            var row=HarvestRow(tree,tree.Ripening.HasValue,null,member);
            parent.Children.Add(row);
            if(tree.Id==revealId) row.Loaded+=(s,e)=>row.BringIntoView();
        }

        readonly HashSet<string> expandedSpecies=new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddHarvestGroup(Panel parent,HarvestGroup group,string revealId)
        {
            string key=catalog.HarvestSpeciesKey(group.Plants[0].Species);
            var summary=HarvestRow(group.Plants[0],true,group);
            var toggle=new ToggleButton{
                Content=summary,Style=(Style)win.Resources["HarvestGroupButton"],Tag=group
            };
            System.Windows.Automation.AutomationProperties.SetName(toggle,
                group.Species+", "+group.CountLabel+", "+group.Range);
            var children=new StackPanel{Visibility=Visibility.Collapsed};
            parent.Children.Add(toggle);
            parent.Children.Add(children);
            toggle.Checked+=(s,e)=>{
                if(expandedSpecies.Add(key)) SaveHarvestView();
                if(children.Children.Count==0)
                    foreach(var plant in group.Plants) AddHarvestPlant(children,plant,revealId,true);
                children.Visibility=Visibility.Visible;
            };
            toggle.Unchecked+=(s,e)=>{
                if(expandedSpecies.Remove(key)) SaveHarvestView();
                children.Visibility=Visibility.Collapsed;
            };
            toggle.IsChecked=expandedSpecies.Contains(key) || group.Plants.Any(t=>t.Id==revealId);
        }

        // All rows use the same star weights. The month headings and bars
        // share a single day scale, so the end of one month meets the next.
        Grid HarvestRow(Tree plant,bool dated,HarvestGroup group=null,bool member=false)
        {
            bool heading=plant==null;
            var row=new Grid {Tag=group==null?(object)plant:group,MinHeight=heading?38:52,
                Background=heading?theme["TableHeader"]:group==null?theme["Paper"]:Brushes.Transparent};
            if(dated) row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(118)});
            foreach(double weight in new[]{1.25,1.0,1.0})
                row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(weight,GridUnitType.Star)});
            if(dated) row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(3.9,GridUnitType.Star),MinWidth=300});
            row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(Lang.Code=="de"?94:64)});
            int col=0;
            Action<FrameworkElement> add=element=>{ Grid.SetColumn(element,col++); row.Children.Add(element); };
            Func<string,TextBlock> label=value=>new TextBlock{
                Text=value,ToolTip=heading?null:value,FontSize=heading?12:13,
                FontWeight=heading?FontWeights.SemiBold:FontWeights.Normal,
                Foreground=theme[heading?"HeadingText":"TableText"],VerticalAlignment=VerticalAlignment.Center,
                Margin=new Thickness(7,8,3,8),TextWrapping=TextWrapping.Wrap
            };
            if(dated) {
                var period=label(heading?Lang.T("Ripening period"):group!=null?group.Range.ToString():plant.Ripening.Value.ToString());
                period.FontWeight=FontWeights.SemiBold;
                add(period);
            }
            if(heading) add(label(Lang.T("Fruit species")));
            else {
                var fruit=new DockPanel{VerticalAlignment=VerticalAlignment.Center};
                if(group!=null)
                    fruit.Children.Add(new System.Windows.Shapes.Path{Style=(Style)win.Resources["HarvestChevron"],
                        Width=10,Height=12,Margin=new Thickness(7,0,0,0),VerticalAlignment=VerticalAlignment.Center});
                if(member) {
                    fruit.Children.Add(new Border{Width=10,Height=11,BorderBrush=theme["MonthEdge"],
                        BorderThickness=new Thickness(1,0,0,1),Margin=new Thickness(16,0,0,5)});
                } else {
                    var icon=new Border{Width=25,Height=25,CornerRadius=new CornerRadius(8),Margin=new Thickness(7,0,0,0),
                        Background=new ImageBrush(Art.Fruit(catalog.Icon(plant.Species))) { Stretch=Stretch.Uniform }};
                    fruit.SizeChanged+=(s,e)=>icon.Visibility=e.NewSize.Width<(group==null?117:134)?Visibility.Collapsed:Visibility.Visible;
                    fruit.Children.Add(icon);
                }
                var name=label(catalog.SpeciesSortName(plant.Species));
                if(member) { name.Foreground=theme["TableHint"]; name.FontSize=12; }
                else name.FontWeight=FontWeights.SemiBold;
                fruit.Children.Add(name);
                add(fruit);
            }
            if(group!=null) {
                var count=label(group.CountLabel);
                count.Foreground=theme["TableHint"];
                count.FontSize=12;
                Grid.SetColumnSpan(count,2);
                add(count);
                col++;
                add(new HarvestTimeline(theme,group.Range,group));
            } else {
                add(label(heading?Lang.T("Variety"):Value(Lang.Variety(plant.Variety))));
                add(label(heading?Lang.T("Location"):Value(plant.Location)));
                if(dated) add(new HarvestTimeline(theme,heading?null:plant.Ripening,planned:!heading && plant.Status=="Planned"));
            }
            if(!heading && group==null) {
                var edit=new Button{Content=Lang.T("Edit"),Margin=new Thickness(9,6,9,6),Padding=new Thickness(5,2,5,2),
                    MinHeight=30,VerticalAlignment=VerticalAlignment.Center,FontSize=13};
                edit.Click+=(s,e)=>Edit(plant);
                add(edit);
            }
            var line=new Border{Style=(Style)win.Resources["Rule"],VerticalAlignment=VerticalAlignment.Bottom};
            Grid.SetColumnSpan(line,row.ColumnDefinitions.Count);
            row.Children.Add(line);
            return row;
        }

    }

    // The header, week dividers and ripening bands all use the same day scale.
    sealed class HarvestTimeline : FrameworkElement
    {
        readonly Palette theme;
        readonly RipeningPeriod? period;
        readonly HarvestGroup group;
        GeometryGroup bands;


        readonly bool summary,planned;

        internal int DayAt(double x)
        {
            return Math.Max(0,Math.Min(RipeningPeriod.Days-1,(int)(x*RipeningPeriod.Days/ActualWidth)));
        }

        public HarvestTimeline(Palette theme,RipeningPeriod? period,HarvestGroup group=null,bool summary=false,bool planned=false)
        {
            this.theme=theme;
            this.period=period;
            this.group=group;
            this.summary=summary;
            this.planned=planned;
            if(!summary && group!=null) {
                var hint=new TextBlock{MaxWidth=340,TextWrapping=TextWrapping.Wrap};
                ToolTip=hint;
                int previous=-1;
                MouseMove+=(s,e)=>{
                    int day=DayAt(e.GetPosition(this).X);
                    if(day!=previous) hint.Text=group.Hint(day);
                    previous=day;
                };
            }
            VerticalAlignment=VerticalAlignment.Center;
            Height=summary?62:period.HasValue?42:48;
            if(period.HasValue) {
                var range=period.Value;
                if(group==null) ToolTip=range.First+" – "+range.Last+" · "+Lang.Days(range.Length);
                ToolTipService.SetPlacement(this,PlacementMode.MousePoint);
                ToolTipService.SetInitialShowDelay(this,250);
            }
        }

        // Restrict the tooltip to the actual rounded bars, including both
        // ends of a range that wraps from December to January.
        protected override HitTestResult HitTestCore(PointHitTestParameters hit)
        {
            if(summary && new Rect(RenderSize).Contains(hit.HitPoint)) return new PointHitTestResult(this,hit.HitPoint);
            return bands!=null && bands.FillContains(hit.HitPoint)
                ? new PointHitTestResult(this,hit.HitPoint) : null;
        }

        void Label(DrawingContext dc,string text,double x,double y,double size,bool month)
        {
            var face=new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,
                month?FontWeights.SemiBold:FontWeights.Normal,FontStretches.Normal);
            var label=new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                face,size,theme[month?"MonthText":"DayText"],VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(label,new Point(x-label.Width/2,y-label.Height/2));
        }

        static void ForEachRun(bool[] days,Action<int,int> draw)
        {
            for(int i=0;i<days.Length;) {
                if(!days[i]) { i++; continue; }
                int start=i;
                while(i<days.Length && days[i]) i++;
                draw(start,i-1);
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            bool header=!period.HasValue;
            double unit=ActualWidth/RipeningPeriod.Days;
            double height=ActualHeight;
            // Keep at least 12 pixels between the last two day labels in February.
            bool numbers=header && 8*unit-7>=12;
            double ticks=header?(numbers?26:height-9):0;
            var monthLine=new Pen(theme["MonthEdge"],.95);
            var weekLine=new Pen(theme["WeekEdge"],.75);
            var bandLine=new Pen(theme["BandEdge"],.8);
            var plannedLine=new Pen(theme["HarvestPlannedOverlap"],.8);
            for(int month=1;month<=12;month++) {
                int days=RipeningPeriod.MonthLength(month);
                double x=RipeningPeriod.Index(month,1)*unit, width=days*unit;
                var fill=header?theme[month%2==1?"MonthEven":"MonthOdd"]:theme[month%2==1?"TrackEven":"TrackOdd"];
                dc.DrawRectangle(fill,null,new Rect(x,0,width,height));
                if(header) {
                    Label(dc,PlantingDate.MonthName(month),x+width/2,ticks/2,width<32?10:12,true);
                    dc.DrawLine(weekLine,new Point(x,ticks),new Point(x+width,ticks));
                }
                for(int day=0;day<days;day+=7) {
                    double mark=x+day*unit;
                    if(day>0) dc.DrawLine(weekLine,new Point(mark,ticks),new Point(mark,height));
                    if(numbers) {
                        double center=Math.Min(x+width-7,mark+(day==0?5.5:0));
                        if(day>0) dc.DrawRectangle(fill,null,new Rect(center-6,ticks+2,12,height-ticks-4));
                        Label(dc,(day+1).ToString(CultureInfo.InvariantCulture),center,(ticks+height)/2,9.5,false);
                    }
                }
                dc.DrawLine(monthLine,new Point(x,0),new Point(x,height));
            }
            dc.DrawLine(monthLine,new Point(ActualWidth,0),new Point(ActualWidth,height));
            if(header) return;

            var range=period.Value;
            double thickness=summary?26:18;
            bands=new GeometryGroup();
            Action<int,int> add=(start,end)=>bands.Children.Add(new RectangleGeometry(
                new Rect(start*unit,(height-thickness)/2,(end-start+1)*unit,thickness),4,4));
            if(group!=null) {
                ForEachRun(group.Active,add);
            } else if(range.End>=range.Start) add(range.Start,range.End);
            else { add(range.Start,RipeningPeriod.Days-1); add(0,range.End); }
            bands.Freeze();
            dc.DrawGeometry(theme[planned?"HarvestPlanned":"HarvestActive"],null,bands);
            dc.PushClip(bands);
            if(group!=null) {
                ForEachRun(group.Overlap,(start,end)=>dc.DrawRectangle(theme["HarvestOverlap"],null,
                    new Rect(start*unit,0,(end-start+1)*unit,height)));
                // Shared dates use one solid colour even for two plants of the same variety.
                for(int day=0;day<group.Planned.Length;) {
                    if(!group.Planned[day]) { day++; continue; }
                    int start=day++;
                    bool mixed=group.Planted[start], overlap=group.Overlap[start];
                    while(day<group.Planned.Length && group.Planned[day] &&
                        group.Planted[day]==mixed && (mixed || group.Overlap[day]==overlap)) day++;
                    var fill=theme[mixed?"HarvestMixed":overlap?"HarvestPlannedOverlap":"HarvestPlanned"];
                    dc.DrawRectangle(fill,null,new Rect(start*unit,0,(day-start)*unit,height));
                }
            }
            for(int month=1;month<=12;month++) {
                int start=RipeningPeriod.Index(month,1);
                for(int i=0;i<RipeningPeriod.MonthLength(month);i+=7) {
                    int day=start+i;
                    if(group==null ? day==range.Start || !range.Contains(day) :
                        day==0 || !group.Active[day] || !group.Active[day-1] || group.Overlap[day]) continue;
                    bool amber=planned || (group!=null && group.Planned[day]);
                    if(amber && group!=null && group.Planted[day]) continue;
                    dc.DrawLine(amber?plannedLine:bandLine,new Point(day*unit,0),new Point(day*unit,height));
                }
            }
            dc.Pop();
        }
    }
}
