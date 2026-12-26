using System;
using System.IO;
using BepInEx;
using HarmonyLib;
using Project.Code.Core.Saves;
using Project.Code.Gameplay.UI.Menu;

namespace Expanded;

// The game's enum remains untouched. A selected Recycling Empire session
// uses the licensed native edition's normal gameplay/achievement pipeline,
// but redirects its *own* SaveService object to an isolated generation.
internal static class EmpireMode {
 static SaveService bound;
 static string originalDirectory,originalGlobal;
 static ContentMode originalMode;
 static GlobalSave originalGlobalObject;
 static SessionSave originalSession;
 static EmpireSaves.Generation generation;
 static bool routed,guardsReady,switching,resumeAttempted;
 static string switchDirectory;
 static ContentMode? pendingEdition;
 internal static ContentMode? PendingEdition=>pendingEdition;
 internal static void RequestEdition(ContentMode target){
  if(target==ContentMode.RedEdition)return;
  pendingEdition=Game.Saves&&Game.Saves.Mode==target?null:target;
 }
 internal static string Message="Окремі збереження • спільна колекція";
 internal static string Root=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KotamonExpanded","EmpireNative");
 internal static string Profile(int slot)=>Path.Combine(Paths.ConfigPath,"KotamonExpanded","RecyclingEmpire-"+slot+".json");
 internal static string Style=>generation?.Style??"";
 internal static bool Active=>routed&&!switching&&Owns(bound);
 internal static bool Mounted=>routed;
 internal static bool Owns(SaveService service){
  if(!routed||!service||!bound||service.Pointer!=bound.Pointer||generation==null)return false;
  return string.Equals(service._saveDirectory,generation.Directory,StringComparison.OrdinalIgnoreCase)&&
         string.Equals(service._globalSavePath,EmpireSaves.Global(generation.Directory,generation.Style),StringComparison.OrdinalIgnoreCase)&&
         service.Mode.ToString()==generation.Style;
 }
 internal static void Install(Harmony harmony){
  // If the native service unexpectedly changes its routing, refuse writes
  // from the custom mode rather than fall back to the original slot paths.
  try{
   foreach(string name in new[]{"SaveSession","SaveGlobal","DeleteSlot","NewGame"}){
    var method=AccessTools.DeclaredMethod(typeof(SaveService),name)??throw new MissingMethodException(name);
    harmony.Patch(method,prefix:new HarmonyMethod(typeof(EmpireMode),nameof(GuardWrite)));
   }
   guardsReady=true;
   Mod.Self.Log.LogInfo("Recycling Empire: isolated-mode save guards installed");
  }catch(Exception ex){Mod.Self.Log.LogWarning("Recycling Empire save guards: "+ex);}
 }
 static bool GuardWrite(SaveService __instance){
  if(!routed||Owns(__instance))return true;
  if(switching&&__instance&&bound&&__instance.Pointer==bound.Pointer&&
     __instance.Mode!=ContentMode.RedEdition&&EmpireSaves.Same(__instance._saveDirectory,switchDirectory)&&
     EmpireSaves.Same(__instance._globalSavePath,EmpireSaves.Global(switchDirectory,__instance.Mode.ToString())))return true;
  Mod.Self.Log.LogError("Recycling Empire: blocked native write outside its profile");
  return false;
 }
 static void VerifyPaths(SaveService service,string directory,ContentMode mode){
  string style=mode.ToString();
  for(int i=0;i<2;i++)if(!EmpireSaves.Same(service.ProfilePath(mode,i.ToString()),EmpireSaves.Slot(directory,style,i)))throw new IOException("Шляхи слотів гри не збіглися");
  if(!EmpireSaves.Same(service.ProfilePath(mode,"globalSave"),EmpireSaves.Global(directory,style)))throw new IOException("Шлях глобального збереження не збігся");
 }
 static void Remember(SaveService s){
  bound=s;originalDirectory=s._saveDirectory;originalGlobal=s._globalSavePath;originalMode=s.Mode;
  originalGlobalObject=s.globalSave;originalSession=s.sessionSave;
  VerifyPaths(s,originalDirectory,originalMode);
  if(!EmpireSaves.Same(originalGlobal,EmpireSaves.Global(originalDirectory,originalMode.ToString())))throw new IOException("Невідомий шлях оригінального збереження");
  if(EmpireSaves.Same(originalDirectory,Root))throw new IOException("Оригінальний каталог уже змінено");
 }
 static void Restore(MenuView menu){
  if(bound){
   // Keep the edition actually selected through the game's native API.
   // Restore only the ordinary path, never force its backing mode field.
   bool same=bound.Mode==originalMode;
   bound._saveDirectory=originalDirectory;
   bound._globalSavePath=same?originalGlobal:EmpireSaves.Global(originalDirectory,bound.Mode.ToString());
   bound._slotDates?.Clear();
   if(same){bound.globalSave=originalGlobalObject;bound.sessionSave=originalSession;}
   else {
    VerifyPaths(bound,originalDirectory,bound.Mode);
    bound.globalSave=new GlobalSave();bound.sessionSave=new SessionSave();
    bound.LoadGlobal();bound.LoadLatest();
   }
  }
  routed=false;switching=false;switchDirectory=null;pendingEdition=null;
  bound=null;generation=null;originalGlobalObject=null;originalSession=null;Game.ClearMenuProfile();
  if(menu)try{menu.RefreshEdition();}catch(Exception ex){Mod.Self.Log.LogWarning("Mode UI refresh: "+ex.Message);}
 }
 // Selection takes place only in the visible main-menu DLC selector, after
 // normal gameplay has saved and destroyed its scene. No live mode mutation,
 // no direct changes to artwork registries or Steam achievement APIs.
 internal static bool CanSwitch(MenuView menu,ContentMode target){
  if(!Active||!menu||!menu._store||!menu.Saves||Game.Player||target==ContentMode.RedEdition)return false;
  if(menu.Saves.Pointer!=bound.Pointer)return false;
  if(menu.Saves.Mode==target)return true;
  var state=menu._store.State(target);
  return (state==EditionState.Enable||state==EditionState.Active)&&
   (target!=ContentMode.BlueEdition||!menu._store.NeedsBlueConfirmation);
 }
 internal static void ApplyPending(MenuView menu){
  if(!pendingEdition.HasValue||!Active||switching||Game.Player)return;
  var target=pendingEdition.Value;pendingEdition=null;SwitchEdition(menu,target);
 }
 internal static bool SwitchEdition(MenuView menu,ContentMode target,int? exactSlot=null){
  if(switching||!Active||Game.Player)return false;
  pendingEdition=null;
  if(!CanSwitch(menu,target)){Message="Видання недоступне. Підтвердь DLC у штатному меню після виходу з режиму.";return false;}
  var service=bound;if(service.Mode==target){Message="Видання вже активне: "+target;return !exactSlot.HasValue;}
  var old=generation;var oldMode=service.Mode;
  if(exactSlot.HasValue&&(!QuickSwitchPolicy.ValidSlot(exactSlot.Value)||!File.Exists(EmpireSaves.Slot(old.Directory,old.Style,exactSlot.Value))))return false;
  EmpireSaves.Generation staged=null;
  try{
   Game.Flush();
   if(!service.SaveGlobal())throw new IOException("Не вдалося зберегти прогрес перед перемиканням");
   staged=EmpireSaves.Prepare(Root,target.ToString());
   if(EmpireSaves.Same(staged.Directory,old.Directory))throw new IOException("Не створено окрему копію");
   // The staged generation contains both source and target native paths.
   // The unmodified SelectEdition performs the full artwork/edition change.
   switching=true;switchDirectory=staged.Directory;
   service._saveDirectory=staged.Directory;VerifyPaths(service,staged.Directory,oldMode);VerifyPaths(service,staged.Directory,target);
   service._globalSavePath=EmpireSaves.Global(staged.Directory,old.Style);
   service._slotDates?.Clear();
   Game.ClearMenuProfile();
   if(!service.SelectEdition(target,false)||service.Mode!=target)throw new IOException("Гра відхилила зміну видання");
   if(!EmpireSaves.Same(service._saveDirectory,staged.Directory)||
      !EmpireSaves.Same(service._globalSavePath,EmpireSaves.Global(staged.Directory,staged.Style)))
    throw new IOException("Гра змінила шлях збережень");
   generation=staged;
   if(!Owns(service))throw new IOException("Не підтверджено відокремлені слоти");
   service._slotDates?.Clear();
   service.globalSave=new GlobalSave();service.sessionSave=new SessionSave();
   service.LoadGlobal();if(exactSlot.HasValue)LoadExact(service,exactSlot.Value);else service.LoadLatest();
   if(!Owns(service)||service.Mode!=target)throw new IOException("Не підтверджено завантажений слот нового видання");
   EmpireSaves.Commit(Root,staged);
   switching=false;switchDirectory=null;
   Message="Активне "+(target==ContentMode.BlueEdition?"Blue":"Original")+" • повне DLC • спільні картки";
   Mod.Self.Log.LogInfo("Recycling Empire: native DLC switched "+oldMode+" -> "+target+" in "+staged.Directory);
   try{menu._store.Refresh();menu.RefreshEdition();}catch(Exception e){Mod.Self.Log.LogWarning("Edition UI refresh: "+e.Message);}
   return true;
  }catch(Exception ex){
   Mod.Self.Log.LogError("Recycling Empire native edition switch: "+ex);
   try{
    // Roll back native artwork as well as files using the same legitimate API.
    if(staged!=null&&service.Mode!=oldMode){
     if(!service.SelectEdition(oldMode,false)||service.Mode!=oldMode)throw new IOException("Не вдалося повернути нативне видання");
    }
    generation=old;
    if(service.Mode!=oldMode)throw new IOException("Нативний режим не відновлено");
    service._saveDirectory=old.Directory;service._globalSavePath=EmpireSaves.Global(old.Directory,old.Style);
    service._slotDates?.Clear();service.globalSave=new GlobalSave();service.sessionSave=new SessionSave();
    switching=false;switchDirectory=null;
    if(!Owns(service))throw new IOException("Старий шлях не підтверджено");
    service.LoadGlobal();if(exactSlot.HasValue)LoadExact(service,exactSlot.Value);else service.LoadLatest();
    Message="Перемикання скасовано. Попереднє збереження відновлено.";
    menu.RefreshEdition();
   }catch(Exception rollback){
    // Fail closed rather than saving outside the validated private profile.
    switching=false;switchDirectory=null;generation=old;
    Message="Перемикання зупинено. Перезапусти гру; попередня копія збережена.";
    Mod.Self.Log.LogError("Edition rollback: "+rollback);
   }
   return false;
  }
 }
 internal static void LoadExact(SaveService service,int slot){
  if(!QuickSwitchPolicy.ValidSlot(slot)||!service.TryReadSlot(slot,out var saved)||saved==null)
   throw new IOException("Потрібний слот не читається");
  service.Load(slot);
  if(service.globalSave==null||service.globalSave.SaveActive!=slot||service.SessionSave==null)
   throw new IOException("Гра не підтвердила потрібний слот");
  if(!service.SaveGlobal())throw new IOException("Не вдалося підтвердити активний слот");
 }
 static void PersistPreference(bool enabled){
  try{EmpireSaves.SavePreference(Root,enabled);}
  catch(Exception ex){Message="Не вдалося зберегти вибір режиму";Mod.Self.Log.LogError("Mode preference: "+ex);}
 }
 // On a new process, mount private saves as soon as the actual native menu
 // and its save service are initialized. Never do this inside gameplay.
 internal static void TryResume(MenuView menu){
  if(resumeAttempted||routed||!guardsReady||Game.Player||!menu||!menu.gameObject.activeInHierarchy||!menu._store||!menu.Saves)return;
  var s=menu.Saves;
  if(s.globalSave==null||string.IsNullOrEmpty(s._saveDirectory)||string.IsNullOrEmpty(s._globalSavePath))return;
  resumeAttempted=true;
  try{
   if(!EmpireSaves.ResumePreference(Root,File.Exists(Profile(0))||File.Exists(Profile(1))))return;
   if(s.Mode==ContentMode.RedEdition){Message="Виберіть Original або Blue, щоб відновити режим";return;}
   Enter(menu);
   Mod.Self.Log.LogInfo("Recycling Empire startup resume: "+(Active?"mounted":"not mounted"));
  }catch(Exception ex){Message="Не вдалося відновити режим. Увімкніть його вручну.";Mod.Self.Log.LogWarning("Mode resume: "+ex);}
 }
 internal static void Toggle(MenuView menu){
  resumeAttempted=true;
  if(routed){Exit(menu);return;}
  Enter(menu);
 }
 internal static void Enter(MenuView menu){
  if(routed)return;
  if(!guardsReady){Message="Захист збережень недоступний";return;}
  if(!menu||!menu.Saves||Game.Player){Message="Відкрийте головне меню";return;}
  var s=menu.Saves;
  if(s.Mode==ContentMode.RedEdition){Message="Виберіть Original або Blue";return;}
  try{
   Remember(s);
   generation=EmpireSaves.Prepare(Root,s.Mode.ToString());
   // Verify the game's own native path resolver for both slots before any
   // native load or write. No original save is ever copied over or edited.
   s._saveDirectory=generation.Directory;
   VerifyPaths(s,generation.Directory,s.Mode);
   s._globalSavePath=EmpireSaves.Global(generation.Directory,generation.Style);
   routed=true;
   if(!Owns(s))throw new IOException("Не вдалося ізолювати збереження");
   s._slotDates?.Clear();
   s.globalSave=new GlobalSave();
   s.sessionSave=new SessionSave();
   s.LoadGlobal();
   if(!Owns(s))throw new IOException("Гра змінила шлях збереження");
   bool loaded=s.LoadLatest();
   if(!Owns(s))throw new IOException("Гра змінила шлях під час завантаження");
   EmpireSaves.Commit(Root,generation);
   menu.RefreshEdition();
   Message="АКТИВНО • "+generation.Style+" • окремі слоти";
   PersistPreference(true);
   Mod.Self.Log.LogInfo("Recycling Empire mode routed: "+generation.Style+", loaded="+loaded+", dir="+generation.Directory+", slots verified");
  }catch(Exception ex){
   Mod.Self.Log.LogError("Recycling Empire mode entry: "+ex);
   Message="Режим не запущено: "+ex.Message;
   try{Restore(menu);}catch(Exception restore){Mod.Self.Log.LogError("Recycling Empire mode restore: "+restore);}
  }
 }
 internal static void Exit(MenuView menu){
  if(!routed)return;
  if(Game.Player){Message="Спочатку поверніться в головне меню";return;}
  try{
   if(Active){Game.Flush();bound.SaveGlobal();}
   Restore(menu);
   Message="Прогрес збережено • виберіть оформлення та увійдіть знову";
   PersistPreference(false);
   Mod.Self.Log.LogInfo("Recycling Empire mode exited; native directory restored");
  }catch(Exception ex){Message="Помилка виходу: "+ex.Message;Mod.Self.Log.LogError(ex);}
 }
 internal static void Import(MenuView menu,int source,int target,bool merge){
  if(routed){Message="Вийдіть із режиму перед імпортом";return;}
  if(!menu||!menu.Saves||Game.Player){Message="Відкрийте головне меню";return;}
  var s=menu.Saves;
  if(s.Mode==ContentMode.RedEdition){Message="Виберіть Original або Blue";return;}
  try{
   ContentMode src=source<2?ContentMode.Original:ContentMode.BlueEdition;
   ContentMode other=src==ContentMode.Original?ContentMode.BlueEdition:ContentMode.Original;
   int slot=source%2;
   VerifyPaths(s,s._saveDirectory,src);VerifyPaths(s,s._saveDirectory,other);
   string sourcePath=s.ProfilePath(src,slot.ToString());
   string secondary=s.ProfilePath(other,slot.ToString());
   if(!merge||!File.Exists(secondary))secondary=null;
   var targetGeneration=EmpireSaves.Prepare(Root,s.Mode.ToString());
   EmpireSaves.Commit(Root,targetGeneration);
   string oldProfile=Path.Combine(Paths.ConfigPath,"KotamonExpanded",src+"-"+slot+".json");
   EmpireSaves.Import(sourcePath,secondary,oldProfile,s.ProfilePath(src,"globalSave"),targetGeneration,target,Profile(target));

   Message="Імпорт у слот "+(target+1)+(secondary!=null?" • обидві колекції":" • збереження скопійовано");
   Mod.Self.Log.LogInfo("Recycling Empire import: "+src+"-"+slot+" -> "+target+", merge="+(secondary!=null));
  }catch(Exception ex){Message="Імпорт скасовано: "+ex.Message;Mod.Self.Log.LogWarning("Recycling Empire import: "+ex);}
 }
}