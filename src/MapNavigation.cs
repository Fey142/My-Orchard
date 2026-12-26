using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Orchard
{
    internal static class CoordinateSearch
    {
        const string Separator=@"(?:\s*[,;]\s*|\s+)";
        const string Number=@"([+-]?[0-9]{1,6}(?:\.[0-9]+)?)";
        const string Angle=@"([0-9]{1,3})\s*(?:[°º]|DEG|D)\s*([0-9]{1,2})\s*['′’‘]\s*([0-9]{1,2}(?:[.,][0-9]+)?)\s*(?:[""″”“]|''|′′)\s*";
        static readonly Regex Dms=new Regex("^"+Angle+@"([NS])\s*[,;]?\s*"+Angle+"([EW])$");
        static readonly Regex Pair=new Regex("^"+Number+Separator+Number+"$");
        static readonly Regex Grid=new Regex(@"^(?:(?:D96/TM|EPSG:3794)\s*:?\s*)?(?:E\s*[=:]?\s*)?([0-9]{6}(?:\.[0-9]+)?)"+
            Separator+@"(?:N\s*[=:]?\s*)?([0-9]{1,6}(?:\.[0-9]+)?)$");

        static double Value(Match match,int i) {
            return Double.Parse(match.Groups[i].Value.Replace(',','.'),CultureInfo.InvariantCulture);
        }
        static double Degrees(Match match,int i) {
            double minutes=Value(match,i+1),seconds=Value(match,i+2);
            if(minutes>=60 || seconds>=60) return Double.NaN;
            double angle=Value(match,i)+minutes/60+seconds/3600;
            string direction=match.Groups[i+3].Value;
            return direction=="S" || direction=="W"?-angle:angle;
        }
        // false means a place query. A malformed coordinate must never select a similar place.
        internal static bool Parse(string input,out MapLocation location,out string error) {
            string text=input.Trim().ToUpperInvariant().Replace('−','-');
            location=default(MapLocation);
            error=null;
            // A decimal comma in GPS is unambiguous with a semicolon separator.
            if(text.Contains(";") && !text.Contains(".")) text=text.Replace(',','.');
            // Explicit northing labels also separate decimal-comma grid values.
            var grid=Grid.Match(Regex.IsMatch(text,@"\bN\s*[=:]?\s*\d")?
                Regex.Replace(text,@"(?<=\d),(?=\d)","."):text);
            if(grid.Success) {
                var point=new Point(Value(grid,1),Value(grid,2));
                location=MapLocation.FromGrid(point);
                if(!MapProjection.InRegion(location.Geo)) error="Use D96/TM easting then northing in Slovenia.";
                return true;
            }
            var angle=Dms.Match(text);
            var pair=Pair.Match(text);
            if(!angle.Success && !pair.Success) {
                // Numeric place names ("100 Mile House", "1A") belong to GeoNames.
                // Keep malformed numeric pairs, grid labels and DMS out of place lookup.
                bool coordinateSyntax=Regex.IsMatch(text,@"^(?:[EN]\s*[=:]?\s*[0-9]|D96/TM|EPSG:3794)|[°º′″]") ||
                    Regex.IsMatch(text,@"^[+-]?\d[\d.,;\s+\-'"":NSEW]*$") ||
                    Regex.IsMatch(text,@"^\d{1,3}\s*(?:DEG|D)\s*\d");
                if(!coordinateSyntax) return false;
                error="Invalid coordinates. Use latitude, longitude or D96/TM E, N.";
                return true;
            }
            double lat=angle.Success?Degrees(angle,1):Value(pair,1);
            double lon=angle.Success?Degrees(angle,5):Value(pair,2);
            var geo=new Point(lon,lat);
            if(!(Math.Abs(lat)<=90 && Math.Abs(lon)<=180))
                error="Check latitude (±90°), longitude (±180°) and minutes and seconds (below 60).";
            else if(!MapProjection.OnWorldMap(geo))
                error="This map only displays latitudes up to 85.0511° north or south.";
            else location=MapLocation.FromGeo(geo);
            return true;
        }
    }

    sealed partial class App
    {
        MapBookmark editingBookmark;
        void SetupBookmarks() {
            Click("OpenBookmarks",()=>{
                ClosePlaces();
                Show("BookmarksPanel",true);
                RefreshBookmarks();
            });
            Click("CloseBookmarks",CloseBookmarks);
            Click("CancelBookmark",()=>EditBookmark(null));
            Click("SaveBookmark",SaveBookmark);
            Input("BookmarkName").KeyDown+=(s,e)=>{
                if(e.Key==Key.Enter) { e.Handled=true; SaveBookmark(); }
            };
        }
        void CloseBookmarks() {
            Show("BookmarksPanel",false);
            Btn("OpenBookmarks").Focus();
        }
        void EditBookmark(MapBookmark item) {
            editingBookmark=item;
            Show("BookmarkError",false);
            Show("BookmarkMove",item!=null);
            Show("CancelBookmark",item!=null);
            UI<CheckBox>("BookmarkMove").IsChecked=false;
            Text("BookmarkHeading").Text=Lang.T(item==null?"Save current map center":"Edit bookmark");
            var center=ViewCenter();
            Text("BookmarkCenter").Text=String.Format(Inv,"{0:F7}, {1:F7}",center.Y,center.X);
            var input=Input("BookmarkName");
            input.Text=item==null?"":item.Name;
            input.Focus();
            input.SelectAll();
            input.BringIntoView();
        }
        void RefreshBookmarks() {
            EditBookmark(null);
            var rows=UI<StackPanel>("BookmarkRows");
            rows.Children.Clear();
            foreach(var item in db.Bookmarks.OrderBy(b=>b.Name,StringComparer.CurrentCultureIgnoreCase)) {
                var row=new DockPanel{Margin=new Thickness(0,4,0,0)};
                var delete=new Button{Content=Lang.T("Delete"),Margin=new Thickness(5,0,0,0)};
                var edit=new Button{Content=Lang.T("Edit"),Margin=new Thickness(5,0,0,0)};
                var name=new Button{Content=new TextBlock{Text=item.Name,TextTrimming=TextTrimming.CharacterEllipsis},
                    HorizontalContentAlignment=HorizontalAlignment.Left,ToolTip=String.Format(Inv,"{0}\n{1:F7}, {2:F7}",item.Name,item.Latitude,item.Longitude)};
                System.Windows.Automation.AutomationProperties.SetName(name,item.Name);
                System.Windows.Automation.AutomationProperties.SetName(edit,edit.Content+" "+item.Name);
                System.Windows.Automation.AutomationProperties.SetName(delete,delete.Content+" "+item.Name);
                edit.Click+=(s,e)=>EditBookmark(item);
                delete.Click+=(s,e)=>{
                    if(Ask(Lang.T("Delete this bookmark?")+"\n"+item.Name)) DeleteBookmark(item);
                };
                name.Click+=(s,e)=>VisitBookmark(item);
                DockPanel.SetDock(delete,Dock.Right);
                DockPanel.SetDock(edit,Dock.Right);
                row.Children.Add(delete);
                row.Children.Add(edit);
                row.Children.Add(name);
                rows.Children.Add(row);
            }
        }
        void BookmarkError(string text) {
            Text("BookmarkError").Text=Lang.T(text);
            Show("BookmarkError",true);
            Text("BookmarkError").BringIntoView();
        }
        void CommitBookmarks(List<MapBookmark> items) {
            try { db.SaveBookmarks(items); }
            catch(Exception ex) {
                System.Diagnostics.Trace.WriteLine(ex);
                BookmarkError("Could not save bookmarks.");
                return;
            }
            RefreshBookmarks();
        }
        void DeleteBookmark(MapBookmark item) {
            var next=new List<MapBookmark>(db.Bookmarks);
            if(next.Remove(item)) CommitBookmarks(next);
        }
        void SaveBookmark() {
            string name=Input("BookmarkName").Text.Trim();
            if(name.Length==0) { BookmarkError("Enter a bookmark name."); return; }
            var old=editingBookmark;
            if(db.Bookmarks.Any(b=>b!=old && String.Equals(b.Name,name,StringComparison.OrdinalIgnoreCase))) {
                BookmarkError("This name is already in use.");
                return;
            }
            bool move=old==null || UI<CheckBox>("BookmarkMove").IsChecked==true;
            var center=move?ViewCenter():new Point(old.Longitude,old.Latitude);
            if(!MapProjection.OnWorldMap(center)) {BookmarkError("Invalid map bookmark.");return;}
            var item=new MapBookmark{Name=name,Latitude=center.Y,Longitude=center.X,
                Zoom=move?(online?level:19):old.Zoom,
                LocalScale=move?(online?0:mapImage.RenderTransform.Value.M11):old.LocalScale};
            var next=new List<MapBookmark>(db.Bookmarks);
            if(old==null) next.Add(item);
            else {
                int index=next.IndexOf(old);
                if(index<0) { RefreshBookmarks(); return; }
                next[index]=item;
            }
            CommitBookmarks(next);
        }
        void VisitBookmark(MapBookmark item) {
            CloseBookmarks();
            ClosePlaces();
            Input("GoLocation").Clear();
            var point=new Point(item.Longitude,item.Latitude);
            ClearSelection();
            if(!online && item.LocalScale>0 && localAvailable && MapProjection.InRegion(point)) {
                var inverse=pixelToGround;
                inverse.Invert();
                var pixel=inverse.Transform(MapProjection.Ground(point));
                double scale=Math.Max(fitScale/4,Math.Min(fitScale*32,item.LocalScale));
                fitted=false;
                mapImage.RenderTransform=new MatrixTransform(scale,0,0,scale,Mid.X-scale*pixel.X,Mid.Y-scale*pixel.Y);
                PositionMarkers();
            } else {
                if(!online || !CanNavigate(point)) SwitchLayer(Layer.Auto);
                SetView(point,item.Zoom,true);
            }
            Text("Coordinates").Text=String.Format(Inv,"{0:F7}, {1:F7}",point.Y,point.X);
        }
    }
}
