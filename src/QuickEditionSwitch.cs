using System;
using System.IO;
using Project.Code.Core.Player.Controllers;
using Project.Code.Core.Saves;
using Project.Code.Gameplay.Controllers;
using Project.Code.Gameplay.UI.Menu;
using UnityEngine;
using U=UnityEngine.Object;

namespace Expanded;

// Only use the native scene lifecycle. The menu is an internal transition,
// never a requirement to click Continue or choose a slot.
internal static class QuickEditionSwitch {
 enum Step { Idle, CloseBook, SaveAndLeave, WaitMenu, Resume, WaitWorld }
 static Step phase;
 static ContentMode target,source;
 static int slot;
 static float deadline, noticeUntil;
 static string message;
 static bool noticeSuccess;
 static IntPtr player;
 internal static bool Busy=>phase!=Step.Idle;
 internal static ContentMode? Target=>Busy?target:(ContentMode?)null;
 static void Move(Step next,float seconds,string text){
  phase=next;deadline=Time.realtimeSinceStartup+seconds;message=text;
  Mod.Self.Log.LogInfo("Quick DLC: "+next+"; "+source+" -> "+target+"; slot="+slot);
 }
 static void Finish(string text,bool success){
  message=text;noticeSuccess=success;noticeUntil=Time.realtimeSinceStartup+9;phase=Step.Idle;
  if(success)Mod.Self.Log.LogInfo("Quick DLC completed: "+target+" slot="+slot);
  else Mod.Self.Log.LogWarning("Quick DLC stopped: "+text);
 }
 static bool BoundSlot()=>Game.Player&&Game.Saves&&EmpireMode.Owns(Game.Saves)&&
  Game.Saves.globalSave!=null&&QuickSwitchPolicy.SameSlot(slot,Game.E.SlotIndex,Game.Saves.globalSave.SaveActive)&&
  EmpireSaves.Same(Game.PathName,EmpireMode.Profile(slot));
 internal static void Request(ContentMode edition){
  if(Busy||!EmpireMode.Active||!Game.Player||!Game.Book||!Game.Saves||Game.Saves.Mode==edition||edition==ContentMode.RedEdition)return;
  slot=Game.E.SlotIndex;source=Game.Saves.Mode;target=edition;player=Game.Player.Pointer;
  try{
   if(!BoundSlot()||!Game.CanSwitchSafely||Tablet.Open||Game.Book.IsCardPreviewActive){
    Finish("Спочатку заверши поточну дію та закрий перегляд картки.",false);return;
   }
   Move(Step.CloseBook,15,"Закриваємо журнал…");
  }catch(Exception ex){Finish("Не вдалося підготувати перемикання.",false);Mod.Self.Log.LogWarning(ex);}
 }
 internal static void Tick(){
  if(!Busy)return;
  try{
   if(Time.realtimeSinceStartup>deadline){Finish("Перемикання зупинено: час очікування вичерпано. Прогрес не скинуто.",false);return;}
   switch(phase){
    case Step.CloseBook:
     if(!BoundSlot()||Game.Player.Pointer!=player||!Game.Book){Finish("Поточний слот змінився.",false);return;}
     Move(Step.SaveAndLeave,20,"Зберігаємо поточний слот…");
     if(Game.Book._isOpen&&!Game.Book._isClosing)_=Game.Book.CloseBookAsync();
     break;
    case Step.SaveAndLeave:
     if(!BoundSlot()||Game.Player.Pointer!=player||Game.Saves.Mode!=source){Finish("Поточний слот змінився.",false);return;}
     if(Game.Book&&(Game.Book._isOpen||Game.Book._isClosing||Game.Book.IsCardPreviewActive))return;
     if(!Game.CanSwitchSafely)return;
     var ui=U.FindObjectOfType<PlayerUIController>();if(!ui)return;
     var save=Game.Saves;
     var slotToken=QuickSwitchPolicy.NativeSlotToken(slot);
     var path=save.ProfilePath(source,slotToken);
     if(!EmpireSaves.Same(path,EmpireSaves.Slot(save._saveDirectory,source.ToString(),slot)))throw new IOException("Невірний шлях слота");
     if(!Game.SaveNow())throw new IOException("Профіль моду не збережено");
     var oldWrite=File.Exists(path)?File.GetLastWriteTimeUtc(path):DateTime.MinValue;
     // SaveSession resolves the native path itself (including BlueEdition-).
     // Only pass the validated logical slot token, never the resolved path.
     Mod.Self.Log.LogInfo("Quick DLC: native SaveSession token="+slotToken+"; mode="+source);
     save.SaveSession(slotToken);
     if(!File.Exists(path)||new FileInfo(path).Length==0||File.GetLastWriteTimeUtc(path)==oldWrite||
        !save.TryReadSlot(slot,out var checkedSave)||checkedSave==null||!save.SaveGlobal())
      throw new IOException("Штатне збереження не підтверджено");
     Mod.Self.Log.LogInfo("Quick DLC: native session and global save verified; slot="+slot);
     Move(Step.WaitMenu,90,"Змінюємо видання DLC…");
     _=ui.LoadMenu();
     break;
    case Step.WaitMenu:
     if(Game.Player)return;
     var controller=U.FindObjectOfType<MainMenuController>();
     if(!controller||!controller.gameObject.activeInHierarchy||controller._startingGame||!controller._menuView)return;
     var menu=controller._menuView;
     if(!menu.gameObject.activeInHierarchy||!menu.Saves||!menu._store)return;
     if(menu.Saves.Mode!=source||!EmpireMode.CanSwitch(menu,target)){Finish("Видання недоступне. Потрібне штатне підтвердження DLC.",false);return;}
     if(!EmpireMode.SwitchEdition(menu,target,slot)){Finish(EmpireMode.Message,false);return;}
     Move(Step.Resume,30,"Завантажуємо слот "+(slot+1)+"…");
     break;
    case Step.Resume:
     var main=U.FindObjectOfType<MainMenuController>();
     if(!main||!main._menuView||main._startingGame)return;
     var view=main._menuView;
     if(!view.Saves||!EmpireMode.Owns(view.Saves)||view.Saves.Mode!=target||
         view.Saves.globalSave==null||view.Saves.globalSave.SaveActive!=slot)
       throw new IOException("Цільовий слот не підтверджено");
     if(!view._continueButton||!view._continueButton.gameObject.activeInHierarchy||!view._continueButton.interactable)return;
     Move(Step.WaitWorld,120,"Відновлюємо гру…");
     // MenuView's Continue can select the newest save. The controller's
     // continuation instead loads the already selected session.
     main.HandleContinuePressed();
     break;
    case Step.WaitWorld:
     if(Game.Player&&BoundSlot()&&Game.Saves.Mode==target)
      Finish("Активне "+(target==ContentMode.BlueEdition?"Blue":"Original")+" • слот "+(slot+1),true);
     break;
   }
  }catch(Exception ex){
   Mod.Self.Log.LogError("Quick DLC failed at "+phase+": "+ex);
   string detail=phase==Step.SaveAndLeave?"Не вдалося підтвердити збереження. Видання не змінено.":phase==Step.WaitMenu?"Не вдалося змінити видання в меню.":phase==Step.Resume||phase==Step.WaitWorld?"Не вдалося автоматично завантажити слот.": "Не вдалося перемкнути DLC.";
   Finish(detail,false);
  }
 }
 internal static bool Draw(){
  if(!Busy&&Time.realtimeSinceStartup>=noticeUntil)return false;
  var layout=NoticeLayout.Place(Screen.width,Screen.height,Busy);
  if(layout.W<=0||layout.H<=0)return Busy;
  var rect=new Rect(layout.X,layout.Y,layout.W,layout.H);
  var kind=Busy?HudArt.NoticeKind.Working:noticeSuccess?HudArt.NoticeKind.Success:HudArt.NoticeKind.Warning;
  string title=Busy?"ПЕРЕМИКАННЯ DLC • "+(target==ContentMode.BlueEdition?"BLUE":"ORIGINAL"):
   noticeSuccess?"ВИДАННЯ ЗМІНЕНО":"ПЕРЕМИКАННЯ ЗУПИНЕНО";
  HudArt.Notice(rect,kind,title,message,(int)phase);
  return Busy;
 }
}