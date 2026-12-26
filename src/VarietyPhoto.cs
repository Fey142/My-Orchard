using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Orchard
{
    internal sealed partial class Catalog
    {
        readonly Dictionary<string,string[]> photos=Rows("variety-photos.tsv",9,true)
            // Show the first photograph when a cultivar has multiple credits.
            .GroupBy(r=>r[0]+"/V/"+r[1],StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g=>g.Key,g=>g.First(),StringComparer.OrdinalIgnoreCase);

        // Species images are illustrative and must never resolve as cultivar matches.
        readonly Dictionary<string,string[]> speciesPhotos=Rows("species-photos.tsv",7,true)
            .ToDictionary(r=>r[3],StringComparer.OrdinalIgnoreCase);

        public string[] SpeciesPhotoFor(string fruit)
        {
            string[] row;
            return speciesPhotos.TryGetValue(SpeciesKey(fruit),out row)?row:null;
        }

        public string[] PhotoFor(Tree tree)
        {
            if(tree==null) return null;
            string key=VarietyKey(tree.Species,tree.Variety,k=>true);
            string[] row;
            return key!=null && photos.TryGetValue(key,out row)?row:null;
        }
    }

    sealed partial class App
    {
        readonly Dictionary<string,BitmapFrame> headerPhotos=new Dictionary<string,BitmapFrame>();
        ImageSource headerImage;
        string headerSpeciesId;
        BitmapFrame CatalogImage(string resource)
        {
            BitmapFrame photo;
            if(headerPhotos.TryGetValue(resource,out photo)) return photo;
            using(var stream=AssetResources.Open(resource)) {
                if(stream==null) return null;
                photo=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
                photo.Freeze();
                if(headerPhotos.Count>=12) headerPhotos.Clear();
                headerPhotos.Add(resource,photo);
                return photo;
            }
        }

        void SelectHeader(Tree tree)
        {
            var species=tree==null?null:catalog.SpeciesPhotoFor(tree.Species);
            var image=species==null?null:CatalogImage("Species."+species[2]);
            headerImage=image==null?orchardHeader:image;
            headerSpeciesId=image==null?null:species[3];
            UI<Border>("Banner").ToolTip=image==null?null:
                Lang.Fruit(species[0])+" · "+species[1]+"\n"+Lang.T("AI-generated illustration · ChatGPT · December 2026");
            PaintHeader();

            var row=catalog.PhotoFor(tree);
            var cultivar=UI<Image>("CultivarImage");
            cultivar.Source=row==null?null:CatalogImage("Variety."+row[2]);
            cultivar.ToolTip=cultivar.Source==null?null:row[1]+" · "+row[3]+"\n"+row[4]+
                (row[7].Contains("commons.wikimedia.org")?" · Wikimedia Commons":"")+"\n"+
                (row[5].StartsWith("Open Government")?Lang.T("Contains public sector information licensed under the "):"")+
                row[5]+"\n"+row[6]+"\n"+row[7];
            Show("CultivarPanel",cultivar.Source!=null);
        }

        // A long WPF gradient repeats the same rounded channels down whole columns.
        // Dither the premultiplied overlay at display resolution, never the photo.
        BitmapSource fadeTile;
        Color fadeColor;

        BitmapSource HeaderFade(Color color,int pixels)
        {
            if(fadeTile!=null && fadeTile.PixelWidth==pixels && fadeColor==color) return fadeTile;
            const int rows=128;
            var bytes=new byte[4*pixels*rows];
            var random=new Random(731);
            for(int x=0;x<pixels;x++) {
                double t=(double)x/(pixels-1);
                double opacity=1-t*t*(3-2*t);
                double strength=Math.Min(1,Math.Min(t,1-t)*24);
                for(int y=0;y<rows;y++) {
                    int i=(y*pixels+x)*4;
                    int alpha=(int)(255*opacity+random.NextDouble());
                    double weight=alpha/255.0;
                    // Identical noise in all channels avoids colored speckles.
                    double noise=.5+strength*(random.NextDouble()-random.NextDouble())*1.35;
                    bytes[i]=(byte)Math.Max(0,Math.Min(alpha,color.B*weight+noise));
                    bytes[i+1]=(byte)Math.Max(0,Math.Min(alpha,color.G*weight+noise));
                    bytes[i+2]=(byte)Math.Max(0,Math.Min(alpha,color.R*weight+noise));
                    bytes[i+3]=(byte)alpha;
                }
            }
            fadeTile=BitmapSource.Create(pixels,rows,96,96,PixelFormats.Pbgra32,null,bytes,pixels*4);
            fadeTile.Freeze();
            fadeColor=color;
            return fadeTile;
        }

        void PaintHeader()
        {
            var host=UI<Border>("Banner");
            if(current==null) { host.Background=scene; return; }
            double w=host.ActualWidth,h=host.ActualHeight;
            if(w<=0 || h<=0) return;
            // Limit the crop on panoramic displays. Extend only the soft background.
            bool illustrated=headerImage!=orchardHeader;
            // Keep the blossom and bud near the top of the approved rugosa photo visible.
            bool rugosa=illustrated && headerSpeciesId=="japanese-rosehip";
            double photoWidth=illustrated?Math.Min(w*.405,h*(rugosa?1.8:2.15)):w*.4;
            double scale=Math.Max(photoWidth/headerImage.Width,h/headerImage.Height);
            double width=headerImage.Width*scale, height=headerImage.Height*scale;
            var bounds=new Rect(0,0,w,h);
            var imageRect=new Rect(w-width,(h-height)*(rugosa?0:illustrated?.53:.5),width,height);
            var drawing=new DrawingGroup{ClipGeometry=new RectangleGeometry(bounds)};
            using(var dc=drawing.Open()) {
                var fill=theme["HeroFill"].Clone();
                dc.DrawRectangle(fill,null,bounds);
                double edge=w-photoWidth;
                double start=edge+2, end=edge+photoWidth*.34;
                if(illustrated) {
                    double textLimit=UI<Grid>("Hero").ColumnDefinitions[0].MaxWidth;
                    start=Math.Max(w*.385,Math.Min(edge,textLimit));
                    end=edge+photoWidth*(rugosa?.12:.19);
                    // Sample the left background of the same illustration behind the transition.
                    var backdrop=new ImageBrush(headerImage) {
                        ViewboxUnits=BrushMappingMode.RelativeToBoundingBox,
                        Viewbox=new Rect(.005,.34,.18,.18), Stretch=Stretch.UniformToFill
                    };
                    dc.DrawRectangle(backdrop,null,bounds);
                    dc.PushOpacityMask(new LinearGradientBrush(Colors.Transparent,Colors.Black,
                        new Point(edge,0),new Point(edge+photoWidth*(rugosa?.12:.22),0)){MappingMode=BrushMappingMode.Absolute});
                }
                dc.DrawImage(headerImage,imageRect);
                if(illustrated) dc.Pop();
                var dpi=VisualTreeHelper.GetDpi(host);
                start=Math.Ceiling(start*dpi.DpiScaleX)/dpi.DpiScaleX;
                int pixels=Math.Max(2,(int)Math.Round((end-start)*dpi.DpiScaleX));
                var tile=HeaderFade(fill.Color,pixels);
                var fade=new ImageBrush(tile) {
                    TileMode=TileMode.FlipXY,
                    Viewport=new Rect(0,0,1,tile.PixelHeight/(h*dpi.DpiScaleY))
                };
                // Overlap the opaque edge to avoid a hairline at fractional DPI.
                dc.DrawRectangle(fill,null,new Rect(0,0,start+2/dpi.DpiScaleX,h));
                dc.DrawRectangle(fade,null,new Rect(start,0,pixels/dpi.DpiScaleX,h));
            }
            var brush=new DrawingBrush(drawing){Stretch=Stretch.Uniform,AlignmentX=AlignmentX.Right};
            brush.Freeze();
            host.Background=brush;
        }
    }
}
