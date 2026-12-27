using System;
using System.Collections.Generic;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Project.Code.Gameplay.UI.Menu;
using Project.Code.Core.Saves;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using U = UnityEngine.Object;

namespace Expanded;

// A separate illustrated strip below the edition picker. Never reuse/modify an
// edition card, its callback, the edition array or the game's content mode.
internal static class MenuIntegration {
 static MenuView menuView;
 static readonly List<(Button button,bool interactable)> lockedCards=new();
 static int source, target; static bool merge=true;
 static EditionSelectionWindow current;
 static RectTransform host, extension;
 static bool lowSpaceReported;
 static string lastLayout="";

 static float nextScan;
 static string discovery="";
 static Graphic controlFace;
 static TextMeshProUGUI controlTitle, status, sourceText, targetText, mergeText, legend, sourceLegend,targetLegend,collectionLegend,importLegend;
 static Button importButton,sourceButton,targetButton,mergeButton;
 static bool warned;
 static readonly Color Frame = new Color(.10f,.19f,.35f,1f);
 static readonly Color Background = new Color(.64f,.78f,.94f,1f);
 static readonly Color Accent = new Color(.15f,.27f,.48f,1f);
 static readonly Color On = new Color(.20f,.57f,.38f,1f);
 static readonly Color Off = new Color(.22f,.36f,.63f,1f);

 internal static bool Enabled => EmpireMode.Active;
 internal static void Install(Harmony harmony) {
  try {
   EmpireMode.Install(harmony);
   var refresh = AccessTools.DeclaredMethod(typeof(EditionSelectionWindow), "Refresh");
   if(refresh==null) throw new MissingMethodException("EditionSelectionWindow.Refresh");
   harmony.Patch(refresh, postfix: new HarmonyMethod(typeof(MenuIntegration), nameof(AfterRefresh)));
   Mod.Self.Log.LogInfo("Recycling Empire: optional DLC menu hook ready");
  } catch(Exception ex) {
   Mod.Self.Log.LogWarning("Recycling Empire menu is unavailable: "+ex.Message);
  }
 }

 // Native IL2CPP calls can bypass the managed Refresh detour. Discover the
 // actual visible instance from the scene independently, even without a hook.
 static readonly Dictionary<TextMeshProUGUI,string> localeLabels=new();
 static string localeStamp;
 internal static void Tick() {
  if(Time.realtimeSinceStartup<nextScan)return;
  nextScan=Time.realtimeSinceStartup+.4f;
  if(localeStamp!=UiLocale.Language){localeStamp=UiLocale.Language;foreach(var pair in localeLabels)if(pair.Key)pair.Key.text=UiLocale.Tr(pair.Value);}
  var dead=new List<TextMeshProUGUI>();foreach(var pair in localeLabels)if(!pair.Key)dead.Add(pair.Key);foreach(var label in dead)localeLabels.Remove(label);
  try{
   if(Game.Player&&Game.Player.gameObject.activeInHierarchy){Release();return;}
   var window=FindVisibleWindow();
   EmpireMode.TryResume(menuView);
   if(window){Attach(window);EmpireMode.ApplyPending(menuView);return;}
   Release();
  }catch(Exception ex){
   if(!warned){warned=true;Mod.Self.Log.LogWarning("Recycling Empire menu discovery: "+ex);}
   nextScan=Time.realtimeSinceStartup+2f;
  }
 }

 static void ReportDiscovery(string message){
  if(discovery==message)return;
  discovery=message;Mod.Self.Log.LogInfo("Recycling Empire DLC discovery: "+message);
 }

 static bool Visible(EditionSelectionWindow window)
  =>window&&window.gameObject.activeInHierarchy&&window._panel&&window._panel.gameObject.activeInHierarchy;

 static EditionSelectionWindow FindVisibleWindow(){
  // Prefer the actual open window referenced by the menu (not its prefab).
  var menu=U.FindObjectOfType(Il2CppType.Of<MenuView>())?.TryCast<MenuView>();
  menuView=menu;AlbumArtwork.ObserveMenu(menu);
  if(menu&&menu._editions!=null){
   var actual=menu._editions._window;
   if(actual){
    var selected=actual.TryCast<EditionSelectionWindow>();
    if(Visible(selected)){ReportDiscovery("MenuView._editions._window");return selected;}
   }
  }
  // An active scene instance is the fallback when the menu service does not
  // expose its window yet. Assets and inactive prefabs are never modified.
  var windows=U.FindObjectsOfType(Il2CppType.Of<EditionSelectionWindow>());
  int count=windows==null?0:windows.Length;
  for(int i=0;i<count;i++){
   var candidate=windows[i]?.TryCast<EditionSelectionWindow>();
   if(Visible(candidate)){ReportDiscovery("active EditionSelectionWindow");return candidate;}
  }
  ReportDiscovery("waiting for visible selector; menu="+(menu?"present":"absent")+", active candidates="+count);
  return null;
 }

