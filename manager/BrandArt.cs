using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Collections.Generic;

internal static class BrandArt {
 static readonly Color Ink=Color.FromArgb(30,50,73);
 static Bitmap Render(int size) {
  var bitmap=new Bitmap(size,size,PixelFormat.Format32bppArgb);
  using(var g=Graphics.FromImage(bitmap)){
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.ScaleTransform(size/256f,size/256f);
   g.Clear(Color.Transparent);
   PointF[] tile={new PointF(28,18),new PointF(222,14),new PointF(241,33),new PointF(238,222),new PointF(219,241),new PointF(26,237),new PointF(14,220),new PointF(16,35)};
   using(var shadow=new SolidBrush(Color.FromArgb(85,Ink))) {g.TranslateTransform(3,5);g.FillPolygon(shadow,tile);g.TranslateTransform(-3,-5);}
   using(var b=new SolidBrush(Color.FromArgb(83,147,206)))g.FillPolygon(b,tile);
   using(var p=new Pen(Ink,8){LineJoin=LineJoin.Round})g.DrawPolygon(p,tile);
   PointF[] inside={new PointF(37,32),new PointF(215,29),new PointF(226,40),new PointF(223,212),new PointF(211,225),new PointF(37,222),new PointF(29,211),new PointF(31,43)};
   using(var b=new SolidBrush(Color.FromArgb(225,243,250)))g.FillPolygon(b,inside);
   using(var p=new Pen(Ink,3.2f){LineJoin=LineJoin.Round})g.DrawPolygon(p,inside);
   PointF[] arrow={new PointF(-57,-51),new PointF(-22,-76),new PointF(24,-76),new PointF(24,-91),new PointF(66,-57),new PointF(24,-25),new PointF(24,-41),new PointF(-9,-41),new PointF(-38,-24)};
   Color[] colors={Color.FromArgb(112,202,161),Color.FromArgb(65,163,125),Color.FromArgb(142,218,181)};
   g.TranslateTransform(128,128);
   for(int i=0;i<3;i++){
    using(var b=new SolidBrush(colors[i]))g.FillPolygon(b,arrow);
    using(var p=new Pen(Ink,5){LineJoin=LineJoin.Round})g.DrawPolygon(p,arrow);
    using(var p=new Pen(Color.FromArgb(225,249,230),3){StartCap=LineCap.Round,EndCap=LineCap.Round})g.DrawLine(p,-43,-53,-20,-68);
    g.RotateTransform(120);
   }
  }
  return bitmap;
 }
 static int Main(string[] args){
  if(args.Length!=1)return 2;
  Directory.CreateDirectory(args[0]);int[] sizes={16,24,32,48,64,128,256};
  var payloads=new List<byte[]>();
  foreach(int size in sizes)using(var b=Render(size))using(var ms=new MemoryStream()){
   b.Save(ms,ImageFormat.Png);payloads.Add(ms.ToArray());
   if(size==256)b.Save(Path.Combine(args[0],"launcher-icon.png"),ImageFormat.Png);
  }
  using(var w=new BinaryWriter(File.Create(Path.Combine(args[0],"launcher.ico")))){
   w.Write((ushort)0);w.Write((ushort)1);w.Write((ushort)sizes.Length);
   int offset=6+16*sizes.Length;
   for(int i=0;i<sizes.Length;i++){byte n=(byte)(sizes[i]==256?0:sizes[i]);w.Write(n);w.Write(n);w.Write((byte)0);w.Write((byte)0);w.Write((ushort)1);w.Write((ushort)32);w.Write(payloads[i].Length);w.Write(offset);offset+=payloads[i].Length;}
   foreach(var bytes in payloads)w.Write(bytes);
  }
  return 0;
 }
}