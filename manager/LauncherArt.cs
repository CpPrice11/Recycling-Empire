using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal static class LauncherTheme {
 internal static readonly Color Ink=Color.FromArgb(30,50,73);
 internal static readonly Color Background=Color.FromArgb(91,151,204);
 internal static readonly Color Blue=Color.FromArgb(208,233,246);
 internal static readonly Color Paper=Color.FromArgb(255,252,235);
 internal static readonly Color Green=Color.FromArgb(120,210,170);
 internal static readonly Color Warning=Color.FromArgb(250,217,151);
 internal static readonly Color Coral=Color.FromArgb(249,192,179);
 internal static Point[] Shape(Rectangle r,int cut=7){
  int l=r.Left,t=r.Top,b=r.Bottom-1,x=r.Right-1;
  return new[]{new Point(l+cut,t+1),new Point(x-cut,t),new Point(x,b-cut),new Point(x-cut,b),new Point(l+cut,b),new Point(l,t+cut)};
 }
 internal static void Frame(Graphics g,Rectangle r,Color fill,int cut=7,bool shadow=true){
  if(r.Width<16||r.Height<12)return;
  g.SmoothingMode=SmoothingMode.AntiAlias;
  if(shadow){Rectangle s=r;s.Offset(1,2);using(var b=new SolidBrush(Color.FromArgb(75,Ink)))g.FillPolygon(b,Shape(s,cut));}
  var shape=Shape(r,cut);using(var b=new SolidBrush(fill))g.FillPolygon(b,shape);
  using(var p=new Pen(Ink,1.8f){LineJoin=LineJoin.Round})g.DrawPolygon(p,shape);
  using(var p=new Pen(Color.FromArgb(240,255,255,255),1))g.DrawLine(p,r.Left+cut+3,r.Top+3,r.Right-cut-2,r.Top+3);
 }
 internal static Label TextAt(string text,int x,int y,int w,int h,float size=10f,bool bold=false){
  return new Label{Text=UiLocale.Tr(text),Location=new Point(x,y),Size=new Size(w,h),Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),ForeColor=Ink,BackColor=Color.Transparent,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
 }
}
internal sealed class ComicPanel:Panel{
 readonly Color fill;
 internal ComicPanel(Color fill){this.fill=fill;BackColor=fill;DoubleBuffered=true;Padding=new Padding(6);}
 protected override void OnPaintBackground(PaintEventArgs e){
  e.Graphics.Clear(Parent==null?LauncherTheme.Background:Parent.BackColor);
  var r=ClientRectangle;r.Inflate(-2,-2);LauncherTheme.Frame(e.Graphics,r,fill,9);
 }
}
internal sealed class ComicButton:Button{
 readonly Color fill;bool hover,pressed;
 internal ComicButton(string text,Color fill,float size=10f){
  this.fill=fill;Text=UiLocale.Tr(text);AccessibleName=Text.Replace("\n"," ");Font=new Font("Segoe UI",size,FontStyle.Bold);ForeColor=LauncherTheme.Ink;BackColor=fill;
  FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;UseVisualStyleBackColor=false;Cursor=Cursors.Hand;DoubleBuffered=true;
 }
 protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;pressed=false;Invalidate();}
 protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);pressed=e.Button==MouseButtons.Left;Invalidate();}
 protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);pressed=false;Invalidate();}
 protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
 protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);pressed=false;Invalidate();}
 protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
  e.Graphics.Clear(Parent==null?LauncherTheme.Paper:Parent.BackColor);
  var r=ClientRectangle;r.Inflate(-2,-2);if(pressed)r.Offset(0,1);
  Color c=!Enabled?Color.FromArgb(219,221,218):pressed?ControlPaint.Dark(fill,.1f):hover?ControlPaint.Light(fill,.16f):fill;
  LauncherTheme.Frame(e.Graphics,r,c,7,!pressed);
  var text=r;text.Inflate(-8,-4);
  TextRenderer.DrawText(e.Graphics,Text,Font,text,Enabled?LauncherTheme.Ink:Color.FromArgb(100,110,115),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
  if(Focused&&ShowFocusCues){r.Inflate(-5,-5);ControlPaint.DrawFocusRectangle(e.Graphics,r);}
 }
}
internal static class LocalizedDialogs{
 internal static DialogResult Show(string text,string caption,MessageBoxButtons buttons)=>MessageBox.Show(UiLocale.Tr(text),UiLocale.Tr(caption),buttons);
 internal static DialogResult Show(IWin32Window owner,string text)=>MessageBox.Show(owner,UiLocale.Tr(text));
 internal static DialogResult Show(IWin32Window owner,string text,string caption)=>MessageBox.Show(owner,UiLocale.Tr(text),UiLocale.Tr(caption));
 internal static DialogResult Show(IWin32Window owner,string text,string caption,MessageBoxButtons buttons)=>MessageBox.Show(owner,UiLocale.Tr(text),UiLocale.Tr(caption),buttons);
 internal static DialogResult Show(IWin32Window owner,string text,string caption,MessageBoxButtons buttons,MessageBoxIcon icon)=>MessageBox.Show(owner,UiLocale.Tr(text),UiLocale.Tr(caption),buttons,icon);
}
