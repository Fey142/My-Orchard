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
        BitmapFrame CatalogImage(string resource)
        {
            BitmapFrame photo;
            if(headerPhotos.TryGetValue(resource,out photo)) return photo;
            using(var stream=typeof(App).Assembly.GetManifestResourceStream(resource)) {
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

        void PaintHeader()
        {
            var host=UI<Border>("Banner");
            if(current==null) { host.Background=scene; return; }
            double w=host.ActualWidth,h=host.ActualHeight;
            if(w<=0 || h<=0) return;
            // Cover the right two fifths without stretching the image.
            double photoWidth=w*.4;
            double scale=Math.Max(photoWidth/headerImage.Width,h/headerImage.Height);
            double width=headerImage.Width*scale, height=headerImage.Height*scale;
            var bounds=new Rect(0,0,w,h);
            var imageRect=new Rect(w-width,(h-height)/2,width,height);
            var drawing=new DrawingGroup{ClipGeometry=new RectangleGeometry(bounds)};
            using(var dc=drawing.Open()) {
                var cream=theme["HeroFill"].Clone();
                dc.DrawRectangle(cream,null,bounds);
                dc.DrawImage(headerImage,imageRect);
                // Cover the antialiased edge before fading into the image.
                double edge=w-photoWidth;
                var fade=new LinearGradientBrush(cream.Color,Color.FromArgb(0,cream.Color.R,cream.Color.G,cream.Color.B),
                    new Point(edge+2,0),new Point(edge+photoWidth*.34,0))
                    {MappingMode=BrushMappingMode.Absolute};
                dc.DrawRectangle(fade,null,bounds);
            }
            var brush=new DrawingBrush(drawing){Stretch=Stretch.Uniform,AlignmentX=AlignmentX.Right};
            brush.Freeze();
            host.Background=brush;
        }
    }
}
