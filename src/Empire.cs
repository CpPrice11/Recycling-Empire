using System.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
namespace Expanded;
public sealed partial class Empire {
 public const int CurrentVersion=12;
 public static readonly string[] Branch={"Збирач","Бізнесмен","Колекціонер","Інженер","Удача","Дослідник","Промисловець"};
 public static readonly string[] Gear={"Металошукач","Сканер карток","Пилосос","Дрони","Прес","Термінал продажу","Екзоскелет"};
 public static readonly string[] Grades={"Звичайний","Незвичайний","Рідкісний","Епічний","Легендарний","Міфічний","Унікальний"};
 public static readonly string[] Ranks={"Новачок","Збирач","Фахівець","Підприємець","Промисловець","Магнат","Корпорація","Імперія"};
 public static readonly string[] Materials={"Пластик","Метал","Папір","Електроніка","Вторсировина"};
 public static readonly string[] Products={"Корпуси","Деталі","Паковання","Мікросхеми","Гранули"};
 public static readonly string[] Badges={"Перші 50 предметів","Перший контракт","Схованку знайдено","Майстерню запущено","Нову картку створено","Серія з 25","Основи всіх гілок","Перший мільйон"};
 public static readonly string[] Events={"Попит на метал","Фестиваль карток","Премія за збір","Багата зона"};
 public static readonly string[] Corners={"Праворуч угорі","Праворуч унизу","Ліворуч угорі","Ліворуч унизу"};
 // Version=0 is intentional: old JSON files do not contain the field, so the
 // default must stay below CurrentVersion until Save()/Normalize() upgrades it.
 public int Version;
 public bool Started,Auto=true,Sale=true,Regen=true,Luck=true,Industry=true,Hud=true,IllustratedHud=true,EffectsHud=true;
 public int PlayMode; // 0=Expanded, 1=Classic (mod effects off for this slot)
 public int BidId,BidAmount; public int PileSize,PileSpeed,EliteRemaining,EliteZone=-1,EliteKind,NextElite=60,Restored;
 public int AlbumOwned,AlbumTotal,AlbumFoils;
 public int Storage,Reputation,Queue=-1,Research,Expansion,Richness,Restore,Lab,Sales,Income,Boss,Experiment,LastBid,Feed,SlotIndex;
 public float ReadyAt,OfferEnd,EffectEnd,NextTrade,Scale=1;
 public bool[] Widgets={true,true,true,true,true,true,true,true};
 // Dock=true is the explicit "auto place at the right edge" flag. Older builds
 // encoded it as Left[i]==18; the v2 migration converts that marker.
 public bool[] Dock={true,true,true,true,true,true,true,true};
 public bool[] Bottom=new bool[8];
 public int[] Left=new int[8],Top={24,52,80,108,136,164,192,224};
 public int[] Keep={5,5,5,5,5},Reserve=new int[5],Affix=new int[7];
 public bool AutoTrade,ShowModels=true,OnlyContract=false,PreferZone=false;
 public int RobotZone=-1;
 public List<JournalOp> Journal=new();
 public int NextOp;
 [JsonIgnore] public bool Stale,Recovered,NeedsCheck,Migrated;
 [JsonIgnore] public string LastSave="",SaveError="";
 [JsonIgnore] public int LastMigrationFrom;
 public int MoreItems(int original)=>original<=0?original:original+(int)Math.Min(120,original*.05*Math.Clamp(PileSize,0,6));
 public static float Flight(float seconds)=>seconds<=0.12f?seconds:Math.Clamp(seconds/3f,0.12f,0.45f);
 public int Capacity()=>150+Storage*150+Storage*Storage*25;
 public int Used(){int n=0;for(int i=0;i<5;i++)n+=Stock[i]+Goods[i];return n;}
 public int AddStock(int i,int n){int amount=Math.Max(0,Math.Min(n,Capacity()-Used()));Stock[i]+=amount;return amount;}
 public int[] Skills=new int[7],Level=new int[7],Grade=new int[7],Module=new int[7],Stock=new int[5],Goods=new int[5];
 public int Xp,Points,Dust,Picked,Contracts,Orders,Order,Progress,Chests,Goal=25,Found,Workshop,Machines,Crafted,Miss,MissTarget,Target,BadgesWon,Best,Prestige,Focus,AutoStage,RobotMode,Market,Event=-1,HotZone=-1,CacheZone=-1,BuyCount,Production,Tech;
 public float Seconds,NextEvent=90,EventEnd,NextMarket=120,Work,NextOrder;
 public int[] Prices={3,5,2,7,3};
 [JsonIgnore] public int Combo;
 [JsonIgnore] public float Last=-100;
 [JsonIgnore] public string Message="";
 [JsonIgnore] public DateTime MessageUntil;
 readonly Queue<(float time,int amount)> recentIncome=new();
 public long RecentIncome(){
  while(recentIncome.Count>0&&Seconds-recentIncome.Peek().time>=60)recentIncome.Dequeue();
  long sum=0;foreach(var x in recentIncome)sum+=x.amount;return sum;
 }
 public void AddIncome(int amount){if(amount<=0)return;Income=(int)Math.Min(int.MaxValue,(long)Income+amount);recentIncome.Enqueue((Seconds,amount));RecentIncome();}
 public string VisibleMessage()=>DateTime.UtcNow<MessageUntil?Message:"";
 [JsonIgnore] public bool Dirty;
 static readonly Random R=new Random();
 public const int SkillMax=20;
 public int ProgressionVersion,ProgressionBaseLevel=1,ProgressionBaseXp;
 public readonly struct LevelState {
  public readonly int Level,Current,Required;
  public LevelState(int level,int current,int required){Level=level;Current=current;Required=required;}
 }
 // Five quick onboarding levels, then +10 XP per level, capped at 500.
 public static int LevelNeed(int level)=>100+(int)Math.Min(400L,Math.Max(0L,(long)level-5)*10);
 public static long LevelTotal(int level){
  long n=Math.Max(0L,(long)level-1),early=Math.Min(5,n),rising=Math.Min(40,Math.Max(0,n-early));
  return 100*early+100*rising+5*rising*(rising+1)+500*(n-early-rising);
 }
 bool EnsureProgression(){
  if(ProgressionVersion==1&&ProgressionBaseLevel>=1&&ProgressionBaseXp>=0&&ProgressionBaseXp<=Math.Max(0,Xp))return false;
  int xp=Math.Max(0,Xp);ProgressionBaseLevel=1+xp/100;
  // Preserve old level AND its fractional progress, without minting points.
  ProgressionBaseXp=xp-(xp%100)*LevelNeed(ProgressionBaseLevel)/100;
  ProgressionBaseXp=Math.Max(0,ProgressionBaseXp);ProgressionVersion=1;Dirty=true;return true;
 }
 public LevelState Progression(){
  EnsureProgression();
  int earned=Math.Max(0,Xp-ProgressionBaseXp);
  long baseTotal=LevelTotal(ProgressionBaseLevel),target=baseTotal+earned;
  int lo=ProgressionBaseLevel,hi=(int)Math.Min(int.MaxValue,(long)lo+earned/100+1);
  while(lo<hi){
   int mid=lo+(int)(((long)hi-lo+1)/2);
   if(LevelTotal(mid)<=target)lo=mid;else hi=mid-1;
  }
  return new LevelState(lo,(int)Math.Clamp(target-LevelTotal(lo),0L,(long)LevelNeed(lo)-1),LevelNeed(lo));
 }
 public int Rank()=>Math.Min(7,(Progression().Level-1)/5);
 public static int SkillCost(int next)=>next<1||next>SkillMax?0:next<=10?new[]{1,1,1,2,2,3,4,5,6,8}[next-1]:12+6*(next-11);
 public static int SkillRequiredLevel(int next)=>next<1||next>SkillMax?int.MaxValue:next<=10?new[]{1,2,3,5,7,10,15,21,28,36}[next-1]:45+10*(next-11);
 public static float SkillPowerForRank(int rank){int r=Math.Clamp(rank,0,SkillMax);return Math.Min(5,r)+Math.Clamp(r-5,0,5)*.5f+Math.Max(0,r-10)*.25f;}
 public float SkillPower(int branch)=>SkillPowerForRank(Skills[branch]);
 public static int BagBonus(int rank){int r=Math.Clamp(rank,0,SkillMax);return Math.Min(5,r)*2+Math.Clamp(r-5,0,5)+Math.Max(0,r-10)/2;}
 public static int CardDiscount(int rank){int r=Math.Clamp(rank,0,SkillMax);return Math.Min(5,r)*5+Math.Clamp(r-5,0,5)*2+Math.Max(0,r-10);}
 public static int CardChanceBonus(int rank){int r=Math.Clamp(rank,0,SkillMax);return Math.Min(5,r)*3+Math.Clamp(r-5,0,5)*2+Math.Max(0,r-10);}
 public static int GearRollBonus(int rank)=>BagBonus(rank);
 public static int CashPointPrice(int count){long n=Math.Clamp(count,0,100000);return (int)Math.Min(25000,300+75*n+5*n*n);}
 public int PointPrice()=>CashPointPrice(BuyCount);
 public bool CanLearnSkill(int branch){
  if(branch<0||branch>=Skills.Length)return false;
  int next=Skills[branch]+1;
  return Started&&next>=1&&next<=SkillMax&&Points>=SkillCost(next)&&Progression().Level>=SkillRequiredLevel(next);
 }
 public int SkillTotal()=>Skills.Sum();
 public int SkillBatch(int branch,int limit,out int cost){
  cost=0;if(!Started||branch<0||branch>=Skills.Length||limit<=0)return 0;
  int level=Progression().Level,rank=Skills[branch],n=0;
  while(n<limit&&rank+n<SkillMax){
   int next=rank+n+1,price=SkillCost(next);
   if(level<SkillRequiredLevel(next)||price>Points-cost)break;
   cost+=price;n++;
  }
  return n;
 }
 public bool LearnBatch(int branch,int count){
  int n=SkillBatch(branch,count,out int cost);
  if(n<=0||n!=count)return false;
  Points-=cost;Skills[branch]+=n;Note(Branch[branch]+" • ранг "+Skills[branch]+"/"+SkillMax);return true;
 }
 public static string Group(long n)=>n.ToString("#,0",System.Globalization.CultureInfo.InvariantCulture).Replace(',',' ');
 public static string SkillNumber(float value)=>value.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture).Replace('.',',');
 public static string[] SkillEffects(int branch,int rank){
  int r=Math.Clamp(rank,0,SkillMax);float p=SkillPowerForRank(r);string N(float n)=>SkillNumber(n);
  switch(branch){
   case 0:return new[]{"Мішок: +"+BagBonus(r)+" місць","Вікно серії: "+N(5+p)+" с","Радіус автозбору: +"+N(.4f*p)+" м","Енерговитрати (опція): −"+N(6*p)+"%","Регенерація (екзоскелет): +"+N(p)+" / с"};
   case 1:return new[]{"Звичайна виручка: +"+N(10*p)+"%","Продаж складу: +"+N(12*p)+"%"};
   case 2:return new[]{"Вартість створення: −"+CardDiscount(r)+"%","Шанс пошуку нової картки: +"+CardChanceBonus(r)+" в. п."};
   case 3:return new[]{"Інтервал автозбору: −"+N(.05f*p)+" с"};
   case 4:return new[]{"Бонус кидка якості: +"+GearRollBonus(r),"Шанс пилу вручну: +"+r+" в. п.","Вага рідкісності карток: +"+r+" × клас"};
   case 5:return new[]{"Пил зі схованки: +"+r};
   case 6:return new[]{"Швидкість цеху: +"+N(25*p)+"%","Торгова вага виробу: "+N(5+p)+"×"};
   default:return Array.Empty<string>();
  }
 }
 public int Power(int i)=>Level[i]==0?0:Level[i]+Grade[i]+(Module[i]==1?2:0);
 public int Cost(int i)=>new[]{24,55,120,240}[Math.Clamp(i,0,3)]*(100-CardDiscount(Skills[2])-((Research&64)!=0?10:0))/100;
 public int Need()=>10+5*(Contracts%4);
 public int Pity()=>PityAny();
 public int PityAny()=>12; // CARD-05 test value: valid duplicate streak before guaranteed new card
 public int PityTarget()=>24; // CARD-05 test value: valid attempts before target priority
 public void Note(string s){Message=s;MessageUntil=DateTime.UtcNow.AddSeconds(7);Dirty=true;}
 public void Gain(int n){
  if(n<=0)return;
  int old=Progression().Level;
  Xp=(int)Math.Min(int.MaxValue,(long)Math.Max(0,Xp)+n);
  int next=Progression().Level;
  Points=(int)Math.Min(int.MaxValue,(long)Math.Max(0,Points)+next-old+next/10-old/10);
  Dirty=true;
 }
 public void Begin(int existing){if(Started)return;Started=true;Gain(100+Math.Clamp(existing,0,2400));Note("Майстерню відкрито");}
 public void Preset(int i){Auto=Sale=Industry=i==2;Regen=Luck=i>0;Hud=true;Note("Налаштування застосовано");}
 public bool Skill(int i)=>LearnBatch(i,1);
 public void Upgrade(int i){if(Level[i]>=5)return;if(Level[i]++==0){Grade[i]=Roll();Affix[i]=R.Next(3);}Note(Gear[i]+"  •  "+Grades[Grade[i]]);}
 public int Roll(){int n=R.Next(100)+GearRollBonus(Skills[4]);return n>=108?6:n>=102?5:n>=96?4:n>=87?3:n>=70?2:n>=45?1:0;}
 // Foundation phase: only natural collection and skill progression. A separate
 // non-persisted clock prevents paused contracts/research/events from expiring.
 [JsonIgnore] private float coreSeconds;
 public bool CorePickup(int category=-1){
  if(!Started)return false;EnsureTree();
  bool boosted=CoreBeerActive();bool advanced=Picked<int.MaxValue;Picked=(int)Math.Min(int.MaxValue,(long)Picked+1);CoreGainUnits(20+4*TreeRanks[3],true);
  GearPickup(category);CoreSeriesAlive();int previous=Combo;Combo=Math.Min(100,Combo+1);
  Last=coreSeconds;coreGraceDeadline=-1;Best=Math.Max(Combo,Best);
  if(Combo>previous&&Combo%10==0){CoreGainUnits(40+10*TreeRanks[4],true);if(Combo==100&&TreeRanks[4]==10)CoreGain(10);}
  CoreBeerPickup(boosted);bool mastery=advanced&&TreeRanks[3]==10&&Picked%25==0;if(mastery)CoreGain(1);return mastery;
 }
 public void CoreTick(float dt){
  if(!Started||dt<=0||float.IsNaN(dt)||float.IsInfinity(dt))return;
  CoreBeerTick(dt);coreSeconds+=dt;CoreSeriesAlive();CoreRecentIncome();
 }
 public void CoreCard(bool newCard,bool newFoil,bool newQuality){
  if(!Started)return;EnsureTree();CoreGainUnits(80+(newCard?160:newFoil?100:newQuality?60:0)+6*TreeRanks[7]+((newCard||newFoil||newQuality)?10*TreeRanks[9]:0));
  if(TreeRanks[7]==10&&!newCard&&!newFoil&&!newQuality){if(++CardMasteryProgress>=10){CardMasteryProgress=0;CoreGain(5);}Dirty=true;}
  if(TreeRanks[9]==10&&(newCard||newFoil))CoreGain(6);
 }
 public int CoreBagBonus()=>2*TreeRank(0)+MilestoneBag()+(TreeRank(0)==10?5:0)+(BranchMastered(0)?5:0);
  public float CorePassiveComboWindow()=>5+TreeRank(2)+(TreeMastered()?2:0);
 public float CoreComboWindow()=>CorePassiveComboWindow()+CoreBeerActiveCombo();
 public float CorePassiveEnergyFactor(bool lowEnergy=false){
  float factor=1-(1.5f*TreeRank(1)+MilestoneEnergy())/100f;
  if(lowEnergy&&TreeRank(1)==10)factor*=.97f;
  return factor;
 }
 public float BeerTemporaryEnergyFactor()=>(BeerEnergyActive()?.96f:1f)*(BeerMasteryActive()?.98f:1f);
 public float CoreEnergyFactor(bool lowEnergy=false){
  float factor=CorePassiveEnergyFactor(lowEnergy);
  if(BeerEnergyActive())factor*=.96f;
  if(BeerMasteryActive())factor*=.98f;
  return Math.Max(.70f,factor);
 }
 public float CoreIncomeFactor(float baseAmount=0){
  float factor=1+(10*TreeRank(5)+MilestoneIncome()+(BranchMastered(1)?5:0)+(baseAmount>=250?2*TreeRank(6):0))/100f;
  if(TreeRank(5)==10&&baseAmount>=50&&baseAmount<250)factor+=.05f;
  if(TreeRank(6)==10&&baseAmount>=1000&&!float.IsInfinity(baseAmount))factor+=Math.Min(.05f,100/baseAmount);
  return Math.Min(2.50f,factor);
 }
 public void Pickup(int zone,int kind,bool robot){
  if(!Started)return;
  Picked++;Gain(robot?1:3);AddStock(kind,1+((Research&2)!=0?1:0)+(Power(4)>=4?1:0)+(EffectEnd>Seconds?1:0)+(AutoStage>=3?1:0));
  if(!robot){
   Combo=Seconds-Last<5+SkillPower(0)?Math.Min(100,Combo+1):1;Last=Seconds;Best=Math.Max(Combo,Best);
   if(Combo%10==0){Dust+=1+Combo/10;Gain(10);}
   if(Found<Goal){Found++;if(Found==Goal){CacheZone=zone;Note("Схованку виявлено!");}}
   if(R.Next(100)<Skills[4]+Power(0)+(zone>=0&&zone==HotZone?18:0))Dust++;
  }
  if(Order==kind&&Progress<Need())Progress++;
  if(Event==2)Gain(2);
  if(zone>=0&&Picked>=NextElite&&EliteRemaining==0){EliteZone=zone;EliteRemaining=15+R.Next(11);EliteKind=R.Next(4);Note("Особлива купа • залишилося "+EliteRemaining);}
  if(EliteRemaining>0&&zone==EliteZone){
   if(EliteKind==0)AddStock(kind,2);else if(EliteKind==1)Gain(4);else if(EliteKind==2)AddStock(3,2);else if(EliteRemaining%4==0)Dust++;
   if(--EliteRemaining==0){Boss++;Gain(40);Dust+=10;EliteZone=-1;NextElite=Picked+Math.Max(25,90-5*PileSpeed);Note("Особливу купу очищено • +10 пилу");}
  }
  if(R.Next(100)<Richness*3)AddStock(kind,1);
 }
 public int Claim(){if(Progress<Need())return 0;int reward=Need()*8;Contracts++;Order=R.Next(5);Progress=0;Gain(60);Points++;Dust+=3;Note("Контракт виконано +$"+reward);return reward;}
 public bool Open(int zone){
  if(Found<Goal||zone!=CacheZone||zone<0)return false;
  int d=Goal/5+Skills[5]+Power(0);Dust+=d;Chests++;Gain(40);Found=0;Goal=R.Next(20,41);CacheZone=-1;Note("Схованка +"+d+" пилу");return true;
 }
 public void Tick(float dt,int zone,int cash){
  if(!Started||dt<=0)return;Seconds+=dt;Dirty=true;
  if(Seconds>Last+5+SkillPower(0))Combo=0;
  if(Seconds>=NextMarket){Market++;NextMarket=Seconds+120;for(int i=0;i<5;i++)Prices[i]=R.Next(2,9);}
  if(Seconds>=EventEnd){Event=-1;HotZone=-1;}
  if(Seconds>=NextEvent){Event=R.Next(4);if(Event==3&&zone<0)Event=1;HotZone=Event==3?zone:-1;EventEnd=Seconds+65;NextEvent=Seconds+150;Note(Events[Event]);}
  if(Queue>=0&&Seconds>=ReadyAt){Research|=1<<Queue;Queue=-1;Note("Дослідження завершено");}
  if(Industry&&Workshop>0){
   Work+=dt*(Workshop+Machines)*(1+SkillPower(6)*.25f+Tech*.1f+((Research&32)!=0?.5f:0));
   if(Work>=6){Work=0;for(int j=0;j<5;j++){int i=(Focus+j)%5;if(Stock[i]>=3+Reserve[i]&&Goods[i]<Keep[i]){Stock[i]-=3;Goods[i]++;Production++;Gain(2);break;}}}
  }
  bool[] done={Picked>=50,Contracts>0,Chests>0,Production>0,Crafted>0,Best>=25,Array.TrueForAll(Skills,x=>x>=5),cash>=1000000};
  for(int i=0;i<done.Length;i++)if(done[i]&&(BadgesWon&(1<<i))==0){BadgesWon|=1<<i;Points++;Dust+=5;Note("Досягнення • "+Badges[i]);}
 }
 public int Surplus(int i)=>Math.Max(0,Stock[i]-Reserve[i]-3*Math.Max(0,Keep[i]-Goods[i]));
 public int Price(int i)=>Prices[i]*(i==1&&Event==0?2:1);
 public int Quote(int i)=> (int)((Stock[i]+Goods[i]*(5+SkillPower(6)))*Price(i)*(1+SkillPower(1)*.12+Prestige*.03));
 public int Sell(int i){int n=Quote(i);if(n<=0)return 0;Stock[i]=Goods[i]=0;Sales++;Reputation++;AddIncome(n);Note(Products[i]+"  +$"+n);return n;}
 public void ApplyCorner(int c){for(int i=0;i<8;i++){Dock[i]=c==0||c==1;Bottom[i]=c==1||c==3;Left[i]=c>=2?18:0;Top[i]=HudLayout.TopDefault(i);}Dirty=true;}
 public void ResetWidget(int i){if(i<0||i>7)return;Dock[i]=true;Bottom[i]=false;Left[i]=0;Top[i]=HudLayout.TopDefault(i);Dirty=true;}
 public void ResetHud(){for(int i=0;i<8;i++){Widgets[i]=true;Dock[i]=true;Bottom[i]=false;Left[i]=0;Top[i]=HudLayout.TopDefault(i);}Scale=1;Dirty=true;}
 public int PendingOps(){int n=0;if(Journal!=null)for(int i=0;i<Journal.Count;i++)if(Journal[i]!=null&&!Journal[i].Confirmed)n++;return n;}
 // Checksum of mod-owned resources that a purchase or craft can change. Timers,
 // counters and cash are excluded on purpose: they change every tick.
 public long StateHash(){
  unchecked{
   long h=17;
   void Mix(long v){h=h*31+v;}
   Mix(Dust);Mix(Points);Mix(Research);Mix(Queue);Mix(Prestige);Mix(BadgesWon);
   Mix(AutoStage);Mix(Expansion);Mix(Richness);Mix(Restore);Mix(PileSize);Mix(PileSpeed);
   Mix(Workshop);Mix(Machines);Mix(Tech);Mix(Storage);Mix(Reputation);Mix(Focus);Mix(BuyCount);Mix(LastBid);
   for(int i=0;i<7;i++){Mix(Skills[i]);Mix(Level[i]);Mix(Grade[i]);Mix(Module[i]);Mix(Affix[i]);}
   for(int i=0;i<5;i++){Mix(Stock[i]);Mix(Goods[i]);Mix(Keep[i]);Mix(Reserve[i]);}
   if(BeerRanks.Any(r=>r>0)){Mix(61918);foreach(int r in BeerRanks)Mix(r);}
   if(TreeResetCount>0){Mix(61923);Mix(TreeResetCount);}
   if(PointExchanges>0){Mix(61926);Mix(PointExchanges);} if(GloveLevel>0){Mix(60607);Mix(GloveLevel);Mix(GloveGrade);} if(BagGearLevel>1||BagGearGrade>0||BagModuleRanks.Any(r=>r>0)){Mix(60600);Mix(BagGearLevel);Mix(BagGearGrade);foreach(int r in BagModuleRanks)Mix(r);foreach(int id in BagModules)Mix(id);}
   return h;
  }
 }
 public static Fix Decide(JournalOp op,OpSnapshot s){
  if(op==null)return Fix.Confirm;
  switch(op.Kind){
   case "point-exchange":
    if(s.StateHash!=op.BeforeState)return Fix.Confirm;
    if(s.Cash==op.CashBefore)return Fix.Confirm;
    return op.Amount==-ExchangeCash&&(long)s.Cash==(long)op.CashBefore-op.Amount?Fix.RefundCash:Fix.Flag;
   case "buy":
    if(s.StateHash!=op.BeforeState)return Fix.Confirm;
    return s.Cash!=op.CashBefore?Fix.RefundCash:Fix.Confirm;
   case "craft":
    if(s.Dust<op.DustBefore)return s.Owned>op.OwnedBefore?Fix.Confirm:Fix.RefundDust;
    return Fix.Confirm;
   case "restore":
    if(s.Dust<op.DustBefore)return s.Level>op.LevelBefore?Fix.Confirm:Fix.RefundDust;
    return Fix.Confirm;
   case "recycle":
    if(s.Owned<op.OwnedBefore)return s.Dust>=op.DustBefore+op.Amount?Fix.Confirm:Fix.GrantDust;
    return Fix.Confirm;
   case "sale":
    return s.Owned<op.OwnedBefore?Fix.PayCash:Fix.Confirm;
  }
  return Fix.Confirm;
 }
 public static readonly JsonSerializerOptions Options=new(){IncludeFields=true,WriteIndented=true};
 public void Save(string path){
  Version=CurrentVersion;Normalize();
  string dir=Path.GetDirectoryName(path);if(!string.IsNullOrEmpty(dir))Directory.CreateDirectory(dir);
  string tmp=path+".tmp";File.WriteAllText(tmp,JsonSerializer.Serialize(this,Options),new UTF8Encoding(false));
  if(File.Exists(path))File.Replace(tmp,path,path+".bak");else File.Move(tmp,path);
  Dirty=false;LastSave=DateTime.Now.ToString("HH:mm:ss");SaveError="";
 }
 public static Empire Load(string path)=>Load(path,out _);
 public static Empire Load(string path,out bool changed){
  changed=false;
  if(!File.Exists(path))return new Empire();
  if(TryRead(path,out var x,out string firstError,out bool migrated)){
   if(migrated){
    changed=true;TryBackup(path,"pre-migration");
    // Persist the upgraded profile right away, so a crash right after the
    // upgrade cannot repeat the migration on an already half-changed file.
    try{
     string w=path+".tmp";File.WriteAllText(w,JsonSerializer.Serialize(x,Options),new UTF8Encoding(false));
     File.Replace(w,path,path+".bak");
    }catch{}
   }
   return x;
  }
  // Recovery order: the newest readable sidecar wins, .bak first on a tie.
  var candidates=new List<string>();
  string bak=path+".bak",tmp=path+".tmp";
  if(File.Exists(bak))candidates.Add(bak);
  if(File.Exists(tmp))candidates.Add(tmp);
  candidates.Sort((a,b)=>{int cmp=File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a));if(cmp!=0)return cmp;return (a==bak?0:1).CompareTo(b==bak?0:1);});
  foreach(var c in candidates){
   if(!TryRead(c,out x,out _,out _))continue;
   try{File.Move(path,path+".corrupt-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));}catch{}
   try{File.WriteAllText(tmp,JsonSerializer.Serialize(x,Options),new UTF8Encoding(false));File.Move(tmp,path);}catch{}
   x.Recovered=true;changed=true;return x;
  }
  throw new InvalidDataException(firstError??path);
 }
 // Used when a new game starts in a slot that already has a mod profile:
 // the old profile and all of its sidecars are moved aside, so stale progress
 // can never be picked up by the fresh game.
 public static string[] ArchiveProfile(string path,string tag){
  var moved=new List<string>();
  foreach(var src in new[]{path,path+".bak",path+".tmp"}){
   if(!File.Exists(src))continue;
   string dst=src+"."+tag+".bak";
   if(File.Exists(dst))dst=src+"."+tag+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".bak";
   try{File.Move(src,dst);moved.Add(dst);}catch{}
  }
  return moved.ToArray();
 }
 static bool TryRead(string file,out Empire x,out string error,out bool migrated){
  x=null;migrated=false;error=null;
  try{
   string text=File.ReadAllText(file,Encoding.UTF8);
   var y=JsonSerializer.Deserialize<Empire>(text,Options);
   if(y==null){error="Порожній профіль";return false;}
   if(!CheckShape(y,out error)){y=null;return false;}
   int old=y.Version;
   migrated=y.Normalize();
   if(migrated&&old<CurrentVersion){y.LastMigrationFrom=old;y.Migrated=true;}
   y.LastSave=File.GetLastWriteTime(file).ToString("HH:mm:ss");
   x=y;return true;
  }catch(Exception ex){error=ex.GetType().Name+": "+ex.Message;x=null;return false;}
 }
 public static bool CheckShape(Empire x,out string error){
  error=null;
  if(x==null){error="Порожній профіль";return false;}
  if(x.Skills==null||x.Skills.Length!=7||x.Level==null||x.Level.Length!=7||x.Grade==null||x.Grade.Length!=7||x.Module==null||x.Module.Length!=7){error="Пошкоджено масиви навичок або спорядження";return false;}
  if(x.Stock==null||x.Stock.Length!=5||x.Goods==null||x.Goods.Length!=5||x.Prices==null||x.Prices.Length!=5||x.Keep==null||x.Keep.Length!=5||x.Reserve==null||x.Reserve.Length!=5){error="Пошкоджено масиви складу";return false;}
  if(x.Affix==null||x.Affix.Length!=7||x.Widgets==null||x.Widgets.Length!=8||x.Left==null||x.Left.Length!=8||x.Top==null||x.Top.Length!=8){error="Пошкоджено масиви інтерфейсу";return false;}
  if(x.Dock!=null&&x.Dock.Length!=8){error="Пошкоджено масиви інтерфейсу";return false;}
  if(x.Bottom!=null&&x.Bottom.Length!=8){error="Пошкоджено масиви інтерфейсу";return false;}
  if(x.CardMasteryProgress<0||x.CardMasteryProgress>=10||x.RevenueMasteryRemainder<0||x.RevenueMasteryRemainder>=125){error="Пошкоджено лічильник майстерності";return false;}
  if(x.BeerRanks==null||x.BeerRanks.Length!=3||x.BeerRanks.Any(r=>r<0||r>BeerRankCap)){error="Пошкоджено прокачку пива";return false;}
  if(x.BeerChargeMilli<0||x.BeerChargeMilli>BeerChargeMax*1000){error="Пошкоджено запас наснаги";return false;}
  if(x.CoreXpRemainder<0||x.CoreXpRemainder>=1000){error="Пошкоджено залишок XP";return false;}
  if(x.PointExchanges<0){error="Пошкоджено лічильник премій";return false;}
  if(x.TreeResetCount<0){error="Пошкоджено лічильник скидань";return false;}
  if(x.TreeVersion<0||x.TreeVersion>1||(x.TreeVersion==1&&(x.TreeRanks==null||x.TreeRanks.Length!=SkillTree.NodeCount||x.TreeRanks.Any(r=>r<0||r>SkillTree.RankCap)||x.TreePoints<0))){error="Пошкоджено дерево навичок";return false;}
  if(!x.GloveShape()){error="Пошкоджено спорядження рукавичок";return false;} if(!x.BagShape()){error="Пошкоджено спорядження мішка";return false;} if(x.Order<0||x.Order>4){error="Неприпустимий номер замовлення";return false;}
  if(float.IsNaN(x.Seconds)||float.IsInfinity(x.Seconds)||float.IsNaN(x.Scale)||float.IsInfinity(x.Scale)){error="Неприпустимі числа профілю";return false;}
  return true;
 }
 public bool Normalize(){ if(GloveCharge>GloveNeed()){GloveCharge=GloveNeed();Dirty=true;}
  bool progressionChanged=EnsureProgression();
  bool changed=false;
  if(Version<2){
   if(Dock==null||Dock.Length!=8){Dock=new bool[8];changed=true;}
   if(Bottom==null||Bottom.Length!=8){Bottom=new bool[8];changed=true;}
   for(int i=0;i<8;i++){
    bool auto=Left!=null&&Left.Length==8&&Left[i]==18;
    if(Dock[i]!=auto){Dock[i]=auto;changed=true;}
    if(auto&&Left[i]!=0){Left[i]=0;changed=true;}
    if(Bottom[i]){Bottom[i]=false;changed=true;}
   }
   Version=2;changed=true;
  }
  if(Version<CurrentVersion){Version=CurrentVersion;changed=true;}
  if(progressionChanged)changed=true;
  if(Dock==null||Dock.Length!=8){Dock=new bool[8];for(int i=0;i<8;i++)Dock[i]=true;changed=true;}
  if(Bottom==null||Bottom.Length!=8){Bottom=new bool[8];changed=true;}
  if(Left==null||Left.Length!=8){Left=new int[8];changed=true;}
  if(Top==null||Top.Length!=8){Top=new int[]{24,52,80,108,136,164,192,224};changed=true;}
  for(int i=0;i<8;i++){if(Left[i]<0){Left[i]=0;changed=true;}if(Top[i]<0){Top[i]=0;changed=true;}}
  for(int i=0;i<7;i++){if(Grade[i]<0){Grade[i]=0;changed=true;}if(Grade[i]>6){Grade[i]=6;changed=true;}if(Module[i]<0){Module[i]=0;changed=true;}if(Module[i]>2){Module[i]=2;changed=true;}if(Level[i]<0){Level[i]=0;changed=true;}if(Level[i]>5){Level[i]=5;changed=true;}if(Skills[i]<0){Skills[i]=0;changed=true;}if(Skills[i]>SkillMax){Skills[i]=SkillMax;changed=true;}}
  for(int i=0;i<5;i++){if(Stock[i]<0){Stock[i]=0;changed=true;}if(Goods[i]<0){Goods[i]=0;changed=true;}if(Prices[i]<0){Prices[i]=0;changed=true;}if(Keep[i]<0){Keep[i]=0;changed=true;}if(Reserve[i]<0){Reserve[i]=0;changed=true;}}
  if(Focus<0||Focus>4){Focus=Math.Clamp(Focus,0,4);changed=true;}
  if(AutoStage<0){AutoStage=0;changed=true;}if(AutoStage>8){AutoStage=8;changed=true;}
  if(Scale<0.5f){Scale=0.5f;changed=true;}if(Scale>2f){Scale=2f;changed=true;}
  if(Storage<0){Storage=0;changed=true;}
  if(Journal==null){Journal=new();changed=true;}
  int maxId=0;bool trimmed=false;
  for(int i=Journal.Count-1;i>=0;i--){var op=Journal[i];if(op==null){Journal.RemoveAt(i);changed=true;continue;}if(op.Id>maxId)maxId=op.Id;}
  if(Journal.Count>64){
   for(int i=0;i<Journal.Count&&Journal.Count>48;){if(Journal[i].Confirmed){Journal.RemoveAt(i);trimmed=true;}else i++;}
   if(trimmed)changed=true;
  }
  if(NextOp<maxId){NextOp=maxId;changed=true;}
  if(EnsureTree())changed=true;
  return changed;
 }
 public static string TryBackup(string path,string tag){
  try{
   if(!File.Exists(path))return null;
   string bak=path+"."+tag+".bak";
   if(File.Exists(bak))bak=path+"."+tag+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".bak";
   File.Copy(path,bak,false);return bak;
  }catch{return null;}
 }
}
public enum Fix { None, Confirm, RefundDust, GrantDust, RefundCash, PayCash, Flag }
// Local diagnostics snapshot (QA-01). Written to the mod config folder only;
// never sent anywhere. Manager reads the text form, tools may read the JSON.
public sealed class DiagInfo {
 public string time="",version="",profile="",edition="",lastSave="",saveError="",lastError="",autoReason="",saleReason="",hooks="";
 public int slot,profileVersion,autoStage,flightCount,flightAvgMs,flightRawAvgMs,saleCount,saleLastAmount,saleLastDelayMs,saleLastPayMs,saleLastFlightMs,saleTimeouts,reconciled,pendingOps,journal;
 public bool started,auto,sale,needsCheck;
 static string Clean(string s)=>(s??"").Replace('\n',' ').Replace('\r',' ');
 public string ToText(){
  var sb=new StringBuilder();
  void L(string k,object v)=>sb.Append(k).Append('=').Append(v).Append('\n');
  L("time",time);L("version",version);L("profile",profile);L("slot",slot);L("edition",edition);
  L("started",started?"true":"false");L("profileVersion",profileVersion);L("lastSave",lastSave);L("saveError",Clean(saveError));
  L("lastError",Clean(lastError));L("auto",auto?"on":"off");L("sale",sale?"on":"off");L("autoStage",autoStage);
  L("autoReason",Clean(autoReason));L("saleReason",Clean(saleReason));
  L("flightCount",flightCount);L("flightAvgMs",flightAvgMs);L("flightRawAvgMs",flightRawAvgMs);
  L("saleCount",saleCount);L("saleLastAmount",saleLastAmount);L("saleLastDelayMs",saleLastDelayMs);L("saleLastPayMs",saleLastPayMs);L("saleLastFlightMs",saleLastFlightMs);
  L("saleTimeouts",saleTimeouts);L("reconciled",reconciled);L("pendingOps",pendingOps);L("needsCheck",needsCheck?"true":"false");L("journal",journal);L("hooks",hooks);
  return sb.ToString();
 }
 public string ToJson()=>JsonSerializer.Serialize(this,Empire.Options);
}
public sealed class OpSnapshot { public long StateHash; public int Dust,Stock,Cash,Owned,Level; }
public sealed class JournalOp {
 public int Id,Item,Amount,LevelBefore;
 public string Kind="";
 public long BeforeState;
 public int CashBefore,DustBefore,StockBefore,OwnedBefore;
 public bool Confirmed,Recovered;
 public string Stamp="";
}
public static class HudLayout {
 public const int BarWidth=200;
 public static (float X,float Y,float W,float H) EffectPlace(int sw,int sh){
  if(sw<=0||sh<=0)return (0,0,0,0);
  float w=Math.Min(sw*.32f,sh*.34f),h=Math.Clamp(sh*.074f,34f,110f);
  h=Math.Min(h,sh*.20f);
  return ((sw-w)/2f,sh*.052f,w,h);
 }
 public static (float X,float Y,float W,float H) TabletHintPlace(int sw,int sh){
  if(sw<=0||sh<=0)return (0,0,0,0);
  // Reference: user's 2048x1280 screenshot, J cap y=1203..1247.
  float h=Math.Min(sh*.06f,Math.Clamp(sh*.034f,16f,54f)),w=Math.Min(h*158f/38f,sw*.24f);
  float x=Math.Min(sh*.515f,sw*.40f),y=Math.Max(0,sh-h-sh*.026f);
  return (x,y,w,h);
 }
 public static float Factor(float screenW,float screenH,float userScale){
  if(screenW<=0||screenH<=0||userScale<=0)return 0;
  float val=Math.Min(1.5f,Math.Min(screenW/868f,screenH/672f))*userScale;
  return Math.Min(val,screenH*0.51f/380f);
 }
 public static int RightX(int screenW,int screenH,float userScale){
  float v=Factor(screenW,screenH,userScale);return v<=0?0:(int)(screenW/v)-218;
 }
 public static int LogicalWidth(int screenW,int screenH,float userScale){
  float v=Factor(screenW,screenH,userScale);return v<=0?0:(int)(screenW/v);
 }
 public static int LogicalHeight(int screenW,int screenH,float userScale){
  float v=Factor(screenW,screenH,userScale);return v<=0?0:(int)(screenH/v);
 }
 public static int TopDefault(int i)=>i==7?224:24+28*i;
 public static int WidgetHeight(int i)=>i==7?156:26;
 public static int BottomY(int i,int logicalH)=>logicalH-398+TopDefault(i);
 public static int X(bool dock,int left,int index,int screenW,int screenH,float userScale)=>dock?RightX(screenW,screenH,userScale):left;
 public static int Y(bool bottom,int top,int index,int screenW,int screenH,float userScale)=>bottom?BottomY(index,LogicalHeight(screenW,screenH,userScale)):top;
 public static void Move(bool[] dock,bool[] bottom,int[] left,int[] top,int i,int dx,int dy,int screenW,int screenH,float userScale){
  float f=Factor(screenW,screenH,userScale);if(f<=0||i<0||i>7)return;
  int logicalW=(int)(screenW/f),logicalH=(int)(screenH/f);
  if(dx!=0){int x=dock[i]?RightX(screenW,screenH,userScale):left[i];left[i]=Math.Max(0,Math.Min(x+dx,Math.Max(0,logicalW-BarWidth-4)));dock[i]=false;}
  if(dy!=0){int y=bottom[i]?BottomY(i,logicalH):top[i];top[i]=Math.Max(0,y+dy);bottom[i]=false;}
 }
 public static void Shift(bool[] dock,bool[] bottom,int[] left,int[] top,int dx,int dy,int screenW,int screenH,float userScale){
  float f=Factor(screenW,screenH,userScale);if(f<=0)return;
  int logicalW=(int)(screenW/f),logicalH=(int)(screenH/f);
  for(int i=0;i<8;i++){
   if(dx!=0){int x=dock[i]?RightX(screenW,screenH,userScale):left[i];left[i]=Math.Max(0,Math.Min(x+dx,Math.Max(0,logicalW-BarWidth-4)));dock[i]=false;}
   if(dy!=0){int y=bottom[i]?BottomY(i,logicalH):top[i];top[i]=Math.Max(0,y+dy);bottom[i]=false;}
  }
 }
}

