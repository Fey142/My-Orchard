using System;
using System.Windows;

namespace Orchard
{
    // Retain original D96 metres exactly for existing trees. Outside the
    // regional grid store geographic coordinates without projecting them.
    internal struct MapLocation
    {
        public readonly Point Geo;
        public readonly Point? Grid;
        MapLocation(Point geo,Point? grid) { Geo=geo; Grid=grid; }

        public static MapLocation FromGrid(Point grid) {
            return new MapLocation(MapProjection.Geographic(grid),grid);
        }
        public static MapLocation FromGeo(Point geo) {
            return new MapLocation(geo,MapProjection.InRegion(geo)?(Point?)MapProjection.Ground(geo):null);
        }
    }

    // D96/TM (EPSG:3794) on GRS80. Geographic points use X=longitude, Y=latitude.
    // The WGS84 datum approximation is for map display, not surveying.
    internal static class MapProjection
    {
        const double Rad=Math.PI/180, A=6378137, F=1/298.257222101, E=F*(2-F);
        public const double MaxLatitude=85.0511287798066;
        public static bool OnWorldMap(Point p) {
            return Math.Abs(p.X)<=180 && Math.Abs(p.Y)<=MaxLatitude;
        }
        public static bool InRegion(Point p) {
            return p.X>=13 && p.X<=17 && p.Y>=45 && p.Y<=47.1;
        }
        public static Point Ground(Point geographic) {
            double phi=geographic.Y*Rad, cos=Math.Cos(phi), sin=Math.Sin(phi);
            double t=Math.Tan(phi)*Math.Tan(phi), ep=E/(1-E), c=ep*cos*cos;
            double n=A/Math.Sqrt(1-E*sin*sin);
            double d=(geographic.X-15)*Rad*cos, d2=d*d;
            double e2=E*E,e3=e2*E,e4=e3*E;
            double m=A*((1-E/4-3*e2/64-5*e3/256-175*e4/16384)*phi
                -(3*E/8+3*e2/32+45*e3/1024+105*e4/4096)*Math.Sin(2*phi)
                +(15*e2/256+45*e3/1024+525*e4/16384)*Math.Sin(4*phi)
                -(35*e3/3072+175*e4/12288)*Math.Sin(6*phi)
                +315*e4/131072*Math.Sin(8*phi));
            double x=n*d*(1+d2*((1-t+c)/6+d2*(5-18*t+t*t+72*c-58*ep)/120));
            double y=m+n*Math.Tan(phi)*d2*(0.5+d2*((5-t+9*c+4*c*c)/24+
                d2*(61-58*t+t*t+600*c-330*ep)/720));
            return new Point(500000+.9999*x,-5000000+.9999*y);
        }
        public static Point Geographic(Point ground) {
            // Fixed-point inversion with local metres per degree at 46 degrees north.
            var p=new Point(15,46);
            for(int i=0;i<9;i++) {
                Vector error=ground-Ground(p);
                p.X+=error.X/77500;
                p.Y+=error.Y/111150;
                if(error.Length<0.00001) break;
            }
            return p;
        }
    }
}