 static void AfterRefresh(EditionSelectionWindow __instance){
  if(!Visible(__instance))return;
  try{Attach(__instance);}catch(Exception ex){if(!warned){warned=true;Mod.Self.Log.LogWarning("Recycling Empire refresh: "+ex);}}
 }

 static void Release(){
  UnlockCards();lowSpaceReported=false;lastLayout="";
  if(host)U.Destroy(host.gameObject);
  else if(extension)U.Destroy(extension.gameObject);
  host=null;extension=null;current=null;controlFace=null;controlTitle=null;status=null;legend=null;sourceText=null;targetText=null;mergeText=null;importButton=null;sourceButton=null;targetButton=null;mergeButton=null;
 }

 static void Attach(EditionSelectionWindow window){
  if(!Visible(window))return;
  try{
   if(current&&current.Pointer==window.Pointer&&extension){
    SyncLayout();Paint();return;
   }
   Release();current=window;
   Build(window);SyncLayout();Paint();warned=false;
   var panel=window._panel;
   Mod.Self.Log.LogInfo("Recycling Empire: add-on attached to DLC panel "+panel.name+
      " rect="+panel.rect.width+"x"+panel.rect.height+" scale="+panel.lossyScale+
      " host="+(host?"sibling":"child")+" active="+extension.gameObject.activeInHierarchy);
  }catch(Exception ex){
   Release();
   if(!warned){warned=true;Mod.Self.Log.LogWarning("Recycling Empire menu layout: "+ex);}
   nextScan=Time.realtimeSinceStartup+2f;
  }
 }

 // Native animation/layout owns the original panel transform. Never move or
 // resize it. Mirror the current live bounds in a sibling after layout, then
 // use only the free screen space below the panel.
 internal static void SyncLayout(){
  if(!current||!extension)return;
  try{
   if(!Visible(current)){if(extension.gameObject.activeSelf)extension.gameObject.SetActive(false);return;}
   var panel=current._panel;
   SyncHost(panel);
   var canvas=panel.GetComponentInParent<Canvas>();
   if(canvas&&canvas.rootCanvas)canvas=canvas.rootCanvas;
   Camera cam=canvas&&canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null;
   var r=panel.rect;
   Vector2 a=RectTransformUtility.WorldToScreenPoint(cam,panel.TransformPoint(new Vector3(r.xMin,r.yMin,0)));
   Vector2 b=RectTransformUtility.WorldToScreenPoint(cam,panel.TransformPoint(new Vector3(r.xMax,r.yMax,0)));
   float screenBottom=Math.Min(a.y,b.y),screenHeight=Math.Abs(b.y-a.y);
   var fit=ArtworkPolicy.BottomStrip(screenHeight,screenBottom,Screen.height);
   bool show=fit.height>0;
   if(extension.gameObject.activeSelf!=show)extension.gameObject.SetActive(show);
   if(!show){
    if(!lowSpaceReported){lowSpaceReported=true;Mod.Self.Log.LogWarning("Recycling Empire: no free space below native DLC panel");}
    return;
   }
   extension.anchorMin=new Vector2(0,-fit.gap-fit.height);
   extension.anchorMax=new Vector2(1,-fit.gap);
   extension.offsetMin=Vector2.zero;extension.offsetMax=Vector2.zero;
   string measured=Screen.width+"x"+Screen.height;
   if(lastLayout!=measured){
    lastLayout=measured;Mod.Self.Log.LogInfo("Recycling Empire bottom strip: viewport="+measured+
     " panel bottom="+screenBottom+" height="+screenHeight+" strip fraction="+fit.height);
   }
  }catch(Exception ex){
   if(!warned){warned=true;Mod.Self.Log.LogWarning("Recycling Empire strip position: "+ex.Message);}
  }
 }
 static void SyncHost(RectTransform panel){
  if(!host||!panel)return;
  host.anchorMin=panel.anchorMin;host.anchorMax=panel.anchorMax;
  host.pivot=panel.pivot;host.sizeDelta=panel.sizeDelta;
  host.anchoredPosition3D=panel.anchoredPosition3D;
  host.localScale=panel.localScale;host.localRotation=panel.localRotation;
 }
 static RectTransform Rect(string name, Transform parent, float ax, float ay, float bx, float by) {
  var go=new GameObject(name,Il2CppType.Of<RectTransform>());
  var r=go.GetComponent<RectTransform>();
  r.SetParent(parent,false);
  r.anchorMin=new Vector2(ax,ay);r.anchorMax=new Vector2(bx,by);
  r.offsetMin=Vector2.zero;r.offsetMax=Vector2.zero;
  r.localScale=Vector3.one;
  return r;
 }

