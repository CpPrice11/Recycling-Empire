using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Project.Code.Core.Saves;
using Project.Code.Gameplay.Configs;
using Project.Code.Gameplay.Data;
using Project.Code.Gameplay.Controllers;
using Project.Code.Gameplay.Interactions;
using Project.Code.Gameplay.Player.Controllers;
using Project.Code.Gameplay.UI.Menu;
using Project.Code.Gameplay.UI.Collection;
using UnityEngine;
using U=UnityEngine.Object;

namespace Expanded;

// The album requests a native DLC change, never substitutes visual assets.
// The actual switch happens safely in the main-menu DLC selector.
internal static class AlbumArtwork {
 static bool blueAvailable,blueNeedsConfirmation;
 static float localizeAt;
 static GUIStyle title, option, small;
 static readonly Color Dark=new Color(.085f,.24f,.27f,.97f);
 static readonly Color Frame=new Color(.86f,.94f,.92f,1);
 static readonly Color Active=new Color(.12f,.48f,.36f,1);
 static readonly Color Inactive=new Color(.23f,.35f,.39f,1);

 internal static void Install(Harmony harmony){
  CardLanguage.Install(harmony);
  Mod.Self.Log.LogInfo("Album: native edition only; no cosmetic-only replacement hooks");
 }
 // Never enable DLC or modify its confirmation; cache only the official state.
 internal static void ObserveMenu(MenuView menu){
  if(!menu||!menu._store)return;
  try{
   var store=menu._store;
   var state=store.State(ContentMode.BlueEdition);
   blueNeedsConfirmation=state!=EditionState.Active&&store.NeedsBlueConfirmation;
   blueAvailable=ArtworkPolicy.BlueAllowed(state==EditionState.Active,state==EditionState.Enable,blueNeedsConfirmation);
  }catch(Exception){blueAvailable=false;}
 }

 static bool InBook(){
  return EmpireMode.Active&&Game.Player&&Game.Book&&Game.Saves&&Game.Book._isOpen&&!Game.Book._isClosing;
 }
 static CardDetailWidget Detail(PlayerCollectionController book)=>book&&book._view?book._view.CardDetailWidget:null;
 static bool Ready(PlayerCollectionController book){
  if(!book||!book._isOpen||book._isClosing)return false;
  bool detail=book.IsCardDetailActive;
  var widget=Detail(book);
  return ArtworkPolicy.CanRefresh(book._pageInMotion,book.IsCardPreviewActive,detail,
     book._canPage,widget&&widget.IsActive,widget&&widget._isSwapAnimating);
 }
 internal static GameConfig FindConfig(){
  var controller=U.FindObjectOfType<GameController>();
  if(controller&&controller._gameConfig)return controller._gameConfig;
  var configs=Resources.FindObjectsOfTypeAll<GameConfig>();
  return configs!=null&&configs.Length==1&&configs[0]?configs[0]:null;
 }
 static bool Allowed(ContentMode mode)=>ArtworkPolicy.CanSelect(mode==ContentMode.Original,mode==ContentMode.BlueEdition,
      Game.Saves&&Game.Saves.Mode==ContentMode.BlueEdition,blueAvailable);
 internal static void EndSession(){CardLanguage.Reset();localizeAt=0;}
 internal static void Tick(){
  // Keep only native localized text refresh. The game owns every card,
  // model, dialogue, case and achievement for its active edition.
  if(!InBook())return;
  if(Ready(Game.Book)&&Time.realtimeSinceStartup>=localizeAt){
   localizeAt=Time.realtimeSinceStartup+.6f;CardLanguage.RefreshVisible(Game.Book);
  }
 }
 static void Fill(Rect rect,Color color){
  var previous=GUI.color;GUI.color=color;GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=previous;
 }
 static bool Button(Rect rect,string caption,bool active,bool enabled){
  Fill(rect,active?Active:Inactive);
  bool previous=GUI.enabled;GUI.enabled=previous&&enabled;
  bool pressed=GUI.Button(rect,new GUIContent(UiLocale.Tr(caption)),option);
  GUI.enabled=previous;return pressed;
 }
 // The same location on the collection page and its detail panel. A full
 // screen card preview also keeps the control visible, but switching waits
 // until the native preview or swap animation has closed.
 internal static bool Draw(){
  if(!InBook())return false;
  var book=Game.Book;
  var view=ArtworkPolicy.Layout(Screen.width,Screen.height);
  if(view.W<=0)return true;
  float x=view.X,y=view.Y,w=view.W,h=view.H;
  float font=Math.Max(11,Math.Min(24,h*.25f));
  if(title==null){
   title=new GUIStyle(GUI.skin.label);title.normal.textColor=Color.white;title.fontStyle=FontStyle.Bold;
   option=new GUIStyle(GUI.skin.label);option.alignment=TextAnchor.MiddleCenter;option.fontStyle=FontStyle.Bold;option.normal.textColor=Color.white;option.hover.textColor=new Color(1f,.84f,.50f);option.active.textColor=Color.white;
   small=new GUIStyle(GUI.skin.label);small.normal.textColor=Frame;
  }
  title.fontSize=(int)font;option.fontSize=(int)font;small.fontSize=(int)Math.Max(10,font*.72f);
  bool art=Game.E.IllustratedHud&&HudArt.Ready();
  if(art)HudArt.AlbumPanel(new Rect(x,y,w,h));else{Fill(new Rect(x,y,w,h),Frame);Fill(new Rect(x+2,y+2,w-4,h-4),Dark);}
  if(art)HudArt.AlbumText(new Rect(x+w*.04f,y+h*.07f,w*.39f,h*.42f),"ВИДАННЯ DLC",true);else GUI.Label(new Rect(x+w*.025f,y+h*.07f,w*.42f,h*.42f),UiLocale.Tr("ВИДАННЯ DLC"),title);
  var shown=Game.Saves.Mode;var pending=QuickEditionSwitch.Target;
  bool ready=Ready(book)&&!Tablet.Open&&!QuickEditionSwitch.Busy;
  bool Choice(Rect r,string caption,bool chosen,bool available)=>art?HudArt.AlbumButton(r,caption,chosen,available):Button(r,caption,chosen,available);
  string Label(ContentMode mode,string name)=>shown==mode?name+" ✓":pending==mode?name+" →":name;
  if(Choice(new Rect(x+w*.44f,y+h*.08f,w*.25f,h*.48f),Label(ContentMode.Original,"Original"),shown==ContentMode.Original,ready))
   QuickEditionSwitch.Request(ContentMode.Original);
  if(Choice(new Rect(x+w*.71f,y+h*.08f,w*.265f,h*.48f),Label(ContentMode.BlueEdition,"Blue"),shown==ContentMode.BlueEdition,ready&&Allowed(ContentMode.BlueEdition)))
   QuickEditionSwitch.Request(ContentMode.BlueEdition);
  string note=pending.HasValue?"Збереження та автоматичне завантаження того самого слота."
   :Allowed(ContentMode.BlueEdition)?"Повне DLC • автоматичне перезавантаження цього слота"
   :"Blue: активуй DLC у головному меню";
  if(art)HudArt.AlbumText(new Rect(x+w*.04f,y+h*.56f,w*.92f,h*.34f),note,false);else GUI.Label(new Rect(x+w*.025f,y+h*.56f,w*.95f,h*.4f),UiLocale.Tr(note),small);
  return true;
 }
}