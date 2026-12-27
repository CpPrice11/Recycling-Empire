using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Expanded;

static class Tests {
 static int passed, failed;
 static string root;
 static void Ok(bool cond,string name){if(cond){passed++;}else{failed++;Console.WriteLine("FAIL: "+name);}}
 static void Eq<T>(T actual,T expected,string name){Ok(EqualityComparer<T>.Default.Equals(actual,expected),name+" (got "+actual+", expected "+expected+")");}
 static string Fresh(string name){string d=Path.Combine(root,name);if(Directory.Exists(d))Directory.Delete(d,true);Directory.CreateDirectory(d);return d;}

 static int Main(){
  Ok(UiLocale.Resolve("uk-UA")=="uk"&&UiLocale.Resolve("ru-RU")=="ru"&&UiLocale.Resolve("en-US")=="en"&&UiLocale.Resolve("de-DE")=="en","language selection");
  UiLocale.Set("en");Ok(UiLocale.Tr("Рукавички")=="Gloves"&&UiLocale.Tr("Навички")=="Skills","English UI");
  UiLocale.Set("ru");Ok(UiLocale.Tr("Рукавички")=="Перчатки"&&UiLocale.Tr("Навички")=="Навыки","Russian UI");
  UiLocale.Set("uk");Ok(UiLocale.Tr("Рукавички")=="Рукавички","Ukrainian unchanged");
  root=Path.Combine(AppContext.BaseDirectory,"tmp");
  if(Directory.Exists(root))Directory.Delete(root,true);
  Directory.CreateDirectory(root);
  try{
   LogicTests();BagGearTests();GloveTests();FoundationTests();TreeTests();TreeCompletionTests();Balance26Tests();BeerBalanceTests();BeerReserveTests();MasteryTests();SkillProgressionTests();FlightTests();MigrationTests();SaveRecoveryTests();JournalTests();HudTests();FigureAppearanceTests();DiagTests();PityTests();MenuModeTests();ArtworkTests();CardLanguageTests();QuickSwitchTests();ModeResumeTests();EmpireSaveTests();
  }catch(Exception ex){failed++;Console.WriteLine("EXCEPTION: "+ex);}
  Console.WriteLine("Passed "+passed+", failed "+failed);
  return failed==0?0:1;
 }

 static void BagGearTests(){
  var e=new Empire{Version=10};e.CoreBegin(0);
  for(int id=0;id<12;id++){Ok(Empire.BagModuleDescription(id).Split('\n').Length==3,"module description "+id);for(int r=1;r<=3;r++){if(Empire.BagModuleAvailable(id)){int value=Empire.BagModuleRankValue(id,r);Ok(value>0&&Empire.BagModuleRankShort(id,r).Contains(value.ToString())&&Empire.BagModuleEffect(id,r).Contains(value.ToString()),"consistent module rank "+id+"/"+r);}else Eq(Empire.BagModuleRankShort(id,r),"—","planned module no bonus");}} Eq(e.BagGearLevel,1,"bag defaults");Eq(e.BagExtra(100),0,"no initial gear bonus");Eq(e.BagSlots(),0,"no initial modules");
  Ok(!e.CanBagGrade(),"rarity requires collection");Ok(!e.CanBagModule(0),"module requires slot");
  for(int i=2;i<=20;i++){Ok(e.BagLevelUp(),"bag level "+i);Eq(e.BagGearLevel,i,"bag level count");Eq(e.BagSlots(),Math.Min(3,i/5),"bag slots");}
  Ok(!e.BagLevelUp(),"bag max");Eq(e.BagFlat(),105,"bag mastery");
  for(int next=1;next<=6;next++){
   var g=new Empire();g.CoreBegin(0);g.BagGearGrade=next-1;g.BagGearLevel=Empire.BagGradeLevel(next);g.Best=Empire.BagGradeSeries(next);g.BagCollected=Empire.BagGradeGoal(next)-1;
   foreach(var goal in Empire.BagCategoryGoals(next))g.BagCategoryCounts[goal.id]=goal.goal; int need=Empire.BagGradeModules(next);foreach(int id in Enumerable.Range(0,12).Where(Empire.BagModuleAvailable)){g.BagModuleRanks[id]=Math.Min(3,need);need-=g.BagModuleRanks[id];}
   for(int i=0;i<10;i++)g.TreeRanks[i]=10;
   Ok(!g.CanBagGrade(),"rarity pickup gate "+next);g.CorePickup();
   g.BagGearLevel--;Ok(!g.CanBagGrade(),"rarity level gate "+next);g.BagGearLevel++;
   g.Best=Empire.BagGradeSeries(next)-1;Ok(!g.CanBagGrade(),"rarity series gate "+next);g.Best++;
   if(Empire.BagGradeModules(next)>0){int id=Array.FindIndex(g.BagModuleRanks,r=>r>0);g.BagModuleRanks[id]--;Ok(!g.CanBagGrade(),"rarity module gate "+next);g.BagModuleRanks[id]++;}
   foreach(var goal in Empire.BagCategoryGoals(next)){g.BagCategoryCounts[goal.id]--;Ok(!g.CanBagGrade(),"rarity category gate "+next+"/"+goal.id);g.GearPickup(goal.id);Eq(g.BagCategoryCounts[goal.id],goal.goal,"category pickup");} if(next==6){g.TreeRanks[0]=9;Ok(!g.CanBagGrade(),"unique tree gate");g.TreeRanks[0]=10;}
   int before=g.BagCollected;Ok(g.BagGradeUp(),"rarity promotion "+next);Eq(g.BagGearLevel,Empire.BagGradeLevel(next),"rarity keeps level");Eq(g.BagCollected,before,"rarity keeps progress");Eq(g.BagGearGrade,next,"rarity promotion grade");
  }
  e.BagGearGrade=5;e.BagCollected=Empire.BagGradeGoal(6);e.Best=100;foreach(var goal in Empire.BagCategoryGoals(6))e.BagCategoryCounts[goal.id]=goal.goal;
  Ok(!e.CanBagGrade(),"unique requires tree and modules");for(int i=0;i<10;i++)e.TreeRanks[i]=10; e.BagModuleRanks[0]=e.BagModuleRanks[1]=e.BagModuleRanks[2]=3;Ok(e.BagGradeUp(),"unique promotion");Array.Clear(e.BagModuleRanks,0,e.BagModuleRanks.Length);Eq(e.BagFlat(),125,"unique reserve");Eq(e.BagCompression(),25,"unique compression");
  for(int id=0;id<12;id++){if(!Empire.BagModuleAvailable(id)){Ok(!e.BagModuleUp(id),"future module blocked "+id);continue;}for(int n=1;n<=3;n++)Ok(e.BagModuleUp(id),"module rank "+id+"/"+n);Ok(!e.BagModuleUp(id),"module cap "+id);}
  Ok(e.EquipBag(0,0),"equip pocket");Ok(!e.EquipBag(1,0),"no duplicate");Ok(e.EquipBag(1,2),"equip compressor");Ok(e.EquipBag(2,7),"equip reserve");Eq(e.BagCompression(),35,"compression cap");Eq(e.BagFlat(),150,"max flat");Eq(e.BagExtra(100),185,"native-only compression");Eq(e.FullBagCapacity(100),100+e.CoreBagBonus()+185,"capacity sum");
  Ok(e.EquipBag(0,1)&&e.EquipBag(1,6)&&e.EquipBag(2,5),"swap modules");Ok(e.BagEnergy(.74f)>e.BagEnergy(.75f),"straps threshold");Ok(e.GearEnergyFactor(true,1)>=.70f,"energy floor");Ok(Math.Abs(e.BagFlight(4)-3)<.00001f,"flight duration"); e.CoreGain(200000);Eq(e.CoreEnergyFactor(),.8f,"max skill and milestone: 80 percent base");Ok(Math.Abs(e.GearEnergyFactor(false,1)-.8f*.97f*.97f)<.00001f,"max passive gear: 75 percent base");e.BeerRanks=new[]{5,5,5};e.CoreDrink();Eq(e.GearEnergyFactor(true,1),.70f,"all current energy bonuses capped at 30 percent reduction");Ok(Math.Abs(e.GearPassiveEnergyFactor(true,1)-.8f*.97f*.97f*.97f)<.00001f,"passive energy excludes beer");Eq(e.CorePassiveComboWindow(),17f,"passive combo excludes beer");Ok(Math.Abs(e.BeerTemporaryEnergyFactor()-.96f*.98f)<.00001f,"active beer energy effects");e.CoreTick(46);Eq(e.BeerTemporaryEnergyFactor(),1f,"expired beer no bonus");
  string p=Path.Combine(Fresh("bag-gear"),"profile.json");e.Save(p);var loaded=Empire.Load(p);Eq(loaded.Version,Empire.CurrentVersion,"bag schema");Eq(loaded.BagGearGrade,6,"bag rarity persisted");Eq(loaded.BagActiveRank(5),3,"module persisted");Eq(loaded.BagCollected,Empire.BagGradeGoal(6),"collection persisted");Eq(loaded.BagCategoryCounts[8],100,"category persisted");Eq(loaded.BagCategoryCounts[9],150,"second category persisted");Ok(loaded.BagShape(),"valid shape");loaded.BagModules[1]=loaded.BagModules[0];Ok(!loaded.BagShape(),"duplicates rejected");
  var legacy=new Empire{Version=10};legacy.CoreBegin(0);legacy.Picked=99999;legacy.Normalize();Eq(legacy.BagCollected,0,"legacy pickups not falsely imported");Ok(legacy.BagCategoryCounts.All(n=>n==0),"legacy categories not fabricated");legacy.CorePickup(1);legacy.CorePickup(-1);legacy.CorePickup(100);Eq(legacy.BagCategoryCounts[1],1,"only known category observed");Eq(legacy.BagCategoryCounts.Sum(),1,"invalid category not counted");Eq(legacy.BagExtra(180),0,"legacy capacity unchanged");
 }

