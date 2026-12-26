using System;
using System.Collections.Generic;
using HarmonyLib;
using I2.Loc;
using Project.Code.Gameplay.Interactions;
using Project.Code.Gameplay.Player.Controllers;
using TMPro;
using UnityEngine;

namespace Expanded;

// Localize actual native text layers before a card render is baked, as well
// as visible live cards. Never change the global language, card IDs, or saves.
internal static class CardLanguage {
 static readonly Dictionary<IntPtr,(int id,string language)> visible=new();
 static int reports;
 static bool warned;
 internal static void Reset(){visible.Clear();reports=0;warned=false;}
 static bool Ukrainian=>CardLanguagePolicy.IsUkrainian(LocalizationManager.CurrentLanguageCode,LocalizationManager.CurrentLanguage);
 internal static void Install(Harmony harmony){
  try{
   int count=0;
   foreach(var method in AccessTools.GetDeclaredMethods(typeof(CardItem))){
    if(method.Name!="SetView"&&method.Name!="RefreshLocalizedTextForBake")continue;
    harmony.Patch(method,postfix:new HarmonyMethod(typeof(CardLanguage),nameof(AfterCardView)));count++;
   }
   var sticker=AccessTools.DeclaredMethod(typeof(BlueCardSticker),"RefreshLabel");
   if(sticker!=null){harmony.Patch(sticker,postfix:new HarmonyMethod(typeof(CardLanguage),nameof(AfterSticker)));count++;}
   Mod.Self.Log.LogInfo("Card language: native localized text hooks "+count);
  }catch(Exception e){Mod.Self.Log.LogWarning("Card language hook: "+e.Message);}
 }
 static void AfterCardView(CardItem __instance)=>Refresh(__instance);
 static void AfterSticker(BlueCardSticker __instance){
  if(!__instance||!EmpireMode.Active)return;
  try{
   if(!Ukrainian||!__instance._localize||!__instance._label)return;
   var term=__instance._localize.Term;
   string text=Translate(__instance._localize);
   if(string.IsNullOrEmpty(text)&&term!=null&&term.IndexOf("card_name_",StringComparison.OrdinalIgnoreCase)>=0)
    text=CardLanguagePolicy.LocalizedName(term,__instance._label.text);
   if(!string.IsNullOrEmpty(text)&&text!=__instance._label.text)__instance._label.text=text;
  }catch(Exception ex){if(!warned){warned=true;Mod.Self.Log.LogWarning("Card sticker language: "+ex.Message);}}
 }
 static string Translate(Localize text){
  if(!text)return null;
  text.GetFinalTerms(out string primary,out string secondary);
  foreach(string term in new[]{primary,text.Term,text.mTerm}){
   if(string.IsNullOrWhiteSpace(term))continue;
   string translated=LocalizationManager.GetTranslation(term,overrideLanguage:LocalizationManager.CurrentLanguage);
   if(CardLanguagePolicy.HasUkrainianText(translated))return translated;
  }
  return null;
 }
 static void Apply(Localize localize,bool name,int id){
  if(!localize)return;
  // I2 supplies its native font and formatting, then explicit language
  // lookup protects against stale cached English translations on a new view.
  localize.OnLocalize(true);
  var world=CardItem.GetWorldText(localize);
  if(!world)return;
  string translated=Translate(localize);
  bool official=!string.IsNullOrEmpty(translated);
  if(!official&&name)translated=CardLanguagePolicy.LocalizedName(localize.Term,world.text);
  if(!string.IsNullOrEmpty(translated)){
   if(world.text!=translated)world.text=translated;
   // Only show an official translated native name layer. A fallback name
   // must not be painted over a baked title when the layer was disabled.
   if(name&&official)CardItem.SetWorldTextVisible(localize,true);
  }
  if(name&&reports<12){
   reports++;
   Mod.Self.Log.LogInfo("Card language: id="+id+"; code="+LocalizationManager.CurrentLanguageCode+
    "; name term="+localize.Term+"; official Ukrainian="+official+
    "; world visible="+world.gameObject.activeInHierarchy+"; Cyrillic="+CardLanguagePolicy.HasUkrainianText(world.text));
  }
 }
 internal static void Refresh(CardItem card){
  if(!card||!EmpireMode.Active)return;
  try{
   if(!Ukrainian)return;
   var info=card.CardInfo;
   if(info==null||info.Id==0||info.Count<=0)return;
   Apply(card._nameText,true,info.Id);Apply(card._descText,false,info.Id);
   if(card._blueSticker)AfterSticker(card._blueSticker);
   visible[card.Pointer]=(info.Id,LocalizationManager.CurrentLanguageCode);
  }catch(Exception ex){
   if(!warned){warned=true;Mod.Self.Log.LogWarning("Card language refresh: "+ex.Message);}
  }
 }
 internal static void RefreshVisible(PlayerCollectionController book){
  if(!book||!EmpireMode.Active||!Ukrainian)return;
  try{
   string language=LocalizationManager.CurrentLanguageCode;
   void One(CardItem card){
    if(!card||!card.gameObject.activeInHierarchy)return;
    var info=card.CardInfo;if(info==null||info.Id==0||info.Count<=0)return;
    if(visible.TryGetValue(card.Pointer,out var last)&&last.id==info.Id&&last.language==language){
     var label=card._nameText?CardItem.GetWorldText(card._nameText):null;
     if(label&&CardLanguagePolicy.HasUkrainianText(label.text)){if(card._blueSticker)AfterSticker(card._blueSticker);return;}
    }
    Refresh(card);
   }
   if(book.IsCardDetailActive){
    var detail=book._view?book._view.CardDetailWidget:null;
    if(detail&&detail._cardWidgets!=null)foreach(var widget in detail._cardWidgets)if(widget)One(widget.CardItem);
   }else{
    if(book._activeCardItems!=null)foreach(var card in book._activeCardItems)One(card);
    if(book._otherPageCards!=null)foreach(var card in book._otherPageCards)One(card);
   }
   if(visible.Count>2048)visible.Clear();
  }catch(Exception ex){if(!warned){warned=true;Mod.Self.Log.LogWarning("Card language visible: "+ex.Message);}}
 }
}