using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;
using Project.Code.Core.Saves;
using Project.Code.Core.Services;
using Project.Code.Gameplay.Controllers;
using Project.Code.Gameplay.Configs;
using Project.Code.Gameplay.Data;
using Project.Code.Gameplay.Interactions;
using Project.Code.Gameplay.Interactions.Pickups;
using Project.Code.Gameplay.Player;
using Project.Code.Gameplay.Player.Controllers;
using Project.Code.Gameplay.Services;
using P=Project.Code.Gameplay.Controllers.ParameterType;
using U=UnityEngine.Object;
namespace Expanded;
[BepInPlugin("ua.kotamon.expanded","Recycling Empire","0.6.8")]
public class Mod:BasePlugin{
 internal const string Version="0.6.8";
 internal const int HookCount=19;
 internal static Mod Self;
 internal static int Hooks;
 public override void Load(){
  Self=this;
  try{
   string Digest(string file){using var stream=File.OpenRead(file);using var sha=System.Security.Cryptography.SHA256.Create();return Convert.ToHexString(sha.ComputeHash(stream));}
   string Root=Paths.GameRootPath;
   string asm=Digest(Path.Combine(Root,"GameAssembly.dll"));
   if(asm!="3EFDA9253C7C0A7CD746B8514C689F4490732550210B487F373B696BB8B97274"){
    Log.LogWarning("GameAssembly.dll is not supported ("+asm+"). Expanded disabled.");return;
   }
   string meta=Digest(Path.Combine(Root,"Kotamon_Data","il2cpp_data","Metadata","global-metadata.dat"));
   if(meta!="A506185C0818B509BDB95751B69B46A41B8CB38C8363F229752F398EA7CA68EA"){
    Log.LogWarning("global-metadata.dat is not supported ("+meta+"). Expanded disabled.");return;
   }
  }catch(Exception ex){Log.LogError(ex);return;}
  if(Array.IndexOf(Environment.GetCommandLineArgs(),"-expandedTest")>=0||File.Exists(Path.Combine(Paths.PluginPath,"Expanded.test"))){
   try{
    var sample=new Empire();sample.Begin(300);sample.Workshop=1;
    for(int i=0;i<50;i++){sample.Pickup(4,1,false);sample.Tick(1,4,50);}
    string dest=Path.Combine(Paths.ConfigPath,"ExpandedLab","smoke.json");sample.Save(dest);var copy=Empire.Load(dest);
    if(copy.Picked!=50||copy.Production!=5||copy.Open(4)!=true||copy.Open(4))throw new Exception("Unexpected state");
    Log.LogInfo("Runtime smoke passed: storage, production, manual collection, cache, persistence");
   }catch(Exception ex){Log.LogError(ex);}
  }
  var h=new Harmony("ua.kotamon.expanded");
  int count=0;
  void Hook(Type t,string m,string fn,bool before=false,string after=null){
   try{
    var original=AccessTools.DeclaredMethod(t,m)??throw new MissingMethodException(t.Name+"."+m);
    var action=new HarmonyMethod(typeof(Game),fn);
    h.Patch(original,before?action:null,before?(after==null?null:new HarmonyMethod(typeof(Game),after)):action);count++;
   }catch(Exception e){Log.LogError("Hook "+t.Name+"."+m+": "+e.Message);}
  }
  Hook(typeof(PlayerPickupController),"OnBehaviourStart","Start");
  Hook(typeof(PlayerPickupController),"OnBehaviourDestroy","Stop",true);
  Hook(typeof(PlayerPickupController),"HandleCommonMovedToBag","Collect");
  Hook(typeof(PlayerCollectionController),"RestoreCollection","Album");
  Hook(typeof(JunkZoneController),"Start","Zone");
  Hook(typeof(TrashCan),"Start","Can");
  Hook(typeof(SaveService),"ApplySlot","Slot");
  Hook(typeof(SaveService),"SaveSession","Flush");
  Hook(typeof(SaveService),"NewGame","NewGame",true);
  Hook(typeof(GameEventsService),"TrashCollected","Capture");
  Hook(typeof(PlayerPickupController),"OpenCardBox","BoxStart",true);
  Hook(typeof(GameEventsService),"CardBoxOpened","BoxEnd");
  Hook(typeof(GameEventsService),"TakeCard","NewCard");
  Hook(typeof(CardsSettings),"GetWeightedCard","Choose");
  Hook(typeof(ParametersService),"SumParameter","Change",true,"AfterChange");
  Hook(typeof(ParametersService),"GetUpgradeValueInt","Upgrade");
  Hook(typeof(PileGenerationConfig),"get_ItemCount","Size");
  Hook(typeof(JunkZoneController),"GetSpawnBatchSize","Batch");
  Hook(typeof(TrashCan),"CalculateDuration","DeliveryTime");
  Hooks=count;
  if(count!=HookCount){h.UnpatchSelf();Log.LogError("Incomplete hook set ("+count+"/"+HookCount+"). Expanded disabled.");return;}
  try{var drink=AccessTools.DeclaredMethod(typeof(GameEventsService),"EnergyDrinkUsed")??throw new MissingMethodException("EnergyDrinkUsed");h.Patch(drink,null,new HarmonyMethod(typeof(Game),"DrinkUsed"));Game.BeerHookReady=true;Log.LogInfo("Beer XP boost hook ready: EnergyDrinkUsed");}catch(Exception ex){Log.LogWarning("Beer XP boost unavailable: "+ex.Message);} MenuIntegration.Install(h); AlbumArtwork.Install(h); NativeDlcAudit.Install(h); AddComponent<Tablet>(); Log.LogInfo("Recycling Empire ready: "+Version+" • "+count+"/"+HookCount+" hooks • T");
 }
}
internal static class Game{
 internal static Empire E=new();
 internal static string PathName,SlotName="Завантаження";
 internal static PlayerPickupController Player;
 internal static PlayerCollectionController Book;
 internal static GameEventsService Events;
 internal static SaveService Saves;
 internal static TrashCan Bin;
 internal static List<JunkZoneController> Zones=new();
 internal static bool Active=>ModePolicy.Active(MenuIntegration.Enabled,Player&&PathName!=null,E.Started,E.PlayMode);
 internal static ParametersService Stats=>Player?Player._parametersService:null;
 internal static int Cash=>Stats?.GetValue(P.Money)??0;
 internal static System.Random Rand=new();
 internal static float NextBot,NextSave,NextRegen,NextSale,NextScan,NextDiag;
 internal static int Nearby=-1;
 static bool paying,crafting,targetPoolNoted,boxSession; static int boxCards; static string boxLast="";
 // Auto delivery context. The native delivery path is asynchronous, so the
 // duration may be requested after DestroyInteract has returned. A short-lived
 // window keyed by the bin pointer replaces the old [ThreadStatic] flag.
 static IntPtr autoBin; static float autoUntil; static int autoHits; static IntPtr glovePending; static float gloveDeadline,gloveWindow;
 // Delivery and auto-sale telemetry (shown by the manager diagnostics).
 internal static int Flights,SalesSeen,SaleTimeouts,Reconciled,UnresolvedOps;
 internal static float FlightRawSum,FlightFastSum;
 internal static int SaleLastAmount,SaleDelayMs,SalePayMs,SaleLastFlightMs;
 static float fullSince=-1,saleStart,saleWatch; static int saleCashBefore; static bool salePending;
 internal static bool CanSwitchSafely=>!salePending&&!boxSession&&!paying&&!crafting&&E.PendingOps()==0;
 internal static string LastError="",AutoReason="Завантаження",CollectReason="",SaleReason="";
 internal static void DeliveryTime(TrashCan __instance,ref float __result){
  if(ReleasePhase.FoundationOnly){if(Active)__result=E.BagFlight(__result);return;} if(!Active||autoBin==IntPtr.Zero||__instance.Pointer!=autoBin||Time.realtimeSinceStartup>autoUntil)return;
  float raw=__result<=0?0:__result;float fast=Empire.Flight(raw);
  Flights++;FlightRawSum+=raw;float ms=fast*1000f;FlightFastSum+=ms;SaleLastFlightMs=(int)ms;
  if(--autoHits<=0){autoBin=IntPtr.Zero;autoUntil=0f;}
  __result=fast;
 }
 internal static void WriteDiag(){
  try{
   if(PathName==null)return;
   var d=new DiagInfo{
    time=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),version=Mod.Version,profile=SlotName,slot=E.SlotIndex+1,
    edition=EmpireMode.Style,started=E.Started,profileVersion=E.Version,
    lastSave=E.LastSave,saveError=E.SaveError??"",lastError=LastError??"",auto=!ReleasePhase.FoundationOnly&&E.Auto,sale=!ReleasePhase.FoundationOnly&&E.Sale,autoStage=ReleasePhase.FoundationOnly?0:E.AutoStage,
    autoReason=AutoReason??"",saleReason=SaleReason??"",flightCount=Flights,flightAvgMs=Flights>0?(int)(FlightFastSum/Flights):0,
    flightRawAvgMs=Flights>0?(int)(FlightRawSum/Flights):0,saleCount=SalesSeen,saleLastAmount=SaleLastAmount,
    saleLastDelayMs=SaleDelayMs,saleLastPayMs=SalePayMs,saleLastFlightMs=SaleLastFlightMs,saleTimeouts=SaleTimeouts,
    reconciled=Reconciled,pendingOps=E.PendingOps(),needsCheck=E.NeedsCheck,journal=E.Journal!=null?E.Journal.Count:0,
    hooks=Mod.Hooks+"/"+Mod.HookCount
   };
   File.WriteAllText(Path.ChangeExtension(PathName,".diag.txt"),d.ToText(),new UTF8Encoding(false));
   File.WriteAllText(Path.Combine(Path.GetDirectoryName(PathName),"diagnostics.json"),d.ToJson(),new UTF8Encoding(false));
  }catch{}
 }
 internal static int RestoreDustPrice(CardInfo c)=>c==null?0:4+4*(int)c.Quality;
 internal static int RestoreGoodsSlot(){
  for(int i=0;i<E.Goods.Length;i++) if(E.Goods[i]>0) return i; return -1;
 }
 internal static void RestoreCard(CardInfo c,bool useGoods=false){
  if(ReleasePhase.FoundationOnly||c==null||c.Count<=0||Events==null||!Book||Book._isOpen||Book.IsSpecialCard(c)||c.Quality>=EQualityType.Ideal)return;
  int price=RestoreDustPrice(c);
  int goodsSlot=useGoods?RestoreGoodsSlot():-1;
  if(useGoods){ if(goodsSlot<0){E.Note("Потрібен виріб фабрики");return;} }
  else if(E.Dust<price){E.Note("Потрібно пилу: "+price);return;}
  int previous=Owned(c.Id);
  int oldQualityCount=StackCount(c.Id,c.Quality);
  int newQualityCount=StackCount(c.Id,(EQualityType)((int)c.Quality+1));
  var op=BeginOp("restore",c.Id,useGoods?1:price,previous,(int)c.Quality);
  if(op==null){E.Note("Збереження недоступне • операцію скасовано");return;}
  var old=new CardInfo{Set=c.Set,Id=c.Id,Quality=c.Quality,Count=1};
  var improved=new CardInfo{Set=c.Set,Id=c.Id,Quality=(EQualityType)((int)c.Quality+1),Count=1};
  bool ok=false;crafting=true;
  try{
   Events.TakeCard(improved);
   bool gotNew=Owned(old.Id)==previous+1 && StackCount(old.Id,improved.Quality)==newQualityCount+1;
   if(gotNew){
    Events.RemoveCard(old);
    bool removedOld=Owned(old.Id)==previous && StackCount(old.Id,old.Quality)==oldQualityCount-1;
    if(removedOld){
     if(useGoods) E.Goods[goodsSlot]=Math.Max(0,E.Goods[goodsSlot]-1);
     else E.Dust-=price;
     E.Restored++;E.Note("Картку відновлено");ok=true;
    }
    else if(Owned(old.Id)==previous+1) Events.RemoveCard(improved); // rollback attempt
   }
  }finally{crafting=false;}
  if(ok)EndOp(op);else AbortOp(op);
 }
 internal static JunkPickup TargetObject;static IntPtr pending;
 static float limit;
 static string lastError;
 internal static void Error(Exception ex){
  if(ex==null)return;
  LastError=ex.GetType().Name+": "+ex.Message;
  if(lastError!=ex.Message){lastError=ex.Message;Mod.Self?.Log.LogError(ex);}
  E.Note("Помилка • див. LogOutput.log");
  WriteDiag();
 }
 internal static int OtherOwned,OtherTotal,OtherFoils;
 internal static void Shared(){
  // The native album is shared by artwork because both editions use its IDs.
  // Never merge or mutate progress from ordinary slots on load.
  OtherOwned=OtherTotal=OtherFoils=0;
 }
 internal static void ClearMenuProfile(){
  if(Player)return;
  PathName=null;Saves=null;E=new();Book=null;Events=null;Catalog.Reset();ResetTransient();
 }
 internal static void Snapshot(){
  if(!Book||Book.Cards==null||Book._cardsSettings==null)return;
  var seen=new HashSet<int>();var foil=new HashSet<int>();var a=Book.Cards;
  for(int i=0;i<a.Count;i++){var c=a[i];if(c!=null&&c.Count>0){seen.Add(c.Id);if(c.Quality==EQualityType.Foil)foil.Add(c.Id);}}
  E.AlbumTotal=Book._cardsSettings.Cards.Length;E.AlbumOwned=seen.Count;E.AlbumFoils=foil.Count;
 }
 internal static bool SaveNow(){
  if(PathName==null)return false;
  try{E.Save(PathName);WriteDiag();return true;}
  catch(Exception ex){E.SaveError=ex.GetType().Name+": "+ex.Message;Error(ex);return false;}
 }
 internal static void Flush(){if(PathName!=null&&E.Dirty)SaveNow();}
 static void ResetTransient(){
  glovePending=IntPtr.Zero;gloveDeadline=gloveWindow=0;pending=IntPtr.Zero;TargetObject=null;autoBin=IntPtr.Zero;autoUntil=0;autoHits=0; boxSession=false;boxCards=0;boxLast="";
  NextBot=NextSave=NextRegen=NextSale=NextScan=NextDiag=0;Nearby=-1;
  fullSince=-1;salePending=false;SaleReason="";CollectReason="";AutoReason="Завантаження";
  Flights=0;SalesSeen=0;SaleTimeouts=0;Reconciled=0;UnresolvedOps=0;FlightRawSum=0;FlightFastSum=0;
  SaleLastAmount=0;SaleDelayMs=0;SalePayMs=0;SaleLastFlightMs=0;
 }
 internal static void Bind(SaveService s,int slot){
  if(!s||slot<0||slot>1||!EmpireMode.Owns(s))return;
  string key="RecyclingEmpire-"+slot;
  string path=Path.Combine(Paths.ConfigPath,"KotamonExpanded",key+".json");
  Saves=s;if(PathName==path)return;
  if(PathName!=null)Flush();
  PathName=null;E=new();SlotName=key;Catalog.Reset();
  try{E=Empire.Load(path);}
  catch(Exception ex){
   string moved=null;try{string dst=path+".corrupt-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");File.Move(path,dst);moved=dst;}catch{}
   E=new();E.SaveError=ex.Message;LastError=ex.Message;
   Mod.Self.Log.LogError("Profile "+key+" unreadable ("+ex.Message+")"+(moved!=null?"; moved to "+Path.GetFileName(moved):""));
  }
  PathName=path;E.SlotIndex=slot;if(E.PlayMode!=0){E.PlayMode=0;E.Dirty=true;}E.NeedsCheck=E.PendingOps()>0;Shared();ResetTransient();
  if(E.Recovered)E.Note("Профіль відновлено з резервної копії");
  if(E.Migrated)E.Note("Профіль оновлено: v"+E.LastMigrationFrom+" → v"+E.Version);
  if(E.Recovered)SaveNow();else WriteDiag();
  Mod.Self.Log.LogInfo("Profile "+key+" • mod "+Mod.Version+" • profile v"+E.Version+" • started="+E.Started+" • journal="+(E.Journal!=null?E.Journal.Count:0)+" pending="+E.PendingOps()+(E.Recovered?" • recovered":"")+(E.Migrated?" • migrated from v"+E.LastMigrationFrom:""));
 }
 internal static void Slot(SaveService __instance,int __0){try{Bind(__instance,__0);}catch(Exception ex){Error(ex);}}
 internal static void NewGame(SaveService __instance){
  try{
   if(!__instance||!EmpireMode.Owns(__instance)||__instance.globalSave==null)return;
   int slot=__instance.globalSave.SaveActive;if(slot<0||slot>1)return;
   string key="RecyclingEmpire-"+slot;
   string path=Path.Combine(Paths.ConfigPath,"KotamonExpanded",key+".json");
   if(PathName==path){E=new();PathName=null;}
   var moved=Empire.ArchiveProfile(path,"newgame-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
   Mod.Self.Log.LogInfo("New game in "+key+"; previous mod profile archived: "+moved.Length+" file(s)");
  }catch(Exception ex){Error(ex);}
 }
 internal static void Start(PlayerPickupController __instance){Player=__instance;try{Resolve();}catch(Exception ex){Error(ex);}}
 internal static void Resolve(){
  if(!Player)return;
  if(!Saves)Saves=U.FindObjectOfType<SaveService>();
  if(Saves&&Saves.globalSave!=null&&PathName==null)Bind(Saves,Saves.globalSave.SaveActive);
  if(!Book)Book=U.FindObjectOfType<PlayerCollectionController>();
  if(!Bin)Bin=U.FindObjectOfType<TrashCan>();
 }
 internal static void Stop(PlayerPickupController __instance){
  if(Player==null||Player.Pointer!=__instance.Pointer)return;
  AlbumArtwork.EndSession();Flush();Tablet.Close();Models.Clear();Player=null;Book=null;Events=null;Saves=null;PathName=null;E=new();Zones.Clear();Bin=null;ResetTransient();
 }
 internal static void Zone(JunkZoneController __instance){try{if(!Zones.Exists(z=>z&&z.Pointer==__instance.Pointer))Zones.Add(__instance);}catch(Exception ex){Error(ex);}}
 internal static void Can(TrashCan __instance){Bin=__instance;}
 internal static void Album(PlayerCollectionController __instance,GameEventsService __1){Book=__instance;Events=__1;}
 internal static void Capture(GameEventsService __instance){Events=__instance;}
 internal static bool BeerHookReady;
 internal static void DrinkUsed(GameEventsService __instance){
  try{if(!ReleasePhase.FoundationOnly||!Active||__instance==null)return;if(Events!=null&&Events.Pointer!=__instance.Pointer)return;E.CoreDrink();Mod.Self?.Log.LogInfo(E.CoreBeerActive()?"Beer XP boost activated: "+E.CoreBeerRemaining()+" s, +"+E.CoreBeerActivePower()+"% manual XP, reserve "+E.BeerChargeMilli:"Beer XP boost skipped: depleted reserve (native drink unchanged)");}catch(Exception ex){Error(ex);}
 }
 internal static void BoxStart(){ if(!Active)return; boxSession=true; boxCards=0; boxLast=""; }
static void BoxEnd(){
 try{
  if(!boxSession||!Active){boxSession=false;return;}
  boxSession=false;
  if(!ReleasePhase.FoundationOnly&&boxCards>0) E.Note("Коробка: карток "+boxCards+(string.IsNullOrEmpty(boxLast)?"":" • остання: "+boxLast));
  E.Dirty=true;
 }catch(Exception ex){Error(ex);}
}
static void NewCard(GameEventsService __instance,CardInfo __0){
  Events=__instance;
  try{
   if(!ReleasePhase.FoundationOnly&&__0!=null&&__0.Count>0 && boxSession){ boxCards+=__0.Count; var cd=Book?Book._cardsSettings.GetCardData(__0.Id):null; boxLast = cd!=null?(!string.IsNullOrEmpty(cd.CardData?.BlueName)?cd.CardData.BlueName:cd.name):("#"+__0.Id); }
   if(!Active||crafting||__0==null||__0.Count<=0)return;
   if(!ReleasePhase.FoundationOnly)E.Gain(12);
   int total=Owned(__0.Id);
   bool newCard=total==__0.Count;
   bool newFoil=__0.Quality==EQualityType.Foil&&FoilCount(__0.Id)==__0.Count;
   bool newQuality=!newCard&&StackCount(__0.Id,__0.Quality)==__0.Count;
   if(ReleasePhase.FoundationOnly){E.CoreCard(newCard,newFoil,newQuality);return;}
   if(newCard){E.Gain(20);E.Miss=0; if(!boxSession) E.Note("Нова картка");}
   else if(newFoil){E.Gain(12); if(!boxSession) E.Note("Нова фольга");}
   else if(newQuality){E.Gain(6); if(!boxSession) E.Note("Нова якість");}
  }catch(Exception ex){Error(ex);}
 }
 internal static int Owned(int id){
  if(!Book||Book.Cards==null)return 0;
  int n=0;var cards=Book.Cards;
  for(int i=0;i<cards.Count;i++){var c=cards[i];if(c!=null&&c.Id==id)n+=c.Count;}return n;
 }
 static int StackCount(int id,EQualityType q){
  if(!Book||Book.Cards==null)return 0;
  int n=0;var cards=Book.Cards;
  for(int i=0;i<cards.Count;i++){var c=cards[i];if(c!=null&&c.Id==id&&c.Quality==q)n+=c.Count;}return n;
 }
 static int FoilCount(int id){
  if(!Book||Book.Cards==null)return 0;
  int n=0;var cards=Book.Cards;
  for(int i=0;i<cards.Count;i++){var c=cards[i];if(c!=null&&c.Id==id&&c.Quality==EQualityType.Foil)n+=c.Count;}return n;
 }
 static int BestQuality(int id){
  if(!Book||Book.Cards==null)return -1;
  int best=-1;var cards=Book.Cards;
  for(int i=0;i<cards.Count;i++){var c=cards[i];if(c!=null&&c.Id==id&&c.Count>0&&(int)c.Quality>best)best=(int)c.Quality;}return best;
 }
 static bool IsOnlyBestCopy(CardInfo c){
  if(c==null||c.Count<=0)return false;
  int best=BestQuality(c.Id);if((int)c.Quality!=best)return false;
  return StackCount(c.Id,c.Quality)<=1;
 }
 internal static string BlockReason(CardInfo c){
  if(c==null)return "Картки немає.";
  if(c.Quality==EQualityType.Foil)return "Фольгу захищено від продажу та розбору.";
  int total=Owned(c.Id);
  if(total<=1)return "Останній примірник захищено.";
  if(c.Id==E.Target)return "Відстежувану картку захищено. Зніміть ціль, щоб розібрати або продати її.";
  if(IsOnlyBestCopy(c))return "Найкращий за якістю примірник захищено.";
  return null;
 }
 internal static void Choose(Il2CppSystem.Collections.Generic.List<PickupData> __0,Il2CppSystem.Collections.Generic.Dictionary<int,int> __1,ref PickupData __result){
  try{
   if(ReleasePhase.FoundationOnly||!Active||!E.Luck||__0==null||__1==null||!__result||CardsSettings.IsSpecialCard(__result))return;
   bool Has(int id)=>__1.ContainsKey(id)&&__1[id]>0;
   bool hasMissing=false; bool targetInPool=false; bool targetMissing=false;
   for(int i=0;i<__0.Count;i++){
    var d=__0[i]; if(!d||CardsSettings.IsSpecialCard(d)||d.CardData==null) continue;
    bool owned=Has(d.Id);
    if(!owned) hasMissing=true;
    if(E.Target!=0 && d.Id==E.Target){ targetInPool=true; targetMissing=!owned; }
   }
   if(!Has(__result.Id)){
    E.Miss=0; if(E.Target!=0 && __result.Id==E.Target) E.MissTarget=0; E.Dirty=true; return;
   }
   // duplicate result
   if(!hasMissing){ E.Dirty=true; return; } // nothing new possible in this pool
   E.Miss++; E.Dirty=true;
   if(E.Target!=0){
    if(targetInPool && targetMissing) { E.MissTarget++; targetPoolNoted=false; }
    else if(targetInPool && !targetMissing) { E.MissTarget=0; targetPoolNoted=false; }
    else if(!targetInPool){ if(!targetPoolNoted){ targetPoolNoted=true; E.Note("Цілі немає в цій групі випадіння • лічильник цілі збережено"); } }
   } else targetPoolNoted=false;
   bool forceTarget = targetInPool && targetMissing && E.MissTarget>=E.PityTarget();
   bool forceAny = E.Miss>=E.PityAny();
   if(!forceTarget && !forceAny){
    // soft pity before hard guarantee
    int chance = E.Miss*5 + Empire.CardChanceBonus(E.Skills[2]) + E.Power(1) + ((E.Research&1)!=0?4:0);
    if(Rand.Next(100) >= chance) return;
   }
   PickupData pick=null; int total=0;
   for(int i=0;i<__0.Count;i++){
    var d=__0[i]; if(!d||Has(d.Id)||CardsSettings.IsSpecialCard(d)||d.CardData==null) continue;
    if(forceTarget){ if(d.Id==E.Target){ pick=d; break; } continue; }
    int w = 1 + E.Skills[4]*(int)d.CardData.Rarity;
    if(E.Target!=0 && d.Id==E.Target) w += 10 + E.Power(1);
    total+=w; if(Rand.Next(total)<w) pick=d;
   }
   if(pick){
    __result=pick; E.Miss=0;
    if(E.Target!=0 && pick.Id==E.Target) E.MissTarget=0;
    E.Note(forceTarget?"Колекціонер • ціль знайдено":"Колекціонер • нова картка");
   }
  }catch(Exception ex){Error(ex);}
 }
 // ---- Exchange journal (SAVE-03) ----
 internal static JournalOp BeginOp(string kind,int item,int amount,int ownedBefore=0,int levelBefore=0){
  if(PathName==null)return null;
  var op=new JournalOp{Id=++E.NextOp,Kind=kind,Item=item,Amount=amount,CashBefore=Cash,DustBefore=E.Dust,StockBefore=(item>=0&&item<5)?E.Stock[item]:0,OwnedBefore=ownedBefore,LevelBefore=levelBefore,BeforeState=E.StateHash(),Stamp=DateTime.Now.ToString("HH:mm:ss")};
  if(E.Journal==null)E.Journal=new List<JournalOp>();
  E.Journal.Add(op);
  if(!SaveNow()){E.Journal.Remove(op);return null;}
  return op;
 }
 internal static void EndOp(JournalOp op){
  if(op==null)return;
  op.Confirmed=true;op.Recovered=false;E.Dirty=true;SaveNow();
 }
 internal static void AbortOp(JournalOp op){
  if(op==null)return;
  E.Journal.Remove(op);E.Dirty=true;SaveNow();
 }
 static OpSnapshot Snap(JournalOp op){
  var s=new OpSnapshot{StateHash=E.StateHash(),Dust=E.Dust,Cash=Cash};
  if(op.Item>=0&&op.Item<5)s.Stock=E.Stock[op.Item];
  if(op.Kind!="buy"&&op.Kind!="point-exchange"&&Book&&Book.Cards!=null){
   var cards=Book.Cards;
   for(int i=0;i<cards.Count;i++){
    var c=cards[i];if(c==null||c.Id!=op.Item)continue;
    if(c.Count>0)s.Owned+=c.Count;
    if((int)c.Quality>s.Level)s.Level=(int)c.Quality;
   }
  }
  return s;
 }
 static bool AdjustCash(int amount){
  var s=Stats;if(s==null||!s.IsReady)return false;
  int before=Cash;paying=true;
  try{s.SumParameter(P.Money,amount);return Cash==before+amount;}
  catch(Exception ex){Error(ex);return false;}
  finally{paying=false;}
 }
 internal static void Reconcile(){
  if(!E.NeedsCheck)return;
  if(Stats==null||!Stats.IsReady)return;
  bool cardOps=E.Journal!=null&&E.Journal.Exists(o=>o!=null&&!o.Confirmed&&o.Kind!="buy"&&o.Kind!="point-exchange");
  if(cardOps&&!Book)return;
  E.NeedsCheck=false;
  bool processed=false;int fixedCount=0,unresolved=0;
  if(E.Journal!=null)for(int i=0;i<E.Journal.Count;i++){
   var op=E.Journal[i];if(op==null||op.Confirmed)continue;
   processed=true;
   var fix=Empire.Decide(op,Snap(op));
   switch(fix){
    case Fix.Flag:unresolved++;LastError="Неоднозначна операція обміну ОН";E.Note("Перевірте журнал обміну ОН");break;
    case Fix.RefundDust:E.Dust+=op.Amount;E.Note("Повернення пилу: "+op.Amount);fixedCount++;break;
    case Fix.GrantDust:E.Dust+=op.Amount;E.Note("Нараховано пил: "+op.Amount);fixedCount++;break;
    case Fix.RefundCash:
     if(AdjustCash(op.Amount)){E.Note("Повернення $"+op.Amount);fixedCount++;}
     else{unresolved++;LastError="Не вдалося повернути $"+op.Amount+" ("+op.Kind+")";}
     break;
    case Fix.PayCash:
     if(AdjustCash(op.Amount)){E.Note("Виплата $"+op.Amount);fixedCount++;}
     else{unresolved++;LastError="Не вдалося виплатити $"+op.Amount+" ("+op.Kind+")";E.Note("Виплата $"+op.Amount+" не виконано");}
     break;
   }
   op.Confirmed=true;op.Recovered=true;
  }
  Reconciled+=fixedCount;UnresolvedOps=unresolved;
  if(processed){E.Dirty=true;SaveNow();}
  if(fixedCount>0||unresolved>0)Mod.Self.Log.LogInfo("Journal reconciled: "+fixedCount+" fixed, "+unresolved+" unresolved");
  WriteDiag();
 }
 internal static void Craft(PickupData d,bool foil=false){
  if(ReleasePhase.FoundationOnly||!d||Events==null||!Book||(!foil&&Owned(d.Id)!=0)||Book._isOpen||CardsSettings.IsSpecialCard(d))return;
  int price=E.Cost((int)d.CardData.Rarity)*(foil?5:1);if(E.Dust<price)return;
  int old=Owned(d.Id);
  var op=BeginOp("craft",d.Id,price,old,0);
  if(op==null){E.Note("Збереження недоступне • створення скасовано");return;}
  bool ok=false;crafting=true;
  try{
   var c=new CardInfo{Set=d.CardData.SetType,Id=d.Id,Quality=foil?EQualityType.Foil:EQualityType.Good,Count=1};
   Events.TakeCard(c);
   if(Owned(d.Id)>old){E.Dust-=price;E.Crafted++;E.Gain(45);E.Note("Картку створено");ok=true;}
   else E.Note("Отримання не підтверджено");
  }finally{crafting=false;}
  if(ok)EndOp(op);else AbortOp(op);
 }
 internal static int RecycleDust(CardInfo c){ if(!Book||c==null) return 0; var d=Book._cardsSettings.GetCardData(c.Id); if(!d||d.CardData==null) return 0; return 2+3*(int)d.CardData.Rarity; }
 internal static int SafeRecycleCount(CardInfo c){
  if(c==null||c.Count<=1) return 0;
  if(BlockReason(c)!=null) return 0;
  // keep at least 1 in this stack; also keep total safe (BlockReason already covers last/best/target/foil)
  return c.Count-1;
 }
 internal static void Recycle(CardInfo c,int max=1){
  if(ReleasePhase.FoundationOnly||!Book||Events==null||Book._isOpen||c==null||c.Count<2)return;
  int n=RecycleDust(c); if(n<=0) return;
  int done=0; int want=Math.Max(1,max);
  for(int i=0;i<want;i++){
   if(c.Count<2) break;
   string blocked=BlockReason(c); if(blocked!=null){ if(done==0) E.Note(blocked); break; }
   int old=Owned(c.Id);
   var op=BeginOp("recycle",c.Id,n,old,(int)c.Quality);
   if(op==null){ if(done==0) E.Note("Збереження недоступне • операцію скасовано"); break; }
   Events.RemoveCard(new CardInfo{Set=c.Set,Id=c.Id,Quality=c.Quality,Count=1});
   if(Owned(c.Id)==old-1){ E.Dust+=n; done++; EndOp(op); }
   else { AbortOp(op); E.Note("Розбір не підтверджено"); break; }
  }
  if(done>0) E.Note("Розібрано: "+done+" • +"+(done*n)+" пилу");
 }
 internal static void Change(ParametersService __instance,P __0,ref float __1,out int __state){
  __state=-1;
  if(!Active||paying)return;
  if(ReleasePhase.FoundationOnly){
   if(__0==P.Money&&__1>0){
    if(Stats!=null&&__instance!=null&&Stats.Pointer==__instance.Pointer&&__instance.IsReady)__state=Cash;
    __1=(float)Math.Min(2147483520d,Math.Floor((double)__1*E.CoreIncomeFactor(__1)));
   }
   if(__0==P.Energy&&__1<0){bool low=false;try{if(Stats!=null&&__instance!=null&&Stats.Pointer==__instance.Pointer&&Stats.IsReady){float cap=Stats.GetUpgradeValue(P.EnergyLevel),cur=Stats.GetValueFloat(P.Energy);low=cap>0&&cap<=10000&&cur>=0&&cur<=cap*.25f;}}catch{}float fullness=0;try{if(Player&&Player._activeBag&&Stats!=null){int n=Stats.GetUpgradeValueInt(P.BagLevel);if(n>0)fullness=(float)Player._activeBag.Count/n;}}catch{}__1*=E.GearEnergyFactor(low,fullness);}
   return;
  }
  if(__0==P.Money&&__1>0)__1=(float)Math.Floor(__1*(1+E.SkillPower(1)*.1f));
  if(__0==P.Energy&&__1<0&&E.Regen)__1*=Math.Max(0,1-E.Power(6)*.09f-E.SkillPower(0)*.06f-(E.Level[6]==5&&E.Skills[0]>=5?1:0));
 }
 internal static void AfterChange(ParametersService __instance,P __0,float __1,int __state){
  if(!ReleasePhase.FoundationOnly||__state<0||!Active||paying||__0!=P.Money||__1<=0||Stats==null||__instance==null||Stats.Pointer!=__instance.Pointer)return;
  try{long earned=(long)Cash-__state;if(earned>0)E.CoreRevenue((int)Math.Min(earned,Math.Min(int.MaxValue,(double)__1)));}catch(Exception ex){Error(ex);}
 }
 internal static void Size(ref int __result){if(!ReleasePhase.FoundationOnly&&Active&&E.PileSize>0)__result=E.MoreItems(__result);}
 internal static void Batch(ref int __result){if(!ReleasePhase.FoundationOnly&&Active&&E.PileSpeed>0&&__result>0)__result+=Math.Min(8,E.PileSpeed);}
 internal static void Upgrade(P __0,ref int __result){
  if(Active&&__0==P.BagLevel&&__result>0)__result=ReleasePhase.FoundationOnly?E.FullBagCapacity(__result):__result+E.Power(4)*2+Empire.BagBonus(E.Skills[0]);
 }
 internal static bool Pay(int value){
  var s=Stats;if(s==null||!s.IsReady||Cash+value<0){E.Note("Недостатньо коштів");return false;}
  int before=Cash;paying=true;try{s.SumParameter(P.Money,value);return Cash==before+value;}finally{paying=false;}
 }
 internal static void Collect(PlayerPickupController __instance,Pickup __0){
  try{
   if(!Active||Player.Pointer!=__instance.Pointer)return;
   if(ReleasePhase.FoundationOnly){
    int category=-1;
    try{
     var d=__0?__0.Data:null;
     if(d&&d.Type==EPickupType.Junk&&d.JunkType==EJunkType.Common)category=d.GalleryCategory switch{
      GalleryCategory.Cans=>0,GalleryCategory.Bottles=>1,GalleryCategory.Cartons=>2,GalleryCategory.Preserves=>3,GalleryCategory.Food=>4,GalleryCategory.SnacksAndFastFood=>5,GalleryCategory.Dishes=>6,GalleryCategory.Medicine=>7,GalleryCategory.Construction=>8,GalleryCategory.Misc=>9,_=>-1};
    }catch(Exception ex){Error(ex);}
    bool extra=__0!=null&&glovePending==__0.Pointer;
    if(extra){glovePending=IntPtr.Zero;gloveWindow=0;E.GloveConfirm();E.CoreAssistPickup();return;}
    else if(category>=0){bool ready=E.GloveReady();E.GloveManualPickup();if(ready&&E.GloveReady()&&glovePending==IntPtr.Zero)gloveWindow=Time.time+1.5f;}
    E.CorePickup(category);return;
   }
   bool bot=__0!=null&&pending==__0.Pointer&&Time.time<=limit;
   if(bot){pending=IntPtr.Zero;TargetObject=null;}
   int kind=__0&&__0.Data?(int)((uint)__0.Data.GalleryCountId%5):Rand.Next(5);
   E.Pickup(Nearby,kind,bot);
   for(int i=0;i<7;i++)if(E.Level[i]>0){if(E.Module[i]==2&&Rand.Next(50)==0)E.Dust++;if(E.Affix[i]==0&&Rand.Next(12)==0)E.AddStock(kind,1);if(E.Affix[i]==1&&Rand.Next(30)==0)E.Dust++;if(E.Affix[i]==2&&Rand.Next(4)==0)E.Gain(1);}
  }catch(Exception ex){Error(ex);}
 }
 internal static void GloveTick(float now){
  if(glovePending!=IntPtr.Zero){if(now>gloveDeadline)glovePending=IntPtr.Zero;else return;}
  if(!E.GloveReady()||now>gloveWindow||gloveWindow<=0||!Application.isFocused||Cursor.lockState!=CursorLockMode.Locked||!Player._activeBag||!Player._activeBag.HaveSpace||!Player.CanCollectCommonJunk()||!Player.CanStartCommonPickup())return;
  gloveWindow=0;
  var cam=Camera.main;if(!cam)return;
  var origin=cam.transform.position;var forward=cam.transform.forward;float range=E.GloveRangeCm()/100f,best=float.MaxValue;
  JunkPickup pick=null;
  foreach(var z in Zones){
   if(!z||!z.IsOpen||z.JunkPickups==null)continue;
   var items=z.JunkPickups;
   for(int i=0;i<items.Count;i++){
    var item=items[i];if(!item||item._isTaken||!item.gameObject.activeInHierarchy)continue;
    var d=item.Data;if(!d||d.Type!=EPickupType.Junk||d.JunkType!=EJunkType.Common)continue;
    if(E.GloveGrade==6&&E.GloveCategory>=0&&(int)d.GalleryCategory!=E.GloveCategory)continue;
    var delta=item.transform.position-origin;float dist=delta.magnitude;
    float score=E.GlovePriority((int)d.GalleryCategory)?dist*.25f:dist;if(dist<.05f||dist>range||score>=best||Vector3.Dot(forward,delta/dist)<.6f)continue;
    if(!Physics.Raycast(origin,delta/dist,out RaycastHit hit,dist+.4f)||!hit.transform)continue;
    var target=hit.transform.GetComponentInParent<JunkPickup>();if(!target||target.Pointer!=item.Pointer)continue;
    best=score;pick=item;
   }
  }
  if(!pick)return;
  glovePending=pick.Pointer;gloveDeadline=now+3;
  if(!Player.Pick(pick,true)&&glovePending!=IntPtr.Zero)glovePending=IntPtr.Zero;
 }
 internal static float Distance(Vector3 a,Vector3 b){float x=a.x-b.x,y=a.y-b.y,z=a.z-b.z;return (float)Math.Sqrt(x*x+y*y+z*z);}
 internal static int Existing()=>Math.Min(2200,(Book?Book.Cards?.Count??0:0)*15+Math.Min(1200,Player._takenJunkCount/3));
 static void Reason(){
  if(!Player._activeBag)AutoReason=CollectReason;
  else if(!Player._activeBag.HaveSpace&&SaleReason.Length>0)AutoReason=SaleReason;
  else if(CollectReason.Length>0)AutoReason=CollectReason;
  else AutoReason=SaleReason.Length>0?SaleReason:"Працює";
 }
 internal static void Tick(){
  if(!Player||!Player.gameObject.activeInHierarchy)return;
  if(PathName==null){if(Time.time>=NextSave){NextSave=Time.time+3;Resolve();}return;}
  if(!Active||Tablet.Open||Time.deltaTime<=0)return;
  float now=Time.time,rt=Time.realtimeSinceStartup;
  // Payout watch runs before any other income so the delta belongs to the sale.
  if(salePending){
   if(Cash>saleCashBefore){
    SaleLastAmount=Cash-saleCashBefore;SalePayMs=(int)((rt-saleStart)*1000f);SaleDelayMs=(int)(Math.Max(0f,saleStart-fullSince)*1000f);
    SalesSeen++;salePending=false;fullSince=-1;WriteDiag();
   }else if(rt>saleWatch){salePending=false;SaleTimeouts++;LastError="Виплату за мішок не підтверджено за 12 с";WriteDiag();}
  }
  if(now>=NextSave){NextSave=now+12;Flush();Snapshot();}
  if(now>=NextDiag){NextDiag=now+5;WriteDiag();}
  if(ReleasePhase.FoundationOnly){
   // Recover an old in-flight exchange if needed, but never start new deferred operations.
   if(E.NeedsCheck)Reconcile();
   AutoReason=CollectReason=SaleReason="Призупинено до наступного етапу";
   E.CoreTick(Math.Min(.2f,Time.deltaTime)); GloveTick(now);
   return;
  }
  if(now>=NextScan){
   NextScan=now+1;Zones.RemoveAll(z=>!z);Nearby=-1;float best=float.MaxValue;
   foreach(var z in Zones)if(z.IsOpen){float dist=Distance(Player.transform.position,z.transform.position);if(dist<best){best=dist;Nearby=z.Id;}}
   if(E.EliteRemaining>0&&!Zones.Exists(z=>z.IsOpen&&z.Id==E.EliteZone))E.EliteZone=Nearby;
   if(E.Found>=E.Goal&&!Zones.Exists(z=>z.IsOpen&&z.Id==E.CacheZone))E.CacheZone=Nearby;
  }
  if(E.NeedsCheck)Reconcile();
  int pointsBefore=E.Points;
  E.Tick(Math.Min(.2f,Time.deltaTime),Nearby,Cash);
  if(E.Points!=pointsBefore)Flush(); // new reward point (badge, research, contract)
  if(E.AutoTrade&&E.Seconds>E.NextTrade){
   E.NextTrade=E.Seconds+8;
   for(int i=0;i<5;i++){
    int n=E.Surplus(i);if(n<=0)continue;int value=n*E.Price(i);
    var op=BeginOp("buy",i,value);if(op==null)break;
    if(Pay(value)){E.Stock[i]-=n;E.AddIncome(value);EndOp(op);}else AbortOp(op);
   }
  }
  Models.Tick();
  if(now>=NextRegen&&E.Regen&&E.Power(6)>0){
   NextRegen=now+1;float cap=Stats.GetUpgradeValue(P.EnergyLevel),cur=Stats.GetValueFloat(P.Energy);
   if(cap>cur&&cap<=10000)Stats.SumParameter(P.Energy,Math.Min(cap-cur,E.Power(6)+E.SkillPower(0)+((E.Research&4)!=0?2:0)));
  }
  CollectReason="";SaleReason="";
  if(!Player.WorldPickupsRestored){CollectReason="Завантаження світу";Reason();return;}
  if(Player._isOpeningCardBox){CollectReason="Відкривається коробка";Reason();return;}
  if(Book&&(Book._isOpen||Book.IsCardPreviewActive)){CollectReason="Альбом відкрито";Reason();return;}
  if(!Player._activeBag){CollectReason="Немає мішка";Reason();return;}
  var bag=Player._activeBag;bool full=!bag.HaveSpace;
  bool saleReady=E.Sale&&E.AutoStage>=4&&E.Level[5]>0;
  if(full){
   if(fullSince<0)fullSince=rt;
   if(!E.Sale)SaleReason="Автопродаж мішків вимкнено";
   else if(E.AutoStage<4)SaleReason="Продаж • потрібен етап 4";
   else if(E.Level[5]<=0)SaleReason="Продаж • потрібен термінал продажу";
   else if(!Bin)SaleReason="Термінал продажу не знайдено";
   else if(now<NextSale)SaleReason="Очікування термінала";
   else if(!TrashCan.HasInteractableBagInHands())SaleReason="Мішок у руках не для продажу";
   else{
    NextSale=now+Math.Max(1,6-E.Power(5)-((E.Research&8)!=0?2:0));
    saleCashBefore=Cash;saleStart=rt;salePending=true;saleWatch=rt+12f;SaleLastFlightMs=0;SaleDelayMs=(int)(Math.Max(0f,rt-fullSince)*1000f);
    autoBin=Bin.Pointer;autoUntil=rt+2f;autoHits=3;fullSince=-1;
    try{Bin.DestroyInteract(Player.Cast<IPickupControllerCC>());}catch(Exception ex){autoBin=IntPtr.Zero;autoUntil=0;salePending=false;Error(ex);}
    SaleReason="Відправлення мішка…";Reason();return;
   }
  }
  if(!E.Auto){CollectReason="Автозбір вимкнено";Reason();return;}
  if(E.AutoStage<1){CollectReason="Потрібен етап 1";Reason();return;}
  if(full){CollectReason="Мішок повний";Reason();return;}
  if(now<NextBot){CollectReason="Пауза збору";Reason();return;}
  NextBot=now+Math.Max(.22f,1.55f-.1f*E.AutoStage-.08f*E.Power(2)-.05f*E.SkillPower(3)-.04f*E.Restore);
  if(pending!=IntPtr.Zero&&now<limit||!Player.CanCollectCommonJunk()||!Player.CanStartCommonPickup()){CollectReason=pending!=IntPtr.Zero&&now<limit?"Предмет у дорозі":"Збір недоступний";Reason();return;}
  JunkPickup pick=null;
  float range=1.6f+(E.AutoStage>=2?2:0)+E.Power(2)+E.SkillPower(0)*.4f+E.Expansion+((E.Research&16)!=0?2:0);
  if(E.AutoStage>=5&&E.Level[3]>0)range+=E.Power(3)*E.AutoStage;
  float score=float.MaxValue;
  foreach(var z in Zones){
   if(!z.IsOpen)continue;var items=z.JunkPickups;if(items==null)continue;
   int n=items.Count;if(n==0)continue;int first=Rand.Next(n);
   for(int j=0;j<Math.Min(n,120);j++){
    var item=items[(first+j)%n];if(!item||item._isTaken||!item.gameObject.activeInHierarchy)continue;
    float dist=Distance(Player.transform.position,item.transform.position);if(dist>range)continue;
    var d=item.Data;if(!d||d.JunkType!=EJunkType.Common)continue;
    int type=(int)((uint)d.GalleryCountId%5);
    if(E.RobotMode==1&&type==E.Order||E.RobotMode==2&&type==E.Focus)dist*=.05f;
    if(dist<score){score=dist;pick=item;}
   }
  }
  TargetObject=pick;
  if(pick){pending=pick.Pointer;limit=now+2;if(!Player.Pick(pick,true))pending=IntPtr.Zero;CollectReason="Збір";}
  else CollectReason="Немає цілей у радіусі";
  Reason();
 }
}