// Release-stage navigation: keep the existing page implementations dormant
// until they are reviewed individually. A hidden page cannot be opened by ID.
// Only the foundation is enabled for 0.5.16. Keep stored switches and dormant
// implementations intact; future releases should enable audited subsystems individually.
internal static class ReleasePhase {
 internal static bool FoundationOnly=>true;
 internal static bool SkillActive(int branch)=>!FoundationOnly||branch==0||branch==1;
 internal static bool HudVisible(int widget)=>!FoundationOnly||widget==0||widget==1||widget==4;
 internal static string[] ActiveSkillEffects(int branch,int rank){
  if(!FoundationOnly)return Empire.SkillEffects(branch,rank);
  int r=Math.Clamp(rank,0,Empire.SkillMax);float p=Empire.SkillPowerForRank(r);
  string N(float n)=>Empire.SkillNumber(n);
  if(branch==0)return new[]{"Мішок: +"+Empire.BagBonus(r)+" місць","Вікно серії: "+N(5+p)+" с","Енерговитрати: −"+N(6*p)+"%"};
  if(branch==1)return new[]{"Звичайна виручка: +"+N(10*p)+"%"};
  return Array.Empty<string>();
 }
}
internal static class TabletPagePolicy {
 internal static readonly int[] Navigation={0,1,15,2,16};
 internal static int NavY(int id,int index)=>id==16?605:76+index*36;
 internal static bool Visible(int id)=>id==0||id==1||id==2||id==15||id==16;
 internal static int Resolve(int requested)=>Visible(requested)?requested:0;
}

