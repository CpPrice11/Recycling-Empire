using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;

// Original, deterministic comic-style UI art, authored for Recycling Empire.
// No stock game image is copied or included in the mod.
internal static class GenerateHud {
 static readonly Color Ink=Color.FromArgb(26,43,66);
 static readonly Color Paper=Color.FromArgb(255,249,227);
 static readonly Color Cream=Color.FromArgb(255,255,246);
 static readonly Color White=Color.FromArgb(255,255,255);
 static readonly Color[] Accents={
  Color.FromArgb(255,198,64),Color.FromArgb(86,173,231),Color.FromArgb(112,203,133),
  Color.FromArgb(238,142,70),Color.FromArgb(238,112,112),Color.FromArgb(124,202,196),Color.FromArgb(177,143,224)};
 static readonly string[] MarkNames={"zone","cache","elite","event","card","player","drone"};
 static readonly Color[] MarkColors={Color.FromArgb(70,175,118),Color.FromArgb(255,202,75),Color.FromArgb(237,91,97),Color.FromArgb(170,119,218),Color.FromArgb(68,153,234),Cream,Color.FromArgb(66,205,195)};
 static PointF[] P(params float[] xy){var p=new PointF[xy.Length/2];for(int i=0;i<p.Length;i++)p[i]=new PointF(xy[i*2],xy[i*2+1]);return p;}
 static Color Tint(Color c,int mix){return Color.FromArgb((c.R*mix+255*(100-mix))/100,(c.G*mix+255*(100-mix))/100,(c.B*mix+255*(100-mix))/100);}
 static void Poly(Graphics g,Color fill,float stroke,params float[] points){
  var p=P(points);using(var b=new SolidBrush(fill))g.FillPolygon(b,p);
  if(stroke>0)using(var pen=new Pen(Ink,stroke)){pen.LineJoin=LineJoin.Round;g.DrawPolygon(pen,p);}
 }
 static void Line(Graphics g,Color c,float w,params float[] points){using(var pen=new Pen(c,w)){pen.LineJoin=LineJoin.Round;pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;g.DrawLines(pen,P(points));}}
 static void Ellipse(Graphics g,Color c,float stroke,float x,float y,float w,float h){
  using(var b=new SolidBrush(c))g.FillEllipse(b,x,y,w,h);
  if(stroke>0)using(var p=new Pen(Ink,stroke))g.DrawEllipse(p,x,y,w,h);
 }
 static void Rect(Graphics g,Color c,float x,float y,float w,float h){using(var b=new SolidBrush(c))g.FillRectangle(b,x,y,w,h);}
 static Bitmap Draw(int w,int h,Action<Graphics> render){
  Bitmap b=new Bitmap(w*3,h*3,PixelFormat.Format32bppArgb);
  using(var g=Graphics.FromImage(b)){g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.ScaleTransform(3,3);render(g);}return b;
 }
 static float[] Star(float cx,float cy,float ro,float ri,int n){var p=new float[n*4];for(int i=0;i<n*2;i++){double a=-Math.PI/2+i*Math.PI/n;float r=i%2==0?ro:ri;p[i*2]=cx+(float)Math.Cos(a)*r;p[i*2+1]=cy+(float)Math.Sin(a)*r;}return p;}
 static void Icon(Graphics g,int i){
  // Glyphs: XP star, tied bag, coin stack, clipboard, bolt, helper robot,
  // and a pair of collectible cards. Drawn as readable silhouettes.
  if(i==0){Poly(g,Paper,1.35f,Star(15.5f,12.4f,8.6f,4.15f,5));Line(g,White,1.05f,14,7,15.5f,5.3f,17,8.2f);}
  if(i==1){Poly(g,Cream,1.3f,12,4.2f,19,4.5f,17.4f,8,22,12,22.5f,19,18,21.4f,9,21,7,17,8.6f,11.7f,13,8);Line(g,Ink,1.3f,11.5f,8,18.3f,8.4f);Line(g,Ink,1,13,12,12,16);}
  if(i==2){Ellipse(g,Tint(Accents[i],35),1.15f,7.5f,13,15.5f,7.2f);Ellipse(g,Cream,1.15f,7.5f,10,15.5f,7.2f);Ellipse(g,Paper,1.15f,7.5f,6.3f,15.5f,7.2f);Line(g,Ink,1.15f,15,8.3f,15,10.9f);}
  if(i==3){Poly(g,Cream,1.15f,9,5,22,5.8f,22,21.1f,8.7f,20.5f);Poly(g,Paper,1,12,3.4f,19,3.4f,19,7,12,7);Line(g,Ink,1,12,12,18.5f,12);Line(g,Ink,1,12,15.5f,18,15.5f);Line(g,Ink,1,12,18,15,18);}
  if(i==4){Poly(g,Cream,1.2f,16,3.3f,8.2f,14.3f,14,14.3f,11.3f,22,23,10.2f,16.6f,10.3f);Line(g,White,1,15.6f,6.1f,12,11);}
  if(i==5){Poly(g,Cream,1.15f,8.2f,8.8f,22.8f,8.5f,23.2f,18.9f,19.8f,21.1f,10.5f,20.9f,8,18);Line(g,Ink,1.15f,15.5f,8,15.3f,4.8f);Ellipse(g,Paper,1,13.9f,3,2.9f,2.9f);Ellipse(g,Ink,0,11.3f,12,2.7f,2.7f);Ellipse(g,Ink,0,17.1f,12,2.7f,2.7f);Line(g,Ink,1,12.3f,17.3f,18.5f,17.3f);}
  if(i==6){Poly(g,Cream,1.15f,8,7.8f,19.3f,4.5f,23.2f,18.1f,12,21.4f);Poly(g,Paper,1.15f,7.5f,5,19.3f,6.8f,17.7f,21.2f,6,19.2f);Poly(g,Accents[i],1,Star(12.5f,12.4f,3.7f,1.9f,4));}
 }
 static Bitmap BeerIcon(){return Draw(44,44,g=>{
  Poly(g,Tint(Accents[0],30),1.7f,5,2,39,2,42,8,40,38,36,42,5,41,2,35,2,9);
  Line(g,White,1.3f,6,6,37,5);
  Poly(g,Cream,1.6f,27,14,34,14,37,18,36,25,31,28,26,28,26,24,31,23,32,19,27,19);
  Poly(g,Color.FromArgb(251,189,62),1.6f,11,13,29,13,27,35,13,35);
  Poly(g,White,1.2f,10,14,10,9,14,7,19,9,23,7,29,9,30,14,27,16,23,14,19,17,15,14);
  Line(g,Color.FromArgb(255,238,143),2,15,20,16,30);Line(g,Color.FromArgb(255,238,143),2,23,20,22,30);
 });}
 static Bitmap SkillIcon(int i){return Draw(44,44,g=>{
  Color a=i<5?Color.FromArgb(112,203,157):Color.FromArgb(255,194,95);
  Poly(g,Tint(a,32),1.7f,5,2,39,2,42,8,40,38,36,42,5,41,2,35,2,9);
  Line(g,White,1.3f,6,6,37,5);
  g.TranslateTransform(4,5);g.ScaleTransform(1.15f,1.15f);
  if(i==0)Icon(g,1);
  else if(i==1)Icon(g,4);
  else if(i==2){Ellipse(g,Paper,1.4f,6,7,20,20);Line(g,Ink,1.5f,16,7,16,3,20,3);Line(g,Ink,1.4f,16,12,16,17,22,17);}
  else if(i==3)Icon(g,0);
  else if(i==4){Ellipse(g,Paper,1.4f,4,9,14,14);Ellipse(g,Accents[2],1.4f,15,5,14,14);Line(g,Ink,1.6f,12,17,20,12);}
  else if(i==5)Icon(g,2);
  else if(i==6){Ellipse(g,Paper,1.5f,5,5,23,23);Line(g,Ink,2,11,21,20,12,20,17);Line(g,Ink,2,20,12,15,12);}
  else if(i==7)Icon(g,6);
  else if(i==8){Poly(g,Paper,1.3f,5,6,28,6,28,26,5,26);Rect(g,a,9,19,4,4);Rect(g,a,15,15,4,8);Rect(g,a,21,11,4,12);Line(g,Ink,1.2f,9,16,17,11,25,8);}
  else {Icon(g,6);Poly(g,White,1.1f,Star(24,5,6,2.4f,4));}
 });}
 static Bitmap Row(int i){return Draw(200,26,g=>{
  Color a=Accents[i],pale=Tint(a,13);
  Poly(g,Color.FromArgb(85,27,45,68),0,4,4,195,4.3f,199,9,197.4f,24.8f,6,25.9f,1.3f,20.2f);
  Poly(g,pale,1.5f,4,2.3f,194,1.6f,198.1f,5.7f,196.8f,22.6f,7.3f,24,1.8f,19.1f,2.2f,6.6f);
  Poly(g,a,1.35f,4.4f,2.5f,28.8f,2.2f,31,5.4f,29.5f,22.7f,7.3f,23.9f,1.8f,19.1f,2.2f,6.6f);
  Line(g,Tint(a,40),1.3f,6.2f,5,26.8f,4.7f);Line(g,White,.9f,33,4.4f,190.8f,3.8f);
  Line(g,Tint(a,42),1.05f,34,22,191,21.1f);
  Icon(g,i);
 });}
 static Bitmap Map(){return Draw(156,156,g=>{
  Poly(g,Color.FromArgb(100,27,45,68),0,4,5,152,5,155,12,153,153,7,155,1,148);
  Poly(g,Color.FromArgb(159,206,241),1.8f,4,2,150,3.4f,154,9,152,149,7,153,1.8f,146,2,9);
  Poly(g,Color.FromArgb(225,241,246),1.1f,8,9,146,7.5f,148,143,8,146);
  for(int z=19;z<147;z+=19){Line(g,Color.FromArgb(179,214,225),.6f,10,z,146,z-1);Line(g,Color.FromArgb(179,214,225),.6f,z,10,z+1,145);}
  Line(g,Color.FromArgb(124,170,196),1,78,10,78,145);Line(g,Color.FromArgb(124,170,196),1,9,78,147,78);
  Line(g,White,1.35f,8,5,145,6);Line(g,White,1,5,11,4.5f,140);
 });}
 static Bitmap Mark(int i){return Draw(16,16,g=>{
  Color c=MarkColors[i];
  if(i==1||i==2)Poly(g,c,1.35f,Star(8,8,6.75f,3.35f,i==1?5:4));
  else if(i==4)Poly(g,c,1.35f,8,2,13.5f,7.8f,8,14,2.5f,8.1f);
  else if(i==5){Ellipse(g,Cream,1.6f,2,2,12,12);Ellipse(g,Ink,0,6,6,4,4);}
  else if(i==6){Poly(g,c,1.25f,2,8,8,2,14,8,8,14);Line(g,Cream,1.2f,5,8,11,8);}
  else {Ellipse(g,c,1.35f,2,2,12,12);Ellipse(g,Tint(c,40),0,5,4.5f,3,2);}
 });}
 static Bitmap Album(){return Draw(390,42,g=>{
  Poly(g,Color.FromArgb(88,27,45,68),0,5,5,385,5,389,10,387,40,6,41,1,35);
  Poly(g,Paper,1.65f,4,2,385,1.4f,388,5.7f,386.9f,38.6f,5.2f,40,1.8f,34,1.8f,7);
  Poly(g,Color.FromArgb(109,179,220),1.15f,3,3,11,3,10,39,5,39,2,33);
  Line(g,White,1.1f,15,4.7f,381.4f,4.2f);Line(g,Color.FromArgb(185,177,143),.9f,15,37.3f,382,36.7f);
 });}
 static Bitmap Button(bool on){return Draw(150,28,g=>{
  Color c=on?Color.FromArgb(115,203,164):Color.FromArgb(219,232,240);
  Poly(g,c,1.5f,3,2,146.4f,1.4f,149,5.7f,147.3f,24.6f,5,26.8f,1.7f,21,1.8f,6);
  Line(g,White,1.1f,6,4.8f,143,4.2f);
  Line(g,Tint(c,45),1,6,23.7f,143,22.8f);
 });}
 // Purpose-built comic paper panel and button art for the menu strip. The
 // asymmetrical folded corners and painted highlights are new drawings.
 static Bitmap MenuPanel(){return Draw(540,90,g=>{
  Poly(g,Color.FromArgb(105,24,44,79),0,5,7,533,5,539,12,537,86,12,89,2,81);
  Poly(g,Color.FromArgb(161,199,240),2.1f,4,3,530,2,536,7,535,82,529,87,8,87,2,80,2,8);
  Poly(g,Color.FromArgb(124,169,220),0,5,73,534,71,534,82,529,85,8,85,4,80);
  Line(g,White,1.55f,8,7,528,6,532,10,531,80,527,83,9,83);
  Line(g,Color.FromArgb(87,141,199),1,8,46,531,45);
  Poly(g,Color.FromArgb(218,237,255),1.05f,523,3.5f,535,7,535,16,524,14);
  Line(g,Color.FromArgb(99,153,211),.8f,525,5,525,13,534,15);
 });}
 // Four new original comic-sticker sprites, no game texture copied.
 // The paper card, offset shadow, folded corner and simple pictograms match
 // the visual language of our illustrated HUD without cloning the native UI.
 static Bitmap Notice(int kind){return Draw(440,82,g=>{
  Color accent=kind==0?Color.FromArgb(103,178,230):kind==1?Color.FromArgb(113,205,149):Color.FromArgb(245,151,104);
  Poly(g,Color.FromArgb(100,27,45,68),0,7,7,431,5,439,14,436,77,9,81,2,70);
  Poly(g,Paper,2,5,4,431,2.5f,437,9,434.5f,75,9,79,2.5f,68,3,11);
  Poly(g,Tint(accent,65),1.45f,5,4.2f,78,3.6f,78.6f,76.5f,9,78,3.2f,67,3.8f,12);
  Poly(g,accent,1.25f,79,4,431,3,435.8f,9,434.8f,32,79,33);
  Line(g,White,1.45f,84,7,426,6);
  Line(g,Tint(accent,34),1.25f,84,30,430,29);
  Line(g,Color.FromArgb(191,180,150),1,86,72,429,71.2f);
  // Hand-drawn sticker with a different pictogram for each status.
  Ellipse(g,Cream,1.6f,15.8f,15.5f,48,48);
  if(kind==0){
   Poly(g,accent,1.4f,27,24,43,22,49,43,33,46);
   Poly(g,Paper,1.35f,31,23,48.5f,25,46,48.5f,28,46);
   Line(g,Ink,1.4f,34,30,43,31);Line(g,Ink,1.4f,33,34,42,35);
   Line(g,Ink,2.3f,24,49,39,54,51,49);Line(g,Ink,2.3f,45,45,51,49,48,55);
  }else if(kind==1){
   Poly(g,accent,1.3f,Star(40,39,18,13,7));
   Line(g,Ink,4.2f,30,39,37,46,50,32);Line(g,White,1.05f,30,37,37,44,49,31);
  }else{
   Poly(g,Color.FromArgb(255,205,105),1.6f,40,22,57,52,23,52);
   Line(g,Ink,3.1f,40,31,40,42);Ellipse(g,Ink,0,38.4f,45.3f,3.3f,3.3f);
  }
  Poly(g,Color.FromArgb(255,255,245),1,424,3,436,9,435,17,424,14);
  Line(g,Color.FromArgb(166,151,121),.75f,425,4.5f,425,13,434,16);
 });}
 static Bitmap NoticeStrip(){return Draw(422,30,g=>{
  Poly(g,Color.FromArgb(86,26,43,66),0,5,4,417,3,421,9,419,28.8f,6,30,1,23);
  Poly(g,Paper,1.45f,4,2,416,1.5f,420,5.6f,418.7f,26,6,28,1.7f,22,2,6);
  Poly(g,Color.FromArgb(123,190,224),1.05f,4,2.5f,29,2,29.4f,27,6,27.6f,2,21,2.5f,6);
  Poly(g,Cream,1.05f,10,6,22,6.5f,22,23,10,22.5f);
  Poly(g,Paper,.9f,13,4.5f,19,4.5f,19,8,13,8);Line(g,Ink,.9f,13,12,19,12);Line(g,Ink,.9f,13,16,19,16);Line(g,Ink,.9f,13,20,17,20);
  Line(g,White,1,34,4.8f,412,4.2f);Line(g,Color.FromArgb(189,177,148),.8f,34,24,413,23.5f);
 });}
 static Bitmap MenuButton(bool active){return Draw(168,34,g=>{
  Color c=active?Color.FromArgb(49,141,92):Color.FromArgb(61,103,172);
  Poly(g,Color.FromArgb(90,25,40,65),0,4,4,164,3,168,8,165,32,7,33,1,27);
  Poly(g,c,1.6f,3,2,163,1.5f,167,5.5f,165.4f,29,5,31.5f,1.4f,26,1.8f,6);
  Poly(g,Color.FromArgb(active?37:42,active?112:76,active?76:134),0,3,24,165.5f,23,165,29,5,30.7f,2,26);
  Line(g,Color.FromArgb(237,248,255),1.3f,6,5.1f,160.5f,4.3f);
  Line(g,Tint(c,55),1.05f,6,28,161,27.2f);
 });} static void Save(Bitmap b,string folder,string name){using(b)b.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);}
 static Font F(float size,bool bold=true){return new Font("Comic Sans MS",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
 static void Label(Graphics g,string text,RectangleF r,float px,StringAlignment align,Color? color=null){
  using(var b=new SolidBrush(color??Ink))using(var fmt=new StringFormat()){
   fmt.Alignment=align;fmt.LineAlignment=StringAlignment.Center;fmt.FormatFlags=StringFormatFlags.NoWrap;fmt.Trimming=StringTrimming.EllipsisCharacter;
   Font f=F(px);try{while(px>13&&g.MeasureString(text,f,2000,fmt).Width>r.Width){f.Dispose();f=F(--px);}g.DrawString(text,f,b,r,fmt);}finally{f.Dispose();}
  }
 }
 static void Preview(string folder){
  using(var b=new Bitmap(840,970,PixelFormat.Format32bppArgb))using(var g=Graphics.FromImage(b)){
   g.Clear(Color.FromArgb(206,232,244));g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
   string[] names={"РІВЕНЬ","МІШОК","ДОХІД","ЕЛЕКТРОНІКА","СЕРІЯ","АВТОМАТИКА","ПОВТОРИ"};
   string[] vals={"24  •  23 ОН","49/180 • 27%","$120/хв","9/15","×48","3/8","7/12"};
   float[] progress={.72f,.27f,-1,.6f,-1,.375f,.58f};
   for(int i=0;i<7;i++){
    float x=32,y=20+i*77;using(var row=Row(i))g.DrawImage(row,x,y,600,78);
    Label(g,names[i],new RectangleF(x+99,y+3,226,59),30,StringAlignment.Near);
    Label(g,vals[i],new RectangleF(x+327,y+3,252,59),31,StringAlignment.Far);
    if(progress[i]>=0){Rect(g,Color.FromArgb(175,181,177),x+102,y+59,477,6);Rect(g,Accents[i],x+102,y+59,477*progress[i],6);}
   }
   using(var map=Map())g.DrawImage(map,32,566,342,342);
   for(int i=0;i<7;i++)using(var mark=Mark(i))g.DrawImage(mark,110+(i%3)*63,630+(i/3)*70,30,30);
   using(var album=Album())g.DrawImage(album,400,566,408,105);
   Label(g,"ОФОРМЛЕННЯ",new RectangleF(421,572,180,35),18,StringAlignment.Near);
   using(var on=Button(true))g.DrawImage(on,600,575,92,32);
   using(var off=Button(false))g.DrawImage(off,695,575,100,32);
   Label(g,"Original ✓",new RectangleF(600,575,92,32),14,StringAlignment.Center);
   Label(g,"Blue",new RectangleF(695,575,100,32),14,StringAlignment.Center);
   Label(g,"Вигляд карток і статуеток",new RectangleF(421,617,378,37),18,StringAlignment.Near);
   b.Save(Path.Combine(folder,"preview.png"),ImageFormat.Png);
  }
 }
 static void MenuPreview(string folder){
  using(var b=new Bitmap(1440,292,PixelFormat.Format32bppArgb))using(var g=Graphics.FromImage(b)){
   g.Clear(Color.FromArgb(222,235,247));g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
   var panel=new RectangleF(20,20,1400,252);
   using(var art=MenuPanel())g.DrawImage(art,panel);
   float x=panel.X+panel.Width*.025f,y=panel.Y+panel.Height*.06f,w=panel.Width*.95f,h=panel.Height*.875f;
   RectangleF R(float l,float bottom,float right,float top)=>new RectangleF(x+l*w,y+(1-top)*h,(right-l)*w,(top-bottom)*h);
   void ButtonAt(float l,float bottom,float right,float top,string caption,bool active,float px){
    var r=R(l,bottom,right,top);using(var art=MenuButton(active))g.DrawImage(art,r);
    Label(g,caption,r,px,StringAlignment.Center,White);
   }
   Label(g,"RECYCLING EMPIRE",R(.012f,.70f,.66f,.985f),33,StringAlignment.Near);
   Label(g,"АКТИВНО  •  ORIGINAL  •  ОКРЕМІ СЛОТИ",R(.014f,.51f,.66f,.70f),22,StringAlignment.Near);
   ButtonAt(.69f,.55f,.988f,.97f,"АКТИВНО • ВИЙТИ",true,28);
   string[] heads={"ЗІ СТАРОГО ЗБЕРЕЖЕННЯ","У СЛОТ МОДУ","ЯКІ КАРТКИ ПЕРЕНЕСТИ","ІМПОРТ ПРОГРЕСУ"};
   string[] values={"Original 1","Слот 1","Original + Blue ✓","КОПІЮВАТИ"};
   float[] l={.012f,.279f,.469f,.729f},rgt={.27f,.46f,.72f,.988f};
   for(int i=0;i<4;i++){
    Label(g,heads[i],R(l[i],.37f,rgt[i],.51f),15,StringAlignment.Center);
    ButtonAt(l[i],.16f,rgt[i],.36f,values[i],false,21);
   }
   Label(g,"Щоб скопіювати старий прогрес, спочатку вийдіть із режиму.",R(.014f,.015f,.98f,.145f),16,StringAlignment.Near);
   b.Save(Path.Combine(folder,"menu-preview.png"),ImageFormat.Png);
  }
 }
 static void NoticePreview(string folder){
  using(var b=new Bitmap(880,600,PixelFormat.Format32bppArgb))using(var g=Graphics.FromImage(b)){
   g.Clear(Color.FromArgb(206,232,244));g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
   string[] heads={"ПЕРЕМИКАННЯ DLC  •  BLUE","ВИДАННЯ ЗМІНЕНО","ПЕРЕМИКАННЯ ЗУПИНЕНО"};
   string[] body={"Зберігаємо поточний слот…","Активне Blue  •  слот 1","Не вдалося підтвердити збереження."};
   for(int i=0;i<3;i++){
    float x=42,y=24+156*i,w=796,h=148;
    using(var a=Notice(i))g.DrawImage(a,x,y,w,h);
    Label(g,heads[i],new RectangleF(x+w*.195f,y+h*.055f,w*.755f,h*.31f),28,StringAlignment.Near);
    Label(g,body[i],new RectangleF(x+w*.195f,y+h*.405f,w*.765f,h*.40f),26,StringAlignment.Near);
    if(i==0)for(int d=0;d<5;d++)Rect(g,d<2?Accents[1]:Color.FromArgb(196,206,201),x+w*.195f+d*42,y+h*.83f,37,6);
   }
   using(var a=NoticeStrip())g.DrawImage(a,42,505,796,77);
   Label(g,"Контракт виконано  •  +$120",new RectangleF(112,510,710,65),26,StringAlignment.Near);
   b.Save(Path.Combine(folder,"notice-preview.png"),ImageFormat.Png);
  }
 }
 // Illustrated field notebook: original navy cover, blue spine and paper page.
 static Bitmap TabletBody(){return Draw(850,650,g=>{
  Poly(g,Color.FromArgb(100,27,45,68),0,9,8,840,9,848,22,845,639,833,649,10,648,2,636,2,18);
  Poly(g,Color.FromArgb(74,130,195),3,4,5,837,3,846,14,844,635,834,645,10,646,3,633,3,15);
  Poly(g,Color.FromArgb(155,204,235),2,10,11,182,9,185,634,12,638,9,628);
  Poly(g,Paper,2.1f,191,68,833,67,839,76,837,631,829,638,191,637,186,628,186,77);
  Poly(g,Color.FromArgb(208,233,246),2,13,12,836,10,838,58,828,64,17,64,10,56);
  Line(g,White,2,17,16,831,14);Line(g,Color.FromArgb(128,169,204),1.4f,20,59,825,58);
  Line(g,Color.FromArgb(190,181,148),1,195,632,827,631);
  Line(g,Color.FromArgb(215,239,251),1.7f,16,75,16,626,176,630);
  for(int i=0;i<3;i++){float x=433+i*145;Line(g,Color.FromArgb(144,184,211),1.2f,x,19,x,51);}
  for(int i=0;i<4;i++){float y=115+i*136;Ellipse(g,Color.FromArgb(89,143,199),1.4f,176,y,19,9);Line(g,White,.9f,179,y+2,190,y+2);}
 });}
 static Bitmap TabletSection(){return Draw(312,150,g=>{
  Poly(g,Color.FromArgb(49,27,45,68),0,5,6,307,7,311,13,308,146,9,149,2,142);
  Poly(g,Cream,1.5f,4,3,306,2,310,8,308,142,302,147,6,146,2,139,2,8);
  Poly(g,Color.FromArgb(213,235,247),0,5,4,305,3,308,8,307,31,4,32);
  Line(g,Color.FromArgb(161,196,221),1,5,32,306,31);
  Line(g,White,1,8,6,302,5);
  Line(g,Color.FromArgb(195,184,152),.9f,8,142,300,143);
 });}
 // Purpose-sized shapes keep corners, header bands and outline weights consistent.
 static readonly int[] PanelWidths={636,366,261,636,636,636,237,612};
 static readonly int[] PanelHeights={49,382,382,53,76,132,76,36};
 static Bitmap PagePanel(int kind){
  int w=PanelWidths[kind-2],h=PanelHeights[kind-2];bool mastery=kind>=8;
  int band=kind==3||kind==4?30:kind==7?32:0;
  if(mastery)return Draw(w,h,g=>{
   Poly(g,Color.FromArgb(255,239,184),1.2f,4,1.8f,w-5,2,w-2,5,w-3,h-4,w-8,h-2,5,h-2,2,h-6,2,5);
   Line(g,Color.FromArgb(255,252,225),1.2f,8,5,w-9,5);
  });
  return Draw(w,h,g=>{
   Poly(g,Color.FromArgb(55,27,45,68),0,5,5,w-3,5,w-1,10,w-2,h-1,8,h-1,2,h-7);
   Poly(g,Cream,1.5f,5,2,w-6,2,w-2,7,w-3,h-5,w-8,h-3,6,h-3,2,h-8,2,7);
   if(band>0){Poly(g,Color.FromArgb(213,235,247),0,6,4,w-7,4,w-5,8,w-5,band,5,band);Line(g,Color.FromArgb(161,196,221),1,6,band,w-6,band);}
   Line(g,White,1.1f,9,5,w-9,5);
  });
 }
 static Bitmap SkillNodeArt(int state){return Draw(166,76,g=>{
  bool selected=state>=3,max=state==2||state==4,locked=state==1||state==5;
  Color c=max?Color.FromArgb(255,231,162):locked?Color.FromArgb(224,230,231):selected?Color.FromArgb(143,211,175):Color.FromArgb(193,232,207);
  Poly(g,Color.FromArgb(65,27,45,68),0,5,5,161,5,165,11,162,75,6,75,1,69);
  Poly(g,c,selected?2.4f:1.6f,5,2,160,2,164,7,162,69,156,73,5,73,2,68,2,8);
  Line(g,White,1.25f,9,6,157,6);
  if(selected)Line(g,Color.FromArgb(34,63,103),3,7,11,7,52);
 });}
 static Bitmap TabletHintArt(){return Draw(158,38,g=>{
  // An original lightweight prompt: subdued translucent label and a separate keycap.
  Poly(g,Color.FromArgb(156,41,65,97),0,41,4,153,3,157,8,155,33,43,35,39,30,39,8);
  Line(g,Color.FromArgb(145,240,250,255),1.0f,44,5,151,4,155,8,154,32,44,34,40,30,40,8,44,5);
  Poly(g,Color.FromArgb(117,93,118,147),0,5,1.5f,33,1.5f,36,5,36,33,33,36,5,36,1.6f,33,1.6f,5);
  Line(g,Color.FromArgb(240,255,255,255),1.35f,5,1.5f,33,1.5f,36,5,36,33,33,36,5,36,1.6f,33,1.6f,5,5,1.5f);
 });}
 static void TabletPreview(string folder){
  using(var b=new Bitmap(1275,975,PixelFormat.Format32bppArgb))using(var g=Graphics.FromImage(b)){
   g.Clear(Color.FromArgb(206,232,244));g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;g.ScaleTransform(1.5f,1.5f);
   void Art(Bitmap art,float x,float y,float w,float h){using(art)g.DrawImage(art,x,y,w,h);}
   void T(float x,float y,float w,float h,string t,int size){Label(g,t,new RectangleF(x,y,w,h),size,StringAlignment.Near);}
   void B(float x,float y,float w,string t,bool on=false){Art(Button(on),x,y,w,32);Label(g,t,new RectangleF(x,y,w,32),14,StringAlignment.Center);}
   void Bar(float x,float y,float w,float h,float f){Rect(g,Color.FromArgb(183,204,204),x,y,w,h);Rect(g,Color.FromArgb(59,166,109),x,y,w*f,h);}
   void Pn(float x,float y,float w,float h){Art(TabletSection(),x,y,w,h);}
   Art(TabletBody(),0,0,850,650);
   T(23,14,235,21,"RECYCLING EMPIRE",19);T(23,35,235,20,"Версія 0.5.26 • Слот 1",11);
   T(283,14,148,17,"Гроші",11);T(283,32,148,23,"89 194 $",17);T(444,14,135,17,"Картки",11);T(444,32,135,23,"64 / 68",17);T(589,14,148,17,"Очки навичок",11);T(589,32,147,23,"245",17);B(759,14,72,"T ×");
   string[] pages={"Огляд","Навички","Поліпшення"};
   for(int i=0;i<pages.Length;i++)B(14,76+36*i,166,pages[i],i==0);T(17,196,158,24,"Інтерфейс",11);B(14,224,166,"HUD: увімк.",true);
   Pn(196,76,312,125);T(210,79,285,19,"ПРОГРЕС • Імперія",12);T(210,102,285,25,"Рівень 2 475",19);Bar(211,133,281,9,368f/500);T(210,145,285,22,"Досвід: 368 / 500",13);T(210,169,285,23,"Рівень 2480: +2 додаткові ОН",11);
   Pn(520,76,312,125);T(534,79,285,19,"ЦІЛЬ • 1 000 000 $",12);T(534,102,285,25,"89 194 $",19);Bar(535,133,281,9,89194f/1000000);T(534,145,285,22,"Залишилося: 910 806 $",13);T(534,169,285,23,"За останню хвилину гри: 4 536 $",11);
   Pn(196,211,312,125);T(210,216,285,19,"ЗБІР",13);T(210,242,285,27,"13 128 предметів",19);T(210,271,286,22,"Серія ×0 • рекорд 100",13);T(210,301,285,25,"Мішок 49 / 180 • 27%",13);
   Pn(520,211,312,125);T(534,216,285,19,"КОЛЕКЦІЯ",13);T(534,242,285,25,"Картки 64 / 68 • фольга 34",15);Bar(535,272,281,9,64f/68);T(534,297,285,27,"94,1% • Original + Blue",12);
   Pn(196,346,636,133);T(210,351,590,22,"АКТИВНІ БОНУСИ • 18 / 100",15);T(210,378,310,23,"Мішок: +20 місць",13);T(210,402,310,23,"Енерговитрати: −22%",13);T(210,426,310,23,"Вікно серії: 10 с",13);T(520,378,295,23,"Виручка: +70%",13);T(520,402,295,23,"Ручний збір: +0 XP",13);T(210,449,395,23,"Пиво: +32% XP • 22 с",12);B(634,436,184,"Навички →");
   Pn(196,489,636,91);T(210,494,594,19,"СТАТИСТИКА СЕСІЙ",12);T(210,516,590,23,"Зароблено з версії 0.5.17: 4 536 $",15);T(210,545,400,25,"Збережено 12:23:21 • Профіль v7",12);B(634,541,184,"Оновити дані");
   b.Save(Path.Combine(folder,"tablet-preview.png"),ImageFormat.Png);
  }
 }
 static void SkillsPreview(string folder){
  using(var b=new Bitmap(1275,975,PixelFormat.Format32bppArgb))using(var g=Graphics.FromImage(b)){
   g.Clear(Color.FromArgb(206,232,244));g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;g.ScaleTransform(1.5f,1.5f);
   void Art(Bitmap art,float x,float y,float w,float h){using(art)g.DrawImage(art,x,y,w,h);}
   void T(float x,float y,float w,float h,string t,int px){Label(g,t,new RectangleF(x,y,w,h),px,StringAlignment.Near);}
   void B(float x,float y,float w,string t,bool on=false){Art(Button(on),x,y,w,32);Label(g,t,new RectangleF(x,y,w,32),14,StringAlignment.Center);}
   void Pn(float x,float y,float w,float h,int kind){Art(PagePanel(kind),x,y,w,h);}
   Art(TabletBody(),0,0,850,650);
   T(23,14,235,21,"RECYCLING EMPIRE",19);T(23,35,235,20,"Версія 0.5.26 • Слот 1",11);
   T(283,14,148,17,"Гроші",11);T(283,32,148,23,"151 524 $",17);T(444,14,135,17,"Картки",11);T(444,32,135,23,"64 / 68",17);T(589,14,148,17,"Очки навичок",11);T(589,32,147,23,"4",17);B(759,14,72,"T ×");
   string[] pages={"Огляд","Навички","Поліпшення"};for(int i=0;i<pages.Length;i++)B(14,76+36*i,166,pages[i],i==1);
   Pn(196,76,636,49,2);B(206,84,299,"Збирач • 30/50");B(520,84,299,"Бізнесмен • 10/50",true);
   Pn(196,135,366,382,3);Pn(571,135,261,382,4);T(209,140,340,23,"ДЕРЕВО • 40/100",13);
   Color green=Color.FromArgb(28,135,112),gray=Color.FromArgb(173,193,201),gold=Color.FromArgb(235,148,41);
   Rect(g,green,377,243,4,11);Rect(g,green,289,252,180,4);Rect(g,green,289,252,4,11);Rect(g,green,467,252,4,11);Rect(g,gray,289,339,4,20);Rect(g,gray,467,339,4,20);
   string[] names={"Вигідна здача","Великі угоди","Знання карток","Досвід торгівлі","Цінні знахідки"};int[] ranks={10,0,0,0,0},states={2,0,0,5,1};
   void Node(int i,float x,float y){Art(SkillNodeArt(states[i]),x,y,166,76);Art(SkillIcon(i+5),x+9,y+9,36,36);T(x+52,y+7,106,24,names[i],11);T(x+52,y+32,106,20,ranks[i]+"/10"+(i==0?" • МАКС":i>=3?" • Закрито":" • Доступно"),11);for(int j=0;j<10;j++)Rect(g,j==9?(ranks[i]==10?gold:Color.FromArgb(212,184,125)):j<ranks[i]?green:gray,x+10+j*14.6f,y+59,12,7);}
   Node(0,296,167);Node(1,208,263);Node(2,386,263);Node(3,208,359);Node(4,386,359);
   Pn(208,442,342,36,6);T(218,444,322,15,"50/50 • Підприємець: +5% виручки",10);T(218,459,322,15,"100/100 • Засновник: +2 с до серії",10);
   Rect(g,gray,211,485,9,9);T(225,480,91,20,"Закрито",10);Rect(g,Color.FromArgb(107,184,145),323,485,9,9);T(337,480,88,20,"Доступно",10);Rect(g,gold,429,485,9,9);T(443,480,108,20,"Майстерність",10);
   T(583,141,237,24,"Досвід торгівлі",15);Art(SkillIcon(8),583,174,40,40);T(632,174,188,20,"Ранг 0/10",15);T(632,194,188,17,"Рівень гравця 2 543",10);
   T(583,220,237,15,"Досвід за фактичні надходження.",11);T(583,235,237,15,"Не більш як 12 XP за виплату.",11);Rect(g,gray,583,253,237,1);
   T(583,257,237,17,"ЗАРАЗ",11);T(583,274,237,21,"0 XP / 500 $",13);
   T(583,300,237,17,"ПІСЛЯ НАСТУПНОГО РАНГУ",10);T(583,317,237,21,"0,2 XP / 500 $",13);
   T(583,340,237,17,"Ціна: 3 ОН • рівень 17",11);T(583,358,237,17,"Потрібно: Великі угоди 0/3",10);
   Pn(583,380,237,76,8);T(593,385,217,17,"10-Й РАНГ • Точний облік",11);T(593,407,217,15,"Дрібні виплати накопичують",11);T(593,422,217,15,"частки XP",11);
   B(583,470,237,"+1 • 3 ОН");
   Pn(196,526,636,53,5);T(210,533,247,17,"+4 ОН/рівень • +2 кожні 10",11);T(210,550,247,18,"Бонуси за рівні діють до 300",10);B(465,536,172,"1 ОН • 1 000 $");B(646,536,173,"Скинути навички");
   b.Save(Path.Combine(folder,"skills-preview.png"),ImageFormat.Png);
  }
 }
 static void BeerPreview(string folder){
  using(var b=new Bitmap(1275,975,PixelFormat.Format32bppArgb))using(var g=Graphics.FromImage(b)){
   g.Clear(Color.FromArgb(206,232,244));g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;g.ScaleTransform(1.5f,1.5f);
   void Art(Bitmap art,float x,float y,float w,float h){using(art)g.DrawImage(art,x,y,w,h);}
   void T(float x,float y,float w,float h,string t,int px){Label(g,t,new RectangleF(x,y,w,h),px,StringAlignment.Near);}
   void B(float x,float y,float w,string t,bool on=false){Art(Button(on),x,y,w,32);Label(g,t,new RectangleF(x,y,w,32),14,StringAlignment.Center);}
   void Pn(float x,float y,float w,float h,int kind){Art(PagePanel(kind),x,y,w,h);}
   Art(TabletBody(),0,0,850,650);T(23,14,235,21,"RECYCLING EMPIRE",19);T(23,35,235,20,"Версія 0.5.26 • Слот 1",11);
   T(283,14,148,17,"Гроші",11);T(283,32,148,23,"151 524 $",17);T(444,14,135,17,"Картки",11);T(444,32,135,23,"64 / 68",17);T(589,14,148,17,"Очки навичок",11);T(589,32,147,23,"4",17);B(759,14,72,"T ×");
   string[] pages={"Огляд","Навички","Поліпшення"};for(int i=0;i<pages.Length;i++)B(14,76+36*i,166,pages[i],i==2);
   Pn(196,76,636,76,6);Art(BeerIcon(),209,87,48,48);T(268,83,340,22,"ПИВО • 9/15",16);T(268,105,358,20,"+50% XP • 41 с • +0 с до серії",13);T(268,126,358,17,"Поліпшення діють з наступного напою",11);
   T(638,82,181,21,"Наснага 86/120",13);Rect(g,Color.FromArgb(173,193,201),638,106,181,9);Rect(g,Color.FromArgb(28,135,112),638,106,181*86f/120,9);T(638,122,181,17,"−1/с, −1/збір, +2 без дії",10);
   string[] names={"Бадьорість","Тривалість","Ритм роботи"},now={"+50% XP за збір","41 с дії","+0 с до серії"},next={"","45 с дії","+1 с до серії"},price={"","12 000","750"},req={"","25","3"},master={"Освіження","Довга зміна","Ритм без зриву"},desc={"Під дією пива: −10% решти енерговитрат","Перше надходження від 250 $: +5 с, до 45 с","Раз за напій: серія від 10, +4 с захисту"};
   int[] ranks={5,4,0};Color green=Color.FromArgb(28,135,112),gray=Color.FromArgb(173,193,201),gold=Color.FromArgb(235,148,41);
   for(int id=0;id<3;id++){
    float y=156+139*id;Pn(196,y,636,132,7);Art(id==0?BeerIcon():SkillIcon(id==1?2:4),208,y+3,29,29);
    T(245,y+6,373,24,names[id],15);T(705,y+6,115,24,ranks[id]+"/5"+(ranks[id]==5?" • МАКС":""),14);
    for(int j=0;j<5;j++)Rect(g,j==4?(ranks[id]==5?gold:Color.FromArgb(212,184,125)):j<ranks[id]?green:gray,211+j*81,y+37,74,7);
    T(210,y+47,199,17,"ЗАРАЗ",10);T(210,y+64,199,21,now[id],13);
    if(ranks[id]<5){T(414,y+47,199,17,"НАСТУПНИЙ РАНГ",10);T(414,y+64,199,21,next[id],13);B(638,y+38,181,"Купити • "+price[id]+" $",true);T(638,y+71,181,16,"Потрібен рівень "+req[id],10);}
    else T(638,y+46,181,31,"МАКСИМАЛЬНИЙ РАНГ",12);
    Pn(208,y+89,612,36,9);T(219,y+94,590,14,(ranks[id]==5?"МАЙСТЕРНІСТЬ • ":"5-Й РАНГ • ")+master[id],11);T(219,y+108,590,14,desc[id],11);
   }
   Rect(g,Color.FromArgb(237,219,168),197,569,634,16);T(210,568,609,17,"15/15 • МАЙСТЕР ПИВА • −5% решти енерговитрат",11);
   b.Save(Path.Combine(folder,"beer-preview.png"),ImageFormat.Png);
  }
 }
 static int Main(string[] args){
  if(args.Length!=1)return 2;string folder=args[0];Directory.CreateDirectory(folder);
  for(int i=0;i<7;i++)Save(Row(i),folder,"row"+i);
  Save(Map(),folder,"map");for(int i=0;i<MarkNames.Length;i++)Save(Mark(i),folder,"mark-"+MarkNames[i]);
  Save(Album(),folder,"album");Save(Button(true),folder,"button-on");Save(Button(false),folder,"button-off");
  Save(MenuPanel(),folder,"menu-panel");Save(MenuButton(false),folder,"menu-button");Save(MenuButton(true),folder,"menu-active");
  Save(Notice(0),folder,"notice-working");Save(Notice(1),folder,"notice-success");Save(Notice(2),folder,"notice-warning");Save(NoticeStrip(),folder,"notice-strip");
  Save(TabletBody(),folder,"tablet-body");Save(TabletSection(),folder,"tablet-section");for(int i=2;i<=9;i++)Save(PagePanel(i),folder,"tablet-panel-"+i);for(int i=0;i<6;i++)Save(SkillNodeArt(i),folder,"skill-node-"+i);Save(TabletHintArt(),folder,"tablet-hint");for(int i=0;i<10;i++)Save(SkillIcon(i),folder,"skill-"+i);Save(BeerIcon(),folder,"beer");
  Preview(folder);MenuPreview(folder);NoticePreview(folder);TabletPreview(folder);SkillsPreview(folder);BeerPreview(folder);return 0;
 }
}