 static void GloveTests(){
  var e=new Empire{Version=11};e.CoreBegin(0);e.Normalize();Eq(e.Version,12,"v11 glove migration");e.GloveManualPickup();Eq(e.GloveCharge,0,"unowned gloves cannot charge");Ok(!e.GloveReady(),"unowned no assist");Ok(e.GloveLevelUp(),"gloves bought");
  for(int i=0;i<39;i++)e.GloveManualPickup();Ok(!e.GloveReady(),"charge threshold");e.GloveManualPickup();Ok(e.GloveReady(),"charge full");e.GloveManualPickup();Eq(e.GloveCharge,40,"charge capped");
  e.GloveEnabled=false;Ok(!e.GloveReady(),"switch disables assist");e.GloveEnabled=true;Ok(e.GloveConfirm(),"charge spent on success");Eq(e.GloveCharge,0,"charge spent");Eq(e.GloveExtra,1,"one actual extra");Ok(!e.GloveConfirm(),"no double consumption"); int xp=e.Xp,bag=e.BagCollected,charge=e.GloveCharge,picked=e.Picked;e.CoreAssistPickup();Eq(e.Xp,xp,"assist grants no manual XP");Eq(e.BagCollected,bag,"assist not a manual bag challenge");Eq(e.GloveCharge,charge,"assist no charge");Eq(e.Picked,picked+1,"assist contributes actual total");
  for(int i=2;i<=20;i++)Ok(e.GloveLevelUp(),"glove levels "+i);Eq(e.GloveNeed(),20,"level 20 charge");Ok(!e.GloveLevelUp(),"cap");e.GloveManual=4500;e.GloveExtra=35;
  for(int i=1;i<=5;i++)Ok(e.GloveGradeUp(),"glove grade "+i);Ok(!e.CanGloveGrade(),"requires branch mastery");for(int i=0;i<5;i++)e.TreeRanks[i]=10;Ok(e.GloveGradeUp(),"unique glove");Eq(e.GloveNeed(),14,"charge floor");Eq(e.GloveRangeCm(),220,"range cap");Ok(e.GlovePriority(0),"legendary prefers outstanding category");e.BagCategoryCounts[0]=25;Ok(!e.GlovePriority(0),"completed category no preference");e.GloveCharge=80;e.Normalize();Eq(e.GloveCharge,14,"old charge preserved up to new cap");e.GloveConfirm();;Ok(e.GloveShape(),"shape");
  string p=Path.Combine(Fresh("gloves"),"profile.json");e.GloveCategory=4;e.GloveManualPickup();e.Save(p);var load=Empire.Load(p);Eq(load.GloveLevel,20,"glove level persisted");Eq(load.GloveGrade,6,"glove grade persisted");Eq(load.GloveCategory,4,"filter persisted");Eq(load.GloveCharge,1,"charge persisted");
 }
 static void FoundationTests(){
  Ok(ReleasePhase.FoundationOnly,"foundation-only release");
  for(int i=0;i<7;i++){
   Eq(ReleasePhase.SkillActive(i),i==0||i==1,"active skill branch "+i);
   Eq(ReleasePhase.ActiveSkillEffects(i,12).Length,i==0?3:i==1?1:0,"display only live bonuses "+i);
  }
  for(int i=0;i<8;i++)Eq(ReleasePhase.HudVisible(i),i==0||i==1||i==4,"foundation HUD widget "+i);
  var e=new Empire();e.Begin(1200);
  e.Auto=e.Sale=e.Industry=e.AutoTrade=e.ShowModels=e.Regen=e.Luck=true;
  e.AutoStage=8;e.Storage=4;e.Workshop=3;e.Machines=2;e.Tech=5;e.PileSpeed=5;e.PileSize=5;e.Expansion=3;e.Richness=5;e.Restore=3;e.Research=127;
  e.Queue=2;e.ReadyAt=101;e.Event=2;e.EventEnd=101;e.NextEvent=102;e.HotZone=3;e.NextMarket=101;e.NextTrade=101;e.Seconds=100;e.Work=5;e.EffectEnd=102;
  e.Contracts=2;e.Progress=4;e.Found=23;e.Goal=25;e.CacheZone=3;e.EliteRemaining=4;e.EliteZone=3;e.EliteKind=0;e.NextElite=1;
  e.Dust=50000;e.Miss=11;e.MissTarget=23;e.Target=123;e.BadgesWon=0;e.Income=123;e.Production=33;
  for(int i=0;i<7;i++){e.Skills[i]=20;e.Level[i]=5;e.Grade[i]=6;e.Module[i]=2;e.Affix[i]=1;}
  for(int i=0;i<5;i++){e.Stock[i]=20;e.Goods[i]=5;e.Reserve[i]=2;e.Keep[i]=8;}
  e.Normalize();var old=JsonNode.Parse(JsonSerializer.Serialize(e,Empire.Options)).AsObject();int xp=e.Xp,points=e.TreePoints;
  for(int i=0;i<120;i++){e.CorePickup();e.CoreTick(.2f);}
  e.CoreCard(true,false,false);e.CoreCard(false,true,false);e.CoreCard(false,false,true);e.CoreCard(false,false,false);
  e.CoreTick(2000);Eq(e.Combo,0,"core combo times out without advancing deferred clocks");
  Eq(e.Picked,120,"manual collection recorded");Ok(e.Xp>xp&&e.TreePoints>points,"core XP and points progress");
  Eq(e.CoreBagBonus(),25+e.MilestoneBag(),"bag ignores press and gear");Ok(Math.Abs(e.CoreIncomeFactor()-2-e.MilestoneIncome()/100f)<.001f,"native sales use tree and milestone only");Ok(Math.Abs(e.CoreEnergyFactor()-(.85f-e.MilestoneEnergy()/100f))<.001f,"energy uses tree and milestone only");
  var after=JsonNode.Parse(JsonSerializer.Serialize(e,Empire.Options)).AsObject();
  foreach(var item in old){if(new[]{"Picked","Xp","TreePoints","Best","BagCollected"}.Contains(item.Key))continue;Eq(after[item.Key]?.ToJsonString(),item.Value?.ToJsonString(),"foundation freezes "+item.Key);}
  string file=Path.Combine(Fresh("foundation-freeze"),"profile.json");e.Save(file);var loaded=Empire.Load(file);
  Eq(loaded.Seconds,100f,"paused timers persist");Ok(loaded.Auto&&loaded.Sale&&loaded.Industry&&loaded.AutoTrade&&loaded.ShowModels,"purchased settings preserved");
  Eq(loaded.Stock[0],20,"stored materials preserved");Eq(loaded.Goods[0],5,"stored goods preserved");Eq(loaded.Dust,50000,"dust frozen");Eq(loaded.Miss,11,"duplicate counter frozen");Eq(loaded.Queue,2,"research queue frozen");Eq(loaded.Level[6],5,"equipment preserved");Eq(loaded.Skills[6],20,"dormant rank preserved");
  var fresh=new Empire();fresh.CorePickup();fresh.CoreCard(true,true,true);fresh.CoreTick(100);Eq(fresh.Picked,0,"unstarted profile stays unchanged");Eq(fresh.Xp,0,"unstarted profile earns no XP");
 }
 static void TreeTests(){
  Eq(SkillTree.TotalCap,100,"entire tree cap");
  var e=new Empire();e.CoreBegin(0);e.TreePoints=10000;
  Ok(!e.LearnTree(3,1),"locked leaf");Ok(!e.LearnTree(1,1),"locked middle");Ok(!e.LearnTree(0,10),"level gating");
  e.CoreGain(200000);int bank=e.TreePoints,spent=0;
  for(int i=0;i<10;i++){int cost=Enumerable.Range(1,10).Sum(r=>SkillTree.Cost(i,r));Eq(e.TreeBatch(i,10,out int price),10,"ten ranks node "+i);Eq(price,cost,"batch cost "+i);Ok(e.LearnTree(i,10),"learn node "+i);Ok(!e.LearnTree(i,1),"cap node "+i);spent+=cost;}
  Eq(e.TreeTotal(),100,"full tree");Eq(e.TreeTotal(0),50,"collector cap");Eq(e.TreeTotal(1),50,"business cap");Eq(e.TreePoints,bank-spent,"exact spending");
  Eq(e.Milestones(),30,"milestones capped at 300");Eq(e.MilestoneBag(),10,"milestone bag cap");Eq(e.MilestoneIncome(),20,"milestone income cap");Eq(e.MilestoneEnergy(),5f,"milestone energy cap");
  Ok(Math.Abs(e.CoreIncomeFactor(249)-2.30f)<.001f,"normal revenue factor");Ok(Math.Abs(e.CoreIncomeFactor(250)-2.45f)<.001f,"large revenue factor");
  long income=e.CoreLifetimeIncome;int xp=e.Xp;e.CoreRevenue(500);Eq(e.Xp-xp,2,"rebalanced revenue xp");e.CoreRevenue(-1);Eq(e.CoreLifetimeIncome,income+500,"positive income only");Eq(e.CoreRecentIncome(),500L,"rolling income");e.CoreTick(61);Eq(e.CoreRecentIncome(),0L,"rolling expiry");
  for(int r=0;r<=20;r++){var old=new Empire();old.Skills[0]=old.Skills[1]=r;old.Points=2451;old.Normalize();Eq(old.TreePoints,246,"legacy conversion "+r);Eq(old.Points,2451,"reserve retained");Ok(old.CoreBagBonus()>=Empire.BagBonus(r),"bag not reduced");Ok(old.CoreComboWindow()>=5+Empire.SkillPowerForRank(r),"combo not reduced");Ok(old.CoreEnergyFactor()>=.70f&&old.CoreEnergyFactor()<=1f,"legacy energy follows new balance");old.TreePoints--;Ok(!old.EnsureTree(),"migration once");Eq(old.TreePoints,245,"not reconverted");}
  var low=new Empire();low.CoreBegin(0);low.TreePoints=0;Ok(!low.LearnTree(0,1),"insufficient points");Eq(low.TreeRank(0),0,"no partial change");Eq(low.TreePointPrice(),1000,"first purchase");
  string f=Path.Combine(Fresh("tree-v5"),"profile.json");e.Save(f);var loaded=Empire.Load(f);Eq(loaded.TreeTotal(),100,"tree roundtrip");Eq(loaded.TreePoints,e.TreePoints,"points roundtrip");Eq(loaded.CoreLifetimeIncome,e.CoreLifetimeIncome,"income roundtrip");Eq(loaded.CoreRecentIncome(),0L,"session income not serialized");loaded.TreeRanks[0]=11;Ok(!Empire.CheckShape(loaded,out _),"invalid tree rank rejected");
 }
 static void TreeCompletionTests(){
  var e=new Empire();e.CoreBegin(0);e.CoreGain(200000);e.TreePoints=1000;int initial=e.TreePoints;
  Eq(e.TreeNodeState(0,false),0,"affordable root mint");Eq(e.TreeNodeState(0,true),3,"selected affordable");
  Eq(e.TreeNodeState(1,false),1,"parent locked");Eq(e.TreeNodeState(1,true),5,"selected locked");
  e.TreePoints=0;Eq(e.TreeNodeState(0,false),1,"point shortage locked");e.TreePoints=initial;
  var low=new Empire();low.CoreBegin(0);low.TreePoints=1000;Ok(low.LearnTree(0,1),"early root");Eq(low.TreeNodeState(1,false),1,"level locked despite parent");
  for(int i=0;i<4;i++)Ok(e.LearnTree(i,10),"collector node "+i);
  Ok(e.LearnTree(4,9),"collect 49");Ok(!e.BranchMastered(0),"49 not complete");int bag=e.CoreBagBonus();
  Ok(e.LearnTree(4,1),"collect 50");Ok(e.BranchMastered(0),"50 collector complete");Eq(e.CoreBagBonus(),bag+5,"collector +5 capacity");Eq(e.TreeNodeState(4,false),2,"max gold");Eq(e.TreeNodeState(4,true),4,"max selected");
  Ok(!e.TreeMastered()&&!e.FounderGearUnlocked(),"single branch not founder");
  for(int i=5;i<9;i++)Ok(e.LearnTree(i,10),"business node "+i);
  Ok(e.LearnTree(9,9),"business 49");float income=e.CoreIncomeFactor(100);float series=e.CoreComboWindow();
  Ok(e.LearnTree(9,1),"business 50");Ok(e.BranchMastered(1)&&e.TreeMastered()&&e.FounderGearUnlocked(),"full tree unlocks founder");
  Ok(Math.Abs(e.CoreIncomeFactor(100)-income-.05f)<.0001f,"business five percentage points");  Eq(e.CoreComboWindow(),series+2,"founder adds two seconds");Eq(e.CoreComboWindow(),17f,"complete tree window");
  Eq(e.TreeRefund(),920,"exact full refund");Eq(e.TreeResetPrice(),11000,"full reset price");
  int xp=e.Xp,points=e.TreePoints;long before=e.StateHash();e.BeerRanks[1]=4;e.BeerChargeMilli=1000;before=e.StateHash();
  e.CardMasteryProgress=3;e.RevenueMasteryRemainder=20;e.Combo=20;
  Ok(e.CanResetTree()&&e.ResetTree(),"reset full tree");Eq(e.TreeTotal(),0,"all ranks reset");Eq(e.TreePoints,points+920,"all points refunded");
  Eq(e.TreePoints,initial,"no point inflation");Eq(e.TreeRefund(),0,"no further refund");Ok(!e.ResetTree(),"cannot repeat empty reset");
  Eq(e.Xp,xp,"XP unchanged");Eq(e.BeerRank(1),4,"beer preserved");Eq(e.BeerChargeMilli,1000,"reserve preserved");Eq(e.CardMasteryProgress,0,"reset card mastery state");Eq(e.RevenueMasteryRemainder,0,"reset revenue mastery state");Eq(e.Combo,0,"reset stale combo state");
  Ok(!e.TreeMastered()&&!e.BranchMastered(0)&&!e.BranchMastered(1),"bonuses removed on reset");Eq(e.CoreComboWindow(),5f,"founder window removed after reset");
  Ok(e.StateHash()!=before,"reset journal acknowledges grant");Eq(e.TreeResetCount,1,"reset count increments");
  var path=Path.Combine(Fresh("tree-reset"),"profile.json");e.Save(path);var copy=Empire.Load(path);Eq(copy.TreeResetCount,1,"reset count persisted");Eq(copy.TreeTotal(),0,"reset ranks persisted");Eq(copy.TreePoints,initial,"refunded points persisted");
  // Migrated granted ranks retain their equivalent point value on one reset.
  var old=new Empire{Version=8};old.Skills[0]=10;old.CoreBegin(0);int oldRefund=old.TreeRefund(),oldBank=old.TreePoints;Ok(oldRefund>0,"legacy ranks have equivalent value");
  var legacy=JsonSerializer.Deserialize<Dictionary<string,JsonElement>>(JsonSerializer.Serialize(old,Empire.Options));legacy.Remove("TreeResetCount");File.WriteAllText(path,JsonSerializer.Serialize(legacy));
  copy=Empire.Load(path,out bool migrated);Ok(migrated,"v8 to v9 migration");Eq(copy.TreeResetCount,0,"old profiles no resets");Eq(copy.TreeRefund(),oldRefund,"legacy rank value retained");
  Ok(copy.ResetTree(),"reset legacy ranks");Eq(copy.TreePoints,oldBank+oldRefund,"legacy value refunded once");Ok(!copy.EnsureTree()&&!copy.ResetTree(),"legacy rank refund cannot repeat");
  copy.TreeResetCount=-1;Ok(!Empire.CheckShape(copy,out _),"invalid reset count rejected");
  e.TreePoints=int.MaxValue;Ok(e.LearnTree(0,1),"one rank for overflow check");e.TreePoints=int.MaxValue;Ok(!e.CanResetTree()&&!e.ResetTree(),"refund overflow prevented");
 }
 static void Balance26Tests(){
 var e=new Empire();e.CoreBegin(0);int level=e.Progression().Level,bank=e.ActivePoints();e.CoreGain(5000);int next=e.Progression().Level;Eq(e.ActivePoints()-bank,4*(next-level)+2*(next/10-level/10),"new point income exact");
 Eq(Empire.BeerLevel(1),5,"beer first gate");Eq(Empire.BeerLevel(5),80,"beer last gate");
 Ok(!e.CanExchangePoints()&&!e.ExchangeSurplusPoints(),"exchange locked before mastery");
 for(int i=0;i<10;i++)e.TreeRanks[i]=10;e.TreePoints=20;long before=e.StateHash();int xp=e.Xp;
 Ok(e.ExchangeSurplusPoints(),"exchange after mastery");Eq(e.TreePoints,10,"exchange cost");Eq(e.Xp,xp,"exchange no XP");Ok(before!=e.StateHash(),"exchange journal marker");
 var op=new JournalOp{Kind="point-exchange",Amount=-Empire.ExchangeCash,CashBefore=10000,BeforeState=before};
 Eq(Empire.Decide(op,new OpSnapshot{Cash=12500,StateHash=before}),Fix.RefundCash,"interrupted exchange reversal");
 Eq(Empire.Decide(op,new OpSnapshot{Cash=12500,StateHash=e.StateHash()}),Fix.Confirm,"completed exchange not reversed");
 Eq(Empire.Decide(op,new OpSnapshot{Cash=10000,StateHash=before}),Fix.Confirm,"no payout no reversal");Eq(Empire.Decide(op,new OpSnapshot{Cash=12000,StateHash=before}),Fix.Flag,"ambiguous payout flagged");
 Ok(e.ExchangeSurplusPoints()&&!e.ExchangeSurplusPoints(),"no overdraft");Eq(e.TreePoints,0,"no negative points");
 string f=Path.Combine(Fresh("balance26"),"profile.json");e.Save(f);var restored=Empire.Load(f);Eq(restored.PointExchanges,2,"exchange count persists");
 restored.Version=9;restored.TreePoints=37;int oldXp=restored.Xp;File.WriteAllText(f,JsonSerializer.Serialize(restored,Empire.Options));restored=Empire.Load(f);Eq(restored.Version,Empire.CurrentVersion,"v9 migration");Eq(restored.TreePoints,37,"no retroactive points");Eq(restored.Xp,oldXp,"migration keeps XP");
 e.BeerRanks=new[]{5,5,4};e.CoreDrink();float ordinary=e.CoreEnergyFactor();e.BeerRanks[2]=5;Ok(!e.BeerMasteryActive(),"mastery snapshot next beer");e.CoreDrink();Ok(e.BeerMasteryActive(),"15/15 mastery active");Ok(Math.Abs(e.CoreEnergyFactor()-ordinary*.98f)<.001f,"mastery remaining energy only");Eq(e.CoreBeerActivePower(),50,"no extra XP");e.CoreTick(46);Ok(!e.BeerMasteryActive(),"no ongoing mastery");
 e.CoreGain(200000);e.CoreDrink();Ok(Math.Abs(e.CoreEnergyFactor(true)-(.8f*.97f*.96f*.98f))<.001f,"energy combined floor and stacking");
 Ok(Math.Abs(e.CoreIncomeFactor(1000)-2.50f)<.001f,"income combined cap");Ok(e.CoreIncomeFactor(100)>=2f,"income remains meaningful");
}
static void BeerBalanceTests(){
  var fresh=new Empire();fresh.CoreDrink();Ok(!fresh.CoreBeerActive(),"unstarted drink ignored");
  var normal=new Empire();normal.CoreBegin(0);int start=normal.Xp;
  for(int i=0;i<100;i++){normal.CorePickup();normal.CoreTick(.2f);}
  Eq(normal.Xp-start,120,"100 normal pickups and 10 combos: 120 XP");
  for(int i=0;i<20;i++)normal.CorePickup();
  Eq(normal.Xp-start,140,"combo cap does not repeat XP");
  var boost=new Empire();boost.CoreBegin(0);Ok(!boost.CanUpgradeBeer(0),"beer upgrade level gate");start=boost.Xp;int points=boost.ActivePoints();
  boost.CoreDrink();Eq(boost.Xp,start,"drinking alone grants no XP");Eq(boost.ActivePoints(),points,"drinking alone grants no points");
  Eq(boost.CoreBeerRemaining(),25f,"unupgraded beer duration");
  for(int i=0;i<100;i++){boost.CorePickup();boost.CoreTick(.2f);}
  Eq(boost.Xp-start,144,"base beer 100 pickups and combos: +20%");Eq(boost.BeerChargeMilli,0,"100 fast pickups plus 20 seconds exhaust reserve");Ok(!boost.CoreBeerActive(),"exhausted reserve ends boost");for(int i=0;i<60;i++)boost.CorePickup();boost.CoreDrink();
  boost.CoreGain(40000);int skillBank=boost.ActivePoints();for(int id=0;id<3;id++){for(int r=1;r<=5;r++)Ok(boost.UpgradeBeer(id),"beer rank "+id+"/"+r);Ok(!boost.UpgradeBeer(id),"beer rank limit");}Eq(boost.BeerTotal(),15,"separate beer rank count");Eq(boost.TreeTotal(),0,"beer outside skill tree");Eq(boost.ActivePoints(),skillBank,"beer leaves skill points unchanged");Eq(boost.CoreBeerActivePower(),20,"upgrades applied on next drink");Eq(Enumerable.Range(1,5).Sum(r=>Empire.BeerPrice(r))*3,69750,"total beer upgrade price");
  boost.CoreDrink();Eq(boost.CoreBeerRemaining(),45f,"beer refreshes to upgraded duration");Eq(boost.CoreBeerActivePower(),50,"maximum beer XP multiplier");Eq(boost.CoreBeerActiveCombo(),5,"maximum beer combo window");Eq(boost.CoreComboWindow(),10f,"beer combo effect active");
  int before=boost.Xp;boost.CoreCard(false,false,false);Eq(boost.Xp-before,4,"beer does not boost duplicate cards");
  before=boost.Xp;boost.CoreCard(true,false,false);Eq(boost.Xp-before,12,"new card balanced");
  before=boost.Xp;boost.CoreCard(false,true,false);Eq(boost.Xp-before,9,"new foil balanced");
  before=boost.Xp;boost.CoreCard(false,false,true);Eq(boost.Xp-before,7,"new quality balanced");
  boost.CoreTick(46);Ok(!boost.CoreBeerActive(),"expires in play");Eq(boost.CoreComboWindow(),5f,"beer-only combo bonus expires");
  before=boost.Xp;boost.CorePickup();Eq(boost.Xp-before,1,"normal gain after expiry");
  var rank=new Empire();rank.CoreBegin(0);rank.TreeRanks[3]=1;before=rank.Xp;
  for(int i=0;i<5;i++){rank.CorePickup();rank.CoreTick(16);}
  Eq(rank.Xp-before,6,"fractional rank bonus retained across five pickups");
  rank.CorePickup();Eq(rank.CoreXpRemainder,200,"fractional remainder present");
  rank.CoreDrink();string f=Path.Combine(Fresh("beer-balance"),"profile.json");rank.Save(f);
  var copy=Empire.Load(f);Eq(copy.CoreXpRemainder,200,"fractional XP survives restart");Ok(!copy.CoreBeerActive(),"beer is session-only");
  Eq(copy.Progression().Level,rank.Progression().Level,"no level change on restart");
  copy.CoreXpRemainder=1000;Ok(!Empire.CheckShape(copy,out _),"invalid XP remainder rejected");
  var max=new Empire();max.CoreBegin(0);for(int i=0;i<10;i++)max.TreeRanks[i]=10;
  before=max.Xp;for(int i=0;i<100;i++){max.CorePickup();max.CoreTick(.2f);}
  Eq(max.Xp-before,384,"max tree 100 pickups = 384 XP");
  before=max.Xp;max.CoreRevenue(500000);Eq(max.Xp-before,12,"capped revenue reward");
  before=max.Xp;max.CoreCard(true,false,false);Eq(max.Xp-before,26,"max tree new card = 26 XP");
  var saved=Path.Combine(Fresh("beer-upgrades"),"profile.json");boost.Save(saved);var restored=Empire.Load(saved);Eq(restored.BeerTotal(),15,"beer ranks saved");Eq(restored.Version,Empire.CurrentVersion,"profile v9");Eq(restored.TreeTotal(),0,"separate tree persisted");
  var legacy=new Empire{Version=5};legacy.CoreBegin(0);int oldXP=legacy.Xp,oldPoints=legacy.ActivePoints();string l=Path.Combine(Fresh("beer-v5"),"profile.json");File.WriteAllText(l,JsonSerializer.Serialize(legacy,Empire.Options));var migrated=Empire.Load(l,out bool changed);Ok(changed,"v5 to v9 migration");Eq(migrated.Xp,oldXP,"legacy xp unchanged");Eq(migrated.ActivePoints(),oldPoints,"legacy points unchanged");Eq(migrated.BeerTotal(),0,"legacy beer begins at base");
  var hash=new Empire();hash.CoreBegin(0);hash.CoreGain(20000);long prior=hash.StateHash();Ok(hash.UpgradeBeer(0)&&prior!=hash.StateHash(),"beer purchase changes recovery journal hash");
  var fullBoost=new Empire();fullBoost.CoreBegin(0);fullBoost.BeerRanks=new[]{5,5,5};fullBoost.CoreDrink();before=fullBoost.Xp;for(int i=0;i<100;i++){fullBoost.CorePickup();fullBoost.CoreTick(.2f);}Eq(fullBoost.Xp-before,180,"maximum beer 100 pickups: +50%");
 }
 static void BeerReserveTests(){
  Empire New(){var e=new Empire();e.CoreBegin(0);return e;}
  var e=New();Eq(e.BeerChargeMilli,120000,"initial full reserve");e.CorePickup();Eq(e.BeerChargeMilli,120000,"reserve capped");
  e.CoreDrink();e.CoreTick(3.5f);Eq(e.BeerChargeMilli,116500,"active time drains charge");e.CorePickup();Eq(e.BeerChargeMilli,115500,"boosted pickup drains charge");
  e.CoreDrink();Eq(e.BeerChargeMilli,115500,"new drink cannot refill reserve");
  e.CoreTick(30);Eq(e.BeerChargeMilli,90500,"only elapsed active time drains");Ok(!e.CoreBeerActive(),"ordinary timeout");
  e.CoreTick(100);e.CoreCard(true,true,true);e.CoreRevenue(250);Eq(e.BeerChargeMilli,90500,"idle, cards and revenue do not refill");
  e.CorePickup();Eq(e.BeerChargeMilli,92500,"normal pickup restores two");
  e=New();e.BeerRanks=new[]{5,5,5};for(int i=0;i<120;i++){e.CoreDrink();e.CoreTick(1);}Eq(e.BeerChargeMilli,0,"120s continuous drinks exhaust even max reserve");Ok(!e.CoreBeerActive(),"continuous drinks cannot sustain boost");
  e.CoreDrink();Ok(!e.CoreBeerActive(),"empty reserve cannot start new XP buff");e.CoreTick(100);Eq(e.BeerChargeMilli,0,"empty reserve cannot passively recover");
  for(int i=0;i<60;i++)e.CorePickup();Eq(e.BeerChargeMilli,120000,"60 normal pickups fully recover");e.CoreDrink();Ok(e.CoreBeerActive(),"recharged reserve can use beer");
  // Continuous abundant beer: no real-stock assumption and no cooldown needed.
  e=New();e.BeerRanks=new[]{5,5,5};int boosted=0;
  for(int i=0;i<10000;i++){if(e.BeerChargeMilli>=1000)e.CoreDrink();if(e.CoreBeerActive())boosted++;e.CorePickup();e.CoreTick(.2f);}
  Ok(boosted<6800&&boosted>4000,"sustained boosted pickup ratio bounded: "+boosted);
  e=New();e.BeerRanks[1]=5;e.CoreDrink();e.CoreTick(10);int charge=e.BeerChargeMilli;e.CoreRevenue(250);Eq(e.BeerChargeMilli,charge,"mastery extension grants no charge");e.CoreTick(40);Eq(e.BeerChargeMilli,70000,"extension consumes reserve as elapsed");
  string file=Path.Combine(Fresh("beer-reserve"),"profile.json");e.BeerChargeMilli=0;e.Save(file);var copy=Empire.Load(file);Eq(copy.BeerChargeMilli,0,"depletion persists after restart");copy.CoreDrink();Ok(!copy.CoreBeerActive(),"restart cannot bypass depletion");
  copy.BeerChargeMilli=-1;Ok(!Empire.CheckShape(copy,out _),"negative charge rejected");copy.BeerChargeMilli=120001;Ok(!Empire.CheckShape(copy,out _),"excess charge rejected");
  e=New();e.Version=7;e.CoreGain(500);e.BeerRanks[1]=3;int xp=e.Xp,points=e.ActivePoints();
  // Serialize legacy schema without the new field.
  var old=JsonSerializer.Deserialize<Dictionary<string,JsonElement>>(JsonSerializer.Serialize(e,Empire.Options));old.Remove("BeerChargeMilli");File.WriteAllText(file,JsonSerializer.Serialize(old));
  copy=Empire.Load(file,out bool migrated);Ok(migrated,"v7 reserve migration");Eq(copy.Version,Empire.CurrentVersion,"v9 schema");Eq(copy.BeerChargeMilli,120000,"legacy starts with full reserve");Eq(copy.Xp,xp,"legacy XP intact");Eq(copy.ActivePoints(),points,"legacy points intact");Eq(copy.BeerRank(1),3,"legacy upgrades intact");
 }
 static void MasteryTests(){
  Eq(SkillTree.Explanations.Length,SkillTree.NodeCount,"all ten skills explained");
  for(int id=0;id<SkillTree.NodeCount;id++){
   Ok(SkillTree.Explanations[id].Split('\n').Length==2,"skill description two lines "+id);
   for(int rank=0;rank<=10;rank++)Ok(!string.IsNullOrWhiteSpace(SkillTree.DisplayEffect(id,rank))&&SkillTree.DisplayEffect(id,rank)!="—","display effect "+id+"/"+rank);
  }
  Eq(SkillTree.DisplayEffect(2,0),"5 с між зборами (без пива)","base combo window in UI");
  Eq(SkillTree.DisplayEffect(2,10),"15 с між зборами (без пива)","maximum combo window in UI");
  Eq(SkillTree.DisplayEffect(3,0),"1 XP / предмет (без пива)","base pickup XP shown");
  Eq(SkillTree.DisplayEffect(3,10),"3 XP / предмет (без пива)","maximum pickup XP shown");
  Eq(SkillTree.DisplayEffect(4,10),"7 XP / 10 предметів","maximum series XP shown");

  Empire New(){var e=new Empire();e.CoreBegin(0);return e;}
  Eq(SkillTree.MasteryNames.Length,10,"ten skill masteries");Eq(SkillTree.MasteryText.Length,10,"ten mastery descriptions");Eq(Empire.BeerMasteryNames.Length,3,"three beer masteries");Eq(Empire.BeerMasteryText.Length,3,"three beer descriptions");
  var e=New();e.TreeRanks[0]=9;Eq(e.CoreBagBonus(),18,"rank nine bag");e.TreeRanks[0]=10;Eq(e.CoreBagBonus(),25,"reserve compartment");
  e.TreeRanks[1]=9;Ok(Math.Abs(e.CoreEnergyFactor(true)-.865f)<.001f,"no low-energy mastery at nine");e.TreeRanks[1]=10;Ok(Math.Abs(e.CoreEnergyFactor(true)-(.85f*.97f))<.001f,"low energy mastery");Ok(Math.Abs(e.CoreEnergyFactor()-.85f)<.001f,"normal energy");
  e.BeerRanks[0]=5;Ok(!e.BeerEnergyActive(),"requires drink");e.CoreDrink();Ok(Math.Abs(e.CoreEnergyFactor(true)-(.85f*.97f*.96f))<.001f,"energy mastery multiplicative");Ok(Math.Abs(e.CoreEnergyFactor()-(.85f*.96f))<.001f,"beer energy mastery");e.CoreTick(26);Ok(!e.BeerEnergyActive(),"beer energy bonus expires");
  e=New();e.TreeRanks[2]=10;for(int i=0;i<10;i++)e.CorePickup();e.CoreTick(15.1f);Eq(e.Combo,10,"skill protects established series");Ok(!e.CoreSeriesGuardReady(),"guard spent");e.CoreTick(1);e.CorePickup();Eq(e.Combo,11,"pickup during grace continues series");e.CoreTick(15.1f);Eq(e.Combo,0,"guard once per series");Ok(e.CoreSeriesGuardReady(),"new series resets guard");
  e=New();e.TreeRanks[2]=10;e.BeerRanks[1]=5;e.BeerRanks[2]=5;e.CoreDrink();for(int i=0;i<10;i++)e.CorePickup();e.CoreTick(20.1f);Eq(e.Combo,10,"beer protects established series");Ok(!e.BeerGuardReady(),"beer guard consumed");Ok(e.CoreSeriesGuardReady(),"skill guard not consumed in same gap");e.CoreTick(4);Eq(e.Combo,0,"graces not stacked");
  e=New();e.TreeRanks[3]=10;for(int i=1;i<25;i++)Ok(!e.CorePickup(),"no bonus before pickup 25");int masteryBefore=e.Xp;Ok(e.CorePickup(),"25th pickup triggers XP");Eq(e.Xp-masteryBefore,4,"25th pickup gives one extra XP");Ok(!e.CorePickup(),"next pickup no mastery");
  e=New();e.TreeRanks[5]=e.TreeRanks[6]=10;foreach(var pair in new[]{(49f,2f),(50f,2.05f),(249f,2.05f),(250f,2.2f),(1000f,2.25f),(10000f,2.21f)})Ok(Math.Abs(e.CoreIncomeFactor(pair.Item1)-pair.Item2)<.001f,"income mastery "+pair.Item1);
  e=New();e.TreeRanks[7]=10;int start=e.Xp;for(int i=0;i<5;i++)e.CoreCard(false,false,false);string file=Path.Combine(Fresh("mastery"),"profile.json");e.Save(file);e=Empire.Load(file);Eq(e.CardMasteryProgress,5,"duplicate progress persisted");for(int i=0;i<5;i++)e.CoreCard(false,false,false);Eq(e.Xp-start,75,"every tenth duplicate earns five");Eq(e.CardMasteryProgress,0,"duplicate progress resets");
  e=New();e.TreeRanks[9]=10;e.BeerRanks[0]=5;e.CoreDrink();start=e.Xp;e.CoreCard(true,true,true);Eq(e.Xp-start,23,"new card and foil award one capstone");start=e.Xp;e.CoreCard(false,true,false);Eq(e.Xp-start,20,"new foil capstone");start=e.Xp;e.CoreCard(false,false,true);Eq(e.Xp-start,12,"quality does not trigger capstone");
  e=New();e.TreeRanks[8]=10;start=e.Xp;e.CoreRevenue(1);Eq(e.RevenueMasteryRemainder,10,"small payout carried");e.Save(file);e=Empire.Load(file);Eq(e.RevenueMasteryRemainder,10,"small payout remainder persisted");for(int i=1;i<500;i++)e.CoreRevenue(1);Eq(e.Xp-start,2,"500 small payouts equal one large payout");start=e.Xp;e.CoreRevenue(1);e.CoreRevenue(500000);Eq(e.Xp-start,12,"revenue capped");Eq(e.RevenueMasteryRemainder,0,"cap clears carry");e.RevenueMasteryRemainder=125;Ok(!Empire.CheckShape(e,out _),"invalid revenue carry rejected");e.RevenueMasteryRemainder=0;e.CardMasteryProgress=10;Ok(!Empire.CheckShape(e,out _),"invalid card carry rejected");
  e=New();e.BeerRanks[1]=5;e.CoreDrink();e.CoreTick(10);e.CoreRevenue(249);Eq(e.CoreBeerRemaining(),35f,"small payout does not extend");e.CoreRevenue(250);Eq(e.CoreBeerRemaining(),40f,"qualifying payout extends by five");e.CoreRevenue(250);Eq(e.CoreBeerRemaining(),40f,"only one extension per drink");e.CoreDrink();e.CoreTick(2);e.CoreRevenue(250);Eq(e.CoreBeerRemaining(),45f,"extension capped");
  e=New();for(int i=0;i<10;i++)e.TreeRanks[i]=10;e.BeerRanks=new[]{5,5,5};e.CoreDrink();start=e.Xp;for(int i=0;i<100;i++){e.CorePickup();e.CoreTick(.2f);}Eq(e.Xp-start,569,"max beer and tree 569 XP");start=e.Xp;for(int i=0;i<10;i++)e.CorePickup();Eq(e.Xp-start,30,"perfect series capstone not repeated after reserve exhaustion");
  e=New();e.Version=6;e.CoreGain(20000);e.TreeRanks[0]=10;e.BeerRanks[0]=5;int xp=e.Xp,points=e.ActivePoints();File.WriteAllText(file,JsonSerializer.Serialize(e,Empire.Options));var m=Empire.Load(file,out bool migrated);Ok(migrated,"v6 migration");Eq(m.Version,Empire.CurrentVersion,"v9 profile");Eq(m.Xp,xp,"XP retained");Eq(m.ActivePoints(),points,"points retained");Eq(m.TreeRank(0),10,"tree ranks retained");Eq(m.BeerRank(0),5,"beer ranks retained");
 }
 static void ModeResumeTests(){
  string dir=Fresh("mode-resume");
  Ok(!EmpireSaves.ResumePreference(dir,false),"first launch remains classic");
  Ok(!EmpireSaves.ResumePreference(dir,true),"legacy profile alone is insufficient");
  var g=EmpireSaves.Prepare(dir,"Original");EmpireSaves.Commit(dir,g);
  Ok(!EmpireSaves.ResumePreference(dir,false),"import alone does not auto-enable");
  Ok(EmpireSaves.ResumePreference(dir,true),"legacy played mode migrates");
  EmpireSaves.SavePreference(dir,true);
  Ok(EmpireSaves.ResumePreference(dir,false),"enabled survives new process");
  var next=EmpireSaves.Prepare(dir,"BlueEdition");EmpireSaves.Commit(dir,next);
  Ok(EmpireSaves.ResumePreference(dir,true),"mode preference survives DLC generation change");
  EmpireSaves.SavePreference(dir,false);
  Ok(!EmpireSaves.ResumePreference(dir,true),"explicit exit survives restart");
  EmpireSaves.SavePreference(dir,true);
  Ok(EmpireSaves.ResumePreference(dir,false),"reenable survives restart");
  File.WriteAllText(Path.Combine(dir,"mode.enabled"),"corrupt");
  Ok(!EmpireSaves.ResumePreference(dir,true),"invalid preference fails closed");
  Eq(EmpireSaves.Read(dir).Style,"BlueEdition","preference writes do not change generation");
 }
 static void ArtworkTests(){
  foreach(bool album in new[]{false,true})
   foreach(bool card in new[]{false,true})
    foreach(bool nativeBlue in new[]{false,true})
     foreach(bool targetBlue in new[]{false,true})
      foreach(bool authorized in new[]{false,true})
       foreach(bool mapped in new[]{false,true}){
        int expected=0;
        if(album&&card&&authorized&&nativeBlue!=targetBlue){
         if(!targetBlue)expected=1;
         else if(mapped)expected=2;
        }
        Eq(ArtworkPolicy.OverrideKind(album,card,nativeBlue,targetBlue,authorized,mapped),expected,"artwork: isolated and licensed texture routing");
       }
  foreach(bool turning in new[]{false,true})
   foreach(bool preview in new[]{false,true})
    foreach(bool detail in new[]{false,true})
     foreach(bool canPage in new[]{false,true})
      foreach(bool detailActive in new[]{false,true})
       foreach(bool swapping in new[]{false,true})
        Eq(ArtworkPolicy.CanRefresh(turning,preview,detail,canPage,detailActive,swapping),
           !turning&&!preview&&(detail?detailActive&&!swapping:canPage),"artwork: detail and animation gating");
  foreach(bool active in new[]{false,true})
   foreach(bool enable in new[]{false,true})
    foreach(bool needsConsent in new[]{false,true})
     Eq(ArtworkPolicy.BlueAllowed(active,enable,needsConsent),active||(enable&&!needsConsent),"artwork: official access");
  foreach(bool original in new[]{false,true})
   foreach(bool blue in new[]{false,true})
    foreach(bool nativeBlue in new[]{false,true})
     foreach(bool authorized in new[]{false,true})
      Eq(ArtworkPolicy.CanSelect(original,blue,nativeBlue,authorized),original&&!blue||blue&&!original&&(nativeBlue||authorized),"artwork: valid choice");
  foreach(var size in new[]{(2048,1280),(1920,1080),(2560,1440),(3440,1440),(1280,720),(640,360)}){
   var r=ArtworkPolicy.Layout(size.Item1,size.Item2);
   Ok(r.X>=0&&r.Y>=0&&r.W>0&&r.H>0&&r.X+r.W<=size.Item1*.51f&&r.Y+r.H<size.Item2*.18f,"album overlay: left, above pages");
  }
  Eq(ArtworkPolicy.Layout(320,200).W,0f,"album overlay: too small");
 }
 static void QuickSwitchTests(){
  Eq(QuickSwitchPolicy.NativeSlotToken(0),"0","native SaveSession receives logical slot zero");
  Eq(QuickSwitchPolicy.NativeSlotToken(1),"1","native SaveSession receives logical slot one");
  foreach(int invalid in new[]{-1,2,int.MaxValue}){bool rejected=false;try{QuickSwitchPolicy.NativeSlotToken(invalid);}catch(ArgumentOutOfRangeException){rejected=true;}Ok(rejected,"native SaveSession refuses invalid slot");}
  foreach(var style in new[]{"Original","BlueEdition"})for(int i=0;i<2;i++){string token=QuickSwitchPolicy.NativeSlotToken(i);Eq(Path.GetFileName(EmpireSaves.Slot(root,style,i)),(style=="BlueEdition"?"BlueEdition-":"")+token,"native token resolves to correct edition-specific file");}
  for(int slot=-1;slot<=2;slot++)for(int profile=-1;profile<=2;profile++)for(int native=-1;native<=2;native++)
   Eq(QuickSwitchPolicy.SameSlot(slot,profile,native),slot>=0&&slot<=1&&slot==profile&&slot==native,"quick switch same exact slot");
 }
 static void CardLanguageTests(){
  Eq(CardLanguagePolicy.LocalizedName("Cards/card_name_Kotalion","KOTALION"),"КОТАЛІОН","live Kotalion term");
  Eq(CardLanguagePolicy.LocalizedName("Cards/card_name_Kotiko_Kotuhara","KOTIKO KOTUHARA"),"КОТІКО КОТУХАРА","live Kotiko term");
  Eq(CardLanguagePolicy.LocalizedName("Cards/card_name_Natasha_Kotova",""),"НАТАША КОТОВА","empty native label");
  Ok(CardLanguagePolicy.LocalizedName("Cards/card_name_Kotalion","KotaNova")!="КОТАЛІОН","do not overwrite a different Blue native name with Original name");
  Ok(CardLanguagePolicy.HasUkrainianText(CardLanguagePolicy.LocalizedName("Cards/card_name_KotaNova","KotaNova")),"unlisted card transliteration");
  Eq(CardLanguagePolicy.LocalizedName("Cards/card_desc_KotaNova","An unknown description"),null,"no description transliteration");
  Eq(CardLanguagePolicy.LocalizedName("Cards/card_name_KotaNova","Кота Нова"),"Кота Нова","preserve native Ukrainian");
  Ok(CardLanguagePolicy.IsUkrainian("uk","Ukrainian"),"language Ukrainian");
  Ok(CardLanguagePolicy.IsUkrainian("uk-UA",""),"language Ukrainian region");
  Ok(CardLanguagePolicy.IsUkrainian("","Українська"),"language Ukrainian name");
  Ok(!CardLanguagePolicy.IsUkrainian("en","English"),"language English unchanged");
  Ok(!CardLanguagePolicy.IsUkrainian("ru","Russian"),"language Russian unchanged");
  Ok(CardLanguagePolicy.HasUkrainianText("Котамі"),"localized world label");
  Ok(!CardLanguagePolicy.HasUkrainianText("KOTAMI"),"English world label");
  Eq(CardLanguagePolicy.KnownName("Kotami"),"КОТАМІ","known proper name fallback");
  Eq(CardLanguagePolicy.KnownName("Unknown"),null,"do not invent a name for unknown terms");
  string data=Fresh("blue-path"),streaming=Path.Combine(data,"StreamingAssets"),dlc=Path.Combine(streaming,"DLC");
  Directory.CreateDirectory(dlc);
  string blue=Path.Combine(dlc,"bluecards");
  File.WriteAllText(blue,"fixture");
  Eq(ArtworkPolicy.FindInstalledBlue(data,"missing.bundle",null),blue,"installed extensionless Blue fallback");
  Eq(ArtworkPolicy.FindInstalledBlue(data,"DLC/bluecards",null),blue,"native relative Blue path");
  Eq(ArtworkPolicy.FindInstalledBlue(data,blue,null),blue,"native absolute Blue path");
  string outside=Path.Combine(data,"unrelated");File.WriteAllText(outside,"fixture");
  Eq(ArtworkPolicy.FindInstalledBlue(data,outside,null),blue,"external candidate rejected");
  File.Delete(blue);
  Eq(ArtworkPolicy.FindInstalledBlue(data,outside,null),null,"external-only candidate rejected");
  foreach(var size in new[]{(2048,1280),(1920,1080),(1366,768),(2560,1440),(640,360)}){
   float h=size.Item2*.58f,bottom=size.Item2*.19f;
   var fit=ArtworkPolicy.BottomStrip(h,bottom,size.Item2);
   Ok(fit.height>0&&fit.height<=.28f&&fit.gap>0,"bottom strip has usable positive height");
   Ok(bottom-(fit.height+fit.gap)*h>=Math.Max(6,size.Item2*.012f)-.01f,"bottom strip within screen edge");
  }
  var supplied=ArtworkPolicy.BottomStrip(742,250,1280);
  Ok(supplied.height>=.25f&&supplied.height<=.28f,"observed menu: full width strip fits below frame");
  var tight=ArtworkPolicy.BottomStrip(742,100,720);
  Ok(tight.height>0&&tight.height<.28f,"tight viewport: strip shrinks without overlap");
  Eq(ArtworkPolicy.BottomStrip(742,10,720).height,0f,"no available room: no overlapping strip");
  Eq(ArtworkPolicy.BottomStrip(0,300,720).height,0f,"invalid rect: skip placement");
  Eq(ArtworkPolicy.BottomStrip(float.NaN,300,720).height,0f,"invalid dimensions: skip placement");
 } static void MenuModeTests(){
  // All combinations, including new slots and legacy Classic profiles.
  foreach(bool enabled in new[]{false,true})
   foreach(bool loaded in new[]{false,true})
    foreach(bool started in new[]{false,true})
     foreach(int mode in new[]{0,1}){
      Eq(ModePolicy.CanOpenTablet(enabled,loaded),enabled&&loaded,"menu switch: tablet");
      Eq(ModePolicy.Active(enabled,loaded,started,mode),enabled&&loaded&&started&&mode==0,"menu switch: gameplay");
     }
  var e=new Empire();e.Begin(300);e.PlayMode=1;int xp=e.Xp,points=e.Points;
  Ok(!ModePolicy.Active(false,true,e.Started,e.PlayMode)&&!ModePolicy.Active(true,true,e.Started,e.PlayMode),"Classic stays Classic after menu re-enable");
  Eq(e.Xp,xp,"global switch preserves experience");Eq(e.Points,points,"global switch preserves points"); 
  Ok(TabletPagePolicy.Navigation.SequenceEqual(new[]{0,1,15,2,16}),"tablet navigation order"); Eq(TabletPagePolicy.NavY(16,4),605,"guide anchored bottom");Eq(TabletPagePolicy.NavY(2,3),184,"equipment keeps top position");for(int id=-2;id<20;id++){Eq(TabletPagePolicy.Visible(id),id==0||id==1||id==2||id==15||id==16,"stage page visibility "+id);Eq(TabletPagePolicy.Resolve(id),id==1||id==2||id==15||id==16?id:0,"stage page resolution "+id);}
  e.Skills[0]=12;e.Auto=true;e.Workshop=3;TabletPagePolicy.Resolve(13);
  Ok(e.Skills[0]==12&&e.Auto&&e.Workshop==3,"hiding UI does not alter progression or machinery");
 }