 static Image Image(RectTransform rect, Color color, bool raycast=false) {
  var image=rect.gameObject.AddComponent<Image>();
  image.color=color;image.raycastTarget=raycast;
  return image;
 }

 static TextMeshProUGUI Label(string name, Transform parent, float ax,float ay,float bx,float by,
     string text,TMP_FontAsset font,float size,Color color,TextAlignmentOptions alignment) {
  var rect=Rect(name,parent,ax,ay,bx,by);
  var label=rect.gameObject.AddComponent<TextMeshProUGUI>();
  if(font)label.font=font;
  label.text=UiLocale.Tr(text);if(!string.IsNullOrEmpty(text))localeLabels[label]=text;label.color=color;label.raycastTarget=false;
  label.alignment=alignment;label.enableAutoSizing=true;
  label.fontSizeMin=Math.Max(8,size*.42f);label.fontSizeMax=size;
  label.enableWordWrapping=false;label.overflowMode=TextOverflowModes.Ellipsis;
  return label;
 }

 // Original comic UI sprites, with a plain color fallback if loading fails.
 static Graphic Surface(RectTransform rect,int kind,Color fallback,bool raycast){
  Texture2D texture=HudArt.MenuTexture(kind);
  if(!texture)return Image(rect,fallback,raycast);
  var raw=rect.gameObject.AddComponent<RawImage>();
  raw.texture=texture;raw.color=Color.white;raw.raycastTarget=raycast;
  return raw;
 }

 static void Build(EditionSelectionWindow window) {
  var panel=window._panel;
  TMP_FontAsset font=null;
  float size=32f;
  var cards=window._cards;
  if(cards!=null)for(int i=0;i<cards.Length;i++){
   var card=cards[i];
   if(card!=null&&card.Caption&&card.Caption.font){font=card.Caption.font;size=Math.Max(18f,card.Caption.fontSize);break;}
  }
  Transform parent=panel;
  if(panel.parent&&panel.parent.GetComponentInParent<Canvas>()){
   host=Rect("Recycling Empire - bottom strip host",panel.parent,0,0,1,1);
   host.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;
   SyncHost(panel);host.SetSiblingIndex(panel.GetSiblingIndex()+1);parent=host;
  }
  extension=Rect("Recycling Empire - bottom strip",parent,0,-.29f,1,-.012f);
  extension.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;
  Surface(extension,0,Background,true);
  var inside=Rect("Strip content",extension,.025f,.065f,.975f,.94f);
  Label("Mode name",inside,.012f,.70f,.66f,.985f,"RECYCLING EMPIRE",font,size*.91f,Frame,TextAlignmentOptions.Left);
  status=Label("Mode status",inside,.014f,.51f,.66f,.70f,"",font,size*.55f,Accent,TextAlignmentOptions.Left);
  var buttonRect=Rect("Select Recycling Empire",inside,.69f,.55f,.988f,.97f);
  controlFace=Surface(buttonRect,1,Off,true);
  var button=buttonRect.gameObject.AddComponent<Button>();
  button.targetGraphic=controlFace;
  controlTitle=Label("Button caption",buttonRect,.045f,.08f,.955f,.92f,"",font,size*.75f,Color.white,TextAlignmentOptions.Center);
  button.onClick.AddListener((UnityAction)(Action)Toggle);
  sourceButton=Control(inside,.012f,.16f,.27f,.36f,font,size*.60f,()=>{if(EmpireMode.Mounted)EmpireMode.SwitchEdition(menuView,ContentMode.Original);else source=(source+1)%4;Paint();},out sourceText);
  targetButton=Control(inside,.279f,.16f,.46f,.36f,font,size*.60f,()=>{if(EmpireMode.Mounted)EmpireMode.SwitchEdition(menuView,ContentMode.BlueEdition);else target=1-target;Paint();},out targetText);
  mergeButton=Control(inside,.469f,.16f,.72f,.36f,font,size*.60f,()=>{merge=!merge;Paint();},out mergeText);
  importButton=Control(inside,.729f,.16f,.988f,.36f,font,size*.65f,()=>{EmpireMode.Import(menuView,source,target,merge);Paint();},out var importText);
  importText.text=UiLocale.Tr("КОПІЮВАТИ");
  sourceLegend=Label("Source legend",inside,.012f,.37f,.27f,.51f,"ЗІ СТАРОГО ЗБЕРЕЖЕННЯ",font,size*.44f,Frame,TextAlignmentOptions.Center);
  targetLegend=Label("Target legend",inside,.279f,.37f,.46f,.51f,"У СЛОТ МОДУ",font,size*.44f,Frame,TextAlignmentOptions.Center);
  collectionLegend=Label("Collection legend",inside,.469f,.37f,.72f,.51f,"ЯКІ КАРТКИ ПЕРЕНЕСТИ",font,size*.44f,Frame,TextAlignmentOptions.Center);
  importLegend=Label("Import legend",inside,.729f,.37f,.988f,.51f,"ІМПОРТ ПРОГРЕСУ",font,size*.44f,Frame,TextAlignmentOptions.Center);
  legend=Label("Import instructions",inside,.014f,.015f,.98f,.145f,"",font,size*.42f,Frame,TextAlignmentOptions.Left);
 }
 static Button Control(Transform parent,float ax,float ay,float bx,float by,TMP_FontAsset font,float size,Action action,out TextMeshProUGUI title){
  var rect=Rect("Mode control",parent,ax,ay,bx,by);
  var image=Surface(rect,1,Off,true);
  var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=image;
  title=Label("Caption",rect,.02f,.04f,.98f,.96f,"",font,size,Color.white,TextAlignmentOptions.Center);
  button.onClick.AddListener((UnityAction)action);
  return button;
 }

