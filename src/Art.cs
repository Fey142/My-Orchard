using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Orchard
{
    // Orchard artwork and embedded fruit thumbnails.
    static class Art
    {
        public static SolidColorBrush Ink(string hex) {
            var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex)); b.Freeze(); return b;
        }
        static void Shape(DrawingContext d,string color,string path) {
            d.DrawGeometry(Ink(color),null,Geometry.Parse(path));
        }
        static void Stroke(DrawingContext d,string color,double w,string path) {
            d.DrawGeometry(null,new Pen(Ink(color),w){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round},Geometry.Parse(path));
        }
        static void Oval(DrawingContext d,string color,double x,double y,double rx,double ry) {
            d.DrawEllipse(Ink(color),null,new Point(x,y),rx,ry);
        }
        static DrawingImage Draw(int w,int h,Action<DrawingContext> paint) {
            var group=new DrawingGroup{ClipGeometry=new RectangleGeometry(new Rect(0,0,w,h))};
            using(var d=group.Open()) {
                d.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,w,h));
                paint(d);
            }
            group.Freeze();
            var img=new DrawingImage(group); img.Freeze(); return img;
        }
        public static readonly DrawingImage Logo=Draw(64,64,d=>{
            d.DrawRoundedRectangle(Ink("214D39"),null,new Rect(0,0,64,64),17,17);
            Stroke(d,"EFD9A0",2.5,"M9 49 Q32 42 55 49 M12 56 Q32 50 52 56");
            d.PushTransform(new MatrixTransform(.83,0,0,.83,5.44,-1.5));
            Stroke(d,"FCF5D7",3.3,"M32,53 L32,28 M32,43 Q19,41 14,30 M32,46 Q46,43 51,32");
            Shape(d,"AACB85","M30 33 Q14 31 16 15 Q33 16 30 33 M33 26 Q31 9 46 10 Q46 24 33 26 M23 49 Q13 52 10 40 Q23 39 23 49");
            Oval(d,"FFB052",42,31,6.6,6.6); Oval(d,"F7824D",11,22,4.6,4.6); Oval(d,"F79D4B",49,47,4.5,4.5);
            d.Pop();
        });
        static readonly System.Collections.Generic.Dictionary<string,ImageSource> fruitCache=
            new System.Collections.Generic.Dictionary<string,ImageSource>();
        static readonly DrawingImage neutral=Draw(48,48,d=>{
            Stroke(d,"467656",2.5,"M12 41 Q24 31 31 12");
            Shape(d,"609050","M18 33 Q2 24 10 12 Q23 15 18 33 M24 26 Q22 7 41 5 Q42 23 24 26");
            Shape(d,"347654","M18 36 Q27 23 41 30 Q33 43 18 36");
        });
        public static ImageSource Fruit(string icon) {
            if(String.IsNullOrEmpty(icon) || icon=="-") return neutral;
            ImageSource cached;
            if(fruitCache.TryGetValue(icon,out cached)) return cached;
            using(var src=AssetResources.Open("Fruit."+icon+".png")) {
                if(src==null) return neutral;
                var image=new BitmapImage();
                image.BeginInit();
                image.CacheOption=BitmapCacheOption.OnLoad;
                image.StreamSource=src;
                image.DecodePixelWidth=160;
                image.EndInit();
                image.Freeze();
                fruitCache[icon]=image;
                return image;
            }
        }
        public static BitmapFrame Scene() {
            using(var src=AssetResources.Open("OrchardPanorama.png")) {
                var image=BitmapFrame.Create(src,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                image.Freeze();
                return image;
            }
        }
        public static byte[] Png(ImageSource source,int size) {
            var visual=new DrawingVisual();
            using(var d=visual.RenderOpen()) d.DrawImage(source,new Rect(0,0,size,size));
            var target=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);
            target.Render(visual);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(target));
            using(var stream=new MemoryStream()) { encoder.Save(stream); return stream.ToArray(); }
        }
#if ICON
        [STAThread] public static void Main() {
            using(var w=new BinaryWriter(File.Create("GardenPlanner.ico"))) {
                w.Write((short)0); w.Write((short)1); w.Write((short)1);
                var img=Png(Logo,256);
                w.Write(0); w.Write((short)1); w.Write((short)32); w.Write(img.Length); w.Write(22); w.Write(img);
            }
        }
#endif
    }
}