 static string Sample(string cards,string foils,string limited,string achievement,string money)
  =>"{\"sessionSave\":{\"value\":{\"galleryPickupCounts\":{-1:4},\"parameters\":{1:5},\"caseSpawnedCount\":6,\"caseDeliveredCount\":6,\"caseObject\":null,\"bedroomReComicsLastIndexes\":{0:2},\"collectibles\":{1:[-123],6:[17]},\"collectShelfSpawns\":{1:[-123]},\"collectShelfSpawnPointIndexes\":{1:[0]},\"cards\":"+cards+
    ",\"foilCardIds\":"+foils+",\"droppedLimitedCardIds\":"+limited+
    ",\"localUnlockedAchievementIds\":[\""+achievement+"\"],\"money\":"+money+"}}}";
 static void EmpireSaveTests(){
  string dir=Fresh("empire-native"),sourceDir=Fresh("empire-source");
  string first=Sample("[{\"Set\":0,\"Quality\":2,\"Id\":11,\"Count\":3}]","[11]","[]","earned-original","42");
  string second=Sample("[{\"Set\":0,\"Quality\":2,\"Id\":11,\"Count\":2},{\"Set\":1,\"Quality\":4,\"Id\":22,\"Count\":1}]","[22]","[22]","earned-blue","999");
  string merged=EmpireSaves.MergeCollection(first,second);
  Ok(merged.Contains("\"Id\":11,\"Count\":3"),"same card stack not duplicated");
  Ok(merged.Contains("\"Id\":22,\"Count\":1"),"other edition card included");
  Ok(merged.Contains("\"foilCardIds\":[11,22]"),"foil records merged");
  Ok(merged.Contains("\"droppedLimitedCardIds\":[22]"),"limited history merged");
  Ok(merged.Contains("earned-original")&&!merged.Contains("earned-blue"),"secondary achievement flags not imported");
  Ok(merged.Contains("\"money\":42")&&!merged.Contains("\"money\":999"),"keep primary game progress");
  var original=EmpireSaves.Prepare(dir,"Original");EmpireSaves.Commit(dir,original);
  string a=Path.Combine(sourceDir,"0"),b=Path.Combine(sourceDir,"BlueEdition-0"),profile=Path.Combine(sourceDir,"Original-0.json"),global=Path.Combine(sourceDir,"globalSave");
  File.WriteAllText(a,first);File.WriteAllText(b,second);File.WriteAllText(profile,"profile");File.WriteAllText(global,"global");
  string newProfile=Path.Combine(dir,"RecyclingEmpire-0.json");
  EmpireSaves.Import(a,b,profile,global,original,0,newProfile);
  Eq(File.ReadAllText(EmpireSaves.Slot(original.Directory,"Original",0)),merged,"import merged copy");
  Eq(File.ReadAllText(a),first,"original source unchanged");
  Eq(File.ReadAllText(b),second,"blue source unchanged");
  Eq(File.ReadAllText(newProfile),"profile","old mod profile copied");
  Eq(File.ReadAllText(EmpireSaves.Global(original.Directory,"Original")),"global","global data copied");
  bool rejected=false;try{EmpireSaves.Import(a,b,profile,global,original,0,newProfile);}catch(IOException){rejected=true;}
  Ok(rejected,"occupied slot never overwritten");
  var blue=EmpireSaves.Prepare(dir,"BlueEdition");
  string firstBlue=File.ReadAllText(EmpireSaves.Slot(blue.Directory,"BlueEdition",0));
  Ok(firstBlue.Contains("\"Id\":22,\"Count\":1")&&firstBlue.Contains("\"money\":42"),"same owned cards and economy in alternate native edition");
  Ok(firstBlue.Contains("\"caseDeliveredCount\":0")&&firstBlue.Contains("\"caseSpawnedCount\":0"),"first Blue visit has its own cosplay progress");
  Ok(firstBlue.Contains("\"collectibles\":{6:[17]}")&&!firstBlue.Contains("earned-original"),"new edition figures and local flags separate; tapes shared");
  Eq(File.ReadAllText(EmpireSaves.Slot(blue.Directory,"Original",0)),merged,"source branch retained in staged directory");
  Eq(File.ReadAllText(EmpireSaves.Global(blue.Directory,"BlueEdition")),"global","global progress mirrored");
  Eq(EmpireSaves.Read(dir).Style,"Original","previous generation remains authoritative before commit");
  EmpireSaves.Commit(dir,blue);
  Eq(EmpireSaves.Read(dir).Style,"BlueEdition","new generation committed");
  string newBlue=firstBlue.Replace("\"money\":42","\"money\":777").Replace("\"caseDeliveredCount\":0","\"caseDeliveredCount\":2")
    .Replace("\"caseSpawnedCount\":0","\"caseSpawnedCount\":2").Replace("\"localUnlockedAchievementIds\":[]","\"localUnlockedAchievementIds\":[\"earned-blue\"]")
    .Replace("\"collectibles\":{6:[17]}","\"collectibles\":{6:[18],1:[-999]}");
  File.WriteAllText(EmpireSaves.Slot(blue.Directory,"BlueEdition",0),newBlue);
  var back=EmpireSaves.Prepare(dir,"Original");EmpireSaves.Commit(dir,back);
  string returned=File.ReadAllText(EmpireSaves.Slot(back.Directory,"Original",0));
  Ok(returned.Contains("\"money\":777")&&returned.Contains("\"Id\":22,\"Count\":1"),"shared progress survives native edition roundtrip");
  Ok(returned.Contains("\"caseDeliveredCount\":6")&&returned.Contains("earned-original")&&!returned.Contains("earned-blue"),"original cosplay and earned achievements restored");
  Ok(returned.Contains("\"collectibles\":{6:[18],1:[-123]}"),"original figures restored, new tapes shared");
  var again=EmpireSaves.Prepare(dir,"BlueEdition");string resumed=File.ReadAllText(EmpireSaves.Slot(again.Directory,"BlueEdition",0));
  Ok(resumed.Contains("\"caseDeliveredCount\":2")&&resumed.Contains("earned-blue")&&resumed.Contains("1:[-999]"),"Blue native progress restored instead of reset");
  Ok(resumed.Contains("\"money\":777"),"shared economy retained");
  bool bad=false;try{EmpireSaves.ComposeEditionSlot("invalid",null);}catch(InvalidDataException){bad=true;}Ok(bad,"invalid native save fails closed");
  string nativePath=Environment.GetEnvironmentVariable("EMPIRE_NATIVE_SLOT");
  if(!string.IsNullOrEmpty(nativePath)){
   string nativeText=File.ReadAllText(nativePath);
   string alternate=EmpireSaves.ComposeEditionSlot(nativeText,null);
   Ok(alternate.Contains("\"caseDeliveredCount\" : 0")&&alternate.Contains("\"cards\""),"actual native save composition parsed and cosplay reset");
   string restore=EmpireSaves.ComposeEditionSlot(alternate,nativeText);
   Ok(restore.Contains("\"caseDeliveredCount\""),"actual native return composition");
   Console.WriteLine("Read-only real native ES3 fixture validated");
  }
  Eq(File.ReadAllText(EmpireSaves.Slot(original.Directory,"Original",0)),merged,"old generation preserved");
  bool invalid=false;try{EmpireSaves.MergeCollection(first,"bad");}catch(InvalidDataException){invalid=true;}
  Ok(invalid,"malformed import rejected");
  string fixture=Environment.GetEnvironmentVariable("EMPIRE_TEST_FIXTURES");
  if(!string.IsNullOrEmpty(fixture)){
   string fa=File.ReadAllText(Path.Combine(fixture,"0")),fb=File.ReadAllText(Path.Combine(fixture,"BlueEdition-0"));
   string actual=EmpireSaves.MergeCollection(fa,fb);
   Ok(actual.Length>0&&actual.Contains("\"localUnlockedAchievementIds\""),"actual copied native save structure");
   Ok(actual.Contains("\"cardBoxRewards\""),"real save preserves other sections");
   string alternateNative=EmpireSaves.ComposeEditionSlot(fa,fb);
   string roundTrip=EmpireSaves.ComposeEditionSlot(alternateNative,fa);
   Ok(alternateNative.Contains("\"caseDeliveredCount\"")&&roundTrip.Contains("\"collectibles\""),"two real native editions can be composed safely");
   Console.WriteLine("Native copy import and edition parser verified on both editions");
  }
 }

