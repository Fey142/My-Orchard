using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Orchard
{
    sealed partial class App
    {
        Pof pof=new Pof(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "My Orchard Public","CLSS-2023-2025"));
        readonly Dictionary<string,DateTime> unavailable=new Dictionary<string,DateTime>();
        readonly List<string> wanted=new List<string>();
        readonly List<Rect> gaps=new List<Rect>();
        bool hasPof,pofBusy,pofLimited;
        int viewCount;
        string currentSheet;
        CancellationTokenSource sheetRequest;
        DateTime resumePof;
        Point[] footprint;
        Rect viewBounds;

        void ClearSheets() {
            wanted.Clear();gaps.Clear();
            hasPof=pofLimited=false;
            CancelUnneeded();
        }
        void CancelUnneeded() {
            if(sheetRequest!=null && !wanted.Contains(currentSheet)) sheetRequest.Cancel();
        }

        // A wide overview can show cached sheets, but must never trigger a
        // bulk download. Retrieve only a settled orchard-scale viewport.
        static bool LocalView(int zoom,int count) {return zoom>=17 && count>0 && count<=10;}
        void PlanSheets(HashSet<string> active) {
            footprint=new[]{new Point(),new Point(2*Mid.X,0),new Point(2*Mid.X,2*Mid.Y),new Point(0,2*Mid.Y)}
                .Select(p=>MapProjection.Ground(FromScreen(p))).ToArray();
            viewBounds=Pof.Bounds(footprint);
            var view=Pof.Sheets(footprint);
            var center=MapProjection.Ground(FromScreen(Mid));
            wanted.Clear();gaps.Clear();hasPof=pofLimited=false;
            viewCount=view.Count;
            bool fetch=LocalView(level,viewCount);
#if TEST
            fetch=fetch && testFetchPof;
#endif
            var now=DateTime.UtcNow;
            foreach(var pair in view.OrderBy(pair=>(pair.Value.TopLeft+new Vector(500,500)-center).LengthSquared)) {
                if(pof.Available(pair.Key)) {
                    hasPof=true;
                    DrawSheet(pair.Key,pair.Value,active);
                } else {
                    DateTime retry;
                    if(fetch && resumePof>now) pofLimited=true;
                    if(fetch && !pofLimited && (!unavailable.TryGetValue(pair.Key,out retry) || now>=retry))
                        wanted.Add(pair.Key);
                    else gaps.Add(pair.Value);
                }
            }
            CancelUnneeded();
            bool clss=hasPof || wanted.Count>0;
            UI<System.Windows.Documents.Run>("GursLayer").Text="Geodetska uprava Republike Slovenije (GURS) · "+
                (clss?"POF RGB"+(gaps.Count>0?" + DOF025":""):"DOF025");
            UI<System.Windows.Documents.Run>("AirDate").Text=(clss?"CLSS 2023–2025 · ":"")+
                (gaps.Count==0?"":Lang.T("Service as accessed ")+DateTime.Today.ToString("yyyy-MM-dd",Inv)+" · ");
        }
        void DrawSheet(string id,Rect sheet,HashSet<string> active) {
            int count=level>=18?5:1;
            double size=1000.0/count;
            for(int y=0;y<count;y++) for(int x=0;x<count;x++) {
                var origin=new Point(sheet.Left+x*size,sheet.Bottom-y*size);
                var part=new Rect(origin.X,origin.Y-size,size,size);
                if(!viewBounds.IntersectsWith(part) || !Pof.Intersects(footprint,part)) continue;
                string key="POF/"+id+"/"+(count==1?(level<=14?"250":"1250"):x+"/"+y);
                var image=Tile(key,active,true);
                Panel.SetZIndex(image,2);
                ProjectTile(image,origin,size);
            }
        }
        bool NeedsFallback(Point origin,double size) {
            var tile=new Rect(origin.X,origin.Y-size,size,size);
            if(!viewBounds.IntersectsWith(tile)) return false;
            foreach(var gap in gaps)
                if(Pof.Intersects(footprint,Rect.Intersect(gap,tile))) return true;
            return false;
        }
        // Identical corner projection for the POF mosaic and WMTS fallback.
        void ProjectTile(Image img,Point origin,double size) {
            Point tl=ToScreen(MapProjection.Geographic(origin));
            Vector across=ToScreen(MapProjection.Geographic(origin+new Vector(size,0)))-tl;
            Vector down=ToScreen(MapProjection.Geographic(origin-new Vector(0,size)))-tl;
            Canvas.SetLeft(img,tl.X);
            Canvas.SetTop(img,tl.Y);
            img.SnapsToDevicePixels=false;
            img.Width=img.Height=256;
            across*=1+.7/across.Length;
            down*=1+.7/down.Length;
            img.RenderTransform=new MatrixTransform(across.X/256,across.Y/256,down.X/256,down.Y/256,0,0);
        }

        async void RequestSheet() {
            if(pofBusy || wanted.Count==0 || requests==null) return;
            pofBusy=true;
            sheetPreparing=false;sheetDone=0;sheetTotal=null;
            currentSheet=wanted[0];
            sheetRequest=CancellationTokenSource.CreateLinkedTokenSource(requests.Token);
            var cancel=sheetRequest.Token;
            try {
                await Task.Delay(1100,cancel);
                if(pof.Paused || !pof.Reserve(DateTime.UtcNow,false)) {
                    resumePof=DateTime.UtcNow.AddMinutes(1);
                    return;
                }
                if(!pof.Available(currentSheet)) {
                    if(!System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable()) throw new IOException();
                    var uri=await ClssViewer.Find(win,currentSheet,Path.Combine(pof.Root,"Viewer"),cancel);
                    cancel.ThrowIfCancellationRequested();
                    if(uri==null) throw new InvalidDataException();
                    await pof.Download(currentSheet,uri,cancel,(preparing,done,total)=>{
                        if(cancel.IsCancellationRequested) return;
                        win.Dispatcher.BeginInvoke(new Action(()=>{
                            if(cancel.IsCancellationRequested || sheetRequest==null || sheetRequest.Token!=cancel) return;
                            sheetPreparing=preparing;sheetDone=done;sheetTotal=total;
                            ShowLoading();
                        }));
                    });
                }
            } catch(Exception ex) {
                if(!cancel.IsCancellationRequested) {
                    System.Diagnostics.Trace.WriteLine(ex);
                    unavailable[currentSheet]=DateTime.UtcNow.AddMinutes(15);
                }
            } finally {
                sheetRequest.Dispose();sheetRequest=null;pofBusy=false;
                if(online && requests!=null && detail==Detail.Slovenia) {
                    if(!cancel.IsCancellationRequested && wanted.Contains(currentSheet)) RenderTiles();
                    else if(!settle.IsEnabled && wanted.Count>0) RequestSheet();
                }
            }
        }
#if TEST
        bool testFetchPof;
#endif
    }
}
