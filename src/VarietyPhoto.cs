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

        void SelectHeader(Tree tree)
        {
            var row=catalog.PhotoFor(tree);
            var host=UI<Border>("Banner");
            host.ToolTip=null;
            headerImage=orchardHeader;
            if(row!=null) {
                BitmapFrame photo;
                if(!headerPhotos.TryGetValue(row[2],out photo)) {
                    using(var stream=typeof(App).Assembly.GetManifestResourceStream("Variety."+row[2])) {
                        if(stream!=null) {
                            photo=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
                            photo.Freeze();
                            if(headerPhotos.Count>=12) headerPhotos.Clear();
                            headerPhotos.Add(row[2],photo);
                        }
                    }
                }
                if(photo!=null) {
                    headerImage=photo;
                    host.ToolTip=row[1]+" · "+row[3]+"\n"+row[4]+
                        (row[7].Contains("commons.wikimedia.org")?" · Wikimedia Commons":"")+"\n"+
                        (row[5].StartsWith("Open Government")?"Contains public sector information licensed under the ":"")+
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
            double width=h*headerImage.Width/headerImage.Height;
            var bounds=new Rect(0,0,w,h);
            var imageRect=new Rect(w-width,0,width,h);
            var drawing=new DrawingGroup{ClipGeometry=new RectangleGeometry(bounds)};
            using(var dc=drawing.Open()) {
                var cream=Art.Ink("FAF7E9");
                dc.DrawRectangle(cream,null,bounds);
                dc.DrawImage(headerImage,imageRect);
                // Cover the antialiased edge before fading into the image.
                double blend=headerImage==orchardHeader?.12:.34;
                var fade=new LinearGradientBrush(cream.Color,Art.Ink("00FAF7E9").Color,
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