// The DLC-menu switch is independent from the play mode stored for each slot.
internal static class ModePolicy {
 internal static bool CanOpenTablet(bool enabled,bool loaded)=>enabled&&loaded;
 internal static bool Active(bool enabled,bool loaded,bool started,int playMode)
    =>CanOpenTablet(enabled,loaded)&&started&&playMode==0;
}

// Pure rules shared by the album overlay and tests. Native mode remains the
// same regardless of the chosen presentation.
internal static class ArtworkPolicy {
 internal static string AssetKey(string name,bool blue,bool figure){
  string stem=Path.GetFileNameWithoutExtension(name??"").Trim().ToLowerInvariant();
  if(blue&&!figure&&stem.StartsWith("blue_"))stem=stem.Substring(5);
  if(blue&&figure&&stem.EndsWith(" blue"))stem=stem.Substring(0,stem.Length-5);
  return new string(stem.Where(char.IsLetterOrDigit).ToArray());
 }
 // Only installed paths under StreamingAssets are eligible. Support native
 // absolute/relative metadata and the installed extensionless Blue bundle.
 internal static string FindInstalledBlue(string dataPath,string reported,string declared){
  string streaming=Path.Combine(dataPath,"StreamingAssets"),dlc=Path.Combine(streaming,"DLC");
  string prefix=Path.GetFullPath(streaming).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
  foreach(string candidate in new[]{reported,declared,Path.Combine(dlc,"bluecards")}){
   if(string.IsNullOrWhiteSpace(candidate))continue;
   foreach(string root in new[]{streaming,dlc,dataPath}){
    try{
     string resolved=Path.GetFullPath(Path.IsPathRooted(candidate)?candidate:Path.Combine(root,candidate));
     if(resolved.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)&&File.Exists(resolved))return resolved;
    }catch(ArgumentException){}
   }
  }
  return null;
 }
 // In screen pixels, reserve the real native frame clearance and the safe
 // screen edge. Returned values are in units of the native panel height.
 internal static (float gap,float height) BottomStrip(float panelHeight,float panelBottom,int screenHeight){
  if(panelHeight<=0||screenHeight<=0||float.IsNaN(panelHeight)||float.IsInfinity(panelHeight)||float.IsNaN(panelBottom)||float.IsInfinity(panelBottom))return (0,0);
  float gap=Math.Max(5,panelHeight*.013f);
  float edge=Math.Max(6,screenHeight*.012f);
  float available=panelBottom-gap-edge;
  if(available<Math.Max(36,panelHeight*.085f))return (gap/panelHeight,0);
  return (gap/panelHeight,Math.Min(panelHeight*.28f,available)/panelHeight);
 } internal static bool BlueAllowed(bool active,bool enable,bool needsConfirmation)
  =>active||(enable&&!needsConfirmation);
 internal static bool CanSelect(bool original,bool blue,bool nativeBlue,bool authorized)
  =>original&&!blue||blue&&!original&&(nativeBlue||authorized);
 // 0 = native loader, 1 = original addressable, 2 = entitled alternate request.
