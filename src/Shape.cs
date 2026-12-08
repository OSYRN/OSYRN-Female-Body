using System;

namespace Astra.FemaleOverhaul
{
    // Coordinates are fractions of the ORIGINAL full body height in bind pose.
    // X is lateral; Y is height from the feet; positive Z is anterior.
    public struct Point
    {
        public double X, Y, Z;
        public Point(double x, double y, double z) { X=x; Y=y; Z=z; }
    }

    public enum BodyType { Curvy, Slim }

    public static class Shape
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
            return ApplyHipRefinement(p, SelectedArmReduction, strength, rigidArmor);
        }
        public static Point ApplyBody(Point p, BodyType bodyType, double strength=1, bool rigidArmor=false)
        {
            var q=ApplyHipRefinement(p,SelectedArmReduction,strength,rigidArmor);
            if(bodyType==BodyType.Curvy || strength==0)return q;
            double ax=Math.Abs(p.X),sign=Math.Sign(p.X),fit=rigidArmor?.65:1;
            double lateral=1-Ease(.14,.20,ax);
            // Thin each leg around its own existing axis; preserve its length and stance.
            double leg=Ease(.09,.16,p.Y)*(1-Ease(.44,.54,p.Y))*lateral;
            double axis=.0572+.0068*Ease(.12,.48,p.Y);
            var center=ApplyHipRefinement(new Point(sign*axis,p.Y,-.0267),SelectedArmReduction,strength,rigidArmor);
            double radial=(.08+.10*Bell(p.Y,.40,.13)+.04*Bell(p.Y,.23,.11))*leg*strength*fit;
            q.X-=(q.X-center.X)*radial;
            q.Z-=(q.Z-center.Z)*radial;
            // Blend narrower hips and reduced pelvic depth into the unchanged waist.
            double hip=Bell(p.Y,.535,.115)*lateral*strength*fit;
            q.X*=1-.12*hip;
            q.Z-=(q.Z+.0267)*.12*hip;
            return ApplySlimUpper(p,q,strength,rigidArmor);
        }
        static Point ApplySlimUpper(Point p,Point q,double strength,bool rigidArmor)
        {
            double ax=Math.Abs(p.X),sign=Math.Sign(p.X),fit=rigidArmor?.65:1;
            // A small contour inset at the shoulder cap fades into the upper arm.
            // Keep the skeleton, joint centers and weapon attachment positions intact.
            double shoulder=Ease(.085,.125,ax)*(1-Ease(.19,.24,ax))
                *Bell(p.Y,.810,.090)*(1-Ease(.065,.105,Math.Abs(p.Z+.0267)));
            q.X-=sign*.0085*shoulder*strength*fit;
            q.Y-=.0015*shoulder*strength*fit;
            q.Z-=(p.Z+.0267)*.035*shoulder*strength*fit;

            // Ease the upper-back width and rear fullness into the waist and neck.
            // The front of the chest and the spine height retain their existing shape.
            double backBand=Ease(.64,.72,p.Y)*(1-Ease(.82,.90,p.Y));
            double posterior=1-Ease(-.015,.020,p.Z);
            double torso=1-Ease(.135,.185,ax);
            double depth=1-Ease(.065,.10,Math.Abs(p.Z+.0267));
            double back=backBand*posterior*torso*depth*strength*fit;
            q.X*=1-.05*back*Ease(.02,.07,ax);
            q.Z-=(p.Z+.0267)*.07*back;

            const double sx=.11393704,sy=.80699911,sz=-.02671076;
            const double vx=.16076530,vy=-.25736788,vz=.00144080;
            double length2=vx*vx+vy*vy+vz*vz;
            double t=((ax-sx)*vx+(p.Y-sy)*vy+(p.Z-sz)*vz)/length2;
            double rx=ax-(sx+t*vx),ry=p.Y-(sy+t*vy),rz=p.Z-(sz+t*vz);
            double radius=Math.Sqrt(rx*rx+ry*ry+rz*rz);
            double arm=Ease(.05,.22,t)*(1-Ease(.80,1.05,t))*Ease(.11,.15,ax)
                *(1-Ease(.065,.095,radius));
            double amount=.075*arm*strength*fit;
            q.X-=sign*rx*amount;q.Y-=ry*amount;q.Z-=rz*amount;

            // Thin the palm across its wrist-to-middle-finger axis, preserving its
            // length and tapering smoothly through the wrist. Finger bones stay stock.
            const double hx=.27470380,hy=.54962669,hz=-.02526708;
            const double dx=.04004341,dy=-.04372256,dz=.00406339;
            double handLength2=dx*dx+dy*dy+dz*dz;
            double u=((ax-hx)*dx+(p.Y-hy)*dy+(p.Z-hz)*dz)/handLength2;
            rx=ax-(hx+u*dx);ry=p.Y-(hy+u*dy);rz=p.Z-(hz+u*dz);
            radius=Math.Sqrt(rx*rx+ry*ry+rz*rz);
            double hand=Ease(.38,.42,p.Y)*(1-Ease(.59,.62,p.Y))
                *Ease(-.15,.45,u)*(1-Ease(2.5,3.0,u))*Ease(.24,.27,ax)
                *(1-Ease(.055,.075,radius));
            amount=.07*hand*strength*fit;
            return new Point(q.X-sign*rx*amount,q.Y-ry*amount,q.Z-rz*amount);
        }
        // Candidate selection is fixed in the build, not a per-frame bone scale.
        public const double SelectedWaistReduction=.13;
        public const double SelectedArmReduction=.13;
        public static double ArmEnvelope(Point p)
        {
            double ax=Math.Abs(p.X);
            const double sx=.11393704,sy=.80699911,sz=-.02671076;
            const double vx=.16076530,vy=-.25736788,vz=.00144080;
            double t=((ax-sx)*vx+(p.Y-sy)*vy+(p.Z-sz)*vz)/(vx*vx+vy*vy+vz*vz);
            double rx=ax-(sx+t*vx),ry=p.Y-(sy+t*vy),rz=p.Z-(sz+t*vz);
            double radius=Math.Sqrt(rx*rx+ry*ry+rz*rz);
            return Ease(.12,.27,t)*(1-Ease(.40,.60,t))
                *Ease(.12,.145,ax)*(1-Ease(.065,.095,radius));
        }
        public static Point ApplyArmVariation(Point p,double reduction,double strength=1,bool rigidArmor=false)
        {
            var q=ShapeV05.Apply(p,strength,rigidArmor);
            double amount=ArmEnvelope(p)*reduction*strength*(rigidArmor?.65:1);
            if(amount==0)return q;
            const double sx=.11393704,sy=.80699911,sz=-.02671076;
            const double vx=.16076530,vy=-.25736788,vz=.00144080;
            double sign=Math.Sign(p.X),ax=Math.Abs(p.X),length2=vx*vx+vy*vy+vz*vz;
            double t=((ax-sx)*vx+(p.Y-sy)*vy+(p.Z-sz)*vz)/length2;
            var center=ShapeV05.Apply(new Point(sign*(sx+t*vx),sy+t*vy,sz+t*vz),strength,rigidArmor);
            double rx=sign*(q.X-center.X),ry=q.Y-center.Y,rz=q.Z-center.Z;
            double along=(rx*vx+ry*vy+rz*vz)/length2;
            rx-=along*vx;ry-=along*vy;rz-=along*vz;
            return new Point(q.X-sign*rx*amount,q.Y-ry*amount,q.Z-rz*amount);
        }
        // v0.7.1: local contour adjustments on the published body. All amounts
        // use original bind-space coordinates; no bones or animation data change.
        public static Point ApplyRefinement(Point p,double reduction,double strength=1,bool rigidArmor=false)
        {
            var q=ApplyArmVariation(p,reduction,strength,rigidArmor);
            if(strength==0)return q;
            double ax=Math.Abs(p.X),sign=Math.Sign(p.X);
            double fit=rigidArmor?.65:1;
            double shoulder=Ease(.075,.115,ax)*(1-Ease(.17,.21,ax))
                *Bell(p.Y,.820,.075)*(1-Ease(.065,.105,Math.Abs(p.Z+.0267)));
            // Ease the outer cap inward and soften its top and front/back bulk.
            q.X-=sign*.0045*shoulder*strength*fit;
            q.Y-=.0020*shoulder*strength*fit;
            q.Z-=(p.Z+.0267)*.10*shoulder*strength*fit;

            const double sx=.11393704,sy=.80699911,sz=-.02671076;
            const double vx=.16076530,vy=-.25736788,vz=.00144080;
            double length2=vx*vx+vy*vy+vz*vz;
            double t=((ax-sx)*vx+(p.Y-sy)*vy+(p.Z-sz)*vz)/length2;
            double rx=ax-(sx+t*vx),ry=p.Y-(sy+t*vy),rz=p.Z-(sz+t*vz);
            double radius=Math.Sqrt(rx*rx+ry*ry+rz*rz);
            // A broad taper continues across the elbow and fades before the wrist.
            double arm=Ease(.04,.22,t)*(1-Ease(.78,.96,t))*Ease(.11,.15,ax)
                *(1-Ease(.065,.10,radius));
            double amount=.065*arm*strength*fit;
            q.X-=sign*rx*amount;q.Y-=ry*amount;q.Z-=rz*amount;

            // Narrow each foot around its own ankle/toe axis, rather than moving
            // feet together. Keep every vertex's height, including the sole.
            double foot=(1-Ease(.07,.14,p.Y))*Ease(.012,.025,ax)*(1-Ease(.11,.15,ax));
            double center=.05722221-.00636918*Ease(-.035,.052,p.Z);
            q.X-=sign*(ax-center)*.12*foot*strength*fit;
            // Taper the forefoot without shortening the heel or changing contact height.
            double toe=Ease(-.035,.025,p.Z);
            q.Z-=(p.Z+.035)*.065*toe*foot*strength*fit;
            return q;
        }
        // v0.7.2: ease only the lateral hip contour. Waist width, posterior
        // fullness, joint positions and the earlier shoulder/arm/foot edits remain.
        public static Point ApplyHipRefinement(Point p,double reduction,double strength=1,bool rigidArmor=false)
        {
            var q=ApplyRefinement(p,reduction,strength,rigidArmor);
            double ax=Math.Abs(p.X);
            double hip=Bell(p.Y,.545,.10)*Ease(.055,.10,ax)*(1-Ease(.17,.21,ax));
            double amount=.04*hip*strength*(rigidArmor?.65:1);
            return new Point(q.X*(1-amount),q.Y,q.Z);
        }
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

    // Frozen 0.8.0 geometry for test-only, same-pose comparisons.
    internal static class ShapePublished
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
            return ApplyHipRefinement(p, SelectedArmReduction, strength, rigidArmor);
        }
        public static Point ApplyBody(Point p, BodyType bodyType, double strength=1, bool rigidArmor=false)
        {
            var q=ApplyHipRefinement(p,SelectedArmReduction,strength,rigidArmor);
            if(bodyType==BodyType.Curvy || strength==0)return q;
            double ax=Math.Abs(p.X),sign=Math.Sign(p.X),fit=rigidArmor?.65:1;
            double lateral=1-Ease(.14,.20,ax);
            // Thin each leg around its own existing axis; preserve its length and stance.
            double leg=Ease(.09,.16,p.Y)*(1-Ease(.44,.54,p.Y))*lateral;
            double axis=.0572+.0068*Ease(.12,.48,p.Y);
            var center=ApplyHipRefinement(new Point(sign*axis,p.Y,-.0267),SelectedArmReduction,strength,rigidArmor);
            double radial=(.08+.10*Bell(p.Y,.40,.13)+.04*Bell(p.Y,.23,.11))*leg*strength*fit;
            q.X-=(q.X-center.X)*radial;
            q.Z-=(q.Z-center.Z)*radial;
            // Blend narrower hips and reduced pelvic depth into the unchanged waist.
            double hip=Bell(p.Y,.535,.115)*lateral*strength*fit;
            q.X*=1-.12*hip;
            q.Z-=(q.Z+.0267)*.12*hip;
            return ApplySlimUpper(p,q,strength,rigidArmor);
        }
        static Point ApplySlimUpper(Point p,Point q,double strength,bool rigidArmor)
        {
            double ax=Math.Abs(p.X),sign=Math.Sign(p.X),fit=rigidArmor?.65:1;
            // A small contour inset at the shoulder cap fades into the upper arm.
            // Keep the skeleton, joint centers and weapon attachment positions intact.
            double shoulder=Ease(.085,.125,ax)*(1-Ease(.19,.24,ax))
                *Bell(p.Y,.810,.090)*(1-Ease(.065,.105,Math.Abs(p.Z+.0267)));
            q.X-=sign*.005*shoulder*strength*fit;

            const double sx=.11393704,sy=.80699911,sz=-.02671076;
            const double vx=.16076530,vy=-.25736788,vz=.00144080;
            double length2=vx*vx+vy*vy+vz*vz;
            double t=((ax-sx)*vx+(p.Y-sy)*vy+(p.Z-sz)*vz)/length2;
            double rx=ax-(sx+t*vx),ry=p.Y-(sy+t*vy),rz=p.Z-(sz+t*vz);
            double radius=Math.Sqrt(rx*rx+ry*ry+rz*rz);
            double arm=Ease(.05,.22,t)*(1-Ease(.80,1.05,t))*Ease(.11,.15,ax)
                *(1-Ease(.065,.095,radius));
            double amount=.075*arm*strength*fit;
            q.X-=sign*rx*amount;q.Y-=ry*amount;q.Z-=rz*amount;

            // Thin the palm across its wrist-to-middle-finger axis, preserving its
            // length and tapering smoothly through the wrist. Finger bones stay stock.
            const double hx=.27470380,hy=.54962669,hz=-.02526708;
            const double dx=.04004341,dy=-.04372256,dz=.00406339;
            double handLength2=dx*dx+dy*dy+dz*dz;
            double u=((ax-hx)*dx+(p.Y-hy)*dy+(p.Z-hz)*dz)/handLength2;
            rx=ax-(hx+u*dx);ry=p.Y-(hy+u*dy);rz=p.Z-(hz+u*dz);
            radius=Math.Sqrt(rx*rx+ry*ry+rz*rz);
            double hand=Ease(.38,.42,p.Y)*(1-Ease(.59,.62,p.Y))
                *Ease(-.15,.45,u)*(1-Ease(2.5,3.0,u))*Ease(.24,.27,ax)
                *(1-Ease(.055,.075,radius));
            amount=.07*hand*strength*fit;
            return new Point(q.X-sign*rx*amount,q.Y-ry*amount,q.Z-rz*amount);
        }
        // Candidate selection is fixed in the build, not a per-frame bone scale.
        public const double SelectedWaistReduction=.13;
        public const double SelectedArmReduction=.13;
        public static double ArmEnvelope(Point p)
        {
            double ax=Math.Abs(p.X);
            const double sx=.11393704,sy=.80699911,sz=-.02671076;
            const double vx=.16076530,vy=-.25736788,vz=.00144080;
            double t=((ax-sx)*vx+(p.Y-sy)*vy+(p.Z-sz)*vz)/(vx*vx+vy*vy+vz*vz);
            double rx=ax-(sx+t*vx),ry=p.Y-(sy+t*vy),rz=p.Z-(sz+t*vz);
            double radius=Math.Sqrt(rx*rx+ry*ry+rz*rz);
            return Ease(.12,.27,t)*(1-Ease(.40,.60,t))
                *Ease(.12,.145,ax)*(1-Ease(.065,.095,radius));
        }
        public static Point ApplyArmVariation(Point p,double reduction,double strength=1,bool rigidArmor=false)
        {
            var q=ShapeV05.Apply(p,strength,rigidArmor);
            double amount=ArmEnvelope(p)*reduction*strength*(rigidArmor?.65:1);
            if(amount==0)return q;
            const double sx=.11393704,sy=.80699911,sz=-.02671076;
            const double vx=.16076530,vy=-.25736788,vz=.00144080;
            double sign=Math.Sign(p.X),ax=Math.Abs(p.X),length2=vx*vx+vy*vy+vz*vz;
            double t=((ax-sx)*vx+(p.Y-sy)*vy+(p.Z-sz)*vz)/length2;
            var center=ShapeV05.Apply(new Point(sign*(sx+t*vx),sy+t*vy,sz+t*vz),strength,rigidArmor);
            double rx=sign*(q.X-center.X),ry=q.Y-center.Y,rz=q.Z-center.Z;
            double along=(rx*vx+ry*vy+rz*vz)/length2;
            rx-=along*vx;ry-=along*vy;rz-=along*vz;
            return new Point(q.X-sign*rx*amount,q.Y-ry*amount,q.Z-rz*amount);
        }
        // v0.7.1: local contour adjustments on the published body. All amounts
        // use original bind-space coordinates; no bones or animation data change.
        public static Point ApplyRefinement(Point p,double reduction,double strength=1,bool rigidArmor=false)
        {
            var q=ApplyArmVariation(p,reduction,strength,rigidArmor);
            if(strength==0)return q;
            double ax=Math.Abs(p.X),sign=Math.Sign(p.X);
            double fit=rigidArmor?.65:1;
            double shoulder=Ease(.075,.115,ax)*(1-Ease(.17,.21,ax))
                *Bell(p.Y,.820,.075)*(1-Ease(.065,.105,Math.Abs(p.Z+.0267)));
            // Ease the outer cap inward and soften its top and front/back bulk.
            q.X-=sign*.0045*shoulder*strength*fit;
            q.Y-=.0020*shoulder*strength*fit;
            q.Z-=(p.Z+.0267)*.10*shoulder*strength*fit;

            const double sx=.11393704,sy=.80699911,sz=-.02671076;
            const double vx=.16076530,vy=-.25736788,vz=.00144080;
            double length2=vx*vx+vy*vy+vz*vz;
            double t=((ax-sx)*vx+(p.Y-sy)*vy+(p.Z-sz)*vz)/length2;
            double rx=ax-(sx+t*vx),ry=p.Y-(sy+t*vy),rz=p.Z-(sz+t*vz);
            double radius=Math.Sqrt(rx*rx+ry*ry+rz*rz);
            // A broad taper continues across the elbow and fades before the wrist.
            double arm=Ease(.04,.22,t)*(1-Ease(.78,.96,t))*Ease(.11,.15,ax)
                *(1-Ease(.065,.10,radius));
            double amount=.065*arm*strength*fit;
            q.X-=sign*rx*amount;q.Y-=ry*amount;q.Z-=rz*amount;

            // Narrow each foot around its own ankle/toe axis, rather than moving
            // feet together. Keep every vertex's height, including the sole.
            double foot=(1-Ease(.07,.14,p.Y))*Ease(.012,.025,ax)*(1-Ease(.11,.15,ax));
            double center=.05722221-.00636918*Ease(-.035,.052,p.Z);
            q.X-=sign*(ax-center)*.12*foot*strength*fit;
            // Taper the forefoot without shortening the heel or changing contact height.
            double toe=Ease(-.035,.025,p.Z);
            q.Z-=(p.Z+.035)*.065*toe*foot*strength*fit;
            return q;
        }
        // v0.7.2: ease only the lateral hip contour. Waist width, posterior
        // fullness, joint positions and the earlier shoulder/arm/foot edits remain.
        public static Point ApplyHipRefinement(Point p,double reduction,double strength=1,bool rigidArmor=false)
        {
            var q=ApplyRefinement(p,reduction,strength,rigidArmor);
            double ax=Math.Abs(p.X);
            double hip=Bell(p.Y,.545,.10)*Ease(.055,.10,ax)*(1-Ease(.17,.21,ax));
            double amount=.04*hip*strength*(rigidArmor?.65:1);
            return new Point(q.X*(1-amount),q.Y,q.Z);
        }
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
