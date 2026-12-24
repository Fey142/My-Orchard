using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Orchard
{
    sealed partial class App
    {
        enum Layer { Streets, Slovenia, Satellite, Auto }
        Layer layer=Layer.Auto;
        bool aerial { get {return layer==Layer.Slovenia;} }
        bool automatic { get {return layer==Layer.Auto;} }
        bool satellite { get {return layer==Layer.Satellite;} }
        int MinLevel { get {return aerial?6:0;} }
        bool CanNavigate(Point geo) {
            return aerial?MapProjection.InRegion(geo):MapProjection.OnWorldMap(geo);
        }
        bool online, localAvailable, preferOnline;
        MapLocation? clickedPoint;
        Canvas tiles;
        int level=8;
        bool adjustOverview, noDetailOverview;
        Point lastViewCenter;
        int lastViewZoom=-1;
        Point mapCenter;
        DispatcherTimer settle;
        CancellationTokenSource requests;
        readonly Dictionary<string,Image> visibleTiles=new Dictionary<string,Image>();
        readonly HashSet<Image> loading=new HashSet<Image>();
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;

        void SetupOnline() {
            tiles=UI<Canvas>("Tiles");
            settle=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(240)};
            settle.Tick+=(s,e)=>{settle.Stop();RequestTiles();};
            win.Closed+=(s,e)=>StopTiles();
            Click("ZoomIn",()=>ZoomMap(Mid,120));
            Click("ZoomOut",()=>ZoomMap(Mid,-120));
            SetupPlaceSearch();
            Click("GoogleSatellite",OpenGoogleSatellite);
            UI<System.Windows.Documents.Hyperlink>("DetailSource").Click+=(s,e)=>OpenLink(DetailUrl(detail));
            Click("RetryTiles",()=>{
                if(detail==Detail.Slovenia) { unavailable.Clear();resumePof=DateTime.MinValue;RenderTiles(); }
                else RequestTiles();
            });
            Click("ExitPick",()=>FinishPick(false));
            Click("AddHere",()=>{
                if(!clickedPoint.HasValue || editing) return;
                MapLocation location=clickedPoint.Value;
                Edit(null);
                draftPoint=location;
                UpdatePin();
            });
            Link("SatelliteSource","https://cloudless.eox.at");
            Link("SatelliteLicense","https://creativecommons.org/licenses/by/4.0/");
            Link("Attribution","https://www.openstreetmap.org/copyright");
            UI<System.Windows.Documents.Hyperlink>("GursSource").Click+=(s,e)=>OpenLink(hasPof || wanted.Count>0?
                "https://clss.si/":"https://www.e-prostor.gov.si/dostopi/javni-dostop/");
            Link("GursLicense","https://creativecommons.org/licenses/by/4.0/");
        }
        void Link(string control,string url) {
            UI<System.Windows.Documents.Hyperlink>(control).Click+=(s,e)=>OpenLink(url);
        }
        Action<string> launchLink=url=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url){UseShellExecute=true});
        void OpenLink(string url) {
            try { launchLink(url); }
            catch(Exception){Message(url);}
        }
        void SwitchLayer(Layer next) {
            if(online && layer==next) return;
            if(online) {
                var center=LonLat(mapCenter);
                var focus=picking?(candidate??draftPoint):clickedPoint;
                bool returning=aerial && focus.HasValue && !focus.Value.Grid.HasValue;
                StopTiles();
                layer=next;
                UpdateLayer();
                requests=new CancellationTokenSource();
                DrawMarkers();
                var selected=picking?candidate:clickedPoint;
                bool visible=selected.HasValue && OnLayer(selected.Value);
                Btn("AddHere").IsEnabled=!picking && visible;
                Btn("ConfirmPick").IsEnabled=picking && visible;
                if(visible) ShowPoint(selected.Value);
                else Text("Coordinates").Text=picking?Lang.T("Click the tree trunk"):Lang.T("Click to choose a location");
                if(returning) SetView(focus.Value.Geo,satellite?14:19);
                else if(!CanNavigate(center)) FitOnline();
                else SetView(center,level);
                return;
            }
            layer=next;
            ChooseMap(true);
        }
        void UpdateLayer() {
            Show("AirCredit",aerial);
            UI<System.Windows.Documents.Run>("GursLayer").Text="Geodetska uprava Republike Slovenije (GURS) · DOF025";
            Show("SatelliteCredit",satellite || automatic);
            Show("DetailCredit",false);
            Show("StreetCredit",layer==Layer.Streets);
            UI<System.Windows.Documents.Run>("AirDate").Text=Lang.T("Service as accessed ")+DateTime.Today.ToString("yyyy-MM-dd",Inv)+" · ";
        }
        void ChooseMap(bool useOnline) {
            preferOnline=useOnline;
            DisplayMap(useOnline);
        }
        void DisplayMap(bool useOnline) {
            StopTiles();
            online=useOnline;
            clickedPoint=null;
            bool available=online || localAvailable;
            UpdateLayer();
            Show("MapUnavailable",!online && !localAvailable);
            Show("MapContent",available);
            Show("GoogleSatellite",available);
            Show("OnlineCenter",available);
            Show("MapImage",!online);
            Show("Tiles",online);
            Show("LocalLegend",!online);
            Show("OnlineLegend",online);

            Show("PickActions",picking);
            Show("ExitPick",picking && !available);
            Show("AddHere",!picking);
            Btn("AddHere").IsEnabled=false;
            Btn("ConfirmPick").IsEnabled=picking && candidate.HasValue && OnLayer(candidate.Value);
            Text("Coordinates").Text=picking?Lang.T("Click the tree trunk"):Lang.T("Click to choose a location");
            if(picking && candidate.HasValue && OnLayer(candidate.Value)) ShowPoint(candidate.Value);
            markers.Children.Clear();
            if(!available) return;
            fitted=true;
            if(online) {
                requests=new CancellationTokenSource();
                var focus=candidate??draftPoint;
                if(picking && focus.HasValue && OnLayer(focus.Value))
                    SetView(focus.Value.Geo,satellite?15:20);
                else FitOnline();
            } else if(mapView.ActualWidth>0 && mapView.ActualHeight>0) FitMap();
            DrawMarkers();
        }
        void StopTiles() {
            ClosePlaces();
            settle.Stop();
            if(requests!=null){requests.Cancel();requests.Dispose();requests=null;}
            tiles.Children.Clear();visibleTiles.Clear();loading.Clear();
            detail=Detail.None;
            ClearSheets();
            Text("TileStatus").Text="";
            Show("RetryTiles",false);
        }
        void ShowPoint(MapLocation p) {
            Text("Coordinates").Text=(!online || aerial) && p.Grid.HasValue?
                String.Format(Inv,"E {0:F2}   N {1:F2}",p.Grid.Value.X,p.Grid.Value.Y):
                String.Format(Inv,"{0:F7}, {1:F7}",p.Geo.Y,p.Geo.X);
        }
        void ClearSelection() {
            candidate=null;
            clickedPoint=null;
            Btn("ConfirmPick").IsEnabled=Btn("AddHere").IsEnabled=false;
            DrawMarkers();
        }
        void SelectGround(MapLocation ground) {
            if(picking) {
                candidate=ground;
                Btn("ConfirmPick").IsEnabled=true;
            } else {
                clickedPoint=ground;
                Btn("AddHere").IsEnabled=true;
            }
            ShowPoint(ground);
            DrawMarkers();
        }

        // Use the advertised GURS EPSG:3794_BDOF5 grid. Normalise D96 metres
        // to keep a comparable screen scale to Web Mercator near 46° N.
        const double Span=27840000;
        static readonly double[] metres={420,280,210,140,98,70,49,28,14,11.2,7,2.8,1.4,.7,.28,.14};
        static readonly int[] columns={3,4,5,8,11,15,21,36,72,90,144,359,718,1435,3586,7171};
        static readonly int[] rows={2,3,4,5,7,10,14,24,48,59,95,236,471,941,2351,4702};
        static readonly int[] matrixAtLevel={0,0,0,2,4,6,7,8,10,11,12,13,14,15,15,15,15}; // zoom 6..22
        static Point GridWorld(Point ground) {
            return new Point((ground.X-370000)/Span,(196500-ground.Y)/Span);
        }
        Point AerialGround(Point screen) {
            Point w=mapCenter+(screen-Mid)/Scale;
            return new Point(370000+w.X*Span,196500-w.Y*Span);
        }
        Point World(Point geo) {
            if(aerial) return GridWorld(MapProjection.Ground(geo));
            double phi=geo.Y*Math.PI/180;
            return new Point((geo.X+180)/360,(1-Math.Log(Math.Tan(Math.PI/4+phi/2))/Math.PI)/2);
        }
        Point LonLat(Point w) {
            if(aerial) return MapProjection.Geographic(new Point(370000+w.X*Span,196500-w.Y*Span));
            return new Point(360*w.X-180,Math.Atan(Math.Sinh(Math.PI*(1-2*w.Y)))*180/Math.PI);
        }
        double Scale {get{return 256.0*(1<<level);}}
        Point Mid {get{return new Point(mapView.ActualWidth/2,mapView.ActualHeight/2);}}
        Point ToScreen(Point geo) {return Mid+(World(geo)-mapCenter)*Scale;}
        Point FromScreen(Point pixel) {return LonLat(mapCenter+(pixel-Mid)/Scale);}
        void SetView(Point geo,int zoom) {
            fitted=false;mapCenter=World(geo);level=Math.Max(MinLevel,zoom);RenderTiles(true);
        }
        void FitOnline() {
            Rect area=Rect.Empty;
            foreach(var tree in db.ActivePlants) {
                var point=TreePoint(tree);
                if(!point.HasValue || (picking && tree.Id==original.Id)) continue;
                if(OnLayer(point.Value)) area.Union(World(point.Value.Geo));
            }
            MapLocation? extra=picking?(candidate??draftPoint):clickedPoint;
            if(extra.HasValue && OnLayer(extra.Value)) area.Union(World(extra.Value.Geo));
            if(area.IsEmpty) {
                if(satellite || automatic) {
                    mapCenter=new Point(.5,.5);
                    level=mapView.ActualWidth>=1024 && mapView.ActualHeight>=700?2:mapView.ActualHeight>=350?1:0;
                } else { mapCenter=World(new Point(14.98,46.13));level=8; }
            } else {
                mapCenter=new Point(area.Left+area.Width/2,area.Top+area.Height/2);
                level=satellite?15:20;
                while(level>MinLevel && (area.Width*Scale>mapView.ActualWidth-110 ||
                      area.Height*Scale>mapView.ActualHeight-110)) level--;
            }
            fitted=true;
            RenderTiles(true);
        }
        void RenderTiles(bool initial=false) {
            // The attribution footer may resize the canvas after switching providers.
            // A layout pass is not user navigation.
            if(initial || lastViewZoom!=level || lastViewCenter!=mapCenter) {
                noDetailOverview=false;
                adjustOverview=initial && automatic && level>15;
                lastViewZoom=level;
                lastViewCenter=mapCenter;
            }
            if(!online || requests==null || Mid.X<=0 || Mid.Y<=0) return;
            if(!aerial) {
                mapCenter.X=Math.Max(0,Math.Min(1,mapCenter.X));
                mapCenter.Y=Math.Max(0,Math.Min(1,mapCenter.Y));
            }
            var active=new HashSet<string>();
            var source=PresentationSource.FromVisual(tiles);
            var dpi=source==null?Matrix.Identity:source.CompositionTarget.TransformToDevice;
            if(automatic) RenderDetail(active,dpi);
            bool localOnly=hasPof && gaps.Count==0 && wanted.Count==0;
            if(!localOnly) RenderGrid(active,dpi,null);
            // Preserve the viewport height when the last sheet loads. Changing
            // it could expose another sheet and repeatedly toggle the credit.
            UI<TextBlock>("SatelliteCredit").Visibility=localOnly?Visibility.Hidden:
                satellite || automatic?Visibility.Visible:Visibility.Collapsed;
            foreach(string k in visibleTiles.Keys.Where(k=>!active.Contains(k)).ToList()){
                var image=visibleTiles[k];
                if(image.Tag!=null) ((CancellationTokenSource)image.Tag).Cancel();
                tiles.Children.Remove(image);visibleTiles.Remove(k);
            }
            PositionMarkers();
            settle.Stop();
            settle.Start();
        }
        Image Tile(string path,HashSet<string> active,bool overlay) {
            active.Add(path);
            Image image;
            if(!visibleTiles.TryGetValue(path,out image)) {
                image=new Image{Stretch=Stretch.Fill,IsHitTestVisible=false,SnapsToDevicePixels=true};
                Panel.SetZIndex(image,overlay?1:0);
                visibleTiles[path]=image;
                tiles.Children.Add(image);
            }
            return image;
        }
        void RenderGrid(HashSet<string> active,Matrix dpi,string overlay) {
            bool mosaic=overlay==null && (satellite || automatic);
            int z=aerial?matrixAtLevel[level-6]:Math.Min(level,mosaic?14:19);
            int width=aerial?columns[z]:1<<z,height=aerial?rows[z]:1<<z;
            double size=aerial?256*metres[z]*Scale/Span:Scale/width;
            Point origin=new Point(mapCenter.X*Scale-Mid.X,mapCenter.Y*Scale-Mid.Y);
            // Snap adjacent tile edges to the same physical pixel to avoid hairline seams.
            for(int y=Math.Max(0,(int)Math.Floor(origin.Y/size));y<height && y*size<origin.Y+2*Mid.Y;y++)
                for(int x=Math.Max(0,(int)Math.Floor(origin.X/size));x<width && x*size<origin.X+2*Mid.X;x++) {
                    string pattern=overlay??(aerial?"DOF025/{0}/{1}/{2}.png":mosaic?"EOX2016/{0}/{1}/{2}.jpg":"{0}/{1}/{2}.png");
                    Image image=Tile(String.Format(Inv,pattern,z,x,y),active,overlay!=null);
                    double left=Math.Round((x*size-origin.X)*dpi.M11)/dpi.M11;
                    double top=Math.Round((y*size-origin.Y)*dpi.M22)/dpi.M22;
                    image.Width=Math.Round(((x+1)*size-origin.X)*dpi.M11)/dpi.M11-left;
                    image.Height=Math.Round(((y+1)*size-origin.Y)*dpi.M22)/dpi.M22-top;
                    Canvas.SetLeft(image,left);Canvas.SetTop(image,top);
                }
        }
        async void RequestTiles() {
            if(!online || requests==null) return;
            var cancel=requests.Token;
            RequestSheet();
            Show("RetryTiles",false);
            Text("TileStatus").Text=Lang.T("Loading map…");
            var batch=visibleTiles.Where(p=>p.Value.Source==null && !loading.Contains(p.Value))
                .OrderBy(p=>Panel.GetZIndex(p.Value)==2?-1:Panel.GetZIndex(p.Value)).ThenBy(p=>Math.Abs(Canvas.GetLeft(p.Value)+p.Value.Width/2-Mid.X)+
                            Math.Abs(Canvas.GetTop(p.Value)+p.Value.Height/2-Mid.Y)).ToArray();
            foreach(var pair in batch) loading.Add(pair.Value);
            await Task.WhenAll(batch.Select(pair=>Fetch(pair.Key,pair.Value,cancel)));
            if(!cancel.IsCancellationRequested) {
                bool pending=visibleTiles.Values.Any(i=>loading.Contains(i));
                bool failed=!pending && visibleTiles.Values.Any(i=>i.Source==null);
                if(adjustOverview && wanted.Count==0 && !pending && !failed && !HasDetail()) {
                    // A close-up of a 10 m mosaic is unreadable. Keep the point
                    // centered and let subsequent manual zoom gestures take priority.
                    fitted=false;
                    level=14;
                    RenderTiles();
                    noDetailOverview=true;
                    return;
                }
                Text("TileStatus").Text=automatic?AutoStatus(pending,failed):aerial && visibleTiles.Count==0?Lang.T("Outside coverage. Use Fit to view."):pending?Lang.T("Loading map…"):failed?Lang.T("Map incomplete. Check your connection."):satellite?Lang.T("2016–17 · 10 m/pixel · Use coordinates for trees"):aerial?Lang.T("Source: 25 cm/pixel · aerial photo"):Lang.T("Scroll to zoom · Drag to pan");
                Show("RetryTiles",failed || (detail==Detail.Slovenia && gaps.Count>0 && LocalView(level,viewCount) && !pofLimited));
            }
        }
        async Task Fetch(string path,Image image,CancellationToken cancel) {
            using(var target=CancellationTokenSource.CreateLinkedTokenSource(cancel)) {
                image.Tag=target;
                try {
                    var token=target.Token;
                    var frame=path.StartsWith("POF/",StringComparison.Ordinal)
                        ?await Task.Run(()=>pof.Load(path,token),token)
                        :await Task.Run(()=>MapTiles.Load(path,token),token);
                    if(!token.IsCancellationRequested) image.Source=frame;
                } catch(Exception) {
                    if(!target.IsCancellationRequested && path.StartsWith("POF/",StringComparison.Ordinal)) {
                        var id=path.Split('/')[1];
                        pof.Reject(id);
                        unavailable[id]=DateTime.UtcNow.AddMinutes(15);
                        RenderTiles();
                    }
                }
                finally { image.Tag=null;loading.Remove(image); }
            }
        }
    }
}
