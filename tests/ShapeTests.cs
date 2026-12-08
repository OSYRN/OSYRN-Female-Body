using System;
using Astra.FemaleOverhaul;
public static class ShapeTests
{
    static int count;
    static void Check(bool ok,string message){count++;if(!ok)throw new Exception(message);}
    static double Dist(Point a,Point b)=>Math.Abs(a.X-b.X)+Math.Abs(a.Y-b.Y)+Math.Abs(a.Z-b.Z);
    public static int CurvyRegression()
    {
        double minDet=100,maxDelta=0;
        foreach(bool rigid in new[]{false,true})
        for(int ix=-38;ix<=38;ix++)for(int iy=0;iy<=100;iy++)for(int iz=-14;iz<=14;iz++)
        {
            var p=new Point(ix*.01,iy*.01,iz*.01);var q=Shape.Apply(p,1,rigid);
            var old=Shape.ApplyRefinement(p,Shape.SelectedArmReduction,1,rigid);
            Check(Dist(p,Shape.Apply(p,0,rigid))==0,"Disabled deformation changes geometry");
            var mirror=Shape.Apply(new Point(-p.X,p.Y,p.Z),1,rigid);
            Check(Math.Abs(q.X+mirror.X)<1e-10&&Math.Abs(q.Y-mirror.Y)<1e-10&&Math.Abs(q.Z-mirror.Z)<1e-10,"Lost bilateral symmetry");
            Check(double.IsFinite(q.X)&&double.IsFinite(q.Y)&&double.IsFinite(q.Z),"Non-finite result");
            if(p.Y<=.445 || p.Y>=.645 || Math.Abs(p.X)<=.055 || Math.Abs(p.X)>=.21)
                Check(Dist(old,q)<1e-12,"Changed geometry outside the hip envelope");
            if(p.Y<.14)Check(q.Y==p.Y,"Foot lost original ground/contact height");
            double t=((Math.Abs(p.X)-.11393704)*.1607653+(p.Y-.80699911)*(-.25736788)+(p.Z+.02671076)*.0014408)/(.1607653*.1607653+.25736788*.25736788+.0014408*.0014408);
            if(Math.Abs(p.X)>.24&&t>=.96)Check(Dist(old,q)<1e-12,"Hand/grip geometry changed");
            Check(q.Y==old.Y&&q.Z==old.Z,"Changed height or rear/chest depth");
            Check(Math.Abs(q.X)<=Math.Abs(old.X)+1e-12,"Hip widened unexpectedly");
            Check(Math.Abs(q.X)>=Math.Abs(old.X)*.96-1e-12,"Hip reduction exceeded four percent");
            maxDelta=Math.Max(maxDelta,Dist(old,q));
            const double e=.00001;
            var x=Shape.Apply(new Point(p.X+e,p.Y,p.Z),1,rigid);
            var y=Shape.Apply(new Point(p.X,p.Y+e,p.Z),1,rigid);
            var z=Shape.Apply(new Point(p.X,p.Y,p.Z+e),1,rigid);
            double det=((x.X-q.X)*((y.Y-q.Y)*(z.Z-q.Z)-(z.Y-q.Y)*(y.Z-q.Z))-(y.X-q.X)*((x.Y-q.Y)*(z.Z-q.Z)-(z.Y-q.Y)*(x.Z-q.Z))+(z.X-q.X)*((x.Y-q.Y)*(y.Z-q.Z)-(y.Y-q.Y)*(x.Z-q.Z)))/(e*e*e);
            minDet=Math.Min(minDet,det);
            Check(det>.05,"Folded deformation at "+p.X+","+p.Y+","+p.Z+" det="+det);
        }
        foreach(bool rigid in new[]{false,true})
        {
            var hipPoint=new Point(.12,.545,0);
            var hipOld=Shape.ApplyRefinement(hipPoint,.13,1,rigid);
            var hipNew=Shape.Apply(hipPoint,1,rigid);
            Check(hipNew.X<hipOld.X,"Hip contour was not reduced");
            var shoulder=new Point(.15,.82,-.0267);
            Check(Shape.Apply(shoulder,1,rigid).X<Shape.ApplyArmVariation(shoulder,.13,1,rigid).X,"Shoulder cap not narrower");
            foreach(double t in new[]{.3,.55,.75})
            {
                var p=new Point(.11393704+t*.16076530,.80699911-t*.25736788,-.02671076+t*.00144080+.03);
                Check(Shape.Apply(p,1,rigid).Z<Shape.ApplyArmVariation(p,.13,1,rigid).Z,"Arm not slimmer");
            }
            var foot=new Point(.085,.02,.075);var q=Shape.Apply(foot,1,rigid);
            Check(q.X<foot.X&&q.Z<foot.Z&&q.Y==foot.Y,"Foot taper or sole invariance failed");
        }
        Console.WriteLine("PASS "+count+" checks; minimum Jacobian="+minDet+"; maximum added L1 displacement/height="+maxDelta);
        return 0;
    }
}
