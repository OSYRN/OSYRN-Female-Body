using System;

namespace Astra.FemaleOverhaul
{
    // Frozen v0.2 field from eed53ff, used only for isolated comparison snapshots and regression checks.
    internal static class ShapeV02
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
            double ax=Math.Abs(p.X), side=Math.Sign(p.X)*Smooth(0,.023,ax);
            double torso=1-Smooth(.11,.19,ax);
            double waist=Bell(p.Y,.665,.105)*torso;
            double hips=Bell(p.Y,.545,.10)*torso;
            double thighs=Bell(p.Y,.415,.125)*Bell(ax,.064,.061);
            double front=Smooth(-.010,.035,p.Z);
            double rear=1-Smooth(-.032,.008,p.Z);
            double chest=Bell(p.Y,.753,rigidArmor?.108:.095)*torso;
            double bust=chest*Bell(ax,.045,rigidArmor?.105:.080)*front;
            double frame=Bell(p.Y,.72,.155)*torso;
            double shoulder=Bell(p.Y,.817,.067)*Bell(ax,.105,.12);
            // Local contour fields, never a transform/bone scale. Upper arms blend out before elbows.
            double dx=-p.X*(rigidArmor?.13:.215)*waist-p.X*.048*frame
                -side*(rigidArmor?.007:.010)*shoulder
                +p.X*.245*hips+side*.006*thighs+side*.009*bust;
            double dz=-p.Z*(rigidArmor?.065:.12)*waist-p.Z*.045*frame
                -p.Z*.09*shoulder
                +(rigidArmor?.051:.046)*bust
                -.027*Bell(p.Y,.537,.105)*Bell(ax,.041,.11)*torso*rear
                +p.Z*.11*thighs;
            double dy=-.0025*shoulder;
            return new Point(p.X+dx*strength,p.Y+dy*strength,p.Z+dz*strength);
        }

        public static bool RefineEdge(Point a,Point b)
        {
            double y=(a.Y+b.Y)*.5,x=Math.Abs((a.X+b.X)*.5);
            // One subdivision level on curved torso/hip surfaces; face, hands and feet stay original.
            return y>.38&&y<.875&&x<.18;
        }
    }
}

