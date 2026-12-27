using System.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using I2.Loc;
using Il2CppInterop.Runtime.Attributes;
using Project.Code.Gameplay.Data;
using Project.Code.Gameplay.Interactions;
using Project.Code.Gameplay.Configs;
using static Expanded.Game;
using P=Project.Code.Gameplay.Controllers.ParameterType;
namespace Expanded;
public class Tablet:MonoBehaviour{
 public Tablet(IntPtr ptr):base(ptr){}
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int v);
 public static bool Open;
 static CursorLockMode cursor;static bool wasVisible;static float speed;
 static int tab,row,item,widget,cardIndex,stock;
 static bool key,reported,painted,groupMove;
 static GUIStyle label,button;
 static float scale,x0,y0;
 static string[] pages={"Огляд","Навички","Спорядження","Автоматика","Склад","Фабрика","Альбом","Завдання","Технології","Торгівля","Мапа","Досягнення","Інтерфейс","Налаштування","Особливі купи","Поліпшення","Довідник"};
 static string[] research={"Оптика • швидший пошук карток","Сортування • +1 сировина","Рекуперація • +2 енергії","Логістика • швидший продаж","Бур • +2 м до збору","Обробка • швидший цех","Каталізатор • дешевші картки"};
 static string[] bots={"Браслет","Магніт","Пакувальник","Доставка","Дрон","Станція","Бригада","Центр керування"};
 public static void Close(){if(!Open)return;resetConfirm=false;Open=false;Time.timeScale=speed;Cursor.lockState=cursor;Cursor.visible=wasVisible;Flush();}
 void Update(){
  try{UiLocale.Set(UiLocale.Resolve(LocalizationManager.CurrentLanguageCode,LocalizationManager.CurrentLanguage));}catch{}
  try{
   if(!reported){reported=true;Mod.Self.Log.LogInfo("Tablet.Update running");}
   QuickEditionSwitch.Tick();
   if(QuickEditionSwitch.Busy)return;
   MenuIntegration.Tick();
   AlbumArtwork.Tick();
   NativeDlcAudit.Tick();
   bool canOpen=ModePolicy.CanOpenTablet(MenuIntegration.Enabled,Player&&PathName!=null);
   if(Open&&!canOpen)Close();
   bool down=Application.isFocused&&(GetAsyncKeyState(0x54)&32768)!=0;
   if(down&&!key){
    if(Open)Close();else if(canOpen){
     cursor=Cursor.lockState;wasVisible=Cursor.visible;speed=Time.timeScale;Open=true;Time.timeScale=0;Snapshot();Flush();
    }
   }key=down;
   if(Open){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;if((GetAsyncKeyState(27)&32768)!=0)Close();}
   else Tick();
  }catch(Exception ex){Error(ex);}
 }
 void LateUpdate(){MenuIntegration.SyncLayout();}
 void OnApplicationQuit(){Flush();}
 void OnDisable(){Close();}
 static Rect R(float x,float y,float w,float h)=>new Rect(x0+x*scale,y0+y*scale,w*scale,h*scale);
 internal static void Fill(float x,float y,float w,float h,Color c){var prev=GUI.color;GUI.color=c;GUI.DrawTexture(R(x,y,w,h),Texture2D.whiteTexture);GUI.color=prev;}
 static Color dark=new Color(.075f,.12f,.18f,.98f),light=new Color(.13f,.22f,.29f,.99f),green=new Color(.08f,.52f,.42f,1),gold=new Color(.92f,.58f,.16f,1);
 static bool themed;
 static void T(float x,float y,string s,float w=620,float h=32){
  if(Open&&themed)HudArt.TabletText(R(x,y,w,h),s,Math.Max(10,(int)(15*scale)));
  else GUI.Label(R(x,y,w,h),UiLocale.Tr(s),label);
 }
 static void D(float x,float y,float w,float h,string s,int size=16,bool bold=true){
  if(themed)HudArt.TabletText(R(x,y,w,h),s,Math.Max(9,(int)(size*scale)),bold);
  else T(x,y,s,w,h);
 }
 static void MasteryLines(float x,float y,string text,int size){foreach(string line in text.Split('\n')){D(x,y,216,15,line,size,false);y+=15;}}
 static void Panel(float x,float y,float w,float h,int kind){
  if(themed)HudArt.TabletPanel(R(x,y,w,h),kind);else Fill(x,y,w,h,light);
 }
 static void Bar(float x,float y,float w,float h,float value,float maximum){
  Fill(x,y,w,h,themed?new Color(.72f,.80f,.80f):light);
  Fill(x,y,w*HudPresentation.Progress(value,maximum),h,themed?new Color(.23f,.65f,.43f):green);
 }
 static bool B(float x,float y,float w,string s,bool active=false){
  if(Open&&themed)return HudArt.TabletButton(R(x,y,w,32),s,active,Math.Max(10,(int)(14*scale)));
  if(active)Fill(x,y,w,32,green);
  return GUI.Button(R(x,y,w,32),new GUIContent(UiLocale.Tr(s)),button);
 }
 [HideFromIl2Cpp]static void Buy(int price,Action grant){
  if(price<=0)return;
  var op=BeginOp("buy",-1,price);
  if(op==null){E.Note("Збереження недоступне • операцію скасовано");return;}
  if(!Pay(-price)){AbortOp(op);return;}
  grant();E.Note("Готово • −$"+price);EndOp(op);
 }
 [HideFromIl2Cpp]static void Shop(string name,int price,Action a){
  int y=90+row++*44;T(206,y,name,440);if(B(650,y,175,"$"+price+"   Купити"))Buy(price,a);
 }
 static void Line(string s){T(206,90+44*row++,s);}
 static bool Option(string s,bool v){int y=90+44*row++;T(206,y,s,425);if(B(650,y,175,v?"Увімк.":"Вимк.",v)){E.Dirty=true;return !v;}return v;}
 static int Cycle(int i,int n)=>n==0?0:(i+n)%n;
 static int Select(int i,int n,string text,int y=90){
  T(255,y,text,505);if(B(206,y,43,"<"))return Cycle(i-1,n);if(B(765,y,60,">"))return Cycle(i+1,n);return i;
 }
 void OnGUI(){
  try{
   if(QuickEditionSwitch.Draw())return;
   MenuIntegration.Tick();
   bool canOpen=ModePolicy.CanOpenTablet(MenuIntegration.Enabled,Player&&PathName!=null);
   if(!canOpen)return;
   if(!Open&&AlbumArtwork.Draw())return;
   if(!Open&&(!E.Started||E.PlayMode!=0))return; // Classic: no HUD, but T can still open
   if(!Open&&!E.Hud&&(!E.EffectsHud||!Game.BeerHookReady||!E.CoreBeerActive()))return;
   if(!painted){painted=true;Mod.Self.Log.LogInfo("Tablet.OnGUI running");}
   if(label==null){label=new GUIStyle(GUI.skin.label);button=new GUIStyle(GUI.skin.button);}
   scale=Math.Min(Screen.width/868f,Screen.height/672f);if(scale<=0)return;
   x0=(Screen.width-850*scale)/2;y0=(Screen.height-650*scale)/2;
   if(!Open){scale=HudLayout.Factor(Screen.width,Screen.height,E.Scale);if(scale<=0)return;x0=y0=0;label.fontSize=Math.Max(10,(int)(14*scale));if(E.Hud)HUD();if(E.EffectsHud&&Game.BeerHookReady&&E.CoreBeerActive())EffectsHUD();return;}
   label.fontSize=Math.Max(11,(int)(16*scale));button.fontSize=Math.Max(10,(int)(15*scale));
   themed=HudArt.TabletReady();
   if(themed){HudArt.TabletPanel(R(0,0,850,650),0);}
   else {Fill(0,0,850,650,dark);Fill(0,0,850,60,light);Fill(0,60,850,3,gold);}
   D(23,14,235,21,"RECYCLING EMPIRE",19);D(23,35,235,20,"Версія "+Mod.Version+"  •  Слот "+(E.SlotIndex+1),11,false);
   D(283,14,148,17,"Гроші",11,false);D(283,32,148,23,Empire.Group(Cash)+" $",17);
   D(444,14,135,17,"Картки",11,false);D(444,32,135,23,N(E.AlbumOwned)+" / "+N(E.AlbumTotal),17);
   D(589,14,148,17,"Очки навичок",11,false);D(589,32,147,23,Empire.Group(E.ActivePoints()),17);
   if(B(759,14,72,"T  ×")){Close();return;}
   if(!Player||PathName==null){T(40,100,"Завантажте збереження та відкрийте планшет клавішею T.");return;}
   if(!E.Started){
    D(207,115,610,44,"ЛАСКАВО ПРОСИМО ДО МАЙСТЕРНІ",23);
    D(207,170,610,34,"Виберіть старт для цього збереження. Вибір діє один раз.",15,false);
    D(207,235,610,34,"Recycling Empire • окремий ігровий режим",17);
    if(B(207,335,285,"Почати з нуля")){E.CoreBegin(0);Flush();}
    if(B(505,335,312,"Врахувати досвід • +"+Existing()+" досвіду",true)){E.CoreBegin(Existing());Flush();}return;
   }
   tab=TabletPagePolicy.Resolve(tab);int nav=0;foreach(int i in TabletPagePolicy.Navigation){if(B(14,TabletPagePolicy.NavY(i,nav),166,pages[i],i==tab)){if(tab!=i){resetConfirm=false;overviewBonuses=false;}tab=i;}nav++;}
   if(tab==0){
    D(17,238,158,24,"Інтерфейс",11);
    if(B(14,260,166,E.Hud?"HUD: увімк.":"HUD: вимк.",E.Hud)){E.Hud=!E.Hud;E.Dirty=true;Flush();}
    if(B(14,296,166,E.EffectsHud?"Ефекти: увімк.":"Ефекти: вимк.",E.EffectsHud)){E.EffectsHud=!E.EffectsHud;E.Dirty=true;Flush();}
   }
   row=0;DrawPage();
   HudArt.Feedback(R(196,588,636,43),E.VisibleMessage());
  }catch(Exception ex){Error(ex);Close();}
 }
 static string N(long n)=>Empire.Group(n);
 static bool overviewBonuses;
 static void Overview(){
  if(overviewBonuses){PassiveBonusesPage();return;}
  var journey=E.Progression();E.EnsureTree();
  Panel(196,76,312,125,1);
  D(210,79,285,19,"ПРОГРЕС • "+Empire.Ranks[E.Rank()],12);
  D(210,102,285,25,"Рівень "+N(journey.Level),19);
  Bar(211,133,281,9,journey.Current,journey.Required);
  D(210,145,285,22,"Досвід: "+N(journey.Current)+" / "+N(journey.Required),13,false);
  D(210,169,285,23,"Рівень "+N((long)(journey.Level/10+1)*10)+": "+E.NextMilestone(),11,false);
  Panel(520,76,312,125,1);
  D(534,79,285,19,"ЦІЛЬ • 1 000 000 $",12);
  D(534,102,285,25,N(Cash)+" $",19);
  Bar(535,133,281,9,Cash,1000000);
  D(534,145,285,22,Cash>=1000000?"Ціль досягнута!":"Залишилося: "+N(Math.Max(0,1000000L-Cash))+" $",13,false);
  D(534,169,285,23,"За останню хвилину гри: "+N(E.CoreRecentIncome())+" $",11,false);
  Panel(196,211,312,125,1);
  D(210,216,285,19,"ЗБІР",13);
  D(210,242,285,27,N(E.Picked)+" предметів",19);
  D(210,271,286,22,"Серія ×"+N(E.Combo)+" • рекорд "+N(E.Best),13,false);
  D(210,301,285,25,BagLabel(),13,false);
  Panel(520,211,312,125,1);
  D(534,216,285,19,"КОЛЕКЦІЯ",13);
  D(534,242,285,25,"Картки "+N(E.AlbumOwned)+" / "+N(E.AlbumTotal)+" • фольга "+N(E.AlbumFoils),15);
  Bar(535,272,281,9,E.AlbumOwned,E.AlbumTotal);
  D(534,297,285,27,(E.AlbumTotal>0?Empire.SkillNumber(100f*E.AlbumOwned/E.AlbumTotal)+"% • ":"")+"Original + Blue",12,false);
  Panel(196,346,636,133,1);
  D(210,351,590,22,"ПОСТІЙНІ БОНУСИ • "+E.TreeTotal()+" / 100",15);
  D(210,378,310,23,"Мішок: +"+(E.CoreBagBonus()+E.BagFlat())+" місць • +"+E.BagCompression()+"% бази",13);
  D(210,402,310,23,"Енергія (без пива): "+Empire.SkillNumber(100*E.GearPassiveEnergyFactor(false,0))+"% бази",13,false);
  D(210,426,310,23,"Вікно серії: "+Empire.SkillNumber(E.CorePassiveComboWindow())+" с",13,false);
  D(520,378,295,23,"Виручка: +"+Empire.SkillNumber(100*(E.CoreIncomeFactor()-1))+"%",13);
  D(520,402,295,23,"Ручний збір: +"+Empire.SkillNumber(E.CorePickupBonus())+" XP",13,false);
  D(210,449,395,23,!Game.BeerHookReady?"Пиво: бонус недоступний":E.CoreBeerActive()?"Пиво: +"+E.CoreBeerActivePower()+"% XP • "+Math.Ceiling(E.CoreBeerRemaining())+" с":"Пиво: наснага "+E.BeerChargeShown()+"/"+Empire.BeerChargeMax+" • +"+E.BeerBonus()+"% XP",12,false);
  if(B(634,436,184,"Усі бонуси →"))overviewBonuses=true;
  Panel(196,489,636,91,1);
  D(210,494,594,19,"СТАТИСТИКА СЕСІЙ",12);
  D(210,516,590,23,"Зароблено з версії 0.5.17: "+N(E.CoreLifetimeIncome)+" $",15);
  string save=E.SaveError==""?(E.LastSave==""?"Ще не збережено":"Збережено "+E.LastSave):"Помилка збереження: "+E.SaveError;
  D(210,545,400,25,save+" • Профіль v"+E.Version,12,false);
  if(B(634,541,184,"Оновити дані")){Snapshot();Shared();}
 }
 static void PassiveBonusesPage(){
  Panel(196,76,636,49,6);
  D(210,80,430,23,"ПОСТІЙНІ ТА УМОВНІ БОНУСИ",16);
  D(210,105,430,16,"Без тимчасової дії пива.",11,false);
  if(B(670,84,150,"‹ До огляду")){overviewBonuses=false;return;}
  string Pct(float n)=>Empire.SkillNumber(n)+"%";
  GuideCard(196,135,312,204,"МІСТКІСТЬ МІШКА",
   "Навички й рівні гравця: +"+E.CoreBagBonus()+" місць.",
   "Спорядження та модулі: +"+E.BagFlat()+" місць.",
   "Ущільнення: +"+E.BagCompression()+"% штатної місткості.",
   "Штатні покупки гри збережені.",
   "Усі фіксовані місця: +"+(E.CoreBagBonus()+E.BagFlat())+".",
   "Ущільнення обмежено +35% бази.");
  GuideCard(520,135,312,204,"ВИТРАТИ ЕНЕРГІЇ",
   "Звичайні дії: "+Pct(100*E.GearPassiveEnergyFactor(false,0))+" бази.",
   "Мішок від 75%: "+Pct(100*E.GearPassiveEnergyFactor(false,1))+" бази.",
   "Енергія до 25%: "+Pct(100*E.GearPassiveEnergyFactor(true,0))+" бази.",
   "Обидві умови: "+Pct(100*E.GearPassiveEnergyFactor(true,1))+" бази.",
   "Каркас: −"+Empire.BagModuleRankValue(1,E.BagActiveRank(1))+"% решти витрат.",
   "Лямки: −"+Empire.BagModuleRankValue(6,E.BagActiveRank(6))+"% при мішку від 75%.");
  GuideCard(196,349,312,225,"ЗБІР І ДОСВІД",
   "Ручний збір: "+Empire.SkillNumber(1+E.CorePickupBonus())+" XP за предмет.",
   "Кожні 10 у серії: "+Empire.SkillNumber(2+.5f*E.TreeRank(4))+" XP.",
   "Вікно серії: "+Empire.SkillNumber(E.CorePassiveComboWindow())+" с.",
   E.TreeRank(3)==10?"25-й збір: +1 XP.":"25-й збір: майстерність не відкрита.",
   E.TreeRank(2)==10?"Захист серії: +3 с, раз за серію.":"Захист серії: майстерність не відкрита.",
   E.TreeRank(4)==10?"Серія 100: +10 XP.":"Серія 100: майстерність не відкрита.");
  GuideCard(520,349,312,225,"ВИРУЧКА ТА КАРТКИ",
   "Штатна виплата: +"+Pct(100*(E.CoreIncomeFactor()-1))+".",
   "Виплата 100 $: +"+Pct(100*(E.CoreIncomeFactor(100)-1))+".",
   "Виплата 250 $: +"+Pct(100*(E.CoreIncomeFactor(250)-1))+".",
   "Виплата 1 000 $: +"+Pct(100*(E.CoreIncomeFactor(1000)-1))+".",
   "Бонус за картку: +"+Empire.SkillNumber(.3f*E.TreeRank(7))+" XP.",
   "Бонус за нову знахідку: +"+Empire.SkillNumber(.5f*E.TreeRank(9))+" XP.");
 }

 static int skillBranch,skillNode;static bool resetConfirm;
 static void TreeNode(int id,float x,float y){
  int r=E.TreeRank(id);bool selected=skillNode==id,max=r==10,ready=E.TreeBatch(id,1,out _)>0;
  int state=E.TreeNodeState(id,selected);
  bool clicked=themed?HudArt.TreeNodeButton(R(x,y,166,76),state):GUI.Button(R(x,y,166,76),new GUIContent(""),button);
  if(clicked)skillNode=id;
  HudArt.SkillIcon(R(x+9,y+9,36,36),id);
  D(x+52,y+7,106,24,SkillTree.Short[id],11);
  D(x+52,y+32,106,20,r+"/10"+(max?" • МАКС":ready?" • Доступно":" • Закрито"),11);
  for(int i=0;i<10;i++)Fill(x+10+i*14.6f,y+59,12,7,i==9?(max?gold:new Color(.83f,.72f,.49f)):i<r?green:new Color(.73f,.80f,.81f));
 }
 static void TreeLink(float x,float y,float w,float h,bool open){Fill(x,y,w,h,open?green:new Color(.65f,.72f,.76f));}
 static void DetailLines(float x,float y,float w,string text,int size){foreach(string line in text.Split('\n')){D(x,y,w,15,line,size,false);y+=15;}}
 static void SkillsPage(){
  E.EnsureTree();var journey=E.Progression();
  if(resetConfirm){ResetSkillsPage();return;}
  Panel(196,76,636,49,2);
  if(B(206,84,299,"Збирач • "+E.TreeTotal(0)+"/50",skillBranch==0)){skillBranch=0;skillNode=0;}
  if(B(520,84,299,"Бізнесмен • "+E.TreeTotal(1)+"/50",skillBranch==1)){skillBranch=1;skillNode=5;}
  int start=skillBranch*5;if(skillNode<start||skillNode>=start+5)skillNode=start;
  Panel(196,135,366,382,3);Panel(571,135,261,382,4);
  D(209,140,340,23,"ДЕРЕВО • "+E.TreeTotal()+"/100",13);
  TreeLink(377,243,4,11,E.TreeRank(start)>=1);TreeLink(289,252,180,4,E.TreeRank(start)>=1);
  TreeLink(289,252,4,11,E.TreeParentReady(start+1));TreeLink(467,252,4,11,E.TreeParentReady(start+2));
  TreeLink(289,339,4,20,E.TreeParentReady(start+3));TreeLink(467,339,4,20,E.TreeParentReady(start+4));
  TreeNode(start,296,167);TreeNode(start+1,208,263);TreeNode(start+2,386,263);TreeNode(start+3,208,359);TreeNode(start+4,386,359);
  Panel(208,442,342,36,E.BranchMastered(skillBranch)?9:6);
  D(218,444,322,15,(E.BranchMastered(skillBranch)?"Активно • ":"50/50 • ")+(skillBranch==0?"Професіонал: +5 місць":"Підприємець: +5% виручки"),10);
  D(218,459,322,15,(E.TreeMastered()?"Активно • ":"100/100 • ")+"Засновник: +2 с до серії",10);
  Fill(211,485,9,9,new Color(.65f,.72f,.76f));D(225,480,91,20,"Закрито",10,false);
  Fill(323,485,9,9,new Color(.42f,.72f,.57f));D(337,480,88,20,"Доступно",10,false);
  Fill(429,485,9,9,gold);D(443,480,108,20,"Майстерність",10,false);
  int id=skillNode,rank=E.TreeRank(id),next=rank+1;
  D(583,141,237,24,SkillTree.Names[id],15);
  HudArt.SkillIcon(R(583,174,40,40),id);
  D(632,174,188,20,"Ранг "+rank+"/10",15);
  D(632,194,188,17,"Рівень гравця "+N(journey.Level),10,false);
  DetailLines(583,220,237,SkillTree.Explanations[id],11);
  Fill(583,253,237,1,new Color(.73f,.80f,.81f));
  D(583,257,237,17,"ЗАРАЗ",11);D(583,274,237,21,SkillTree.DisplayEffect(id,rank),13);
  if(rank<SkillTree.RankCap){
   D(583,300,237,17,"ПІСЛЯ НАСТУПНОГО РАНГУ",10);D(583,317,237,21,SkillTree.DisplayEffect(id,next),13);
   int parent=SkillTree.Parent(id);bool ready=E.TreeParentReady(id);
   int batch=E.TreeBatch(id,5,out int batchCost);
   D(583,340,237,17,"Ціна: "+N(SkillTree.Cost(id,next))+" ОН • рівень "+SkillTree.RequiredLevel(id,next),11,false);
   string reason=!ready&&parent>=0?"Потрібно: "+SkillTree.Short[parent]+" "+E.TreeRank(parent)+"/"+SkillTree.RequiredParent(id):journey.Level<SkillTree.RequiredLevel(id,next)?"Потрібен вищий рівень":batch==0?"Недостатньо ОН":"Доступно рангів: "+batch;
   D(583,358,237,17,reason,10,false);
   Panel(583,380,237,76,8);
   D(593,385,217,17,"10-Й РАНГ • "+SkillTree.MasteryNames[id],11);
   DetailLines(593,407,217,SkillTree.MasteryText[id],11);
   bool enabled=GUI.enabled;
   try{
    GUI.enabled=enabled&&batch>0;if(B(583,470,batch>1?114:237,"+1 • "+SkillTree.Cost(id,next)+" ОН",batch>0)&&E.LearnTree(id,1))Flush();
    GUI.enabled=enabled&&batch>1;if(batch>1&&B(706,470,114,"+"+batch+" • "+batchCost+" ОН",true)&&E.LearnTree(id,batch))Flush();
   }finally{GUI.enabled=enabled;}
  }else{
   Panel(583,310,237,76,8);D(593,315,217,17,"МАЙСТЕРНІСТЬ ВІДКРИТА",11);
   D(593,333,217,19,SkillTree.MasteryNames[id],13);DetailLines(593,353,217,SkillTree.MasteryText[id],11);
   D(583,437,237,22,"Усі ранги придбано",12);
  }
  Panel(196,526,636,53,5);
  D(210,533,247,17,E.TreeMastered()?"Премія: 10 ОН → 2 500 $":"+4 ОН/рівень • +2 кожні 10",11);
  D(210,550,247,18,E.TreeMastered()?"Без досвіду й бонусу виручки":"Бонуси за рівні діють до 300",10,false);
  int price=E.TreePointPrice();bool mayBuy=Cash>=price&&E.ActivePoints()<int.MaxValue&&E.BuyCount<int.MaxValue&&E.PendingOps()==0;bool b=GUI.enabled;
  try{
   if(E.TreeMastered()){GUI.enabled=b&&E.CanExchangePoints()&&E.PendingOps()==0&&Cash<=16000000-Empire.ExchangeCash;if(B(465,536,172,"Обміняти 10 ОН")){var op=BeginOp("point-exchange",-1,-Empire.ExchangeCash);if(op!=null){if(Pay(Empire.ExchangeCash)&&E.ExchangeSurplusPoints())EndOp(op);else AbortOp(op);}}}
   else{GUI.enabled=b&&mayBuy;if(B(465,536,172,"1 ОН • "+N(price)+" $"))Buy(price,()=>{E.TreePoints++;E.BuyCount++;});}
   GUI.enabled=b&&E.CanResetTree();if(B(646,536,173,"Скинути навички"))resetConfirm=true;
  }finally{GUI.enabled=b;}
 }
 static void ResetSkillsPage(){
  Panel(196,76,636,472,6);
  D(218,94,590,31,"СКИДАННЯ НАВИЧОК",22);
  D(218,133,590,26,"Повернення всіх рангів обох гілок",15,false);
  Panel(214,175,600,94,9);
  D(230,184,280,24,"Повернеться",14);D(230,213,280,34,N(E.TreeRefund())+" ОН",22);
  D(520,184,272,24,"Вартість",14);D(520,213,272,34,N(E.TreeResetPrice())+" $",22);
  D(218,288,590,24,"Рівень, досвід, пиво та інше спорядження збережуться.",13,false);
  D(218,315,590,24,"Бонуси навичок і завершення гілок буде вимкнено.",13,false);
  D(218,342,590,24,"Ранги можна придбати знову за повернені ОН.",13,false);
  bool empty=Player&&(!Player._activeBag||Player._activeBag.Count==0);
  string reason=!E.CanResetTree()?"Немає рангів для скидання або надлишок ОН":!empty?"Спочатку спорожніть мішок":E.PendingOps()>0?"Дочекайтеся завершення попередньої операції":Cash<E.TreeResetPrice()?"Недостатньо грошей":"Підтвердьте скидання обох гілок";
  D(218,390,590,27,reason,13);
  bool b=GUI.enabled;
  if(B(218,443,280,"Скасувати")){resetConfirm=false;return;}
  try{GUI.enabled=b&&Active&&empty&&E.CanResetTree()&&E.PendingOps()==0&&Cash>=E.TreeResetPrice();
   if(B(516,443,294,"Підтвердити • "+N(E.TreeResetPrice())+" $",true)){
    int cost=E.TreeResetPrice();Buy(cost,()=>E.ResetTree());resetConfirm=false;
   }
  }finally{GUI.enabled=b;}
 }
 static void BeerPage(){
  Panel(196,76,636,76,6);
  HudArt.BeerIcon(R(209,87,48,48));
  D(268,83,340,22,"ПИВО • "+E.BeerTotal()+"/15",16);
  D(268,105,358,20,"+"+E.BeerBonus()+"% XP • "+E.BeerDuration()+" с • +"+E.BeerCombo()+" с до серії",13);
  D(268,126,358,17,!Game.BeerHookReady?"Бонус недоступний: перевірте журнал":E.CoreBeerActive()?"Активно ще "+Math.Ceiling(E.CoreBeerRemaining())+" с":E.BeerChargeMilli==0?"Наснагу витрачено • збирайте сміття":"Поліпшення діють з наступного напою",11,false);
  D(638,82,181,21,"Наснага "+E.BeerChargeShown()+"/"+Empire.BeerChargeMax,13);
  Bar(638,106,181,9,E.BeerChargeMilli,Empire.BeerChargeMax*1000);
  D(638,122,181,17,"−1/с, −1/збір, +2 без дії",10,false);
  for(int k=0;k<3;k++){
   int id=k,rank=E.BeerRank(id),next=rank+1,price=Empire.BeerPrice(next);float y=156+139*k;
   Panel(196,y,636,132,7);
   if(id==0)HudArt.BeerIcon(R(208,y+3,29,29));else HudArt.SkillIcon(R(208,y+3,29,29),id==1?2:4);
   D(245,y+6,373,24,Empire.BeerNames[id],15);
   D(705,y+6,115,24,rank+"/5"+(rank==5?" • МАКС":""),14);
   for(int j=0;j<5;j++)Fill(211+j*81,y+37,74,7,j==4?(rank==5?gold:new Color(.83f,.72f,.49f)):j<rank?green:new Color(.73f,.8f,.81f));
   D(210,y+47,199,17,"ЗАРАЗ",10);
   D(210,y+64,199,21,BeerDisplayEffect(id,rank),13);
   if(rank<Empire.BeerRankCap){
    D(414,y+47,199,17,"НАСТУПНИЙ РАНГ",10);
    D(414,y+64,199,21,BeerDisplayEffect(id,next),13);
    bool b=GUI.enabled,can=Game.BeerHookReady&&E.CanUpgradeBeer(id)&&Cash>=price&&E.PendingOps()==0;
    try{GUI.enabled=b&&can;if(B(638,y+38,181,"Купити • "+N(price)+" $",can)){Buy(price,()=>{E.UpgradeBeer(id);});}}finally{GUI.enabled=b;}
    D(638,y+71,181,16,journeyBeerGate(next),10,false);
   }else D(638,y+46,181,31,"МАКСИМАЛЬНИЙ РАНГ",12);
   Panel(208,y+89,612,36,9);
   D(219,y+94,590,14,(rank==5?"МАЙСТЕРНІСТЬ • ":"5-Й РАНГ • ")+Empire.BeerMasteryNames[id],11);
   D(219,y+108,590,14,Empire.BeerMasteryText[id],11,false);
  }
  Fill(197,569,634,16,E.BeerMastered()?gold:new Color(.93f,.86f,.66f));
  D(210,568,609,17,(E.BeerMastered()?"МАЙСТЕР ПИВА • ДІЄ З НАПОЄМ":"15/15 • МАЙСТЕР ПИВА")+" • −2% решти енерговитрат",11);
 }
 static string BeerDisplayEffect(int id,int rank)=>id==2?"+"+Math.Clamp(rank,0,5)+" с до серії":Empire.BeerEffect(id,rank);
 static string journeyBeerGate(int next)=>"Потрібен рівень "+Empire.BeerLevel(next);
 static int bagModule,bagSlot,bagPage; static bool glovePage;
 static bool BagEmpty()=>Player&&Player._activeBag&&Player._activeBag.Count==0;
 static void GlovesPage(){
  Panel(196,76,636,82,1);
  D(210,80,410,24,"РУКАВИЧКИ • "+E.GloveLevel+"/20",18);
  if(B(675,78,143,"‹ Мішок"))glovePage=false;
  D(210,112,600,22,E.GloveLevel==0?"Не придбано • перший рівень відкриває захват":Empire.Grades[E.GloveGrade]+" • "+E.GloveRangeCm()/100f+" м до знахідки",13);
  Panel(196,169,636,147,1);
  D(210,173,600,24,"ПОДВІЙНИЙ ЗАХВАТ",16);
  D(210,200,600,20,E.GloveGrade>=5?"Міфічна: захист серії • пріоритет завдання мішка":E.GloveGrade>=4?"Легендарна: пріоритет категорії завдання мішка":"Ручний збір заряджає один додатковий захват. Не створює предметів.",11,false);
  D(210,224,410,22,"Заряд: "+E.GloveCharge+" / "+E.GloveNeed()+" • виконано "+N(E.GloveExtra),13);
  Bar(211,252,605,9,E.GloveCharge,E.GloveNeed());
  D(210,269,340,24,E.GloveReady()?"Готово: зберіть сміття вручну":"Потрібен заряд і видимий предмет поруч",11,false);
  if(E.GloveLevel>0&&B(585,268,230,E.GloveEnabled?"Захват: увімк.":"Захват: вимк.",E.GloveEnabled)){E.GloveEnabled=!E.GloveEnabled;E.Dirty=true;Flush();}
  Panel(196,326,636,93,1);
  D(210,330,600,24,"РІВЕНЬ • "+E.GloveLevel+"/20",16);
  D(210,357,340,21,E.CanGloveLevel()?"Наступний заряд: "+Empire.GloveNeed(E.GloveLevel+1,E.GloveGrade)+" зборів":"Максимальний рівень",12,false);
  if(E.CanGloveLevel()){int price=Empire.GloveLevelPrice(E.GloveLevel+1);if(B(550,354,265,(E.GloveLevel==0?"Придбати":"Поліпшити")+" • "+N(price)+" $",Cash>=price))Buy(price,()=>E.GloveLevelUp());}
  Panel(196,430,636,150,1);
  D(210,434,600,23,"РІДКІСТЬ • "+Empire.Grades[E.GloveGrade],15);
  if(E.GloveGrade<6){
   int n=E.GloveGrade+1,price=Empire.GloveGradePrice(n);
   D(210,460,600,20,"Далі: "+Empire.Grades[n]+" • "+(n==4?"пріоритет завдань мішка":n==5?"захист серії":n==6?"вибір категорії":"більша дальність, менше зборів до заряду"),12,false);
   D(210,483,600,20,"Рівень "+E.GloveLevel+"/"+Empire.GloveGradeLevel(n)+" • ручний збір "+N(E.GloveManual)+"/"+N(Empire.GloveGradeManual(n)),12,false);
   D(210,506,600,20,"Захвати "+N(E.GloveExtra)+"/"+N(Empire.GloveGradeUses(n))+(n==6?" • гілка Збирача "+(E.BranchMastered(0)?"50/50":"не завершена"):""),12,false);
   if(E.CanGloveGrade()){if(B(550,537,265,"Підвищити • "+N(price)+" $",Cash>=price))Buy(price,()=>E.GloveGradeUp());}
   else D(210,542,600,20,"Умови не виконано • "+N(price)+" $",12,false);
  }else{
   D(210,465,600,24,"Унікальна здібність • Вибірковий захват",14);
   D(210,493,600,20,"Виберіть категорію звичайного сміття; заряд не витрачається без знахідки.",11,false);
   if(B(210,530,605,E.GloveCategory<0?"Категорія: будь-яка →":"Категорія: "+Empire.BagCategoryNames[E.GloveCategory]+" →")){E.GloveCategory=(E.GloveCategory+2)%11-1;E.Dirty=true;Flush();}
  }
 }
 static void BagPage(){
  if(glovePage){GlovesPage();return;}
  Panel(196,76,636,91,1);
  D(210,80,310,24,"МІШОК • "+E.BagGearLevel+"/20",18);
  D(526,80,142,24,Empire.Grades[E.BagGearGrade],13); if(B(675,78,143,"Рукавички →"))glovePage=true;
  D(210,111,300,22,"Бонус: +"+E.BagFlat()+" місць • +"+E.BagCompression()+"% бази",13);
  D(526,111,287,22,"Модулі: "+E.BagModules.Count(i=>i>=0)+"/"+E.BagSlots(),13);
  D(210,137,600,20,BagLabel()+" • база = штатна місткість без бонусів моду",12,false);
  if(B(196,174,312,"Розвиток мішка",bagPage==0))bagPage=0;
  if(B(520,174,312,"Модулі • 12",bagPage==1))bagPage=1;
  if(bagPage==0){
   Panel(196,217,636,146,1);
   D(210,221,600,25,"РІВЕНЬ • "+E.BagGearLevel+"/20",16);
   Bar(211,252,605,10,E.BagGearLevel,20);
   D(210,273,320,24,E.CanBagLevel()?(E.BagGearLevel==19?"Наступний: +15 місць":"Наступний: +5 місць"):"Майстерність: +10 місць включено",13);
   D(210,299,320,22,"Слоти на 5 / 10 / 15 • 20: +10 місць",12,false); D(210,325,600,20,"Кожен рівень додає 5 місць понад покупки гри. Рідкість рівень не скидає.",11,false);
   int price=Empire.BagLevelPrice(E.BagGearLevel+1);
   if(E.CanBagLevel()&&B(540,274,276,"Купити • "+N(price)+" $",Cash>=price))Buy(price,()=>{E.BagLevelUp();});
   Panel(196,375,636,228,1);
   D(210,380,600,24,"РІДКІСТЬ • "+Empire.Grades[E.BagGearGrade],16);
   if(E.BagGearGrade<6){
    int next=E.BagGearGrade+1,goal=Empire.BagGradeGoal(next),cost=Empire.BagGradePrice(next);
    D(210,411,600,23,"Далі: "+Empire.Grades[next]+" • "+new[]{"","+3 місця","+5 місць загалом","+10% бази","+15% бази","+20% бази","+25% бази та +15 місць"}[next],13);
    D(210,438,600,22,"Ручний збір: "+N(Math.Min(goal,E.BagCollected))+" / "+N(goal),13,false);
    Bar(211,467,605,10,E.BagCollected,goal);
    int level=Empire.BagGradeLevel(next),series=Empire.BagGradeSeries(next),ranks=Empire.BagGradeModules(next);
    var goals=Empire.BagCategoryGoals(next);
    string categoryText=string.Join("   •   ",goals.Select(g=>Empire.BagCategoryNames[g.id]+": "+N(Math.Min(g.goal,E.BagCategoryCounts[g.id]))+"/"+N(g.goal)));
    D(210,480,600,20,categoryText,13);
    D(210,503,600,20,"Рівень мішка "+E.BagGearLevel+"/"+level+" • рекорд серії "+E.Best+"/"+series,12,false);
    D(210,524,600,20,(ranks==0?"Модулі не потрібні":"Придбані ранги модулів "+E.BagOwnedRanks()+"/"+ranks)+(next==6?" • дерево "+(E.TreeMastered()?"100/100":"не завершено"):""),12,false);
    if(E.CanBagGrade()){if(B(540,555,276,"Підвищити • "+N(cost)+" $",Cash>=cost))Buy(cost,()=>{E.BagGradeUp();});}
    else D(210,561,600,23,"Умови ще не виконано • ціна "+N(cost)+" $",13,false);
   }else{
    D(210,420,600,26,"Унікальна здібність • Резерв імперії",17);
    D(210,457,600,24,"+15 місць понад інші бонуси. Рідкість не скидається.",13,false);
   }
   return;
  }
  Panel(196,217,636,66,1);
  D(210,220,600,18,"СЛОТИ • заміна лише з порожнім мішком",12);
  for(int i=0;i<3;i++){int id=E.BagModules[i];string s=i>=E.BagSlots()?"Рівень "+(i+1)*5:id<0?"Вільний слот":Empire.BagModuleNames[id];if(B(210+i*204,242,196,s,bagSlot==i))bagSlot=i;}
  Panel(196,291,313,283,1);Panel(519,291,313,283,1);
  int first=bagModule<6?0:6;
  for(int i=0;i<6;i++){int id=first+i;string s=Empire.BagModuleNames[id]+" • "+(Empire.BagModuleAvailable(id)?E.BagModuleRank(id)+"/3":"—");if(B(210,300+i*36,285,s,bagModule==id))bagModule=id;}
  if(B(210,526,139,"‹ 1–6",first==0))bagModule=0;
  if(B(356,526,139,"7–12 ›",first==6))bagModule=6;
  int m=bagModule,rank=E.BagModuleRank(m);
  D(532,296,286,26,Empire.BagModuleNames[m],15);
  if(!Empire.BagModuleAvailable(m)){
   D(532,326,286,24,"ЗАПЛАНОВАНО • не активне",12);
   DetailLines(532,355,286,Empire.BagModuleDescription(m),11);
   D(532,418,286,22,"Потребує: "+Empire.BagModuleDependency[m],12);
   D(532,454,286,24,"Поки не можна придбати.",11,false);
   D(532,478,286,24,"На гру не впливає.",11,false);return;
  }
  int installed=Array.IndexOf(E.BagModules,m);
  string state=installed>=0?"слот "+(installed+1)+" • активний":rank==0?"ще не придбано":"придбано • не активний";
  D(532,325,286,23,"Ранг "+rank+"/3 • "+state,12);
  DetailLines(532,351,286,Empire.BagModuleDescription(m),11);
  if(m==2)D(532,396,286,15,"Межа ущільнення разом із рідкістю: +35%.",10,false);
  D(532,414,286,15,"БОНУСИ ЗА РАНГАМИ",10);
  for(int r=1;r<=3;r++){
   int x=532+(r-1)*95;
   D(x,431,94,15,r+" • "+Empire.BagModuleRankShort(m,r),10,r==rank);
  }
  int modPrice=Empire.BagModulePrice(rank+1);
  if(E.CanBagModule(m)){
   if(B(532,452,286,(rank==0?"Придбати":"Поліпшити")+" • "+N(modPrice)+" $",Cash>=modPrice))Buy(modPrice,()=>{E.BagModuleUp(m);});
  }else D(532,454,286,24,rank==3?"Максимальний ранг": "Відкриється на рівні мішка 5",12,false);
  bool empty=BagEmpty(),slotOpen=bagSlot<E.BagSlots();
  if(E.CanEquipBag(bagSlot,m)&&empty&&B(532,490,286,(E.BagModules[bagSlot]>=0?"Замінити у слоті ":"Встановити у слот ")+(bagSlot+1),true)){E.EquipBag(bagSlot,m);Flush();}
  if(slotOpen&&E.BagModules[bagSlot]>=0&&empty&&B(532,527,286,"Зняти зі слота "+(bagSlot+1))){E.EquipBag(bagSlot,-1);Flush();}
  else if(rank==0)D(532,533,286,23,"Купіть ранг і встановіть модуль.",11,false);
  else if(!slotOpen)D(532,533,286,23,"Оберіть відкритий слот.",11,false);
  else if(!empty)D(532,533,286,23,"Для заміни спорожніть мішок.",11,false);
  else if(installed>=0)D(532,533,286,23,"Однакові модулі не складаються.",11,false);

 }
 
 static int guideTopic,guideModule;
 static readonly string[] guideTopics={"Прогрес","Навички","Пиво","Мішок","Модулі","Баланс","Колекція","Рукавички"};
 static void GuideCard(float x,float y,float w,float h,string title,params string[] lines){
  Panel(x,y,w,h,1);D(x+13,y+5,w-26,23,title,14);
  for(int i=0;i<lines.Length;i++)D(x+13,y+36+i*19,w-26,18,lines[i],11,false);
 }
 static void GuidePage(){
  Panel(196,76,636,52,6);
  D(210,80,600,25,"ДОВІДНИК RECYCLING EMPIRE",17);
  D(210,105,600,18,"Правила, бонуси та приклади активних механік моду.",11,false);
  for(int i=0;i<guideTopics.Length;i++){
   int x=196+(i%4)*160,y=135+(i/4)*36;
   if(B(x,y,156,guideTopics[i],guideTopic==i))guideTopic=i;
  }
  if(guideTopic==4){GuideModules();return;}
  switch(guideTopic){
   case 0:
    GuideCard(196,214,312,171,"ДОСВІД","Ручний збір: 1 XP за предмет.","Серія: 2 XP за кожні 10 зборів.","Серія зростає до 100 предметів.","Навички та пиво підсилюють XP.","Звичайна пауза між зборами: 5 с.");
    GuideCard(520,214,312,171,"РІВНІ ГРАВЦЯ","Початкові рівні: по 100 XP.","Після 5-го потреба зростає на 10 XP.","Верхня межа — 500 XP за рівень.","За рівень: +4 очки навичок.","Кожен 10-й рівень: ще +2 ОН.");
    GuideCard(196,394,312,180,"БОНУСИ ЗА РІВНІ","Кожні 10 рівнів — черговий бонус.","+1 місце, +2% виручки, −0,5% енергії.","Чергуються до рівня 300.","Після цього ростуть лише очки.","Поточний рівень: "+N(E.Progression().Level));
    GuideCard(520,394,312,180,"ВИТРАЧАННЯ ОЧОК","Навички покращуються за ОН.","ОН також можна купувати за гроші.","Ранги повертаються при платному скиданні.","Після 100/100: 10 зайвих ОН за 2 500 $.","Набутий досвід не скидається.");
    break;
   case 1:
    GuideCard(196,214,312,171,"ЗБИРАЧ • 50 РАНГІВ","Мішок: +20 місць (10/10).","Витривалість: −15% витрат.","Ритм: +10 с до серії.","Майстерність: +2 XP за предмет.","Серійний збір: +5 XP за 10 зборів.");
    GuideCard(520,214,312,171,"БІЗНЕСМЕН • 50 РАНГІВ","Вигідна здача: +100% надходжень.","Великі угоди: +20% виплат від 250 $.","Знання карток: +3 XP за картку.","Досвід торгівлі: 2 XP за 500 $.","Цінні знахідки: +5 XP за знахідку.");
    GuideCard(196,394,312,180,"ЯК ВІДКРИТИ РАНГИ","Дві гілки, по 5 навичок.","Кожна має 10 рангів.","Спочатку потрібен попередній вузол.","Далі — рівень гравця та очки навичок.","10-й ранг дає окрему майстерність.");
    GuideCard(520,394,312,180,"ЗАВЕРШЕННЯ ДЕРЕВА","50/50 Збирач: +5 місць у мішку.","50/50 Бізнесмен: +5% виручки.","100/100: +2 с до вікна серії.","Відкриває обмін надлишкових ОН.","Деталі кожного рангу — вкладка «Навички».");
    break;
   case 2:
    GuideCard(196,214,312,171,"ЯК ПРАЦЮЄ ПИВО","Після напою: +20% XP за збір.","Базова тривалість: 25 секунд.","Бонус поширюється на ручні серії.","Повторний напій оновлює дію.","Штатний ефект гри збережений.");
    GuideCard(520,214,312,171,"НАСНАГА","Запас: до "+Empire.BeerChargeMax+" одиниць.","Активне пиво: −1 за секунду.","Ще −1 за кожен ручний збір.","Без бонусу: +2 за ручний збір.","Нуль наснаги вимикає бонус моду.");
    GuideCard(196,394,312,180,"ТРИ ПОЛІПШЕННЯ","Бадьорість: до +50% XP.","Тривалість: до 45 секунд дії.","Ритм: до +5 с до серії.","Ранги: рівні гравця 5/15/30/50/80.","Бонуси оновлюються з наступним напоєм.");
    GuideCard(520,394,312,180,"МАЙСТЕРНІСТЬ ПИВА","Бадьорість 5/5: −4% решти енергії.","Тривалість 5/5: +5 с за виплату від 250 $.","Не вище максимальної тривалості.","Ритм 5/5: +4 с захисту серії, раз за напій.","15/15: ще −2% решти витрат енергії.");
    break;
   case 3:
    GuideCard(196,214,312,171,"РІВНІ МІШКА","Окрема прокачка від 1 до 20.","Кожен наступний рівень: +5 місць.","Рівень 20: додатково +10 місць.","Слоти модулів відкриваються на 5/10/15.","Штатні покупки гри зберігаються.");
    GuideCard(520,214,312,171,"РІДКІСТЬ","Сім класів; ранг мішка не скидається.","Ручний збір: 150 / 500 / 1 200 / 2 800 /","5 500 / 11 000; окремі категорії сміття.","Рівень, серія, придбані ранги модулів.","Унікальна: мішок 20 і дерево 100/100.");
    GuideCard(196,394,312,180,"МІСТКІСТЬ","Штатна місткість + бонуси навичок","+ фіксовані місця мішка та модулів","+ ущільнення від штатної місткості.","Наприклад, база 200, ущільнення 10%:","ще 20 місць — без множення навичок.");
    GuideCard(520,394,312,180,"РІДКІСТЬ І БОНУСИ","Незвичайний: +3 місця.","Рідкісний і вище: +5 місць.","Епічний / легендарний: +10% / +15%.","Міфічний / унікальний: +20% / +25%.","Унікальний додатково дає +15 місць.");
    break;
   case 5:
    GuideCard(196,214,312,171,"ЕНЕРГІЯ","Витривалість: до −15%.","Бонуси за рівні: до −5%.","Решта бонусів множать залишок.","Мінімум 70% штатних витрат.","Штатне відновлення не змінено.");
    GuideCard(520,214,312,171,"ПРИКЛАД ЕНЕРГІЇ","Якщо дія коштує 10 одиниць:","із навичками та рівнями — 8.","З двома модулями — близько 7,5.","З усіма активними бонусами — від 7.","Лямки діють від 75% заповнення.");
    GuideCard(196,394,312,180,"МІСТКІСТЬ","Ущільнення мішка + компресор:","не більш як +35% штатної місткості.","Постійну надбавку не множить.","1 модуль займає 1 слот.","Однакові модулі не складаються.");
    GuideCard(520,394,312,180,"ІНШІ ОБМЕЖЕННЯ","Штатні надходження: до ×2,5.","Досвід торгівлі: до 12 XP за виплату.","Серія: максимум 100 предметів.","Досвід пива діє лише на ручний збір.","Автоматика й фабрика поки вимкнені.");
    break;
   case 7:
    GuideCard(196,214,312,171,"ПОДВІЙНИЙ ЗАХВАТ","Ручний збір заряджає рукавички.","Після заряду наступний збір може","захопити ще один видимий предмет.","Тільки звичайне сміття, не картки.","Заряд витрачається після успіху.");
    GuideCard(520,214,312,171,"РОЗВИТОК","20 рівнів, 7 класів рідкості.","Рівень скорочує потрібний заряд.","Рідкість збільшує дальність.","Модулі рукавичок поки не відкриті.","Увімкнення — у спорядженні.");
    GuideCard(196,394,312,180,"ОБМЕЖЕННЯ","Не створює предметів із повітря.","Не збирає через перешкоди.","Потрібні енергія та місце в мішку.","Додатковий захват не заряджає","наступний захват.");
    GuideCard(520,394,312,180,"УНІКАЛЬНА ЗДІБНІСТЬ","Вибірковий захват за категорією.","Потребує мішка для збору, рівня 20","рукавичок та гілки Збирача 50/50.","Не підвищує шанс випадіння.","Фактичний предмет береться з купи.");
    break;
   case 6:
    GuideCard(196,214,312,171,"КОЛЕКЦІЯ","Відкрийте штатний альбом клавішею J.","Картки мають якість і фольгу.","Ігрові покупки та знахідки збережені.","Мод нараховує XP за штатну видачу.","Відстеження нових знахідок у планшеті.");
    GuideCard(520,214,312,171,"ДОСВІД ЗА КАРТКИ","Повторна знахідка: 4 XP.","Нова картка: 12 XP.","Нова фольга: 9 XP.","Нова якість: 7 XP.","Навички можуть додати більше XP.");
    GuideCard(196,394,312,180,"ОРИГІНАЛ І BLUE","Спільна колекція в Recycling Empire.","Оформлення можна перемикати.","Зберігається власний слот режиму.","Штатні механіки Steam не підміняються.","Завершення колекції — через саму гру.");
    GuideCard(520,394,312,180,"ЩО БУДЕ ДАЛІ","Сканер допомагатиме шукати предмети.","Захисний відсік і кишеня колекціонера","ще не мають активного бонусу.","Фабрика та автоматичні продажі","будуть додані окремими етапами.");
    break;
  }
 }
 static void GuideModules(){
  Panel(196,214,313,360,1);Panel(519,214,313,360,1);
  D(210,219,286,22,"КАТАЛОГ МОДУЛІВ",14);
  int first=guideModule<6?0:6;
  for(int i=0;i<6;i++){
   int id=first+i;
   if(B(210,252+i*38,285,Empire.BagModuleNames[id]+(Empire.BagModuleAvailable(id)?"":" • —"),guideModule==id))guideModule=id;
  }
  if(B(210,489,139,"‹ 1–6",first==0))guideModule=0;
  if(B(356,489,139,"7–12 ›",first==6))guideModule=6;
  DetailLines(210,529,286,"— модуль заплановано,\nале він ще не впливає на гру.",11);
  int m=guideModule;D(532,219,286,23,Empire.BagModuleNames[m],14);
  D(532,248,286,22,Empire.BagModuleAvailable(m)?"Доступно • 3 ранги":"Заплановано • не активне",12);
  DetailLines(532,278,286,Empire.BagModuleDescription(m),11);
  if(Empire.BagModuleAvailable(m)){
   D(532,337,286,22,"ЕФЕКТ ПО РАНГАХ",12);
   for(int r=1;r<=3;r++)D(532,365+(r-1)*25,286,22,r+"-й • "+Empire.BagModuleRankShort(m,r)+" • "+N(Empire.BagModulePrice(r))+" $",12,false);
   DetailLines(532,451,286,"Покупка рангу не встановлює модуль.\nОберіть слот у «Спорядженні».\nЗаміна — лише з порожнім мішком.\nВстановлення безкоштовне.",11);
  }else{
   D(532,343,286,22,"Потребує: "+Empire.BagModuleDependency[m],12);
   DetailLines(532,378,286,"Ефекти та ранги будуть узгоджені\nпісля реалізації відповідної системи.\nКупити або встановити поки не можна.",11);
  }
 }

 static void DrawPage(){
  switch(TabletPagePolicy.Resolve(tab)){
   case 0:Overview();break;
   case 1:SkillsPage();break;
   case 15:BeerPage();break; case 16:GuidePage();break;
   case 2:BagPage();break;
   case 3:
    Line("Етап "+E.AutoStage+"/8  •  "+(E.AutoStage==0?"Ручний збір":bots[E.AutoStage-1]));
    if(E.AutoStage<8)Shop(bots[E.AutoStage],150*(1+E.AutoStage),()=>E.AutoStage++);
    E.Auto=Option("Автозбір",E.Auto);E.Sale=Option("Продаж • потрібен термінал і етап 4",E.Sale);
    E.ShowModels=Option("Показувати дронів • етап 5 і дрон",E.ShowModels);
    if(B(206,338,530,"Пріоритет • "+new[]{"Найближчий предмет","Контракт","Матеріал цеху"}[E.RobotMode])){E.RobotMode=(E.RobotMode+1)%3;E.Dirty=true;}
    ShopAt(395,"Радіус пошуку +1 м",150+E.Expansion*100,()=>E.Expansion++);
    if(E.Richness<33)ShopAt(445,"Багатство сировини +3%",180+E.Richness*120,()=>E.Richness++);
    if(E.Restore<10)ShopAt(495,"Скоротити інтервал збору",200+E.Restore*100,()=>E.Restore++);
    T(206,534,"Збір: "+AutoReason,610,24);
    T(206,558,"Продаж: "+(string.IsNullOrEmpty(SaleReason)?"—":SaleReason),420,24);
    T(500,540,"Політ "+(Flights>0?(int)(FlightFastSum/Flights)+" мс":"—"),160,26);
    T(660,540,"Виплата "+(SaleLastAmount>0?"$"+SaleLastAmount:"—"),150,26);break;
   case 4:
    Line("Цифровий склад    "+E.Used()+" / "+E.Capacity());
    for(int i=0;i<5;i++){int y=145+i*49;T(206,y,Empire.Materials[i]+" ×"+E.Stock[i]+"    /    "+Empire.Products[i]+" ×"+E.Goods[i],425);
     int q=E.Quote(i);if(B(635,y,190,"Продати   $"+q)&&q>0&&Pay(q)){E.Sell(i);Flush();}}
    ShopAt(410,"Новий диск",180+E.Storage*100,()=>E.Storage++);
    row=9;E.AutoTrade=Option("Автопродаж надлишків",E.AutoTrade);break;
   case 5:
    stock=Select(stock,5,Empire.Materials[stock]+"    →    "+Empire.Products[stock]);row=1;
    E.Industry=Option("Виробництво • 3 сировини за 1 виріб",E.Industry);
    Shop("Цех • рів. "+E.Workshop,250+E.Workshop*170,()=>E.Workshop++);
    Shop("Верстати • "+E.Machines,190+E.Machines*150,()=>E.Machines++);
    Shop("Швидкість виробництва +10%",300+E.Tech*150,()=>E.Tech++);
    if(B(206,330,520,"У пріоритеті • "+Empire.Products[E.Focus]+"   /   Вибрати поточний")){E.Focus=stock;E.Dirty=true;}
    if(B(206,380,520,"Запас виробів • "+E.Keep[stock]+"     +5 / скинути")){E.Keep[stock]=(E.Keep[stock]+5)%105;E.Dirty=true;}
    if(B(206,430,520,"Резерв сировини • "+E.Reserve[stock]+"     +5 / скинути")){E.Reserve[stock]=(E.Reserve[stock]+5)%105;E.Dirty=true;}
    if(E.Capacity()-E.Used()>=10)ShopAt(495,"Купити 10 од. сировини",E.Price(stock)*15,()=>E.AddStock(stock,10));break;
   case 6:Cards();break;
   case 7:
    Line("Замовлення • "+Empire.Materials[E.Order]+"   "+E.Progress+" / "+E.Need());
    if(B(206,147,410,"Здати контракт • $"+E.Need()*8+" і 1 ОН")&&E.Progress>=E.Need()&&Pay(E.Need()*8)){E.Claim();Flush();}
    T(206,216,"Схованка • "+E.Found+" / "+E.Goal+" ручних знахідок");
    T(206,260,(E.CacheZone<0?"Схованку ще не знайдено":"Зона схованки "+E.CacheZone)+(Nearby<0?"":"    •    Найближча зона "+Nearby));
    if(E.CacheZone>=0&&E.Found>=E.Goal){
     if(Nearby!=E.CacheZone)T(206,312,"Підійдіть до зони "+E.CacheZone);
     else if(B(206,312,380,"Відкрити схованку в цій зоні")&&E.Open(Nearby))Flush();
    }
    T(206,390,"Особливі купи • "+E.Boss+"    /    До наступної "+Math.Max(0,E.NextElite-E.Picked));
    if((E.BadgesWon&128)!=0)ShopAt(460,"Імперія • ранг "+E.Prestige+"   (+3% до цін)",5000+E.Prestige*1000,()=>E.Prestige++);break;
   case 8:
    Line("Спільні технології для двох видань • слот "+(E.SlotIndex+1));
    for(int i=0;i<7;i++){int y=148+48*i;T(206,y,research[i],410);
     if((E.Research&(1<<i))!=0)T(650,y,"Вивчено");
     else if(E.Queue==i)T(650,y,"Залишилося "+(int)(E.ReadyAt-E.Seconds)+" с");
     else if(E.Queue<0&&B(645,y,175,"Вивчити $350"))Buy(350,()=>{E.Queue=i;E.ReadyAt=E.Seconds+60;});}
    if(B(206,505,545,"Експеримент • 10 пилу за 90 с подвійного видобутку")&&E.Dust>=10){E.Dust-=10;E.EffectEnd=Math.Max(E.EffectEnd,E.Seconds)+90;E.Dirty=true;}break;
   case 9:Trade();break;
   case 10:Map(211,105,395);T(625,145,"Червоний • особлива купа",195);T(625,195,"Синій • картки",195);T(625,245,"Жовтий • схованка",195);T(625,295,"Бузковий • подія",195);T(625,345,"Бірюзовий • дрон",195);T(211,517,"Білий • ви    /    Зелений • зона    /    Золотий • схованка");break;
   case 11:for(int j=0;j<8;j++)Line(((E.BadgesWon&(1<<j))!=0?"[+]   ":"[  ]   ")+Empire.Badges[j]);Line("Нагорода • 1 ОН і 5 пилу. Окремо від Steam.");break;
   case 12:
    widget=Select(widget,8,new[]{"Рівень","Мішок","Дохід","Замовлення","Серія","Роботи","Картки","Мінімапа"}[widget]);
    row=1;E.Widgets[widget]=Option("Видимість",E.Widgets[widget]);
    T(206,170,groupMove?"Переміщується весь HUD":"Переміщується вибраний віджет",400,26);
    if(B(206,200,125,"Ліворуч"))MoveHud(-25,0);
    if(B(340,200,125,"Праворуч"))MoveHud(25,0);
    if(B(475,200,125,"Угору"))MoveHud(0,-20);
    if(B(610,200,125,"Униз"))MoveHud(0,20);
    if(B(206,255,330,"Масштаб HUD   "+E.Scale.ToString("0.0")))E.Scale=E.Scale>=1.48f?.7f:E.Scale+.1f;
    if(B(545,310,300,groupMove?"Режим: один віджет":"Режим: весь HUD",groupMove)){groupMove=!groupMove;E.Dirty=true;}
    if(B(545,255,300,"Скинути весь HUD"))E.ResetHud();
    if(B(206,310,330,"Повернути віджет на місце"))E.ResetWidget(widget);
    T(206,360,"Прив’язати весь HUD до кута:",400,26);
    for(int c=0;c<4;c++)if(B(206+c*158,392,150,Empire.Corners[c]))E.ApplyCorner(c);
    T(206,444,"Віджет: "+widget+" із 8. Праворуч угорі — звичайне положення.",560,26);
    T(206,478,"Скидання всього HUD повертає позиції, видимість і масштаб 1.0.",560,26);
    if(B(206,522,370,E.IllustratedHud?"Стиль HUD: мальований":"Стиль HUD: простий",E.IllustratedHud)){E.IllustratedHud=!E.IllustratedHud;E.Dirty=true;}
    if(E.IllustratedHud&&HudArt.Ready())HudArt.Row(R(633,525,200,26),0,"РІВЕНЬ",(E.Progression().Level)+" • "+E.ActivePoints()+" ОН",HudPresentation.Progress(E.Progression().Current,E.Progression().Required));
    break;
   case 14:
    Line("Зміни розміру застосовуються до нових процедурних куп.");
    Line("Додаткові предмети • +"+(5*E.PileSize)+"%");
    if(E.PileSize<6)Shop("Збільшити об’єм на 5%",200+150*E.PileSize,()=>E.PileSize++);
    if(E.PileSpeed<8)Shop("Швидкість появи • "+E.PileSpeed+"/8",220+130*E.PileSpeed,()=>E.PileSpeed++);
    Line("Очищено особливих куп • "+E.Boss);
    Line(E.EliteRemaining>0?new[]{"Багата","Навчальна","Електронна","Кришталева"}[E.EliteKind]+" • зона "+E.EliteZone+" • залишилося "+E.EliteRemaining:"До особливої купи • "+Math.Max(0,E.NextElite-E.Picked));
    Line("Нагорода • 10 пилу та 40 досвіду");break;
   case 13:
    string[] preset={"Ручний","Колекціонер","Фабрика"};for(int i=0;i<3;i++)if(B(206+204*i,90,195,preset[i]))E.Preset(i);
    T(206,124,"Окремий режим Recycling Empire");
    row=2;E.Hud=Option("Інформація на екрані",E.Hud);E.Luck=Option("Захист від дублікатів",E.Luck);E.Regen=Option("Енергоощадження",E.Regen);E.Auto=Option("Автозбір",E.Auto);E.Sale=Option("Автопродаж мішків",E.Sale);E.Industry=Option("Робота фабрики",E.Industry);break;
  }
 }
 [HideFromIl2Cpp]static void ShopAt(int y,string s,int price,Action a){T(206,y,s,420);if(B(640,y,180,"Купити $"+price))Buy(price,a);}
 static int cardFilter;
 static void Cards(){
  if(!Book||Book._cardsSettings==null){Line("Відкрийте альбом у грі.");return;}
  var all=Catalog.Items(Book); if(all==null||all.Length==0)return;
  string[] filters={"Усі","Бракує","Дублікати","Фольга","Реставрація","Можна створити"};
  for(int i=0;i<filters.Length;i++) if(B(206+(i%3)*206,88+(i/3)*38,196,filters[i],cardFilter==i)) cardFilter=i;
  // build filtered index list
  var ids=new List<int>(all.Length);
  for(int i=0;i<all.Length;i++){
   var e=all[i]; int n=Catalog.OwnedCount(Book,e.Id); bool foil=Catalog.HasFoil(Book,e.Id);
   bool miss=n==0; bool hasDup=n>1; bool restorable=false;
   var list=Book.Cards; if(list!=null) for(int j=0;j<list.Count;j++){var c=list[j]; if(c!=null&&c.Id==e.Id&&c.Count>0&&c.Quality<EQualityType.Ideal&&!e.Special) {restorable=true;break;}}
   bool canCraft=n==0 && !e.Special && !e.Limit;
   if(cardFilter==1 && !miss) continue;
   if(cardFilter==2 && !hasDup) continue;
   if(cardFilter==3 && !foil) continue;
   if(cardFilter==4 && !restorable) continue;
   if(cardFilter==5 && !canCraft) continue;
   ids.Add(i);
  }
  T(206,170,"Показано "+ids.Count+" / "+all.Length+"    •    ціль: "+(E.Target==0?"немає":"#"+E.Target));
  if(ids.Count==0){T(206,210,"За цим фільтром нічого немає."); return;}
  // keep cardIndex in range of filtered list
  int pos=0; for(int i=0;i<ids.Count;i++) if(ids[i]==cardIndex){pos=i;break;}
  pos=Select(pos,ids.Count,"Картка "+(pos+1)+" / "+ids.Count);
  cardIndex=ids[pos];
  var entry=all[cardIndex];
  int owned=Catalog.OwnedCount(Book,entry.Id); bool hasFoil=Catalog.HasFoil(Book,entry.Id); int best=Catalog.BestQuality(Book,entry.Id);
  // image
  if(entry.Icon!=null) GUI.DrawTexture(R(206,210,96,96),entry.Icon,ScaleMode.ScaleToFit);
  int tx=312;
  T(tx,210,(string.IsNullOrEmpty(entry.Name)?("Картка #"+entry.Id):entry.Name));
  T(tx,236,"ID "+entry.Id+"    •    "+(entry.Set>=0&& (int)entry.Set<Catalog.SetNames.Length?Catalog.SetNames[(int)entry.Set]:entry.Set.ToString())+" / "+((int)entry.Rarity<Catalog.RarityNames.Length?Catalog.RarityNames[(int)entry.Rarity]:entry.Rarity.ToString()));
  T(tx,262,"У наявності: "+owned+(hasFoil?"    •    фольга є":"")+(best>=0?"    •    найкраща: "+((best<Catalog.QualityNames.Length)?Catalog.QualityNames[best]:best.ToString()):""));
  T(tx,288,entry.SourceConfirmed?entry.Source:entry.Source);
  int y=320;
  if(B(206,y,295,"Знайти наступну відсутню")){
   for(int i=1;i<=all.Length;i++){int j=(cardIndex+i)%all.Length; if(Catalog.OwnedCount(Book,all[j].Id)==0){cardIndex=j;break;}}
  }
  if(B(511,y,298,E.Target==entry.Id?"Ціль вибрано":"Відстежувати")){int next=E.Target==entry.Id?0:entry.Id; if(next!=E.Target && next!=0) E.MissTarget=0; E.Target=next; E.Dirty=true;}
  y+=48;
  if(entry.Special||entry.Limit){
   T(206,y,entry.Special?"Особлива картка • діють умови гри.":"Набір Limit • умови відкриття не підтверджено.");
   y+=38;
  } else {
   int cost=E.Cost((int)entry.Rarity);
   if(owned==0&&B(206,y,280,"Створити • "+cost+" пилу")){
    var pd=Book._cardsSettings.GetCardData(entry.Id); if(pd!=null) Craft(pd);
   }
   if(B(496,y,298,"Фольга • "+(cost*5)+" пилу")){
    var pd=Book._cardsSettings.GetCardData(entry.Id); if(pd!=null) Craft(pd,true);
   }
   y+=48;
  }
  T(206,y,"Повтори: "+E.Miss+" / "+E.PityAny()+" (нова)   •   ціль: "+E.MissTarget+" / "+E.PityTarget()+"   •   закрийте альбом перед створенням/розбором.");
  y+=38;
  // recycle / restore actions for selected card
  var cardsList=Book.Cards; CardInfo dupStack=null; string blockedReason=null;
  if(cardsList!=null) for(int i=0;i<cardsList.Count;i++){var a=cardsList[i]; if(a!=null&&a.Count>1&&a.Id==entry.Id){var r=BlockReason(a); if(r==null){dupStack=a;break;} if(blockedReason==null) blockedReason=r;}}
  if(dupStack!=null){
   int can=SafeRecycleCount(dupStack); int dust=RecycleDust(dupStack);
   T(206,y,"Дублікати: "+dupStack.Count+" • можна розібрати: "+can+" • залишиться: "+(dupStack.Count-can)+" • +"+dust+" пилу/шт");
   y+=34;
   if(can>0 && B(206,y,220,"Розібрати 1")) Recycle(dupStack,1);
   if(can>1 && B(436,y,260,"Розібрати зайві ("+can+")")) Recycle(dupStack,can);
  }
  else if(blockedReason!=null) T(206,y,blockedReason);
  y+=48;
  if(cardsList!=null) for(int i=0;i<cardsList.Count;i++){var a=cardsList[i]; if(a!=null&&a.Id==entry.Id&&a.Count>0&&a.Quality<EQualityType.Ideal&&!Book.IsSpecialCard(a)){
    int rp=RestoreDustPrice(a); int gs=RestoreGoodsSlot();
    if(B(206,y,240,"Реставрація • "+rp+" пилу")) RestoreCard(a,false);
    if(gs>=0 && B(456,y,240,"За 1 виріб ("+Empire.Products[gs]+")")) RestoreCard(a,true);
    break; }}
  // note
  T(206,560,"Джерело/умова: "+(entry.SourceConfirmed?"підтверджено":"не підтверджено")+".");
 } static Texture2D[] portraits=new Texture2D[3];
 static Texture2D Portrait(int n){
  if(portraits[n])return portraits[n];
  var tex=new Texture2D(16,16);string[] art={
   "......####......","....##aaaa##....","...#aaaaaaaa#...","..#aaaawwaaaa#..","..############..","..#bbbbbbbbbb#..","..#bswwsswwsb#..","..#ss##ss##ss#..","..#ss##ss##ss#..","...#ssssssss#...","....#ssbbss#....","...aa#ssss#aa...","..aaaw####waaa..",".aaaawwaawwaaaa.",".aaaaaaaaaaaaaa.","..############.."};
  var tint=n==0?gold:n==1?green:new Color(.63f,.42f,.79f);
  for(int y=0;y<16;y++)for(int x=0;x<16;x++){char p=art[y][x];tex.SetPixel(x,15-y,p=='#'?dark:p=='a'?tint:p=='w'?new Color(1,1,1):p=='b'?new Color(.36f,.2f,.15f):p=='s'?new Color(.98f,.74f,.49f):new Color(0,0,0,0));}
  tex.Apply();portraits[n]=tex;return tex;
 }
 static void Trade(){
  Line("Репутація "+E.Reputation+"    •    Угод "+E.Sales);
  int who=E.Market%3;GUI.DrawTexture(R(206,142,100,100),Portrait(who));
  T(326,143,new[]{"Міра • торговиця","Тім • колекціонер","Лея • аукціоністка"}[who]);
  T(326,181,"Ринок оновиться через "+(int)(E.NextMarket-E.Seconds)+" с");
  T(326,214,"Ціни на сировину   $"+string.Join("   $",E.Prices));
  int idx=(E.Market*3+1)%5;
  if(E.LastBid!=E.Market+1){
   int price=E.Price(idx)*12;
   if(B(206,270,588,"Партія • 20 од. "+Empire.Materials[idx]+" за $"+price)){
    if(E.Capacity()-E.Used()>=20)Buy(price,()=>{E.AddStock(idx,20);E.LastBid=E.Market+1;E.Reputation++;});
    else E.Note("На складі потрібно 20 вільних місць");
   }
  }else T(206,270,"Пропозицію викуплено");
  if(!Book||Book._cardsSettings==null||Book.Cards==null)return;
  var cards=Book.Cards;CardInfo pick=null;
  for(int j=0;j<cards.Count;j++){var c=cards[j];if(c!=null&&c.Count>1&&!Book.IsSpecialCard(c)&&BlockReason(c)==null){pick=c;break;}}
  if(pick==null){T(206,340,"Немає вільних дублікатів для торгів.");return;}
  var d=Book._cardsSettings.GetCardData(pick.Id);if(!d||d.CardData==null)return;
  var rate=(1+(int)d.CardData.Rarity)*60+Math.Min(150,E.Reputation);
  T(206,330,"Вітрина • "+d.name+"  ×"+pick.Count);
  if(B(206,377,275,"Продати за $"+rate))SellOne(pick,rate);
  if(E.OfferEnd<=0){if(B(490,377,315,"Відкрити аукціон • 30 с")){E.BidId=pick.Id;E.OfferEnd=E.Seconds+30;E.BidAmount=rate*(110+Rand.Next(75))/100;E.Dirty=true;}}
  else if(E.BidId!=pick.Id){E.OfferEnd=0;E.Dirty=true;}
  else if(E.Seconds>=E.OfferEnd){if(B(490,377,315,"Прийняти ставку $"+E.BidAmount))SellOne(pick,E.BidAmount);}
  else T(490,377,"Залишилося "+(int)(E.OfferEnd-E.Seconds)+" с");
  T(206,440,"Торги тривають лише під час гри.");
 }
 [HideFromIl2Cpp]static void SellOne(CardInfo c,int amount){
  if(!Book||Book._isOpen||Events==null||c==null||c.Count<2||Book.IsSpecialCard(c)||Stats==null||!Stats.IsReady)return;
  string blocked=BlockReason(c);if(blocked!=null){E.Note(blocked);return;}
  int prev=Owned(c.Id);
  var op=BeginOp("sale",c.Id,amount,prev,(int)c.Quality);
  if(op==null){E.Note("Збереження недоступне • операцію скасовано");return;}
  var one=new CardInfo{Id=c.Id,Set=c.Set,Quality=c.Quality,Count=1};
  Events.RemoveCard(one);
  if(Owned(c.Id)!=prev-1){E.Note("Продаж не підтверджено");AbortOp(op);return;}
  if(!Pay(amount)){Events.TakeCard(one);AbortOp(op);return;}
  E.Reputation++;E.Sales++;E.OfferEnd=0;E.Note("Продано за $"+amount);EndOp(op);
 }
 static void MoveHud(int dx,int dy){
  if(groupMove)HudLayout.Shift(E.Dock,E.Bottom,E.Left,E.Top,dx,dy,Screen.width,Screen.height,E.Scale);
  else HudLayout.Move(E.Dock,E.Bottom,E.Left,E.Top,widget,dx,dy,Screen.width,Screen.height,E.Scale);
  E.Dirty=true;
 }
 internal static void DrawMapMarker(float x,float y,float size,HudArt.Marker type,bool illustrated,Color fallback){
  if(illustrated)HudArt.Mark(R(x-size/2,y-size/2,size,size),type);
  else Fill(x-size/2,y-size/2,size,size,fallback);
 }
 static void Map(int x,int y,int size,bool illustrated=false){
  if(illustrated)HudArt.Map(R(x,y,size,size));
  else {Fill(x,y,size,size,dark);Fill(x+size/2,y,1,size,light);Fill(x,y+size/2,size,1,light);}
  var pos=Player.transform.position;float f=(size-(illustrated?18:0))/95f;
  float margin=illustrated?13:8;
  foreach(var z in Zones)if(z&&z.IsOpen){
   var q=z.transform.position;float a=x+size/2+Math.Clamp((q.x-pos.x)*f,margin-size/2,size/2-margin),b=y+size/2-Math.Clamp((q.z-pos.z)*f,margin-size/2,size/2-margin);
   var kind=z.Id==E.CacheZone?HudArt.Marker.Cache:z.Id==E.EliteZone?HudArt.Marker.Elite:z.Id==E.HotZone?HudArt.Marker.Event:HudArt.Marker.Zone;
   DrawMapMarker(a,b,illustrated?13:10,kind,illustrated,z.Id==E.CacheZone?gold:z.Id==E.EliteZone?new Color(.98f,.34f,.3f):z.Id==E.HotZone?new Color(.65f,.45f,.96f):green);
   if(E.Level[1]>0&&z._cardPickups!=null){var cards=z._cardPickups;for(int j=0;j<Math.Min(cards.Count,30);j++){var p=cards[j];if(!p||!p.gameObject.activeInHierarchy)continue;var cp=p.transform.position;float px=(cp.x-pos.x)*f,py=(cp.z-pos.z)*f;if(Math.Abs(px)<size/2-margin&&Math.Abs(py)<size/2-margin)DrawMapMarker(x+size/2+px,y+size/2-py,illustrated?8:5,HudArt.Marker.Card,illustrated,new Color(.31f,.75f,1));}}
   if(size>200)T(a+6,b-13,""+z.Id,40);
  }
  Models.MapPoints(x,y,size,f,pos,illustrated);
  DrawMapMarker(x+size/2,y+size/2,illustrated?13:6,HudArt.Marker.Player,illustrated,Color.white);
 }
 static string BagLabel(){
  if(!Player._activeBag)return "Мішок • немає";
  var bag=Player._activeBag;int n=bag.Count;
  if(!bag.HaveSpace)return "Мішок • 100%";
  int cap=Stats!=null?Stats.GetUpgradeValueInt(P.BagLevel):0;
  return cap>n?"Мішок   "+n+" / "+cap+"    "+(n*100/cap)+"%":"Мішок • "+n+" шт.";
 }
 static void EffectsHUD(){
  var p=HudLayout.EffectPlace(Screen.width,Screen.height);
  int sec=(int)Math.Ceiling(E.CoreBeerRemaining());if(sec<=0)return;
  string extra=E.CoreBeerActiveCombo()>0?"Серія +"+E.CoreBeerActiveCombo()+" с":"Ручний збір та серії";
  if(E.BeerTemporaryEnergyFactor()<1)extra+=" • Енергія до −"+Empire.SkillNumber(100*(1-E.BeerTemporaryEnergyFactor()))+"%";
  HudArt.ActiveBuff(new Rect(p.X,p.Y,p.W,p.H),"ПИВО • +"+E.CoreBeerActivePower()+"% XP",sec+" с",extra,E.CoreBeerRemaining()/E.CoreBeerActiveDuration());
 }
 static void HUD(){
  bool illustrated=E.IllustratedHud&&HudArt.Ready();
  int perMin=(int)Math.Min(int.MaxValue,E.RecentIncome());
  string[] rows={"Рівень "+(E.Progression().Level)+"   •   "+E.ActivePoints()+" ОН",BagLabel(),"Склад   $"+perMin+"/хв",Empire.Materials[E.Order]+"   "+E.Progress+"/"+E.Need(),"Серія ×"+E.Combo,"Автоматика   "+(E.Auto?E.AutoStage+"/8":"вимк."),"Повтори   "+E.Miss+"/"+E.Pity()};
  string[] names={"РІВЕНЬ","МІШОК","ДОХІД",Empire.Materials[E.Order].ToUpperInvariant(),"СЕРІЯ","АВТОМАТИКА","ПОВТОРИ"};
  var bag=Player._activeBag;int count=bag?bag.Count:0;
  int cap=Stats!=null?Stats.GetUpgradeValueInt(P.BagLevel):0;
  float fullness=bag?(bag.HaveSpace?HudPresentation.Progress(count,cap):1f):0f;
  string bagValue=!bag?"—":cap>0?count+"/"+cap+" • "+(int)(100*fullness)+"%":count+" шт.";
  string[] values={(E.Progression().Level)+" • "+E.ActivePoints()+" ОН",bagValue,"$"+perMin+"/хв",E.Progress+"/"+E.Need(),"×"+E.Combo,E.Auto?E.AutoStage+"/8":"вимк.",E.Miss+"/"+E.Pity()};
  float[] progress={HudPresentation.Progress(E.Progression().Current,E.Progression().Required),bag?fullness:-1f,-1f,HudPresentation.Progress(E.Progress,E.Need()),-1f,E.Auto?HudPresentation.Progress(E.AutoStage,8):-1f,HudPresentation.Progress(E.Miss,E.Pity())};
  int sw=Screen.width,sh=Screen.height;HudArt.TabletHint(sw,sh);int lw=HudLayout.LogicalWidth(sw,sh,E.Scale),lh=HudLayout.LogicalHeight(sw,sh,E.Scale);
  for(int i=0;i<8;i++)if(ReleasePhase.HudVisible(i)&&E.Widgets[i]){
   int w=HudLayout.BarWidth,h=HudLayout.WidgetHeight(i);
   int compact=ReleasePhase.FoundationOnly&&i==4&&E.Top[i]==HudLayout.TopDefault(i)?HudLayout.TopDefault(2):E.Top[i];int x=HudLayout.X(E.Dock[i],E.Left[i],i,sw,sh,E.Scale),y=HudLayout.Y(E.Bottom[i],compact,i,sw,sh,E.Scale);
   x=Math.Max(0,Math.Min(x,Math.Max(0,lw-w-4)));y=Math.Max(0,Math.Min(y,Math.Max(0,lh-h-18)));
   if(i==7)Map(x,y,156,illustrated);
   else if(illustrated)HudArt.Row(R(x,y,w,h),i,names[i],values[i],progress[i]);
   else {Fill(x,y,w,26,dark);T(x+6,y-2,rows[i],w-10,28);}
  }
 }
}