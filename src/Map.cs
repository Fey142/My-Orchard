using System;
using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Orchard
{
    sealed partial class App
    {
        Canvas mapView;
        Image mapImage;
        Point lastDrag,press;
        bool dragging;
        Matrix pixelToGround;
        Point centerPixel;
        string mapPath=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"references","orchard-orthophoto.tif");
        double fitScale;
        bool fitted=true;
        bool picking;
        MapLocation? draftPoint, candidate;
        Canvas markers;

        static MapLocation? TreePoint(Tree tree)
        {
            if(tree.E.HasValue && tree.N.HasValue)
                return MapLocation.FromGrid(new Point(tree.E.Value,tree.N.Value));
            if(tree.Longitude.HasValue && tree.Latitude.HasValue)
                return MapLocation.FromGeo(new Point(tree.Longitude.Value,tree.Latitude.Value));
            return null;
        }

        bool OnLayer(MapLocation location) {
            return online && !aerial ? MapProjection.OnWorldMap(location.Geo) : location.Grid.HasValue;
        }

        void UpdatePin()
        {
            Btn("PickLocation").Background=draftPoint.HasValue?theme["PlantedFill"]:Brushes.Transparent;
        }

        void BeginPick()
        {
            CloseSuggestions();
            picking=true;
            candidate=null;
            SelectMap(true);
            Btn("CancelPick").Focus();
        }

        void FinishPick(bool confirm)
        {
            if(confirm && candidate.HasValue) draftPoint=candidate;
            candidate=null;
            picking=false;
            SelectMap(false);
            UpdatePin();
            Btn("PickLocation").Focus();
        }

        void OpenTree(string id)
        {
            if(picking) return;
            SelectMap(false);
            Refresh(id,true);
        }

        void AddMarker(MapLocation ground,Tree tree,bool highlight)
        {
            if(!OnLayer(ground)) return;
            var color=Art.Ink(highlight?"E59820":"21563E");
            var marker=new Canvas {Width=34,Height=41,Tag=ground,IsHitTestVisible=!picking};
            marker.Children.Add(new System.Windows.Shapes.Polygon {
                Points=new PointCollection {new Point(9,29),new Point(25,29),new Point(17,41)},Fill=color
            });
            var button=new Button {
                Width=34,Height=34,MinHeight=0,Padding=new Thickness(3),
                BorderThickness=new Thickness(2),BorderBrush=color,Background=Brushes.White,
                Content=new Image { Source=Art.Fruit(catalog.Icon(tree.Species)),Width=24,Height=24 },
                ToolTip=Lang.Fruit(tree.Species)+(String.IsNullOrEmpty(tree.Variety)?"":" · "+Lang.Variety(tree.Variety))
            };
            button.Click+=(s,e)=>OpenTree(tree.Id);
            marker.Children.Add(button);
            markers.Children.Add(marker);
        }

        void DrawMarkers()
        {
            markers.Children.Clear();
            foreach(var tree in db.ActivePlants) {
                if(picking && tree.Id==original.Id) continue;
                var location=TreePoint(tree);
                if(location.HasValue) AddMarker(location.Value,tree,false);
            }
            if(picking && (candidate??draftPoint).HasValue)
                AddMarker((candidate??draftPoint).Value,Draft(),true);
            if(!picking && clickedPoint.HasValue && OnLayer(clickedPoint.Value)) {
                var dot=new Canvas {Width=18,Height=9,Tag=clickedPoint.Value,IsHitTestVisible=false};
                dot.Children.Add(new System.Windows.Shapes.Ellipse {Width=18,Height=18,Fill=Art.Ink("E59820"),Stroke=Brushes.White,StrokeThickness=3});
                markers.Children.Add(dot);
            }
            PositionMarkers();
        }

        void PositionMarkers()
        {
            if(markers.Children.Count==0) return;
            var groundToPixel=pixelToGround;
            if(!online) groundToPixel.Invert();
            foreach(Canvas marker in markers.Children) {
                var location=(MapLocation)marker.Tag;
                Point tip;
                if(!online) tip=mapImage.RenderTransform.Transform(groundToPixel.Transform(location.Grid.Value));
                else if(aerial) tip=Mid+(GridWorld(location.Grid.Value)-mapCenter)*Scale;
                else tip=ToScreen(location.Geo);
                Canvas.SetLeft(marker,tip.X-marker.Width/2);
                Canvas.SetTop(marker,tip.Y-marker.Height);
            }
        }

        void SelectMap(bool active)
        {
            Show("BookmarksPanel",false);
            if(active) {
                mapImage.Source=null;
                localAvailable=LoadOrthophoto();
                bool foreign=picking && draftPoint.HasValue && !draftPoint.Value.Grid.HasValue;
                if(foreign && aerial) layer=Layer.Auto;
                DisplayMap(foreign || preferOnline || !localAvailable);
            } else {
                StopTiles();
                Input("GoLocation").Clear();
                clickedPoint=null;
                online=false;
                markers.Children.Clear();
            }
            Show("HarvestPage",false);
            Btn("HarvestTab").Tag=null;
            Show("TreePage",!active);
            Show("MapPage",active);
            Btn("MapTab").Tag=active?"active":null;
            Btn("TreesTab").Tag=active?null:"active";
        }

        static bool HasKey(ushort[] keys,int key,int value)
        {
            if(keys==null || keys.Length<4 || keys.Length!=4+4*keys[3]) return false;
            for(int i=4;i<keys.Length;i+=4)
                if(keys[i]==key && keys[i+1]==0 && keys[i+2]==1 && keys[i+3]==value) return true;
            return false;
        }

        bool LoadOrthophoto()
        {
            try {
                using(var stream=File.OpenRead(mapPath)) {
                    var frame=new TiffBitmapDecoder(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames[0];
                    var meta=frame.Metadata as BitmapMetadata;
                    if(meta==null) return false;
                    var keys=meta.GetQuery("/ifd/{ushort=34735}") as ushort[];
                    // The GURS WMS GeoTIFF stores a row-major ModelTransformation and PixelIsArea.
                    var t=meta.GetQuery("/ifd/{ushort=34264}") as double[];
                    if(!HasKey(keys,3072,3794) || !HasKey(keys,1025,1) || t==null || t.Length!=16) return false;
                    pixelToGround=new Matrix(t[0],t[4],t[1],t[5],t[3],t[7]);
                    if(t[0]!=0.25 || t[5]!=-0.25 || t[1]!=0 || t[4]!=0) return false;
                    var groundToPixel=pixelToGround;
                    groundToPixel.Invert();
                    centerPixel=groundToPixel.Transform(OrchardCenter);
                    if(!(Math.Abs(centerPixel.X-frame.PixelWidth/2.0)<=0.5 &&
                         Math.Abs(centerPixel.Y-frame.PixelHeight/2.0)<=0.5)) return false;
                    mapImage.Width=frame.PixelWidth;
                    mapImage.Height=frame.PixelHeight;
                    mapImage.Source=frame;
                    return true;
                }
            } catch(Exception ex) {
                System.Diagnostics.Trace.WriteLine(ex);
                return false;
            }
        }

        void ReadCoordinates(Point position)
        {
            if(online) {
                var geo=FromScreen(position);
                if(!CanNavigate(geo)) {
                    Text("Coordinates").Text=aerial?Lang.T("Choose a point in Slovenia"):Lang.T("Choose a point on the map");
                    ClearSelection();
                } else SelectGround(aerial?MapLocation.FromGrid(AerialGround(position)):MapLocation.FromGeo(geo));
                return;
            }
            var inverse=mapImage.RenderTransform.Value;
            inverse.Invert();
            Point pixel=inverse.Transform(position);
            if(pixel.X<0 || pixel.Y<0 || pixel.X>=mapImage.Width || pixel.Y>=mapImage.Height) {
                if(!picking) { clickedPoint=null; Btn("AddHere").IsEnabled=false; DrawMarkers(); Text("Coordinates").Text=Lang.T("Click for coordinates"); }
                return;
            }
            SelectGround(MapLocation.FromGrid(pixelToGround.Transform(pixel)));
        }

        void SetupMap()
        {
            mapView=UI<Canvas>("MapView");
            mapImage=UI<Image>("MapImage");
            markers=UI<Canvas>("Markers");
            SetupOnline();
            Click("PickLocation",BeginPick);
            Click("CancelPick",()=>FinishPick(false));
            Click("ConfirmPick",()=>FinishPick(true));
            Click("TreesTab",()=>SelectMap(false));
            Click("MapTab",()=>{if(!UI<Border>("MapPage").IsVisible) SelectMap(true);});
            Click("FitMap",()=>{if(online) FitOnline();else FitMap();});
            mapView.SizeChanged+=(s,e)=>{
                if(online) { if(fitted) FitOnline(); else RenderTiles(); return; }
                if(mapImage.Source==null || e.NewSize.IsEmpty || e.NewSize.Width<=0 || e.NewSize.Height<=0) return;
                fitScale=ScaleToFit(e.NewSize);
                if(fitted) FitMap();
                else PanMap(new Vector((e.NewSize.Width-e.PreviousSize.Width)/2,(e.NewSize.Height-e.PreviousSize.Height)/2));
            };
            mapView.MouseWheel+=(s,e)=>{ ZoomMap(e.GetPosition(mapView),e.Delta); e.Handled=true; };
            mapView.MouseLeftButtonDown+=(s,e)=>{
                dragging=false;
                press=lastDrag=e.GetPosition(mapView);
                if(mapView.CaptureMouse()) mapView.Cursor=Cursors.SizeAll;
            };
            mapView.MouseMove+=(s,e)=>{
                if(!mapView.IsMouseCaptured) return;
                if(e.LeftButton!=MouseButtonState.Pressed) { mapView.ReleaseMouseCapture(); return; }
                Point p=e.GetPosition(mapView);
                if(!dragging && (p-press).Length<3) return;
                dragging=true;
                PanMap(p-lastDrag);
                lastDrag=p;
            };
            mapView.MouseLeftButtonUp+=(s,e)=>{
                if(!mapView.IsMouseCaptured) return;
                Point p=e.GetPosition(mapView);
                mapView.ReleaseMouseCapture();
                if(!dragging && (p-press).Length<3) ReadCoordinates(p);
            };
            mapView.LostMouseCapture+=(s,e)=>mapView.Cursor=Cursors.Hand;
        }

        // The orchard center may lie between grid lines. Keep both far edges visible.
        double ScaleToFit(Size size)
        {
            double halfWidth=Math.Max(centerPixel.X,mapImage.Width-centerPixel.X);
            double halfHeight=Math.Max(centerPixel.Y,mapImage.Height-centerPixel.Y);
            return Math.Min(size.Width/(2*halfWidth),size.Height/(2*halfHeight));
        }

        void FitMap()
        {
            fitted=true;
            fitScale=ScaleToFit(mapView.RenderSize);
            mapImage.RenderTransform=new MatrixTransform(fitScale,0,0,fitScale,
                mapView.ActualWidth/2-centerPixel.X*fitScale,
                mapView.ActualHeight/2-centerPixel.Y*fitScale);
            PositionMarkers();
        }

        void ZoomMap(Point cursor,int delta)
        {
            if(online) {
                var anchor=mapCenter+(cursor-Mid)/Scale;
                int next=Math.Min(22,Math.Max(MinLevel,level+Math.Sign(delta)));
                if(level==next) return;
                level=next;
                mapCenter=anchor-(cursor-Mid)/Scale;
                fitted=false;RenderTiles();return;
            }
            var m=mapImage.RenderTransform.Value;
            double target=Math.Max(fitScale/4,Math.Min(fitScale*32,m.M11*Math.Pow(1.2,delta/120.0)));
            double factor=target/m.M11;
            m.ScaleAt(factor,factor,cursor.X,cursor.Y);
            mapImage.RenderTransform=new MatrixTransform(m);
            PositionMarkers();
            fitted=false;
        }

        void PanMap(Vector offset)
        {
            var m=mapImage.RenderTransform.Value;
            if(online) {
                mapCenter-=offset/Scale;
                fitted=false;RenderTiles();return;
            }
            m.Translate(offset.X,offset.Y);
            mapImage.RenderTransform=new MatrixTransform(m);
            PositionMarkers();
            fitted=false;
        }
    }
}
