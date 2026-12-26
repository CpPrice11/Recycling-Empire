using System;
using HarmonyLib;
using Project.Code.Core.Saves;
using Project.Code.Gameplay.Configs;
using Project.Code.Gameplay.Services;
using UnityEngine;

namespace Expanded;

internal static class NativeDlcAudit {
 static IntPtr previousSession;
 static float next;
 static string last="";
 static int reports;
 internal static void Install(Harmony harmony){
  try{
   foreach(string name in new[]{"CheckCards","CheckCollectedFigures","CheckCosplayDelivered"}){
    var method=AccessTools.DeclaredMethod(typeof(AchievementsService),name);
    if(method!=null)harmony.Patch(method,postfix:new HarmonyMethod(typeof(NativeDlcAudit),nameof(AfterNativeCheck)));
   }
   Mod.Self.Log.LogInfo("Native DLC: read-only card, figure and cosplay achievement audit installed");
  }catch(Exception ex){Mod.Self.Log.LogWarning("Native DLC achievement audit: "+ex.Message);}
 }
 static void AfterNativeCheck(System.Reflection.MethodBase __originalMethod){
  if(!EmpireMode.Active||!Game.Saves||reports>=24)return;
  try{
   reports++;
   Mod.Self.Log.LogInfo("Native DLC check: "+__originalMethod.Name+"; mode="+Game.Saves.Mode+"; Blue="+AchievementsService.IsBlueEdition);
  }catch(Exception ex){Mod.Self.Log.LogWarning("Native DLC audit: "+ex.Message);}
 }
 internal static void Tick(){
  if(!EmpireMode.Active||!Game.Player||!Game.Saves||Game.Saves.SessionSave==null){previousSession=IntPtr.Zero;last="";reports=0;return;}
  if(Time.realtimeSinceStartup<next)return;next=Time.realtimeSinceStartup+5f;
  try{
   var save=Game.Saves.SessionSave;
   if(previousSession!=save.Pointer){previousSession=save.Pointer;last="";reports=0;}
   var config=AlbumArtwork.FindConfig();
   var dialogue=EditionArtwork.FirstCaseDialogue;
   string current="mode="+Game.Saves.Mode+"; native achievement Blue="+AchievementsService.IsBlueEdition+
    "; cards="+(save.cards?.Count??0)+"; foil IDs="+(save.foilCardIds?.Count??0)+
    "; figure definitions="+(config?.CollectibleSettings?.Collectibles?.Length??0)+
    "; native Blue figure definitions="+(EditionArtwork.BlueFigures?.Length??0)+
    "; case spawned="+save.caseSpawnedCount+"; case delivered="+save.caseDeliveredCount+
    "; can spawn cosplay case="+Game.Saves.CanSpawnCases+"; configured cases="+(config?.Case?.MaxSpawnCount??0)+
    "; alternate dialogue episodes="+(dialogue?.Episodes?.Length??0);
   if(current!=last){last=current;Mod.Self.Log.LogInfo("Native DLC audit: "+current);}
  }catch(Exception ex){if(last!="error"){last="error";Mod.Self.Log.LogWarning("Native DLC audit unavailable: "+ex.Message);}}
 }
}
