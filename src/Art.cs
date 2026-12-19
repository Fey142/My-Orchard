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
            Stroke(d,"FCF5D7",3.3,"M32,53 L32,28 M32,43 Q19,41 14,30 M32,46 Q46,43 51,32");
            Shape(d,"AACB85","M30 33 Q14 31 16 15 Q33 16 30 33 M33 26 Q31 9 46 10 Q46 24 33 26 M23 49 Q13 52 10 40 Q23 39 23 49");
            Oval(d,"FFB052",42,31,6.6,6.6); Oval(d,"F7824D",11,22,4.6,4.6); Oval(d,"F79D4B",49,47,4.5,4.5);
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
            using(var src=typeof(Art).Assembly.GetManifestResourceStream("Fruit."+icon+".png")) {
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
        static void TreeAt(DrawingContext d,double x,double y,double size,int seed,bool light) {
            d.PushTransform(new TranslateTransform(x,y));
            d.PushTransform(new ScaleTransform(size,size));
            var r=new Random(seed);
            string a=light?"68874C":"295C44",b=light?"96AE5A":"43774A",c=light?"B7C964":"719748";
            Oval(d,"28415732",0,0,52,5);
            Oval(d,a,0,-63,41,37);
            for(int i=0;i<18;i++) {
                double t=i*Math.PI/9;
                Oval(d,Math.Sin(t)<-.28?b:a,34*Math.Cos(t),-66+32*Math.Sin(t),r.Next(14,22),r.Next(12,21));
            }
            Shape(d,"654732","M-6 2 L-4 -28 L-25 -60 L-5 -39 L-8 -74 L2 -39 L27 -68 L4 -30 L6 2Z");
            for(int i=0;i<70;i++) {
                double u=r.Next(-40,41),v=r.Next(-105,-41);
                if(u*u+(v+72)*(v+72)>1850) continue;
                Oval(d,v< -84 ? c : b,u,v,r.Next(4,11),r.Next(4,10));
            }
            for(int i=0;i<44;i++) {
                double u=r.Next(-43,44),v=r.Next(-106,-32);
                if(u*u+(v+70)*(v+70)>1920) continue;
                d.PushTransform(new RotateTransform(r.Next(-55,55),u,v));
                Oval(d,i%2==0?c:a,u,v,3.8,1.5); d.Pop();
            }
            for(int i=0;i<12;i++) {
                double u=-34+(i%4)*22+r.Next(-5,5),v=-88+(i/4)*21+r.Next(-8,8);
                Oval(d,i%3==0?"E56332":"F19338",u,v,4,4.5);
                Oval(d,"FFCA67",u-1,v-1.6,1.4,1.2);
            }
            d.Pop(); d.Pop();
        }
        public static DrawingImage Scene(bool fade) {
            return Draw(900,280,d=>{
                d.DrawRectangle(new LinearGradientBrush(Ink("E5EDDB").Color,Ink("FFF1C9").Color,90),null,new Rect(0,0,900,280));
                Oval(d,"FFDE8D",628,83,48,48);
                Shape(d,"FFFEED","M277 62 Q285 48 303 51 Q320 15 356 44 Q374 40 388 56 Q413 56 422 62Z M681 75 Q694 59 713 63 Q727 36 757 58 Q778 53 787 68 L814 75Z");
                Stroke(d,"667D5C",2,"M507 55 q6 -3 12 4 q3 -7 11 -8 M536 38 q5 -2 9 3 q3 -5 9 -6 M474 70 q4 -2 9 3 q2 -5 9 -6");
                Shape(d,"B3C9AB","M0 145 Q110 60 196 117 Q242 79 284 92 L434 142 Q524 90 560 107 Q600 128 635 112 Q766 54 900 126 L900 280 H0Z");
                Shape(d,"88A889","M0 130 Q100 160 241 140 T475 130 Q601 164 688 133 T900 108 V280 H0Z");
                Shape(d,"C4CE78","M0 159 Q230 108 490 157 Q710 198 900 118 L900 280 H0Z");
                Shape(d,"97B35D","M0 159 Q172 106 415 176 T900 144 V280 H0Z");
                for(int i=0;i<15;i++) {
                    int x=430+i*13;
                    Oval(d,"61865A",x,157+12*Math.Sin(i*.13),9,7+(i*19)%12);
                }
                for(int i=0;i<6;i++) Oval(d,"47785B",722+i*13,136,7,21+(i*13)%17);
                // Orchard shed with a pitched roof and timber doors.
                Shape(d,"A6492F","M632 143 L659 119 L687 143 V181 H632Z");
                Shape(d,"CE6940","M687 142 H729 V179 H687Z");
                Shape(d,"544737","M625 145 L657 115 H704 L735 145 H684 L658 122 L633 145Z");
                Stroke(d,"F8E8B4",3,"M629 145 L658 119 L686 145 M647 178 V151 H671 V178 M648 152 L670 177 M670 152 L648 177");
                Shape(d,"593D2F","M655 135 H663 V143 H655Z M696 151 H706 V162 H696Z M714 151 H724 V162 H714Z");
                Shape(d,"E1D47D","M0 179 Q300 215 524 187 T900 194 L900 280 H0Z");
                Shape(d,"ACBB5F","M0 195 Q408 141 621 209 Q780 252 900 195 V280 H0Z");
                Shape(d,"F9E4A5","M682 174 Q577 193 666 207 C767 225 618 237 538 280 H711 C794 218 770 212 688 201 Q594 191 694 174Z");
                for(int i=0;i<6;i++) TreeAt(d,590-i*56,189+i*8,.34+i*.085,1+i,true);
                Shape(d,"7B9C4C","M0 216 Q340 169 630 280 H0Z M698 280 Q791 177 900 178 V280Z");
                Stroke(d,"926B40",4,"M465 223 L600 246 M465 234 L600 257");
                for(int i=0;i<7;i++) {
                    d.PushTransform(new TranslateTransform(465+i*22,238+i*3.8));
                    Shape(d,"805635","M-3 -23 L1 -26 L4 -23 L3 4 H-3Z"); d.Pop();
                }
                TreeAt(d,751,201,.70,3,true); TreeAt(d,850,239,1.43,43,false);
                TreeAt(d,384,252,1.12,19,false);
                if(!fade) { TreeAt(d,252,222,1.12,28,true); TreeAt(d,90,246,1.76,14,false); }
                Shape(d,"496F3D","M0 244 Q161 227 366 280 H0Z M719 280 Q815 238 900 242 V280Z");
                var rng=new Random(104);
                for(int i=0;i<360;i++) {
                    int x=rng.Next(900),y=rng.Next(226,283);
                    if(x>528 && x<760 || (x>455 && x<610 && y<258)) continue;
                    Oval(d,i%5==0?"FFE8A2":i%3==0?"DBB340":"96B856",x,y,rng.Next(1,4),rng.Next(1,3));
                }
                if(fade) {
                    var g=new LinearGradientBrush();
                    g.StartPoint=new Point(0,.5); g.EndPoint=new Point(1,.5);
                    g.GradientStops.Add(new GradientStop(Ink("FAF7E9").Color,.12));
                    g.GradientStops.Add(new GradientStop(Ink("EDFAF7E9").Color,.30));
                    g.GradientStops.Add(new GradientStop(Ink("00FAF7E9").Color,.65));
                    d.DrawRectangle(g,null,new Rect(0,0,900,280));
                }
            });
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
            using(var w=new BinaryWriter(File.Create("Orchard.ico"))) {
                w.Write((short)0); w.Write((short)1); w.Write((short)1);
                var img=Png(Logo,256);
                w.Write(0); w.Write((short)1); w.Write((short)32); w.Write(img.Length); w.Write(22); w.Write(img);
            }
        }
#endif
    }
}
