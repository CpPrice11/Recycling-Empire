using System;
using System.Linq;
namespace Expanded;
public sealed partial class Empire {
 public const int BagMax=20, BagGradeMax=6, BagModuleCount=12;
 public int BagGearLevel=1,BagGearGrade,BagCollected;
 public int[] BagCategoryCounts=new int[10];
 public static readonly string[] BagCategoryNames={"Банки","Пляшки","Картонні паковання","Консерви","Їжа","Снеки й фастфуд","Посуд","Медикаменти","Будматеріали","Інше"};
 public static (int id,int goal)[] BagCategoryGoals(int next)=>next switch{
  1=>new[]{(0,25)},
  2=>new[]{(1,50)},
  3=>new[]{(2,75),(3,50)},
  4=>new[]{(4,100),(5,100)},
  5=>new[]{(6,100),(7,50)},
  6=>new[]{(8,100),(9,150)},
  _=>Array.Empty<(int,int)>()};
 public bool BagCategoryReady(int next)=>BagCategoryGoals(next).All(g=>BagCategoryCounts[g.id]>=g.goal);
 public int[] BagModuleRanks=new int[BagModuleCount],BagModules={-1,-1,-1};
 public static readonly string[] BagModuleNames={"Додаткова кишеня","Легкий каркас","Компресор","Захисний відсік","Сортування","Швидке розвантаження","Ергономічні лямки","Аварійний резерв","Відбір матеріалів","Кишеня колекціонера","Лічильник роботи","Безперервна зміна"};
 public static readonly string[] BagModuleDependency={"","","","Сканер / якість","Облік продажу","","","","Фабрика","Сканер","Облік продажу","Облік продажу"};
 public static bool BagModuleAvailable(int id)=>id>=0&&id<BagModuleCount&&BagModuleDependency[id]=="";
 public int BagSlots()=>Math.Min(3,BagGearLevel/5);
 public static int BagLevelPrice(int next)=>next>=2&&next<=20?250+150*(next-2):0;
 public static int BagGradePrice(int next)=>next>=1&&next<=6?new[]{1000,3000,7000,15000,30000,50000}[next-1]:0;
 public static int BagGradeGoal(int next)=>next>=1&&next<=6?new[]{150,500,1200,2800,5500,11000}[next-1]:0;
 public bool CanBagLevel()=>Started&&BagGearLevel<BagMax;
 public static int BagGradeLevel(int next)=>next>=1&&next<=6?new[]{3,6,9,12,16,20}[next-1]:0;
 public static int BagGradeSeries(int next)=>next>=1&&next<=6?new[]{10,20,30,50,75,100}[next-1]:0;
 public static int BagGradeModules(int next)=>next>=1&&next<=6?new[]{0,0,1,3,5,9}[next-1]:0;
 public int BagOwnedRanks()=>Enumerable.Range(0,BagModuleCount).Where(BagModuleAvailable).Sum(BagModuleRank);
 public bool CanBagGrade()=>Started&&BagGearGrade<BagGradeMax&&BagCollected>=BagGradeGoal(BagGearGrade+1)&&BagGearLevel>=BagGradeLevel(BagGearGrade+1)&&Best>=BagGradeSeries(BagGearGrade+1)&&BagOwnedRanks()>=BagGradeModules(BagGearGrade+1)&&BagCategoryReady(BagGearGrade+1)&&(BagGearGrade<5||TreeMastered());
 public int BagModuleRank(int id)=>id>=0&&id<BagModuleCount?BagModuleRanks[id]:0;
 public int BagActiveRank(int id)=>BagModuleAvailable(id)&&Array.IndexOf(BagModules,id)>=0?BagModuleRank(id):0;
 public static int BagModulePrice(int next)=>next>=1&&next<=3?new[]{600,1500,3500}[next-1]:0;
 public bool CanBagModule(int id)=>Started&&BagSlots()>0&&BagModuleAvailable(id)&&BagModuleRank(id)<3;
 public bool CanEquipBag(int slot,int id)=>Started&&slot>=0&&slot<BagSlots()&&(id==-1||(BagModuleAvailable(id)&&BagModuleRank(id)>0&&!BagModules.Contains(id)));
 public void GearPickup(int category=-1){if(BagCollected<int.MaxValue)BagCollected++;if(category>=0&&category<BagCategoryCounts.Length&&BagCategoryCounts[category]<int.MaxValue)BagCategoryCounts[category]++;Dirty=true;}
 public bool BagLevelUp(){if(!CanBagLevel())return false;BagGearLevel++;Note("Мішок • рівень "+BagGearLevel);return true;}
 public bool BagGradeUp(){if(!CanBagGrade())return false;BagGearGrade++;Note("Мішок • "+Grades[BagGearGrade]);return true;}
 public bool BagModuleUp(int id){if(!CanBagModule(id))return false;BagModuleRanks[id]++;Note(BagModuleNames[id]+" • ранг "+BagModuleRanks[id]);return true;}
 public bool EquipBag(int slot,int id){if(!CanEquipBag(slot,id))return false;BagModules[slot]=id;Note(id==-1?"Модуль знято":BagModuleNames[id]+" • встановлено");return true;}
 static int At(int rank,int a,int b,int c)=>rank==1?a:rank==2?b:rank==3?c:0;
 public int BagFlat()=>5*(BagGearLevel-1)+(BagGearLevel==20?10:0)+(BagGearGrade==1?3:BagGearGrade>=2?5:0)+(BagGearGrade==6?15:0)+BagModuleRankValue(0,BagActiveRank(0))+BagModuleRankValue(7,BagActiveRank(7));
 public int BagCompression()=>Math.Min(35,(BagGearGrade>=3?(BagGearGrade-1)*5:0)+BagModuleRankValue(2,BagActiveRank(2)));
 // Compression affects only native capacity, not skills or other gear bonuses.
 public int BagExtra(int native)=>native<=0?0:(int)Math.Min(int.MaxValue-(long)native,(long)BagFlat()+(long)native*BagCompression()/100);
 public int FullBagCapacity(int native)=>native<=0?native:(int)Math.Min(int.MaxValue,(long)native+CoreBagBonus()+BagExtra(native));
 public float BagEnergy(float fullness)=> (1-BagModuleRankValue(1,BagActiveRank(1))/100f)*(fullness>=.75f?1-BagModuleRankValue(6,BagActiveRank(6))/100f:1);
 public float GearPassiveEnergyFactor(bool low,float fullness)=>Math.Max(.70f,CorePassiveEnergyFactor(low)*BagEnergy(fullness));
 public float GearEnergyFactor(bool low,float fullness)=>Math.Max(.70f,CoreEnergyFactor(low)*BagEnergy(fullness));
 public float BagFlight(float raw)=>raw<=0||float.IsNaN(raw)||float.IsInfinity(raw)?raw:raw*(1-BagModuleRankValue(5,BagActiveRank(5))/100f);
 public static string BagModuleEffect(int id,int rank){
  if(!BagModuleAvailable(id))return "Заплановано: "+BagModuleDependency[id];
  switch(id){
   case 0:return "+"+BagModuleRankValue(id,rank)+" місць";
   case 1:return "−"+BagModuleRankValue(id,rank)+"% решти витрат енергії";
   case 2:return "+"+BagModuleRankValue(id,rank)+"% штатної місткості";
   case 5:return "−"+BagModuleRankValue(id,rank)+"% часу польоту до бака";
   case 6:return "−"+BagModuleRankValue(id,rank)+"% решти витрат при ≥75% мішка";
   case 7:return "+"+BagModuleRankValue(id,rank)+" резервних місць";
   default:return "—";
  }
 }
 public static string BagModuleDescription(int id)=>id switch{
  0=>"Додає постійні місця для сміття.\nБонус додається після штатних\nпокупок і навичок мішка.",
  1=>"Зменшує витрати енергії на дії.\nРахується від уже зменшених витрат.\nЗагальна економія — не більш як 30%.",
  2=>"Ущільнює сміття: збільшує тільки\nштатну місткість (до бонусів моду).\nНапр.: база 200, ранг 1 = +8 місць.",
  3=>"План: захист якості знахідок.\nТочні умови визначимо разом\nзі сканером та обліком якості.",
  4=>"План: підвищувати виручку саме\nза продаж сміття. Не впливатиме\nна інші грошові надходження.",
  5=>"Скорочує час польоту сміття\nдо бака. Не збільшує виручку,\nне продає сміття автоматично.",
  6=>"Зменшує решту витрат енергії\nлише при заповненні мішка від 75%.\nЗагальна економія — не більш як 30%.",
  7=>"Додає окремі місця до місткості.\nДоступні завжди, а не лише\nнаприкінці заповнення мішка.",
  8=>"План: виділяти сировину з продажу\nсміття для виробництва. Потребує\nмайбутньої системи фабрики.",
  9=>"План: спеціалізація на знахідках\nдля колекції. Потребує сканера.\nШанси ще не визначені.",
  10=>"План: додатковий досвід за здачу\nповного мішка. Потребує точного\nобліку завершених продажів.",
  11=>"План: захист серії збору під час\nпродажу сміття. Потребує обліку\nпочатку та завершення продажу.",
  _=>"—"};
 public static int BagModuleRankValue(int id,int rank)=>id switch{
  0=>At(rank,5,10,15),1=>At(rank,1,2,3),2=>At(rank,4,7,10),
  5=>At(rank,10,18,25),6=>At(rank,1,2,3),7=>At(rank,4,7,10),_=>0};
 public static string BagModuleRankShort(int id,int rank){
  if(!BagModuleAvailable(id))return "—";
  int n=BagModuleRankValue(id,rank);
  return id switch{0=>"+"+n+" місць",7=>"+"+n+" місць",2=>"+"+n+"% бази",5=>"−"+n+"% часу",_=>"−"+n+"% енергії"};
 }

 public bool BagShape(){
  if(BagGearLevel<1||BagGearLevel>20||BagGearGrade<0||BagGearGrade>6||BagCollected<0||BagModuleRanks==null||BagModuleRanks.Length!=12||BagModules==null||BagModules.Length!=3)return false;
  if(BagModuleRanks.Any(r=>r<0||r>3)||BagCategoryCounts==null||BagCategoryCounts.Length!=10||BagCategoryCounts.Any(n=>n<0))return false;
  for(int i=0;i<3;i++){int id=BagModules[i];if(id==-1)continue;if(i>=BagSlots()||!BagModuleAvailable(id)||BagModuleRank(id)==0||Array.IndexOf(BagModules,id)!=i)return false;}
  return true;
 }
}