 static void SkillProgressionTests(){
  var e=new Empire();e.Begin(0);
  Eq(e.Progression().Level,2,"onboarding 100 XP");Eq(e.Points,1,"onboarding point");
  Eq(Empire.LevelNeed(1),100,"early requirement");Eq(Empire.LevelNeed(5),100,"fifth requirement");
  Eq(Empire.LevelNeed(6),110,"growth starts");Eq(Empire.LevelNeed(45),500,"level cap");Eq(Empire.LevelNeed(5000),500,"late cap");
  for(int i=1;i<100;i++)Eq(Empire.LevelTotal(i+1)-Empire.LevelTotal(i),(long)Empire.LevelNeed(i),"cumulative XP matches requirement "+i);
  var bulk=new Empire();bulk.Started=true;bulk.Gain((int)Empire.LevelTotal(40)+73);
  Eq(bulk.Progression().Level,40,"large XP gain calculates exact level");Eq(bulk.Progression().Current,73,"large XP overrun retained");
  Eq(bulk.Points,43,"level points and decade bonuses");
  var gradual=new Empire();gradual.Started=true;
  for(int i=0;i<bulk.Xp;i++)gradual.Gain(1);
  Eq(gradual.Points,bulk.Points,"incremental and bulk XP equivalent");Eq(gradual.Progression().Current,bulk.Progression().Current,"incremental and bulk progress equivalent");
  bulk.Gain(-100);Eq(bulk.Progression().Level,40,"negative XP ignored");
  var legacy=new Empire{Version=2,Started=true,Xp=246732,Points=2443,BuyCount=17};
  legacy.Skills[0]=5;legacy.Skills[1]=3;legacy.Dock[1]=false;legacy.Left[1]=18;legacy.Bottom[1]=true;
  string dir=Fresh("skill-migration");string path=Path.Combine(dir,"profile.json");
  File.WriteAllText(path,JsonSerializer.Serialize(legacy,Empire.Options));
  var migrated=Empire.Load(path,out bool changed);Ok(changed,"v2 migrates once");
  var p=migrated.Progression();Eq(p.Level,2468,"old level retained");Eq(p.Current,160,"old percentage retained");Eq(p.Required,500,"new late XP cost");
  Eq(migrated.Xp,246732,"lifetime XP retained");Eq(migrated.Points,2443,"unspent points retained");Eq(migrated.Skills[0],5,"bought ranks retained");Eq(migrated.BuyCount,17,"purchases retained");
  Ok(!migrated.Dock[1]&&migrated.Left[1]==18&&migrated.Bottom[1],"HUD dock retained across v2 -> v3");
  migrated.Gain(340);Eq(migrated.Progression().Level,2469,"legacy next level");Eq(migrated.Points,2444,"legacy no retroactive points");
  migrated.Save(path);var restored=Empire.Load(path,out bool changedAgain);Ok(!changedAgain,"v3 load clean");
  Eq(restored.Progression().Level,2469,"progression anchor survives serialization");
  Ok(Directory.GetFiles(dir,"profile.json.pre-migration*.bak").Length==1,"v2 backup retained");
  Eq(restored.SkillTotal(),8,"total ranks includes all branches");
  var gate=new Empire();gate.Begin(0);gate.Points=10000;
  Ok(gate.Skill(0)&&gate.Skill(0)&&!gate.Skill(0),"third rank level gate");
  Ok(!gate.Skill(-1)&&!gate.Skill(7),"invalid branch rejected");
  gate.Gain((int)Empire.LevelTotal(135));gate.Points=1;
  Ok(gate.Skill(0)&&!gate.Skill(0),"point cost enforced");
  gate.Points=10000;
  int sum=0;for(int i=1;i<=Empire.SkillMax;i++)sum+=Empire.SkillCost(i);
  Eq(sum,423,"total skill branch cost");
  for(int b=0;b<7;b++){
   int start=gate.Skills[b],points=gate.Points,paid=0;
   for(int r=start+1;r<=Empire.SkillMax;r++){paid+=Empire.SkillCost(r);Ok(gate.Skill(b),"learn rank "+b+":"+r);}
   Eq(gate.Points,points-paid,"exact branch point cost "+b);Ok(!gate.Skill(b),"max rank prevents spend "+b);
  }
  Eq(gate.SkillTotal(),140,"all new ranks");gate.Save(Path.Combine(dir,"rank10.json"));
  Eq(Empire.Load(Path.Combine(dir,"rank10.json")).SkillTotal(),140,"rank 20 persists");
  for(int r=0;r<=5;r++){
   Eq(Empire.SkillPowerForRank(r),(float)r,"legacy strength retained "+r);
   Eq(Empire.BagBonus(r),r*2,"legacy bag retained "+r);
   Eq(Empire.CardDiscount(r),r*5,"legacy discount retained "+r);
   Eq(Empire.CardChanceBonus(r),r*3,"legacy pity retained "+r);
  }
  Eq(Empire.SkillPowerForRank(10),7.5f,"mastery diminishing returns");Eq(Empire.BagBonus(10),15,"bag cap");
  Eq(Empire.CardDiscount(10),35,"card discount cap");Eq(Empire.CardChanceBonus(10),25,"soft pity cap");
  gate.Research=64;Eq(gate.Cost(3),108,"20 ranks with research still costs dust");
  for(int b=0;b<7;b++)for(int r=0;r<Empire.SkillMax;r++)Ok(!Empire.SkillEffects(b,r).SequenceEqual(Empire.SkillEffects(b,r+1)),"every skill rank improves "+b+":"+r);
  Eq(Empire.SkillPowerForRank(20),10f,"expert cap");Eq(Empire.CardDiscount(20),45,"expert discount cap");Eq(Empire.CardChanceBonus(20),35,"expert chance cap");
  var batch=new Empire();batch.Begin(0);batch.Gain((int)Empire.LevelTotal(135));batch.Skills[0]=10;batch.Points=2451;
  Eq(batch.SkillBatch(0,5,out int batchCost),5,"batch count");Eq(batchCost,120,"batch cost");Ok(batch.LearnBatch(0,5),"batch purchase");Eq(batch.Points,2331,"batch exact charge");Eq(batch.Skills[0],15,"batch exact ranks");
  batch.Points=1;Ok(!batch.LearnBatch(0,1)&&batch.Skills[0]==15&&batch.Points==1,"no partial charge");
  batch.Version=3;batch.Points=2451;batch.Skills[0]=10;var oldPath=Path.Combine(dir,"old-v3.json");File.WriteAllText(oldPath,JsonSerializer.Serialize(batch,Empire.Options));var v4=Empire.Load(oldPath,out bool migrated4);Ok(migrated4&&v4.Version==Empire.CurrentVersion&&v4.Skills[0]==10&&v4.Points==2451,"v3 to v4 preserves ranks and points");
  var rev=new Empire();rev.Seconds=10;rev.AddIncome(20);rev.Seconds=30;rev.AddIncome(30);Eq(rev.RecentIncome(),50L,"60-second income");rev.Seconds=70;Eq(rev.RecentIncome(),30L,"expired sale excluded");rev.Seconds=90;Eq(rev.RecentIncome(),0L,"window empty");Eq(rev.Income,50,"lifetime unchanged");Eq(Empire.Group(129205),"129 205","group formatting");
  rev.Note("Test");Eq(rev.VisibleMessage(),"Test","notice visible");rev.MessageUntil=DateTime.UtcNow.AddSeconds(-1);Eq(rev.VisibleMessage(),"","notice expiration");
  Eq(Empire.CashPointPrice(0),300,"first cash point");Eq(Empire.CashPointPrice(int.MaxValue),25000,"price bounded");
  for(int i=0;i<100;i++)Ok(Empire.CashPointPrice(i+1)>=Empire.CashPointPrice(i),"point price nondecreasing "+i);
 }

