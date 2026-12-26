using System;
using UnityEngine;
using static Expanded.Game;
namespace Expanded;
static class Models{
 static GameObject[] bots=new GameObject[3];
 static GameObject station;
 static bool disabled;
 static Material[] paints;
 static bool PreparePaints(){
  if(paints!=null)return true;
  foreach(string name in new[]{"Universal Render Pipeline/Unlit","Universal Render Pipeline/Lit","Unlit/Color"}){
   var shader=Shader.Find(name);if(!shader||!shader.isSupported)continue;
   var colors=new[]{black,orange,aqua};var made=new Material[colors.Length];bool ok=true;
   for(int i=0;i<colors.Length;i++){
    var m=new Material(shader);made[i]=m;
    if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",colors[i]);
    else if(m.HasProperty("_Color"))m.SetColor("_Color",colors[i]);
    else {ok=false;break;}
   }
   if(ok){paints=made;Mod.Self.Log.LogInfo("Drone and station material: "+name);return true;}
   foreach(var m in made)if(m)UnityEngine.Object.Destroy(m);
  }
  Mod.Self.Log.LogWarning("Drone/station visuals unavailable: no supported color shader; automation unchanged.");return false;
 }
 static Color black=new Color(.08f,.14f,.2f),orange=new Color(1,.55f,.08f),aqua=new Color(.15f,.85f,.77f);
 static void Piece(GameObject root,PrimitiveType shape,Color color,float x,float y,float z,float w,float h,float d){
  var p=GameObject.CreatePrimitive(shape);var c=p.GetComponent<Collider>();if(c)c.enabled=false;
  p.transform.parent=root.transform;p.transform.localPosition=new Vector3(x,y,z);p.transform.localScale=new Vector3(w,h,d);
  var r=p.GetComponent<Renderer>();if(r)r.sharedMaterial=paints[color==black?0:color==orange?1:2];
 }
 static GameObject Drone(bool wheeled){
  var go=new GameObject("Expanded • Scout");
  Piece(go,PrimitiveType.Cube,orange,0,0,0,.48f,.23f,.38f);
  Piece(go,PrimitiveType.Cube,black,0,0,.19f,.42f,.16f,.08f);
  for(int i=-1;i<=1;i+=2){
   Piece(go,PrimitiveType.Sphere,aqua,i*.1f,0,.23f,.075f,.075f,.04f);
   Piece(go,PrimitiveType.Cube,black,i*.26f,0,0,.14f,.11f,.57f);
   for(int j=-1;j<=1;j+=2)Piece(go,wheeled?PrimitiveType.Sphere:PrimitiveType.Cylinder,black,i*.27f,wheeled?-.12f:.1f,j*.25f,.26f,wheeled?.26f:.025f,.26f);
  }return go;
 }
 internal static void MapPoints(int x,int y,int size,float f,Vector3 pos,bool illustrated=false){
  foreach(var b in bots)if(b&&b.activeInHierarchy){
   var p=b.transform.position;float a=(p.x-pos.x)*f,c=(p.z-pos.z)*f;
   if(Math.Abs(a)<size/2-(illustrated?13:3)&&Math.Abs(c)<size/2-(illustrated?13:3))Tablet.DrawMapMarker(x+size/2+a,y+size/2-c,illustrated?10:4,HudArt.Marker.Drone,illustrated,aqua);
  }
 }
 internal static void Clear(){foreach(var b in bots)if(b)UnityEngine.Object.Destroy(b);if(station)UnityEngine.Object.Destroy(station);bots=new GameObject[3];station=null;if(paints!=null){foreach(var m in paints)if(m)UnityEngine.Object.Destroy(m);paints=null;}disabled=false;}
 internal static void Tick(){
  if(ReleasePhase.FoundationOnly)return;
  if(disabled)return;
  try{
   if(!E.ShowModels){foreach(var b in bots)if(b)b.SetActive(false);if(station)station.SetActive(false);return;} if(!PreparePaints()){disabled=true;return;} var pos=Player.transform.position;
   int count=E.ShowModels&&E.Auto&&E.Level[3]>0&&E.AutoStage>=5?Math.Min(3,E.AutoStage-4):0;
   for(int i=0;i<3;i++){
    if(i>=count){if(bots[i])bots[i].SetActive(false);continue;}
    if(!bots[i])bots[i]=Drone(i==1);var b=bots[i];b.SetActive(true);
    float a=Time.time*.7f+2.1f*i;
    var q=new Vector3(pos.x+2.2f*MathF.Sin(a),pos.y+(i==1?.27f:1.45f+.14f*MathF.Sin(3*a)),pos.z+2.2f*MathF.Cos(a));
    if(TargetObject&&i==0){var v=TargetObject.transform.position;q=new Vector3(v.x,v.y+.7f,v.z);}
    var t=b.transform.position;float f=Distance(t,q)>10?1:Math.Min(1,Time.deltaTime*5);b.transform.position=new Vector3(t.x+(q.x-t.x)*f,t.y+(q.y-t.y)*f,t.z+(q.z-t.z)*f);
   }
   if(station)station.SetActive(E.ShowModels&&E.Workshop>0);
   if(!station&&E.ShowModels&&E.Workshop>0&&Bin){
    station=new GameObject("Expanded • Recycling");var v=Bin.transform.position;
    station.transform.position=new Vector3(v.x+2,v.y,v.z);
    Piece(station,PrimitiveType.Cube,black,0,.65f,0,1.4f,1.3f,.9f);
    Piece(station,PrimitiveType.Cube,orange,0,1.32f,0,1.55f,.13f,1);
    Piece(station,PrimitiveType.Cube,aqua,0,.94f,.455f,.95f,.35f,.03f);
    for(int i=-1;i<=1;i++)Piece(station,PrimitiveType.Cube,orange,.37f*i,.35f,.46f,.28f,.43f,.08f);
   }
  }catch(Exception ex){Clear();disabled=true;Error(ex);}
 }
}
