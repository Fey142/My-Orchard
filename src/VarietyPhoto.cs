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
            // The first photograph is the header when a cultivar has multiple credits.
            .GroupBy(r=>r[0]+"/V/"+r[1],StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g=>g.Key,g=>g.First(),StringComparer.OrdinalIgnoreCase);

        // Species images are illustrative and must never resolve as cultivar matches.
        readonly Dictionary<string,string[]> speciesPhotos=Rows("species-photos.tsv",9,true)
            .ToDictionary(r=>r[0],StringComparer.OrdinalIgnoreCase);

        public string[] SpeciesPhotoFor(string fruit)
        {
            string name;
            string[] row;
            return species.TryGetValue(Fold(fruit),out name) && speciesPhotos.TryGetValue(name,out row)?row:null;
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
        bool portraitSpecies;

        void SelectHeader(Tree tree)
        {
            var row=catalog.PhotoFor(tree);
            bool speciesImage=row==null && tree!=null;
            if(speciesImage) row=catalog.SpeciesPhotoFor(tree.Species);
            var host=UI<Border>("Banner");
            host.ToolTip=null;
            headerImage=orchardHeader;
            portraitSpecies=false;
            if(row!=null) {
                string resource=(speciesImage?"Species.":"Variety.")+row[2];
                BitmapFrame photo;
                if(!headerPhotos.TryGetValue(resource,out photo)) {
                    using(var stream=typeof(App).Assembly.GetManifestResourceStream(resource)) {
                        if(stream!=null) {
                            photo=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
                            photo.Freeze();
                            if(headerPhotos.Count>=12) headerPhotos.Clear();
                            headerPhotos.Add(resource,photo);
                        }
                    }
                }
                if(photo!=null) {
                    headerImage=photo;
                    if(speciesImage) {
                        portraitSpecies=photo.Width<photo.Height;
                        host.ToolTip=Lang.T("Species photo · ")+Lang.Fruit(row[1])+"\n"+
                            (row[6].StartsWith("https://") ?
                                (row[6].StartsWith("https://commons.wikimedia.org/")?"Wikimedia Commons":"iNaturalist")+
                                " · "+row[3]+" · "+row[4]+"\n"+row[6] :
                                row[6]+" · "+row[4]+Lang.T(" (as supplied)"))+"\n"+row[5];
                    } else host.ToolTip=row[1]+" · "+row[3]+"\n"+row[4]+
                        (row[7].Contains("commons.wikimedia.org")?" · Wikimedia Commons":"")+"\n"+
                        (row[5].StartsWith("Open Government")?Lang.T("Contains public sector information licensed under the "):"")+
                        row[5]+"\n"+row[6]+"\n"+row[7];
                }
            }
            PaintHeader();
        }

        void PaintHeader()
        {
            var host=UI<Border>("Banner");
            if(current==null) { host.Background=scene; return; }
            double w=host.ActualWidth,h=host.ActualHeight;
            if(w<=0 || h<=0) return;
            // Keep the source at its natural aspect ratio, anchored to the right edge.
            // Fill the right side for upright species photos. The banner clips the excess vertically.
            double aspect=headerImage.Width/headerImage.Height;
            double width=portraitSpecies?h*1.12:h*aspect;
            double height=portraitSpecies?width/aspect:h;
            var bounds=new Rect(0,0,w,h);
            var imageRect=new Rect(w-width,(h-height)/2,width,height);
            var drawing=new DrawingGroup{ClipGeometry=new RectangleGeometry(bounds)};
            using(var dc=drawing.Open()) {
                var cream=theme["HeroFill"].Clone();
                dc.DrawRectangle(cream,null,bounds);
                dc.DrawImage(headerImage,imageRect);
                // Cover the antialiased edge before fading into the image.
                double blend=headerImage==orchardHeader?.12:.34;
                var fade=new LinearGradientBrush(cream.Color,Color.FromArgb(0,cream.Color.R,cream.Color.G,cream.Color.B),
                    new Point(imageRect.Left+2,0),new Point(imageRect.Left+width*blend,0))
                    {MappingMode=BrushMappingMode.Absolute};
                dc.DrawRectangle(fade,null,bounds);
            }
            var brush=new DrawingBrush(drawing){Stretch=Stretch.Uniform,AlignmentX=AlignmentX.Right};
            brush.Freeze();
            host.Background=brush;
        }
    }
}
