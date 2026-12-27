using System;
using System.IO;
using System.Reflection;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace Expanded;

// Cached original PNG sprites, generated at build time. Nothing is loaded
// from the game's texture packs. A failed asset/font always falls back to
// the previous simple HUD, without affecting the game's original interface.
internal static class HudArt {
 static bool tried,ready;
 static Texture2D[] rows=new Texture2D[7],marks=new Texture2D[7];
 static Texture2D map,album,on,off;
 static Texture2D[] tablet=new Texture2D[10],treeNodes=new Texture2D[6];static Texture2D tabletHint;static bool hintTried;static bool tabletTried,tabletReady;static GUIStyle tabletText,tabletButton,hintKeyStyle,hintLabelStyle;
 static Texture2D[] menu=new Texture2D[3];static bool menuTried,menuReady;
 static GUIStyle left,right,center;
 static Texture2D[] notices=new Texture2D[4];
 static bool noticeTried; static GUIStyle noticeTitle,noticeBody,noticeStrip;
 static Font font;
 static readonly string[] markNames={"zone","cache","elite","event","card","player","drone"};
 internal static readonly Color Ink=new Color(.102f,.169f,.259f);
 internal static readonly Color[] Accent={
  new Color(1,.776f,.251f),new Color(.337f,.678f,.906f),new Color(.439f,.796f,.522f),
  new Color(.933f,.557f,.275f),new Color(.933f,.439f,.439f),new Color(.486f,.792f,.769f),new Color(.694f,.561f,.878f)};
 internal enum Marker {Zone,Cache,Elite,Event,Card,Player,Drone}
 internal enum NoticeKind {Working,Success,Warning}
 static Texture2D beerIcon;static bool beerTried;
 internal static void BeerIcon(Rect rect){if(!beerTried){beerTried=true;try{beerIcon=Load("beer");}catch(Exception ex){Mod.Self.Log.LogWarning("Beer icon fallback: "+ex.Message);}}if(beerIcon)Texture(rect,beerIcon);}
 static readonly Texture2D[] skillIcons=new Texture2D[10];static readonly bool[] iconTried=new bool[10];
 internal static void SkillIcon(Rect rect,int id){
  if(id<0||id>=skillIcons.Length)return;
  if(!iconTried[id]){iconTried[id]=true;try{skillIcons[id]=Load("skill-"+id);}catch(Exception ex){Mod.Self.Log.LogWarning("Skill icon fallback: "+ex.Message);}}
  if(skillIcons[id])Texture(rect,skillIcons[id]);
 }
 static Texture2D Load(string key){
  using var stream=typeof(HudArt).Assembly.GetManifestResourceStream("hud."+key+".png");
  if(stream==null)throw new IOException("HUD sprite missing: "+key);
  using var mem=new MemoryStream();stream.CopyTo(mem);
  var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
  try{
   if(!ImageConversion.LoadImage(texture,new Il2CppStructArray<byte>(mem.ToArray()),true))throw new IOException("Invalid HUD sprite: "+key);
   texture.filterMode=FilterMode.Bilinear;texture.wrapMode=TextureWrapMode.Clamp;
   texture.hideFlags=HideFlags.HideAndDontSave;texture.name="Recycling Empire • "+key;
   return texture;
  }catch{UnityEngine.Object.Destroy(texture);throw;}
 }
 internal static bool Ready(){
  if(tried)return ready;
  tried=true;
  try{
   for(int i=0;i<rows.Length;i++)rows[i]=Load("row"+i);
   for(int i=0;i<marks.Length;i++)marks[i]=Load("mark-"+markNames[i]);
   map=Load("map");album=Load("album");on=Load("button-on");off=Load("button-off");
   try{
    var candidate=Font.CreateDynamicFontFromOSFont("Comic Sans MS",16);
    if(candidate&&candidate.HasCharacter('Ї')&&candidate.HasCharacter('Є')&&candidate.HasCharacter('Ґ')){
     font=candidate;font.hideFlags=HideFlags.HideAndDontSave;
    }else if(candidate)UnityEngine.Object.Destroy(candidate);
   }catch(Exception ex){Mod.Self.Log.LogInfo("HUD: default Unicode font fallback: "+ex.Message);}
   ready=true;Mod.Self.Log.LogInfo("HUD: original illustrated sprites ready (18 PNGs)");
  }catch(Exception e){
   Mod.Self.Log.LogWarning("HUD sprite fallback: "+e.Message);
   foreach(var t in rows)if(t)UnityEngine.Object.Destroy(t);
   foreach(var t in marks)if(t)UnityEngine.Object.Destroy(t);
   foreach(var t in new[]{map,album,on,off})if(t)UnityEngine.Object.Destroy(t);
   if(font)UnityEngine.Object.Destroy(font);
  }
  return ready;
 }
 // Menu sprite loading is independent of the HUD: an optional menu asset
 // failure cannot disable in-game HUD resources.
 internal static Texture2D MenuTexture(int kind){
  if(!menuTried){
   menuTried=true;
   try{
    menu[0]=Load("menu-panel");menu[1]=Load("menu-button");menu[2]=Load("menu-active");
    menuReady=true;Mod.Self.Log.LogInfo("Recycling Empire menu: 3 original drawn sprites ready");
   }catch(Exception ex){
    foreach(var texture in menu)if(texture)UnityEngine.Object.Destroy(texture);
    Mod.Self.Log.LogWarning("Recycling Empire menu sprite fallback: "+ex.Message);
   }
  }
  return menuReady&&kind>=0&&kind<menu.Length?menu[kind]:null;
 } static void Texture(Rect r,Texture texture){
  var color=GUI.color;GUI.color=Color.white;GUI.DrawTexture(r,texture);GUI.color=color;
 }
 static void Solid(Rect r,Color color){
  var old=GUI.color;GUI.color=color;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old;
 }
 static GUIStyle TextStyle(TextAnchor align){
  var s=new GUIStyle(GUI.skin.label);s.alignment=align;s.fontStyle=FontStyle.Bold;s.normal.textColor=Ink;
  if(font)s.font=font;s.wordWrap=false;s.clipping=TextClipping.Clip;
  return s;
 }
 static void Text(Rect r,string value,GUIStyle style,int size){
  var content=new GUIContent(UiLocale.Tr(value));
  style.fontSize=Math.Max(8,size);
  // Large balances, long material names, and smaller display scales must not
  // overlap the adjacent value. Fit to the physical pixel width.
  while(style.fontSize>8&&style.CalcSize(content).x>r.width+1)style.fontSize--;
  GUI.Label(r,content,style);
 }
 static Rect Part(Rect r,float x,float y,float w,float h)=>new Rect(r.x+r.width*x,r.y+r.height*y,r.width*w,r.height*h);
 static void PrepareNotices(){
  if(noticeTried)return;
  noticeTried=true;
  Ready(); // optional Ukrainian-capable typeface used by all drawn HUD
  string[] keys={"notice-working","notice-success","notice-warning","notice-strip"};
  for(int i=0;i<keys.Length;i++){
   try{notices[i]=Load(keys[i]);}
   catch(Exception ex){Mod.Self.Log.LogWarning("Notice sprite "+keys[i]+": "+ex.Message);}
  }
  Mod.Self.Log.LogInfo("HUD: illustrated notification sprites initialized");
 }
 static void MultiLine(Rect r,string value,GUIStyle style,int size){
  var content=new GUIContent(UiLocale.Tr(value??""));
  style.fontSize=Math.Max(9,size);
  while(style.fontSize>9&&style.CalcHeight(content,r.width)>r.height+1)style.fontSize--;
  GUI.Label(r,content,style);
 }
 // Read-only IMGUI textures/labels: no new click targets, no native UI changes.
 internal static void Notice(Rect rect,NoticeKind kind,string heading,string message,int stage){
  PrepareNotices();
  var background=notices[(int)kind];
  if(background)Texture(rect,background);
  else if(album)Texture(rect,album);
  else{Solid(rect,Ink);Solid(Part(rect,.007f,.03f,.986f,.94f),new Color(1,.976f,.89f));}
  if(noticeTitle==null)noticeTitle=TextStyle(TextAnchor.MiddleLeft);
  if(noticeBody==null){noticeBody=TextStyle(TextAnchor.MiddleLeft);noticeBody.wordWrap=true;}
  int headingPx=Math.Max(10,(int)Math.Min(26,rect.height*.25f));
  int messagePx=Math.Max(9,(int)Math.Min(25,rect.height*.25f));
  Text(Part(rect,.195f,.05f,.765f,.32f),heading,noticeTitle,headingPx);
  MultiLine(Part(rect,.195f,.39f,.765f,kind==NoticeKind.Working?.42f:.47f),message,noticeBody,messagePx);
  if(kind==NoticeKind.Working){
   int actual=NoticeLayout.Stage(stage);
   for(int i=0;i<5;i++){
    var color=i<actual?Accent[1]:new Color(.69f,.73f,.71f,.85f);
    Solid(Part(rect,.195f+i*.052f,.84f,.046f,.045f),color);
   }
  }
 }
 internal static void Feedback(Rect rect,string message){
  if(string.IsNullOrEmpty(message))return;
  PrepareNotices();
  if(notices[3])Texture(rect,notices[3]);else if(album)Texture(rect,album);
  else{Solid(rect,Ink);Solid(Part(rect,.006f,.04f,.988f,.92f),new Color(1,.976f,.89f));}
  if(noticeStrip==null)noticeStrip=TextStyle(TextAnchor.MiddleLeft);
  Text(Part(rect,.085f,.08f,.885f,.84f),message,noticeStrip,Math.Max(10,(int)(rect.height*.47f)));
 }
 internal static void Row(Rect rect,int index,string caption,string value,float progress){
  Texture(rect,rows[index]);
  if(left==null)left=TextStyle(TextAnchor.MiddleLeft);if(right==null)right=TextStyle(TextAnchor.MiddleRight);if(center==null)center=TextStyle(TextAnchor.MiddleCenter);
  bool hasBar=progress>=0;
  float textH=hasBar?.76f:.94f;
  int px=Math.Max(9,(int)(rect.height*.42f));
  // Divide the paper field between the name and value with an explicit gap.
  Text(Part(rect,.17f,.025f,.385f,textH),caption,left,px);
  Text(Part(rect,.565f,.025f,.405f,textH),value,right,px+1);
  if(hasBar){
   float fraction=HudPresentation.Fraction(progress);
   var track=Part(rect,.17f,.77f,.8f,.09f);
   Solid(track,new Color(.60f,.65f,.66f,.45f));track.width*=fraction;
   if(track.width>0)Solid(track,Accent[index]);
  }
 }
 internal static bool TabletReady(){
  if(!tabletTried){
   tabletTried=true;Ready();
   try{tablet[0]=Load("tablet-body");tablet[1]=Load("tablet-section");for(int i=2;i<tablet.Length;i++)tablet[i]=Load("tablet-panel-"+i);for(int i=0;i<treeNodes.Length;i++)treeNodes[i]=Load("skill-node-"+i);tabletReady=tablet[0]&&tablet[1]&&on&&off;}
   catch(Exception ex){Mod.Self.Log.LogWarning("Tablet sprite fallback: "+ex.Message);}
  }
  return tabletReady;
 }
 internal static void TabletPanel(Rect r,int kind)=>Texture(r,tablet[kind]);
 internal static bool TreeNodeButton(Rect r,int state){
  Texture(r,treeNodes[state]);
  if(tabletButton==null)tabletButton=TextStyle(TextAnchor.MiddleCenter);
  return GUI.Button(r,new GUIContent(""),tabletButton);
 }
 internal static void ActiveBuff(Rect r,string text,string timer,string detail,float progress){
  if(TabletReady())TabletPanel(r,6);
  else{Solid(r,Ink);Solid(Part(r,.008f,.035f,.984f,.93f),new Color(1,.976f,.89f));}
  BeerIcon(Part(r,.025f,.10f,.15f,.73f));
  if(noticeTitle==null)noticeTitle=TextStyle(TextAnchor.MiddleLeft);
  if(right==null)right=TextStyle(TextAnchor.MiddleRight);
  if(noticeStrip==null)noticeStrip=TextStyle(TextAnchor.MiddleLeft);
  int size=Math.Max(10,(int)(r.height*.28f));
  Text(Part(r,.19f,.08f,.60f,.37f),text,noticeTitle,size);
  Text(Part(r,.80f,.08f,.16f,.37f),timer,right,size);
  Text(Part(r,.19f,.48f,.77f,.24f),detail,noticeStrip,Math.Max(9,(int)(r.height*.195f)));
  var track=Part(r,.19f,.79f,.77f,.07f);
  Solid(track,new Color(.68f,.77f,.78f));track.width*=HudPresentation.Fraction(progress);
  if(track.width>0)Solid(track,new Color(.24f,.66f,.42f));
 }
 internal static void TabletHint(int sw,int sh){
  if(!hintTried){hintTried=true;try{tabletHint=Load("tablet-hint");}catch(Exception ex){Mod.Self.Log.LogWarning("Tablet hint fallback: "+ex.Message);}}
  if(!tabletHint)return;
  var p=HudLayout.TabletHintPlace(sw,sh);
  float x=p.X,y=p.Y,w=p.W,h=p.H;if(w<=0||h<=0)return;
  Rect r=new Rect(x,y,w,h);Texture(r,tabletHint);
  if(hintKeyStyle==null){hintKeyStyle=TextStyle(TextAnchor.MiddleCenter);hintKeyStyle.normal.textColor=Color.white;}
  if(hintLabelStyle==null){hintLabelStyle=TextStyle(TextAnchor.MiddleLeft);hintLabelStyle.normal.textColor=Color.white;}
  Text(new Rect(x,y,w*38f/158f,h),"T",hintKeyStyle,Math.Max(10,(int)(h*.49f)));
  Text(new Rect(x+w*43f/158f,y,w*108f/158f,h),"Планшет",hintLabelStyle,Math.Max(10,(int)(h*.44f)));
 }
 internal static void TabletText(Rect r,string caption,int px,bool bold=true){
  if(tabletText==null)tabletText=TextStyle(TextAnchor.MiddleLeft);
  tabletText.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
  Text(r,caption,tabletText,px);
 }
 internal static bool TabletButton(Rect r,string caption,bool selected,int px){
  Texture(r,selected?on:off);
  if(tabletButton==null){tabletButton=TextStyle(TextAnchor.MiddleCenter);tabletButton.hover.textColor=Ink;tabletButton.active.textColor=Ink;tabletButton.focused.textColor=Ink;}
  var content=new GUIContent(UiLocale.Tr(caption));
  tabletButton.fontSize=px;
  while(tabletButton.fontSize>8&&tabletButton.CalcSize(content).x>r.width-8)tabletButton.fontSize--;
  return GUI.Button(r,content,tabletButton);
 }
 internal static void Map(Rect r)=>Texture(r,map);
 internal static void Mark(Rect r,Marker type)=>Texture(r,marks[(int)type]);
 internal static void AlbumPanel(Rect r)=>Texture(r,album);
 internal static bool AlbumButton(Rect r,string caption,bool selected,bool enabled){
  Texture(r,selected?on:off);
  if(center==null)center=TextStyle(TextAnchor.MiddleCenter);
  center.fontSize=Math.Max(10,(int)(r.height*.50f));
  var old=GUI.enabled;GUI.enabled=old&&enabled;
  bool clicked=GUI.Button(r,new GUIContent(UiLocale.Tr(caption)),center);GUI.enabled=old;return clicked;
 }
 internal static void AlbumText(Rect r,string caption,bool strong){
  if(left==null)left=TextStyle(TextAnchor.MiddleLeft);
  left.fontStyle=strong?FontStyle.Bold:FontStyle.Normal;
  Text(r,caption,left,Math.Max(10,(int)(r.height*.63f)));
  left.fontStyle=FontStyle.Bold;
 }
}