using System;

namespace Astra.FemaleOverhaul
{
    // Coordinates are fractions of the ORIGINAL full body height in bind pose.
    // X is lateral; Y is height from the feet; positive Z is anterior.
    public static class ShapeV05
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
            return ApplyVariation(p, SelectedWaistReduction, strength, rigidArmor);
        }
        // Candidate selection is fixed in the build, not a per-frame bone scale.
        public const double SelectedWaistReduction=.13;
        public static Point ApplyVariation(Point p,double reduction,double strength=1,bool rigidArmor=false)
        {
            var q=ShapeV04.Apply(p,strength,rigidArmor);
            if(strength==0||reduction==0)return q;
            double lateral=1-Smooth(.115,.14,Math.Abs(p.X));
            // Broad C2 blend, with a plateau around the measured narrowest section.
            // X only: the abdominal/back depth, vertex height and original rig are fixed.
            double band=rigidArmor
                ? Ease(.56,.58,p.Y)*(1-Ease(.685,.735,p.Y))
                : Ease(.575,.64,p.Y)*(1-Ease(.685,.735,p.Y));
            // Rigid panels share a constant affine belt fit; preserve construction clearance.
            double fit=rigidArmor?.45:1;
            return new Point(q.X*(1-reduction*band*lateral*fit*strength),q.Y,q.Z);
        }
        static double Ease(double lo,double hi,double v)
        {
            double t=Math.Max(0,Math.Min(1,(v-lo)/(hi-lo)));
            return t*t*t*(t*(t*6-15)+10);
        }

        public static bool RefineEdge(Point a,Point b)
        {
            double y=(a.Y+b.Y)*.5,x=Math.Abs((a.X+b.X)*.5);
            // One subdivision level on curved torso/hip surfaces; face, hands and feet stay original.
            return y>.38&&y<.875&&x<.18;
        }
    }
}
