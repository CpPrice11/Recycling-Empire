using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json.Serialization;
namespace Expanded;

// Only the two foundation branches are live. Five ten-rank nodes each.
public static class SkillTree {
 public const int RankCap=10,NodeCount=10,TotalCap=100;
 public static readonly string[] Names={"Місткість мішка","Витривалість","Ритм збору","Майстерність збору","Серійний збір","Вигідна здача","Великі угоди","Знання карток","Досвід торгівлі","Цінні знахідки"};
 public static readonly string[] Short={"Мішок","Витривалість","Ритм збору","Майстерність","Серійний збір","Вигідна здача","Великі угоди","Знання карток","Досвід торгівлі","Цінні знахідки"};
 public static readonly string[] MasteryNames={"Резервний відсік","Другий подих","Підстрахування","Досвідчений збирач","Ідеальна серія","Дрібний опт","Великий чек","Архіваріус","Точний облік","Колекційний джекпот"};
 public static readonly string[] MasteryText={"Ще 5 місць у мішку","За енергії ≤25%:\n−3% решти витрат","Один раз за серію від 10:\n+3 с захисту","Кожен 25-й ручний збір:\n+1 XP (без множника пива)","За досягнення 100 у серії: +10 XP","Виплати 50–249 $: ще +5%","Виплати від 1000 $:\n+5%, до 100 $","Кожен 10-й дублікат: +5 XP","Дрібні виплати накопичують\nчастки XP","Нова картка або фольга: +6 XP"};
 public static readonly string[] Explanations={
  "Збільшує кількість предметів,\nякі можна носити у мішку.",
  "Менше енергії витрачається\nна дії, що її споживають.",
  "Більше часу між зборами,\nперш ніж серія обірветься.",
  "Більше досвіду за кожен\nпредмет, зібраний вручну.",
  "Премія XP за кожні 10 предметів\nу безперервній серії (до 100).",
  "Збільшує суму штатних\nгрошових надходжень.",
  "Додаткова виручка за кожну\nштатну виплату від 250 $.",
  "Додатковий досвід за кожну\nзнайдену картку, навіть повторну.",
  "Досвід за фактичні надходження.\nНе більш як 12 XP за виплату.",
  "Додатковий XP за нову картку,\nфольгу або кращу якість."};
 public static string DisplayEffect(int id,int rank){
  int r=Math.Clamp(rank,0,RankCap);
  return id switch{
   0=>"+"+(2*r)+" місць",
   1=>"−"+Empire.SkillNumber(1.5f*r)+"% енерговитрат",
   2=>(5+r)+" с між зборами (без пива)",
   3=>Empire.SkillNumber(1+r*.2f)+" XP / предмет (без пива)",
   4=>Empire.SkillNumber(2+r*.5f)+" XP / 10 предметів",
   5=>"+"+(10*r)+"% до надходжень",
   6=>"+"+(2*r)+"% з виплат від 250 $",
   7=>"+"+Empire.SkillNumber(r*.3f)+" XP / картку",
   8=>Empire.SkillNumber(r*.2f)+" XP / 500 $",
   9=>"+"+Empire.SkillNumber(r*.5f)+" XP / знахідку",
   _=>"—"};
 }
 public static bool Mastered(int rank)=>rank>=RankCap;
 public static int Parent(int id)=>id<0||id>=NodeCount?-1:id%5==0?-1:id%5<=2?id-id%5:id-2;
 public static int Depth(int id)=>id%5==0?0:id%5<=2?1:2;
 public static int RequiredParent(int id)=>Depth(id)==2?3:1;
 public static int Cost(int id,int next)=>id<0||id>=NodeCount||next<1||next>RankCap?0:1+(next-1)*(next-1)/4+Depth(id);
 public static int RequiredLevel(int id,int next)=>1+Depth(id)*8+Math.Max(0,next-1)*4;
 public static int ConvertPoints(int points)=>(int)((Math.Max(0L,points)+9)/10);
 public static string Effect(int id,int rank){
  int r=Math.Clamp(rank,0,RankCap);
  switch(id){
   case 0:return "+"+2*r+" місць у мішку";
   case 1:return "−"+Empire.SkillNumber(1.5f*r)+"% витрат енергії";
   case 2:return "+"+r+" с до серії";
   case 3:return "+"+Empire.SkillNumber(r*.2f)+" XP за ручний збір";
   case 4:return "+"+Empire.SkillNumber(r*.5f)+" XP за кожні 10 у серії";
   case 5:return "+"+10*r+"% звичайної виручки";
   case 6:return "+"+2*r+"% з виплат від 250 $";
   case 7:return "+"+Empire.SkillNumber(r*.3f)+" XP за штатну картку";
   case 8:return Empire.SkillNumber(r*.2f)+" XP за 500 $ (до 12 XP)";
   case 9:return "+"+Empire.SkillNumber(r*.5f)+" XP за нову картку/якість";
   default:return "—";
  }
 }
}
public sealed partial class Empire {
 // Legacy Points/Skills remain archived in the profile and are never spent by
 // the new tree. Migration is once only, marked independently of the schema.
 public int TreeVersion,TreePoints,ConvertedLegacyPoints,TreeResetCount,PointExchanges;
 public int[] TreeRanks=new int[SkillTree.NodeCount];
 public long CoreLifetimeIncome;
 public int CardMasteryProgress,RevenueMasteryRemainder;
 public int CoreXpRemainder; // thousandths of XP, retained across reloads
 public int[] BeerRanks=new int[3];
 public const int BeerRankCap=5;
 public const int BeerChargeMax=120;
 public int BeerChargeMilli=BeerChargeMax*1000; // v8: persistent reserve; old profiles start full
 double coreBeerDrainFraction;
 public static readonly string[] BeerNames={"Бадьорість","Тривалість","Ритм роботи"};
 public static readonly string[] BeerMasteryNames={"Освіження","Довга зміна","Ритм без зриву"};
 public static readonly string[] BeerMasteryText={"Під дією пива: −4% решти енерговитрат","Перше надходження від 250 $: +5 с, до 45 с","Раз за напій: серія від 10, +4 с захисту"};
 public static int BeerPrice(int next)=>next>=1&&next<=BeerRankCap?new[]{750,1500,3000,6000,12000}[next-1]:0;
 public static int BeerLevel(int next)=>next>=1&&next<=BeerRankCap?new[]{5,15,30,50,80}[next-1]:int.MaxValue;
 public int BeerRank(int id)=>id>=0&&id<3?BeerRanks[id]:0;
 public int BeerTotal()=>BeerRanks.Sum();
 public bool BeerMastered()=>BeerTotal()==15;
 public bool BeerMasteryActive()=>CoreBeerActive()&&coreBeerMastery;
 public static string BeerEffect(int id,int rank){
  int r=Math.Clamp(rank,0,BeerRankCap);
  return id==0?"+"+(20+6*r)+"% XP за збір":id==1?(25+4*r)+" с дії":"+"+r+" с до серії під дією пива";
 }
 public bool CanUpgradeBeer(int id)=>Started&&id>=0&&id<3&&BeerRanks[id]<BeerRankCap&&Progression().Level>=BeerLevel(BeerRanks[id]+1);
 public bool UpgradeBeer(int id){if(!CanUpgradeBeer(id))return false;BeerRanks[id]++;Dirty=true;return true;}
 public int BeerBonus()=>20+6*BeerRank(0);
 public int BeerDuration()=>25+4*BeerRank(1);
 public int BeerCombo()=>BeerRank(2);
 float coreBeerSeconds;int coreBeerPower,coreBeerDuration,coreBeerCombo;
 bool coreBeerMastery,coreBeerEnergy,coreBeerExtend,coreBeerGuard,coreSkillGuardSpent;float coreGraceDeadline=-1;
 public bool BeerEnergyActive()=>CoreBeerActive()&&coreBeerEnergy;
 public bool BeerExtendReady()=>CoreBeerActive()&&coreBeerExtend;
 public bool BeerGuardReady()=>CoreBeerActive()&&coreBeerGuard;
 public bool CoreSeriesGuardReady()=>TreeRank(2)==10&&!coreSkillGuardSpent;
 void ResetCoreSeries(){Combo=0;coreSkillGuardSpent=false;coreGraceDeadline=-1;}
 bool CoreSeriesAlive(){
  if(Combo<=0)return false;float window=CoreComboWindow(),elapsed=coreSeconds-Last;
  if(elapsed<=window||coreGraceDeadline>=coreSeconds)return true;
  if(coreGraceDeadline>=0||Combo<10){ResetCoreSeries();return false;}
  bool beer=BeerGuardReady();int grace=beer?4:CoreSeriesGuardReady()?3:0;
  if(grace>0&&elapsed<=window+grace){if(beer)coreBeerGuard=false;else coreSkillGuardSpent=true;coreGraceDeadline=Last+window+grace;return true;}
  ResetCoreSeries();return false;
 }
 public int BeerChargeShown()=>(BeerChargeMilli+999)/1000;
 public float CoreBeerRemaining()=>Math.Min(coreBeerSeconds,BeerChargeMilli/1000f);
 public bool CoreBeerActive()=>coreBeerSeconds>0&&BeerChargeMilli>0;
 void SpendBeerCharge(int milli){
  if(milli<=0)return;
  BeerChargeMilli=Math.Max(0,BeerChargeMilli-milli);Dirty=true;
  if(BeerChargeMilli==0){coreBeerSeconds=0;coreBeerDrainFraction=0;}
 }
 void CoreBeerPickup(bool boosted){
  if(boosted)SpendBeerCharge(1000);
  else if(BeerChargeMilli<BeerChargeMax*1000){BeerChargeMilli=Math.Min(BeerChargeMax*1000,BeerChargeMilli+2000);Dirty=true;}
 }
 void CoreBeerTick(float dt){
  if(CoreBeerActive()){
   double drain=Math.Min(coreBeerSeconds,dt)*1000.0+coreBeerDrainFraction;
   int units=(int)Math.Min(BeerChargeMilli,Math.Floor(drain+1e-7));
   coreBeerDrainFraction=Math.Max(0,drain-Math.Floor(drain+1e-7));
   SpendBeerCharge(units);
  }
  coreBeerSeconds=Math.Max(0,coreBeerSeconds-dt);
 }
 public int CoreBeerActivePower()=>CoreBeerActive()?coreBeerPower:0;
 public int CoreBeerActiveDuration()=>Math.Max(1,coreBeerDuration);
 public int CoreBeerActiveCombo()=>CoreBeerActive()?coreBeerCombo:0;
 public void CoreDrink(){
  if(!Started)return;if(BeerChargeMilli==0){Note("Пиво • наснагу витрачено. Відновіть звичайним збором.");return;}coreBeerPower=BeerBonus();coreBeerDuration=BeerDuration();coreBeerCombo=BeerCombo();coreBeerSeconds=coreBeerDuration;coreBeerMastery=BeerMastered();coreBeerEnergy=BeerRank(0)==5;coreBeerExtend=BeerRank(1)==5;coreBeerGuard=BeerRank(2)==5;
  Note("Пиво • +"+coreBeerPower+"% XP за збір • до "+Math.Ceiling(CoreBeerRemaining())+" с");
 }
 public void CoreGainUnits(int units,bool manual=false){
  if(!Started||units<=0)return;long earned=(long)units*50;
  if(manual&&CoreBeerActive())earned=earned*(100+CoreBeerActivePower())/100;
  earned+=CoreXpRemainder;CoreXpRemainder=(int)(earned%1000);CoreGain((int)(earned/1000));Dirty=true;
 }
 public float CorePickupBonus()=>TreeRank(3)*.2f;
 readonly Queue<(float time,int amount)> coreIncome=new();
 public bool EnsureTree(){
  if(TreeVersion==1)return false;
  TreeRanks=new int[SkillTree.NodeCount];
  int collector=Math.Clamp(Skills[0],0,SkillMax),business=Math.Clamp(Skills[1],0,SkillMax);
  TreeRanks[0]=(BagBonus(collector)+1)/2;
  TreeRanks[1]=(int)Math.Ceiling(SkillPowerForRank(collector));
  TreeRanks[2]=(int)Math.Ceiling(SkillPowerForRank(collector));
  TreeRanks[5]=(int)Math.Ceiling(SkillPowerForRank(business));
  ConvertedLegacyPoints=Math.Max(0,Points);TreePoints=SkillTree.ConvertPoints(ConvertedLegacyPoints);
  TreeVersion=1;Dirty=true;return true;
 }
 public int ActivePoints(){EnsureTree();return TreePoints;}
 public int TreeTotal(int branch=-1){EnsureTree();return branch<0?TreeRanks.Sum():TreeRanks.Skip(branch*5).Take(5).Sum();}
 public int TreeRank(int id){EnsureTree();return id>=0&&id<SkillTree.NodeCount?TreeRanks[id]:0;}
 public bool TreeParentReady(int id){int p=SkillTree.Parent(id);return p<0||TreeRank(p)>=SkillTree.RequiredParent(id);}
 public int TreeBatch(int id,int limit,out int cost){
  EnsureTree();cost=0;if(!Started||id<0||id>=SkillTree.NodeCount||limit<=0||!TreeParentReady(id))return 0;
  int rank=TreeRanks[id],level=Progression().Level,n=0;
  while(n<limit&&rank+n<SkillTree.RankCap){int next=rank+n+1,price=SkillTree.Cost(id,next);if(level<SkillTree.RequiredLevel(id,next)||price>TreePoints-cost)break;cost+=price;n++;}
  return n;
 }
 public int TreeNodeState(int id,bool selected){
  if(TreeRank(id)==SkillTree.RankCap)return selected?4:2;
  bool ready=TreeBatch(id,1,out _)>0;return ready?(selected?3:0):(selected?5:1);
 }
 public bool BranchMastered(int branch)=>branch>=0&&branch<2&&TreeTotal(branch)==50;
 public bool TreeMastered()=>BranchMastered(0)&&BranchMastered(1);
 public bool FounderGearUnlocked()=>TreeMastered();
 public int TreeRefund(){EnsureTree();int total=0;for(int id=0;id<SkillTree.NodeCount;id++)for(int r=1;r<=TreeRanks[id];r++)total+=SkillTree.Cost(id,r);return total;}
 public int TreeResetPrice()=>TreeTotal()==0?0:1000+100*TreeTotal();
 public bool CanResetTree()=>Started&&TreeTotal()>0&&TreeResetCount<int.MaxValue&&(long)TreePoints+TreeRefund()<=int.MaxValue;
 // Money must be charged by the caller using the existing purchase journal.
 public bool ResetTree(){
  if(!CanResetTree())return false;
  int refund=TreeRefund();TreePoints+=refund;Array.Clear(TreeRanks,0,TreeRanks.Length);TreeResetCount++;
  CardMasteryProgress=0;RevenueMasteryRemainder=0;ResetCoreSeries();Note("Навички скинуто • +"+refund+" ОН");return true;
 }
 public bool LearnTree(int id,int count){
  if(count<=0||TreeBatch(id,count,out int cost)!=count)return false;
  TreePoints-=cost;TreeRanks[id]+=count;
  Note(TreeMastered()?"Засновник імперії • +2 с до серії":BranchMastered(id/5)?(id<5?"Професіонал • +5 місць":"Підприємець • +5% виручки"):SkillTree.Names[id]+" • "+TreeRanks[id]+"/10");return true;
 }
 public const int ExchangePoints=10,ExchangeCash=2500;
 public bool CanExchangePoints()=>Started&&TreeMastered()&&TreePoints>=ExchangePoints&&PointExchanges<int.MaxValue;
 public bool ExchangeSurplusPoints(){if(!CanExchangePoints())return false;TreePoints-=ExchangePoints;PointExchanges++;Note("Премія засновника • +"+ExchangeCash+" $");Dirty=true;return true;}
 public int TreePointPrice()=> (int)Math.Min(50000L,1000L+250L*Math.Max(0,BuyCount));
 public int Milestones()=>Math.Min(30,Progression().Level/10);
 public int MilestoneBag()=> (Milestones()+2)/3;
 public int MilestoneIncome()=>2*((Milestones()+1)/3);
 public float MilestoneEnergy()=>(Milestones()/3)*.5f;
 public string NextMilestone(){int tier=Progression().Level/10+1;if(tier>30)return "+2 додаткові ОН";return tier%3==1?"+1 місце в мішку":tier%3==2?"+2% виручки":"−0,5% витрат енергії";}
 public void CoreBegin(int existing){if(Started)return;EnsureTree();Started=true;CoreGain(100+Math.Clamp(existing,0,2400));Note("Майстерню відкрито");}
 public void CoreGain(int n){
  if(n<=0)return;EnsureTree();int old=Progression().Level;
  Xp=(int)Math.Min(int.MaxValue,(long)Math.Max(0,Xp)+n);int next=Progression().Level;
  TreePoints=(int)Math.Min(int.MaxValue,(long)Math.Max(0,TreePoints)+4L*(next-old)+2L*(next/10-old/10));Dirty=true;
 }
 public void CoreRevenue(int amount){
  if(!Started||amount<=0)return;EnsureTree();CoreLifetimeIncome=CoreLifetimeIncome>long.MaxValue-amount?long.MaxValue:CoreLifetimeIncome+amount;
  coreIncome.Enqueue((coreSeconds,amount));CoreRecentIncome();Dirty=true;
  if(BeerExtendReady()&&amount>=250&&coreBeerSeconds<=coreBeerDuration-1){coreBeerSeconds=Math.Min(coreBeerDuration,coreBeerSeconds+5);coreBeerExtend=false;}
  long numerator=(long)amount*TreeRanks[8];
  if(TreeRanks[8]==10){numerator+=RevenueMasteryRemainder;RevenueMasteryRemainder=numerator/125>=240?0:(int)(numerator%125);}
  CoreGainUnits((int)Math.Min(240L,numerator/125));
 }
 public long CoreRecentIncome(){while(coreIncome.Count>0&&coreSeconds-coreIncome.Peek().time>=60)coreIncome.Dequeue();long total=0;foreach(var x in coreIncome)total+=x.amount;return total;}
}