 // The base edition selector remains authoritative about licensed artwork.
 // While the private save namespace is mounted, stock edition buttons cannot
 // switch that namespace underneath it. Exit mode first to choose artwork.
 static void LockCards(){
  if(!current||current._cards==null)return;
  foreach(var card in current._cards){
   if(card==null||!card.Button)continue;
   var button=card.Button;
   if(!lockedCards.Exists(x=>x.button&&x.button.Pointer==button.Pointer))lockedCards.Add((button,button.interactable));
   button.interactable=false;
  }
 }
 static void UnlockCards(){
  foreach(var x in lockedCards)if(x.button)x.button.interactable=x.interactable;
  lockedCards.Clear();
 }
 static void Paint(){
  if(!controlFace||!controlTitle||!status)return;
  bool on=Enabled;
  bool mounted=EmpireMode.Mounted;
  var raw=controlFace.TryCast<RawImage>();
  if(raw){var texture=HudArt.MenuTexture(on?2:1);if(texture)raw.texture=texture;}
  else controlFace.color=on?On:Off;
  controlTitle.text=UiLocale.Tr(mounted?"АКТИВНО • ВИЙТИ":"УВІМКНУТИ");
  status.text=UiLocale.Tr(mounted&&!on?"Помилка шляху • вийдіть із режиму":EmpireMode.Message);
  if(mounted){
   var mode=menuView&&menuView.Saves?menuView.Saves.Mode:ContentMode.Original;
   if(sourceText)sourceText.text=UiLocale.Tr(mode==ContentMode.Original?"Original ✓":"Original");
   if(targetText)targetText.text=UiLocale.Tr(mode==ContentMode.BlueEdition?"Blue ✓":"Blue");
   if(sourceLegend)sourceLegend.text=UiLocale.Tr("ПОВНЕ ВИДАННЯ");
   if(targetLegend)targetLegend.text=UiLocale.Tr("ПОВНЕ DLC");
   if(legend)legend.text=UiLocale.Tr("Спільні картки й економіка • окремі статуетки, косплеї та історія досягнень");
   if(sourceButton)sourceButton.interactable=EmpireMode.CanSwitch(menuView,ContentMode.Original);
   if(targetButton)targetButton.interactable=EmpireMode.CanSwitch(menuView,ContentMode.BlueEdition);
  }else{
   if(sourceText)sourceText.text=UiLocale.Tr((source<2?"Original ":"Blue ")+(source%2+1));
   if(targetText)targetText.text=UiLocale.Tr("Слот "+(target+1));
   if(mergeText)mergeText.text=UiLocale.Tr(merge?"Original + Blue ✓":"Лише джерело");
   if(sourceLegend)sourceLegend.text=UiLocale.Tr("ЗІ СТАРОГО ЗБЕРЕЖЕННЯ");
   if(targetLegend)targetLegend.text=UiLocale.Tr("У СЛОТ МОДУ");
   if(legend)legend.text=UiLocale.Tr(merge?"Картки з двох видань одного номера слота об'єднуються. Оригінали не змінюються.":"Буде скопійовано тільки вибране збереження. Оригінал не змінюється.");
   if(sourceButton)sourceButton.interactable=true;
   if(targetButton)targetButton.interactable=true;
  }
  if(importButton)importButton.gameObject.SetActive(!mounted);
  if(mergeButton)mergeButton.gameObject.SetActive(!mounted);
  if(collectionLegend)collectionLegend.gameObject.SetActive(!mounted);
  if(importLegend)importLegend.gameObject.SetActive(!mounted);
  if(mounted)LockCards();else UnlockCards();
 }

 static void Toggle(){
  EmpireMode.Toggle(menuView);Paint();
 }
}