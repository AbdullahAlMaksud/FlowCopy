using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
class IconBuilder {
 static void Main(){
  var file=new BinaryWriter(File.Create("FlowCopy.ico"));
  file.Write((short)0);file.Write((short)1);file.Write((short)1);
  file.Write(0);file.Write((short)1);file.Write((short)32);
  using(var b=new Bitmap(256,256))using(var g=Graphics.FromImage(b)){
   g.SmoothingMode=SmoothingMode.AntiAlias;
   var shape=new GraphicsPath();
   shape.AddArc(8,8,112,112,180,90);shape.AddArc(136,8,112,112,270,90);
   shape.AddArc(136,136,112,112,0,90);shape.AddArc(8,136,112,112,90,90);shape.CloseFigure();
   g.FillPath(new LinearGradientBrush(new Point(24,0),new Point(210,256),Color.FromArgb(8,170,143),Color.FromArgb(0,92,93)),shape);
   var pen=new Pen(Color.White,21);pen.StartCap=pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
   foreach(int x in new[]{65,132})g.DrawLines(pen,new[]{new Point(x,73),new Point(x+55,128),new Point(x,183)});
   var bytes=new MemoryStream();b.Save(bytes,System.Drawing.Imaging.ImageFormat.Png);
   file.Write((int)bytes.Length);file.Write(22);file.Write(bytes.ToArray());
  }file.Close();
 }
}
