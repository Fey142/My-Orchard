using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Orchard
{
    sealed partial class App
    {
        // Only the dispatcher mutates the view. A retained tile keeps its job.
        // A removed tile loses its identity even if the same key returns later.
        readonly HashSet<string> failedTiles=new HashSet<string>();
        readonly SemaphoreSlim mapWorkers=new SemaphoreSlim(4);
        readonly Dictionary<string,Task> tileJobs=new Dictionary<string,Task>();
        Point priorCenter,priorMid;
        double priorScale;
        bool sheetPreparing;
        long sheetDone;
        long? sheetTotal;

        void ResetLoad() {
            failedTiles.Clear();
            priorScale=0;
            UI<Canvas>("PriorMap").Children.Clear();
            MapStatus("",false,false);
        }

        // Retain at most one good view, with no markers baked into it. These
        // are references to frozen bitmap sources, not copies of pixel buffers.
        void RememberMap() {
            var prior=UI<Canvas>("PriorMap");
            prior.Visibility=Visibility.Hidden;
            prior.Children.Clear();
            priorCenter=mapCenter;priorMid=Mid;priorScale=Scale;
            foreach(var tile in visibleTiles.Values) {
                if(tile.Source==null || tile.Source==MapTiles.Empty) continue;
                var copy=new Image{Source=tile.Source,Width=tile.Width,Height=tile.Height,
                    Stretch=Stretch.Fill,RenderTransform=tile.RenderTransform};
                Canvas.SetLeft(copy,Canvas.GetLeft(tile));
                Canvas.SetTop(copy,Canvas.GetTop(tile));
                Panel.SetZIndex(copy,Panel.GetZIndex(tile));
                prior.Children.Add(copy);
            }
        }
        void PositionPriorMap() {
            if(priorScale<=0) return;
            var prior=UI<Canvas>("PriorMap");
            double ratio=Scale/priorScale;
            var p=Mid+(priorCenter-mapCenter)*Scale;
            prior.RenderTransform=new MatrixTransform(ratio,0,0,ratio,p.X-ratio*priorMid.X,p.Y-ratio*priorMid.Y);
            prior.Visibility=Visibility.Visible;
        }
        void MapStatus(string label,bool retry,bool busy,long done=0,long? total=null) {
            // Reserve space even when hidden. Showing Retry must never
            // resize MapView and recursively schedule the same failed work.
            var bar=UI<ProgressBar>("MapProgress");
            Btn("RetryTiles").Visibility=retry?Visibility.Visible:Visibility.Hidden;
            bar.Visibility=busy?Visibility.Visible:Visibility.Hidden;
            bar.IsIndeterminate=busy && !(total>0);
            if(busy && total>0) {
                bar.Maximum=total.Value;
                bar.Value=Math.Min(done,total.Value);
            } else bar.Value=0;
            Text("TileStatus").Text=label;
        }
        void ShowLoading() {
            if(wanted.Count>0) {
                bool active=pofBusy && sheetRequest!=null && !sheetRequest.IsCancellationRequested;
                string msg=Lang.T(active && sheetPreparing?"Preparing POF RGB…":"Loading CLSS POF RGB…");
                if(active && !sheetPreparing && sheetTotal>0)
                    msg+=String.Format(Lang.Culture,"  {0:0.0} / {1:0.0} MB",sheetDone/1000000.0,sheetTotal/1000000.0);
                MapStatus(msg,false,true,active?sheetDone:0,active?sheetTotal:null);
                return;
            }
            int done=visibleTiles.Values.Count(i=>i.Source!=null);
            bool local=hasPof && gaps.Count==0;
            string text=Lang.T(local?"Preparing map…":"Loading map…");
            if(visibleTiles.Count!=0) text+="  "+done+" / "+visibleTiles.Count;
            MapStatus(text,false,true,done,visibleTiles.Count);
        }
        bool NeedsLoad() {
            return wanted.Count>0 || visibleTiles.Any(p=>p.Value.Source==null && !failedTiles.Contains(p.Key));
        }
        void RetryMap() {
            if(!online || requests==null || Btn("RetryTiles").Visibility!=Visibility.Visible) return;
            // A cold start may have only expired but usable cached imagery.
            if(priorScale<=0 && visibleTiles.Values.Any(t=>t.Source!=null && t.Source!=MapTiles.Empty)) RememberMap();
            foreach(var key in failedTiles) {
                Image tile;
                if(visibleTiles.TryGetValue(key,out tile)) tile.Source=null;
            }
            failedTiles.Clear();
            if(detail==Detail.Slovenia) {
                unavailable.Clear();
                resumePof=DateTime.MinValue;
            }
            RenderTiles();
        }
        void RequestTiles() {
            if(!online || requests==null) return;
            settle.Stop();
            RequestSheet();
            var token=requests.Token;
            var services=new MapTiles.Batch();
            var batch=visibleTiles.Where(p=>p.Value.Source==null && !loading.Contains(p.Value) && !failedTiles.Contains(p.Key))
                .OrderBy(p=>Panel.GetZIndex(p.Value)==2?-1:Panel.GetZIndex(p.Value))
                .ThenBy(p=>Math.Abs(Canvas.GetLeft(p.Value)+p.Value.Width/2-Mid.X)+Math.Abs(Canvas.GetTop(p.Value)+p.Value.Height/2-Mid.Y))
                .ToArray();
            foreach(var pair in batch) {
                Task previous;
                tileJobs.TryGetValue(pair.Key,out previous);
                loading.Add(pair.Value);
                var target=CancellationTokenSource.CreateLinkedTokenSource(token);
                pair.Value.Tag=target;
                TrackJob(pair.Key,FetchTile(pair.Key,pair.Value,target,previous,services));
            }
            UpdateLoad();
        }
        async void TrackJob(string key,Task job) {
            tileJobs[key]=job;
            try { await job; }
            finally {
                Task latest;
                if(tileJobs.TryGetValue(key,out latest) && latest==job) tileJobs.Remove(key);
            }
        }
        void UpdateLoad() {
            if(!online || requests==null || settle.IsEnabled) return;
            if(NeedsLoad()) ShowLoading();
            else FinishTiles();
        }
        void FinishTiles() {
            bool failed=failedTiles.Count!=0;
            bool sheetFailed=detail==Detail.Slovenia && !pofLimited && LocalView(level,viewCount)
                && gaps.Count>0 && unavailable.Count>0;
            if(adjustOverview && !failed && !sheetFailed && !pofLimited && !HasDetail()) {
                fitted=false;
                level=14;
                RenderTiles();
                noDetailOverview=true;
                return;
            }
            if(!failed && visibleTiles.Count>0) RememberMap();
            string message=failed?Lang.T("Map incomplete. Check your connection."):
                sheetFailed?Lang.T("POF unavailable. Showing fallback imagery."):
                automatic?AutoStatus(false,false):
                aerial && visibleTiles.Count==0?Lang.T("Outside coverage. Use Fit to view."):
                satellite?Lang.T("2016–17 · 10 m/pixel · Use coordinates for plants"):
                aerial?Lang.T("Source: 25 cm/pixel · aerial photo"):Lang.T("Scroll to zoom · Drag to pan");
            if(!failed && !sheetFailed && !pofLimited && visibleTiles.Count>0)
                message=Lang.T("Map ready")+" · "+message;
            MapStatus(message,failed || sheetFailed,false);
        }
        async Task FetchTile(string path,Image image,CancellationTokenSource target,Task previous,MapTiles.Batch services) {
            var token=target.Token;
            bool stale=false;
            BitmapSource frame=null;
            bool local=path.StartsWith("POF/",StringComparison.Ordinal);
            // Give RequestTiles time to register the whole batch.
            await Task.Yield();
            try {
                if(previous!=null) await previous;
                await mapWorkers.WaitAsync(token);
                try {
                    frame=await Task.Run(async ()=>{
                        if(local) return pof.Load(path,token);
                        return await MapTiles.Load(path,token,()=>stale=true,services).ConfigureAwait(false);
                    },token);
                } finally { mapWorkers.Release(); }
            } catch(OperationCanceledException) { /* Navigation or transport timeout. */ }
            catch(Exception ex) { System.Diagnostics.Trace.WriteLine(ex); }
            finally {
                image.Tag=null;
                loading.Remove(image);
                target.Dispose();
            }
            Image current;
            if(!visibleTiles.TryGetValue(path,out current) || current!=image || token.IsCancellationRequested) return;
            image.Source=frame;
            if(frame==null || stale) {
                failedTiles.Add(path);
                if(local) {
                    var id=path.Split('/')[1];
                    pof.Reject(id);
                    unavailable[id]=DateTime.UtcNow.AddMinutes(15);
                    RenderTiles();
                    return;
                }
            }
            UpdateLoad();
        }
    }
}