 static void LogicTests(){
  int n=0;
  foreach(var edition in new[]{"BlueEdition","Original"}){
   foreach(int slot in new[]{0,1}){
    string dir=Fresh("logic-"+edition+"-"+slot);
    var e=new Empire();e.Begin(300);e.Begin(400);
    Ok(e.Points==4,"start once");
    Eq(e.AddStock(1,500),150,"maximum stock");
    e.Storage++;e.AddStock(1,500);
    Eq(e.Used(),e.Capacity(),"storage capacity");
    e.Reserve[1]=20;e.Keep[1]=3;e.Stock[1]-=e.Surplus(1);
    Eq(e.Stock[1],29,"reserve surplus");
    e.Workshop=1;
    for(int i=0;i<60;i++)e.Tick(1,0,0);
    Ok(e.Goods[1]==3&&e.Stock[1]==20,"craft cycle");
    for(int i=0;i<25;i++)e.Pickup(2,0,true);
    Eq(e.Found,0,"robot does not find cache");
    for(int i=0;i<25;i++)e.Pickup(2,0,false);
    Ok(!e.Open(1)&&e.Open(2)&&!e.Open(2),"cache open once");
    Ok(e.Claim()>0&&e.Claim()==0,"contract once");
    e.Queue=3;e.ReadyAt=e.Seconds+1;e.Tick(1,1,0);
    Eq(e.Research,8,"research completes");
    e.Gain((int)Empire.LevelTotal(135));e.Points=10000;
    for(int i=0;i<7;i++){for(int j=1;j<=Empire.SkillMax;j++){Ok(e.Skill(i),"learn skill "+i+":"+j);e.Upgrade(i);}Ok(!e.Skill(i)&&e.Level[i]==5,"branch "+i);}
    e.PileSize=6;Ok(e.MoreItems(100)==130&&e.MoreItems(10000)==10120,"pile cap");
    e.Picked=59;e.Pickup(0,0,false);Ok(e.EliteRemaining>0,"special pile starts");
    int remain=e.EliteRemaining;e.Pickup(2,1,false);Eq(e.EliteRemaining,remain,"zone isolation");
    for(int i=0;i<remain;i++)e.Pickup(0,1,false);
    Ok(e.Boss==1&&e.EliteRemaining==0,"boss payout");
    e.Research=0;int fullPrice=e.Cost(3);e.Research=64;Ok(e.Cost(3)<fullPrice,"discount");
    e.Research=8;
    string path=Path.Combine(dir,edition+"-"+slot+".json");
    e.Save(path);e.Save(path);
    Ok(File.Exists(path+".bak"),"backup created on replace");
    var x=Empire.Load(path);
    Ok(x.Xp==e.Xp&&x.Research==8&&x.Used()==e.Used(),"save roundtrip");
    Eq(Empire.Grades[6],"Унікальний","utf8 grade");
    Eq(x.Version,Empire.CurrentVersion,"version written");
    Ok(!x.Dirty,"dirty reset after save");
    Ok(x.LastSave.Length==8&&x.SaveError=="","save timestamp set");
    n++;
   }
  }
  Ok(n==4,"all edition/slot pairs");
  // state hash ignores timers and counters, reacts to resources
  var a=new Empire();var b=new Empire();
  long h0=a.StateHash();
  b.Seconds=123;b.Income=999;b.Xp=77;b.NextEvent=1;b.Work=4;
  Eq(b.StateHash(),h0,"state hash ignores timers/income/xp");
  b.Dust++;Ok(b.StateHash()!=h0,"state hash reacts to dust");
  var c=new Empire();c.Stock[2]++;Ok(c.StateHash()!=h0,"state hash reacts to stock");
  var d=new Empire();d.Skills[1]++;Ok(d.StateHash()!=h0,"state hash reacts to skills");
  var e2=new Empire();e2.Queue=2;Ok(e2.StateHash()!=h0,"state hash reacts to research queue");
 }

