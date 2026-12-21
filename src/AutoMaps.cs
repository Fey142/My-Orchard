using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Orchard
{
    sealed partial class App
    {
        enum Detail { None, Slovenia, Austria, Switzerland, OpenAerialMap }
        Detail detail;

        // Natural Earth 1:10m country outlines, for choosing a service only.
        // Never clip tree locations to these approximate borders.
        static class Regions
        {
            static readonly Dictionary<string,Point[]> outlines=new Dictionary<string,Point[]>();
            static Regions() {
                using(var reader=new StreamReader(typeof(App).Assembly.GetManifestResourceStream("MapRegions.tsv"))) {
                    string line;
                    while((line=reader.ReadLine())!=null) {
                        var fields=line.Split('\t');
                        outlines[fields[0]]=fields[1].Split(' ').Select(pair=>{
                            string[] xy=pair.Split(',');
                            return new Point(Double.Parse(xy[0],CultureInfo.InvariantCulture),
                                             Double.Parse(xy[1],CultureInfo.InvariantCulture));
                        }).ToArray();
                    }
                }
            }
            public static bool Contains(string code,Point p) {
                var outline=outlines[code];
                bool inside=false;
                Point a=outline[outline.Length-1];
                foreach(Point b in outline) {
                    if((a.Y>p.Y)!=(b.Y>p.Y) && p.X<(b.X-a.X)*(p.Y-a.Y)/(b.Y-a.Y)+a.X)
                        inside=!inside;
                    a=b;
                }
                return inside;
            }
        }
        static Detail DetailAt(Point geo,int zoom) {
            if(zoom<13) return Detail.None;
            if(geo.X>=5 && geo.X<=18 && geo.Y>=45 && geo.Y<=50) {
                if(Regions.Contains("SVN",geo)) return Detail.Slovenia;
                if(Regions.Contains("AUT",geo)) return Detail.Austria;
                if(Regions.Contains("CHE",geo)) return Detail.Switzerland;
            }
            return zoom>=15?Detail.OpenAerialMap:Detail.None;
        }
        static string DetailUrl(Detail provider) {
            switch(provider) {
                case Detail.Austria:return "https://basemap.at/orthofoto/";
                case Detail.Switzerland:return "https://www.swisstopo.admin.ch/en/orthoimage-swissimage-10";
                default:return "https://openaerialmap.org/about/";
            }
        }
        void RenderDetail(HashSet<string> active,Matrix dpi) {
            var next=DetailAt(LonLat(mapCenter),level);
            if(detail!=next) {
                detail=next;
                Show("AirCredit",detail==Detail.Slovenia);
                Show("DetailCredit",detail!=Detail.None && detail!=Detail.Slovenia);
                UI<System.Windows.Documents.Run>("DetailLabel").Text=
                    detail==Detail.Austria?"© basemap.at · CC BY 4.0":
                    detail==Detail.Switzerland?"SWISSIMAGE · © swisstopo":
                    "OpenAerialMap · Open Imagery Network contributors · CC BY 4.0";
            }
            switch(detail) {
                case Detail.Slovenia: RenderSlovenia(active);break;
                case Detail.Austria: RenderGrid(active,dpi,"AT/{0}/{1}/{2}.jpeg");break;
                case Detail.Switzerland: RenderGrid(active,dpi,"CH/{0}/{1}/{2}.jpeg");break;
                case Detail.OpenAerialMap: RenderGrid(active,dpi,"OAM/{0}/{1}/{2}.png");break;
            }
        }
        bool HasDetail() {
            return visibleTiles.Values.Any(i=>Panel.GetZIndex(i)==1 && i.Source!=null && i.Source!=MapTiles.Empty);
        }
        string AutoStatus(bool pending,bool failed) {
            if(pending) return Lang.T("Loading map…");
            if(failed) return Lang.T("Some images unavailable. Retry or use another layer.");
            if(HasDetail()) {
                switch(detail) {
                    case Detail.Slovenia: return Lang.T("Auto · GURS DOF025 · Slovenia");
                    case Detail.Austria: return Lang.T("Auto · basemap.at · Austria");
                    case Detail.Switzerland: return Lang.T("Auto · SWISSIMAGE · Switzerland");
                    default: return Lang.T("Auto · OpenAerialMap where available");
                }
            }
            return !noDetailOverview && detail==Detail.None?Lang.T("Sentinel-2 · Zoom in for local imagery"):Lang.T("Sentinel-2 · 2016–17 · No local detail here");
        }

        // Keep the entire Auto canvas in Web Mercator. Place native GURS
        // tiles using their projected corners, including local grid rotation.
        void RenderSlovenia(HashSet<string> active) {
            int z=matrixAtLevel[level-7];
            double step=256*metres[z];
            var area=Rect.Empty;
            foreach(var corner in new[]{new Point(),new Point(0,2*Mid.Y),new Point(2*Mid.X,0),new Point(2*Mid.X,2*Mid.Y)}) {
                Point p=MapProjection.Ground(FromScreen(corner));
                area.Union(new Point((p.X-370000)/step,(196500-p.Y)/step));
            }
            for(int y=Math.Max(0,(int)Math.Floor(area.Top));y<rows[z] && y<area.Bottom;y++)
            for(int x=Math.Max(0,(int)Math.Floor(area.Left));x<columns[z] && x<area.Right;x++) {
                Point origin=new Point(370000+x*step,196500-y*step);
                Point tl=ToScreen(MapProjection.Geographic(origin));
                Vector across=ToScreen(MapProjection.Geographic(origin+new Vector(step,0)))-tl;
                Vector down=ToScreen(MapProjection.Geographic(origin-new Vector(0,step)))-tl;
                var img=Tile(String.Format(Inv,"DOF025/{0}/{1}/{2}.png",z,x,y),active,true);
                Canvas.SetLeft(img,tl.X);
                Canvas.SetTop(img,tl.Y);
                img.SnapsToDevicePixels=false;
                img.Width=img.Height=256;
                // Overlap by less than a screen pixel to hide antialiased seams.
                across*=1+.7/across.Length;
                down*=1+.7/down.Length;
                img.RenderTransform=new MatrixTransform(across.X/256,across.Y/256,down.X/256,down.Y/256,0,0);
            }
        }

        Point GooglePoint() {
            var selected=picking?(candidate??draftPoint):clickedPoint;
            if(selected.HasValue && OnLayer(selected.Value)) return selected.Value.Geo;
            if(online) return LonLat(mapCenter);
            var inverse=mapImage.RenderTransform.Value;
            inverse.Invert();
            return MapProjection.Geographic(pixelToGround.Transform(inverse.Transform(Mid)));
        }
        static string GoogleUrl(Point geo,int zoom) {
            return String.Format(Inv,"https://www.google.com/maps/@?api=1&map_action=map&center={0:F7}%2C{1:F7}&zoom={2}&basemap=satellite",
                geo.Y,geo.X,Math.Max(0,Math.Min(21,zoom)));
        }
        void OpenGoogleSatellite() {
            Point geo=GooglePoint();
            if(!MapProjection.OnWorldMap(geo)) {Message(Lang.T("Select a location on the map first."));return;}
            bool selected=picking?(candidate??draftPoint).HasValue:clickedPoint.HasValue;
            OpenLink(GoogleUrl(geo,online && !selected?level:19));
        }
    }
}
