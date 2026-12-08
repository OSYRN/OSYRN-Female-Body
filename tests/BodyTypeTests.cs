using System;
using Astra.FemaleOverhaul;
public static class BodyTypeTests
{
 static int checks; static void Check(bool b,string m){checks++;if(!b)throw new Exception(m);}
 static double Dist(Point a,Point b)=>Math.Abs(a.X-b.X)+Math.Abs(a.Y-b.Y)+Math.Abs(a.Z-b.Z);
 public static int Main(){ShapeTests.CurvyRegression();double minimum=100;
 foreach(bool rigid in new[]{false,true})
 for(int ix=-38;ix<=38;ix++)for(int iy=0;iy<=100;iy++)for(int iz=-14;iz<=14;iz++){
 var p=new Point(ix*.01,iy*.01,iz*.01);var curvy=Shape.ApplyBody(p,BodyType.Curvy,1,rigid);var q=Shape.ApplyBody(p,BodyType.Slim,1,rigid);
 Check(Dist(curvy,Shape.Apply(p,1,rigid))==0,"Curvy changed from 0.7.2");
 Check(Dist(p,Shape.ApplyBody(p,BodyType.Slim,0,rigid))==0,"Zero strength changed geometry");
 var before=ShapePublished.ApplyBody(p,BodyType.Slim,1,rigid);
 Check(Math.Sqrt((q.X-before.X)*(q.X-before.X)+(q.Y-before.Y)*(q.Y-before.Y)+(q.Z-before.Z)*(q.Z-before.Z))<.012,"Upper adjustment too large at "+p.X+","+p.Y+","+p.Z+" delta="+Dist(q,before));
 if(p.Y<.64||p.Y>.91||Math.Abs(p.X)>.24)Check(Dist(q,before)<1e-12,"Upper refinement changed protected region at "+p.X+","+p.Y+","+p.Z);
 Check(double.IsFinite(q.X)&&double.IsFinite(q.Y)&&double.IsFinite(q.Z),"Non-finite Slim result");
 if(p.Y<=.09||p.Y>=.91)Check(Dist(q,curvy)<1e-12,"Changed outside intended body regions");
 var mirror=Shape.ApplyBody(new Point(-p.X,p.Y,p.Z),BodyType.Slim,1,rigid);
 Check(Math.Abs(q.X+mirror.X)<1e-10&&Math.Abs(q.Y-mirror.Y)<1e-10&&Math.Abs(q.Z-mirror.Z)<1e-10,"Asymmetric Slim geometry");
 const double e=.00001;var x=Shape.ApplyBody(new Point(p.X+e,p.Y,p.Z),BodyType.Slim,1,rigid);var y=Shape.ApplyBody(new Point(p.X,p.Y+e,p.Z),BodyType.Slim,1,rigid);var z=Shape.ApplyBody(new Point(p.X,p.Y,p.Z+e),BodyType.Slim,1,rigid);
 double det=((x.X-q.X)*((y.Y-q.Y)*(z.Z-q.Z)-(z.Y-q.Y)*(y.Z-q.Z))-(y.X-q.X)*((x.Y-q.Y)*(z.Z-q.Z)-(z.Y-q.Y)*(x.Z-q.Z))+(z.X-q.X)*((x.Y-q.Y)*(y.Z-q.Z)-(y.Y-q.Y)*(x.Z-q.Z)))/(e*e*e);
 minimum=Math.Min(minimum,det);Check(det>.05,"Slim folds at "+p.X+","+p.Y+","+p.Z+" determinant "+det);
 }
 foreach(var p in new[]{new Point(.12,.535,-.06),new Point(.10,.40,0),new Point(.085,.23,0)}){
 var a=Shape.ApplyBody(p,BodyType.Curvy);var b=Shape.ApplyBody(p,BodyType.Slim);Check(b.X<a.X,"Slim must narrow hip/thigh/calf contour");}
 foreach(var p in new[]{new Point(.16,.81,-.0267),new Point(.10,.77,-.06)}){
 var old=ShapePublished.ApplyBody(p,BodyType.Slim);var q=Shape.ApplyBody(p,BodyType.Slim);Check(q.X<old.X,"Shoulder/arm contour not narrower");}
 var palm=new Point(.31474721,.50590413,-.00120369);
 Check(Dist(Shape.ApplyBody(palm,BodyType.Slim),ShapePublished.ApplyBody(palm,BodyType.Slim))==0,"Hand/grip changed");
 Console.WriteLine("PASS Slim and Curvy preservation: "+checks+" checks; minimum Jacobian="+minimum);return 0;}
}
