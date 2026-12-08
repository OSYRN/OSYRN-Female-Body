using System;
namespace Astra.FemaleOverhaul
{
    public static class ShapeV04
    {
        public static double Bell(double value, double center, double radius)
        {
            double t = Math.Abs(value-center)/radius;
            if (t >= 1) return 0;
            // Compact C1 support avoids abrupt boundaries and remote limb changes.
            double s = 1-t*t;
            return s*s;
        }
        public static double Smooth(double lo, double hi, double v)
        {
            double t=Math.Max(0,Math.Min(1,(v-lo)/(hi-lo)));
            return t*t*(3-2*t);
        }
        public static Point Apply(Point p, double strength=1, bool rigidArmor=false)
        {
            if(strength==0) return p;
            var q=ShapeV03.Apply(p,strength,rigidArmor);
            // Measured original bind-pose shoulder -> wrist line. Only radial offsets
            // change: joint positions, limb length, hands, torso and shoulder width stay fixed.
            double ax=Math.Abs(p.X);
            const double sx=.11393704, sy=.80699911, sz=-.02671076;
            const double wx=.27470234, wy=.54963123, wz=-.02526996;
            double vx=wx-sx,vy=wy-sy,vz=wz-sz;
            double t=((ax-sx)*vx+(p.Y-sy)*vy+(p.Z-sz)*vz)/(vx*vx+vy*vy+vz*vz);
            double rx=ax-(sx+t*vx),ry=p.Y-(sy+t*vy),rz=p.Z-(sz+t*vz);
            double radial=Math.Sqrt(rx*rx+ry*ry+rz*rz);
            double envelope=Smooth(.07,.28,t)*(1-Smooth(.80,.94,t))
                *Smooth(.12,.145,ax)*(1-Smooth(.075,.11,radial));
            // A broad continuous field across the elbow avoids a pinched joint ring.
            double reduction=rigidArmor? .075+.015*Bell(t,.38,.20)+.01*Bell(t,.69,.18)
                : .13+.025*Bell(t,.38,.20)+.015*Bell(t,.69,.18);
            double amount=envelope*reduction*strength;
            return new Point(q.X-Math.Sign(p.X)*rx*amount,q.Y-ry*amount,q.Z-rz*amount);
        }

        public static bool RefineEdge(Point a,Point b)
        {
            double y=(a.Y+b.Y)*.5,x=Math.Abs((a.X+b.X)*.5);
            // One subdivision level on curved torso/hip surfaces; face, hands and feet stay original.
            return y>.38&&y<.875&&x<.18;
        }
    }
}
