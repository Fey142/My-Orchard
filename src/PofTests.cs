using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Orchard
{
    sealed partial class App
    {
        static void CheckPof(App ui,string root,bool create) {
            var cache=Path.Combine(root,"test-clss");
            var p=new Pof(cache);
            ui.pof=p;
            var corner=new Point(462000,101000);
            var view=new[]{corner+new Vector(-10,10),corner+new Vector(10,10),
                           corner+new Vector(10,-10),corner+new Vector(-10,-10)};
            Check(Pof.Sheets(view).Keys.OrderBy(s=>s).SequenceEqual(new[]{"461_100","461_101","462_100","462_101"}),
                  "CLSS viewport crosses four kilometre squares");
            var edge=new[]{new Point(400000,46000),new Point(401000,46000),new Point(401000,45000),new Point(400000,45000)};
            Check(Pof.Sheets(edge).Keys.Single()=="400_45" && Pof.ViewerUrl("400_45").Contains("400500%7C%7C45500"),
                  "CLSS exact edges and coastal sheet coordinates");
            var skew=new[]{new Point(462000,101060),new Point(462040,101025),new Point(462020,100990),new Point(461980,101025)};
            Check(!Pof.Sheets(skew).ContainsKey("461_100"),"rotated viewport excludes bounding-box-only sheet");
            Check(!LocalView(16,1) && LocalView(17,10) && !LocalView(19,11),"CLSS avoids overview and oversized batches");
            string url="https://assets.flycom.si/clss/raw/01-koper/af/pof/POF_400_45.tif";
            Check(Pof.PublicLink("400_45",url)!=null && Pof.PublicLink("400_46",url)==null &&
                  Pof.PublicLink("400_45",url.Replace("POF_","POFI_"))==null &&
                  Pof.PublicLink("400_45",url.Replace("flycom.si","example.org"))==null,"CLSS only selected RGB sheet on official host");
            var day=new DateTime(2026,1,1,12,0,0,DateTimeKind.Utc);
            if(create) {
                for(int i=0;i<20;i++) if(!p.Reserve(day,true)) throw new Exception("Premature CLSS limit");
                // Synthetic 1 km RGB GeoTIFF with native resolution and an unambiguous colour.
                var meta=new BitmapMetadata("tiff");
                meta.SetQuery("/ifd/{ushort=34735}",new ushort[]{1,1,0,2,1025,0,1,1,3072,0,1,3794});
                meta.SetQuery("/ifd/{ushort=33550}",new double[]{.16,.16,0});
                meta.SetQuery("/ifd/{ushort=33922}",new double[]{0,0,0,461000,102000,0});
                var bytes=new byte[6250*6250*3];
                for(int i=0;i<bytes.Length;i+=3) bytes[i+1]=133;
                var source=BitmapSource.Create(6250,6250,96,96,PixelFormats.Rgb24,null,bytes,6250*3);
                var encoder=new TiffBitmapEncoder{Compression=TiffCompressOption.Zip};
                encoder.Frames.Add(BitmapFrame.Create(source,null,meta,null));
                string path=Path.Combine(cache,"test.part");
                using(var output=File.Create(path)) encoder.Save(output);
                bool mismatch=false;
                try {p.Install("462_101",path,CancellationToken.None);} catch(InvalidDataException){mismatch=true;}
                Check(mismatch && !p.Available("462_101"),"CLSS rejects a neighbouring sheet with incorrect registration");
                // Run the real streaming and decoding path without using the provider or its quota.
                var transfer=new Pof(Path.Combine(root,"stream-test"));
                var uri=new Uri(url.Replace("400_45","461_101"));
                long length=new FileInfo(path).Length,received=0,rows=0;
                bool finalizing=false;
                transfer.TestSend=(request,token)=>Task.FromResult(new HttpResponseMessage {
                    Content=new StreamContent(File.OpenRead(path))
                });
                transfer.Download("461_101",uri,CancellationToken.None,(preparing,done,total)=>{
                    if(!preparing) {
                        if(total!=length || done<received || done>length) throw new InvalidDataException();
                        received=done;
                    } else if(total.HasValue) {
                        if(received!=length || total!=6250 || done<rows || done>6250) throw new InvalidDataException();
                        rows=done;
                    } else if(rows>0) finalizing=true;
                }).GetAwaiter().GetResult();
                Check(received==length && rows>0 && finalizing && transfer.Available("461_101"),
                    "CLSS streamed bytes, measured raster rows and indeterminate finalization");
                p.Install("461_101",path,CancellationToken.None);
            }
            Check(!p.Reserve(day.AddHours(23),true) && p.Reserve(day.AddHours(24),false),"CLSS rolling cap survives restart");
            var native=p.Load("POF/461_101/4/0",CancellationToken.None);
            var colour=new byte[4];
            native.CopyPixels(new Int32Rect(1,1,1,1),colour,4,0);
            Check(native.PixelWidth==1250 && colour[1]==133 && p.Load("POF/461_101/250",CancellationToken.None).PixelWidth==250,
                "CLSS offline native region and overview after installation or restart");
            ui.testFetchPof=true;
            ui.DisplayMap(true);
            ui.mapView.Measure(new Size(800,500));ui.mapView.Arrange(new Rect(0,0,800,500));ui.mapView.UpdateLayout();
            ui.SetView(MapProjection.Geographic(new Point(461500,101500)),20);
            Check(ui.visibleTiles.Count>0 && ui.visibleTiles.Keys.All(k=>k.StartsWith("POF/461_101/")) && ui.wanted.Count==0,
                "CLSS fully cached screen has no network tiles");
            ui.SetView(MapProjection.Geographic(corner),20);
            Check(ui.wanted.Count==3 && !ui.wanted.Contains("461_101") && ui.gaps.Count==0 &&
                !ui.visibleTiles.Keys.Any(k=>k.StartsWith("DOF025/")),"CLSS schedules only missing visible sheets before fallback");
            ui.unavailable["462_101"]=DateTime.UtcNow.AddMinutes(5);
            ui.RenderTiles();
            Check(ui.wanted.Count==2 && ui.gaps.Count==1 && ui.visibleTiles.Keys.Any(k=>k.StartsWith("POF/")) &&
                ui.visibleTiles.Keys.Any(k=>k.StartsWith("DOF025/")),"CLSS and DOF025 coexist for an unavailable neighbour");
            ui.ReadCoordinates(ui.Mid);
            Check((ui.clickedPoint.Value.Grid.Value-corner).Length<.001,"CLSS keeps click coordinates across seam");
            ui.SetView(new Point(16.37,48.20),19);
            Check(ui.wanted.Count==0 && !ui.hasPof && ui.detail==Detail.Austria,"CLSS clears on leaving Slovenia");
            ui.StopTiles();ui.online=false;ui.testFetchPof=false;ui.unavailable.Clear();
            ui.pof=new Pof(Path.Combine(root,"other-test-map"));
        }
    }
}
