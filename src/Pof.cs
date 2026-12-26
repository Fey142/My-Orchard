using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Orchard
{
    internal sealed class Pof
    {
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        public static string ViewerUrl(string id) {
            var xy=id.Split('_');
            return String.Format(Inv,"https://clss.si/?center={0}%7C%7C{1}&srid=3794&scale=5000",
                Int32.Parse(xy[0],Inv)*1000+500,Int32.Parse(xy[1],Inv)*1000+500);
        }
        public static Uri PublicLink(string id,string url) {
            Uri u;
            return Uri.TryCreate(url,UriKind.Absolute,out u) && u.Scheme=="https" &&
                u.Host=="assets.flycom.si" && u.IsDefaultPort && u.UserInfo=="" &&
                u.AbsolutePath.StartsWith("/clss/raw/",StringComparison.Ordinal) &&
                u.AbsolutePath.EndsWith("/af/pof/POF_"+id+".tif",StringComparison.Ordinal) ? u : null;
        }

        public readonly string Root;
        public Pof(string root) { Root=root; }
        public string Folder(string id) { return Path.Combine(Root,id); }
        static readonly SemaphoreSlim decoder=new SemaphoreSlim(2);
        readonly HashSet<string> damaged=new HashSet<string>();
        public void Reject(string id) {
            damaged.Add(id);
            try {
                // Keep suspect data out of the way of a future clean download.
                string dir=Folder(id);
                if(Directory.Exists(dir)) Directory.Move(dir,dir+".invalid-"+Guid.NewGuid().ToString("N"));
                damaged.Remove(id);
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
        public bool Available(string id) {
            return !damaged.Contains(id) && File.Exists(Path.Combine(Folder(id),"POF_"+id+".tif"));
        }
        // View corners are in D96, in order around the perimeter. The
        // projected view is rotated relative to the national kilometre grid.
        public static Rect Bounds(Point[] points) {
            var r=Rect.Empty;
            foreach(var p in points) r.Union(p);
            return r;
        }
        public static bool Intersects(Point[] polygon,Rect r) {
            if(r.IsEmpty || r.Width<=0 || r.Height<=0) return false;
            for(int i=0;i<polygon.Length;i++) {
                var a=polygon[i];
                var edge=polygon[(i+1)%polygon.Length]-a;
                var normal=new Vector(-edge.Y,edge.X);
                var corner=new Point(normal.X<0?r.Right:r.Left,normal.Y<0?r.Bottom:r.Top);
                // Clockwise in easting/northing (north is up).
                if(normal*(corner-a)>=-1e-6) return false;
            }
            return true;
        }
        public static string Id(int e,int n) {
            return e.ToString(Inv)+"_"+n.ToString(Inv);
        }
        public static Dictionary<string,Rect> Sheets(Point[] polygon) {
            var area=Bounds(polygon);
            var result=new Dictionary<string,Rect>();
            for(int e=(int)Math.Floor(area.Left/1000);e*1000<area.Right;e++)
            for(int n=(int)Math.Floor(area.Top/1000);n*1000<area.Bottom;n++) {
                var r=new Rect(e*1000,n*1000,1000,1000);
                if(Intersects(polygon,r)) result.Add(Id(e,n),r);
            }
            return result;
        }

        // Reserve before the request. The shared log counts failures and
        // interrupted transfers too, including across simultaneous launches.
        public bool Reserve(DateTime now,bool spend) {
            Directory.CreateDirectory(Root);
            using(var log=new FileStream(Path.Combine(Root,"requests.txt"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)) {
                if(log.Length>4096) return false;
                var bytes=new byte[log.Length];
                if(log.Read(bytes,0,bytes.Length)!=bytes.Length) return false;
                var times=new List<long>();
                foreach(var field in System.Text.Encoding.ASCII.GetString(bytes).Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries)) {
                    long ticks;
                    if(!Int64.TryParse(field,out ticks)) return false;
                    if(ticks>now.AddDays(-1).Ticks) times.Add(ticks);
                }
                if(times.Count>=20) return false;
                if(spend) {
                    times.Add(now.Ticks);
                    bytes=System.Text.Encoding.ASCII.GetBytes(String.Join("\n",times)+"\n");
                    log.Position=0;log.Write(bytes,0,bytes.Length);log.SetLength(bytes.Length);log.Flush(true);
                }
                return true;
            }
        }
        public bool Paused {
            get {
                var path=Path.Combine(Root,"pause");
                return File.Exists(path) && File.GetLastWriteTimeUtc(path)>DateTime.UtcNow.AddDays(-1);
            }
        }
        static readonly HttpClient client=new HttpClient(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false});
#if TEST
        internal Func<HttpRequestMessage,CancellationToken,Task<HttpResponseMessage>> TestSend;
#endif
        Task<HttpResponseMessage> OpenSheet(HttpRequestMessage request,CancellationToken token) {
#if TEST
            if(TestSend!=null) return TestSend(request,token);
#endif
            return client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token);
        }
        // A null total means the current phase has no measurable end yet.
        internal delegate void Report(bool preparing,long completed,long? total);
        public async Task Download(string id,Uri url,CancellationToken cancel,Report report=null) {
            if(url==null || PublicLink(id,url.AbsoluteUri)==null) throw new InvalidDataException();
            if(Available(id)) return;
            if(Directory.Exists(Folder(id))) Reject(id);
            if(damaged.Contains(id)) throw new IOException();
            cancel.ThrowIfCancellationRequested();
            using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel)) {
                timeout.CancelAfter(TimeSpan.FromMinutes(5));
                var token=timeout.Token;
                if(Paused || !Reserve(DateTime.UtcNow,true)) throw new IOException();
                var part=Path.Combine(Root,Guid.NewGuid().ToString("N")+".part");
                try {
                    using(var req=new HttpRequestMessage(HttpMethod.Get,url)) {
                        req.Headers.UserAgent.ParseAdd("MyGardenPlanner/"+App.ReleaseVersion+" (Windows desktop)");
                        using(var reply=await OpenSheet(req,token).ConfigureAwait(false)) {
                            if((int)reply.StatusCode==429 || reply.StatusCode==HttpStatusCode.Forbidden || reply.Headers.RetryAfter!=null) {
                                var pause=Path.Combine(Root,"pause");
                                File.WriteAllText(pause,"");
                                var retry=reply.Headers.RetryAfter;
                                if(retry!=null) {
                                    DateTime after=retry.Date.HasValue?retry.Date.Value.UtcDateTime:DateTime.UtcNow+retry.Delta.Value;
                                    if(after>DateTime.UtcNow.AddDays(1)) File.SetLastWriteTimeUtc(pause,after.AddDays(-1));
                                }
                                throw new IOException();
                            }
                            if(reply.StatusCode!=HttpStatusCode.OK) throw new InvalidDataException();
                            const long max=192*1024*1024;
                            long? size=reply.Content.Headers.ContentLength;
                            if(size>max) throw new InvalidDataException();
                            if(report!=null) report(false,0,size);
                            var clock=System.Diagnostics.Stopwatch.StartNew();
                            using(var input=await reply.Content.ReadAsStreamAsync().ConfigureAwait(false))
                            using(token.Register(()=>input.Dispose()))
                            using(var output=File.Create(part)) {
                                var block=new byte[81920];
                                int n;
                                while((n=await input.ReadAsync(block,0,block.Length,token).ConfigureAwait(false))>0) {
                                    if(output.Length+n>max) throw new InvalidDataException();
                                    output.Write(block,0,n);
                                    if(report!=null && (clock.ElapsedMilliseconds>=80 || output.Length==size)) {
                                        report(false,output.Length,size);
                                        clock.Restart();
                                    }
                                }
                                if(size.HasValue && output.Length!=size) throw new InvalidDataException();
                            }
                        }
                    }
                    if(report!=null) report(true,0,null);
                    await Task.Run(()=>Install(id,part,token,report),token).ConfigureAwait(false);
                } finally { if(File.Exists(part)) File.Delete(part); }
            }
        }

        static BitmapFrame Frame(Stream stream,string id) {
            var frame=new TiffBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.None).Frames[0];
            var m=(BitmapMetadata)frame.Metadata;
            var keys=m.GetQuery("/ifd/{ushort=34735}") as ushort[];
            bool area=false,grid=false;
            if(keys!=null && keys.Length>=4 && keys.Length==4+keys[3]*4)
                for(int i=4;i<keys.Length;i+=4) if(keys[i+1]==0 && keys[i+2]==1) {
                    if(keys[i]==1025 && keys[i+3]==1) area=true;
                    if(keys[i]==3072 && keys[i+3]==3794) grid=true;
                }
            var fix=m.GetQuery("/ifd/{ushort=33922}") as double[];
            var scale=m.GetQuery("/ifd/{ushort=33550}") as double[];
            var t=m.GetQuery("/ifd/{ushort=34264}") as double[];
            double x,y;
            if(t!=null && t.Length==16 && t[0]==.16 && t[5]==-.16 && t[1]==0 && t[4]==0) {
                x=t[3];y=t[7];
            } else if(t==null && fix!=null && fix.Length==6 && scale!=null && scale.Length==3 && scale[0]==.16 && scale[1]==.16) {
                x=fix[3]-fix[0]*.16;y=fix[4]+fix[1]*.16;
            } else throw new InvalidDataException();
            var xy=id.Split('_');
            if(!area || !grid || frame.PixelWidth!=6250 || frame.PixelHeight!=6250 ||
               Convert.ToInt32(m.GetQuery("/ifd/{ushort=262}"))!=2 || Convert.ToInt32(m.GetQuery("/ifd/{ushort=277}"))!=3 ||
               !(Math.Abs(x-Int32.Parse(xy[0],Inv)*1000)<.001 && Math.Abs(y-(Int32.Parse(xy[1],Inv)+1)*1000)<.001))
                throw new InvalidDataException();
            return frame;
        }
        // Decode the entire file before publishing it. Keep native GeoTIFF
        // samples and two small overviews, not a resampled country mosaic.
        internal void Install(string id,string part,CancellationToken cancel,Report report=null) {
            string temp=part+".cache";
            Directory.CreateDirectory(temp);
            try {
                using(var input=File.OpenRead(part)) {
                    var src=new FormatConvertedBitmap(Frame(input,id),PixelFormats.Bgr32,null,0);
                    var strip=new byte[6250*4*50];
                    var small=new int[1250*1250];
                    for(int y=0;y<6250;y+=50) {
                        cancel.ThrowIfCancellationRequested();
                        if(report!=null && y%500==0) report(true,y,6250);
                        src.CopyPixels(new Int32Rect(0,y,6250,50),strip,6250*4,0);
                        for(int row=0;row<50;row+=5)
                        for(int col=0;col<6250;col+=5) {
                            int b=0,g=0,r=0;
                            for(int j=0;j<5;j++) {
                                int pos=((row+j)*6250+col)*4;
                                for(int i=0;i<5;i++,pos+=4) {
                                    b+=strip[pos];g+=strip[pos+1];r+=strip[pos+2];
                                }
                            }
                            small[((y+row)/5)*1250+col/5]=b/25+(g/25<<8)+(r/25<<16);
                        }
                    }
                    if(report!=null) report(true,0,null);
                    var overview=BitmapSource.Create(1250,1250,96,96,PixelFormats.Bgr32,null,small,5000);
                    Save(Path.Combine(temp,"1250.png"),overview);
                    Save(Path.Combine(temp,"250.png"),new TransformedBitmap(overview,new ScaleTransform(.2,.2)));
                }
                cancel.ThrowIfCancellationRequested();
                File.Move(part,Path.Combine(temp,"POF_"+id+".tif"));
                Directory.Move(temp,Folder(id));
            } finally {
                if(Directory.Exists(temp)) Directory.Delete(temp,true);
            }
        }
        static void Save(string path,BitmapSource src) {
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(src));
            using(var output=File.Create(path)) png.Save(output);
        }

        public BitmapSource Load(string key,CancellationToken cancel) {
            decoder.Wait(cancel);
            try {
                var fields=key.Split('/');
                string id=fields[1],dir=Folder(id);
                if(fields.Length==3) {
                    using(var file=File.OpenRead(Path.Combine(dir,fields[2]+".png"))) {
                        var preview=BitmapDecoder.Create(file,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames[0];
                        preview.Freeze();
                        return preview;
                    }
                }
                // A 200 m region at native resolution. Never allocate a full
                // high-resolution mosaic when the view crosses a sheet edge.
                using(var file=File.OpenRead(Path.Combine(dir,"POF_"+id+".tif"))) {
                    const int size=1250;
                    var frame=new FormatConvertedBitmap(Frame(file,id),PixelFormats.Bgr32,null,0);
                    var data=new byte[size*size*4];
                    var rect=new Int32Rect(Int32.Parse(fields[2],Inv)*size,Int32.Parse(fields[3],Inv)*size,size,size);
                    frame.CopyPixels(rect,data,size*4,0);
                    cancel.ThrowIfCancellationRequested();
                    var result=BitmapSource.Create(size,size,96,96,PixelFormats.Bgr32,null,data,size*4);
                    result.Freeze();
                    return result;
                }
            } finally { decoder.Release(); }
        }
    }
}
