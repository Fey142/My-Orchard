using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Orchard
{
    sealed partial class App
    {
        static void MapWait(Func<bool> done,string name) {
            var frame=new DispatcherFrame();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(10)};
            var watch=System.Diagnostics.Stopwatch.StartNew();
            timer.Tick+=(s,e)=>{if(done() || watch.ElapsedMilliseconds>8000) frame.Continue=false;};
            timer.Start();
            Dispatcher.PushFrame(frame);
            timer.Stop();
            if(!done()) throw new Exception("Map wait failed: "+name);
        }
        static void CheckMapLoading(App ui,string root) {
            var oldContext=SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            MapTiles.root=Path.Combine(root,"map-load-tests-"+Guid.NewGuid().ToString("N"));
            var encoded=new PngBitmapEncoder();
            encoded.Frames.Add(BitmapFrame.Create(BitmapSource.Create(256,256,96,96,PixelFormats.Bgr32,null,new int[256*256],1024)));
            byte[] image;
            using(var output=new MemoryStream()) { encoded.Save(output);image=output.ToArray(); }
            int sent=0,active=0,peak=0,cancelled=0;
            bool offline=false,down=false;
            TaskCompletionSource<bool> pause=null;
            MapTiles.TestSend=async (request,token)=>{
                Interlocked.Increment(ref sent);
                int running=Interlocked.Increment(ref active);
                lock(image) peak=Math.Max(peak,running);
                try {
                    var gate=pause;
                    if(gate!=null) {
                        // An uncooperative provider may return after cancellation.
                        using(token.Register(()=>Interlocked.Increment(ref cancelled))) await gate.Task.ConfigureAwait(false);
                    }
                    if(offline) throw new HttpRequestException("Offline test");
                    if(down) return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
                    return new HttpResponseMessage(HttpStatusCode.OK){Content=new ByteArrayContent(image)};
                } finally { Interlocked.Decrement(ref active); }
            };
            try {
                var point=new Point(14.51,46.05);
                var bar=ui.UI<ProgressBar>("MapProgress");
                var retry=ui.Btn("RetryTiles");
                ui.DisplayMap(true);
                ui.mapView.Measure(new Size(560,320));ui.mapView.Arrange(new Rect(0,0,560,320));ui.mapView.UpdateLayout();
                Action finish=()=>{
                    MapWait(()=>!ui.settle.IsEnabled && ui.tileJobs.Count==0 && !ui.pofBusy,"finish");
                };
                down=true;
                ui.SetView(point,0);
                ui.RequestTiles();
                ui.RequestTiles();
                finish();
                Check(sent==1 && retry.Visibility==Visibility.Visible && bar.Visibility!=Visibility.Visible,
                    "one error and no duplicate request at minimum zoom");
                for(int i=0;i<6;i++) {ui.RenderTiles();ui.ZoomMap(ui.Mid,-120);}
                Check(!ui.settle.IsEnabled && sent==1 && retry.Visibility==Visibility.Visible,"resize and wheel cannot restart failed minimum zoom");
                down=false;
                pause=new TaskCompletionSource<bool>();
                ui.RetryMap();ui.RequestTiles();
                MapWait(()=>sent==2,"retry");
                Check(bar.Visibility==Visibility.Visible && !bar.IsIndeterminate && bar.Maximum==1 && bar.Value==0,
                    "retry progress counts one requested tile before response");
                pause.SetResult(true);pause=null;finish();
                Check(sent==2 && retry.Visibility!=Visibility.Visible && ui.visibleTiles.Values.Single().Source!=null &&
                    ui.Text("TileStatus").Text.Contains("Map ready"),"manual Retry succeeds");
                var cache=Path.Combine(MapTiles.root,"EOX2016","EOX2016-0-0-0.jpg");
                File.WriteAllText(cache+".info","0\n");
                offline=true;
                ui.SetView(point,1);ui.RequestTiles();finish();
                Check(ui.UI<Canvas>("PriorMap").Children.Count==1 && ui.UI<Canvas>("PriorMap").Visibility==Visibility.Visible &&
                    sent<=5,"offline keeps previous georeferenced layer and bounds failed requests");
                ui.SetView(point,0);ui.RequestTiles();finish();
                Check(ui.visibleTiles.Values.Single().Source!=null && retry.Visibility==Visibility.Visible,
                    "offline expired tile usable after failed refresh");
                offline=false;
                ui.RetryMap();ui.RequestTiles();finish();
                int before=sent;
                offline=true;
                ui.SetView(point,1);ui.SetView(point,0);ui.RequestTiles();finish();
                Check(sent==before && ui.visibleTiles.Values.Single().Source!=null,"offline fresh tile needs no request");
                offline=false;

                pause=new TaskCompletionSource<bool>();
                ui.SetView(point,5);ui.RequestTiles();
                MapWait(()=>active==2,"first concurrent batch");
                ui.PanMap(new Vector(1,1));ui.RequestTiles();
                for(int z=6;z<13;z++) {ui.ZoomMap(ui.Mid,120);ui.PanMap(new Vector(27,-15));}
                ui.SetView(point,0);ui.RequestTiles();
                MapWait(()=>cancelled>0,"aborted transfers");
                MapWait(()=>ui.visibleTiles.Values.Single().Source!=null,"cached view before old providers respond");
                var status=ui.Text("TileStatus").Text;
                pause.SetResult(true);pause=null;finish();
                Check(peak==2 && cancelled>0 && ui.visibleTiles.Count==1 && ui.visibleTiles.Keys.Single().Contains("/0/0/0.") &&
                    status==ui.Text("TileStatus").Text && ui.failedTiles.Count==0,"rapid pan and zoom cancel old work and ignore late answers");

                ui.testFetchPof=true;
                for(int zoom=0;zoom<=22;zoom++) {
                    ui.SetView(point,zoom);
                    Check(ui.level==zoom && ui.visibleTiles.Count>0 && (zoom<17?ui.wanted.Count==0:ui.wanted.Count>0 && ui.wanted.Count<=10)
                       && (zoom>=13 || ui.visibleTiles.Keys.All(k=>k.StartsWith("EOX2016/"))),
                       "automatic Slovenian overview and POF plan at zoom "+zoom);
                }
                ui.sheetRequest=new CancellationTokenSource();
                ui.pofBusy=true;
                ui.ShowLoading();
                Check(bar.IsIndeterminate,"unknown sheet size has indeterminate progress");
                ui.sheetDone=135;ui.sheetTotal=400;
                ui.ShowLoading();
                Check(!bar.IsIndeterminate && bar.Value==135 && bar.Maximum==400,"download progress uses actual bytes");
                ui.sheetPreparing=true;ui.sheetDone=500;ui.sheetTotal=6250;
                ui.ShowLoading();
                Check(ui.Text("TileStatus").Text.Contains("Preparing") && bar.Value==500 && bar.Maximum==6250,"preparation uses actual raster rows");
                ui.SetView(new Point(16.37,48.20),19);
                Check(ui.sheetRequest.IsCancellationRequested && ui.wanted.Count==0 && ui.detail==Detail.Austria,
                    "leaving coverage cancels pending POF and selects Austria");
                ui.sheetRequest.Dispose();ui.sheetRequest=null;ui.pofBusy=false;
                ui.testFetchPof=false;
                ui.pof=new Pof(Path.Combine(root,"test-clss"));
                offline=true;
                int start=sent;
                ui.SetView(MapProjection.Geographic(new Point(461500,101500)),20);
                ui.RequestTiles();finish();
                Check(ui.visibleTiles.Values.All(t=>t.Source!=null) && ui.hasPof && sent==start && retry.Visibility!=Visibility.Visible,
                    "offline cached POF renders at native detail with no external requests");
                offline=false;
                ui.pof=new Pof(Path.Combine(root,"empty-map-tests"));
                for(int z=0;z<=22;z++) {
                    ui.SetView(point,z);
                    ui.RequestTiles();finish();
                    Check(ui.level==z && ui.visibleTiles.Values.All(t=>t.Source!=null) && ui.failedTiles.Count==0,
                        "simulated imagery complete at zoom "+z);
                }
                foreach(var language in new[]{"sl","de"}) {
                    Lang.Code=language;
                    Check(new[]{"Preparing POF RGB…","Map ready","Preparing map…","POF unavailable. Showing fallback imagery.","Retry"}
                        .All(k=>Lang.T(k)!=k),"localized loading messages "+language);
                }
            } finally {
                Lang.Code="en";
                if(pause!=null) pause.TrySetResult(true);
                ui.StopTiles();ui.online=false;ui.testFetchPof=false;
                MapTiles.TestSend=null;
                SynchronizationContext.SetSynchronizationContext(oldContext);
            }
        }
    }
}