// Non-card assets and out-of-album requests must always use the native loader.
 internal static int OverrideKind(bool inAlbum,bool cardGuid,bool nativeBlue,bool targetBlue,bool allowed,bool mapped)
  =>!inAlbum||!cardGuid||!allowed||nativeBlue==targetBlue?0:targetBlue?(mapped?2:0):1;
 internal static bool CanRefresh(bool pageTurning,bool fullPreview,bool detail,bool canPage,bool detailActive,bool swapping)
  =>!pageTurning&&!fullPreview&&(detail?detailActive&&!swapping:canPage);
 internal static (float X,float Y,float W,float H) Layout(int width,int height){
  if(width<640||height<360)return (0,0,0,0);
  return (.075f*width,.105f*height,Math.Min(.43f*width,.69f*height),.072f*height);
 }
}
// Rendering-only ratios; model values, economy and collection remain intact.
internal static class HudPresentation {
 internal static float Fraction(float value)=>float.IsNaN(value)||float.IsInfinity(value)?0:Math.Clamp(value,0f,1f);
 internal static float Progress(double n,double max)=>max<=0||double.IsNaN(n)||double.IsInfinity(n)||double.IsNaN(max)||double.IsInfinity(max)?0:Fraction((float)(n/max));
}
// Figure appearance is a display operation, never a progression operation.
// Only an explicitly matched collectible in a visual context is eligible.
internal static class FigureAppearancePolicy {
 internal static bool SameId(int original,int alternate)=>original!=0&&original==alternate;
 internal static bool NewId(int id,IEnumerable<int> existing)=>id!=0&&!existing.Contains(id);
 internal static bool CanSelect(bool empireActive,bool alternateStyle,bool collectible,bool visualContext)
  =>empireActive&&alternateStyle&&collectible&&visualContext;
 internal static bool CanReplace(bool matched,bool distinctFromNative,bool visualOnly)
  =>matched&&distinctFromNative&&visualOnly;
}
// Language detection and a limited display-only fallback for names seen in
// the supplied album screenshots. Official Ukrainian terms always win.
internal static class CardLanguagePolicy {
 internal static bool IsUkrainian(string code,string language){
  var c=(code??"").Trim().ToLowerInvariant();
  var l=(language??"").Trim();
  return c=="uk"||c=="ua"||c.StartsWith("uk-")||c.StartsWith("uk_")||
   l.Equals("Ukrainian",StringComparison.OrdinalIgnoreCase)||l.StartsWith("Україн",StringComparison.OrdinalIgnoreCase);
 }
 internal static bool HasUkrainianText(string text){
  if(string.IsNullOrWhiteSpace(text))return false;
  foreach(char c in text)if(c>='А'&&c<='я'||"ІіЇїЄєҐґ".IndexOf(c)>=0)return true;
  return false;
 }
 static readonly Dictionary<string,string> Names=new(StringComparer.OrdinalIgnoreCase){
  {"JELLYCAT","ДЖЕЛІКЕТ"},{"MERKOTA","МЕРКОТА"},{"SALTY SAILOR","СОЛОНИЙ МОРЯК"},
  {"KOTA THE DIVER","КОТА-ВОДОЛАЗ"},{"KOKA TAPAREN","КОКА ТАПАРЕН"},{"KOTEKO KOTA","КОТЕКО КОТА"},
  {"JACK KOTROW","ДЖЕК КОТРОУ"},{"SQUIRTOISE","СКВІРТОЙЗ"},{"OCTOIS KOTOE","ОКТОЇС КОТОЕ"},
  {"KOTAMI","КОТАМІ"},{"SHY KITTY","СОРОМ’ЯЗЛИВА КИЦЯ"},{"KOTAQUA","КОТАКВА"},
  {"KOTALION","КОТАЛІОН"},{"KOTIKO KOTUHARA","КОТІКО КОТУХАРА"},{"SUPREME KOTABIRD","ВЕРХОВНИЙ КОТАПТАХ"},{"NATASHA KOTOVA","НАТАША КОТОВА"},{"KOTAMARINE","КОТАМАРІН"}
 };
 internal static string KnownName(string text)=>!string.IsNullOrWhiteSpace(text)&&Names.TryGetValue(text.Trim(),out var name)?name:null;
 internal static string LocalizedName(string term,string actual){
  if(HasUkrainianText(actual))return actual;
  const string marker="card_name_";
  int at=(term??"").IndexOf(marker,StringComparison.OrdinalIgnoreCase);
  string key=at<0?null:term.Substring(at+marker.Length).Replace('_',' ').Trim();
  string raw=(actual??"").Trim();
  if(raw.Length==0||raw.IndexOf('/')>=0||raw.IndexOf("card_name_",StringComparison.OrdinalIgnoreCase)>=0)raw=key;
  if(string.IsNullOrEmpty(raw)||raw.Length>100)return null;
  var known=KnownName(raw);
  if(known!=null)return known;
  if(at<0)return null;
  var b=new StringBuilder();
  string lower=raw.ToLowerInvariant();
  string[] from={"shch","sch","tch","ch","sh","zh","kh","ph","th","qu","ck","ee","oo","ya","yu","yo","ts","ai","ou"};
  string[] to={"щ","щ","ч","ч","ш","ж","х","ф","т","кв","к","і","у","я","ю","йо","ц","ай","оу"};
  const string latin="abcdefghijklmnopqrstuvwxyz";
  string[] cyr={"а","б","к","д","е","ф","ґ","г","і","дж","к","л","м","н","о","п","к","р","с","т","у","в","в","кс","і","з"};
  for(int i=0;i<lower.Length;){
   bool pair=false;
   for(int j=0;j<from.Length;j++)if(lower.Substring(i).StartsWith(from[j],StringComparison.Ordinal)){b.Append(to[j]);i+=from[j].Length;pair=true;break;}
   if(pair)continue;
   int c=latin.IndexOf(lower[i]);b.Append(c>=0?cyr[c]:lower[i].ToString());i++;
  }
  return b.ToString().ToUpperInvariant();
 }
}
internal static class QuickSwitchPolicy {
 internal static bool ValidSlot(int slot)=>slot>=0&&slot<=1;
 internal static string NativeSlotToken(int slot)=>slot==0?"0":slot==1?"1":throw new ArgumentOutOfRangeException(nameof(slot));
 internal static bool SameSlot(int requested,int profile,int native)=>ValidSlot(requested)&&profile==requested&&native==requested;
}
internal static class NoticeLayout {
 internal static (float X,float Y,float W,float H) Place(int width,int height,bool busy){
  if(width<240||height<180)return (0,0,0,0);
  // Finished notices stay entirely above the native album and its control.
  float w=Math.Min(720,Math.Min(width*.72f,height*(busy?.70f:.57f)));
  float h=busy?Math.Min(height*.15f,w*.205f):Math.Min(height*.084f,w*.205f);
  return ((width-w)*.5f,height*(busy?.145f:.017f),w,h);
 }
 internal static int Stage(int step)=>Math.Clamp(step,1,5);
}