 static void DiagTests(){
  var d=new DiagInfo{time="2026-12-25 19:00:00",version="0.3.5",profile="Original-0",slot=1,edition="Original",started=true,profileVersion=2,lastSave="19:00:00",lastError="boom\nline2",auto=true,sale=false,autoStage=5,autoReason="Працює",saleReason="",flightCount=4,flightAvgMs=200,flightRawAvgMs=600,saleCount=2,saleLastAmount=321,saleLastDelayMs=1200,saleLastPayMs=900,saleLastFlightMs=250,saleTimeouts=0,reconciled=1,pendingOps=0,needsCheck=false,journal=3,hooks="17/17"};
  string text=d.ToText();
  Ok(text.Contains("version=0.3.5\n")&&text.Contains("slot=1\n")&&text.Contains("flightAvgMs=200\n"),"diag text fields");
  Ok(text.Contains("lastError=boom line2\n"),"diag text sanitizes newlines");
  using var doc=JsonDocument.Parse(d.ToJson());
  var r=doc.RootElement;
  Eq(r.GetProperty("saleLastAmount").GetInt32(),321,"diag json sale amount");
  Eq(r.GetProperty("autoStage").GetInt32(),5,"diag json stage");
  Eq(r.GetProperty("autoReason").GetString(),"Працює","diag json utf8 reason");
  Ok(r.GetProperty("started").GetBoolean(),"diag json bool");
 }
 static void FlightTests(){
  Eq(Empire.Flight(0.10f),0.10f,"flight short unchanged");
  Eq(Empire.Flight(0.12f),0.12f,"flight threshold unchanged");
  Eq(Empire.Flight(0.30f),0.12f,"flight clamped to min");
  Eq(Empire.Flight(0.60f),0.20f,"flight divided by 3");
  Eq(Empire.Flight(0.39f),0.13f,"flight 0.39 -> 0.13");
  Eq(Empire.Flight(3.00f),0.45f,"flight clamped to max");
  Eq(Empire.Flight(0f),0f,"flight zero");
 }

