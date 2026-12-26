using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Orchard
{
    sealed partial class App
    {
        // A blank, single-strip GeoTIFF for checkouts without a private map.
        static string TestMap(string root) {
            var path=Path.GetFullPath(@"..\references\orchard-orthophoto.tif");
            if(File.Exists(path)) return path;
            path=Path.Combine(root,"fixture.tif");
            using(var w=new BinaryWriter(File.Create(path))) {
                w.Write((ushort)0x4949); w.Write((ushort)42); w.Write(8);
                const int count=11, matrix=8+2+count*12+4, keys=matrix+128, pixels=keys+24;
                w.Write((ushort)count);
                Action<int,int,int,int> tag=(id,type,n,value)=>{
                    w.Write((ushort)id); w.Write((ushort)type); w.Write(n); w.Write(value);
                };
                tag(256,4,1,1024); tag(257,4,1,1024); tag(258,3,1,8);
                tag(259,3,1,1); tag(262,3,1,1); tag(273,4,1,pixels);
                tag(277,3,1,1); tag(278,4,1,1024); tag(279,4,1,1024*1024);
                tag(34264,12,16,matrix); tag(34735,3,12,keys); w.Write(0);
                foreach(double d in new double[]{.25,0,0,Math.Round(OrchardCenter.X)-128,
                    0,-.25,0,Math.Round(OrchardCenter.Y*2)/2+128,0,0,1,0,0,0,0,1}) w.Write(d);
                foreach(ushort k in new ushort[]{1,1,0,2,1025,0,1,1,3072,0,1,3794}) w.Write(k);
                w.Write(new byte[1024*1024]);
            }
            return path;
        }
        static string ExpectedCoordinates(Point p) {
            return string.Format(System.Globalization.CultureInfo.InvariantCulture,"E {0:F2}   N {1:F2}",p.X,p.Y);
        }
        static bool SameFile(string path,string resource) {
            using(var hash=System.Security.Cryptography.SHA256.Create())
            using(var a=File.OpenRead(path))
            using(var b=AssetResources.Open(resource))
                return b!=null && hash.ComputeHash(a).SequenceEqual(hash.ComputeHash(b));
        }
        static void PreviewSheet(System.Collections.Generic.List<Suggestion> types,Catalog catalog) {
            var sheet=new System.Windows.Controls.Primitives.UniformGrid{Columns=8,Rows=10,Background=Brushes.White};
            foreach(var kind in types) {
                var cell=new StackPanel();
                cell.Children.Add(new Image{Source=Art.Fruit(catalog.Icon(kind.Name)),Height=79});
                cell.Children.Add(new TextBlock{Text=kind.Name,TextAlignment=TextAlignment.Center,FontSize=12});
                sheet.Children.Add(cell);
            }
            sheet.Measure(new Size(1312,1040));sheet.Arrange(new Rect(0,0,1312,1040));sheet.UpdateLayout();
            var image=new RenderTargetBitmap(1312,1040,96,96,PixelFormats.Pbgra32);
            image.Render(sheet);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
            using(var f=File.Create(@"..\tmp\preview.png")) encoder.Save(f);
        }
        static void Check(bool ok,string description) {
            if(!ok) throw new Exception("FAILED: "+description);
            Console.WriteLine("PASS  "+description);
        }
        static void CheckPlantSort(string root)
        {
            string folder=Path.Combine(root,"plant-sort-"+Guid.NewGuid().ToString("N"));
            using(var store=new Store(folder)) {
                var pear=new Tree{Species="Pear",Variety="Anjou",Year="2026",Location="North"};
                var gala=new Tree{Species="Apple",Variety="Gala",Year="2026",PlantingMonth=1,PlantingDay=5,Location="North"};
                var brae=new Tree{Species="apple",Variety="braeburn",Year="2026",PlantingMonth=11,Location="North"};
                var cox=new Tree{Species="Jablana",Variety="Cox",Year="2021",Location="North"};
                var cherry=new Tree{Species="Cherry",Variety="Burlat"};
                var jazz=new Tree{Species="Apple",Variety="Jazz",Location="North"};
                var other=new Tree{Species="Apple",Variety="Aroma",Year="2023",Location="South"};
                var plan=new Tree{Species="Apple",Variety="Idared",Year="2028",Location="North",Status="Planned"};
                pear.Ripening=gala.Ripening=brae.Ripening=RipeningPeriod.Week(7,12);
                cox.Ripening=RipeningPeriod.Week(12,29);
                jazz.Ripening=RipeningPeriod.Week(1,3);
                plan.Ripening=RipeningPeriod.Week(7,11);
                var original=new[]{pear,gala,cherry,plan,jazz,cox,other,brae};
                store.Trees.AddRange(original);
                var ui=new App(store);
                var sort=ui.UI<ComboBox>("PlantSort");
                Func<Tree[],bool> order=items=>ui.list.Items.Cast<Row>().Select(r=>r.Data).SequenceEqual(items);
                Check(sort.SelectedIndex==0 && order(new[]{other,brae,cox,gala,plan,jazz,cherry,pear}),
                    "A-Z by English species including aliases, then case-insensitive variety");
                Func<string> cardPeriod=()=>ui.Text("RipeningValue").Text;
                Check(cardPeriod()=="" && ui.UI<Border>("RipeningFact").Visibility==Visibility.Collapsed,"card with no ripening period");
                ui.list.SelectedIndex=2;
                Check(cardPeriod()=="29 Dec – 4 Jan" && ui.UI<Border>("RipeningFact").Visibility==Visibility.Visible,"card shows full period across New Year");
                ui.list.SelectedIndex=3;
                Check(cardPeriod()=="12–18 Jul","switching plants refreshes ripening period without editing");
                sort.SelectedIndex=1;
                Check(order(new[]{plan,brae,gala,pear,other,cox,jazz,cherry}) && ui.current==gala &&
                    ((Row)ui.list.SelectedItem).Data==gala,"newest first, ties by A-Z, undated last, selection retained");
                sort.SelectedIndex=2;
                Check(order(new[]{cox,other,brae,gala,pear,plan,jazz,cherry}) && ui.current==gala,
                    "oldest first ignores month and day and keeps both undated plants last");
                sort.SelectedValue="Ripening";
                Check(order(new[]{jazz,plan,brae,gala,pear,cox,other,cherry}) && ui.current==gala,
                    "ripening by start including New Year, A-Z ties and missing periods last");
                Check(store.LoadPlantSort()=="Ripening" && new App(store).UI<ComboBox>("PlantSort").SelectedIndex==3,
                    "restore ripening order");
                sort.SelectedIndex=2;
                ui.Input("Search").Text="north";
                ui.Input("SpeciesFilter").Text="Apple";
                ui.Btn("Planted").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(order(new[]{cox,brae,gala,jazz}),"year sort stays active after filtering");
                sort.SelectedValue="Ripening";
                Check(order(new[]{jazz,brae,gala,cox}) && ui.current==gala && ui.Input("Search").Text=="north" &&
                    ui.Input("SpeciesFilter").Text=="Apple" && ui.filter=="Planted","ripening preserves search, filters and selection");
                sort.SelectedIndex=1;
                Check(order(new[]{brae,gala,cox,jazz}) && ui.Input("Search").Text=="north" &&
                    ui.Input("SpeciesFilter").Text=="Apple" && ui.filter=="Planted" && ui.current==gala &&
                    ((Row)ui.list.SelectedItem).Data==gala,"sorting preserves search, both filters and selected plant");
                sort.SelectedIndex=0;
                Check(order(new[]{brae,cox,gala,jazz}) && ui.current==gala && store.Trees.SequenceEqual(original),
                    "return to A-Z without changing the stored order");
                ui.Input("Search").Text="no match 913";
                sort.SelectedIndex=2;
                Check(ui.list.Items.Count==0 && ui.current==null,"sort an empty result without resetting search");
            }
            using(var reopened=new Store(folder)) {
                var sort=new App(reopened).UI<ComboBox>("PlantSort");
                Check((string)sort.SelectedValue=="Oldest","restore last sort even after an empty result");
                sort.SelectedValue="Newest";
                Check(reopened.LoadPlantSort()=="Newest","remember newest first immediately");
                sort.SelectedIndex=0;
                Check(reopened.LoadPlantSort()=="Alphabetical","remember a return to A-Z");
                File.WriteAllText(Path.Combine(folder,"plant-sort.txt"),"invalid");
                Check(new App(reopened).UI<ComboBox>("PlantSort").SelectedIndex==0,"invalid saved sort falls back to A-Z");
            }
        }
        static void CheckMalePollinators(string root)
        {
            using(var store=new Store(Path.Combine(root,"male-pollinators"))) {
                var oldDate=RipeningPeriod.Week(7,12);
                var male=new Tree{Species="Kiwiberry",Variety="Weiki M",Ripening=oldDate,Status="Planted"};
                var maleUndated=new Tree{Species="Kiwi",Variety="Tomuri",Status="Planted"};
                var malePlanned=new Tree{Species="Kiwiberry",Variety="Meader male",Status="Planned",Ripening=oldDate};
                var female=new Tree{Species="Kiwiberry",Variety="Weiki F",Ripening=oldDate,Status="Planted"};
                var undated=new Tree{Species="Apple",Variety="Burlat",Status="Planted"};
                var malePistachio=new Tree{Species="Pistachio",Variety="Peters",Ripening=oldDate,Status="Planted"};
                var maleSeaBuckthorn=new Tree{Species="Sea buckthorn",Variety="Pollmix 2",Ripening=oldDate,Status="Planted"};
                store.Trees.AddRange(new[]{male,maleUndated,malePlanned,female,undated,malePistachio,maleSeaBuckthorn});
                var ui=new App(store);
                Check(new[]{"Matua","Tomuri","Belen"}.All(v=>ui.catalog.IsMalePollinator("Kiwi",v)) &&
                    new[]{"Audrey","Meader M","Meader male","Weiki M","Bayern Kiwi male","74-52 M"}.All(v=>ui.catalog.IsMalePollinator("Kiwiberry",v)) &&
                    !ui.catalog.IsMalePollinator("Kiwiberry","Weiki F") && !ui.catalog.IsMalePollinator("Kiwiberry","Meader F") &&
                    !ui.catalog.IsMalePollinator("Kiwiberry","Issai") && !ui.catalog.IsMalePollinator("Kiwiberry","Ken's Red") &&
                    !ui.catalog.IsMalePollinator("Kiwiberry","Weiki") && !ui.catalog.IsMalePollinator("Apple","Tomuri") &&
                    !ui.catalog.IsMalePollinator("Kiwiberry","Weiki M test"),
                    "Only verified male selections and exact species-specific aliases are pollinators");
                Check(new[]{"Peters","Randy","Famoso","UC Westside","Tejon","Zarand","Pete 1 M","Askar","C-Especial","Egino","Chaparrillo","Guerrero","Mateur M","Nazar","02-18","A","Ask","B","C","Enk","M-11","M-2","M-25A","M-3","M-36","M-37","M-38","M-47","M-5","M-502","M-57","M-8","M-9","M-P3","M-P9","Túnez","Chico","Greco","M-999","Uygur","Atlı","Kaşka","Öztürk","C-16","K-13"}.All(v=>ui.catalog.IsMalePollinator("Pistachio",v)) &&
                    ui.catalog.IsMalePollinator("Pistachio","Peter") && ui.catalog.IsMalePollinator("Pistachio","Mateur male") &&
                    ui.catalog.IsMalePollinator("Pistachio","Pete 1 male") &&
                    !ui.catalog.IsMalePollinator("Pistachio","Mateur") && !ui.catalog.IsMalePollinator("Pistachio","Pete 1 F") &&
                    !ui.catalog.IsMalePollinator("Pistachio","Kerman") &&
                    ui.catalog.Search("Pecan","V","").All(o=>!ui.catalog.IsMalePollinator("Pecan",o.Name)),
                    "Pistachio male pollinizers correctly identified; female pistachios and pecans remain fruit-bearing");
                ui.Refresh(male.Id);
                Check(ui.Text("RipeningValue").Text==Lang.T("Pollinator") && ui.UI<Border>("RipeningFact").Visibility==Visibility.Visible &&
                    male.Ripening.HasValue,"Legacy male plant card hides old date without modifying the record");
                ui.Edit(male);
                foreach(var language in new[]{"sl|Opraševalec","de|Befruchter","en|Pollinator"}) {
                    var fields=language.Split('|');
                    ui.ChangeLanguage(fields[0]);
                    if(fields[0]=="sl") {
                        Check(Lang.Fruit("Kiwiberry")=="Bavarski kivi" && Lang.Fruit("Mini kivi")=="Bavarski kivi" &&
                            ui.Input("SpeciesInput").Text=="Bavarski kivi" && ui.Draft().Species=="Kiwiberry" &&
                            ui.catalog.StoredFruit("Bavarski kivi")=="Kiwiberry" &&
                            ui.catalog.Search("","S","Bavarski kivi").Single().Name=="Kiwiberry" &&
                            ui.catalog.Search("","S","Mini kivi").Single().Name=="Kiwiberry" &&
                            ui.catalog.Filter("Mini kivi","Bavarski kivi") &&
                            ui.catalog.IsMalePollinator("Bavarski kivi","Weiki M"),
                            "Bavarski kivi localization, legacy alias, stable identity and pollinator");
                        Check(Lang.Fruit("Cornelian cherry")=="Rumeni dren" &&
                            Lang.Fruit("Debeloplodni dren")=="Rumeni dren" &&
                            ui.catalog.StoredFruit("Rumeni dren")=="Cornelian cherry" &&
                            ui.catalog.Search("","S","Rumeni dren").Single().Name=="Cornelian cherry" &&
                            ui.catalog.Search("","S","Debeloplodni dren").Single().Name=="Cornelian cherry" &&
                            ui.catalog.Filter("Debeloplodni dren","Rumeni dren") &&
                            ui.catalog.Describe("Rumeni dren","Jolico").Any(),
                            "Rumeni dren localization, legacy alias and cultivar identity");
                        Check(Lang.Fruit("Cherry plum")=="Mirabolana" &&
                            Lang.Fruit("Češnjeva sliva")=="Mirabolana" &&
                            ui.catalog.StoredFruit("Mirabolana")=="Cherry plum" &&
                            ui.catalog.Search("","S","Mirabolana").Single().Name=="Cherry plum" &&
                            ui.catalog.Search("","S","cesnjeva sliva").Single().Name=="Cherry plum" &&
                            ui.catalog.Filter("Češnjeva sliva","Mirabolana") &&
                            ui.catalog.Icon("Mirabolana")=="cherry-plum",
                            "Mirabolana localization, legacy alias and stable species identity");
                    }
                    Check(!ui.Btn("PickRipening").IsEnabled && (string)ui.Btn("PickRipening").Content==fields[1] &&
                        !ui.Draft().Ripening.HasValue && ui.MayDiscard(),"Pollinator field in "+fields[0]);
                    ui.Btn("PickRipening").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Check(ui.UI<Grid>("RipeningPanel").Visibility!=Visibility.Visible,"Disabled picker cannot open "+fields[0]);
                }
                ui.Input("VarietyInput").Text="Weiki F";
                Check(ui.Btn("PickRipening").IsEnabled && !ui.Draft().Ripening.HasValue,"Switch to fruiting variety re-enables date without resurrecting legacy male date");
                ui.SetRipening(oldDate);
                ui.boxes[2].Accept(ui.boxes[2].Suggestions("Weiki M").Single(x=>x.Name=="Weiki M"));
                Check(!ui.Btn("PickRipening").IsEnabled && !ui.Draft().Ripening.HasValue,"Selecting male cultivar disables existing draft period");
                ui.Input("VarietyInput").Text="Weiki F";
                Check(ui.Btn("PickRipening").IsEnabled && ui.Draft().Ripening.Value.Equals(oldDate),"Changing back before saving preserves the unsaved fruiting date");
                ui.Input("VarietyInput").Text="Weiki M";
                ui.Input("SpeciesInput").Text="Apple";
                Check(ui.Btn("PickRipening").IsEnabled,"Identical text in a different species is not a male match");
                ui.Input("SpeciesInput").Text="Kiwiberry";
                Check(!ui.Btn("PickRipening").IsEnabled,"Returning to kiwi species restores role restriction");
                store.Upsert(ui.Draft(),ui.paths);
                ui.Mode(false);
                Check(!store.Trees.Single(t=>t.Id==male.Id).Ripening.HasValue,"Saving male cultivar clears its invalid date");
                ui.Refresh(malePistachio.Id);
                Check(ui.Text("RipeningValue").Text==Lang.T("Pollinator"),"Pistachio male card hides its legacy ripening date");
                ui.Edit(malePistachio);
                Check(!ui.Btn("PickRipening").IsEnabled && !ui.Draft().Ripening.HasValue,"Pistachio male ripening input disabled");
                ui.Mode(false);
                ui.ShowHarvest();
                ui.UI<CheckBox>("ShowPlannedHarvest").IsChecked=true;
                foreach(HarvestMode mode in Enum.GetValues(typeof(HarvestMode))) {
                    ui.ChangeHarvestMode(mode);
                    Check(ui.inspectedHarvest!=null && ui.inspectedHarvest.Plants.Length==1 &&
                        ui.inspectedHarvest.Plants[0].Id==female.Id &&
                        ui.UI<Panel>("UndatedRows").Children.OfType<Grid>().Count(g=>g.Tag is Tree)==1 &&
                        ui.UI<Panel>("UndatedRows").Children.OfType<Grid>().Single(g=>g.Tag is Tree).Tag==undated &&
                        ui.Text("HarvestCount").Text.Contains("1 of 2"),
                        "Pollinators excluded from dated and undated calendar and counts "+mode);
                    ui.InspectDay(oldDate.Start,false);
                    Check(ui.UI<WrapPanel>("SummaryPlants").Children.OfType<Button>().All(b=>((Tree)b.Tag).Id==female.Id),
                        "No male entries in day summary "+mode);
                }
                store.Trees.RemoveAll(t=>!ui.catalog.IsMalePollinator(t));
                ui.RenderHarvest();
                Check(ui.inspectedHarvest==null && ui.Text("UndatedCount").Text=="0" &&
                    ui.Text("HarvestEmpty").Text==Lang.T("No fruit-bearing plants in the calendar."),
                    "Calendar with only male pollinators has meaningful empty state");
            }
        }
        static void CheckPlannedBands(string root)
        {
            using(var store=new Store(Path.Combine(root,"planned-bands"))) {
                store.Trees.Add(new Tree{Species="Apple",Variety="Gala",Status="Planted",Ripening=RipeningPeriod.Week(7,1)});
                store.Trees.Add(new Tree{Species="Apple",Variety="Alba",Status="Planned",Ripening=RipeningPeriod.Week(7,5)});
                store.Trees.Add(new Tree{Species="Apple",Variety="Ontario",Status="Planned",Ripening=RipeningPeriod.Week(7,9)});
                var ui=new App(store);
                ui.ShowHarvest();
                foreach(var language in new[]{"sl","de","en"}) {
                    ui.ChangeLanguage(language);
                    foreach(HarvestMode mode in Enum.GetValues(typeof(HarvestMode))) {
                        ui.ChangeHarvestMode(mode);
                        var legend=ui.UI<StackPanel>("HarvestLegend");
                        var controls=(DockPanel)legend.Parent;
                        controls.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
                        Check(legend.Children.Count==4 && ui.Text("HarvestPlantedLabel").Text==Lang.T("Ripening of planted plants") &&
                            ui.Text("HarvestPlannedLabel").Text==Lang.T("Ripening of planned plants") &&
                            controls.DesiredSize.Width<=750,"two legend entries and controls fit "+language+" "+mode+" "+controls.DesiredSize.Width);
                    }
                }
                foreach(ColorPalette palette in Enum.GetValues(typeof(ColorPalette))) {
                    ui.UI<RadioButton>(palette.ToString()).IsChecked=true;
                    foreach(HarvestMode mode in Enum.GetValues(typeof(HarvestMode))) {
                        ui.ChangeHarvestMode(mode);
                        var rows=ui.UI<StackPanel>("HarvestRows").Children;
                        HarvestTimeline bar;
                        if(mode==HarvestMode.Individual)
                            bar=rows.OfType<Grid>().First(r=>r.Tag is Tree && ((Tree)r.Tag).Status=="Planned").Children.OfType<HarvestTimeline>().Single();
                        else if(mode==HarvestMode.Species)
                            bar=((Grid)rows.OfType<System.Windows.Controls.Primitives.ToggleButton>().Single().Content).Children.OfType<HarvestTimeline>().Single();
                        else bar=ui.UI<StackPanel>("SummaryTimeline").Children.OfType<HarvestTimeline>().Last();
                        int width=366*4,height=(int)bar.Height;
                        bar.Measure(new Size(width,height));
                        bar.Arrange(new Rect(0,0,width,height));
                        var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
                        bitmap.Render(bar);
                        Func<int,int,Color> sample=(day,offset)=>{
                            var pixel=new byte[4];
                            bitmap.CopyPixels(new Int32Rect(4*RipeningPeriod.Index(7,day)+2,height/2+offset,1,1),pixel,4,0);
                            return Color.FromRgb(pixel[2],pixel[1],pixel[0]);
                        };
                        var amber=ui.theme["HarvestPlanned"].Color;
                        Check(((SolidColorBrush)ui.UI<Border>("HarvestPlannedSwatch").Background).Color==amber &&
                            sample(8,0)==amber,"rendered planned band matches legend "+mode+" "+palette);
                        if(mode!=HarvestMode.Individual) {
                            var olive=Color.FromRgb(0x89,0x8D,0x4A);
                            Check(sample(4,0)==ui.theme["HarvestActive"].Color &&
                                Enumerable.Range(5,3).All(d=>sample(d,-5)==olive && sample(d,0)==olive && sample(d,5)==olive) &&
                                sample(10,-4)==ui.theme["HarvestPlannedOverlap"].Color && sample(13,0)==amber,
                                "solid olive only on shared dates with original colours on either side "+mode+" "+palette);
                        } else Check(sample(6,0)==amber,"individual planned band stays amber "+palette);
                    }
                }
            }
        }

        static void CheckHarvestCursor(App ui)
        {
            var plot=ui.UI<Grid>("HarvestPlot");
            var marker=ui.UI<Grid>("HarvestMarker");
            var scale=ui.harvestScale;
            var hint=ui.Text("HarvestPinHint");
            Check(hint.Visibility==Visibility.Visible && hint.Text.Contains("Esc"),
                "pin and Esc instructions appear above the timeline: "+ui.harvestMode);
            foreach(int width in new[]{820,1536}) {
                plot.Measure(new Size(width,Double.PositiveInfinity));
                plot.Arrange(new Rect(0,0,width,plot.DesiredSize.Height));
                plot.UpdateLayout();
                var origin=scale.TranslatePoint(new Point(0,scale.ActualHeight),plot);
                Func<int,double> x=day=>origin.X+(day+.5)*scale.ActualWidth/RipeningPeriod.Days;
                Check(ui.DayInPlot(new Point(x(0),origin.Y+1))==0 &&
                    ui.DayInPlot(new Point(x(365),plot.ActualHeight-1))==365 &&
                    ui.DayInPlot(new Point(x(0),origin.Y-1))==-1 &&
                    ui.DayInPlot(new Point(origin.X-1,origin.Y+1))==-1,
                    "cursor covers only dated tracks from January to December: "+ui.harvestMode+" "+width);
                int july=RipeningPeriod.Index(7,13);
                ui.InspectPosition(new Point(x(july),plot.ActualHeight-4),true);
                plot.UpdateLayout();
                Check(ui.Text("SummaryDate").Text=="13 Jul" && ui.UI<WrapPanel>("SummaryPlants").Children.Count>=2 &&
                    Math.Abs(marker.TranslatePoint(new Point(5,0),plot).X-x(july))<1 &&
                    Math.Abs(marker.ActualHeight+origin.Y-plot.ActualHeight)<1 && !marker.IsHitTestVisible,
                    "marker, date and plants align across rows: "+ui.harvestMode+" "+width);
                var compactItem=(StackPanel)ui.UI<WrapPanel>("SummaryPlants").Children.OfType<Button>().First().Content;
                Check(ui.UI<WrapPanel>("SummaryPlants").MinHeight==26 && ui.Text("SummaryDate").FontSize==11.5 &&
                    compactItem.Children.OfType<Image>().Single().Height==20 &&
                    compactItem.Children.OfType<TextBlock>().Single().FontSize==11.5,
                    "pinned day summary remains visually smaller than the main chart");
                Check(ui.UI<DockPanel>("SummaryCentered").HorizontalAlignment==HorizontalAlignment.Stretch&&ui.UI<WrapPanel>("SummaryPlants").HorizontalAlignment==HorizontalAlignment.Left&&
                    ui.Text("SummaryDate").VerticalAlignment==VerticalAlignment.Center,
                    "pinned date and plant links stay left and vertically centered");
                Check(ui.UI<DockPanel>("SummaryCentered").Margin.Top==11 && ui.UI<DockPanel>("SummaryCentered").Margin.Bottom==3 &&
                    ui.Text("SummaryDate").Margin.Right==12,"summary has balanced spacing and a readable date gap");
                var gap=new Point(x(RipeningPeriod.Index(2,29)),origin.Y+5);
                ui.InspectPosition(gap,false);
                Check(ui.TableDayPinned && ui.Text("SummaryDate").Text=="13 Jul" &&
                    Math.Abs(marker.TranslatePoint(new Point(5,0),plot).X-x(july))<1 &&
                    ui.UI<WrapPanel>("SummaryPlants").Children.Count>=2,
                    "moving the pointer keeps the clicked date, line and plant list pinned");
                ui.InspectPosition(gap,true);
                Check(ui.Text("SummaryDate").Text=="29 Feb" && ui.TableDayPinned,"click moves table pin to a day with no harvest");
                var anchor=new Point(x(july),origin.Y+10);
                ui.InspectPosition(anchor,true);
                ui.InspectPosition(anchor,true);
                Check(!ui.TableDayPinned,"second click on the same day unlocks the timeline");
                ui.InspectPosition(gap,false);
                Check(ui.Text("SummaryDate").Text=="29 Feb" && ui.pinnedDay==july &&
                    ((TextBlock)ui.UI<WrapPanel>("SummaryPlants").Children.OfType<Border>().Single().Child).Text=="No plants ripening",
                    "leap day in a gap does not replace pinned date");
                var footer=ui.UI<DockPanel>("SummaryCentered");
                var empty=(TextBlock)ui.UI<WrapPanel>("SummaryPlants").Children.OfType<Border>().Single().Child;
                ui.win.UpdateLayout();
                Check(Math.Abs(empty.TranslatePoint(new Point(0,empty.ActualHeight/2),footer).Y-
                    ui.Text("SummaryDate").TranslatePoint(new Point(0,ui.Text("SummaryDate").ActualHeight/2),footer).Y)<1.1,
                    "empty harvest message vertically aligns with selected date");
                ui.InspectPosition(new Point(origin.X-1,origin.Y+5),false);
                Check(ui.Text("SummaryDate").Text=="13 Jul","leaving track restores pinned date");
            }
        }

        static void CheckHarvestGroups(App ui)
        {
            var list=ui.UI<StackPanel>("HarvestRows");
            var missing=ui.UI<StackPanel>("UndatedRows");
            var original=ui.db.Trees.ToArray();
            ui.ChangeHarvestMode(HarvestMode.Species);
            var toggles=list.Children.OfType<System.Windows.Controls.Primitives.ToggleButton>().ToArray();
            var groups=toggles.Select(b=>(HarvestGroup)b.Tag).ToArray();
            Check(groups.Select(g=>g.Species).SequenceEqual(new[]{"Plum","Medlar","Apple","Pear","Mulberry"}) &&
                toggles.All(b=>b.IsChecked==false),"species summaries sorted chronologically, initially collapsed");
            CheckHarvestCursor(ui);
            var apple=groups[2];
            Check(apple.CountLabel=="2 varieties" && apple.Range.ToString()=="13–26 Jul" && apple.Active.Count(day=>day)==14 &&
                apple.Overlap.Count(d=>d)==7 && apple.Hint(apple.Range.Start).Contains("Gala") && apple.Hint(apple.Range.Start).Contains("Alba"),
                "overlapping periods count once and the tooltip names both varieties");
            toggles[2].IsChecked=true;
            toggles[3].IsChecked=true;
            var children=list.Children.OfType<StackPanel>().ToArray();
            Check(children[2].Children.Cast<Grid>().Select(r=>((Tree)r.Tag).Variety).SequenceEqual(new[]{"Alba","Gala"}),
                "expanded group keeps its plant order");
            CheckHarvestCursor(ui);
            toggles[2].IsChecked=false;
            Check(children[2].Visibility==Visibility.Collapsed && children[3].Visibility==Visibility.Visible,
                "species can be collapsed independently");
            ui.ChangeHarvestMode(HarvestMode.Everything);
            CheckHarvestCursor(ui);
            Check(list.Children.Count==0 && ui.Text("SummaryCounts").Text=="6 plants · 5 species" &&
                ui.Text("SummaryDate").Text=="13 Jul" && ui.UI<WrapPanel>("SummaryPlants").Children.Count>=2,
                "combined harvest shows all dated plants in a single timeline");
            ui.InspectDay(RipeningPeriod.Index(4,1),false);
            Check(((TextBlock)ui.UI<WrapPanel>("SummaryPlants").Children.OfType<Border>().Single().Child).Text=="No plants ripening",
                "a gap in the combined harvest has no plants");
            ui.ChangeHarvestMode(HarvestMode.Individual);
            CheckHarvestCursor(ui);
            Check(ui.db.Trees.SequenceEqual(original) && list.Children.Count==7 && missing.Children.Count==0,
                "ungrouping restores the list without changing the plants");

            foreach(var mode in new[]{HarvestMode.Individual,HarvestMode.Species,HarvestMode.Everything}){
                ui.ChangeHarvestMode(mode);
                ui.InspectDay(RipeningPeriod.Index(7,13),true);
                var links=ui.UI<WrapPanel>("SummaryPlants").Children.OfType<Button>().ToArray();
                var link=links.First(b=>((Tree)b.Tag).Variety=="Gala");
                var intended=(Tree)link.Tag;
                link.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(ui.editing && ui.original.Id==intended.Id && ui.returnToHarvest,"summary link opens exact editable plant "+mode);
                ui.Cancel();
                Check(ui.OnHarvest && !ui.editing && ui.harvestMode==mode,"cancel returns to previous harvest view "+mode);
            }
            ui.ChangeHarvestMode(HarvestMode.Individual);

            foreach(var palette in new[]{ColorPalette.MossyMidnight,ColorPalette.CharcoalGrove,ColorPalette.DaylightBlaze}){
                ui.UI<RadioButton>(palette.ToString()).IsChecked=true;
                ui.InspectDay(RipeningPeriod.Index(7,13),true);
                var footerName=((StackPanel)ui.UI<WrapPanel>("SummaryPlants").Children.OfType<Button>().First().Content).Children.OfType<TextBlock>().Single();
                var expectedColor=palette==ColorPalette.DaylightBlaze?(Color)ColorConverter.ConvertFromString("#243F31"):Colors.White;
                Check(((SolidColorBrush)footerName.Foreground).Color==expectedColor &&
                    ((SolidColorBrush)ui.Text("SummaryDate").Foreground).Color==expectedColor,"legible summary text "+palette);
            }
            // Measure the complete card independently after the timeline hit-target tests.
            var card=ui.UI<Border>("HarvestDatedCard");
            var plot=ui.UI<Grid>("HarvestPlot");
            foreach(int day in new[]{RipeningPeriod.Index(7,13),RipeningPeriod.Index(2,29)}){
                ui.InspectDay(day,true);
                card.Measure(new Size(1536,Double.PositiveInfinity));
                card.Arrange(new Rect(0,0,1536,card.DesiredSize.Height));
                card.UpdateLayout();
                double plotBottom=plot.TranslatePoint(new Point(0,plot.ActualHeight),card).Y;
                var date=ui.Text("SummaryDate");
                double center=date.TranslatePoint(new Point(0,date.ActualHeight/2),card).Y;
                Check(card.ActualHeight>plotBottom&&Math.Abs(center-(plotBottom+card.ActualHeight)/2)<1.1,
                    "summary centered between graph bottom and outer card bottom "+day);
            }
            var fall=new HarvestGroup(ui.catalog,"Apple",new[]{
                new Tree{Variety="Zlati delišes",Ripening=new RipeningPeriod{StartMonth=9,StartDay=1,EndMonth=9,EndDay=14}},
                new Tree{Variety="Rdeči delišes",Ripening=RipeningPeriod.Week(9,23)},
                new Tree{Variety="Ontario",Ripening=new RipeningPeriod{StartMonth=10,StartDay=14,EndMonth=10,EndDay=28}}});
            Check(fall.Range.ToString()=="1 Sep – 28 Oct" && fall.Range.Length==58 && fall.Active.Count(d=>d)==36 &&
                !fall.Active[RipeningPeriod.Index(9,15)] && !fall.Active[RipeningPeriod.Index(10,13)] &&
                fall.Hint(RipeningPeriod.Index(10,13))=="" && fall.Hint(RipeningPeriod.Index(10,14)).Contains("Ontario"),
                "empty gaps have no tooltip while the date column keeps the full range");
            var repeated=new HarvestGroup(ui.catalog,"Apple",new[]{
                new Tree{Species="Apple",Variety="Cigančica",Ripening=RipeningPeriod.Week(7,1)},
                new Tree{Species="Apple",Variety="Rdeči jesenski kalvil",Ripening=RipeningPeriod.Week(7,1)},
                new Tree{Species="Apple",Variety="cigančica",Ripening=RipeningPeriod.Week(7,1)},
                new Tree{Species="Apple",Ripening=RipeningPeriod.Week(7,1)}});
            Check(!repeated.Overlap.Any(v=>v),"aliases, repeated varieties and unknown plants do not imply overlap");
            var mixed=new HarvestGroup(ui.catalog,"All plants",new[]{
                new Tree{Species="Apple",Variety="Same name",Ripening=RipeningPeriod.Week(9,1)},
                new Tree{Species="Pear",Variety="Same name",Ripening=RipeningPeriod.Week(9,4)}});
            Check(mixed.Overlap.Count(v=>v)==4 && mixed.Active.Count(v=>v)==10,
                "same custom variety name on different species counts as distinct");
            var crossing=new HarvestGroup(ui.catalog,"Apple",new[]{
                new Tree{Species="Apple",Variety="A",Ripening=RipeningPeriod.Week(12,28)},
                new Tree{Species="Apple",Variety="B",Ripening=RipeningPeriod.Week(12,31)},
                new Tree{Species="Apple",Variety="C",Ripening=RipeningPeriod.Week(1,2)}});
            Check(crossing.Overlap.Count(v=>v)==7 && crossing.Overlap[365] && crossing.Overlap[0] &&
                !crossing.Overlap[6] && !crossing.Overlap[364],"two and three varieties overlap only on their common days across New Year");
            var winter=new HarvestGroup(ui.catalog,"Apple",new[]{
                new Tree{Ripening=RipeningPeriod.Week(12,29)},new Tree{Ripening=RipeningPeriod.Week(1,9)}});
            Check(winter.Range.ToString()=="29 Dec – 15 Jan" && winter.Range.Length==18 && winter.Active.Count(d=>d)==14 &&
                !winter.Active[4] && winter.Active[0] && winter.Active[365],"winter summary wraps across New Year without spanning summer");
        }

        static void CheckArchive(string root,bool create)
        {
            string folder=Path.Combine(root,"archive"), zip=Path.Combine(root,"archive.zip");
            const string reason="Poškodbe zaradi vetra.\r\nZamenjava čez leto.";
            string dayFile=Path.Combine(root,"archive-day.txt");
            var legacy=Path.Combine(root,"before-archive");
            Directory.CreateDirectory(legacy);
            File.WriteAllText(Path.Combine(legacy,"orchard.json"),
                "{\"Version\":1,\"Trees\":[{\"Id\":\"11111111111111111111111111111111\",\"Species\":\"Apple\",\"Variety\":\"Gala\",\"Rootstock\":\"M9\",\"Year\":\"2020\",\"Notes\":\"Old\",\"Location\":\"Gate\",\"Status\":\"Planned\",\"Photos\":[]}]}");
            using(var old=new Store(legacy))
                Check(!old.NeedsRecovery && old.ActivePlants.Single().Status=="Planned" && old.Trees.Single().Notes=="Old",
                    "pre-archive orchard opens as active with original data");
            using(var store=new Store(folder)) {
                if(create) {
                    store.Upsert(new Tree{Species="Apple",Variety="Gala",Status="Planned",Notes="Test",Location="Gate",
                        Latitude=46,Longitude=15,Year="2020",PlantingMonth=7,Rootstock="M9",VarietyDescription="Custom",
                        Ripening=RipeningPeriod.Week(7,4)},new[]{@"..\references\fruit-icons\apple.png"});
                    store.Upsert(new Tree{Species="Pear",E=500000,N=95000},new string[0]);
                }
                var ui=new App(store);
                Action<string> click=k=>ui.Btn(k).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if(create) {
                    click("Archived");
                    ui.Input("Search").Text="zzz-no-plant";
                    foreach(var pair in new[]{"sl|Ni arhiviranih rastlin.","de|Keine archivierten Pflanzen.","en|No archived plants."}) {
                        var parts=pair.Split('|');
                        ui.ChangeLanguage(parts[0]);
                        Check(ui.list.Items.Count==0 && ui.Text("Greeting").Text==parts[1] && ui.Text("ListEmpty").Text==parts[1] &&
                            ui.Text("Prompt").Visibility==Visibility.Collapsed && ui.Btn("Start").Visibility==Visibility.Collapsed,
                            "empty archive ignores search and hides suggestions "+parts[0]);
                    }
                    click("All");
                    Check(ui.Text("Prompt").Visibility==Visibility.Visible && ui.Btn("Start").Visibility==Visibility.Visible &&
                        (string)ui.Btn("Start").Content=="Clear filters","switching from empty archive restores normal search actions");
                    ui.Input("Search").Clear();
                    click("Planned");
                    var archive=ui.Btn("BeginArchive");
                    var label=(StackPanel)archive.Content;
                    Check(label.Children.OfType<System.Windows.Shapes.Path>().Any() && label.Children.OfType<TextBlock>().Single().Text=="Archive" &&
                        System.Windows.Automation.AutomationProperties.GetName(archive)=="Archive plant" &&
                        archive.Parent==ui.UI<Border>("ArchiveFooter").Child && ui.UI<Border>("ArchiveFooter").Visibility==Visibility.Visible,
                        "fixed archive footer has folder icon, label and accessible name");
                    var trash=ui.Btn("DeleteFromCard");
                    var editorIcon=((Panel)ui.Btn("Delete").Content).Children.OfType<System.Windows.Shapes.Path>().Single();
                    var confirm=ui.Text("ConfirmCardDelete");
                    Check(trash.Parent==archive.Parent && confirm.Visibility==Visibility.Collapsed &&
                        ((StackPanel)trash.Content).Children.OfType<System.Windows.Shapes.Path>().Single().Style==editorIcon.Style &&
                        System.Windows.Automation.AutomationProperties.GetName(trash)=="Delete" && (string)trash.ToolTip=="Delete",
                        "card delete shortcut uses editor trash icon and accessible name next to archive");
                    click("DeleteFromCard");
                    Check(confirm.Visibility==Visibility.Visible && confirm.Text=="Confirm deletion" && store.Trees.Count==2 &&
                        System.Windows.Automation.AutomationProperties.GetName(trash)==confirm.Text && (string)trash.ToolTip==confirm.Text,
                        "first click expands delete without deleting");
                    click("Planted");
                    Check(ui.current.Species=="Pear" && confirm.Visibility==Visibility.Collapsed && (string)trash.ToolTip=="Delete",
                        "switching plants cancels inline deletion");
                    click("DeleteFromCard"); click("Planned");
                    Check(store.Trees.Count==2 && ui.current.Species=="Apple" && confirm.Visibility==Visibility.Collapsed,
                        "another plant needs a fresh confirmation");
                    click("DeleteFromCard"); click("Edit");
                    var editorDelete=ui.Btn("Delete");
                    var editorLabel=ui.Text("ConfirmEditorDelete");
                    Check(confirm.Visibility==Visibility.Collapsed && editorLabel.Visibility==Visibility.Collapsed &&
                        editorDelete.Style==trash.Style,"editor starts with the same unarmed trash button as the card");
                    ui.Input("NotesInput").Text="Draft note";
                    click("Delete");
                    Check(ui.editing && editorLabel.Visibility==Visibility.Visible && editorLabel.Text=="Confirm deletion" &&
                        System.Windows.Automation.AutomationProperties.GetName(editorDelete)==editorLabel.Text && store.Trees.Count==2,
                        "first editor click asks inline without deleting");
                    ui.CancelDelete();
                    Check(ui.editing && ui.Input("NotesInput").Text=="Draft note" && ui.original.Notes=="Test" &&
                        editorLabel.Visibility==Visibility.Collapsed && (string)editorDelete.ToolTip=="Delete",
                        "cancel deletion retains unsaved edits");
                    click("Delete"); ui.Mode(false);
                    Check(editorLabel.Visibility==Visibility.Collapsed && store.Trees.Count==2,"leaving editor disarms deletion");
                    ui.Edit(null); click("Delete");
                    Check(editorDelete.Visibility==Visibility.Collapsed && ui.pendingDeleteButton==null,"new plant has no delete action");
                    ui.Mode(false);
                    var plus=ui.Btn("AddPhotos");
                    Check(plus.Parent==ui.Text("PhotosHeading").Parent && ((TextBlock)plus.Content).Text=="\uE710" &&
                        System.Windows.Automation.AutomationProperties.GetName(plus)=="Add photos" && (string)plus.ToolTip=="Add photos",
                        "add photos is a labeled plus next to Photos");
                    click("BeginArchive");
                    ui.Input("ArchiveReason").Text="Cancelled reason";
                    click("CancelArchive");
                    Check(ui.current.Species=="Apple" && store.ActivePlants.Count()==2 && ui.current.ArchiveDate==null &&
                        ui.current.ArchiveReason==null,"cancel archive leaves date and reason empty");
                    Check(!Tree.ValidArchiveDate("2025-02-29") && Tree.ValidArchiveDate("2024-02-29"),"archive date checks");
                    click("BeginArchive");
                    Check(ui.Input("ArchiveReason").Text=="" && ui.win.FindName("ArchiveDate")==null &&
                        ui.win.FindName("Dead")==null,"one empty free-text field, no date or presets");
                    ui.Input("ArchiveReason").Text=reason;
                    var before=DateTime.Today;
                    click("ConfirmArchive");
                    var recorded=store.Trees.Single(t=>t.Species=="Apple").ArchiveDate;
                    Check(new[]{before,DateTime.Today}.Any(d=>d.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture)==recorded),
                        "archive records local date on confirmation");
                    File.WriteAllText(dayFile,recorded);
                    Check(ui.list.Items.Count==0 && store.Trees.Count==2,"archive removes from planned without deleting");
                    Check(ui.UI<Border>("ArchiveFooter").Visibility==Visibility.Collapsed,"empty results hide archive footer");
                    click("All"); Check(ui.list.Items.Count==1 && ui.current.Species=="Pear","All excludes archived");
                    Check(ui.UI<WrapPanel>("Photos").Children.Count==0 && ui.UI<WrapPanel>("Photos").Margin.Bottom==0 &&
                        plus.Visibility==Visibility.Visible,"empty card has no first-photo placeholder");
                    click("Planted"); Check(ui.list.Items.Count==1,"Planted only active");
                    ui.online=true; ui.DrawMarkers();
                    Check(ui.markers.Children.Count==1,"map excludes archived marker");
                    ui.online=false; ui.RenderHarvest();
                    Check(ui.Text("HarvestCount").Text.StartsWith("With ripening period: 0 of 1 ") && ui.Text("UndatedCount").Text=="1","harvest excludes archived plant");
                    click("BeginArchive"); click("ConfirmArchive");
                    var pear=store.Trees.Single(t=>t.Species=="Pear");
                    Check(!store.ActivePlants.Any() && !String.IsNullOrEmpty(pear.ArchiveDate) && pear.ArchiveReason==null,
                        "archive without reason still records date");
                    ui.RenderHarvest();
                    Check(ui.Text("UndatedCount").Text=="0","undated archive hidden");
                    store.Export(zip);
                }
                click("Archived");
                Check(ui.list.Items.Count==2,"archived filter and persistence");
                ui.Input("Search").Text="zzz-no-plant";
                foreach(var lang in new[]{"sl","de","en"}) {
                    ui.ChangeLanguage(lang);
                    Check(ui.list.Items.Count==0 && ui.Text("Greeting").Text==Lang.T("No matching plants") &&
                        ui.Text("ListEmpty").Text==Lang.T("No matching plants.") && ui.Text("Prompt").Visibility==Visibility.Visible &&
                        ui.Text("Prompt").Text==Lang.T("Try a different search or clear the filters to see all your plants.") &&
                        ui.Btn("Start").Visibility==Visibility.Visible && (string)ui.Btn("Start").Content==Lang.T("Clear filters"),
                        "nonempty archive with no matches keeps localized guidance "+lang);
                }
                ui.Input("Search").Clear();
                Check(ui.list.Items.Count==2 && ui.current.Archived && ui.UI<StackPanel>("Welcome").Visibility==Visibility.Collapsed &&
                    ui.Text("ListEmpty").Visibility==Visibility.Collapsed,"archived cards return after clearing search");
                foreach(var action in new[]{"RestorePlant","DeleteArchived"}) {
                    var button=ui.Btn(action);
                    string name=action=="RestorePlant"?"Restore plant":"Delete permanently";
                    bool hasIcon=button.Content is Viewbox || ((StackPanel)button.Content).Children.OfType<Viewbox>().Any();
                    Check(hasIcon && (string)button.ToolTip==name &&
                        System.Windows.Automation.AutomationProperties.GetName(button)==name,
                        "archive icon, tooltip and accessible name for "+name);
                }
                Check(ui.UI<Border>("ArchiveFooter").Visibility==Visibility.Collapsed && ui.Btn("AddPhotos").Visibility==Visibility.Collapsed,
                    "archived cards hide archive and add photos actions");
                click("DeleteFromCard");
                Check(store.Trees.Count==2 && ui.pendingDeleteButton==null,"card delete cannot bypass the archived plant controls");
                var shredder=ui.Btn("DeleteArchived");
                var prompt=ui.Text("ConfirmArchiveDelete");
                click("DeleteArchived");
                Check(store.Trees.Count==2 && prompt.Visibility==Visibility.Visible && prompt.Text=="Confirm deletion" &&
                    (string)shredder.ToolTip==prompt.Text && System.Windows.Automation.AutomationProperties.GetName(shredder)==prompt.Text,
                    "archive shredder asks inline on first click");
                ui.list.SelectedIndex=ui.list.SelectedIndex==0?1:0;
                Check(store.Trees.Count==2 && prompt.Visibility==Visibility.Collapsed && (string)shredder.ToolTip=="Delete permanently",
                    "switching archived records disarms shredder");
                Check(ArchiveDateLabel("2026-03-05")=="05-03-2026" && ArchiveDateLabel("2024-02-29")=="29-02-2024" &&
                    ArchiveDateLabel(null)=="","archive date label uses day-month-year and supports undated records");
                ui.Input("Search").Text="Gala";
                Check(ui.list.Items.Count==1 && ui.current.ArchiveDate==File.ReadAllText(dayFile) && ui.current.ArchiveReason==reason && ui.current.CustomArchiveReason && ui.Text("ArchiveSummary").Text.Contains(ArchiveDateLabel(ui.current.ArchiveDate)) && ui.Text("ArchiveSummary").Text.Contains(reason) &&
                    ui.current.Status=="Planned" && ui.Btn("Edit").Visibility==Visibility.Collapsed,"archived search and details");
                if(!create) {
                    click("RestorePlant");
                    click("DeleteArchived"); click("DeleteArchived");
                    Check(ui.pendingDeleteButton==null && store.Trees.Count==2,"shredder cannot delete an active plant");
                    Check(ui.filter=="All" && ui.current.Status=="Planned" && !ui.current.Archived && ui.current.ArchiveReason==null && ui.current.ArchiveDate==null && ui.current.Latitude==46 &&
                        ui.current.Notes=="Test" && ui.current.Rootstock=="M9" && ui.current.Location=="Gate" && ui.current.Ripening.HasValue &&
                        ui.current.VarietyDescription=="Custom" && ui.current.PlantingMonth==7,"restore original planned plant and details");
                    click("Archived"); click("RestorePlant");
                    Check(ui.current.Status=="Planted" && store.ActivePlants.Count()==2,"restore planted status");
                    ui.online=true; ui.DrawMarkers();
                    Check(ui.markers.Children.Count==2,"restored map markers");
                    ui.RenderHarvest();
                    Check(ui.Text("HarvestCount").Text.StartsWith("With ripening period: 1 of 2 "),"restored harvest");
                    click("DeleteFromCard"); click("DeleteFromCard");
                    Check(store.Trees.Single().Species=="Apple" && ui.current.Species=="Apple" &&
                        ui.Text("ConfirmCardDelete").Visibility==Visibility.Collapsed,"second click deletes only the selected plant and resets confirmation");
                    click("Edit"); click("Delete"); click("Delete");
                    Check(!ui.editing && store.Trees.Count==0 && ui.current==null && ui.pendingDeleteButton==null,
                        "second editor click deletes the selected record and exits the editor");
                    using(var backup=new Store(Path.Combine(root,"archive-restored"))) {
                        backup.Restore(zip);
                        var a=backup.Trees.Single(t=>t.Species=="Apple");
                        Check(backup.Trees.All(t=>t.Archived) && a.ArchiveReason==reason && a.CustomArchiveReason && a.ArchiveDate==File.ReadAllText(dayFile) &&
                            a.Status=="Planned" && File.Exists(backup.Photo(a.Photos.Single())),"archive ZIP preserves photo, status, date and reason");
                        var restored=new App(backup);
                        Action<string> press=k=>restored.Btn(k).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        press("Archived"); restored.Refresh(a.Id);
                        press("DeleteArchived"); press("DeleteArchived");
                        Check(backup.Trees.Single().Species=="Pear" && restored.current.Archived &&
                            restored.pendingDeleteButton==null && restored.Text("ConfirmArchiveDelete").Visibility==Visibility.Collapsed,
                            "second archive click deletes only selected plant and resets confirmation");
                    }
                }
            }
        }

        static void CheckPhotoUndo(string root,bool create)
        {
            string folder=Path.Combine(root,"photo-undo");
            var files=new[]{"akebia.png","almond.png","apple.png"}.Select(n=>Path.Combine(folder,n)).ToArray();
            using(var store=new Store(folder)) {
                if(create) {
                    foreach(var f in files) File.Copy(Path.Combine(@"..\references\fruit-icons",Path.GetFileName(f)),f);
                    store.Upsert(new Tree{Species="Apple",Notes="Test notes"},files);
                    store.Upsert(new Tree{Species="Pear"},new[]{files[0]});
                }
                var ui=new App(store);
                Func<Tree> apple=()=>store.Trees.Single(t=>t.Species=="Apple");
                Func<Tree> pear=()=>store.Trees.Single(t=>t.Species=="Pear");
                var names=apple().Photos.ToArray();
                if(create) {
                    Action<Button> click=b=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Func<WrapPanel> gallery=()=>ui.UI<WrapPanel>(ui.editing?"DraftPhotos":"Photos");
                    Action<int> undo=i=>click((Button)gallery().Children[i]);
                    Action<int> remove=i=>{
                        var panel=ui.UI<WrapPanel>(ui.editing?"DraftPhotos":"Photos");
                        var tile=(Grid)panel.Children[i];
                        click(tile.Children.OfType<Button>().Single(b=>
                            System.Windows.Automation.AutomationProperties.GetName(b)=="Remove photo"));
                    };
                    ui.Refresh(apple().Id);
                    Check(((ImageBrush)((Row)ui.list.SelectedItem).Preview).ImageSource==Art.Fruit("apple"),
                        "multiple personal photos do not replace the species icon");
                    remove(1);
                    Check(apple().Photos.SequenceEqual(new[]{names[0],names[2]}) && File.Exists(store.Photo(names[1])) &&
                        gallery().Children.Count==3 && gallery().Children[1] is Button && gallery().Children[2] is Grid,
                        "middle photo replaced in place and retained for undo");
                    ui.Refresh(pear().Id);
                    Check(gallery().Children.Count==1 && gallery().Children[0] is Grid,"notice stays on its own plant");
                    ui.Refresh(apple().Id);
                    undo(1);
                    Check(apple().Photos.SequenceEqual(names) && ui.current==apple() && pear().Photos.Single()==names[0],
                        "undo restores the original position on the original plant after navigation");
                    ui.Refresh(apple().Id);
                    remove(2); remove(0);
                    undo(2); undo(0);
                    Check(apple().Photos.SequenceEqual(names),"undo slots independently in removal order");
                    remove(0); remove(2);
                    ui.ExpirePhoto(ui.removedPhotos.First());
                    Check(gallery().Children.Count==2 && gallery().Children[1] is Button,"expiration closes just the earlier gap");
                    undo(1);
                    Check(apple().Photos.SequenceEqual(names.Skip(1)),"later undo accounts for closed gap");
                    store.ChangePhotos(apple(),names.ToList());
                    ui.Refresh(apple().Id);
                    ui.Edit(apple());
                    Check(ui.UI<Grid>("CardReader").Visibility==Visibility.Collapsed,"editor hides pinned archive action");
                    remove(1); undo(1);
                    Check(ui.paths.SequenceEqual(names.Select(store.Photo)),"edit draft restores order");
                    remove(0); ui.Mode(false);
                    Check(apple().Photos.SequenceEqual(names),"discarding a draft leaves photos intact");
                    ui.Edit(null); ui.AddFiles(files); remove(1); undo(1);
                    Check(ui.paths.SequenceEqual(files),"add draft restores imported paths");
                    ui.Mode(false);
                    ui.Refresh(apple().Id);
                    remove(0); remove(1);
                    ui.EndPhotoUndo();
                    Check(File.Exists(store.Photo(names[0])) && !File.Exists(store.Photo(names[1])),
                        "cleanup preserves a photo shared with another plant");
                }
                Check(apple().Photos.Count==1 && File.ReadAllBytes(store.Photo(apple().Photos.Single())).SequenceEqual(File.ReadAllBytes(files[2])) &&
                    apple().Notes=="Test notes" && pear().Photos.Count==1 && store.Trees.Count==2,
                    create?"other photos and plant records preserved":"removed photos stay removed after restart");
                Check(files.All(f=>File.ReadAllBytes(f).SequenceEqual(File.ReadAllBytes(Path.Combine(@"..\references\fruit-icons",Path.GetFileName(f))))),
                    "original imported files unchanged");
            }
        }

        static void CheckSettings(string root,bool create)
        {
            foreach(ColorPalette palette in Enum.GetValues(typeof(ColorPalette))) {
                using(var data=new Store(Path.Combine(root,"saved-"+palette))) {
                    if(create) {
                        var ui=new App(data);
                        ui.UI<RadioButton>("MossyMidnight").IsChecked=true;
                        ui.UI<RadioButton>(palette.ToString()).IsChecked=true;
                    } else {
                        var ui=new App(data);
                        Check(ui.UI<RadioButton>(palette.ToString()).IsChecked==true &&
                            data.LoadPalette()==palette,"restart with "+palette);
                    }
                }
            }
            string folder=Path.Combine(root,"theme");
            using(var store=new Store(folder)) {
                if(create) Check(store.LoadPalette()==ColorPalette.DaylightBlaze,"default palette");
                var path=Path.Combine(folder,"theme.txt");
                foreach(var old in new[]{"Light","Dark"}) {
                    File.WriteAllText(path,old);
                    var migrated=new App(store);
                    var name=old=="Light"?"DaylightBlaze":"MossyMidnight";
                    Check(migrated.UI<RadioButton>(name).IsChecked==true &&
                        migrated.win.Background.ToString()==(old=="Light"?"#FFF5F6F0":"#FF101B16") &&
                        File.ReadAllText(path)==old,"legacy "+old+" without rewriting settings");
                }
                var app=new App(store);
                Action<string> click=name=>app.Btn(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                click("Settings");
                var cards=app.UI<StackPanel>("PaletteChoices").Children.Cast<RadioButton>().ToArray();
                Check(cards.Length==3 && app.win.FindName("DarkMode")==null &&
                    app.UI<Grid>("SettingsPanel").Visibility==Visibility.Visible &&
                    app.Btn("English").IsEnabled && app.Btn("Slovenian").IsEnabled,"three palettes, language selection");
                var live=app.theme["Text"];
                foreach(var card in cards) {
                    card.IsChecked=true;
                    var preview=(SolidColorBrush[])card.Tag;
                    var brushes=new[]{"CanvasBase","Paper","Text","Green"}.Select(k=>app.theme[k].Color);
                    Check(cards.Count(c=>c.IsChecked==true)==1 && preview.Length==4 &&
                        preview.Select(b=>b.Color).SequenceEqual(brushes) && live.Color==preview[2].Color &&
                        app.win.Background.ToString()==preview[0].ToString() && store.LoadPalette().ToString()==card.Name,
                        "live UI and matching four swatches for "+card.Name);
                }
                click("CloseSettings");
                click("New");
                Check(app.editing && app.Text("EditTitle").Text=="Add plant" && app.UI<Grid>("Workspace").IsEnabled,
                    "sidebar Add plant opens editor");
            }
        }

        static void CheckGerman(string root,bool create)
        {
            string folder=Path.Combine(root,"german");
            using(var store=new Store(folder)) {
                if(create) store.Upsert(new Tree{Species="Apple",Variety="Beličnik",Notes="Planned",Location="Apple",
                    Rootstock="M9",Year="2025",PlantingMonth=7,PlantingDay=13,Ripening=RipeningPeriod.Week(7,13)},new string[0]);
                string file=Path.Combine(folder,"orchard.json");
                var originalBytes=File.ReadAllBytes(file);
                var ui=new App(store);
                Action<string> click=name=>ui.Btn(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if(create) {
                    ui.Input("SpeciesFilter").Text="Apple";
                    click("Settings"); click("German");
                    Check(ui.Input("SpeciesFilter").Text=="Apfel","German species filter");
                    click("CloseSettings");
                }
                Check(Lang.Code=="de" && store.LoadLanguage()=="de" && (string)ui.Btn("German").Tag=="active" &&
                    ui.Text("Language").Text=="Sprache" && (string)ui.Btn("TreesTab").Content=="Pflanzen" &&
                    (string)ui.Btn("Settings").ToolTip=="Einstellungen",create?"German live":"German restart");
                var fruits=ui.boxes[1].Suggestions("");
                Check(fruits.Count==75 && fruits.Select(x=>x.DisplayName).Distinct().Count()==75 &&
                    fruits.All(x=>ui.catalog.StoredFruit(x.DisplayName)==x.Name &&
                        ui.catalog.Icon(x.DisplayName)==ui.catalog.Icon(x.Name) &&
                        ui.catalog.ShowsRootstock(x.Name)==ui.catalog.ShowsRootstock(x.DisplayName)),
                    "German 75 species, stable keys, icons and rootstock rules");
                var summaries=new[]{@"..\Catalog\descriptions.tsv",@"..\Catalog\variety-details.tsv"}
                    .SelectMany(path=>File.ReadLines(path).Skip(1)).Select(line=>line.Split('\t').Last()).Distinct().ToList();
                Check(summaries.Count>0 && summaries.All(s=>Lang.Summary(s)!=s && !String.IsNullOrWhiteSpace(Lang.Summary(s))) &&
                    Lang.Summary("Private description")=="Private description","German descriptions including Saskatoon");
                Check(ui.UI<StackPanel>("SavedVariety").Children.OfType<TextBlock>().Any(x=>x.Text.StartsWith("Reift 55 Tage")) &&
                    ui.Text("Title").Text=="Apfel" && ui.Text("Notes").Text=="Planned" && ui.Text("Status").Text=="Gepflanzt" &&
                    ui.catalog.Matches(ui.current,"apfel") && ui.boxes[0].Suggestions("").First().DisplayName=="Alle Obstarten",
                    "German card, search and filter");
                click("Edit");
                Check(ui.Input("SpeciesInput").Text=="Apfel" && ui.Draft().Species=="Apple" &&
                    ui.boxes[2].Suggestions("belicnik").Any(n=>n.Name=="Beličnik") && ui.Draft().Location=="Apple",
                    "German editor, canonical species and original variety");
                click("PickRipening");
                Check(ui.Text("SecondMonth").Text=="Juli" && ui.Text("RipenLength").Text=="7 Tage","German calendar");
                click("RipenCancel");
                ui.boxes[3].Accept(ui.boxes[3].Suggestions("unveredelt").Single());
                Check(ui.Draft().Rootstock=="Lastne korenine","German own roots selection on edit");
                ui.ChangeLanguage("sl");
                Check(ui.Input("RootInput").Text=="Lastne korenine (necepljena)" && ui.Draft().Rootstock=="Lastne korenine","own roots draft language change");
                ui.ChangeLanguage("de");
                ui.Input("NotesInput").Text="Eigene Notiz";
                ui.boxes[2].Accept(ui.boxes[2].Suggestions("zufallssamling").Single());
                Check(ui.Input("RootInput").Text=="Zufallssämling" && ui.Draft().AutomaticSeedlingRootstock,"German seedling");
                ui.ChangeLanguage("sl");
                Check(ui.Input("SpeciesInput").Text=="Jablana" && ui.Input("RootInput").Text=="Naključni sejanec","German to Slovenian");
                ui.ChangeLanguage("en");
                Check(ui.Draft().Notes=="Eigene Notiz" && ui.Draft().Species=="Apple" &&
                    ui.Draft().Rootstock=="Chance seedling" && ui.Draft().AutomaticSeedlingRootstock,"English draft preserved");
                ui.ChangeLanguage("de");
                ui.Mode(false);
                ui.ShowHarvest();
                Check(ui.Text("HarvestCount").Text.Contains("1 von 1 Eintrag") && Lang.Plants(2)=="2 Pflanzen","German harvest");
                ui.Edit(null);
                ui.boxes[1].Accept(fruits.Single(x=>x.Name=="Saskatoon"));
                Check(ui.Input("RootInput").Text=="","own roots not preselected for Saskatoon");
                ui.boxes[3].Accept(ui.boxes[3].Suggestions("").First());
                Check(ui.Draft().Rootstock==Lang.OwnRoots,"Saskatoon own roots in Add plant");
                ui.boxes[1].Accept(fruits.Single(x=>x.Name=="Black currant"));
                Check(ui.Draft().Species=="Black currant" && ui.Input("SpeciesInput").Text=="Schwarze Johannisbeere" &&
                    ui.UI<StackPanel>("RootstockSection").Visibility==Visibility.Collapsed,"German Add plant and currant");
                ui.boxes[1].Accept(fruits.Single(x=>x.Name=="Pear"));
                ui.boxes[3].Accept(ui.boxes[3].Suggestions("pear seedling").Single(x=>x.Name=="Sejanec hruške"));
                Check(ui.Input("RootInput").Text=="Birnensämling" && ui.Draft().Rootstock=="Sejanec hruške","translated rootstock in Add plant");
                ui.Edit(new Tree{Species="Medlar",Rootstock="Kutina BA 29"});
                Check(ui.Input("RootInput").Text=="Quitte BA 29","translated rootstock in Edit plant");
                ui.ChangeLanguage("en");
                Check(ui.Input("RootInput").Text=="Quince BA 29" && ui.Draft().Rootstock=="Kutina BA 29","translated rootstock keeps saved value");
                ui.Input("RootInput").Text="My custom BA 29";
                ui.ChangeLanguage("sl");
                Check(ui.Draft().Rootstock=="My custom BA 29","manual rootstock preserved");
                ui.ChangeLanguage("de");
                Check(File.ReadAllBytes(file).SequenceEqual(originalBytes),"German preserves original records");
            }
            Lang.Code="en";
        }

        static void CheckLanguage(string root,bool create)
        {
            string folder=Path.Combine(root,"language");
            using(var store=new Store(folder)) {
                if(create) store.Upsert(new Tree{Species="Apple",Variety="Beličnik",Notes="Planned",Location="Apple",
                    Rootstock="M9",Year="2025",PlantingMonth=7,PlantingDay=13,Ripening=RipeningPeriod.Week(7,13)},new string[0]);
                var file=Path.Combine(folder,"orchard.json");
                var originalBytes=File.ReadAllBytes(file);
                var ui=new App(store);
                Action<string> click=name=>ui.Btn(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if(create) {
                    Check(Lang.Code=="en" && (string)ui.Btn("SetPlanted").Content=="Planted","English default");
                    ui.Input("SpeciesFilter").Text="Apple";
                    click("Settings"); click("Slovenian");
                }
                Check(Lang.Code=="sl" && store.LoadLanguage()=="sl" && (string)ui.Btn("TreesTab").Content=="Rastline" &&
                    ui.Text("Language").Text=="Jezik" && (string)ui.Btn("Settings").ToolTip=="Nastavitve" &&
                    (string)ui.Btn("SetPlanted").Content=="Posajena",create?"live Slovenian switch":"Slovenian after process restart");
                if(create) {
                    Check(ui.Input("SpeciesFilter").Text=="Jablana","translate active filter");
                    click("CloseSettings");
                }
                var catalogText=new[]{@"..\Catalog\descriptions.tsv",@"..\Catalog\variety-details.tsv"}
                    .SelectMany(path=>File.ReadLines(path).Skip(1)).Select(line=>line.Split('\t').Last()).Distinct().ToList();
                Check(catalogText.Count>0 && catalogText.All(s=>Lang.Summary(s)!=s && !String.IsNullOrWhiteSpace(Lang.Summary(s))) &&
                    Lang.Summary("Private description")=="Private description","all bundled descriptions translated, custom text unchanged");
                Check(ui.UI<StackPanel>("SavedVariety").Children.OfType<TextBlock>().Any(x=>x.Text.StartsWith("Zori 55 dni")),"Slovenian Beličnik card");
                Check(ui.Text("Title").Text=="Jablana" && ui.Text("Kind").Text=="Beličnik" &&
                    ui.Text("Notes").Text=="Planned" && ui.Text("Status").Text=="Posajena" &&
                    ui.boxes[0].Suggestions("").First().DisplayName=="Vse sadne vrste","localized card and filter, literal notes");
                var fruits=ui.boxes[1].Suggestions("");
                Check(fruits.Count==75 && fruits.All(x=>ui.catalog.StoredFruit(x.DisplayName)==x.Name &&
                    ui.catalog.Icon(x.DisplayName)==ui.catalog.Icon(x.Name) && ui.catalog.ShowsRootstock(x.Name)==ui.catalog.ShowsRootstock(x.DisplayName)),
                    "75 translated species map back to original catalog");
                click("Edit");
                Check(ui.Draft().Species=="Apple" && ui.Draft().Location=="Apple" && ui.Draft().Variety=="Beličnik" &&
                    ui.Input("SpeciesInput").Text=="Jablana" && ui.Text("EditTitle").Text=="Uredi rastlino" &&
                    ui.boxes[2].Suggestions("belicnik").Any(n=>n.Name=="Beličnik"),"Slovenian editor and variety lookup");
                click("PickRipening");
                Check(ui.Text("SecondMonth").Text=="julij" && ui.Text("RipenLength").Text=="7 dni","translated month and range");
                click("RipenCancel");
                ui.Input("NotesInput").Text="Neshranjeni zapiski";
                click("Settings"); click("English");
                Check(Lang.Code=="en" && ui.Text("EditTitle").Text=="Edit plant" && ui.Input("SpeciesInput").Text=="Apple" &&
                    ui.Draft().Notes=="Neshranjeni zapiski" && ui.Draft().Date.ToString()=="13 Jul 2025" &&
                    ui.Draft().Ripening.ToString()=="13–19 Jul","live English switch preserves draft and dates");
                click("Slovenian"); click("CloseSettings");
                ui.Mode(false);
                ui.ShowHarvest();
                Check(ui.Text("HarvestCount").Text.Contains("1 od 1 vnosa") && (string)ui.Btn("AllHarvest").Content=="Združi vse","Slovenian harvest");
                ui.Edit(null);
                ui.boxes[1].Accept(fruits.Single(x=>x.Name=="Apple"));
                ui.boxes[2].Accept(ui.boxes[2].Suggestions("nakljucni").First(x=>x.Name==SuggestBox.ChanceSeedling));
                Check(ui.Input("RootInput").Text=="Naključni sejanec" && ui.Draft().Species=="Apple" &&
                    ui.Draft().Variety=="Chance seedling" && ui.Draft().Rootstock=="Chance seedling" &&
                    ui.Draft().AutomaticSeedlingRootstock,"Slovenian seedling maps to stable data");
                ui.boxes[1].Accept(fruits.Single(x=>x.Name=="Black currant"));
                Check(ui.Draft().Rootstock=="" && ui.Input("SpeciesInput").Text=="Črni ribez","translated currant hides rootstock");
                ui.Input("VarietyInput").Text="  Moja sorta ";
                ui.Input("SpeciesInput").Text="Moja vrsta";
                ui.Input("RootInput").Text="  Moj izbor ";
                ui.ChangeLanguage("en");
                Check(ui.Input("VarietyInput").Text=="  Moja sorta " && ui.Input("SpeciesInput").Text=="Moja vrsta" &&
                    ui.Input("RootInput").Text=="  Moj izbor ","manual draft text preserved exactly");
                ui.ChangeLanguage("sl");
                Check(File.ReadAllBytes(file).SequenceEqual(originalBytes),"language switching leaves saved orchard untouched");
                if(!create) {
                    ui.ChangeLanguage("en");
                    Check(new App(store).db.LoadLanguage()=="en","return to English persists");
                }
            }
            Lang.Code="en";
        }

        static void CheckRipeningPicker(string root,bool create)
        {
            using(var store=new Store(Path.Combine(root,"picker-limit"))) {
                if(create) {
                    store.Upsert(new Tree{Species="Pear",Ripening=RipeningPeriod.Week(7,20)},new string[0]);
                    store.Upsert(new Tree{Species="Plum",Ripening=new RipeningPeriod{StartMonth=8,StartDay=1,EndMonth=12,EndDay=1}},new string[0]);
                }
                var ui=new App(store);
                Action<string> click=name=>ui.Btn(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Func<string,int,Button> cell=(key,day)=>(Button)ui.UI<Panel>(key+"Days").Children[day-1];
                Action<string,int> pick=(key,day)=>cell(key,day).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if(create) {
                    ui.Edit(null);
                    ui.Input("SpeciesInput").Text="Apple";
                    click("PickRipening");
                    Action<int> selectMonth=m=>((Button)ui.UI<Panel>("RipenMonths").Children[m-1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    for(int m=1;m<=12;m++) {
                        selectMonth(m);
                        Check(ui.Text("SecondMonth").Text==System.Globalization.CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(m),
                            "month button centers month "+m);
                    }
                    Check(ui.Text("FirstMonth").Text=="November" && ui.Text("ThirdMonth").Text=="January","December centered across year boundary");
                    pick("Second",29);
                    selectMonth(1);
                    Check(ui.Text("FirstMonth").Text=="December" && ui.Text("SecondMonth").Text=="January" &&
                        ui.Text("ThirdMonth").Text=="February" && cell("Third",29)!=null,"three consecutive months across New Year");
                    pick("Third",8);
                    Check(ui.pendingRipening.ToString()=="29 Dec – 8 Feb" && !ui.ripeningSwapped &&
                        cell("Second",31).Background==ui.theme["DateRange"],"third month selectable and intervening month highlighted");
                    click("RipenNext");
                    Check(ui.Text("FirstMonth").Text=="January" && ui.Text("ThirdMonth").Text=="March","advance one month");
                    click("RipenPrev");
                    Check(ui.Text("FirstMonth").Text=="December","return one month");
                    click("RipenStart");
                    ui.RenderRipening(5);
                    pick("Second",1);
                    ui.PickRipeningDay(8,8);
                    Check(ui.pendingRipening.Value.Length==100 && ui.Btn("RipenConfirm").IsEnabled && !ui.ripeningSwapped,"100 days accepted");
                    ui.PickRipeningDay(8,9);
                    Check(ui.pendingRipening.Value.Length>100 && !ui.Btn("RipenConfirm").IsEnabled &&
                        ui.Text("RipenHint").Text.Contains("100"),"101 days too long in both directions");
                    ui.CloseRipening(true);
                    Check(!ui.Draft().Ripening.HasValue && ui.UI<Grid>("RipeningPanel").Visibility==Visibility.Visible,"invalid range cannot reach draft");
                    click("RipenStart");
                    ui.RenderRipening(7);
                    pick("Second",26);
                    pick("Second",13);
                    Check(ui.pendingRipening.ToString()=="13–26 Jul" && ui.Text("RipenHint").Text.Contains("swapped") &&
                        cell("Second",13).Tag as string=="active" && cell("Second",25).Background==ui.theme["DateRange"] &&
                        cell("Second",26).Tag as string=="active","correct reversed dates, highlight and notify immediately");
                    click("RipenConfirm");
                    store.Upsert(ui.Draft(),ui.paths);
                    ui.Mode(false);
                }
                Check(store.Trees.Single(t=>t.Species=="Plum").Ripening.Value.Length==123,"legacy range retained");
                ui.UI<ComboBox>("PlantSort").SelectedValue="Ripening";
                ui.Refresh(store.Trees.Single(t=>t.Species=="Apple").Id);
                Check(ui.list.Items.Cast<Row>().Select(r=>r.Data.Species).SequenceEqual(new[]{"Apple","Pear","Plum"}),"Ripening time uses corrected start");
                ui.ShowHarvest();
                var first=ui.UI<Panel>("HarvestRows").Children.OfType<Grid>().First(r=>r.Tag is Tree);
                Check(((Tree)first.Tag).Species=="Apple" && first.Children.OfType<TextBlock>().Any(t=>t.Text=="13–26 Jul"),"Harvest Overview shows corrected dates in order");
                ui.Edit((Tree)first.Tag);
                click("PickRipening");
                Check(ui.pendingRipening.ToString()=="13–26 Jul" && !ui.ripeningSwapped && ui.Text("SecondMonth").Text=="July","Edit reopens corrected range without swapping");
                click("RipenCancel");
            }
        }

        static void CheckMapNavigation(string root,bool create) {
            var folder=Path.Combine(root,"map-navigation");
            var zip=Path.Combine(root,"map-navigation.zip");
            using(var store=new Store(folder)) {
                if(create) store.Upsert(new Tree{Species="Apple",Latitude=46.03,Longitude=14.52},new string[0]);
                var ui=new App(store);
                ui.DisplayMap(true);
                ui.mapView.Measure(new Size(900,510));
                ui.mapView.Arrange(new Rect(0,0,900,510));
                Action<string> click=k=>ui.Btn(k).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Action<string> search=q=>{ui.Input("GoLocation").Text=q;click("GoCenter");};
                Func<double,double,bool> centered=(lat,lon)=>(ui.FromScreen(ui.Mid)-new Point(lon,lat)).Length<1e-7;
                if(create) {
                    search("46.057908, 14.503194");
                    Check(centered(46.057908,14.503194),"decimal GPS latitude then longitude");
                    search("46°03'41.0\"N 14°30'35.0\"E");
                    Check(centered(46.06138889,14.50972222),"ASCII DMS seconds distinct from decimal example");
                    search(" 46° 03′ 41,0″ s, 14°30’35.0” w ");
                    Check(centered(-46.06138889,-14.50972222),"typographic DMS west and south");
                    search("46d03'41.0\"N 14d30'35.0\"E");
                    Check(centered(46.06138889,14.50972222),"ASCII-only DMS");
                    search("46,057908; 14,503194");
                    Check(centered(46.057908,14.503194),"semicolon-separated decimal commas");
                    search("-46.057908, -14.503194");
                    Check(centered(-46.057908,-14.503194),"negative decimal GPS");
                    foreach(var text in new[]{"460000.25, 100000.50","E = 460000.25 N = 100000.50","D96/TM E 460000.25, N 100000.50","E 460000,25 N 100000,50"}) {
                        search(text);
                        Check(ui.clickedPoint.HasValue && ui.clickedPoint.Value.Grid==new Point(460000.25,100000.50) &&
                            (MapProjection.Ground(ui.ViewCenter())-new Point(460000.25,100000.50)).Length<.01,"D96 projection "+text);
                    }
                    var previous=ui.mapCenter;
                    int zoom=ui.level;
                    foreach(var q in new[]{"46°60'0\"N 14°5'35\"E","46°25'60\"N 14°5'35\"E","46°03'41\"E 14°30'35\"N",
                        "46°03'41\"N 14°30'35\"N","90°0'1\"N 14°0'0\"E","46°0'0\"N 180°0'1\"E","90, 14","-91, 14","14, 181",
                        "100000.50, 460000.25","E 999999 N 999999","460000,100000,50","46°03'41N 14°30'35E"}) {
                        search(q);
                        Check(ui.mapCenter==previous && ui.level==zoom && !ui.clickedPoint.HasValue &&
                            ui.Text("Coordinates").Text.Length>0,"invalid coordinate does not move map "+q);
                    }
                    search("46.057908, 14.503194");
                    ui.SetView(new Point(15,46),16);
                    click("OpenBookmarks");
                    ui.Input("BookmarkName").Text="  Grič  ";
                    click("SaveBookmark");
                    Check(store.Bookmarks.Single().Name=="Grič" && Math.Abs(store.Bookmarks[0].Longitude-15)<1e-8,
                        "bookmark saves center rather than selected point");
                    ui.Input("BookmarkName").Text="grič";
                    click("SaveBookmark");
                    Check(store.Bookmarks.Count==1 && ui.Text("BookmarkError").Visibility==Visibility.Visible,"reject duplicate bookmark");
                    click("CloseBookmarks");
                    ui.SetView(new Point(14,45.8),12);
                    click("OpenBookmarks");
                    ui.EditBookmark(store.Bookmarks.Single());
                    ui.Input("BookmarkName").Text="Hrib";
                    click("SaveBookmark");
                    Check(store.Bookmarks.Single().Name=="Hrib" && store.Bookmarks[0].Zoom==16,"rename retains original zoom");
                    ui.EditBookmark(store.Bookmarks.Single());
                    ui.UI<CheckBox>("BookmarkMove").IsChecked=true;
                    click("SaveBookmark");
                    store.Save(store.Trees);
                    store.Export(zip);
                } else {
                    click("OpenBookmarks");
                    var row=(DockPanel)ui.UI<StackPanel>("BookmarkRows").Children[0];
                    ((Button)row.Children[2]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Check(centered(45.8,14) && ui.level==12 && !ui.clickedPoint.HasValue && !ui.adjustOverview,
                        "bookmark click centers at updated zoom after restart without selecting a trunk");
                    ui.DeleteBookmark(store.Bookmarks.Single());
                    Check(store.Bookmarks.Count==0,"bookmark deletion");
                    store.Restore(zip);
                    Check(store.Bookmarks.Single().Name=="Hrib" && store.Bookmarks[0].Zoom==12 &&
                        Math.Abs(store.Bookmarks[0].Latitude-45.8)<1e-7,"ZIP restores bookmark name, center and zoom");
                    string legacy=Path.Combine(root,"legacy-navigation.zip");
                    using(var f=File.Create(legacy))
                    using(var z=new ZipArchive(f,ZipArchiveMode.Create))
                    using(var w=new StreamWriter(z.CreateEntry("orchard.json").Open())) w.Write("{\"Version\":1,\"Trees\":[]}");
                    string prior=store.Restore(legacy);
                    Check(store.Bookmarks.Count==0 && !store.NeedsRecovery,"old ZIP without bookmarks");
                    store.Restore(prior);
                }
                Check(store.Trees.Single().Latitude==46.03 && store.Trees.Single().Longitude==14.52,"navigation preserves plant coordinates");
                ui.StopTiles();
            }
        }

        static void CheckHarvestFilter(string root,bool create)
        {
            string folder=Path.Combine(root,"calendar-filter");
            using(var store=new Store(folder)) {
                if(create) {
                    store.Upsert(new Tree{Species="Apple",Variety="Gala",Ripening=RipeningPeriod.Week(7,1)},new string[0]);
                    store.Upsert(new Tree{Species="Apple",Variety="Alba",Status="Planned",Ripening=RipeningPeriod.Week(7,4)},new string[0]);
                    store.Upsert(new Tree{Species="Pear",Status="Planned",Ripening=RipeningPeriod.Week(8,1)},new string[0]);
                    store.Upsert(new Tree{Species="Plum"},new string[0]);
                    store.Upsert(new Tree{Species="Pear",Status="Planned"},new string[0]);
                }
                var path=Path.Combine(folder,"orchard.json");
                var original=File.ReadAllBytes(path);
                var ui=new App(store);
                ui.ShowHarvest();
                var toggle=ui.UI<CheckBox>("ShowPlannedHarvest");
                Check(toggle.IsChecked==create && ui.inspectedHarvest.Plants.Length==(create?3:1),
                    create?"planned visible by default":"planted-only calendar after restart");
                if(!create) Check(ui.harvestMode==HarvestMode.Everything && ui.TableDayPinned,
                    "saved filter coexists with selected view and pinned day");
                foreach(HarvestMode mode in Enum.GetValues(typeof(HarvestMode))) {
                    ui.ChangeHarvestMode(mode);
                    toggle.IsChecked=true;
                    Check(ui.inspectedHarvest.Plants.Length==3 && ui.inspectedHarvest.Overlap.Any(v=>v) &&
                        ui.Text("UndatedCount").Text=="2" && ui.Text("HarvestPlannedLabel").Visibility==Visibility.Visible,
                        "planned plants return "+mode);
                    toggle.IsChecked=false;
                    ui.InspectDay(RipeningPeriod.Index(7,5),true);
                    Check(ui.inspectedHarvest.Plants.Single().Variety=="Gala" && !ui.inspectedHarvest.Planned.Any(v=>v) &&
                        ui.UI<WrapPanel>("SummaryPlants").Children.Count==1 && ui.Text("HarvestCount").Text.Contains("1 of 2") &&
                        ui.Text("UndatedCount").Text=="1" && ui.Text("HarvestPlannedLabel").Visibility==Visibility.Collapsed,
                        "calendar filters bands, selection, legend, and undated records "+mode);
                    var rows=ui.UI<Panel>("HarvestRows").Children;
                    if(mode==HarvestMode.Individual)
                        Check(rows.OfType<Grid>().Count(r=>r.Tag is Tree)==1,"one planted row");
                    if(mode==HarvestMode.Species)
                        Check(((HarvestGroup)rows.OfType<System.Windows.Controls.Primitives.ToggleButton>().Single().Tag).Plants.Length==1,
                            "planned-only species removed and mixed species filtered");
                    if(mode==HarvestMode.Everything)
                        Check(ui.Text("SummaryCounts").Text.StartsWith("1 plant "),"combined count only includes planted plants");
                }
                ui.ChangeHarvestMode(HarvestMode.Everything);
                foreach(var language in new[]{"sl","de","en"}) {
                    ui.ChangeLanguage(language);
                    var heading=(DockPanel)toggle.Parent;
                    heading.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
                    Check((string)toggle.Content==Lang.T("Show planned plants") && toggle.IsChecked==false && heading.DesiredSize.Width<=750,
                        "localized harvest filter fits "+language+" "+heading.DesiredSize.Width);
                }
                Check(original.SequenceEqual(File.ReadAllBytes(path)) && store.ActivePlants.Count()==5,
                    "calendar filter leaves all plant records intact");
                if(!create) {
                    toggle.IsChecked=true;
                    Check(!store.LoadHarvestView().HidePlanned,"turning planned plants back on persists");
                }
            }
        }

        static void CheckHarvestView(string root,bool create)
        {
            using(var legacy=new Store(Path.Combine(root,"legacy-view"))) {
                File.WriteAllText(Path.Combine(root,"legacy-view","harvest-view.json"),"{\"Grouped\":true,\"Expanded\":[\"id:apple\"]}");
                var old=legacy.LoadHarvestView();
                Check(!old.HidePlanned && old.SelectedMode==HarvestMode.Species && old.Expanded.Single()=="id:apple","legacy species preferences load");
            }
            foreach(HarvestMode mode in Enum.GetValues(typeof(HarvestMode))) {
                string folder=Path.Combine(root,"harvest-view-"+mode);
                using(var store=new Store(folder)) {
                    if(create) {
                        foreach(string species in new[]{"Apple","Pear","Plum"})
                            store.Upsert(new Tree{Species=species,Ripening=RipeningPeriod.Week(7,1)},new string[0]);
                    }
                    var before=File.ReadAllBytes(Path.Combine(folder,"orchard.json"));
                    var ui=new App(store);
                    ui.ShowHarvest();
                    if(create) Check(ui.harvestMode==HarvestMode.Individual,"first harvest visit defaults to chronological order");
                    else Check(ui.harvestMode==mode && ui.pinnedDay==0 && ui.TableDayPinned,
                        "harvest mode, pinned day and table lock after restart: "+mode);
                    ui.ChangeHarvestMode(HarvestMode.Species);
                    var headers=ui.UI<Panel>("HarvestRows").Children.OfType<System.Windows.Controls.Primitives.ToggleButton>().ToArray();
                    if(create) {
                        headers[0].IsChecked=true;
                        headers[1].IsChecked=true;
                        headers[2].IsChecked=true;
                        headers[1].IsChecked=false;
                        ui.ChangeHarvestMode(mode);
                        ui.InspectDay(0,true);
                        ui.ChangeHarvestMode(mode==HarvestMode.Everything?HarvestMode.Species:HarvestMode.Everything);
                        Check(ui.TableDayPinned && ui.selectedDay==0 && ui.UI<FrameworkElement>("HarvestPin").Visibility==Visibility.Visible,
                            "pinned day stays visible when switching views from "+mode);
                        ui.ChangeHarvestMode(mode);
                    } else {
                        Check(headers.Length==3 && headers[0].IsChecked==true && headers[1].IsChecked==false &&
                            headers[2].IsChecked==true,"individual expanded and collapsed species survive restart: "+mode);
                    }
                    Check(File.ReadAllBytes(Path.Combine(folder,"orchard.json")).SequenceEqual(before),
                        "harvest view changes leave plant records intact");
                }
            }
        }

        static void CheckHarvest(string root,bool create)
        {
            string folder=Path.Combine(root,"harvest");
            using(var store=new Store(folder)) {
                var ui=new App(store);
                Action<Button> press=b=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Action<string> click=name=>press(ui.Btn(name));
                Action<string,int> pick=(grid,index)=>press((Button)ui.UI<Panel>(grid).Children[index-1]);
                Action save=()=>{ store.Upsert(ui.Draft(),ui.paths); ui.Mode(false); };
                Func<string,Grid[]> rows=name=>ui.UI<Panel>(name).Children.Cast<Grid>().Where(r=>r.Tag is Tree).ToArray();
                Action<Grid> edit=row=>press(row.Children.OfType<Button>().Single());
                if(create) {
                    for(int i=0;i<366;i++) {
                        var date=new DateTime(2000,1,1).AddDays(i);
                        var week=RipeningPeriod.Week(date.Month,date.Day);
                        if(week.Length!=7 || week.Start!=i || week.End!=(i+6)%366 || !week.IsValid)
                            throw new Exception("Invalid week for "+date);
                    }
                    Check(!new RipeningPeriod{StartMonth=2,StartDay=30,EndMonth=3,EndDay=8}.IsValid,
                        "all annual week starts and invalid February date");
                    ui.Edit(null);
                    ui.Input("SpeciesInput").Text="Apple";
                    ui.Input("VarietyInput").Text="Gala";
                    ui.SetDraftDate(new PlantingDate{Year="2020",Month=11});
                    click("PickRipening");
                    pick("RipenMonths",7);
                    pick("SecondDays",13);
                    Check(ui.pendingRipening.ToString()=="13–19 Jul" && ui.Draft().Ripening==null,"seven inclusive days in the picker only");
                    pick("SecondDays",26);
                    Check(ui.pendingRipening.Value.Length==14 && ui.Text("RipenLength").Text=="14 days","extend period to 26 July");
                    click("RipenConfirm");
                    Check(ui.Draft().Date.ToString()=="Nov 2020" && ui.Draft().Ripening.ToString()=="13–26 Jul","planting date stays independent");
                    save();
                    foreach(var plant in new[]{
                        new Tree{Species="Pear",Variety="Conference",Ripening=RipeningPeriod.Week(7,13)},
                        new Tree{Species="Apple",Variety="Alba",Ripening=RipeningPeriod.Week(7,13)},
                        new Tree{Species="Plum",Variety="Winter",Ripening=RipeningPeriod.Week(1,2)},
                        new Tree{Species="Mulberry",Status="Planned",Latitude=46.02,Longitude=14.52},new Tree{Species="Medlar"}})
                        store.Upsert(plant,new string[0]);
                    ui.Input("Search").Text="Gala";
                    click("HarvestTab");
                    Check(rows("HarvestRows").Select(r=>((Tree)r.Tag).Variety).SequenceEqual(new[]{"Winter","Alba","Gala","Conference"}) &&
                        rows("UndatedRows").Length==2,"overview sorts ties by species and variety and ignores plant filters");
                    edit(rows("UndatedRows")[1]);
                    Check(ui.original.Species=="Mulberry" && !ui.Draft().Ripening.HasValue,"edit correct planned plant without a date");
                    click("PickRipening");
                    pick("RipenMonths",12);
                    pick("SecondDays",29);
                    Check(ui.pendingRipening.ToString()=="29 Dec – 4 Jan","seven days across New Year");
                    pick("ThirdDays",12);
                    click("RipenConfirm");
                    save();
                    Check(ui.OnHarvest && rows("HarvestRows").Length==5 && rows("UndatedRows").Length==1,"saved range moves into overview");
                    edit(rows("UndatedRows")[0]);
                    click("PickRipening");
                    pick("RipenMonths",4);
                    pick("SecondDays",29);
                    click("RipenConfirm");
                    Check(ui.Draft().Ripening.ToString()=="29 Apr – 5 May","month boundary");
                    save();
                    store.Export(Path.Combine(root,"harvest.zip"));
                    return;
                }
                click("HarvestTab");
                ui.mapPath=TestMap(root);
                click("MapTab");
                Check(!ui.OnHarvest && ui.mapImage.Source!=null && ui.Btn("MapTab").Tag as string=="active","Harvest to Garden Map");
                click("HarvestTab");
                Check(ui.OnHarvest && ui.UI<Border>("MapPage").Visibility==Visibility.Collapsed && !ui.online,"Garden Map to Harvest");
                var dated=rows("HarvestRows");
                Check(dated.Length==6 && !rows("UndatedRows").Any(),"every saved plant present on restart");
                var last=dated.Last();
                var period=((Tree)last.Tag).Ripening.Value;
                Check(((Tree)last.Tag).Latitude==46.02 && ((Tree)last.Tag).Longitude==14.52 && !((Tree)last.Tag).E.HasValue,
                    "editing ripening preserves original coordinates");
                Check(period.ToString()=="29 Dec – 12 Jan" && period.Length==15 && period.Contains(0) && !period.Contains(12),
                    "extended New Year period after restart");
                var winter=last.Children.OfType<HarvestTimeline>().Single();
                var july=dated[3].Children.OfType<HarvestTimeline>().Single();
                foreach(int width in new[]{300,976}) {
                    foreach(var timeline in new[]{winter,july}) {
                        timeline.Measure(new Size(width,42));
                        timeline.Arrange(new Rect(0,0,width,42));
                        timeline.UpdateLayout();
                    }
                    Func<HarvestTimeline,int,bool> hit=(timeline,index)=>
                        VisualTreeHelper.HitTest(timeline,new Point((index+.5)*width/366,21))!=null;
                    Check(Enumerable.Range(0,366).All(i=>hit(winter,i)==(i<12 || i>=363)) &&
                        Enumerable.Range(0,366).All(i=>hit(july,i)==(i>=194 && i<208)),
                        "weekly grid keeps exact day hit targets across New Year and July at width "+width);
                    Check(VisualTreeHelper.HitTest(july,new Point(200.5*width/366,4))==null,
                        "no tooltip above the green band at width "+width);
                }
                Check((string)winter.ToolTip=="29 Dec – 12 Jan · 15 days" && (string)july.ToolTip=="13 Jul – 26 Jul · 14 days",
                    "harvest tooltips show both dates and inclusive duration");
                CheckHarvestGroups(ui);
                edit(rows("HarvestRows")[3]);
                click("PickRipening");
                Check(ui.pendingRipening.ToString()=="13–26 Jul" && ui.draftDate.ToString()=="Nov 2020","reopen extended range without altering planting month");
                pick("SecondDays",31);
                click("RipenCancel");
                Check(ui.Draft().Ripening.ToString()=="13–26 Jul","cancel preserves saved range");
                click("PickLocation");
                click("CancelPick");
                Check(ui.editing && !ui.picking && ui.Draft().Ripening.ToString()=="13–26 Jul" &&
                    ui.Draft().Date.ToString()=="Nov 2020","map cancel preserves both dates in Harvest edit");
                click("PickRipening");
                click("RipenClear");
                save();
                ui.ChangeHarvestMode(HarvestMode.Species);
                var remaining=ui.UI<Panel>("HarvestRows").Children.OfType<System.Windows.Controls.Primitives.ToggleButton>()
                    .Select(b=>(HarvestGroup)b.Tag).Single(g=>g.Species=="Apple");
                Check(remaining.Range.ToString()=="13–19 Jul" && remaining.Plants.Length==1 && rows("UndatedRows").Length==1,
                    "undated plant excluded from its species range");
                ui.ChangeHarvestMode(HarvestMode.Individual);
                Check(ui.OnHarvest && rows("HarvestRows").Length==5 && ((Tree)rows("UndatedRows").Single().Tag).Variety=="Gala",
                    "clear moves plant back to missing dates");
                click("TreesTab");
                Check(!ui.OnHarvest && ui.list.Items.Count==6,"Plants tab remains available");
            }
            if(!create) using(var reopened=new Store(folder)) {
                Check(!reopened.Trees.Single(t=>t.Variety=="Gala").Ripening.HasValue,"cleared range stays empty on disk");
                reopened.Restore(Path.Combine(root,"harvest.zip"));
                Check(reopened.Trees.Single(t=>t.Variety=="Gala").Ripening.ToString()=="13–26 Jul","backup restores full range");
            }
        }

        static void CheckPlantingDates(string root,bool create)
        {
            string folder=Path.Combine(root,"planting-dates");
            string backup=Path.Combine(root,"planting-dates.zip");
            var expected=new[]{"","2026","Nov 2026","15 Nov 2026"};
            using(var store=new Store(folder)) {
                var ui=new App(store);
                Action<string> click=name=>ui.Btn(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var years=ui.UI<ListBox>("DateYears");
                Func<string,Button[]> buttons=name=>ui.UI<Panel>(name).Children.Cast<Button>().ToArray();
                if(create) {
                    for(int i=0;i<expected.Length;i++) {
                        ui.Edit(null);
                        ui.Input("SpeciesInput").Text="Apple";
                        ui.Input("PlaceInput").Text=i.ToString();
                        click("PickDate");
                        Check(years.SelectedItem==null && !ui.Btn("DateConfirm").IsEnabled,"empty picker has no default year");
                        if(i==0) click("DateCancel");
                        else {
                            years.SelectedItem=2026;
                            if(i>=2) buttons("DateMonths")[10].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            if(i==3) buttons("DateDays")[14].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            click("DateConfirm");
                        }
                        var tree=ui.Draft();
                        Check(tree.Date.ToString()==expected[i] && tree.Year==(i==0?"":"2026") &&
                            tree.PlantingMonth==(i>=2?(int?)11:null) && tree.PlantingDay==(i==3?(int?)15:null),
                            "draft stores only selected components: "+expected[i]);
                        store.Upsert(tree,ui.paths);
                        ui.Mode(false);
                    }
                    store.Export(backup);
                    return;
                }
                Check(!store.NeedsRecovery && store.Trees.Count==4,"four planting precisions loaded after restart");
                foreach(var tree in store.Trees) {
                    ui.Refresh(tree.Id,true);
                    Check(ui.UI<Border>("RootstockFact").Visibility==Visibility.Collapsed,"empty rootstock hidden in card header");
                    string label=expected[Int32.Parse(tree.Location)];
                    Check(ui.Text("PlantingValue").Text==label &&
                        (ui.UI<Border>("PlantingFact").Visibility==Visibility.Visible)==(label!="") &&
                        ui.Text("LocationValue").Text==tree.Location && ui.UI<Border>("LocationFact").BorderThickness.Left==(label==""?0:1),
                        "restored planting date and location separator on card: "+label);
                    ui.Edit(tree);
                    Check((string)ui.Btn("PickDate").Content==label && ui.MayDiscard(),"edit retains date: "+label);
                    ui.Mode(false);
                }
                ui.Edit(store.Trees.Single(t=>t.PlantingDay.HasValue));
                click("PickDate");
                years.SelectedItem=2024;
                buttons("DateMonths")[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(buttons("DateDays").Length==29 && ui.pendingDate.Day==null,"leap February without an assumed day");
                buttons("DateDays")[28].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                years.SelectedItem=2025;
                Check(ui.pendingDate.ToString()=="2025","changing year resets finer selections");
                click("DateCancel");
                Check(ui.Draft().Date.ToString()=="15 Nov 2026","cancel preserves original date");
                click("PickDate");
                click("DateMonthOnly");
                Check(ui.pendingDate.ToString()=="Nov 2026","remove only the day");
                click("DateYearOnly");
                Check(ui.pendingDate.ToString()=="2026","remove only the month");
                click("DateClear");
                Check(ui.Draft().Date.ToString()=="","clear removes all date components");
                Check(!new PlantingDate{Year="2025",Month=2,Day=29}.IsValid &&
                    !new PlantingDate{Year="",Month=3}.IsValid && !new PlantingDate{Year="2026",Day=1}.IsValid,
                    "reject impossible dates and missing parent components");
                store.Save(new System.Collections.Generic.List<Tree>());
                store.Restore(backup);
                Check(store.Trees.OrderBy(t=>t.Location).Select(t=>t.Date.ToString()).SequenceEqual(expected),
                    "backup restores every date precision");
            }
        }
        static void CheckChanceSeedling(string root,bool create)
        {
            using(var store=new Store(Path.Combine(root,"seedlings"))) {
                var ui=new App(store);
                var species=ui.Input("SpeciesInput");
                var variety=ui.boxes[2];
                var stock=ui.Input("RootInput");
                var section=ui.UI<StackPanel>("RootstockSection");
                const string seed="Chance seedling";
                Action<SuggestBox,string> pick=(box,name)=>box.Accept(box.Suggestions(name).Single(x=>x.Name==name));
                if(create) {
                    ui.Edit(null);
                    Check(ui.catalog.Search("","S","").All(fruit=>{
                        species.Text=fruit.Name;
                        return variety.Suggestions("").Count(x=>x.Name==seed)==1 &&
                            !ui.catalog.Search(fruit.Name,"V",seed).Any(x=>x.Name==seed);
                    }),"Chance seedling appears once per species, outside the cultivar catalog");
                    ui.Mode(false);
                    foreach(string test in new[]{"automatic","manual","retyped","currant"}) {
                        ui.Edit(null);
                        ui.Input("PlaceInput").Text=test;
                        species.Text=test=="currant"?"Red currant":"Apple";
                        variety.Accept(variety.Suggestions("seedl").Single(x=>x.Name==seed));
                        if(test=="currant") {
                            Check(section.Visibility==Visibility.Collapsed && stock.Text=="","currant seedling has no rootstock input");
                        } else {
                            Check(stock.Text==seed && ui.Draft().AutomaticSeedlingRootstock,"apple seedling sets rootstock");
                            if(test=="manual") pick(ui.boxes[3],"M9");
                            if(test=="retyped") { stock.Clear(); stock.Text=seed; }
                        }
                        store.Upsert(ui.Draft(),ui.paths);
                        ui.Mode(false);
                    }
                    return;
                }
                Check(store.Trees.Count==4,"seedlings restored after restart");
                foreach(var tree in store.Trees.ToArray()) {
                    ui.Edit(tree);
                    bool currant=tree.Location=="currant";
                    string expected=currant?"":tree.Location=="manual"?"M9":seed;
                    Check(tree.Variety==seed && ui.Input("VarietyInput").Text==seed && tree.Rootstock==expected &&
                        stock.Text==expected && tree.AutomaticSeedlingRootstock==(tree.Location=="automatic") &&
                        section.Visibility==(currant?Visibility.Collapsed:Visibility.Visible),"reopened seedling: "+tree.Location);
                    string named=currant?"Rovada":"Gala";
                    pick(variety,named);
                    Check(stock.Text==(tree.Location=="automatic"?"":expected) && !ui.Draft().AutomaticSeedlingRootstock,
                        "changing variety clears only automatic rootstock: "+tree.Location);
                    pick(variety,seed);
                    Check(currant ? section.Visibility==Visibility.Collapsed && ui.Draft().Rootstock=="" :
                        stock.Text==seed,"select seedling again in Edit plant: "+tree.Location);
                    ui.Mode(false);
                }
            }
        }
        static void CheckDescription(string root,bool create)
        {
            string folder=Path.Combine(root,"plant-description"), backup=folder+".zip";
            const string text="Čvrst plod · süß\r\n\r\nDrugi odstavek <b> & 🍎";
            using(var store=new Store(folder)) {
                var app=new App(store);
                if(create) {
                    app.Edit(null);
                    app.Input("SpeciesInput").Text="Apple";
                    app.Input("VarietyInput").Text="Beličnik";
                    Check(app.UI<StackPanel>("DescriptionEditor").Visibility==Visibility.Collapsed,"description hidden on Add");
                    app.Btn("ToggleDescription").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Check(app.UI<StackPanel>("DescriptionEditor").Visibility==Visibility.Visible && app.Input("DescriptionInput").Tag==null,"pencil opens description without hint");
                    Check(app.Input("DescriptionInput").Text.Contains("55 days") && app.Draft().VarietyDescription=="","reference prefilled without manual override");
                    app.Btn("ToggleDescription").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Check(app.Draft().VarietyDescription=="" && app.UI<StackPanel>("DraftVariety").Children.OfType<DockPanel>().Any(),"untouched description retains references");
                    app.Btn("ToggleDescription").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    app.Input("VarietyInput").Text="Unlisted apple";
                    Check(app.Input("DescriptionInput").Text=="","unknown variety clears unedited reference");
                    app.Input("VarietyInput").Text="Beličnik";
                    Check(app.Input("DescriptionInput").Text.Contains("55 days"),"prefill follows variety");
                    app.Input("DescriptionInput").Text=text;
                    app.Btn("ToggleDescription").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Check(app.Draft().VarietyDescription==text,"hiding description preserves draft");
                    var preview=app.UI<StackPanel>("DraftVariety");
                    Check(preview.Visibility==Visibility.Visible && preview.Children.OfType<TextBlock>().Last().Text==text,"first close previews unsaved description");
                    app.Input("NotesInput").Text="Separate notes";
                    store.Upsert(app.Draft(),app.paths);
                    app.Mode(false);
                    app.Edit(null);
                    Check(app.Input("DescriptionInput").Text=="","new plant starts without a manual description");
                    store.Upsert(new Tree{Species="Apple",Variety="Beličnik"},new string[0]);
                    app.Mode(false);
                    store.Export(backup);
                }
                var mine=store.Trees.Single(t=>t.Notes=="Separate notes");
                var other=store.Trees.Single(t=>t.Id!=mine.Id);
                Func<string[]> visible=()=>app.UI<StackPanel>("SavedVariety").Children.OfType<TextBlock>().Select(x=>x.Text).ToArray();
                app.Refresh(mine.Id,true);
                Check(mine.VarietyDescription==text && visible().Last()==text && app.Text("Notes").Text==mine.Notes,
                    create?"plain text and paragraphs on card":"description and notes after restart");
                foreach(var lang in new[]{"sl","de","en"}) {
                    app.ChangeLanguage(lang);
                    Check(visible().First().Contains(Lang.T("Added by user")) && visible().Last()==text,"local description unmodified "+lang);
                }
                app.Refresh(other.Id,true);
                Check(other.VarietyDescription=="" && visible().Any(v=>v.Contains("55 days")),"same cultivar on another plant uses catalog");
                app.Edit(mine);
                Check(app.UI<StackPanel>("DescriptionEditor").Visibility==Visibility.Collapsed && app.Draft().VarietyDescription==text,"hidden description retained on Edit");
                app.Btn("ToggleDescription").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(app.Input("DescriptionInput").Text==text && app.Input("DescriptionInput").AcceptsReturn,"multiline description reopens");
                app.Input("DescriptionInput").Clear();
                Check(app.UI<StackPanel>("DraftVariety").Visibility==Visibility.Visible,"clearing shows catalog in editor");
                app.Btn("ToggleDescription").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var draftPanel=app.UI<StackPanel>("DraftVariety");
                Check(draftPanel.Visibility==Visibility.Visible && draftPanel.Children.OfType<TextBlock>().Any(x=>x.Text.Contains("55 days")),"close empty editor restores source");
                app.Btn("ToggleDescription").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                app.Input("DescriptionInput").Text=text+" changed";
                app.Btn("ToggleDescription").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(draftPanel.Visibility==Visibility.Visible && draftPanel.Children.OfType<TextBlock>().Last().Text==text+" changed","close previews edited description before save");
                app.Input("DescriptionInput").Clear();
                if(!create) {
                    store.Upsert(app.Draft(),app.paths);
                    app.Mode(false);
                    app.Refresh(mine.Id,true);
                    Check(visible().Any(v=>v.Contains("55 days")) && app.Text("Notes").Text=="Separate notes","clear restores catalog without changing notes");
                    store.Restore(backup);
                    app.Refresh(mine.Id,true);
                    Check(store.Trees.Count==2 && visible().Last()==text && app.Text("Notes").Text=="Separate notes" &&
                        store.Trees.Single(t=>t.Id==other.Id).VarietyDescription=="","restore per-plant description and paragraphs from ZIP");
                }
            }
        }

        static void CheckUserOptions(string root)
        {
            string folder=Path.Combine(root,"options-"+Guid.NewGuid().ToString("N"));
            string zip=folder+".zip";
            string legacy=folder+"-legacy.zip";
            using(var z=new ZipArchive(File.Create(legacy),ZipArchiveMode.Create))
            using(var output=z.CreateEntry("orchard.json").Open())
                new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(OrchardFile)).WriteObject(output,
                    new OrchardFile{Trees={new Tree{Species="Apple",Variety="Legacy cultivar 77",Rootstock="M9"}}});
            using(var old=new Store(folder+"-old")) {
                old.Restore(legacy);
                Check(old.UserOptions.Single().Name=="Legacy cultivar 77" && old.Trees.Single().Rootstock=="M9","recover custom choices from legacy plants");
            }
            using(var store=new Store(folder)) {
                var app=new App(store);
                app.Edit(null);
                app.Input("SpeciesInput").Text="Apple";
                app.Input("VarietyInput").Text="Cancelled 118";
                app.Mode(false);
                Check(!app.boxes[2].Suggestions("Cancelled 118").Any() && store.UserOptions.Count==0,"discarded draft adds no choice");
                bool failed=false;
                try {store.Upsert(new Tree{Species="Apple",Variety="Bad save",Year="abc"},new string[0]);}
                catch(InvalidDataException) {failed=true;}
                Check(failed && store.UserOptions.Count==0,"failed save adds no choice");
                app.Edit(null);
                app.Input("SpeciesInput").Text="Apple";
                app.Input("VarietyInput").Text="  Orchard   Žarek 77  ";
                app.Input("RootInput").Text="Custom stock 77";
                store.Upsert(app.Draft(),app.paths);
                app.Mode(false);
                var apple=store.Trees.Single();
                app.Edit(apple);
                Check(app.boxes[2].Suggestions("zarek 77").Single().Subtitle=="User added" &&
                    app.boxes[3].Suggestions("stock77").Single().Subtitle=="User added","edit finds saved custom choices");
                app.Mode(false);
                store.Upsert(new Tree{Species="Jablana",Variety="ORCHARD ŽAREK  77",Rootstock="CUSTOM   STOCK 77"},new string[0]);
                store.Upsert(new Tree{Species="Apple",Variety="  gALA ",Rootstock="m 9"},new string[0]);
                store.Upsert(new Tree{Species="Apple",Variety=SuggestBox.ChanceSeedling,Rootstock=SuggestBox.ChanceSeedling},new string[0]);
                store.Upsert(new Tree{Species="Apple",Variety="Beličnik",Rootstock="Unknown"},new string[0]);
                store.Upsert(new Tree{Species="Apple",Variety="Naključni sejanec",Rootstock="Unbekannt"},new string[0]);
                Check(store.UserOptions.Count==2,"no duplicate user, catalog or special choices");
                store.Upsert(new Tree{Species="Local fruit 77",Variety="Local cultivar 77"},new string[0]);
                store.Save(new System.Collections.Generic.List<Tree>());
                store.Export(zip);
            }
            foreach(bool restore in new[]{false,true}) using(var store=new Store(restore?folder+"-restored":folder)) {
                var app=new App(store);
                if(restore) store.Restore(zip);
                app.Refresh(null,true);
                app.Edit(null);
                app.Input("SpeciesInput").Text="Apple";
                var choice=app.boxes[2].Suggestions("zarek 77").Single();
                app.boxes[2].Accept(choice);
                app.boxes[3].Accept(app.boxes[3].Suggestions("stock 77").Single());
                Check(store.Trees.Count==0 && choice.Subtitle=="User added" && app.Draft().Variety=="Orchard Žarek 77" &&
                    app.Draft().Rootstock=="Custom stock 77","select plain names after deletion and "+(restore?"restore":"restart"));
                app.Input("SpeciesInput").Text="Pear";
                Check(!app.boxes[2].Suggestions("zarek 77").Any() && !app.boxes[3].Suggestions("stock 77").Any(),"no apple choices for pear");
                app.Input("SpeciesInput").Text="Black currant";
                Check(!app.boxes[3].Suggestions("").Any(),"hidden rootstock has no suggestions");
                var custom=app.boxes[1].Suggestions("local fruit 77").Single();
                app.boxes[1].Accept(custom);
                Check(custom.DisplayAliases=="User added" && app.boxes[2].Suggestions("local cultivar 77").Single().UserAdded &&
                    app.boxes[0].Suggestions("").Count==1,"remembered species stays out of empty orchard filter");
                foreach(string code in new[]{"sl","de","en"}) {
                    Lang.Code=code;
                    Check(choice.Subtitle==(code=="sl"?"Dodal uporabnik":code=="de"?"Vom Nutzer hinzugefügt":"User added"),"localized user label "+code);
                }
            }
        }

        static void CheckRemovedOptions(string root)
        {
            string folder=Path.Combine(root,"remove-"+Guid.NewGuid().ToString("N"));
            string backup=folder+".zip";
            using(var store=new Store(folder)) {
                var app=new App(store);
                var apple=new Tree{Species="Apple",Variety="Typo 339",Rootstock="Root 339"};
                var custom=new Tree{Species="Local fruit 339"};
                store.Upsert(apple,new string[0]);
                store.Upsert(custom,new string[0]);
                store.Upsert(new Tree{Species="Pear",Variety=apple.Variety},new string[0]);
                app.Refresh(apple.Id,true);
                app.Edit(apple);
                var variety=app.boxes[2];
                var stock=app.boxes[3];
                Check(!store.RemoveSuggestion(variety.Suggestions("Gala").First(x=>x.Name=="Gala")) &&
                    !stock.Suggestions("").Any(x=>!x.UserAdded && x.CanRemove) &&
                    !app.boxes[1].Suggestions("Apple").Any(x=>x.CanRemove),"built-in suggestions protected");
                var choice=variety.Suggestions("Typo 339").Single();
                Check(store.RemoveSuggestion(choice) && !store.RemoveSuggestion(choice) &&
                    !variety.Suggestions("Typo 339").Any() && stock.Suggestions("Root 339").Single().CanRemove,
                    "remove only the selected option");
                Check(store.RemoveSuggestion(stock.Suggestions("Root 339").Single()) &&
                    store.RemoveSuggestion(app.boxes[1].Suggestions("Local fruit 339").Single()) &&
                    !app.boxes[1].Suggestions("Local fruit 339").Any() &&
                    !app.boxes[0].Suggestions("Local fruit 339").Single().CanRemove,"removed species stays in orchard filter only");
                Check(app.Draft().Variety==apple.Variety && app.Draft().Rootstock==apple.Rootstock &&
                    app.Draft().Variety=="Typo 339" && app.Draft().Rootstock=="Root 339","remove preserves saved and draft values");
                app.Input("NotesInput").Text="Unrelated change";
                store.Upsert(app.Draft(),app.paths);
                store.Upsert(custom,new string[0]);
                store.Export(backup);
            }
            foreach(bool restore in new[]{false,true}) using(var store=new Store(restore?folder+"-copy":folder)) {
                if(restore) store.Restore(backup);
                var app=new App(store);
                app.Edit(store.Trees.Single(x=>x.Species=="Apple"));
                Check(!app.boxes[2].Suggestions("Typo 339").Any() && !app.boxes[3].Suggestions("Root 339").Any() &&
                    !app.boxes[1].Suggestions("Local fruit 339").Any() && app.Draft().Variety=="Typo 339" &&
                    app.Draft().Rootstock=="Root 339","removed choices stay gone after edit and "+(restore?"restore":"restart"));
                app.Input("SpeciesInput").Text="Pear";
                Check(app.boxes[2].Suggestions("Typo 339").Single().CanRemove,"same name on another species survives");
                store.Upsert(new Tree{Species="Apple",Variety="Typo 339"},new string[0]);
                app.Input("SpeciesInput").Text="Apple";
                Check(app.boxes[2].Suggestions("Typo 339").Single().CanRemove,"deliberate new entry can reinstate suggestion");
            }
        }

        static void CheckRootstock(App ui,string root)
        {
            var section=ui.UI<StackPanel>("RootstockSection");
            var year=ui.UI<StackPanel>("YearSection");
            var species=ui.Input("SpeciesInput");
            var input=ui.Input("RootInput");
            Func<bool> hidden=()=>section.Visibility==Visibility.Collapsed &&
                Grid.GetColumn(year)==0 && Grid.GetColumnSpan(year)==3 && ui.Draft().Rootstock=="";
            Func<bool> shown=()=>section.Visibility==Visibility.Visible &&
                Grid.GetColumn(year)==2 && Grid.GetColumnSpan(year)==1;
            var apple=new Tree{Species="Apple",Rootstock="M9"};
            string folder=Path.Combine(root,"rootstock-"+Guid.NewGuid().ToString("N"));
            using(var store=new Store(folder)) {
                store.Upsert(apple,new string[0]);
                foreach(var source in new Tree[]{null,apple}) {
                    string mode=source==null?"Add plant":"Edit plant";
                    ui.Edit(source);
                    Check(shown(),mode+" initial rootstock layout");
                    species.Text="Apple";
                    input.Text="M9";
                    Check(shown() && ui.Draft().Rootstock=="M9",mode+" apple rootstock");
                    species.Text="Red currant";
                    Check(hidden(),mode+" currant hides rootstock and expands year");
                    species.Text="Jablana";
                    Check(shown() && ui.Draft().Rootstock=="M9",mode+" apple restores rootstock");
                    foreach(string fruit in new[]{"Black currant","Beli ribez","Cranberry","Brusnica","Lingonberry"}) {
                        species.Text=fruit;
                        Check(hidden(),mode+" hidden for "+fruit);
                    }
                    species.Text="Apple";
                    species.Text="Red currant";
                    store.Upsert(ui.Draft(),ui.paths);
                    ui.Mode(false);
                }
            }
            using(var saved=new Store(folder)) {
                Check(saved.Trees.Count==2 && saved.Trees.All(t=>t.Species=="Red currant" && t.Rootstock==""),
                    "new and edited currants persisted without apple rootstock");
                ui.Edit(saved.Trees.First());
                Check(hidden(),"reopened currant hides rootstock");
                ui.Edit(new Tree{Species="Cranberry",Rootstock="Unknown"});
                Check(hidden() && ui.MayDiscard(),"legacy cranberry opens without a false change");
                species.Text="Hazelnut";
                Check(shown(),"hazelnut keeps rootstock");
                species.Text="Custom test species";
                Check(shown(),"unlisted species keeps rootstock");
                ui.Mode(false);
            }
        }
        static int CheckWebViewDataBridge(string folder)
        {
            var app=new Application();
            var dispatcher=System.Windows.Threading.Dispatcher.CurrentDispatcher;
            var frame=new System.Windows.Threading.DispatcherFrame();
            Exception failure=null;
            dispatcher.BeginInvoke(new Action(async ()=>{
                Window host=null;
                Microsoft.Web.WebView2.Core.CoreWebView2Controller controller=null;
                try {
                    var env=await ClssViewer.CreateEnvironment(folder);
                    host=new Window{ShowInTaskbar=false,ShowActivated=false,WindowStyle=WindowStyle.None,Opacity=0,Width=100,Height=100};
                    host.Show();
                    controller=await env.CreateCoreWebView2ControllerAsync(new System.Windows.Interop.WindowInteropHelper(host).Handle);
                    controller.Bounds=new System.Drawing.Rectangle(0,0,100,100);
                    var web=controller.CoreWebView2;
                    var completed=new System.Threading.Tasks.TaskCompletionSource<bool>();
                    web.NavigationCompleted+=(sender,e)=>completed.TrySetResult(e.IsSuccess);
                    web.NavigateToString("<html><head><title>OrchardBridgeTest</title></head><body>Offline test</body></html>");
                    var result=await System.Threading.Tasks.Task.WhenAny(completed.Task,System.Threading.Tasks.Task.Delay(15000));
                    if(result!=completed.Task||!completed.Task.Result)throw new IOException("WebView2 local HTML did not load.");
                    string title=await web.ExecuteScriptAsync("document.title");
                    string data=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Data");
                    string managed=typeof(Microsoft.Web.WebView2.Core.CoreWebView2Environment).Assembly.Location;
                    var native=System.Diagnostics.Process.GetCurrentProcess().Modules.Cast<System.Diagnostics.ProcessModule>().Single(m=>String.Equals(m.ModuleName,BridgeResources.Native,StringComparison.OrdinalIgnoreCase));
                    Check(title=="\"OrchardBridgeTest\""&&String.Equals(managed,Path.Combine(data,BridgeResources.Managed),StringComparison.OrdinalIgnoreCase)&&
                        String.Equals(native.FileName,Path.Combine(data,BridgeResources.Native),StringComparison.OrdinalIgnoreCase),
                        "actual WebView2 controller loads local HTML using both DLLs from Data");
                }catch(Exception e){failure=e;}
                finally {if(controller!=null)controller.Close();if(host!=null)host.Close();frame.Continue=false;}
            }));
            var deadline=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(45)};
            deadline.Tick+=(s,e)=>{deadline.Stop();failure=new TimeoutException("WebView2 smoke-test timeout.");frame.Continue=false;};
            deadline.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);deadline.Stop();
            if(failure!=null)throw failure;
            return 0;
        }
        static void CheckPhotoRecovery(string root)
        {
            string folder=Path.Combine(root,"recovery-"+Guid.NewGuid().ToString("N"));
            using(var data=new Store(folder)) {
                string incoming=Path.Combine(folder,"clean.zip");
                data.Upsert(new Tree{Species="Apple",Variety="Original"},new string[0]);
                data.Export(incoming);
                data.Upsert(new Tree{Species="Apple",Variety="Gala",Notes="Test čšž"},
                    new[]{@"..\Catalog\species-photos\apple.jpg",@"..\Catalog\species-photos\pear.jpg",
                        @"..\Catalog\species-photos\plum.jpg"});
                string same=Path.Combine(folder,"with-photos.zip");
                data.Export(same);
                var names=data.Trees.Last().Photos.ToArray();
                string journal=Path.Combine(folder,"orchard.json");
                byte[] original=File.ReadAllBytes(journal);
                File.Delete(data.Photo(names[0]));
                File.WriteAllText(data.Photo(names[1]),"damaged");
                bool refused=false;
                try { data.Export(Path.Combine(folder,"strict.zip")); } catch(InvalidDataException) { refused=true; }
                Check(refused,"manual exports remain strict when a local photo is missing");
                bool cancelled=false;
                try { data.Restore(same,()=>false); } catch(OperationCanceledException) { cancelled=true; }
                Check(cancelled && original.SequenceEqual(File.ReadAllBytes(journal)) &&
                    !File.Exists(data.Photo(names[0])) && File.ReadAllText(data.Photo(names[1]))=="damaged" &&
                    File.Exists(data.Photo(names[2])) && !Directory.GetFiles(Path.Combine(folder,"Photos"),"*.tmp").Any(),
                    "cancel recovery without changing the open garden or its photos");
                int prompts=0;
                string safety=data.Restore(incoming,()=>{prompts++;return true;});
                Check(prompts==1 && data.Trees.Single().Variety=="Original","confirm once for missing and damaged photos");
                using(var stream=File.OpenRead(safety)) using(var archive=new ZipArchive(stream,ZipArchiveMode.Read)) {
                    Check(archive.GetEntry("Recovery/original-orchard.json")!=null &&
                        archive.GetEntry("Recovery/Photos/"+names[1])!=null,"keep previous photo links and damaged bytes separately");
                }
                data.Restore(safety);
                Check(data.Trees.Count==2 && data.Trees.Last().Notes=="Test čšž" &&
                    data.Trees.Last().Photos.Single()==names[2] && File.Exists(data.Photo(names[2])),
                    "recovery backup restores every plant and all available photos");
            }
        }

        [STAThread] public static int Main(string[] args)
        {
            try {
                BridgeResources.Initialize(AppDomain.CurrentDomain.BaseDirectory,true); if(args.Length==2&&args[0]=="--webview-bridge-smoke")return CheckWebViewDataBridge(args[1]); if(args.Length==1 && args[0]=="--check-update-live") {
                    var release=OrchardUpdater.CheckAsync().GetAwaiter().GetResult();
                    OrchardUpdater.Asset(release,release.ZipName,1024L*1024*1024);
                    OrchardUpdater.Asset(release,"SHA256SUMS.txt",16384);
                    Console.WriteLine("GitHub latest: "+release.Tag+"; installed: "+ReleaseVersion+"; update available: "+OrchardUpdater.IsNewer(release,ReleaseVersion));
                    return 0;
                }
                var app=new Application();
                string root=args[1];
                Console.WriteLine("Process "+System.Diagnostics.Process.GetCurrentProcess().Id+" in "+root);
                string source=Path.Combine(root,"sample.png");
                string zip=Path.Combine(root,"backup.zip");
                using(var data=new Store(Path.Combine(root,"Data"))) {
                    var ui=new App(data);
                    Check(ui.requests==null && !ui.online && !ui.settle.IsEnabled,"no map requests at application startup");
                    CheckPof(ui,root,args[0]=="create");
                    if(args[0]=="create") CheckMapLoading(ui,root);
                    var reference=new Point(15,46);
                    Check((MapProjection.Ground(reference)-new Point(500000,95576.318)).Length<.002,"D96 central meridian");
                    foreach(var geo in new[]{new Point(13.6,45.55),new Point(16.5,46.8),reference})
                        Check((MapProjection.Geographic(MapProjection.Ground(geo))-geo).Length<1e-8,"map coordinate round trip");
                    ui.mapPath=TestMap(root);
                    ui.SelectMap(true);
                    Check(ui.mapImage.Source!=null,"local GeoTIFF loaded");
                    ui.mapView.Measure(new Size(800,500));
                    ui.mapView.Arrange(new Rect(0,0,800,500));
                    ui.mapView.UpdateLayout();
                    var northWest=new Point(Math.Round(OrchardCenter.X)-128,Math.Round(OrchardCenter.Y*2)/2+128);
                    var fit=ui.mapImage.RenderTransform.Value;
                    var bounds=new Rect(0,0,ui.mapImage.Width,ui.mapImage.Height);
                    bounds.Transform(fit);
                    Check(bounds.Height>499 && bounds.Top>=-0.001 && bounds.Bottom<=500.001 &&
                          bounds.Left>=0 && bounds.Right<=800,"orthophoto fully visible");
                    ui.ReadCoordinates(new Point(400,250));
                    Check(ui.Text("Coordinates").Text==ExpectedCoordinates(OrchardCenter),"orchard center");
                    Check(ui.pixelToGround.Transform(new Point(0,0))==northWest,"northwest corner");
                    Check(ui.pixelToGround.Transform(new Point(1024,1024))==(northWest+new Vector(256,-256)),"southeast corner");
                    var anchor=new Point(300,175);
                    var cursor=fit.Transform(anchor);
                    ui.ZoomMap(cursor,120);
                    var zoom=ui.mapImage.RenderTransform.Value;
                    Check(zoom.M11>fit.M11 && (zoom.Transform(anchor)-cursor).Length<.001,"zoom at cursor");
                    ui.PanMap(new Vector(50,60));
                    ui.ReadCoordinates(cursor+new Vector(50,60));
                    Check(ui.Text("Coordinates").Text==ExpectedCoordinates(northWest+new Vector(75,-43.75)),"coordinates after zoom and pan");
                    ui.PanMap(new Vector(-50,-60));
                    ui.ZoomMap(cursor,-120);
                    Check(Math.Abs(ui.mapImage.RenderTransform.Value.M11-fit.M11)<.001,"zoom out");
                    var drag=new Vector(71,-42);
                    ui.PanMap(drag);
                    Check((ui.mapImage.RenderTransform.Transform(anchor)-cursor-drag).Length<.001,"map drag");
                    ui.Btn("FitMap").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Check(ui.mapImage.RenderTransform.Value==fit,"Fit to view resets map");
                    ui.SelectMap(false);
                    ui.mapPath=Path.Combine(root,"missing.tif");
                    for(int i=0;i<2;i++) {
                        if(i==1) File.WriteAllText(ui.mapPath,"invalid");
                        ui.Btn("MapTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Check(ui.automatic && ui.online && ui.requests!=null && ui.UI<DockPanel>("MapContent").Visibility==Visibility.Visible &&
                              ui.visibleTiles.Count>0 && ui.win.FindName("LoadOnline")==null && ui.win.FindName("MapSetup")==null,
                              "one click opens Satellite Auto directly without a setup screen");
                        Check(new[]{"UseLocal","UseOnline","UseSatellite","UseAerial","UseAuto"}.All(name=>ui.win.FindName(name)==null)
                            && ui.Input("GoLocation").Visibility==Visibility.Visible,"search available without any layer buttons");
                        ui.ChooseMap(false);
                        Check(ui.mapImage.Source==null && ui.UI<DockPanel>("MapContent").Visibility==Visibility.Collapsed &&
                              ui.Text("MapUnavailable").Visibility==Visibility.Visible && ui.Text("MapUnavailable").Text=="Garden map unavailable",
                              i==0?"missing map":"corrupt map");
                        ui.SelectMap(false);
                    }
                    File.Delete(ui.mapPath);
                    ui.mapPath=TestMap(root);
                    var catalog=ui.catalog;
                    Check(!catalog.UsingFallback,"catalog loaded without errors");
                    var expandedCultivars=new System.Collections.Generic.Dictionary<string,int>{
                        {"Kiwiberry",29},{"Jujube",33},{"Japanese quince",11},{"Autumn olive",15},{"Cornelian cherry",42},{"Loquat",25},{"Rowan",19},{"Service tree",13},{"Cherry plum",66},{"Nanking cherry",28},{"Sloe",6},{"Pecan",80},{"Pistachio",117},{"Akebia",36},{"Schisandra",24},{"Boysenberry",13},{"Cranberry",76},{"Goji",46},{"Sea buckthorn",80},{"Japanese rose hip",25},{"Carob",141},{"Feijoa",80},{"Grapefruit",57},{"Guava",187},{"Kumquat",26},{"Lemon",109},{"Lime",34},{"Lingonberry",36},{"Loganberry",5},{"Mandarin",229},{"Orange",177},{"Passionfruit",82},{"Pomegranate",163},{"Rose hip",21},{"Strawberry tree",32}
                    };
                    Check(catalog.Search("Japanese rose hip","V","Frau Dagmar Hartopp").Single().Name=="Fru Dagmar Hastrup" &&
                        catalog.Search("Japanese rose hip","V","Jubilee").Single().Name=="Yubileyniy" &&
                        catalog.Describe("Japanese rose hip","Besshipnyj").Single().Summary.Contains("R. webbiana") &&
                        !catalog.Describe("Rose hip","Nektar").Any(), "Japanese rose hip cultivar aliases, hybrid ancestry and species identity");
                    foreach(var fruit in expandedCultivars) {
                        var options=catalog.Search(fruit.Key,"V","");
                        Check(options.Count==fruit.Value && options.Select(o=>Catalog.Fold(o.Name)).Distinct().Count()==fruit.Value,
                            "Distinct sourced cultivars for "+fruit.Key+" ("+options.Count+")");
                        foreach(var cultivar in options) {
                            var notes=catalog.Describe(fruit.Key,cultivar.Name).ToList();
                            Check(!String.IsNullOrWhiteSpace(cultivar.Source) && notes.Count==1 &&
                                !String.IsNullOrWhiteSpace(notes[0].Summary) && notes[0].SourceUrl.StartsWith("https://"),
                                "Sourced cultivar description and link: "+fruit.Key+" / "+cultivar.Name);
                        }
                    }
                    // All new sourced summaries resolve in both supported translations.
                    var remainingSpecies=new[]{"Carob","Feijoa","Grapefruit","Guava","Kumquat","Lemon","Lime","Lingonberry","Loganberry","Mandarin","Orange","Passionfruit","Pomegranate","Rose hip","Strawberry tree"};
                    var originalLanguage=Lang.Code;
                    foreach(var fruit in remainingSpecies) {
                        foreach(var cultivar in catalog.Search(fruit,"V","")) {
                            var english=catalog.Describe(fruit,cultivar.Name).Single().Summary;
                            Lang.Code="sl"; Check(Lang.Summary(english)!=english,"Slovenian summary "+fruit+" / "+cultivar.Name);
                            Lang.Code="de"; Check(Lang.Summary(english)!=english,"German summary "+fruit+" / "+cultivar.Name);
                        }
                    }
                    Lang.Code=originalLanguage;
                    Check(catalog.Search("Japanese wineberry","V","").Count==0,"No unverified Japanese wineberry cultivars");
                    Check(catalog.Describe("Passionfruit","Bountiful Beauty").SequenceEqual(catalog.Describe("Passionfruit","Frederick")) && catalog.Describe("Lingonberry","Koralle").Any(),"Imported verified cultivar aliases and source");
                    Check(catalog.Search("Kiwiberry","V","Weiki").Select(x=>x.Name).OrderBy(n=>n)
                        .SequenceEqual(new[]{"Weiki F","Weiki M"}) &&
                        catalog.Search("Kiwiberry","V","Meader").Select(x=>x.Name).OrderBy(n=>n)
                        .SequenceEqual(new[]{"Meader F","Meader M"}),"Distinct male and fruiting kiwi forms");
                    Check(catalog.Describe("Kiwiberry","Mirzan").SequenceEqual(catalog.Describe("Kiwiberry","Scarlet September Kiwi")) &&
                        catalog.Describe("Jujube","Fengmiguan").SequenceEqual(catalog.Describe("Jujube","Honey Jar")) &&
                        catalog.Describe("Cornelian cherry","Yantarniy").SequenceEqual(catalog.Describe("Cornelian cherry","Jantarnyj")) &&
                        catalog.Describe("Autumn olive","Pointilla Fortunella").SequenceEqual(catalog.Describe("Autumn olive","Fortunella")) &&
                        !catalog.Describe("Japanese quince","Fortunella").Any(),"Verified aliases remain species-specific");
                    Check(catalog.Search("Autumn olive","V","Sweet n Sour").Single().Name=="Sweet’n’Sour" &&
                        catalog.Describe("Autumn olive","Pointilla Sweet'n'Sour").SequenceEqual(catalog.Describe("Autumn olive","Sweet’n’Sour")) &&
                        catalog.Describe("Autumn olive","Sweet’n’Sour").Single().SourceUrl.Contains("lubera.com") &&
                        !catalog.IsMalePollinator("Autumn olive","Sweet’n’Sour"),"Sweet’n’Sour verified breeder reference, aliases and fruiting role");
                    Check(catalog.Describe("Akebia","Leucantha").SequenceEqual(catalog.Describe("Akebia","White Chocolate")) &&
                        catalog.Describe("Schisandra","Sadovy-1").SequenceEqual(catalog.Describe("Schisandra","Sadova No. 1")) &&
                        catalog.Describe("Schisandra","Дебют").SequenceEqual(catalog.Describe("Schisandra","Debyut")) &&
                        catalog.Describe("Akebia","Purple Incense").Single().Summary.Contains("A. quinata × A. trifoliata") &&
                        !catalog.IsMalePollinator("Akebia","Mukagata No. 2"),
                        "Akebia and Schisandra aliases, hybrid ancestry and cross-pollination distinguished from male-only role");
                    Check(new[]{"Aley","Gnom","Pollmix 1","Pollmix 3","Pollmix 4","Svenne","Tarmo","Lord","Star","Gustoj Tuman","Krasavchik","Pollmix 2"}.All(v=>catalog.IsMalePollinator("Sea buckthorn",v)) &&
                        catalog.IsMalePollinator("Sea buckthorn","Pollmix II") &&
                        catalog.IsMalePollinator("Sea buckthorn","Alej") &&
                        !catalog.IsMalePollinator("Sea buckthorn","Leikora") &&
                        !catalog.IsMalePollinator("Goji","Ningqi 5"),
                        "Sea buckthorn documented male clones are pollinators; male-sterile fruiting goji is not");
                    Check(catalog.Describe("Boysenberry","Boysenberry").SequenceEqual(catalog.Describe("Boysenberry","Boysen")) &&
                        catalog.Describe("Cranberry","GH-1").SequenceEqual(catalog.Describe("Cranberry","Grygleski 1")) &&
                        catalog.Describe("Goji","Ningqi-5").SequenceEqual(catalog.Describe("Goji","Ningqi 5")) &&
                        catalog.Search("Bilberry","V","").Count==0,
                        "Berry cultivar aliases resolve and wild bilberry has no unverified cultivars");
                    Check(catalog.Search("European crabapple","V","").Count==0,"European crabapple has no unverified named cultivars");
                    Check(catalog.Search("Rowan","V","Edulis").Single().Name=="Moravica" &&
                        catalog.Search("Loquat","V","Golden Nugget").Single().Name=="Gold Nugget" &&
                        catalog.Search("Service tree","V","MU-04").Single().Name=="Speierling aus Murten (MU-04)",
                        "Pome fruit aliases resolve uniquely");
                    foreach(string name in new[]{"Burka","Likernaja","Granatnaja","Rubinovaja","Alaja Krupnaja"}) {
                        var note=catalog.Describe("Rowan",name).Single();
                        Check(note.Summary.StartsWith("Interspecific hybrid:") && note.Summary.Contains("Sorbus aucuparia") &&
                            note.Summary.Contains("×") && !catalog.IsMalePollinator("Rowan",name),
                            "Rowan hybrid parentage documented and fruit-bearing: "+name);
                    }
                    Check(catalog.Search("Cherry plum","V","Kuban Comet").Single().Name=="Kubanskaya Kometa" &&
                        catalog.Search("Nanking cherry","V","Wostocznaja").Single().Name=="Vostochnaya",
                        "Stone fruit cultivar transliteration aliases resolve uniquely");
                    Check(catalog.Describe("Cherry plum","Pionerka").Single().Summary!=catalog.Describe("Nanking cherry","Pionerka").Single().Summary,
                        "Pionerka homonyms stay species-specific");
                    Check(catalog.Describe("Cherry plum","Kubanskaya Kometa").Single().Summary.StartsWith("Interspecific hybrid:") &&
                        catalog.Describe("Nanking cherry","Leto").Single().Summary.Contains("P. pumila") &&
                        catalog.Describe("Sloe","Wienerwald").Single().Summary.Contains("not confirmed") &&
                        !catalog.IsMalePollinator("Cherry plum","Globus"),
                        "Stone fruit hybrid ancestry and uncertainty are explicit; Globus remains fruit-bearing");
                    var summaries=File.ReadAllLines(@"..\Catalog\descriptions.tsv").Skip(1).Select(x=>x.Split('\t')).ToList();
                    var missing=summaries.Where(r=>!catalog.Describe(r[0],r[1]).Any(n=>n.Summary==r[6] && n.Edition.ToString()==r[2])).ToList();
                    Check(missing.Count==0,"all summaries linked to existing varieties "+String.Join(", ",missing.Select(r=>r[1])));
                    Check(catalog.Describe("Apple","Beličnik").Count()==7 &&
                        catalog.Describe("Apple","Petrovača").SequenceEqual(catalog.Describe("Apple","Beličnik")),"Beličnik and Petrovača");
                    Check(catalog.Describe("Apple","Jonathan").Any(n=>n.Edition==1928 && n.Citation.Contains("Jonathan")) &&
                        catalog.Describe("Apple","Jonathan").SequenceEqual(catalog.Describe("Apple","Jonatan")),"verified 1928 synonym Jonathan");
                    Check(!catalog.Describe("Pear","Beličnik").Any() && !catalog.Describe("Apple","Belič").Any() &&
                        catalog.Describe("Persimmon","Fuji").First().Summary!=catalog.Describe("Apple","Fuji").First().Summary,"no partial or cross-species description");
                    ui.Edit(ui.current);
                    ui.Input("NotesInput").Text="Personal notes";
                    ui.Input("SpeciesInput").Text="Apple";
                    ui.Input("VarietyInput").Text="Beličnik";
                    var section=ui.UI<StackPanel>("DraftVariety");
                    Check(section.Children.OfType<TextBlock>().Any(x=>x.Text.Contains("July")) &&
                        section.Children.OfType<DockPanel>().Any(x=>x.Children.OfType<Button>().Any(b=>b.ToolTip.ToString().Contains("2026 · p. 33"))),"form shows summary and local PDF link");
                    var earlierPanel=(StackPanel)section.Children.OfType<Expander>().Single().Content;
                    Check(earlierPanel.Children.OfType<DockPanel>().Count()==6 &&
                        earlierPanel.Children.OfType<TextBlock>().Count(x=>x.Text.Contains("55 days before Zlati"))==1,"shared summary keeps both source links");
                    ui.Input("VarietyInput").Text="Jonathan";
                    Check(section.Children.OfType<TextBlock>().Any(x=>x.Text.Contains("red flush")),"live synonym update");
                    ui.Input("SpeciesInput").Text="Nashi";
                    ui.Input("VarietyInput").Text="Kosui";
                    Check(section.Children.OfType<TextBlock>().Last().Text=="No description available in the references","Kosui has no catalogued description");
                    ui.Input("VarietyInput").Text="Unlisted apple";
                    Check(section.Children.OfType<TextBlock>().Last().Text=="No description available in the references" &&
                        ui.Input("NotesInput").Text=="Personal notes","instant fallback and unchanged notes");
                    ui.Mode(false);
                    ui.Refresh(null,true);
                    Check(catalog.Search("Češnja","V","urlat").First().Name=="Burlat","partial Burlat");
                    Check(catalog.Search("Sweet cherry","R","Colt").Single().Name=="Colt","cherry Colt");
                    Check(new[]{"Kutina MA","Kutina BA","Kutina MC","Kutina BA 29","Kutina E (Elise)","Glog","Sejanec divje hruške","Lastne korenine"}.All(name=>catalog.Search("Nešplja","R",name).Count(x=>x.Name==name && x.Source.Length>0)==1) &&
                        catalog.Search("Medlar","R","BA29").Single().Name=="Kutina BA 29" && catalog.Search("Medlar","R","hawthorn").Select(x=>x.Name).SequenceEqual(new[]{"Glog","Beli glog"}) &&
                        catalog.Search("Medlar","R","Crataegus monogyna").Single().Name=="Beli glog","medlar rootstock names, sources and aliases");
                    var stockSpecies=File.ReadLines(@"..\Catalog\species.tsv").Skip(1).Select(line=>line.Split('\t'))
                        .Where(row=>row[6]=="true").Select(row=>row[0]).ToList();
                    var additions=File.ReadLines(@"..\Catalog\entries.tsv").Skip(1).Select(line=>line.Split('\t'))
                        .Where(row=>row[1]=="R" && row[4].StartsWith("R6")).ToList();
                    Check(additions.Select(row=>row[0]).Distinct().Count()==20 && additions.Count==165 &&
                        additions.All(row=>catalog.Search(row[0],"R",row[2]).Count(x=>x.Name==row[2] && x.Source.Length>0)==1),
                        "rootstock additions searchable by species with source");
                    int sourcedCount=stockSpecies.Sum(f=>catalog.Search(f,"R","").Count(x=>x.Name!="Unknown" && x.Source.Length>0));
                    Check(sourcedCount==359,"sourced rootstock totals "+sourcedCount);
                    foreach(var lang in new[]{"en","sl","de"}) {
                        Lang.Code=lang;
                        Lang.Apply(ui.win);
                        Check(new[]{"Daylight Blaze","Mossy Midnight","Charcoal Grove"}.All(p=>
                            (string)ui.UI<RadioButton>(p.Replace(" ","")).Content==p),"English palette names "+lang);
                        string label=lang=="sl"?"Lastne korenine (necepljena)":lang=="de"?"Wurzelecht (unveredelt)":"Own roots (ungrafted)";
                        Check(stockSpecies.All(f=>{
                            var options=catalog.Search(f,"R","");
                            var own=options.First();
                            return own.ChoiceTitle+" "+own.Subtitle==label && own.Subtitle.StartsWith("(") &&
                                own.DisplayName==label && options.Count(x=>x.Name==Lang.OwnRoots)==1 &&
                                catalog.Search(f,"R",label).Single().Name==Lang.OwnRoots;
                        }) && catalog.Search("Medlar","R","").First().Source.Length>0 &&
                            !catalog.Search("Black currant","R","").Any(x=>x.IsOwnRoots),
                            "one localized own-roots choice per visible rootstock picker "+lang);
                        Check(stockSpecies.All(f=>{
                            var options=catalog.Search(f,"R","");
                            return options.Select(x=>x.DisplayName).Distinct().Count()==options.Count &&
                                options.All(x=>!String.IsNullOrWhiteSpace(x.DisplayName) &&
                                    catalog.RootstockLabel(f,x.Name)==x.DisplayName &&
                                    catalog.StoredRootstock(f,x.DisplayName)==x.Name &&
                                    catalog.Search(f,"R",x.DisplayName).Contains(x));
                        }),"localized rootstock labels, unique choices and storage "+lang);
                        Check(catalog.RootstockLabel("Apple","M9")=="M9" &&
                            catalog.RootstockLabel("Pear","Sejanec hruške")==(lang=="sl"?"Sejanec hruške":lang=="de"?"Birnensämling":"Pear seedling") &&
                            catalog.RootstockLabel("Apple","Sejanec hruške")=="Sejanec hruške" &&
                            new[]{"birnensamling","pear seedling","sejanec hruske"}.All(q=>
                                catalog.Search("Pear","R",q).Any(x=>x.Name=="Sejanec hruške") &&
                                catalog.Matches(new Tree{Species="Pear",Rootstock="Sejanec hruške"},q)),
                            "rootstock translations and multilingual search "+lang);
                    }
                    Lang.Code="en";
                    Lang.Apply(ui.win);
                    Check(stockSpecies.All(f=>catalog.ShowsRootstock(f) &&
                        catalog.Search(f,"R","").Any(x=>x.Name!="Unknown" && x.Source.Length>0)),
                        "all rootstock pickers have sourced catalog options");
                    Check(catalog.Search("Pistachio","R","UCB1").Single().Name=="UCB-1" &&
                        catalog.Search("Kiwi","R","Bounty71").Single().Name=="Bounty" &&
                        catalog.Search("Kiwiberry","R","Bounty71").Count==0 &&
                        catalog.Search("Saskatoon","R","Weissdorn").Single().Name=="Glog" &&
                        catalog.Search("Japonska kutina","R","Own roots").Single().Name=="Lastne korenine" &&
                        catalog.Search("Loquat","R","Quince").Single().Name=="Kutina",
                        "rootstock aliases, species isolation and own roots");
                    var pawpaws=catalog.Search("Asimina","V","");
                    Check(pawpaws.Count==29 && pawpaws.All(x=>!x.Selection && x.Source.Length>0 &&
                        catalog.Search("Pawpaw","V",x.Name).First().Name==x.Name),"29 distinct sourced pawpaw varieties offline");
                    Check(catalog.Search("Asimina triloba","V","1216").Single().Name=="Prima 1216" &&
                        catalog.Search("Asimina","V","NC1").First().Name=="NC-1" &&
                        catalog.Search("Pawpaw","V","Sunflower").Single().Source.Contains("Bilje") &&
                        !catalog.Search("Apple","V","Shenandoah").Any(x=>x.Name=="Shenandoah"),"pawpaw aliases, sources and species filter");
                    Check(catalog.Search("Apple","V","Gloster").First().Name=="Gloster","apple Gloster");
                    Check(catalog.Search("jablana","R","M 7").First().Name=="M7","apple M7");
                    Check(catalog.Search("Apple","V","cigancica").Single().Name=="Rdeči jesenski kalvil","unaccented synonym");
                    Check(catalog.Search("apple","V","Rdeči jesenski kalvil").First().Subtitle.Contains("Cigančica"),"reverse synonym");
                    Check(catalog.Search("Apple","R","Colt").Count==0 && catalog.Search("Cherry","R","M7").Count==0,"no species leakage");
                    Check(catalog.Search("Cherry","V","Burlat").Count(x=>x.Name=="Burlat")==1,"one result for multiple sources");
                    Check(catalog.Search("Apple","V","Burlat").All(x=>x.Name!="Burlat"),"cherry variety not offered for apple");
                    Check(catalog.Search("Custom","R","").Any(x=>x.Name=="Unknown"),"Unknown with unlisted species");
                    Check(catalog.Search("Cesnja","V","marysa").Any(x=>x.Name=="Marysa" && x.Source.Contains("SI 2026") && !x.Source.Contains("SI 2022")),"2026-only selection");
                    Check(catalog.Search("marelica","R","torinel").Single().Source=="SI 2022","2022-only rootstock");
                    Check(catalog.Search("Namizno grozdje","V","matilda").Single().Source.Contains("SI 2022"),"table-only name");
                    Check(catalog.Search("Jablana","V","galA").First().Source.Contains("SI 2026") && catalog.Search("Apple","V","Gala").First().Source.Contains("SI 2022"),"both edition references");
                    Check(catalog.Search("Pear","V","Bartlett").Any(x=>x.Name=="Viljamovka"),"pear synonyms");
                    var boskop=catalog.Search("Apple","V","Boskopski kosmač").Single();
                    const string oldBoskop="Boskoopski kosmač";
                    Check(boskop.Name=="Boskopski kosmač" && catalog.Search("Jablana","V","boskoopski kosmac").Single()==boskop &&
                        new[]{"SI 1928","SI 2010","SI 2014","SI 2018","SI 2022","SI 2026","Historical reference"}.All(boskop.Source.Contains),
                        "one Boskop suggestion with historical and modern citations");
                    var legacyBoskop=new Tree{Species="Apple",Variety=oldBoskop};
                    Check(catalog.PhotoFor(legacyBoskop)[2]=="boskoop.jpg" && catalog.Matches(legacyBoskop,boskop.Name) &&
                        catalog.Describe("Apple",oldBoskop).Any() &&
                        catalog.Describe("Apple",oldBoskop).SequenceEqual(catalog.Describe("Apple",boskop.Name)) &&
                        legacyBoskop.Variety==oldBoskop,"legacy Boskop tree resolves photo, descriptions and search without rewriting");
                    var history=File.ReadAllLines(@"..\Catalog\Humek1923.tsv").Skip(1).Select(s=>s.Split('\t')).ToList();
                    Check(history.Count>0 && history.All(r=>catalog.Search(r[0],"V",r[1]).Any(x=>
                        (String.Equals(x.Name,r[1],StringComparison.OrdinalIgnoreCase) || x.Aliases.Contains(r[1])) && x.Source.Contains("Historical reference") &&
                        x.Detail.Contains(r[7]+" · printed p. "+r[3]+" · PDF p. "+r[4]+" · "+r[5]))),"all historical citations searchable by species with print and scan pages");
                    Check(catalog.Search("jablana","V","dunajka").Any(x=>x.Name=="štajerski mašancgar" && x.Subtitle.StartsWith("Historical reference · p. 22")),"historical synonym dunajka");
                    Check(catalog.Search("Apple","V","zmika").Any(x=>x.Name=="Dolenjska trdika" && x.Detail.Contains("printed p. 39")) &&
                        !catalog.Search("Apple","V","zmika").Any(x=>x.Name=="štajerski mašancgar"),"distinct local apples");
                    Check(catalog.Search("Hruška","V","klerzo").Any(x=>x.Source=="Historical reference" && x.Detail.Contains("printed p. 46")) &&
                        !catalog.Search("Apple","V","klerzo").Any(x=>x.Source=="Historical reference"),"historical pear with unaccented alias");
                    Check(catalog.Search("Apple","V","cellini").Count(x=>x.Source=="Historical reference")==2,"distinct printed spellings after search folding");
                    Check(catalog.Matches(new Tree{Species="Apple",Variety="Dolenjska trdika"},"zmika"),"saved tree by historical synonym");
                    Check(catalog.Search("Kosmulja","V","Maurerjev").Any(x=>x.Name=="Maurerjev samosevec"),"scan-only table");
                    Check(ui.Btn("Open1923")!=null && !typeof(App).Assembly.GetManifestResourceNames().Any(s=>s.EndsWith(".pdf")),"reference books stay separate from the executable");
                    var heavyNames=typeof(App).Assembly.GetManifestResourceNames();
#if LEGACY_ASSETS
                    Check(heavyNames.Contains("OrchardPanorama.png")&&heavyNames.Contains("places.tsv.gz")&&heavyNames.Any(n=>n.StartsWith("Variety.")),"legacy build still embeds all required assets");
#else
                    Check(!heavyNames.Any(n=>n.StartsWith("Variety.")||n.StartsWith("Species.")||n.StartsWith("Fruit.")||n.StartsWith("pdf-search-")||n=="places.tsv.gz"||n=="OrchardPanorama.png"),"large assets removed from executable");
                    string packPath=AssetResources.InstalledPackPath(AppDomain.CurrentDomain.BaseDirectory);
                    using(var packFile=File.OpenRead(packPath))using(var packZip=new ZipArchive(packFile,ZipArchiveMode.Read)){
                        Check(packZip.Entries.Count==75+74+File.ReadAllLines(@"..\Catalog\variety-photos.tsv").Skip(1).Select(line=>line.Split('\t')[2]).Distinct().Count()+7+2,"pack contains every species, cultivar, icon, panorama and search index");
                        Check(packZip.Entries.All(e=>e.Length>0)&&packZip.Entries.Select(e=>e.FullName).Distinct().Count()==packZip.Entries.Count,"pack has unique populated asset entries");
                    }
                    bool missingAssetPack=false;
                    try{AssetResources.OpenFromPack(Path.Combine(root,"missing-assets.zip"),"OrchardPanorama.png");}catch(FileNotFoundException e){missingAssetPack=e.Message==AssetResources.MissingPack;}
                    Check(missingAssetPack,"missing asset pack gives a direct recovery message");
                    string relocation=Path.Combine(root,"asset-relocation-"+Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(relocation);
                    string staged=Path.Combine(relocation,AssetResources.PackName);
                    File.WriteAllText(staged,"first fixture");
                    AssetResources.RelocatePack(relocation);
                    string located=AssetResources.InstalledPackPath(relocation);
                    Check(!File.Exists(staged)&&located==Path.Combine(relocation,"Data",AssetResources.PackName)&&File.ReadAllText(located)=="first fixture","move first assets into Data after startup");
                    File.WriteAllText(staged,"second fixture");
                    Check(AssetResources.InstalledPackPath(relocation)==staged&&File.ReadAllText(located)=="first fixture","staged update leaves previous pack available for rollback");
                    AssetResources.RelocatePack(relocation);
                    Check(!File.Exists(staged)&&File.ReadAllText(located)=="second fixture","successful update replaces Data asset pack");
                    using(var backupStore=new Store(Path.Combine(relocation,"Data"))){
                        string backup=Path.Combine(relocation,"test-backup.zip");backupStore.Export(backup);
                        using(var bf=File.OpenRead(backup))using(var bz=new ZipArchive(bf,ZipArchiveMode.Read))
                            Check(!bz.Entries.Any(e=>e.FullName.Contains(AssetResources.PackName)),"bundled assets excluded from journal backups");
                    }
#endif
                    var earlier=File.ReadAllLines(@"..\Catalog\selection.tsv").Skip(1).Select(s=>s.Split('\t')).ToList();
                    foreach(var r in earlier) {
                        if(!r[9].StartsWith("https://") || !catalog.Search(r[0],r[1],r[2]).Any(x=>
                            (String.Equals(x.Name,r[2],StringComparison.OrdinalIgnoreCase) || x.Aliases.Contains(r[2])) && x.Source.Contains("SI "+r[5]) && x.Detail.Contains("printed p. "+r[6]+" · PDF p. "+r[7]+" · "+r[8])))
                            throw new Exception("Missing citation "+String.Join(" ",r));
                    }
                    Console.WriteLine("PASS  "+earlier.Count+" earlier edition names and page citations");
                    Check(catalog.Search("Apple","V","gala").Count(x=>x.Name=="Gala")==1 && catalog.Search("Apple","V","gala").First().Source.Contains("SI 2010"),"existing Gala has an added citation");
                    Check(catalog.Search("Pear","V","trevuška").Any(x=>x.Source.Contains("SI 2010") && !x.Source.Contains("SI 2026")),"earlier fruit selection kept separate");
                    Check(catalog.Search("Apple","V","Gloster").First().Name=="Gloster" && catalog.Search("Apple","V","Cigančica").First().Name=="Rdeči jesenski kalvil","exact name and synonym before partial");
                    var abc=StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("sl-SI"),true);
                    foreach(var q in new[]{"","a","re","gold"}) {
                        var options=catalog.Search("Apple","V",q);
                        Check(options.SequenceEqual(options.OrderBy(x=>Math.Min(2,x.Rank(q))).ThenByDescending(x=>x.Selection).ThenBy(x=>x.Name,abc)),"selection then alphabetical order: "+q);
                    }
                    CheckDescription(root,args[0]=="create");
                    CheckRootstock(ui,root);
                    CheckUserOptions(root);
                    CheckRemovedOptions(root);
                    CheckChanceSeedling(root,args[0]=="create");
                    CheckPlantingDates(root,args[0]=="create");
                    CheckArchive(root,args[0]=="create");
                    if(args[0]=="create") { CheckPlannedBands(root); CheckMalePollinators(root); }
                    CheckHarvest(root,args[0]=="create");
                    CheckRipeningPicker(root,args[0]=="create");
                    Check(VarietyNote.DocumentPage(1923,"11")==19 && VarietyNote.DocumentPage(1928,"8–9")==12 &&
                        VarietyNote.DocumentPage(2010,"14")==8 && VarietyNote.DocumentPage(2010,"15")==8 &&
                        VarietyNote.DocumentPage(2014,"21")==22 && VarietyNote.DocumentPage(2018,"35")==36 &&
                        VarietyNote.DocumentPage(2022,"33")==33 && VarietyNote.DocumentPage(2026,"33")==35,
                        "citation pages in seven local PDF editions");
                    CheckMapNavigation(root,args[0]=="create");
                    if(args[0]=="create") { CheckUpdater(root); CheckPhotoRecovery(root); }
                    CheckHarvestFilter(root,args[0]=="create");
                    CheckHarvestView(root,args[0]=="create");
                    CheckSettings(root,args[0]=="create");
                    CheckLanguage(root,args[0]=="create");
                    CheckGerman(root,args[0]=="create");
                    CheckPhotoUndo(root,args[0]=="create");
                    CheckPlantSort(root);
                    var types=catalog.Search("","S","");
                    Check(catalog.PlantRow(new Tree{Species="Saskatoon"}).ScientificSuffix.Trim()=="Amelanchier spp." &&
                        catalog.PlantRow(new Tree{Species="Šmarna hrušica"}).ScientificSuffix.Trim()=="Amelanchier spp." &&
                        catalog.PlantRow(new Tree{Species="Apple"}).ScientificSuffix.Trim()=="Malus domestica",
                        "compact botanical names in Plants only");
                    Check(types.Single(x=>x.Name=="Saskatoon").ScientificName=="Amelanchier alnifolia · Amelanchier × lamarckii (hybrid) · Amelanchier laevis" &&
                        catalog.Search("","S","Amelanchier laevis").Single().Name=="Saskatoon",
                        "three botanical names visible in the single Saskatoon choice");
                    Check(types.All(x=>!String.IsNullOrWhiteSpace(x.ScientificName)) &&
                        types.Select(x=>x.PickerName).Distinct().Count()==75,"one labeled picker row per catalog species");
                    Check(types.Single(x=>x.Name=="Japanese rose hip").ScientificName=="Rosa rugosa" && catalog.Search("","S","Rosa rugosa").Single().Name=="Japanese rose hip" && !catalog.ShowsRootstock("Japanese rose hip") && catalog.Known("Rose hip"),"separate Japanese rose hip species and botanical alias");
                    var appleChoice=types.Single(x=>x.Name=="Apple");
                    Check(appleChoice.ScientificName=="Malus domestica" && appleChoice.OtherNames=="Jablana · Jabolko · Jablane · Apple tree" &&
                        catalog.Search("","S","Malus x domestica").Contains(appleChoice),"scientific variants stay searchable without repeating in other names");
                    var pawpawChoice=types.Single(x=>x.Name=="Pawpaw (Asimina triloba)");
                    Check(pawpawChoice.PickerName=="Pawpaw" && pawpawChoice.ScientificName=="Asimina triloba" &&
                        pawpawChoice.OtherNames=="Asimina","pawpaw picker separates scientific name from saved name");
                    Check(types.Single(x=>x.Name=="Guava").OtherNames=="" &&
                        catalog.Search("","S","Psidium guajava").Count==0,"no redundant alias or extra scientific search keys");
                    var images=Directory.GetFiles(@"..\references\fruit-icons","*.png");
                    Check(types.Count==75 && types.Select(x=>x.Category).Distinct().Count()==5 && images.Length==74 &&
                        images.All(path=>types.Count(x=>catalog.Icon(x.Name)==Path.GetFileNameWithoutExtension(path))==1 &&
                        Art.Fruit(Path.GetFileNameWithoutExtension(path)) is BitmapImage &&
                        SameFile(path,"Fruit."+Path.GetFileName(path))),"all 74 embedded PNGs match the supplied set, 75 choices in five groups");
                    Check(catalog.Icon("Japanese rose hip")=="japanese-rosehip" && catalog.Icon("Rose hip")=="rosehip" && !Object.ReferenceEquals(Art.Fruit("japanese-rosehip"),Art.Fruit("rosehip")),"distinct Japanese and ordinary rose hip icons");
                    Check(catalog.Icon("asimina")=="pawpaw" && catalog.Icon("josta")=="jostaberry" &&
                        catalog.Icon("lesnika")=="crabapple" && catalog.Icon("leska")=="hazelnut" &&
                        catalog.Icon("japonska nešplja")=="loquat" && catalog.Icon("japonska kutina")=="japanese-quince" &&
                        catalog.Icon("kobulasta oljčica")=="autumn-olive" && catalog.Icon("mirabolana")=="cherry-plum" &&
                        catalog.Icon("papaya")=="-" && catalog.Icon("My apple hybrid")=="-","species identity, no guessed thumbnails");
                    Check(new[]{"korejska cesnja","mongolska češnja","Prunus tomentosa"}.All(q=>
                        catalog.Search("","S",q).Single().Name=="Nanking cherry" && catalog.Filter("Nanking cherry",q)) &&
                        !catalog.Known("mongolska češnja") && catalog.Search("","S","Prunus fruticosa").Count==0,"Nanking cherry, search-only ambiguous term");
                    Check(new[]{"ameriška borovnica","gozdna borovnica","sibirska borovnica","aronija","brusnica","ameriška brusnica"}.Select(catalog.Icon).Distinct().Count()==6,"six distinct berries");
                    Check(catalog.Matches(new Tree{Species="Apple",Variety="Rdeči jesenski kalvil"},"jablana cigancica"),"search saved tree by synonym and translated species");
                    var selection=File.ReadAllLines(@"..\Catalog\entries.tsv").Skip(1).Select(s=>s.Split('\t')).Where(r=>r[4]=="SI22" || r[4]=="SI26").ToList();
                    Check(selection.Select(r=>r[0]).Distinct().Count()==27 && selection.All(r=>catalog.Search(r[0],r[1],r[2]).Any(x=>x.Name==r[2] && x.Source.Contains(r[4]=="SI22"?"SI 2022":"SI 2026"))),"all Slovenian selection entries searchable by species and edition");
                    if(args[0]=="create") {
                        Check(data.Trees.Count==0,"empty orchard");
                        ui.Btn("Archived").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Check(ui.Text("Greeting").Text=="No archived plants." && ui.Btn("Start").Visibility==Visibility.Collapsed,
                            "new orchard shows empty archive instead of welcome");
                        var sourcePhoto=(System.Windows.Media.Imaging.BitmapSource)ui.scene.ImageSource;
                        Check(sourcePhoto.PixelWidth==2172 && sourcePhoto.PixelHeight==724 && ui.orchardHeader==sourcePhoto &&
                            ui.scene.Stretch==Stretch.UniformToFill,"full-resolution orchard panorama shared with fallback header");
                        foreach(ColorPalette palette in Enum.GetValues(typeof(ColorPalette))) {
                            ui.UI<RadioButton>(palette.ToString()).IsChecked=true;
                            foreach(string status in new[]{"All","Planned","Archived","Planted"}) {
                                ui.Btn(status).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                                Check(ui.UI<Border>("Banner").Background==ui.scene,"orchard panorama "+status+" "+palette);
                            }
                        }
                        ui.UI<RadioButton>("DaylightBlaze").IsChecked=true;
                        ui.Btn("Planned").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Check(ui.Text("Greeting").Text=="No planned plants.","planned empty state in a new orchard");
                        ui.Btn("Start").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Check(ui.editing && ui.Draft().Status=="Planned" && ui.MayDiscard(),"quick add starts planned without unsaved changes");
                        ui.Cancel();
                        ui.Refresh(null,true);
                        var picker=ui.boxes[0];
                        Func<string[]> orchardOptions=()=>picker.Suggestions("").Select(x=>x.Name).ToArray();
                        Check(orchardOptions().SequenceEqual(new[]{"All fruit species"}),"only All in empty orchard");
                        var onlyPlanned=new Tree{Species="Apple",Variety="Fixture",Status="Planned"};
                        data.Trees.Add(onlyPlanned);
                        ui.Btn("Planted").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        ui.Input("Search").Text="zzz-filter";
                        foreach(var language in new[]{"sl|Ni posajenih rastlin.","de|Keine gepflanzten Pflanzen.","en|No planted plants."}) {
                            var parts=language.Split('|');
                            ui.ChangeLanguage(parts[0]);
                            Check(ui.list.Items.Count==0 && ui.Text("Greeting").Text==parts[1] && ui.Text("ListEmpty").Text==parts[1] &&
                                ui.Text("Prompt").Text==Lang.T("Add plants to your garden.") && (string)ui.Btn("Start").Content=="+   "+Lang.T("Add plants"),
                                "empty planted status shows localized message "+parts[0]);
                        }
                        ui.Btn("Start").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Check(ui.editing && ui.Draft().Status=="Planted" && ui.MayDiscard(),"quick add starts planted");
                        ui.Cancel();
                        onlyPlanned.Archived=true;
                        ui.Btn("All").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        foreach(var language in new[]{"sl|Ni aktivnih rastlin.","de|Keine aktiven Pflanzen.","en|No active plants."}) {
                            var parts=language.Split('|');
                            ui.ChangeLanguage(parts[0]);
                            Check(ui.list.Items.Count==0 && ui.Text("Greeting").Text==parts[1] && ui.Text("ListEmpty").Text==parts[1],
                                "archive-only orchard shows localized active-empty message "+parts[0]);
                        }
                        data.Trees.Remove(onlyPlanned);
                        ui.Refresh(null,true);
                        data.Trees.Add(new Tree{Species="Apple",Variety="Gala"});
                        ui.Btn("Planned").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Check(ui.NoPlannedPlants && ui.Btn("Start").Content.ToString().Contains("Add plants"),"quick add when only planted records exist");
                        foreach(var language in new[]{"sl|Ni načrtovanih rastlin.","de|Keine geplanten Pflanzen.","en|No planned plants."}) {
                            var parts=language.Split('|');
                            ui.ChangeLanguage(parts[0]);
                            Check(ui.list.Items.Count==0 && ui.Text("Greeting").Text==parts[1] && ui.Text("ListEmpty").Text==parts[1],
                                "empty planned status shows localized message "+parts[0]);
                        }
                        data.Trees.Add(new Tree{Species="Jablana",Variety="Jazz",Status="Planned"});
                        ui.Input("Search").Text="zzz-no-such-variety";
                        Check(!ui.NoPlannedPlants && (string)ui.Btn("Start").Content=="Clear filters","planned search mismatch offers clear filters");
                        ui.Refresh(null,true);
                        ui.Refresh(null);
                        Check(orchardOptions().SequenceEqual(new[]{"All fruit species","Apple"}) &&
                            ui.boxes[1].Suggestions("").Any(x=>x.Name=="Aronia"),"two apple aliases, no Aronia, full editor catalog");
                        var berry=new Tree{Species="Aronia",Status="Planned"};
                        data.Trees.Add(berry);
                        ui.Refresh(null);
                        ui.filter="Planted";
                        ui.Input("Search").Text="Gala";
                        picker.Accept(picker.Suggestions("Jablana").Single());
                        Check(ui.list.Items.Count==1 && orchardOptions().Length==3 && orchardOptions().Contains("Aronia"),
                            "first planned Aronia remains available under search, status and species filters");
                        picker.Accept(picker.Suggestions("Aronia").Single());
                        data.Trees.Remove(berry);
                        ui.Refresh(null);
                        Check(ui.Input("SpeciesFilter").Text=="" && ui.Input("Search").Text=="Gala" && ui.filter=="Planted" &&
                            ui.list.Items.Count==1 && !orchardOptions().Contains("Aronia"),"last Aronia deleted, only species filter clears");
                        picker.Accept(picker.Suggestions("Apple").Single());
                        ui.Input("Search").Clear();
                        ui.filter="All";
                        data.Trees[1].Species="Pear";
                        ui.Refresh(null,saved:data.Trees[1]);
                        Check(orchardOptions().Contains("Pear") && ui.Input("SpeciesFilter").Text=="Apple" &&
                            ui.list.Items.Count==1,"edited species appears, remaining apple stays selected");
                        picker.Accept(picker.Suggestions("Apple").Single());
                        data.Trees[0].Species="Pear";
                        ui.Refresh(null,saved:data.Trees[0]);
                        Check(ui.Input("SpeciesFilter").Text=="" && orchardOptions().SequenceEqual(new[]{"All fruit species","Pear"}),"last apple edited");
                        picker.Accept(picker.Suggestions("Pear").Single());
                        picker.Accept(picker.Suggestions("")[0]);
                        Check(ui.Input("SpeciesFilter").Text=="" && ui.list.Items.Count==2,"All fruit species clears selection");
                        data.Trees.Clear(); ui.Refresh(null,true);
                        foreach(string name in new[]{"Nanking cherry","Apple","Pawpaw (Asimina triloba)","Cherry","Pear","Plum","Jostaberry","My own fruit"})
                            data.Trees.Add(new Tree{Species=name});
                        ui.filter="Planted"; ui.Refresh(null);
                        Check(ui.list.Items.Count==8 && ui.list.Items.Cast<Row>().All(x=>((ImageBrush)x.Preview).ImageSource==Art.Fruit(catalog.Icon(x.Data.Species))),"previews in planted list");
                        ui.Input("SpeciesFilter").Text="asimina";
                        Check(ui.list.Items.Count==1 && ui.current.Species.StartsWith("Pawpaw"),"filter planted trees by Slovenian name");
                        Check(ui.Text("Title").Text==ui.current.Species && ui.Text("Kind").Visibility==Visibility.Collapsed,"species-only detail header");
                        ui.current.Variety="Test variety"; ui.Display();
                        Check(ui.Text("Kind").Visibility==Visibility.Visible && ui.Text("Kind").Text=="Test variety","variety line returns when supplied");
                        ui.Input("SpeciesFilter").Text="mongolska češnja";
                        Check(ui.list.Items.Count==1 && ui.current.Species=="Nanking cherry" && catalog.Search("","S","My own fruit").Count==1,"search-only filter and user choice");
                        if(Directory.Exists(@"..\tmp")) PreviewSheet(types,catalog);
                        data.Trees.Clear(); ui.Refresh(null,true);
                        int checkedPhotos=0;
                        var primary=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        var saskatoonNames=new[]{"Beaverlodge","Bluff","Buffalo","Elizabeth","Forestburg","Gypsy","Idaho Giant","JB30","Killarney","Lee #3","Moonlake","Nelson","Pearson II","Sturgeon","Thiessen RS","Timm","Altaglow","Honeywood","Pembina","Thiessen","Martin","Smoky","Northline","Greatberry Aroma","Obelisk","Lee #8","Amela","Sleyt","Krasnojarskaja","Saskablue","Saskalate","Rubescens","Ballerina","Carleton","Cumulus","Flambeau","Majestic","Prince Charles","R.J. Hilton","Rogers","JFS-Arb","Snowflakes","Grandette","Slastena","Zvezdnaya Noch","Mandam"};
                        foreach(var savedPlant in new Tree[]{null,new Tree{Species="Saskatoon",Variety="Old local selection"}}) {
                            ui.Edit(savedPlant);
                            var chooser=ui.boxes[2];
                            Check(ui.boxes[1].Suggestions("").Count==types.Count() && orchardOptions().Length==1,
                                "full catalog independent of empty orchard in "+ui.Text("EditTitle").Text);
                            if(savedPlant==null) ui.Input("SpeciesInput").Text="Saskatoon";
                            else Check(ui.Input("VarietyInput").Text=="Old local selection","custom Saskatoon retained");
                            var choices=chooser.Suggestions("").Where(v=>v.Name!="Chance seedling").ToList();
                            Check(choices.Count==saskatoonNames.Length && saskatoonNames.All(n=>choices.Count(v=>v.Name==n)==1),
                                "all unique Saskatoon cultivars in "+ui.Text("EditTitle").Text);
                            foreach(var n in saskatoonNames) {
                                chooser.Accept(chooser.Suggestions(n).Single(v=>v.Name==n));
                                if(ui.Input("VarietyInput").Text!=n) throw new Exception(n);
                                var detail=ui.catalog.Describe("Saskatoon",n).Single();
                                if(!ui.UI<StackPanel>("DraftVariety").Children.OfType<TextBlock>().Any(label=>label.Text==detail.Summary) ||
                                   String.IsNullOrEmpty(detail.SourceUrl)) throw new Exception("Missing description: "+n);
                            }
                            Check(chooser.Suggestions("Lustre").Single().Name=="Rogers" &&
                                chooser.Suggestions("Spring Flurry").Single().Name=="JFS-Arb" &&
                                chooser.Suggestions("Snowcloud").Single().Name=="Majestic" &&
                                ui.catalog.Describe("Saskatoon","Lustre").Single()==ui.catalog.Describe("Saskatoon","Rogers").Single(),"Saskatoon trade names and descriptions");
                            Check(chooser.Suggestions("Quaker").Single().Name=="JB30" &&
                                chooser.Suggestions("Pasture").Single().Name=="Elizabeth" &&
                                chooser.Suggestions("Standing Ovation").Single().Name=="Obelisk" &&
                                chooser.Suggestions("Greatberry Fruity").Single().Name=="Martin","Saskatoon aliases");
                            ui.Mode(false);
                        }
                        Check(SameFile(@"..\Catalog\variety-photos\red-delicious.png","Variety."+catalog.PhotoFor(new Tree{Species="Apple",Variety="Rdeči delišes"})[2]),"Red Delicious photo");
                        foreach(var line in File.ReadLines(@"..\Catalog\variety-photos.tsv").Skip(1)) {
                            var fields=line.Split('\t');
                            var entry=catalog.PhotoFor(new Tree{Species=fields[0],Variety=fields[1]});
                            if(entry==null || (primary.Add(fields[0]+"/"+fields[1]) && !entry.SequenceEqual(fields)) || fields.Any(String.IsNullOrWhiteSpace))
                                throw new Exception("Invalid photo link: "+fields[0]+" "+fields[1]);
                            using(var stream=AssetResources.Open("Variety."+fields[2])) {
                                var bitmap=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
                                if(bitmap.PixelWidth<1 || bitmap.PixelHeight<1) throw new Exception(entry[2]);
                            }
                            checkedPhotos++;
                        }
                        Check(checkedPhotos>2,"all "+checkedPhotos+" photos linked and decoded offline");
                        Check(catalog.PhotoFor(new Tree{Species="Pear",Variety="Conference"})[1]=="Konferans",
                            "confirmed synonym selects Konferans photo");
                        Check(catalog.PhotoFor(new Tree{Species="Apple",Variety="Cigančica"})[1]=="Rdeči jesenski kalvil",
                            "Cigančica uses Roter Herbstkalvill photo");
                        var sample=new Tree{Species="Apple",Variety="Beličnik"};
                        data.Trees.Add(sample);
                        ui.Refresh(sample.Id);
                        var appleHeader=ui.headerImage;
                        var cultivarImage=ui.UI<Image>("CultivarImage");
                        var white=cultivarImage.Source;
                        Check(white is BitmapFrame && SameFile(@"..\Catalog\variety-photos\belicnik.jpg","Variety.belicnik.jpg"),"Beličnik photo");
                        sample.Variety="Boskopski kosmač";
                        ui.Display();
                        Check(ui.headerImage==appleHeader && cultivarImage.Source is BitmapFrame && cultivarImage.Source!=white &&
                            SameFile(@"..\Catalog\variety-photos\boskoop.jpg","Variety.boskoop.jpg"),"changed variety updates Boskoop photo");
                        var photoIds=File.ReadLines(@"..\Catalog\species.tsv").Skip(1).Select(l=>l.Split('\t')).ToDictionary(r=>r[0],r=>r[5]);
                        var seenImages=new System.Collections.Generic.HashSet<string>();
                        foreach(var line in File.ReadLines(@"..\Catalog\species-photos.tsv").Skip(1)) {
                            var fields=line.Split('\t');
                            sample.Species=fields[0];
                            sample.Variety="";
                            ui.Display();
                            var speciesImage=ui.headerImage;
                            var row=catalog.SpeciesPhotoFor(sample.Species);
                            var bitmap=speciesImage as BitmapFrame;
                            Check(bitmap!=null && bitmap.PixelWidth==1536 && bitmap.PixelHeight==1024 &&
                                row.SequenceEqual(fields) && row[3]==photoIds[fields[0]] && row[2]==row[3]+".jpg" &&
                                row[4]=="AI-generated illustration (ChatGPT)" && row[5]=="2026-12" &&
                                seenImages.Add(row[3]) && SameFile(@"..\Catalog\species-photos\"+row[2],"Species."+row[2]) &&
                                ui.UI<Border>("Banner").ToolTip.ToString().Contains("ChatGPT") &&
                                cultivarImage.Source==null && ui.UI<StackPanel>("CultivarPanel").Visibility==Visibility.Collapsed,
                                "species ID, JPEG and AI source for "+fields[0]);
                            var banner=ui.UI<Border>("Banner");
                            banner.Height=205;
                            banner.Measure(new Size(810,205));
                            banner.Arrange(new Rect(0,0,810,205));
                            ui.PaintHeader();
                            var drawing=(DrawingGroup)((DrawingBrush)banner.Background).Drawing;
                            var layer=drawing.Children.OfType<DrawingGroup>().Single();
                            var rect=layer.Children.OfType<ImageDrawing>().Single().Rect;
                            Check(Math.Abs(rect.Width/rect.Height-1.5)<0.00001 && layer.OpacityMask!=null && Math.Abs(rect.Width-banner.ActualWidth*.405)<.001 && rect.Top<=.001 &&
                                Math.Abs(rect.Right-banner.ActualWidth)<0.001 && rect.Bottom>=banner.ActualHeight-.001,
                                "aspect-preserving blended species header "+fields[0]);
                            if(fields[3]=="japanese-rosehip") {
                                banner.Height=296;
                                banner.Measure(new Size(1592,296));
                                banner.Arrange(new Rect(0,0,1592,296));
                                ui.PaintHeader();
                                var wide=(DrawingGroup)((DrawingBrush)banner.Background).Drawing;
                                var wideLayer=wide.Children.OfType<DrawingGroup>().Single();
                                var wideRect=wideLayer.Children.OfType<ImageDrawing>().Single().Rect;
                                Check(Math.Abs(wideRect.Top)<.001 && Math.Abs(wideRect.Width-296*1.8)<.001 &&
                                    296/wideRect.Height>=.83 && wideLayer.OpacityMask!=null,
                                    "rugosa panoramic plant card retains flower, bud and fruit");
                                banner.Height=205;
                            }
                            sample.Variety="Unlisted test cultivar 917";
                            ui.Display();
                            Check(ui.headerImage==speciesImage && catalog.PhotoFor(sample)==null,
                                "unmatched cultivar keeps species photo for "+fields[0]);
                        }
                        Check(seenImages.Count==75 && seenImages.Count==photoIds.Count,"all species illustrations linked");
                        sample.Species="Persimmon"; sample.Variety="Hachiya";
                        ui.Display();
                        Check(catalog.PhotoFor(sample)[1]=="Hachiya" && ui.headerImage is BitmapFrame &&
                            ui.UI<Border>("Banner").ToolTip.ToString().Contains("ChatGPT") &&
                            cultivarImage.Source is BitmapFrame && cultivarImage.ToolTip.ToString().Contains("Hachiya") &&
                            ui.UI<StackPanel>("CultivarPanel").Visibility==Visibility.Visible &&
                            cultivarImage.Stretch==Stretch.Uniform,"Hachiya cultivar photograph separate from species");
                        Check(catalog.SpeciesPhotoFor("Japonska nešplja")[2]=="loquat.jpg" &&
                            catalog.SpeciesPhotoFor("Nešplja")[2]=="medlar.jpg" &&
                            catalog.SpeciesPhotoFor("Ploščata breskev")[2]=="flat-peach.jpg",
                            "unambiguous species aliases, including flat peach without a fruit icon");
                        sample.Species="Unlisted test fruit";
                        ui.Display();
                        Check(ui.headerImage==ui.orchardHeader && ui.UI<Border>("Banner").ToolTip==null && cultivarImage.Source==null && cultivarImage.ToolTip==null,
                            "unlisted species clears previous header and credit");
                        sample.Species="Pear"; sample.Variety="Boskopski kosmač";
                        ui.Display();
                        Check(catalog.PhotoFor(sample)==null && ui.UI<Border>("Banner").ToolTip.ToString().Contains("Pyrus communis"),
                            "wrong cultivar uses the correct species");
                        sample.Species="Apple";
                        foreach(string variety in new[]{"Petrovača","Boskop","Elstar","Unknown test cultivar 917"}) {
                            sample.Variety=variety;
                            ui.Display();
                            Check(ui.headerImage is BitmapFrame && ui.UI<Border>("Banner").ToolTip.ToString().Contains("ChatGPT") &&
                                (cultivarImage.Source==null)==(variety=="Unknown test cultivar 917"),"header and separate variety "+variety);
                            var host=ui.UI<Border>("Banner");
                            foreach(var size in new[]{new Size(500,180),new Size(715,218),new Size(1560,295),new Size(2400,295)}) {
                                host.Height=size.Height;
                                host.Measure(size);
                                host.Arrange(new Rect(size));
                                ui.PaintHeader();
                                var group=(DrawingGroup)((DrawingBrush)host.Background).Drawing;
                                var image=group.Children.OfType<DrawingGroup>().Single().Children.OfType<ImageDrawing>().Single();
                                var fade=(GeometryDrawing)group.Children.Last();
                                double start=fade.Bounds.Left;
                                Check(start>=Math.Min(600,host.ActualWidth*.595)-.01 &&
                                    (size.Width<1500 || (start<=host.ActualWidth*.41 && image.Rect.Width<=host.ActualHeight*2.15+.01)),
                                    "header protects text and limits crop "+size.Width);
                                var tile=(BitmapSource)((ImageBrush)fade.Brush).ImageSource;
                                var pixels=new byte[tile.PixelWidth*4*tile.PixelHeight];
                                tile.CopyPixels(pixels,tile.PixelWidth*4,0);
                                int stride=tile.PixelWidth*4;
                                Check(Enumerable.Range(0,tile.PixelHeight).All(y=>pixels[y*stride+3]==255 && pixels[(y+1)*stride-1]==0) &&
                                    Enumerable.Range(0,tile.PixelHeight).Select(y=>pixels[y*stride+tile.PixelWidth/2*4]).Distinct().Count()>1,
                                    "dithered header fades from opaque to transparent "+size.Width);
                                Check(Math.Abs(host.ActualWidth-size.Width)<1 && Math.Abs(image.Rect.Right-host.ActualWidth)<0.001 &&
                                    Math.Abs(image.Rect.Width/image.Rect.Height-ui.headerImage.Width/ui.headerImage.Height)<0.00001,
                                    "header aspect ratio and right edge "+size.Width);
                            }
                        }
                        data.Trees.Clear(); ui.Refresh(null,true);
                        ui.Edit(null);
                        ui.Input("SpeciesInput").Text="Apple";
                        ui.Input("VarietyInput").Text="Elstar";
                        var elstar=ui.Draft();
                        ui.Mode(false);
                        data.Trees.Add(elstar);
                        ui.Refresh(elstar.Id,true);
                        Check(ui.headerImage is BitmapFrame && cultivarImage.Source is BitmapFrame && catalog.PhotoFor(elstar)[3].Contains("Elstar"),"new Elstar tree uses catalog photo");
                        data.Trees.Clear(); ui.Refresh(null,true);
                        ui.SelectMap(true);
                        var found=Place.Find("ljubljana").GetAwaiter().GetResult();
                        Check(found.Length>0 && found[0].Name=="Ljubljana" && found[0].Subtitle.Contains("Slovenia"),"Ljubljana in local place index");
                        Check(Place.Find("skofja loka").GetAwaiter().GetResult().First().Name=="Škofja Loka","place search ignores accents");
                        Check(Place.Find("sydney, australia").GetAwaiter().GetResult().First().Geo.X>150,"country-qualified place lookup");
                        Check(Place.Find("zzzznonexistent").GetAwaiter().GetResult().Length==0,"missing place has no invented result");
                        ui.Input("GoLocation").Text="ljubljana";
                        ui.Btn("GoCenter").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Check(ui.automatic && ui.requests!=null && ui.Btn("GoogleSatellite").Visibility==Visibility.Visible,
                              "search from a local map opens automatic imagery");
                        Check((ui.FromScreen(ui.Mid)-found[0].Geo).Length<1e-8 && ui.level==15 && ui.detail==Detail.Slovenia &&
                              !ui.clickedPoint.HasValue && !ui.Btn("AddHere").IsEnabled,"search zooms to Ljubljana without placing a tree");
                        foreach(string name in new[]{"100 Mile House","108 Mile Ranch"}) {
                            var match=Place.Find(name).GetAwaiter().GetResult().First();
                            ui.Input("GoLocation").Text=name;
                            ui.Btn("GoCenter").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            Check((ui.FromScreen(ui.Mid)-match.Geo).Length<1e-8 && !ui.clickedPoint.HasValue,
                                "numeric place name reaches the correct town: "+name);
                        }
                        var alternate=Place.Find("springfield, massachusetts").GetAwaiter().GetResult().First();
                        ui.VisitPlace(alternate);
                        ui.Btn("GoCenter").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Check((ui.FromScreen(ui.Mid)-alternate.Geo).Length<1e-8,"repeat search preserves the chosen town");
                        ui.VisitPlace(found[0]);
                        ui.Input("GoLocation").Text="zzzznonexistent";
                        ui.Btn("GoCenter").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Check((ui.FromScreen(ui.Mid)-found[0].Geo).Length<1e-8 && ui.Text("Coordinates").Text.Contains("not found"),
                            "no match leaves the map in place");
                        ui.FitOnline();
                        Check(ui.detail==Detail.None && ui.visibleTiles.Keys.All(k=>k.StartsWith("EOX2016/")),"overview uses EOX only");
                        var lj=new Point(14.51,46.05);
                        ui.SetView(lj,19);
                        Check(ui.detail==Detail.Slovenia && ui.visibleTiles.Keys.Any(k=>k.StartsWith("DOF025/")) &&
                            ui.visibleTiles.Keys.Any(k=>k.StartsWith("EOX2016/")),"Auto Ljubljana shows native GURS above the world mosaic");
                        var centerGrid=MapProjection.Ground(lj);
                        int matrix=matrixAtLevel[12];
                        double step=256*metres[matrix];
                        double fx=(centerGrid.X-370000)/step,fy=(196500-centerGrid.Y)/step;
                        var sourceTile=ui.visibleTiles["DOF025/"+matrix+"/"+(int)fx+"/"+(int)fy+".png"];
                        Point where=sourceTile.RenderTransform.Transform(new Point(256*(fx-(int)fx),256*(fy-(int)fy)));
                        Check((where+new Vector(Canvas.GetLeft(sourceTile),Canvas.GetTop(sourceTile))-ui.Mid).Length<1.1,
                            "GURS native image projected within a screen pixel at orchard zoom");
                        ui.SetView(new Point(16.3738,48.2082),19);
                        Check(ui.detail==Detail.Austria && ui.visibleTiles.Keys.Any(k=>k.StartsWith("AT/")) &&
                            !ui.visibleTiles.Keys.Any(k=>k.StartsWith("DOF025/")),"Auto Vienna clears previous layer");
                        ui.SetView(new Point(7.4474,46.9480),19);
                        Check(ui.detail==Detail.Switzerland && ui.visibleTiles.Keys.Any(k=>k.StartsWith("CH/")),"Auto Bern");
                        Check(DetailAt(new Point(13.77,45.65),19)==Detail.OpenAerialMap &&
                              DetailAt(new Point(14.31,46.62),19)==Detail.Austria,"Trieste and Klagenfurt are outside Slovenia");
                        Check(MapTiles.DetailUrl("AT/19/286020/181985.jpeg").EndsWith("/19/181985/286020.jpeg") &&
                              MapTiles.DetailUrl("CH/19/272999/184400.jpeg").EndsWith("/19/272999/184400.jpeg"),"different WMTS axis orders");
                        var abroad=new Point(-116.5953,34.4272);
                        ui.SetView(abroad,19);
                        Check(ui.detail==Detail.OpenAerialMap && ui.visibleTiles.Keys.Any(k=>k.StartsWith("OAM/")) &&
                            ui.visibleTiles.Keys.Any(k=>k.StartsWith("EOX2016/")),"Auto California has OpenAerialMap over EOX");
                        var blankPixels=new int[256*256];
                        var noData=BitmapFrame.Create(BitmapSource.Create(256,256,96,96,PixelFormats.Bgra32,null,blankPixels,1024));
                        Check(MapTiles.Coverage(noData)==MapTiles.Empty,"empty OpenAerialMap tile leaves base visible");
                        foreach(var item in ui.visibleTiles.Values) item.Source=Panel.GetZIndex(item)==0?noData:MapTiles.Empty;
                        ui.RequestTiles();
                        Check(ui.level==14 && !ui.HasDetail() && ui.visibleTiles.Keys.All(k=>k.StartsWith("EOX2016/")),
                            "no local coverage returns to readable satellite scale");
                        Check(ui.AutoStatus(false,false).Contains("No local detail"),"explain reduced zoom after empty OAM response");
                        ui.ZoomMap(ui.Mid,120);
                        Check(ui.level==15 && !ui.adjustOverview,"manual zoom retained after overview");
                        string opened=null;
                        ui.launchLink=url=>opened=url;
                        ui.Btn("GoogleSatellite").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Check(opened=="https://www.google.com/maps/@?api=1&map_action=map&center=34.4272000%2C-116.5953000&zoom=15&basemap=satellite",
                            "Google button opens map center in latitude-longitude order without a key");
                        ui.SelectGround(MapLocation.FromGeo(new Point(-116.595,34.427)));
                        ui.Btn("GoogleSatellite").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Check(opened.Contains("center=34.4270000%2C-116.5950000&zoom=19") && data.Trees.Count==0,
                            "Google button prefers selected location and does not save it");
                        ui.ClearSelection();
                        ui.SwitchLayer(Layer.Satellite);
                        ui.Input("GoLocation").Text="-33.8688, 151.2093";
                        ui.Btn("GoCenter").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        var sydney=new Point(151.2093,-33.8688);
                        Check(ui.satellite && ui.clickedPoint.Value.Geo==sydney && (ui.FromScreen(ui.Mid)-sydney).Length<1e-8,"exact coordinates in Sydney");
                        Check(ui.visibleTiles.Keys.All(k=>k.StartsWith("EOX2016/14/")) && ui.visibleTiles.Count>0 &&
                            MapTiles.SatelliteUrl("EOX2016/14/15073/9831.jpg").EndsWith("/g/14/9831/15073.jpg"),"world tiles use row then column");
                        ui.ReadCoordinates(ui.Mid);
                        Check(!ui.clickedPoint.Value.Grid.HasValue && (ui.clickedPoint.Value.Geo-sydney).Length<1e-8,"satellite click outside Slovenia");
                        ui.SwitchLayer(Layer.Streets);
                        Check((ui.FromScreen(ui.Mid)-sydney).Length<1e-8 && ui.clickedPoint.HasValue,"world layers preserve selection");
                        ui.SwitchLayer(Layer.Slovenia);
                        Check(ui.markers.Children.Count==0 && !ui.Btn("AddHere").IsEnabled,"GURS hides overseas selection");
                        ui.SwitchLayer(Layer.Satellite);
                        Check((ui.FromScreen(ui.Mid)-sydney).Length<1e-8,"return to overseas selection from GURS");
                        ui.Input("GoLocation").Text="90, 190";
                        ui.Btn("GoCenter").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Check(!ui.clickedPoint.HasValue && !ui.Btn("AddHere").IsEnabled,"reject out-of-bounds point without stale selection");
                        ui.Input("GoLocation").Text="-33.8688, 151.2093";
                        ui.Btn("GoCenter").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        ui.Btn("AddHere").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        ui.Input("SpeciesInput").Text="Apple";
                        var overseas=ui.Draft();
                        Check(overseas.Latitude==sydney.Y && overseas.Longitude==sydney.X && !overseas.E.HasValue && !overseas.N.HasValue,"foreign draft uses WGS84");
                        using(var world=new Store(Path.Combine(root,"world"))) {
                            world.Save(new System.Collections.Generic.List<Tree>{overseas,new Tree{Species="Pear",E=OrchardCenter.X,N=OrchardCenter.Y}});
                            world.Export(Path.Combine(root,"world.zip"));
                            bool invalid=false;
                            try { world.Save(new System.Collections.Generic.List<Tree>{new Tree{Species="Apple",Latitude=23,Longitude=-182}}); }
                            catch(InvalidDataException) { invalid=true; }
                            Check(invalid,"invalid longitude refused");
                        }
                        ui.Mode(false);
                        ui.SelectMap(true);
                        ui.SwitchLayer(Layer.Streets);
                        ui.SetView(reference,8);
                        ui.ReadCoordinates(ui.ToScreen(reference));
                        var oldCenter=ui.FromScreen(ui.Mid);
                        var oldLevel=ui.level;
                        ui.SwitchLayer(Layer.Slovenia);
                        Check(ui.aerial && (ui.FromScreen(ui.Mid)-oldCenter).Length<1e-8 && ui.level==oldLevel && ui.clickedPoint.HasValue,
                            "GURS switch keeps map center, zoom and Add plant here location");
                        ui.SetView(MapProjection.Geographic(new Point(462000,101000)),19);
                        Check(ui.visibleTiles.ContainsKey("DOF025/15/2566/2664.png") && ui.visibleTiles.Keys.All(k=>k.StartsWith("DOF025/")),
                            "GURS WMTS column and row at Ljubljana control point");
                        Check((ui.AerialGround(ui.Mid)-new Point(462000,101000)).Length<.001,"GURS D96 grid center");
                        var cursorPoint=ui.Mid+new Vector(42,-30);
                        Point groundUnderCursor=ui.AerialGround(cursorPoint);
                        ui.ZoomMap(cursorPoint,120);
                        Check((ui.AerialGround(cursorPoint)-groundUnderCursor).Length<.001,"GURS zoom around cursor");
                        ui.PanMap(new Vector(61,14));
                        Check((ui.AerialGround(cursorPoint+new Vector(61,14))-groundUnderCursor).Length<.001,"GURS drag keeps ground point");
                        ui.SetView(reference,19);
                        ui.ReadCoordinates(ui.Mid);
                        ui.Btn("AddHere").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Check(ui.editing && ui.draftPoint.HasValue && (ui.draftPoint.Value.Grid.Value-MapProjection.Ground(reference)).Length<.01 && data.Trees.Count==0,"Add plant here opens unsaved geolocated form");
                        ui.Mode(false);
                        ui.SwitchLayer(Layer.Streets);
                        ui.ChooseMap(false);
                        ui.Edit(null);
                        ui.Input("SpeciesInput").Text="Apple";
                        ui.Input("VarietyInput").Text="Gala";
                        ui.SetDraftDate(new PlantingDate{Year="2027"});
                        ui.Input("RootInput").Text="M9";
                        ui.Input("PlaceInput").Text="Južni vrt";
                        ui.Input("NotesInput").Text="Test\nČebele";
                        ui.SetStatus("Planned");
                        File.WriteAllBytes(source,Art.Png(Art.Logo,128));
                        ui.paths.Add(source);
                        ui.Btn("PickLocation").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        ui.ReadCoordinates(new Point(400,250));
                        ui.Btn("GoogleSatellite").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Check(opened==GoogleUrl(MapProjection.Geographic(OrchardCenter),19) && ui.picking,"local picker opens Google coordinates without leaving draft");
                        Check(ui.picking && ui.markers.Children.Count==1 && ui.Draft().E==null,"temporary pin in Add tree");
                        ui.Btn("CancelPick").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Check(ui.editing && !ui.picking && ui.Draft().E==null && ui.paths.Single()==source &&
                              ui.Draft().Notes.Contains("Čebele") && ui.Draft().Location=="Južni vrt","cancel preserves Add tree form and photo");
                        ui.mapPath=Path.Combine(root,"missing.tif");
                        ui.Btn("PickLocation").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Check(ui.picking && ui.requests!=null && ui.UI<DockPanel>("MapContent").Visibility==Visibility.Visible &&
                              ui.Btn("CancelPick").Visibility==Visibility.Visible,"picker opens online immediately");
                        ui.Input("GoLocation").Text="Ljubljana";
                        ui.Btn("GoCenter").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Check(ui.picking && !ui.candidate.HasValue && !ui.Btn("ConfirmPick").IsEnabled && ui.Draft().Notes.Contains("Čebele"),
                            "place search preserves tree draft without confirming a location");
                        ui.mapPath=TestMap(root);
                        ui.ChooseMap(true);
                        ui.SetView(reference,18);
                        var zoomAnchor=new Point(245,182);
                        Point beforeZoom=ui.FromScreen(zoomAnchor);
                        ui.ZoomMap(zoomAnchor,120);
                        Check((ui.FromScreen(zoomAnchor)-beforeZoom).Length<1e-8 && ui.level==19,"OSM cursor zoom");
                        ui.PanMap(new Vector(42,-50));
                        Check((ui.ToScreen(beforeZoom)-zoomAnchor-new Vector(42,-50)).Length<.001,"OSM drag");
                        ui.ReadCoordinates(ui.ToScreen(reference));
                        Check(ui.candidate.HasValue && !ui.Draft().E.HasValue && ui.Btn("ConfirmPick").IsEnabled,"OSM changes candidate only");
                        ui.ReadCoordinates(ui.ToScreen(new Point(18,46)));
                        Check(ui.candidate.HasValue && !ui.candidate.Value.Grid.HasValue && ui.Btn("ConfirmPick").IsEnabled,"OSM accepts foreign coordinates");
                        ui.ReadCoordinates(ui.ToScreen(reference));
                        ui.FinishPick(false);
                        Check(!ui.Draft().E.HasValue && ui.Draft().Notes.Contains("Čebele") && ui.paths.Single()==source,"cancel OSM pick preserves draft");
                        ui.BeginPick();
                        ui.ReadCoordinates(ui.ToScreen(reference));
                        ui.SwitchLayer(Layer.Slovenia);
                        Check(ui.candidate.HasValue && ui.Btn("ConfirmPick").IsEnabled && ui.markers.Children.Count==1,"GURS keeps draft marker on layer switch");
                        ui.ReadCoordinates(ui.ToScreen(reference));
                        ui.FinishPick(true);
                        Check((TreePoint(ui.Draft()).Value.Grid.Value-MapProjection.Ground(reference)).Length<.001 && data.Trees.Count==0,"OSM confirm waits for save");
                        ui.BeginPick();
                        ui.ChooseMap(false);
                        ui.ReadCoordinates(new Point(400,250));
                        ui.Btn("ConfirmPick").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Check((TreePoint(ui.Draft()).Value.Grid.Value-OrchardCenter).Length<.00001 && data.Trees.Count==0,"confirm changes only draft");
                        var draft=ui.Draft();
                        System.Threading.Tasks.Task.Run(()=>data.Upsert(draft,ui.paths)).GetAwaiter().GetResult();
                        File.Delete(source);
                        Check(File.Exists(data.Photo(data.Trees.Single().Photos.Single())),"saved managed copy without original");
                    } else {
                        using(var world=new Store(Path.Combine(root,"world"))) {
                            var overseas=world.Trees.First();
                            Check(overseas.Latitude==-33.8688 && overseas.Longitude==151.2093,"world coordinates survive restart");
                            world.Save(new System.Collections.Generic.List<Tree>());
                            world.Restore(Path.Combine(root,"world.zip"));
                            Check(world.Trees.First().Latitude==overseas.Latitude && world.Trees.First().Longitude==overseas.Longitude &&
                                TreePoint(world.Trees.Last()).Value.Grid==OrchardCenter,"mixed world and D96 backup");
                            data.Trees.Add(overseas);
                            ui.SelectMap(true);
                            ui.SwitchLayer(Layer.Satellite);
                            Check(ui.requests!=null,"online map opens directly after restart");
                            ui.FitOnline();
                            Check(ui.level<6 && ui.markers.Children.Count==2,"fit on multiple continents");
                            ui.SelectMap(false);
                            ui.Edit(overseas);
                            ui.BeginPick();
                            Check((ui.FromScreen(ui.Mid)-new Point(151.2093,-33.8688)).Length<1e-8,"edit opens on overseas tree");
                            ui.SetView(new Point(-122.4,37.7),15);
                            ui.ReadCoordinates(ui.Mid);
                            ui.FinishPick(true);
                            Check(Math.Abs(ui.Draft().Longitude.Value+122.4)<1e-8 && overseas.Longitude==151.2093,"relocation waits for save");
                            ui.Mode(false);
                            ui.ChooseMap(false);
                            data.Trees.Remove(overseas);
                        }
                        Tree t=data.Trees.Single();
                        Check(ui.UI<StackPanel>("SavedVariety").Children.OfType<TextBlock>().Any(x=>x.Text.Contains("crisp")) &&
                            ui.Text("Notes").Text.Contains("Čebele"),"saved variety details separate from notes");
                        Check((TreePoint(t).Value.Grid.Value-OrchardCenter).Length<.00001,"coordinates survive restart");
                        data.Trees.Add(new Tree{Species="Pear",E=OrchardCenter.X-52,N=OrchardCenter.Y-40});
                        ui.SelectMap(true);
                        ui.SwitchLayer(Layer.Streets);
                        ui.FitOnline();
                        Check(ui.markers.Children.Count==2 && ui.visibleTiles.Count>0,"OSM viewport with two markers");
                        ((Button)((Canvas)ui.markers.Children[1]).Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Check(ui.current.Id==data.Trees[1].Id,"OSM marker opens correct tree");
                        ui.SelectMap(true);
                        ui.SwitchLayer(Layer.Slovenia);
                        ui.FitOnline();
                        Check(ui.markers.Children.Count==2 && ui.visibleTiles.Count>0,"GURS fit to saved markers after restart");
                        var savedPin=(Canvas)ui.markers.Children[0];
                        var tip=new Point(Canvas.GetLeft(savedPin)+17,Canvas.GetTop(savedPin)+41);
                        Check((ui.AerialGround(tip)-TreePoint(t).Value.Grid.Value).Length<.001,"GURS pin remains anchored to saved D96 location");
                        ((Button)savedPin.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Check(ui.current.Id==t.Id,"GURS marker opens correct tree");
                        ui.SelectMap(true);
                        ui.ChooseMap(false);
                        var pin=(Canvas)ui.markers.Children[0];
                        var fruit=(Button)pin.Children[1];
                        Check(ui.markers.Children.Count==2 && ((Image)fruit.Content).Source==Art.Fruit("apple") &&
                              Math.Abs(Canvas.GetLeft(pin)+17-400)<.001 && Math.Abs(Canvas.GetTop(pin)+41-250)<.001,"saved fruit marker at same position");
                        ui.ZoomMap(new Point(400,250),120);
                        ui.PanMap(new Vector(16,25));
                        Check(Math.Abs(Canvas.GetLeft(pin)+17-416)<.001 && Math.Abs(Canvas.GetTop(pin)+41-275)<.001,"marker follows pan and zoom");
                        ui.Refresh(data.Trees[1].Id,true);
                        fruit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Check(ui.current.Id==t.Id,"marker opens correct tree");
                        data.Trees.RemoveAt(1);
                        ui.Edit(t);
                        ui.Input("PlaceInput").Text="Rob potoka";
                        ui.BeginPick();
                        Check(ui.markers.Children.Count==1 && ((Canvas)ui.markers.Children[0]).Tag.Equals(TreePoint(t).Value),"edit shows previous location");
                        ui.ReadCoordinates(new Point(425,260));
                        ui.FinishPick(false);
                        Check(Object.Equals(TreePoint(ui.Draft()),TreePoint(t)) && ui.Draft().Location=="Rob potoka","cancel preserves coordinates and edited text");
                        ui.BeginPick();
                        ui.ReadCoordinates(new Point(425,260));
                        ui.FinishPick(true);
                        Check(!Object.Equals(TreePoint(ui.Draft()),TreePoint(t)) && t.Location=="Južni vrt" && (TreePoint(t).Value.Grid.Value-OrchardCenter).Length<.00001,"edit stays pending until save");
                        ui.Mode(false);
                        ui.Refresh(t.Id,true);
                        Check(t.Species=="Apple" && t.Variety=="Gala" && t.Year=="2027" && t.Rootstock=="M9" && t.Location=="Južni vrt" && t.Notes.Contains("Čebele") && t.Status=="Planned","all fields persisted across processes");
                        Check(ui.current.Id==t.Id && ui.Text("Title").Text=="Apple" && ui.Text("Kind").Text=="Gala","restored card shows species above variety");
                        string photo=data.Photo(t.Photos.Single());
                        Check(Store.Picture(photo,300).PixelWidth==128,"saved image decodes");
                        Check(((ImageBrush)((Row)ui.list.Items[0]).Preview).ImageSource==Art.Fruit("apple"),
                            "saved Gala with a personal photo keeps the apple species icon after restart");
                        ui.Input("Search").Text="GALA čeb";
                        Check(ui.list.Items.Count==1,"multi-field search");
                        ui.filter="Planted"; ui.Refresh(null);
                        Check(ui.list.Items.Count==0,"status filter");
                        ui.Refresh(t.Id,true);
                        data.Export(zip);
                        ui.Edit(t); ui.SetStatus("Planted");
                        ui.Input("VarietyInput").Text="Golden Delicious";
                        data.Upsert(ui.Draft(),new string[0]);
                        Check(data.Trees.Single().Status=="Planted" && !File.Exists(photo),"edit status and remove photo");
                        string previous=data.Restore(zip);
                        Check(data.Trees.Single().Variety=="Gala" && File.Exists(photo) && Object.Equals(TreePoint(data.Trees.Single()),TreePoint(t)),"restore full backup, coordinates and photo");
                        Check(File.Exists(previous),"automatic backup before restore");
                        string broken=Path.Combine(root,"broken.zip");
                        File.Copy(zip,broken);
                        using(var f=File.Open(broken,FileMode.Open,FileAccess.ReadWrite))
                        using(var z=new ZipArchive(f,ZipArchiveMode.Update)) {
                            z.GetEntry("Photos/"+t.Photos.Single()).Delete();
                        }
                        bool refused=false;
                        try { data.Restore(broken,()=>{throw new Exception("Invalid backup must never trigger recovery");}); } catch(InvalidDataException) { refused=true; }
                        Check(refused && File.Exists(photo) && data.Trees.Single().Id==t.Id,"missing photo rejected without replacing current orchard");
                        data.Restore(previous);
                        Check(data.Trees.Single().Variety=="Golden Delicious","automatic backup also restores");
                        Check(!Store.ValidYear("20a4") && Store.ValidYear("") && Store.ValidYear("2024"),"optional year validation");
                        ui.Edit(null);
                        ui.Input("SpeciesInput").Text="Cherry";
                        ui.Input("VarietyInput").Text="Moja češnja 739x";
                        ui.Input("RootInput").Text="Unknown";
                        data.Upsert(ui.Draft(),new string[0]);
                        foreach(int y in new[]{1923,1928,2010,2014,2018,2022,2026}) {
                            string path=Library.Document(y,root);
                            var manifest=File.ReadAllLines(@"..\references\books.csv");
                            Check(Path.GetDirectoryName(path)==Path.Combine(root,"references") &&
                                manifest.Any(l=>l.Split(',')[0].Trim('"')==Path.GetFileName(path)) &&
                                ui.Btn("Open"+y)!=null,"local PDF lookup "+y);
                            var book=Library.Document(y,Path.GetFullPath(".."));
                            if(File.Exists(book)) {
                                int[] years={1923,1928,2010,2014,2018,2022,2026};
                                int i=Array.IndexOf(years,y);
                                int count=new[]{432,122,110,74,148,159,155}[i];
                                int page=new[]{19,12,8,22,36,33,35}[i];
                                var searchPage=SearchPage.Read(y,book,count)[page-1];
                                int pos=searchPage.Key.IndexOf(Catalog.Fold("BELIČNIK"),StringComparison.Ordinal);
                                Check(pos>=0 && searchPage.Box(pos,1000,1000).Width>0,
                                    "matching PDF index and Beličnik highlight "+y);
                            }
                        }
                    }
                    ui.Mode(false);
                    ui.win.Close();
                }
                if(args[0]=="verify") {
                    using(var saved=new Store(Path.Combine(root,"Data"))) {
                        Check(saved.Trees.Any(x=>x.Variety=="Moja češnja 739x" && x.Rootstock=="Unknown"),"custom variety and Unknown persist");
                    }
                    string folder=Path.Combine(root,"recovery");
                    Directory.CreateDirectory(folder);
                    File.WriteAllText(Path.Combine(folder,"orchard.json"),"{broken");
                    using(var damaged=new Store(folder)) {
                        Check(damaged.NeedsRecovery,"detect unreadable tree file");
                        string old=damaged.Restore(zip);
                        Check(File.ReadAllText(old)=="{broken" && damaged.Trees.Single().Variety=="Gala","restore backup and preserve damaged file");
                    }
                }
                app.Shutdown();
                return 0;
            } catch(Exception e) { Console.WriteLine(e); return 1; }
        }
    }
}
