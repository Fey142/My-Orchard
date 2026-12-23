using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace Orchard
{
    // Only request tiles in the visible viewport. No Google imagery is fetched.
    internal static class MapTiles
    {
        static readonly SemaphoreSlim slots=new SemaphoreSlim(2);
        static readonly string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "My Orchard Public");
        static readonly HttpClient client=Client();

        // A missing OpenAerialMap tile means that the EOX background stays visible.
        internal static readonly BitmapFrame Empty=Blank();
        static BitmapFrame Blank() {
            var frame=BitmapFrame.Create(BitmapSource.Create(1,1,96,96,System.Windows.Media.PixelFormats.Bgra32,null,new byte[4],4));
            frame.Freeze();
            return frame;
        }
        // Some OAM rasters have opaque black padding outside their footprint.
        // Make only contiguous edge padding transparent, retaining dark interior features.
        internal static BitmapFrame Coverage(BitmapFrame source) {
            if(source==Empty) return source;
            var image=new FormatConvertedBitmap(source,System.Windows.Media.PixelFormats.Bgra32,null,0);
            var pixels=new int[256*256];
            image.CopyPixels(pixels,1024,0);
            var edges=new System.Collections.Generic.Queue<int>();
            Action<int> visit=i=>{
                // Allow tiny compression differences along a padded edge.
                if((pixels[i] & 0x00f8f8f8)!=0 || (pixels[i]>>24)!=-1) return;
                pixels[i]=0;
                edges.Enqueue(i);
            };
            for(int i=0;i<256;i++) {
                visit(i); visit(255*256+i); visit(i*256); visit(i*256+255);
            }
            bool modified=edges.Count>0;
            while(edges.Count>0) {
                int i=edges.Dequeue();
                if(i%256!=0) visit(i-1);
                if(i%256!=255) visit(i+1);
                if(i>=256) visit(i-256);
                if(i<255*256) visit(i+256);
            }
            if(!Array.Exists(pixels,p=>(p>>24)!=0)) return Empty;
            if(!modified) return source;
            var result=BitmapFrame.Create(BitmapSource.Create(256,256,96,96,System.Windows.Media.PixelFormats.Bgra32,null,pixels,1024));
            result.Freeze();
            return result;
        }
        internal static string DetailUrl(string path) {
            var p=path.Split('/');
            if(p[0]=="AT") return "https://maps.wien.gv.at/basemap/bmaporthofoto30cm/normal/google3857/"+
                p[1]+"/"+Path.GetFileNameWithoutExtension(p[3])+"/"+p[2]+".jpeg";
            if(p[0]=="CH") return "https://wmts.geo.admin.ch/1.0.0/ch.swisstopo.swissimage/default/current/3857/"+path.Substring(3);
            if(p[0]=="OAM") return "https://global.imagery.hotosm.org/"+path.Substring(4);
            return path;
        }
        static async Task<HttpResponseMessage> Send(HttpRequestMessage request,bool oam,CancellationToken cancel) {
            var response=await client.SendAsync(request,cancel).ConfigureAwait(false);
            if(!oam || (int)response.StatusCode!=302) return response;
            var target=response.Headers.Location;
            response.Dispose();
            if(target==null || !target.IsAbsoluteUri || target.Scheme!="https" ||
               target.Host!="tiles.imagery.hotosm.org" || !target.IsDefaultPort || target.UserInfo!="")
                throw new InvalidDataException("Unexpected imagery service redirect.");
            return await client.GetAsync(target,cancel).ConfigureAwait(false);
        }

        static HttpClient Client() {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var c=new HttpClient(new HttpClientHandler {UseCookies=false,AllowAutoRedirect=false}) {
                BaseAddress=new Uri("https://tile.openstreetmap.org/"),
                Timeout=TimeSpan.FromSeconds(12),MaxResponseContentBufferSize=1024*1024
            };
            c.DefaultRequestHeaders.UserAgent.ParseAdd("MyOrchard/"+App.ReleaseVersion+" (Windows desktop; Miha Katnik)");
            return c;
        }
        static BitmapFrame Decode(byte[] bytes) {
            using(var stream=new MemoryStream(bytes)) {
                var image=BitmapDecoder.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames[0];
                if(image.PixelWidth!=256 || image.PixelHeight!=256) throw new InvalidDataException();
                image.Freeze();
                return image;
            }
        }
        internal static string SatelliteUrl(string path) {
            // WMTS addresses tiles as matrix / row / column (opposite of XYZ).
            var parts=path.Split('/');
            return "https://tiles.maps.eox.at/wmts/1.0.0/s2cloudless_3857/default/g/"+
                parts[1]+"/"+Path.GetFileNameWithoutExtension(parts[3])+"/"+parts[2]+".jpg";
        }
        internal static string AerialUrl(string path) {
            var fields=path.Split('/');
            return "https://ipi.eprostor.gov.si/gwc-si-gurs-dts/service/wmts?SERVICE=WMTS&VERSION=1.0.0&REQUEST=GetTile"+
                "&LAYER=SI.GURS.ZPDZ:DOF025&STYLE=&TILEMATRIXSET=EPSG:3794_BDOF5&TILEMATRIX=EPSG:3794_BDOF5:"+fields[1]+
                "&TILECOL="+fields[2]+"&TILEROW="+Path.GetFileNameWithoutExtension(fields[3])+"&FORMAT=image%2Fpng";
        }
        public static async Task<BitmapFrame> Load(string path,CancellationToken cancel) {
            await slots.WaitAsync(cancel).ConfigureAwait(false);
            try {
                cancel.ThrowIfCancellationRequested();
                bool aerial=path.StartsWith("DOF025/",StringComparison.Ordinal);
                bool satellite=path.StartsWith("EOX2016/",StringComparison.Ordinal);
                bool oam=path.StartsWith("OAM/",StringComparison.Ordinal);
                string cacheFolder=Path.Combine(root,aerial?"GURS":satellite?"EOX2016":oam?"OpenAerialMap":
                    path.StartsWith("AT/",StringComparison.Ordinal)?"basemap.at":
                    path.StartsWith("CH/",StringComparison.Ordinal)?"swisstopo":"OpenStreetMap");
                string file=Path.Combine(cacheFolder,path.Replace('/','-'));
                string tag=null;
                BitmapFrame previous=null;
                try {
                    if(File.Exists(file) && new FileInfo(file).Length<=1024*1024) {
                        var saved=File.ReadAllBytes(file);
                        previous=oam && saved.Length==0?Empty:Decode(saved);
                        string[] meta=File.ReadAllLines(file+".info");
                        long expiry;
                        if(meta.Length>=1 && Int64.TryParse(meta[0],out expiry) && expiry>DateTime.UtcNow.Ticks)
                            return oam?Coverage(previous):previous;
                        if(meta.Length>=2) tag=meta[1];
                    }
                } catch(Exception) { previous=null; }
                using(var request=new HttpRequestMessage(HttpMethod.Get,aerial?AerialUrl(path):satellite?SatelliteUrl(path):DetailUrl(path))) {
                    EntityTagHeaderValue etag;
                    if(previous!=null && EntityTagHeaderValue.TryParse(tag,out etag)) request.Headers.IfNoneMatch.Add(etag);
                    using(var response=await Send(request,oam,cancel).ConfigureAwait(false)) {
                        bool valid=response.StatusCode==HttpStatusCode.NotModified && previous!=null;
                        bool absent=oam && (response.StatusCode==HttpStatusCode.NoContent || response.StatusCode==HttpStatusCode.NotFound);
                        if(!valid && !absent) response.EnsureSuccessStatusCode();
                        byte[] bytes=valid?null:absent?new byte[0]:await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                        var result=valid?previous:absent?Empty:Decode(bytes);
                        var cache=response.Headers.CacheControl;
                        if(cache==null || !cache.NoStore) {
                            DateTimeOffset now=DateTimeOffset.UtcNow;
                            var expires=cache!=null && cache.MaxAge.HasValue ?
                                now+cache.MaxAge.Value-(response.Headers.Age??TimeSpan.Zero) :
                                (response.Content.Headers.Expires??(oam?now.AddHours(1):now.AddDays(7)));
                            if(cache!=null && cache.NoCache) expires=now;
                            try {
                                Directory.CreateDirectory(cacheFolder);
                                if(!valid) File.WriteAllBytes(file,bytes);
                                File.WriteAllLines(file+".info",new[]{expires.UtcDateTime.Ticks.ToString(),
                                    response.Headers.ETag!=null?response.Headers.ETag.ToString():valid?tag:""});
                            } catch(IOException) {} catch(UnauthorizedAccessException) {}
                        }
                        return oam?Coverage(result):result;
                    }
                }
            } finally {slots.Release();}
        }
    }
}