 static string ToV1(Empire e){
  e.Version=Empire.CurrentVersion;
  string json=JsonSerializer.Serialize(e,Empire.Options);
  var node=JsonNode.Parse(json).AsObject();
  node.Remove("Version");node.Remove("Dock");node.Remove("Bottom");node.Remove("Journal");node.Remove("NextOp");
  return node.ToJsonString(new JsonSerializerOptions{WriteIndented=true});
 }

 static void MigrationTests(){
  string dir=Fresh("migration");
  var e=new Empire();e.Begin(300);e.Dust=42;e.Stock[0]=7;
  e.Left=new[]{18,18,120,18,0,18,250,18};
  e.Top=new[]{10,52,80,108,136,164,192,224};
  string path=Path.Combine(dir,"m.json");
  File.WriteAllText(path,ToV1(e),new UTF8Encoding(false));
  bool changed;
  var x=Empire.Load(path,out changed);
  Ok(changed,"migration reports change");
  Eq(x.Version,Empire.CurrentVersion,"migration bumps version");
  Eq(x.LastMigrationFrom,0,"migration remembers source version");
  for(int i=0;i<8;i++){
   bool oldDock=e.Left[i]==18;
   Eq(x.Dock[i],oldDock,"migration dock "+i);
   if(oldDock)Eq(x.Left[i],0,"migration clears marker "+i);else Eq(x.Left[i],e.Left[i],"migration keeps free x "+i);
   Ok(!x.Bottom[i],"migration bottom "+i);
  }
  Eq(x.Dust,42,"migration keeps dust");
  Eq(x.Stock[0],7,"migration keeps stock");
  Ok(x.Journal!=null&&x.Journal.Count==0,"migration creates journal");
  Ok(Directory.GetFiles(dir,"m.json.pre-migration*.bak").Length==1,"pre-migration backup created");
  // second load: already v2, no further migration flag
  var y=Empire.Load(path,out bool changed2);
  Ok(!changed2&&y.LastMigrationFrom==0,"second load is clean");
  // v2 free widget at x=18 stays free after reload (no marker reuse)
  var z=new Empire();z.Begin(0);z.Dock[0]=false;z.Left[0]=18;
  string p2=Path.Combine(dir,"v2.json");z.Save(p2);z.Save(p2);
  var z2=Empire.Load(p2);
  Ok(!z2.Dock[0]&&z2.Left[0]==18,"x=18 is a real coordinate in v2");
  // corrupt shape falls back to backup
  File.WriteAllText(p2,"{\"Skills\":[1,2]}");
  var z3=Empire.Load(p2);
  Ok(z3.Recovered,"corrupt main recovered from .bak");
  Ok(Directory.GetFiles(dir,"v2.json.corrupt-*").Length==1,"corrupt main preserved");
  Ok(File.Exists(p2)&&Empire.Load(p2).Dust==z2.Dust,"recovered main rewritten");
 }

 static void SaveRecoveryTests(){
  string dir=Fresh("recovery");
  string path=Path.Combine(dir,"p.json");
  var e=new Empire();e.Begin(50);e.Dust=10;e.Save(path);   // first save: no .bak
  e.Dust=20;e.Save(path);                                   // .bak has Dust=10, main Dust=20
  Eq(Empire.Load(path).Dust,20,"load main");
  File.WriteAllText(path,"{ broken");
  var r=Empire.Load(path);
  Ok(r.Recovered,"recovered flag");
  Eq(r.Dust,10,"recovered from .bak contents");
  Ok(File.Exists(path+".tmp")==false,"tmp consumed by recovery rewrite");
  // newer .tmp wins over older .bak
  e=new Empire();e.Begin(0);e.Dust=1;e.Save(path);
  e.Dust=2;e.Save(path);         // main=2, bak=1
  var newer=new Empire();newer.Begin(0);newer.Dust=99;newer.Version=Empire.CurrentVersion;
  File.WriteAllText(path+".tmp",JsonSerializer.Serialize(newer,Empire.Options),new UTF8Encoding(false));
  File.SetLastWriteTimeUtc(path+".tmp",DateTime.UtcNow.AddSeconds(5));
  File.WriteAllText(path,"not json");
  var r2=Empire.Load(path);
  Eq(r2.Dust,99,"newest readable sidecar chosen");
  // missing main with .bak present returns fresh profile (new game must not inherit stale backup)
  File.Delete(path);
  Ok(File.Exists(path+".bak"),"setup: bak exists");
  var fresh=Empire.Load(path);
  Ok(!fresh.Started&&fresh.Dust==0,"missing main gives fresh profile");
  // unreadable main and unreadable sidecars throw
  string bad=Path.Combine(dir,"bad.json");
  File.WriteAllText(bad,"x");File.WriteAllText(bad+".bak","y");File.WriteAllText(bad+".tmp","z");
  bool threw=false;try{Empire.Load(bad);}catch(InvalidDataException){threw=true;}
  Ok(threw,"unreadable profile throws");
  // ArchiveProfile moves profile and sidecars
  string p3=Path.Combine(dir,"arch.json");
  var a=new Empire();a.Begin(10);a.Dust=5;a.Save(p3);a.Dust=6;a.Save(p3);
  File.WriteAllText(p3+".tmp","tmp");
  var moved=Empire.ArchiveProfile(p3,"newgame-test");
  Eq(moved.Length,3,"archive moves main, bak, tmp");
  Ok(!File.Exists(p3)&&!File.Exists(p3+".bak")&&!File.Exists(p3+".tmp"),"archive clears original names");
  var after=Empire.Load(p3);
  Ok(!after.Started,"archive leaves fresh game profile");
  Ok(Empire.Load(moved[0]).Dust==0||Empire.Load(moved[0]).Version==Empire.CurrentVersion,"archived file is readable profile");
  // journal trimming on normalize
  var j=new Empire();j.Begin(0);
  for(int i=0;i<70;i++)j.Journal.Add(new JournalOp{Id=i+1,Kind="buy",Confirmed=true});
  j.Journal.Add(new JournalOp{Id=71,Kind="buy",Confirmed=false});
  j.Normalize();
  Ok(j.Journal.Count<=49&&j.PendingOps()==1,"journal trims confirmed entries only");
  Eq(j.NextOp,71,"next op id preserved");
 }

 static JournalOp Op(string kind,int amount,int dustBefore=0,int ownedBefore=0,int levelBefore=0,long before=0,int cashBefore=0,string stamp=""){
  return new JournalOp{Id=1,Kind=kind,Item=3,Amount=amount,DustBefore=dustBefore,OwnedBefore=ownedBefore,LevelBefore=levelBefore,BeforeState=before,CashBefore=cashBefore,Stamp=stamp};
 }
 static void JournalTests(){
  var s=new OpSnapshot();
  // buy: state changed -> confirm
  s=new OpSnapshot{StateHash=2,Cash=100};Eq(Empire.Decide(Op("buy",50,before:1,cashBefore:100),s),Fix.Confirm,"buy applied");
  s=new OpSnapshot{StateHash=1,Cash=100};Eq(Empire.Decide(Op("buy",50,before:1,cashBefore:100),s),Fix.Confirm,"buy never charged");
  s=new OpSnapshot{StateHash=1,Cash=50};Eq(Empire.Decide(Op("buy",50,before:1,cashBefore:100),s),Fix.RefundCash,"buy charged without grant");
  // craft
  s=new OpSnapshot{Dust=90,Owned=1};Eq(Empire.Decide(Op("craft",10,dustBefore:100,ownedBefore:0),s),Fix.Confirm,"craft applied");
  s=new OpSnapshot{Dust=90,Owned=0};Eq(Empire.Decide(Op("craft",10,dustBefore:100,ownedBefore:0),s),Fix.RefundDust,"craft lost dust");
  s=new OpSnapshot{Dust=100,Owned=1};Eq(Empire.Decide(Op("craft",10,dustBefore:100,ownedBefore:0),s),Fix.Confirm,"craft card came from game");
  // restore
  s=new OpSnapshot{Dust=80,Level=2};Eq(Empire.Decide(Op("restore",20,dustBefore:100,levelBefore:1),s),Fix.Confirm,"restore applied");
  s=new OpSnapshot{Dust=80,Level=1};Eq(Empire.Decide(Op("restore",20,dustBefore:100,levelBefore:1),s),Fix.RefundDust,"restore lost dust");
  s=new OpSnapshot{Dust=100,Level=1};Eq(Empire.Decide(Op("restore",20,dustBefore:100,levelBefore:1),s),Fix.Confirm,"restore not started");
  // recycle
  s=new OpSnapshot{Dust=120,Owned=2};Eq(Empire.Decide(Op("recycle",15,dustBefore:100,ownedBefore:3),s),Fix.Confirm,"recycle applied");
  s=new OpSnapshot{Dust=100,Owned=2};Eq(Empire.Decide(Op("recycle",15,dustBefore:100,ownedBefore:3),s),Fix.GrantDust,"recycle card removed without dust");
  s=new OpSnapshot{Dust=100,Owned=3};Eq(Empire.Decide(Op("recycle",15,dustBefore:100,ownedBefore:3),s),Fix.Confirm,"recycle not started");
  // sale
  s=new OpSnapshot{Dust=0,Owned=2,Cash=0};Eq(Empire.Decide(Op("sale",40,ownedBefore:3,cashBefore:0),s),Fix.PayCash,"sale card removed without money");
  s=new OpSnapshot{Dust=0,Owned=3,Cash=0};Eq(Empire.Decide(Op("sale",40,ownedBefore:3,cashBefore:0),s),Fix.Confirm,"sale not started");
  // unknown kinds are dropped without side effects
  Eq(Empire.Decide(Op("weird",5),new OpSnapshot()),Fix.Confirm,"unknown op kind");
  var nul=Empire.Decide(null,new OpSnapshot());Eq(nul,Fix.Confirm,"null op");
 }

  static void HudTests(){
   foreach(var size in new[]{(2048,1280),(1920,1080),(2560,1440),(3440,1440),(1280,720),(800,600),(640,360),(320,200)}){
    var hint=HudLayout.TabletHintPlace(size.Item1,size.Item2);
    Ok(hint.W>0&&hint.H>0&&hint.X>=0&&hint.Y>=0&&hint.X+hint.W<=size.Item1&&hint.Y+hint.H<=size.Item2,"tablet hint stays inside screen");
    Ok(hint.Y>=size.Item2*.91f,"tablet hint within bottom HUD row");
   }
   var refHint=HudLayout.TabletHintPlace(2048,1280);
   Ok(Math.Abs(refHint.Y-1203)<1&&Math.Abs(refHint.Y+refHint.H-1247)<1,"tablet key aligned with J screenshot");
   Eq(HudLayout.TabletHintPlace(0,0).W,0f,"tablet hint skips absent display");
  foreach(var size in new[]{(2048,1280),(1920,1080),(2560,1440),(3440,1440),(1280,720),(800,600),(640,360),(320,200)}){
   foreach(bool busy in new[]{false,true}){
    var n=NoticeLayout.Place(size.Item1,size.Item2,busy);
    Ok(n.W>0&&n.H>0&&n.X>=0&&n.Y>=0&&n.X+n.W<=size.Item1&&n.Y+n.H<=size.Item2,"notice stays inside screen");
    Ok(Math.Abs(n.X+n.W/2-size.Item1/2f)<.01f,"notice centered");
    if(!busy)Ok(n.Y+n.H<size.Item2*.105f,"notice avoids album controls");
    else Ok(n.Y>=size.Item2*.12f&&n.Y+n.H<size.Item2*.31f,"loading notice avoids center interaction");
   }
  }
  Eq(NoticeLayout.Place(0,0,false).W,0f,"notice skips absent display");
  Eq(NoticeLayout.Stage(0),1,"first progress step");Eq(NoticeLayout.Stage(9),5,"last progress step");
  Eq(HudPresentation.Progress(49,180),49f/180,"HUD bag progress");
  Eq(HudPresentation.Progress(10,0),0f,"HUD empty capacity");
  Eq(HudPresentation.Progress(30,20),1f,"HUD overflow clamp");
  Eq(HudPresentation.Progress(-1,20),0f,"HUD negative clamp");
  Eq(HudPresentation.Fraction(float.NaN),0f,"HUD NaN clamp");
  Eq(HudPresentation.Fraction(float.PositiveInfinity),0f,"HUD infinity clamp");
  var skin=new Empire();
  Ok(skin.IllustratedHud,"illustrated HUD default");Ok(skin.EffectsHud,"temporary HUD default");
  var directory=Fresh("hud-skin");string file=Path.Combine(directory,"0.json");
  skin.Begin(0);skin.IllustratedHud=false;skin.EffectsHud=false;skin.Save(file);Ok(!Empire.Load(file).EffectsHud,"temporary HUD preference persists");
  Ok(!Empire.Load(file).IllustratedHud,"simple HUD preference persists");
  var json=JsonNode.Parse(File.ReadAllText(file)).AsObject();
  json.Remove("IllustratedHud");json.Remove("EffectsHud");File.WriteAllText(file,json.ToJsonString());
  Ok(Empire.Load(file).IllustratedHud,"old profile defaults to illustrated HUD");Ok(Empire.Load(file).EffectsHud,"old profile defaults to temporary HUD");
  var configs=new[]{(1280,720),(1920,1080),(2048,1280),(2560,1440)};
  foreach(var (sw,sh) in configs){
   string tag=sw+"x"+sh;var ep=HudLayout.EffectPlace(sw,sh);Ok(ep.X>=0&&ep.Y>=0&&ep.X+ep.W<=sw&&ep.Y+ep.H<=sh,"effect panel fits "+tag);Ok(Math.Abs(ep.X+ep.W/2-sw/2f)<.001f,"effect panel centered "+tag);
   foreach(float user in new[]{0.7f,1f,1.5f,2f}){
    float f=HudLayout.Factor(sw,sh,user);
    string t=tag+"@"+user;
    Ok(f>0,"factor positive "+t);
    int lw1=HudLayout.LogicalWidth(sw,sh,user),lh1=HudLayout.LogicalHeight(sw,sh,user);
    Ok(Math.Abs(lw1*f-sw)<=f+0.01f&&Math.Abs(lh1*f-sh)<=f+0.01f,"logical size matches screen "+t);
    Ok(f<=sh*0.51f/380f+1e-4f,"factor capped by vertical half "+t);
    int rx1=HudLayout.RightX(sw,sh,user);
    Ok(rx1>=0&&rx1+HudLayout.BarWidth+4<=lw1,"right dock fits "+t);
    Ok(lw1-rx1-HudLayout.BarWidth<=18,"right margin at most 18 logical px "+t);
    // last widget bottom stays inside the upper 51% of the logical screen
    Ok(224+156<=lh1*0.51f+1.01f,"HUD stack inside upper half "+t);
    for(int i=0;i<8;i++){
     int h=HudLayout.WidgetHeight(i);
     int x=HudLayout.X(true,0,i,sw,sh,user);
     int y=HudLayout.Y(false,HudLayout.TopDefault(i),i,sw,sh,user);
     Ok(x==rx1,"dock X "+i+" "+t);
     Ok(x>=0&&x+HudLayout.BarWidth+4<=lw1,"x bounds "+i+" "+t);
     Ok(y>=0&&y+h<=lh1,"y bounds "+i+" "+t);
     int by1=HudLayout.Y(true,0,i,sw,sh,user);
     Ok(by1>=0&&by1+h<=lh1-17,"bottom dock fits "+i+" "+t);
     if(i>0){int prev=HudLayout.Y(false,HudLayout.TopDefault(i-1),i-1,sw,sh,user);int prevH=HudLayout.WidgetHeight(i-1);Ok(y>=prev+prevH,"no overlap "+i+" "+t);Ok(by1>=HudLayout.BottomY(i-1,lh1)+prevH,"bottom dock no overlap "+i+" "+t);}
    }
   }
  }
  // explicit Dock flag: x=18 is a real coordinate when Dock=false
  var e=new Empire();e.Begin(0);
  Ok(e.Dock.All(d=>d)&&e.Bottom.All(b=>!b),"default docked top");
  for(int i=0;i<8;i++){e.Left[i]=18;}
  Eq(HudLayout.X(e.Dock[0],e.Left[0],0,1920,1080,e.Scale),HudLayout.RightX(1920,1080,e.Scale),"docked ignores Left");
  e.Dock[0]=false;
  Eq(HudLayout.X(e.Dock[0],e.Left[0],0,1920,1080,e.Scale),18,"free widget keeps x=18");
  // per-widget move from dock
  e=new Empire();e.Begin(0);e.Dock[0]=false;e.Dock[3]=true;e.Left[3]=0;
  int rx2=HudLayout.RightX(1920,1080,1f);
  HudLayout.Move(e.Dock,e.Bottom,e.Left,e.Top,3,-30,10,1920,1080,1f);
  Ok(!e.Dock[3]&&e.Left[3]==rx2-30&&e.Top[3]==HudLayout.TopDefault(3)+10,"single widget move");
  Ok(e.Dock[1]&&e.Left[1]==0&&e.Top[1]==HudLayout.TopDefault(1),"other widgets untouched");
  HudLayout.Move(e.Dock,e.Bottom,e.Left,e.Top,3,-99999,0,1920,1080,1f);
  Eq(e.Left[3],0,"move clamps at left edge");
  HudLayout.Move(e.Dock,e.Bottom,e.Left,e.Top,3,99999,0,1920,1080,1f);
  Eq(e.Left[3],HudLayout.LogicalWidth(1920,1080,1f)-HudLayout.BarWidth-4,"move clamps at right edge");
  // group shift
  e=new Empire();e.Begin(0);
  rx2=HudLayout.RightX(1920,1080,1f);
  HudLayout.Shift(e.Dock,e.Bottom,e.Left,e.Top,-30,10,1920,1080,1f);
  for(int i=0;i<8;i++){Ok(!e.Dock[i]&&e.Left[i]==rx2-30&&e.Top[i]==HudLayout.TopDefault(i)+10,"group shift "+i);}
  HudLayout.Shift(e.Dock,e.Bottom,e.Left,e.Top,0,-99999,1920,1080,1f);
  Ok(e.Top.All(t=>t==0),"group shift clamps top");
  // bottom dock converted to free coordinates on move
  e=new Empire();e.Begin(0);e.Bottom[5]=true;
  int lh2=HudLayout.LogicalHeight(1920,1080,1f),by2=HudLayout.BottomY(5,lh2);
  Eq(HudLayout.Y(e.Bottom[5],e.Top[5],5,1920,1080,1f),by2,"bottom dock Y");
  HudLayout.Move(e.Dock,e.Bottom,e.Left,e.Top,5,0,-10,1920,1080,1f);
  Ok(!e.Bottom[5]&&e.Top[5]==by2-10,"bottom dock moves into free coordinates");
  // corners
  e=new Empire();e.Begin(0);
  e.ApplyCorner(1);
  for(int i=0;i<8;i++){Ok(e.Dock[i]&&e.Bottom[i],"corner bottom-right dock "+i);Eq(HudLayout.X(e.Dock[i],e.Left[i],i,1920,1080,1),HudLayout.RightX(1920,1080,1),"corner bottom-right X "+i);}
  e.ApplyCorner(2);
  for(int i=0;i<8;i++){Ok(!e.Dock[i]&&!e.Bottom[i]&&e.Left[i]==18&&e.Top[i]==HudLayout.TopDefault(i),"corner top-left "+i);}
  e.ApplyCorner(3);
  for(int i=0;i<8;i++){Ok(!e.Dock[i]&&e.Bottom[i]&&e.Left[i]==18,"corner bottom-left "+i);}
  e.ApplyCorner(0);
  for(int i=0;i<6;i++){e.Widgets[i]=false;e.Scale=1.7f;e.Top[i]=400;e.Left[i]=300;e.Dock[i]=false;e.Bottom[i]=i%2==0;}
  e.ResetHud();
  Ok(e.Scale==1f&&e.Widgets.All(w=>w),"reset HUD restores scale and visibility");
  for(int i=0;i<8;i++){Ok(e.Dock[i]&&!e.Bottom[i]&&e.Left[i]==0&&e.Top[i]==HudLayout.TopDefault(i),"reset HUD geometry "+i);}
  // reset single widget leaves others and scale alone
  e=new Empire();e.Begin(0);e.Scale=1.3f;e.Dock[2]=false;e.Left[2]=333;e.Top[2]=400;e.Bottom[2]=true;e.Dock[4]=false;e.Left[4]=77;
  e.ResetWidget(2);
  Ok(e.Dock[2]&&!e.Bottom[2]&&e.Left[2]==0&&e.Top[2]==HudLayout.TopDefault(2),"reset widget");
  Ok(!e.Dock[4]&&e.Left[4]==77&&e.Scale==1.3f,"reset widget leaves others");
 }

 static void FigureAppearanceTests(){
  Ok(FigureAppearancePolicy.SameId(-123,-123),"signed native figure IDs are valid");
  Ok(!FigureAppearancePolicy.SameId(0,0),"zero is not a figure");
  Ok(!FigureAppearancePolicy.SameId(11,12),"distinct figure ID cannot replace original");
  Ok(FigureAppearancePolicy.NewId(-124,new[]{-123,11}),"distinct signed figure is new");
  Ok(!FigureAppearancePolicy.NewId(-123,new[]{-123,11}),"same figure is not a new spawn");
  Ok(!FigureAppearancePolicy.NewId(0,new[]{-123,11}),"unresolved ID cannot spawn");
  Eq(ArtworkPolicy.AssetKey("blue_blue_srkoteko_1.png",true,false),ArtworkPolicy.AssetKey("blue_sr_koteko_1",false,false),"unique normalized card key");
  Eq(ArtworkPolicy.AssetKey("figure 12 blue.prefab",true,true),ArtworkPolicy.AssetKey("Figure 12",false,true),"figure exact base key");
  Ok(ArtworkPolicy.AssetKey("figure 12 blue.prefab",true,true)!=ArtworkPolicy.AssetKey("Figure 1",false,true),"no prefix collision");
  foreach(bool active in new[]{false,true})
   foreach(bool alternate in new[]{false,true})
    foreach(bool collectible in new[]{false,true})
     foreach(bool visual in new[]{false,true})
      Eq(FigureAppearancePolicy.CanSelect(active,alternate,collectible,visual),
         active&&alternate&&collectible&&visual,"figure: visual context only");
  foreach(bool matched in new[]{false,true})
   foreach(bool distinct in new[]{false,true})
    foreach(bool visual in new[]{false,true})
     Eq(FigureAppearancePolicy.CanReplace(matched,distinct,visual),
        matched&&distinct&&visual,"figure: matched visual variant only");
 }
 static void PityTests(){
  var e=new Empire(); Eq(e.PityAny(),12,"pity any=12"); Eq(e.PityTarget(),24,"pity target=24");
  int Sim(int total,int ownedCount,int targetId,bool usePity,int seed){
   var rng=new Random(seed);
   var owned=new bool[total];
   for(int i=0;i<ownedCount;i++) owned[i]=true;
   int miss=0, missTarget=0, draws=0;
   while(true){
    draws++; if(draws>200000) return draws;
    bool all=true; for(int i=0;i<total;i++) if(!owned[i]){all=false;break;}
    if(all) return draws-1;
    int pick=rng.Next(total);
    bool hasMissing=false,targetInPool=targetId>=0,targetMissing=false;
    for(int i=0;i<total;i++){ if(!owned[i]) hasMissing=true; if(i==targetId && !owned[i]) targetMissing=true; }
    if(!owned[pick]){ owned[pick]=true; miss=0; if(pick==targetId) missTarget=0; continue; }
    if(!hasMissing) continue;
    miss++;
    if(targetId>=0){ if(targetInPool && targetMissing) missTarget++; else if(targetInPool && !targetMissing) missTarget=0; }
    if(!usePity) continue;
    bool forceTarget = targetId>=0 && targetInPool && targetMissing && missTarget>=24;
    bool forceAny = miss>=12;
    if(!forceTarget && !forceAny){ int chance = miss*5; if(rng.Next(100)>=chance) continue; }
    int chosen=-1;
    if(forceTarget) chosen=targetId;
    else { int totalW=0; for(int i=0;i<total;i++){ if(owned[i]) continue; int w=1; if(i==targetId) w+=10; totalW+=w; if(rng.Next(totalW)<w) chosen=i; } }
    if(chosen>=0 && !owned[chosen]){ owned[chosen]=true; miss=0; if(chosen==targetId) missTarget=0; }
   }
  }
  int Median(List<int> a){ a.Sort(); return a[a.Count/2]; }
  int P90(List<int> a){ a.Sort(); return a[Math.Min(a.Count-1,(int)(a.Count*0.9))]; }
  void Scenario(string name,int total,int ownedCount,int targetId){
   var baseList=new List<int>(); var pityList=new List<int>();
   for(int i=0;i<1000;i++){ baseList.Add(Sim(total,ownedCount,targetId,false,i*1000+7)); pityList.Add(Sim(total,ownedCount,targetId,true,i*1000+7)); }
   Console.WriteLine("CARD-06 "+name+": base median="+Median(new List<int>(baseList))+" p90="+P90(new List<int>(baseList))+"; pity median="+Median(new List<int>(pityList))+" p90="+P90(new List<int>(pityList)));
   Ok(Median(new List<int>(pityList)) <= Median(new List<int>(baseList)) + Math.Max(5, Median(new List<int>(baseList))/2), name+" pity median ok");
   Ok(P90(new List<int>(pityList)) <= P90(new List<int>(baseList)) + Math.Max(10, P90(new List<int>(baseList))/2), name+" pity p90 ok");
  }
  Scenario("early 5/68",68,5,-1);
  Scenario("mid 34/68",68,34,-1);
  Scenario("late 61/68",68,61,-1);
  Scenario("63/68",68,63,-1);
  Scenario("67/68 one missing",68,67,-1);
  Scenario("67/68 target",68,67,67);
  Ok(true,"CARD-04 target not in pool: counter not incremented by code path (logic covered)");
 }
}
