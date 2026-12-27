using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Threading.Tasks;

// Recycling Empire manager 0.3.43.
// Installs, toggles, updates, rolls back, backs up, restores and removes the
// BepInEx loader and the mod plugin. Builds a local diagnostics report and
// checks only a configured public GitHub release channel. All destructive actions run only on a closed game.
internal class Manager : Form {
 internal const string ManagerVersion = "0.3.43";
 internal const string ModVersion = "0.6.8";
 // Hashes of the game build the embedded mod 0.6.8 was compiled for.
 internal const string GameAsmHash = "3EFDA9253C7C0A7CD746B8514C689F4490732550210B487F373B696BB8B97274";
 internal const string MetaHash = "A506185C0818B509BDB95751B69B46A41B8CB38C8363F229752F398EA7CA68EA";
 // Hook targets the plugin resolves at startup; used as an early warning when
 // the interop assembly is present. The plugin still verifies them at runtime.
 internal static readonly string[] HookSymbols = {
  "OnBehaviourStart","OnBehaviourDestroy","HandleCommonMovedToBag","RestoreCollection","ApplySlot","SaveSession","NewGame",
  "TrashCollected","OpenCardBox","CardBoxOpened","TakeCard","GetWeightedCard","SumParameter","GetUpgradeValueInt","get_ItemCount","GetSpawnBatchSize","CalculateDuration"
 };

 static string home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KotamonExpanded");
 static string saves = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData\\LocalLow\\KotaMota Games\\Kotamon");
 static string game = "";
 static string plugin = "BepInEx\\plugins\\KotamonExpanded.dll";
 static string marker = "BepInEx\\Expanded.install";
 static string data = "BepInEx\\config\\KotamonExpanded";
 static string[] components = { "winhttp.dll", "doorstop_config.ini", ".doorstop_version", "dotnet", "BepInEx" };

 Label status,version,pathLabel;
 readonly ToolTip paths=new ToolTip();
 readonly List<ComicButton> actionButtons=new List<ComicButton>();
 ComicButton launchButton,installButton,updateModButton,toggleButton;
 Color StatusColor(bool enabled)=>enabled?Color.FromArgb(21,106,75):LauncherTheme.Ink;
 static string Root(string name) => Path.Combine(game, name);
 static string Hash(string path) {
  using(var sha = SHA256.Create()) using(var stream = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
 }
 static string HashBytes(byte[] data) {
  using(var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "");
 }
 static string ShortHash(string hash) => hash.Length <= 12 ? hash : hash.Substring(0, 12) + "…";
 static byte[] ResourceBytes(string name) {
  using(var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)) {
   if(stream == null) throw new Exception("У збірці менеджера немає ресурсу " + name + ".");
   using(var ms = new MemoryStream()) { stream.CopyTo(ms); return ms.ToArray(); }
  }
 }
 static string ResourceHash(string name) => HashBytes(ResourceBytes(name));

 static byte[] Ascii(string text) => Encoding.ASCII.GetBytes(text);
 static bool ContainsBytes(byte[] haystack, byte[] needle) {
  int last = haystack.Length - needle.Length;
  for(int i = 0; i <= last; i++) {
   if(haystack[i] != needle[0]) continue;
   int j = 1; while(j < needle.Length && haystack[i + j] == needle[j]) j++;
   if(j == needle.Length) return true;
  }
  return false;
 }

 // ---- Compatibility ----
 static string InteropProblem() {
  string interop = Root("BepInEx\\interop\\Project.dll");
  if(!File.Exists(interop)) return null; // BepInEx creates it on the first launch
  byte[] bytes = File.ReadAllBytes(interop);
  var missing = HookSymbols.Where(s => !ContainsBytes(bytes, Ascii(s))).ToArray();
  if(missing.Length == 0) return null;
  return "В interop-збірці Project.dll не знайдено методів хуків: " + string.Join(", ", missing) + ". Мод може не підключитися.";
 }
 static string GameProblem() {
  if(string.IsNullOrEmpty(game)) return "Виберіть папку гри.";
  if(!File.Exists(Root("Kotamon.exe"))) return "Kotamon.exe не знайдено у вибраній папці. Виберіть папку Kotamon.";
  if(!File.Exists(Root("GameAssembly.dll"))) return "GameAssembly.dll не знайдено в папці гри.";
  string asm = Hash(Root("GameAssembly.dll"));
  if(asm != GameAsmHash) return "Версія гри змінилася: GameAssembly.dll " + ShortHash(asm) + ". Потрібна збірка моду для нової версії гри.";
  string metaPath = Root("Kotamon_Data\\il2cpp_data\\Metadata\\global-metadata.dat");
  if(!File.Exists(metaPath)) return "global-metadata.dat не знайдено в папці гри.";
  string meta = Hash(metaPath);
  if(meta != MetaHash) return "Версія гри змінилася: global-metadata.dat " + ShortHash(meta) + ". Потрібна збірка моду для нової версії гри.";
  return InteropProblem();
 }
 static void Check() {
  string problem = GameProblem();
  if(problem != null) throw new Exception(problem);
 }
 static string CompatibilityReport() {
  var sb = new StringBuilder();
  sb.AppendLine("Менеджер: " + ManagerVersion + "   •   вбудований мод: " + ModVersion);
  sb.AppendLine("Папка гри: " + (string.IsNullOrEmpty(game) ? "(не вибрано)" : game));
  string problem = GameProblem();
  if(problem == null) sb.AppendLine("Сумісність: версія гри підтримується — хеші GameAssembly.dll і global-metadata.dat збігаються, методи хуків в interop знайдено.");
  else sb.AppendLine("Перевірку не пройдено: " + problem);
  sb.AppendLine("Встановлення: " + InstallStateText());
  return sb.ToString();
 }

 // ---- Versions ----
 static string DetectVersion(string file) {
  try {
   byte[] bytes = File.ReadAllBytes(file);
   string ascii = Encoding.ASCII.GetString(bytes);
   var m = Regex.Match(ascii, @"0\.\d+\.\d+");
   return m.Success ? m.Value : "?";
  } catch { return "?"; }
 }
 static string InstalledFile() {
  if(File.Exists(Root(plugin))) return Root(plugin);
  if(File.Exists(Root(plugin + ".off"))) return Root(plugin + ".off");
  return null;
 }
 static string InstallStateText() {
  if(string.IsNullOrEmpty(game) || !File.Exists(Root(marker))) return "не встановлено";
  bool on = File.Exists(Root(plugin));
  string file = InstalledFile();
  string text = on ? "увімкнено" : "вимкнено";
  if(file != null) {
   string det = DetectVersion(file);
   text += ", плагін " + det + (Hash(file) == ResourceHash("mod") ? " (збігається з вбудованою " + ModVersion + ")" : " (відрізняється від вбудованої " + ModVersion + ")");
  } else text += ", файл плагіна не знайдено";
  return text;
 }

 // ---- Files ----
 static string NewDir(string group) {
  string dir = Path.Combine(home, group, DateTime.Now.ToString("yyyyMMdd-HHmmss-fffffff"));
  Directory.CreateDirectory(dir);
  return dir;
 }
 static void CopyFiles(string from, string to) {
  if(!Directory.Exists(from)) return;
  Directory.CreateDirectory(to);
  foreach(string file in Directory.GetFiles(from)) {
   if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)continue;
   File.Copy(file, Path.Combine(to, Path.GetFileName(file)), true);
  }
  foreach(string dir in Directory.GetDirectories(from)) {
   if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)continue;
   CopyFiles(dir,Path.Combine(to,Path.GetFileName(dir)));
  }
 }
 static string Backup() {
  string dir = NewDir("Backups");
  CopyFiles(saves, Path.Combine(dir, "Game"));
  CopyFiles(Root(data), Path.Combine(dir, "Mod"));
  CopyFiles(Path.Combine(home, "EmpireNative"), Path.Combine(dir, "EmpireNative"));
  string file = InstalledFile();
  if(file != null) {
   string pd = Path.Combine(dir, "Plugin"); Directory.CreateDirectory(pd);
   File.Copy(file, Path.Combine(pd, "KotamonExpanded.dll"), true);
  }
  return dir;
 }
 static void Extract(string dir) {
  using(var zip = new ZipArchive(new MemoryStream(UpdateClient.LoaderBytes(Path.Combine(home,"LoaderCache"))), ZipArchiveMode.Read)) {
   foreach(var entry in zip.Entries) {
    if(entry.FullName == "changelog.txt") continue;
    string full = Path.GetFullPath(Path.Combine(dir, entry.FullName));
    if(!full.StartsWith(Path.GetFullPath(dir) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new Exception("Некоректний шлях в архіві завантажувача.");
    Directory.CreateDirectory(Path.GetDirectoryName(full));
    if(entry.Name != "") entry.ExtractToFile(full);
   }
  }
  Directory.CreateDirectory(Path.Combine(dir, "BepInEx\\plugins"));
  Directory.CreateDirectory(Path.Combine(dir, "BepInEx\\config"));
  File.WriteAllText(Path.Combine(dir, "BepInEx\\config\\BepInEx.cfg"), "[IL2CPP]\r\nUnityBaseLibrariesSource = \r\n[Logging.Console]\r\nEnabled = false\r\n");
  File.WriteAllBytes(Path.Combine(dir, plugin), ResourceBytes("mod"));
  File.WriteAllText(Path.Combine(dir, marker), ModVersion);
 }
 static void MovePart(string a, string b) {
  if(Directory.Exists(a)) Directory.Move(a, b);
  else if(File.Exists(a)) File.Move(a, b);
 }
 static void Transfer(string src, string dst) {
  var moved = new List<string>();
  try {
   foreach(string name in components) {
    string from = Path.Combine(src, name);
    if(File.Exists(from) || Directory.Exists(from)) { MovePart(from, Path.Combine(dst, name)); moved.Add(name); }
   }
  } catch {
   moved.Reverse();
   foreach(string name in moved) { try { MovePart(Path.Combine(dst, name), Path.Combine(src, name)); } catch { } }
   throw;
  }
 }

 // ---- Install / update / rollback / toggle / uninstall ----
 static void Install() {
  Check();
  foreach(string name in components) if(File.Exists(Root(name)) || Directory.Exists(Root(name))) throw new Exception("Знайдено файли завантажувача. Перезапис скасовано: " + name);
  Backup();
  string staging = Root("RE-" + Guid.NewGuid().ToString("N").Substring(0,8));
  Directory.CreateDirectory(staging);
  try {
   Extract(staging);
   CopyFiles(Path.Combine(home, "Profiles"), Path.Combine(staging, data));
   Transfer(staging, game);
  } finally { try { if(Directory.Exists(staging)) Directory.Delete(staging, true); } catch { } }
 }
 static void Require() {
  if(!File.Exists(Root(marker))) throw new Exception("Мод ще не встановлено цим менеджером.");
 }
 static string UpdateMod(byte[] payload=null,string desired=null) {
  Require();
  bool disabled = !File.Exists(Root(plugin));
  string target = disabled ? Root(plugin + ".off") : Root(plugin);
  if(!File.Exists(target)) throw new Exception("Файл плагіна не знайдено. Перевстановіть мод.");
  desired=desired??ModVersion;payload=payload??ResourceBytes("mod");
  string actual=DetectVersion(target);if(UpdateClient.VersionAtLeast(actual,desired)&&actual!=desired)throw new Exception("Встановлений мод новіший. Використайте штатний відкат, якщо потрібно.");
  if(OlderSkillSchema(desired,12)&&HasSkillProfiles(12))throw new Exception("Несумісний профіль v12."); if(OlderSkillSchema(desired,11)&&HasSkillProfiles(11))throw new Exception("Несумісний профіль v11."); if(OlderSkillSchema(desired,10)&&HasSkillProfiles(10))throw new Exception("Несумісний профіль v10.");
  string expected = HashBytes(payload);
  if(Hash(target) == expected) {
   File.WriteAllText(Root(marker), desired);
   return "Вже встановлено версію моду " + desired + (disabled ? " (мод вимкнено)." : ".");
  }
  string updateBackup=Backup();
  string tmp = target + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
  File.WriteAllBytes(tmp, payload);
  if(Hash(tmp) != expected) { try { File.Delete(tmp); } catch { } throw new Exception("Помилка перевірки файла плагіна."); }
  string bak = target + ".bak";
  if(File.Exists(bak)) File.Delete(bak);
  File.Replace(tmp, target, bak);
  if(Hash(target) != expected) throw new Exception("Помилка оновлення: контрольна сума не збіглася.");
  File.WriteAllText(Root(marker), desired);
  return "Мод оновлено до " + desired + ". Попередню збірку збережено (" + Path.GetFileName(bak) + "). Резервна копія: "+updateBackup+"." + (disabled ? " Мод залишається вимкненим." : "") + " Запустіть гру через Steam.";
 }
 static bool HasSkillProfiles(int minimum){
  string dir=Root(data);
  if(!Directory.Exists(dir))return false;
  foreach(string file in Directory.GetFiles(dir,"*.json",SearchOption.TopDirectoryOnly)){
   if(!Regex.IsMatch(Path.GetFileName(file),@"^(RecyclingEmpire|Original|BlueEdition)-[01]\.json$",RegexOptions.IgnoreCase))continue;
   string json=File.ReadAllText(file,Encoding.UTF8);
   var match=Regex.Match(json,@"""Version""\s*:\s*(\d+)");
   if(match.Success&&int.TryParse(match.Groups[1].Value,out int v)&&v>=minimum)return true;
  }
  return false;
 }
 static bool OlderSkillSchema(string version,int schema=3)=>!Version.TryParse(version,out var v)||v<(schema>=12?new Version(0,6,7):schema>=11?new Version(0,6,0):new Version(0,5,schema>=10?26:schema>=9?23:schema>=8?22:schema>=7?19:schema>=6?18:schema>=5?17:schema>=4?14:13));
 static string RollbackMod() {
  Require();
  bool disabled = !File.Exists(Root(plugin));
  string target = disabled ? Root(plugin + ".off") : Root(plugin);
  string bak = target + ".bak";
  if(!File.Exists(bak)) throw new Exception("Немає попередньої збірки для відкату (" + Path.GetFileName(bak) + ").");
  string oldVersion=DetectVersion(bak);
  if((OlderSkillSchema(oldVersion,12)&&HasSkillProfiles(12))||(OlderSkillSchema(oldVersion,11)&&HasSkillProfiles(11))||(OlderSkillSchema(oldVersion,10)&&HasSkillProfiles(10))||(OlderSkillSchema(oldVersion,9)&&HasSkillProfiles(9))||(OlderSkillSchema(oldVersion,8)&&HasSkillProfiles(8))||(OlderSkillSchema(oldVersion,7)&&HasSkillProfiles(7))||(OlderSkillSchema(oldVersion,6)&&HasSkillProfiles(6))||(OlderSkillSchema(oldVersion,5)&&HasSkillProfiles(5))||(OlderSkillSchema(oldVersion,4)&&HasSkillProfiles(4))||(OlderSkillSchema(oldVersion)&&HasSkillProfiles(3)))throw new Exception("Профіль навичок несумісний зі старою DLL. Спочатку виберіть резервну копію, створену до відповідного оновлення, або не відкочуйте версію.");
  string swap = target + ".swap";
  if(File.Exists(swap)) File.Delete(swap);
  // Swap the active plugin and its saved previous build; the backup keeps the
  // build we are leaving, so the rollback itself can be undone the same way.
  File.Replace(bak, target, swap);
  File.Move(swap, bak);
  File.WriteAllText(Root(marker), DetectVersion(target));
  return "Виконано відкат плагіна до попередньої збірки (" + DetectVersion(target) + "). Збірку " + DetectVersion(bak) + " збережено для повторного оновлення.";
 }
 static void Toggle() {
  Require();
  string file = Root(plugin);
  if(File.Exists(file)) { File.Move(file, file + ".off"); return; }
  if(!File.Exists(file + ".off")) throw new Exception("Файл плагіна не знайдено. Перевстановіть мод.");
  Check();
  File.Move(file + ".off", file);
 }
 static void Uninstall() {
  Require();
  string plugins = Root("BepInEx\\plugins");
  if(Directory.Exists(plugins)) {
   var others = Directory.GetFiles(plugins, "*", SearchOption.AllDirectories).Where(f => !Path.GetFileName(f).StartsWith("KotamonExpanded.dll", StringComparison.OrdinalIgnoreCase)).ToArray();
   if(others.Length > 0) throw new Exception("Виявлено інші плагіни (" + Path.GetFileName(others[0]) + "). Скористайтеся вимкненням моду.");
  }
  Backup();
  CopyFiles(Root(data), Path.Combine(home, "Profiles"));
  string removed = Root("Expanded-removed-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
  Directory.CreateDirectory(removed);
  Transfer(game, removed);
 }
 static void RestoreFrom(string selected) {
  string baseDir = Path.Combine(home, "Backups") + Path.DirectorySeparatorChar;
  string full = Path.GetFullPath(selected);
  if(!full.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase) || (!Directory.Exists(Path.Combine(full, "Game")) && !Directory.Exists(Path.Combine(full, "Mod")))) throw new Exception("Виберіть резервну копію менеджера.");
  Backup();
  CopyFiles(Path.Combine(full, "Game"), saves);
  CopyFiles(Path.Combine(full, "EmpireNative"), Path.Combine(home, "EmpireNative"));
  CopyFiles(Path.Combine(full, "Mod"), File.Exists(Root(marker)) ? Root(data) : Path.Combine(home, "Profiles"));
  string backed = Path.Combine(full, "Plugin", "KotamonExpanded.dll");
  if(File.Exists(backed) && File.Exists(Root(marker))) {
   string target = File.Exists(Root(plugin)) ? Root(plugin) : Root(plugin + ".off");
   File.Copy(backed, target, true);
   File.WriteAllText(Root(marker), DetectVersion(target));
  }
 }
 static void Restore() {
  using(var dialog = new FolderBrowserDialog()) {
   dialog.Description = "Виберіть папку з датою резервної копії";
   dialog.SelectedPath = Path.Combine(home, "Backups");
   if(dialog.ShowDialog() != DialogResult.OK) return;
   if(LocalizedDialogs.Show("Відновити файли з вибраної копії? Поточні файли буде збережено окремо.", "Відновлення", MessageBoxButtons.YesNo) == DialogResult.Yes) RestoreFrom(dialog.SelectedPath);
  }
 }

 // ---- Diagnostics (QA-01) ----
 static Dictionary<string, string> ParseDiag(string file) {
  var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
  try {
   foreach(string line in File.ReadAllLines(file, Encoding.UTF8)) {
    int eq = line.IndexOf('=');
    if(eq > 0) map[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
   }
  } catch { }
  return map;
 }
 static string D(Dictionary<string, string> m, string key, string fallback = "—") => m.TryGetValue(key, out var v) && v.Length > 0 ? v : fallback;
 static string I(Dictionary<string, string> m, string key) => m.TryGetValue(key, out var v) && int.TryParse(v, out var n) ? n.ToString() : "—";
 static string ProfileSummary(string file) {
  string name = Path.GetFileNameWithoutExtension(file);
  string edition = name.StartsWith("Original", StringComparison.OrdinalIgnoreCase) ? "Original" : "BlueEdition";
  int slot = 0; int.TryParse(name.Substring(name.LastIndexOf('-') + 1), out slot);
  string text = "";
  try { text = File.ReadAllText(file, Encoding.UTF8); } catch { }
  var ver = Regex.Match(text, "\"Version\"\\s*:\\s*(\\d+)");
  var started = Regex.Match(text, "\"Started\"\\s*:\\s*(true|false)");
  return name + " • слот " + (slot + 1) + " • " + edition + " • профіль v" + (ver.Success ? ver.Groups[1].Value : "?") + " • запущено: " + (started.Success && started.Groups[1].Value == "true" ? "так" : "ні");
 }
 static string BuildDiagnostics(out string reportPath) {
  var sb = new StringBuilder();
  sb.AppendLine("Recycling Empire — локальна діагностика");
  sb.AppendLine("Менеджер: " + ManagerVersion + "   •   вбудований мод: " + ModVersion);
  sb.AppendLine("Гра: " + (string.IsNullOrEmpty(game) ? "(не вибрано)" : game));
  string problem = string.IsNullOrEmpty(game) ? "папку гри не вибрано" : GameProblem();
  sb.AppendLine("Сумісність: " + (problem == null ? "версія гри підтримується" : problem));
  sb.AppendLine("Встановлення: " + InstallStateText());
  sb.AppendLine("Дата звіту: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
  sb.AppendLine("Звіт створюється локально й нікуди не надсилається.");
  sb.AppendLine();
  string dir = string.IsNullOrEmpty(game) ? null : Root(data);
  string[] diags = dir != null && Directory.Exists(dir) ? Directory.GetFiles(dir, "*.diag.txt") : new string[0];
  Array.Sort(diags, StringComparer.OrdinalIgnoreCase);
  if(diags.Length == 0) sb.AppendLine("Профілів із телеметрією ще немає: запустіть гру з модом і відкрийте збереження.");
  foreach(string file in diags) {
   var m = ParseDiag(file);
   sb.AppendLine("Профіль " + D(m, "profile", Path.GetFileNameWithoutExtension(file)) + "   •   слот " + I(m, "slot") + "   •   " + D(m, "edition") + "   •   мод " + D(m, "version") + "   •   профіль v" + I(m, "profileVersion") + "   •   запущено: " + (D(m, "started") == "true" ? "так" : "ні"));
   sb.AppendLine("   Автоматика: " + (D(m, "auto") == "on" ? "увімк." : "вимк.") + ", етап " + I(m, "autoStage") + ", продаж мішків: " + (D(m, "sale") == "on" ? "увімк." : "вимк."));
   string stop = D(m, "autoReason", "");
   string sale = D(m, "saleReason", "");
   sb.AppendLine("   Причина зупинки автоматики: " + (stop.Length > 0 ? stop : "—") + (sale.Length > 0 && sale != stop ? "   •   продаж: " + sale : ""));
   string avg = I(m, "flightAvgMs"), raw = I(m, "flightRawAvgMs");
   sb.AppendLine("   Політ: " + (avg == "—" ? "немає вимірів" : avg + " мс (без пришвидшення " + raw + " мс, вимірів " + I(m, "flightCount") + ")"));
   string amount = I(m, "saleLastAmount");
   sb.AppendLine("   Продаж: " + (amount == "—" || amount == "0" ? "виплат ще немає" : "$" + amount + " (запуск " + I(m, "saleLastDelayMs") + " мс, до виплати " + I(m, "saleLastPayMs") + " мс, переліт " + I(m, "saleLastFlightMs") + " мс)") + ", виплат враховано: " + I(m, "saleCount") + ", тайм-аутів: " + I(m, "saleTimeouts"));
   sb.AppendLine("   Збереження: " + D(m, "lastSave") + "   •   помилка збереження: " + D(m, "saveError", "ні"));
   sb.AppendLine("   Остання помилка: " + D(m, "lastError", "ні"));
   sb.AppendLine("   Журнал операцій: " + I(m, "journal") + ", очікують звірки: " + I(m, "pendingOps") + ", звірено: " + I(m, "reconciled") + "   •   хуків: " + D(m, "hooks") + "   •   оновлено: " + D(m, "time"));
   sb.AppendLine();
  }
  // Profiles without telemetry still tell which slot and format version exist.
  if(dir != null && Directory.Exists(dir)) {
   bool header = false;
   foreach(string file in Directory.GetFiles(dir, "*.json").OrderBy(f => f, StringComparer.OrdinalIgnoreCase)) {
    string name = Path.GetFileName(file);
    if(name == "diagnostics.json" || name.StartsWith("Original-") == false && name.StartsWith("BlueEdition-") == false) continue;
    if(File.Exists(Path.ChangeExtension(file, ".diag.txt"))) continue;
    if(!header) { sb.AppendLine("Профілі без телеметрії (мод ще не запускався з цією збіркою):"); header = true; }
    sb.AppendLine("   " + ProfileSummary(file));
   }
  }
  string log = string.IsNullOrEmpty(game) ? null : Root("BepInEx\\LogOutput.log");
  if(log != null && File.Exists(log)) {
   var tail = new Queue<string>();
   try {
    foreach(string line in File.ReadLines(log)) {
     if((line.IndexOf("Recycling Empire", StringComparison.OrdinalIgnoreCase) >= 0 || line.IndexOf("Kotamon Expanded", StringComparison.OrdinalIgnoreCase) >= 0) || line.IndexOf("Expanded disabled", StringComparison.OrdinalIgnoreCase) >= 0) {
      tail.Enqueue(line.Trim()); if(tail.Count > 10) tail.Dequeue();
     }
    }
   } catch { }
   if(tail.Count > 0) {
    sb.AppendLine("Записи моду в LogOutput.log:");
    foreach(string line in tail) sb.AppendLine("   " + line);
   }
  }
  string body = sb.ToString();
  reportPath = WriteReport("diagnostics", body);
  return body;
 }
 static string WriteReport(string prefix, string body) {
  string dir = Path.Combine(home, "Reports");
  Directory.CreateDirectory(dir);
  string path = Path.Combine(dir, prefix + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt");
  File.WriteAllText(path, body, new UTF8Encoding(false));
  return path;
 }
 static void DiagnosticsDialog() {
  string reportPath;
  string body = BuildDiagnostics(out reportPath);
  using(var form = new ReportForm("Recycling Empire • Діагностика " + ManagerVersion, body, "Збережено локально: " + reportPath)) form.ShowDialog();
 }

 const string SteamLaunch="steam://run/4294490";
 static string ReleaseChannel(){
  string local=Path.Combine(home,"release-channel.txt");
  string beside=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"release-channel.txt");
  return UpdateClient.Channel(File.Exists(local)?File.ReadAllText(local):File.Exists(beside)?File.ReadAllText(beside):"CpPrice11/Recycling-Empire");
 }
 Label updateStatus;
 Button updateButton;
 bool checking;
 async Task CheckRelease(bool manual){
  if(checking)return;
  checking=true;if(updateButton!=null)updateButton.Enabled=false;
  try{
   var repo=ReleaseChannel();
   if(repo==""){updateStatus.Text=UiLocale.Tr("Канал GitHub не налаштовано.");return;}
   updateStatus.Text=UiLocale.Tr("Перевіряємо версії GitHub…");
   var channel=await Task.Run(()=>UpdateClient.CheckChannel(repo));
   if(IsDisposed)return;
   string file=string.IsNullOrEmpty(game)?null:InstalledFile();
   string installed=file==null?ModVersion:DetectVersion(file);
   bool managerNew=UpdateClient.IsNewer(channel.Manager,ManagerVersion);
   bool modNew=UpdateClient.IsNewer(channel.Mod,installed)||installed=="?";
   updateStatus.Text=UiLocale.Tr("Лаунчер "+channel.Manager.Version+" • мод "+channel.Mod.Version+(managerNew||modNew?" • є оновлення":" • актуально"));
   if(managerNew&&LocalizedDialogs.Show(this,"Лаунчер "+ManagerVersion+" → "+channel.Manager.Version+". Завантажити та запустити нову версію? Мод і сейви не зміняться.","Оновлення лаунчера",MessageBoxButtons.YesNo,MessageBoxIcon.Information)==DialogResult.Yes){
    string path=await Task.Run(()=>UpdateClient.Download(repo,channel.Manager,Path.Combine(home,"Updates")));
    if(IsDisposed)return;
    if(!UpdateClient.ValidFile(path,channel.Manager))throw new IOException("Файл лаунчера змінився.");
    Directory.CreateDirectory(home);File.WriteAllText(Path.Combine(home,"release-channel.txt"),repo,new UTF8Encoding(false));
    Process.Start(new ProcessStartInfo(path){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(path)});
    Close();return;
   }
   if(!modNew)return;
   if(string.IsNullOrEmpty(game)||!File.Exists(Root(marker))||file==null){updateStatus.Text=UiLocale.Tr("Мод "+channel.Mod.Version+" доступний після встановлення.");return;}
   if(Process.GetProcessesByName("Kotamon").Length>0){updateStatus.Text=UiLocale.Tr("Мод "+channel.Mod.Version+" доступний • закрийте гру.");return;}
   if(LocalizedDialogs.Show(this,"Мод "+installed+" → "+channel.Mod.Version+". Завантажити тільки DLL і оновити з резервною копією? Лаунчер не зміниться.","Оновлення моду",MessageBoxButtons.YesNo,MessageBoxIcon.Information)!=DialogResult.Yes)return;
   Check();
   string downloaded=await Task.Run(()=>UpdateClient.Download(repo,channel.Mod,Path.Combine(home,"Updates")));
   if(IsDisposed)return;
   if(Process.GetProcessesByName("Kotamon").Length>0)throw new IOException("Закрийте гру перед оновленням.");
   if(!UpdateClient.ValidFile(downloaded,channel.Mod)||DetectVersion(downloaded)!=channel.Mod.Version.ToString())throw new IOException("Версія або SHA-256 DLL не збіглася.");
   string result=UpdateMod(File.ReadAllBytes(downloaded),channel.Mod.Version.ToString());
   UpdateStatus();updateStatus.Text=UiLocale.Tr("Мод "+channel.Mod.Version+" оновлено, лаунчер "+ManagerVersion);
   LocalizedDialogs.Show(this,result,"Оновлення моду");
  }catch(Exception ex){if(!IsDisposed){updateStatus.Text=UiLocale.Tr("Не вдалося перевірити або завантажити оновлення.");if(manual)LocalizedDialogs.Show(this,ex.Message,"Оновлення GitHub");}}
  finally{checking=false;if(!IsDisposed&&updateButton!=null)updateButton.Enabled=true;}
 }

 // ---- UI ----
 void UpdateStatus() {
  version.Text=UiLocale.Tr("Менеджер "+ManagerVersion+"  •  вбудований мод "+ModVersion);
  bool selected=!string.IsNullOrEmpty(game);
  bool installed=selected&&File.Exists(Root(marker)), enabled=installed&&File.Exists(Root(plugin));
  string file=selected?InstalledFile():null;
  bool upToDate=file!=null&&(Hash(file)==ResourceHash("mod")||UpdateClient.VersionAtLeast(DetectVersion(file),ModVersion)&&DetectVersion(file)!=ModVersion);
  status.Text=UiLocale.Tr(!selected?"Папку гри не вибрано":!installed?"Мод не встановлено":file==null?"Плагін не знайдено":(enabled?"Увімкнено":"Вимкнено")+" • "+DetectVersion(file)+(upToDate?" • не старіший за вбудований":" • доступне вбудоване оновлення"));
  status.ForeColor=StatusColor(enabled);
  pathLabel.Text=selected?game:UiLocale.Tr("Виберіть папку з Kotamon.exe");
  paths.SetToolTip(pathLabel,selected?game:"Шлях до гри");
  installButton.Enabled=selected&&!installed;
  updateModButton.Enabled=selected&&installed&&!upToDate;
  toggleButton.Enabled=selected&&file!=null;
  toggleButton.Text=UiLocale.Tr(enabled?"Вимкнути мод":"Увімкнути мод");toggleButton.AccessibleName=toggleButton.Text;
 }
 ComicPanel Section(int x,int y,int w,int h,string title,Color fill){
  var p=new ComicPanel(fill){Location=new Point(x,y),Size=new Size(w,h)};
  Controls.Add(p);
  if(title!="")p.Controls.Add(LauncherTheme.TextAt(title,13,7,w-26,25,10.5f,true));
  return p;
 }
 ComicButton Add(ComicPanel parent,string name,int x,int y,int w,int h,Action action,Color fill,bool needGame=true,bool requireClosed=true,float size=10f){
  var button=new ComicButton(name,fill,size){Location=new Point(x,y),Size=new Size(w,h)};
  button.Click+=delegate{
   try{
    if(needGame&&string.IsNullOrEmpty(game))throw new Exception("Виберіть папку Kotamon.");
    if(requireClosed&&Process.GetProcessesByName("Kotamon").Length>0)throw new Exception("Закрийте гру.");
    action();UpdateStatus();
   }catch(Exception ex){try{UpdateStatus();}catch{}LocalizedDialogs.Show(this,ex.Message,"Recycling Empire "+ManagerVersion);}
  };
  parent.Controls.Add(button);actionButtons.Add(button);return button;
 }
 Manager(bool preview=false) {
  Text=UiLocale.Tr("Recycling Empire • Менеджер "+ManagerVersion);AutoScaleMode=AutoScaleMode.Dpi;
  AutoScaleDimensions=new SizeF(96,96);ClientSize=new Size(760,644);
  Font=new Font("Segoe UI",10f);BackColor=LauncherTheme.Background;
  StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
  DoubleBuffered=true;
  var blue=LauncherTheme.Blue;var paper=LauncherTheme.Paper;var green=LauncherTheme.Green;
  var header=Section(14,12,732,80,"",blue);
  using(var iconStream=Assembly.GetExecutingAssembly().GetManifestResourceStream("brandIcon")){
   if(iconStream!=null)Icon=new Icon(iconStream,48,48);
  }
  using(var logoStream=Assembly.GetExecutingAssembly().GetManifestResourceStream("brandLogo")){
   if(logoStream!=null)using(var source=new Bitmap(logoStream)){
    header.Controls.Add(new PictureBox{Image=new Bitmap(source),Location=new Point(14,9),Size=new Size(62,62),SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.Transparent});
   }
  }
  header.Controls.Add(LauncherTheme.TextAt("Recycling Empire",88,7,455,36,22f,true));
  version=LauncherTheme.TextAt("",90,46,455,24,10f);
  header.Controls.Add(version);
  var localeBox=new ComboBox{Location=new Point(548,25),Size=new Size(170,32),DropDownStyle=ComboBoxStyle.DropDownList,Font=new Font("Segoe UI",10f)};
  var localeCodes=new[]{"auto","uk","ru","en"};
  localeBox.Items.AddRange(new object[]{UiLocale.Tr("Автоматично (система)"),"Українська","Русский","English"});
  localeBox.SelectedIndex=Array.IndexOf(localeCodes,preview?"auto":LanguageChoice());
  localeBox.AccessibleName=UiLocale.Tr("Мова лаунчера");
  if(!preview)localeBox.SelectedIndexChanged+=delegate{
   try{Directory.CreateDirectory(home);File.WriteAllText(LanguageFile,localeCodes[localeBox.SelectedIndex]);Application.Restart();}
   catch(Exception ex){LocalizedDialogs.Show(this,ex.Message);}
  };
  header.Controls.Add(localeBox);

  var start=Section(14,102,732,119,"",paper);
  start.Controls.Add(LauncherTheme.TextAt("СТАН МОДУ",14,6,420,21,10f,true));
  status=LauncherTheme.TextAt("",14,28,425,28,12f,true);start.Controls.Add(status);
  pathLabel=LauncherTheme.TextAt("",14,57,425,20,9.2f);start.Controls.Add(pathLabel);
  launchButton=Add(start,"Запустити гру\nу Steam",451,14,266,88,delegate{
   if(Process.GetProcessesByName("Kotamon").Length>0){LocalizedDialogs.Show(this,"Гра вже запущена.");return;}
   Process.Start(new ProcessStartInfo(SteamLaunch){UseShellExecute=true});
  },green,false,false,16f);
  Add(start,"Вибрати папку гри",13,80,210,31,delegate{
   using(var dialog=new FolderBrowserDialog()){
    dialog.Description=UiLocale.Tr("Виберіть папку з Kotamon.exe");
    if(dialog.ShowDialog()==DialogResult.OK&&File.Exists(Path.Combine(dialog.SelectedPath,"Kotamon.exe")))game=dialog.SelectedPath;
   }
  },blue,false,false,9.4f);

  var mods=Section(14,231,358,156,"КЕРУВАННЯ МОДОМ",paper);
  installButton=Add(mods,"Встановити з резервною копією",12,34,334,36,delegate{Install();LocalizedDialogs.Show(this,"Мод "+ModVersion+" встановлено. Запустіть гру через Steam.");},green);
  updateModButton=Add(mods,"Оновити мод до "+ModVersion,12,73,334,36,delegate{LocalizedDialogs.Show(this,UpdateMod(),"Оновлення моду");},blue);
  toggleButton=Add(mods,"Увімкнути / вимкнути",12,112,334,36,Toggle,blue);

  var backups=Section(388,231,358,156,"РЕЗЕРВНІ КОПІЇ",paper);
  Add(backups,"Створити резервну копію",12,34,334,36,delegate{LocalizedDialogs.Show(this,"Збережено: "+Backup(),"Резервна копія");},blue);
  Add(backups,"Відновити файли",12,73,334,36,Restore,blue);
  Add(backups,"Папка резервних копій",12,112,334,36,delegate{
   string dir=Path.Combine(home,"Backups");Directory.CreateDirectory(dir);Process.Start("explorer.exe","\""+dir+"\"");
  },blue,false,false);

  var checks=Section(14,397,358,161,"СУМІСНІСТЬ ТА ОНОВЛЕННЯ",paper);
  Add(checks,"Сумісність",12,34,161,36,delegate{LocalizedDialogs.Show(this,CompatibilityReport(),"Сумісність");},blue,true,false);
  Add(checks,"Діагностика",181,34,165,36,DiagnosticsDialog,blue,true,false);
  updateButton=new ComicButton("Перевірити оновлення GitHub",blue){Location=new Point(12,73),Size=new Size(334,36)};
  updateButton.Click+=async delegate{await CheckRelease(true);};checks.Controls.Add(updateButton);
  updateStatus=LauncherTheme.TextAt("Канал GitHub: CpPrice11/Recycling-Empire",14,113,330,37,9.4f);
  updateStatus.ForeColor=Color.FromArgb(21,106,75);checks.Controls.Add(updateStatus);

  var service=Section(388,397,358,161,"ОБСЛУГОВУВАННЯ",paper);
  Add(service,"Відкотити версію моду",12,34,334,36,delegate{
   if(LocalizedDialogs.Show(this,"Повернути попередню збірку плагіна? Поточну буде збережено для повторного оновлення.","Відкат",MessageBoxButtons.YesNo)==DialogResult.Yes)LocalizedDialogs.Show(this,RollbackMod(),"Відкат");
  },LauncherTheme.Warning);
  Add(service,"Видалити з архівуванням",12,73,334,36,delegate{
   if(LocalizedDialogs.Show(this,"Видалити завантажувач і плагін? Профілі моду та збереження залишаться в архіві.","Видалення",MessageBoxButtons.YesNo)==DialogResult.Yes){Uninstall();LocalizedDialogs.Show(this,"Мод видалено. Архів міститься в папці гри (Expanded-removed-…).");}
  },LauncherTheme.Coral);
  service.Controls.Add(LauncherTheme.TextAt("Профілі та збереження залишаються в архіві.",14,114,330,34,9.2f));

  var footer=Section(14,569,732,63,"",blue);
  footer.Controls.Add(LauncherTheme.TextAt("Перед оновленням, встановленням чи відкатом закрийте гру й дочекайтеся синхронізації Steam.",13,7,706,27,9.4f,true));
  footer.Controls.Add(LauncherTheme.TextAt("T — планшет у грі. Steam-досягнення штатні. Діагностика лише локальна.",13,34,706,21,9.3f));
  UpdateStatus();
  if(!preview)Shown+=async delegate{await CheckRelease(false);};
 }
 void VerifyLayout(List<string> log){
  Expect(actionButtons.Count==12,"launcher 12 action buttons wired",log);
  Expect(launchButton.Height>installButton.Height&&launchButton.Parent.Top<installButton.Parent.Top,"launcher primary action prominent",log);
  Expect(Icon!=null&&Icon.Width>=32,"custom launcher window icon",log);
  bool fits=true;foreach(Control card in Controls){
   if(!ClientRectangle.Contains(card.Bounds))fits=false;
   foreach(Control child in card.Controls)if(!card.ClientRectangle.Contains(child.Bounds))fits=false;
   var children=card.Controls.Cast<Control>().ToArray();
   for(int i=0;i<children.Length;i++)for(int j=i+1;j<children.Length;j++) if(children[i].Bounds.IntersectsWith(children[j].Bounds))fits=false;
  }
  Expect(fits,"launcher controls fit without overlap",log);
  Expect(!installButton.Enabled&&!updateModButton.Enabled&&toggleButton.Enabled,"current installed state controls",log);
  // Move the test form offscreen so WinForms paints real child HWNDs without showing the launcher to the user.
  ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;Location=new Point(-20000,-20000);Show();Application.DoEvents();
  using(var canvas=new Bitmap(Width,Height)){
   DrawToBitmap(canvas,new Rectangle(Point.Empty,Size));canvas.Save(Path.Combine(Environment.CurrentDirectory,"launcher-preview.png"),System.Drawing.Imaging.ImageFormat.Png);
  }
 }

 // ---- Verification path (--verify) ----
 static void Expect(bool condition, string name, List<string> log) {
  log.Add((condition ? "PASS " : "FAIL ") + name);
  if(!condition) throw new Exception("Перевірку не пройдено: " + name);
 }
 static string FindGame() {
  try {
   string configured=Environment.GetEnvironmentVariable("KOTAMON_GAME");
   if(!string.IsNullOrEmpty(configured)&&File.Exists(Path.Combine(configured,"Kotamon.exe")))return configured;
   var roots=new List<string>();
   using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")){
    string path=key==null?null:key.GetValue("SteamPath") as string;
    if(!string.IsNullOrEmpty(path))roots.Add(path);
   }
   foreach(var drive in DriveInfo.GetDrives()){
    roots.Add(Path.Combine(drive.Name,"SteamLibrary"));
    roots.Add(Path.Combine(drive.Name,"Steam"));
   }
   roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam"));
   foreach(string root in roots.ToArray()){
    string vdf=Path.Combine(root,"steamapps","libraryfolders.vdf");
    try{if(File.Exists(vdf))foreach(Match match in Regex.Matches(File.ReadAllText(vdf),@"""path""\s+""([^""]+)"""))roots.Add(match.Groups[1].Value.Replace(@"\\",@"\"));}catch{}
   }
   foreach(string root in roots.Distinct(StringComparer.OrdinalIgnoreCase)){
    string common=Path.Combine(root,"steamapps","common");
    try{if(!Directory.Exists(common))continue;
    string found=Directory.GetDirectories(common,"KOTAMON*").FirstOrDefault(p=>File.Exists(Path.Combine(p,"Kotamon.exe")));
    if(found!=null)return found;}catch{}
   }
  }catch{}
  return "";
 }
 static int Verify(string realGame) {
  string temp = Path.Combine(Path.GetTempPath(), "KotamonManager-verify-" + Guid.NewGuid().ToString("N").Substring(0, 8));
  string savedHome = home, savedSaves = saves;
  var log = new List<string>();
  int code = 1;
  try {
   if(string.IsNullOrEmpty(realGame)) throw new Exception("Папку гри не знайдено.");
   home = temp; saves = Path.Combine(home, "saves"); game = Path.Combine(home, "game");
   Directory.CreateDirectory(game); Directory.CreateDirectory(saves);
   File.WriteAllText(Path.Combine(saves, "0"), "sample");
   foreach(string rel in new[] { "Kotamon.exe", "GameAssembly.dll", "Kotamon_Data\\il2cpp_data\\Metadata\\global-metadata.dat" }) {
    Directory.CreateDirectory(Path.GetDirectoryName(Root(rel)));
    File.Copy(Path.Combine(realGame, rel), Root(rel));
   }
   var shaSample=new string('A',64);
   string manifest="version=0.5.27\nasset=KotamonManager-0.5.27.exe\nsha256="+shaSample+"\nsize=40000000";
   var candidate=UpdateClient.Parse(manifest);
   string channels="manager.version=0.3.35\nmanager.asset=KotamonManager-0.3.35.exe\nmanager.sha256="+shaSample+"\nmanager.size=100\nmanager.tag=launcher-v0.3.35\nmod.version=0.5.27\nmod.asset=KotamonExpanded-0.5.27.dll\nmod.sha256="+shaSample+"\nmod.size=200\nmod.tag=mod-v0.5.27";
   var pair=UpdateClient.ParseChannel(channels);
   Expect(UpdateClient.IsNewer(pair.Manager,"0.3.34")&&!UpdateClient.IsNewer(pair.Mod,"0.5.27"),"launcher only update",log);
   Expect(!UpdateClient.IsNewer(pair.Manager,"0.3.35")&&UpdateClient.IsNewer(pair.Mod,"0.5.26"),"mod only update",log);
   Expect(UpdateClient.Endpoint("owner/repo",pair.Mod.Asset,pair.Mod.Tag).EndsWith("/mod-v0.5.27/KotamonExpanded-0.5.27.dll"),"independent DLL URL",log);
   bool invalidChannel=false;try{UpdateClient.ParseChannel(channels.Replace("mod-v0.5.27","../bad"));}catch(InvalidDataException){invalidChannel=true;}
   Expect(invalidChannel,"unsafe channel tag rejected",log);
   invalidChannel=false;try{UpdateClient.ParseChannel(channels.Replace("KotamonExpanded-0.5.27.dll","../bad.dll"));}catch(InvalidDataException){invalidChannel=true;}
   Expect(invalidChannel,"unsafe DLL filename rejected",log);
   Expect(UpdateClient.VersionAtLeast("0.5.27","0.5.26")&&!UpdateClient.VersionAtLeast("0.5.25","0.5.26"),"do not overwrite newer installed mod",log);
   Expect(UpdateClient.IsNewer(candidate,"0.5.26"),"new release detected",log);
   Expect(!UpdateClient.IsNewer(candidate,"0.5.27")&&!UpdateClient.IsNewer(candidate,"0.5.28"),"older/current release rejected",log);
   Expect(UpdateClient.Endpoint("owner/repo",candidate.Asset,"v"+candidate.Version)=="https://github.com/owner/repo/releases/download/v0.5.27/KotamonManager-0.5.27.exe","GitHub release URL",log);
   bool badUpdate=false;try{UpdateClient.Parse(manifest.Replace(candidate.Asset,"../bad.exe"));}catch(InvalidDataException){badUpdate=true;}
   Expect(badUpdate,"unsafe asset filename rejected",log);
   badUpdate=false;try{UpdateClient.Channel("https://example.com/a");}catch(InvalidDataException){badUpdate=true;}
   Expect(badUpdate,"non-GitHub channel rejected",log);
   badUpdate=false;try{UpdateClient.Parse(manifest.Replace(shaSample,"abc"));}catch(InvalidDataException){badUpdate=true;}
   Expect(badUpdate,"bad SHA-256 rejected",log);
   string testExe=Path.Combine(temp,"update-test.exe");byte[] sample={77,90,1,2,3};File.WriteAllBytes(testExe,sample);
   var checkedFile=UpdateClient.Parse("version=0.5.20\nasset=KotamonManager-0.5.20.exe\nsha256="+HashBytes(sample)+"\nsize=5");
   Expect(UpdateClient.ValidFile(testExe,checkedFile),"package SHA256 accepted",log);
   File.WriteAllBytes(testExe,new byte[]{77,90,4,5,6});
   Expect(!UpdateClient.ValidFile(testExe,checkedFile),"tampered package rejected",log);
   Expect(SteamLaunch=="steam://run/4294490","Steam app launch protocol",log);
   Expect(OlderSkillSchema("0.5.12")&&!OlderSkillSchema("0.5.13")&&!OlderSkillSchema("0.5.20"),"v3 skill schema downgrade threshold",log);
   Expect(OlderSkillSchema("0.5.13",4)&&!OlderSkillSchema("0.5.14",4)&&OlderSkillSchema("unknown",4),"v4 skill schema downgrade threshold",log);
    Expect(OlderSkillSchema("0.5.16",5)&&!OlderSkillSchema("0.5.17",5)&&OlderSkillSchema("unknown",5),"v5 tree schema downgrade threshold",log);
    Expect(OlderSkillSchema("0.5.17",6)&&!OlderSkillSchema("0.5.18",6)&&OlderSkillSchema("unknown",6),"v6 beer schema downgrade threshold",log);
    Expect(OlderSkillSchema("0.6.6",12)&&!OlderSkillSchema("0.6.8",12)&&OlderSkillSchema("unknown",12),"v12 glove schema guard",log); Expect(OlderSkillSchema("0.5.26",11)&&!OlderSkillSchema("0.6.0",11)&&OlderSkillSchema("unknown",11),"v11 gear schema guard",log); Expect(OlderSkillSchema("0.5.25",10)&&!OlderSkillSchema("0.5.26",10)&&OlderSkillSchema("unknown",10),"v10 balance schema guard",log);
            Expect(OlderSkillSchema("0.5.22",9)&&!OlderSkillSchema("0.5.23",9)&&OlderSkillSchema("unknown",9),"v9 reset schema guard",log);
    Expect(OlderSkillSchema("0.5.21",8)&&!OlderSkillSchema("0.5.22",8)&&OlderSkillSchema("unknown",8),"v8 beer reserve schema guard",log);
    Expect(OlderSkillSchema("0.5.18",7)&&!OlderSkillSchema("0.5.19",7)&&OlderSkillSchema("unknown",7),"v7 mastery schema downgrade threshold",log);
   Check();
   Expect(CompatibilityReport().Contains("підтримується"), "сумісність гри", log);
   // install using a local copy of the upstream archive, never game files or Internet.
   string loaderFixture=Environment.GetEnvironmentVariable("EMPIRE_LOADER_FIXTURE");
   if(string.IsNullOrEmpty(loaderFixture)||!UpdateClient.LoaderValid(loaderFixture))throw new Exception("EMPIRE_LOADER_FIXTURE: потрібен перевірений архів BepInEx для офлайн-тесту.");
   string loaderCache=Path.Combine(home,"LoaderCache");Directory.CreateDirectory(loaderCache);File.Copy(loaderFixture,Path.Combine(loaderCache,UpdateClient.LoaderName));
   Install();
   Expect(Hash(Root(plugin)) == ResourceHash("mod"), "встановлено вбудований плагін", log);
   Expect(DetectVersion(Root(plugin)) == ModVersion, "версія плагіна " + ModVersion, log);
   Expect(!File.Exists(Root(marker)) ? false : File.ReadAllText(Root(marker)).Trim() == ModVersion, "маркер версії " + ModVersion, log);
   Expect(InstallStateText().Contains("увімкнено"), "стан: увімкнено", log); using(var launcher=new Manager(true)){launcher.CreateControl();launcher.VerifyLayout(log);}
   // toggle
   Toggle();
   Expect(!File.Exists(Root(plugin)) && File.Exists(Root(plugin + ".off")), "вимкнення перейменовує плагін", log);
   Expect(InstallStateText().Contains("вимкнено"), "стан: вимкнено", log);
   Toggle();
   Expect(File.Exists(Root(plugin)) && !File.Exists(Root(plugin + ".off")), "увімкнення повертає плагін", log);
   // backup
   string backup = Backup();
   Expect(File.ReadAllText(Path.Combine(backup, "Game", "0")) == "sample", "резервна копія збережень", log);
   Expect(File.Exists(Path.Combine(backup, "Plugin", "KotamonExpanded.dll")), "резервна копія плагіна", log);
   // update / rollback chain (enabled)
   File.WriteAllText(Root(plugin), "old build 0.3.4");
   File.WriteAllText(Root(marker), "0.3.4");
   Directory.CreateDirectory(Root(data));
   string fixtureProfile=Path.Combine(Root(data),"Original-1.json");
   File.WriteAllText(fixtureProfile,"{\"Version\":2,\"Points\":2443}");
   string up = UpdateMod();
   Expect(Directory.GetDirectories(Path.Combine(home,"Backups")).Any(d=>File.Exists(Path.Combine(d,"Mod","Original-1.json"))&&File.ReadAllText(Path.Combine(d,"Mod","Original-1.json")).Contains("2443")),"backup contains pre-migration profile",log);
   Expect(up.Contains("оновлено") && Hash(Root(plugin)) == ResourceHash("mod"), "оновлення моду", log);
   Expect(File.ReadAllText(Root(plugin + ".bak")) == "old build 0.3.4", "попередню збірку збережено", log);
   Expect(UpdateMod().Contains("Вже встановлено"), "повторне оновлення нічого не змінює", log);
   File.WriteAllText(fixtureProfile,"{\"Version\":3,\"Points\":2443}");
   bool blockedSchema=false;try{RollbackMod();}catch(Exception){blockedSchema=true;}
   Expect(blockedSchema&&Hash(Root(plugin))==ResourceHash("mod")&&File.ReadAllText(fixtureProfile).Contains("2443"),"rollback blocks incompatible v3 profile",log);
   File.WriteAllText(fixtureProfile,"{\"Version\":4,\"Points\":2443}");
   Expect(HasSkillProfiles(4),"detect v4 profile",log);
   blockedSchema=false;try{RollbackMod();}catch(Exception){blockedSchema=true;}
   Expect(blockedSchema&&Hash(Root(plugin))==ResourceHash("mod"),"rollback blocks incompatible v4 profile",log);
    File.WriteAllText(fixtureProfile,"{\"Version\":5,\"Points\":2443,\"TreePoints\":245}");Expect(HasSkillProfiles(5),"detect v5 tree profile",log);blockedSchema=false;try{RollbackMod();}catch(Exception){blockedSchema=true;}Expect(blockedSchema&&Hash(Root(plugin))==ResourceHash("mod"),"rollback blocks incompatible v5 profile",log);
    File.WriteAllText(fixtureProfile,"{\"Version\":6,\"BeerRanks\":[1,2,3]}");Expect(HasSkillProfiles(6),"detect v6 beer profile",log);blockedSchema=false;try{RollbackMod();}catch(Exception){blockedSchema=true;}Expect(blockedSchema&&Hash(Root(plugin))==ResourceHash("mod"),"rollback blocks incompatible v6 profile",log);
    File.WriteAllText(fixtureProfile,"{\"Version\":7,\"CardMasteryProgress\":3}");Expect(HasSkillProfiles(7),"detect v7 mastery profile",log);blockedSchema=false;try{RollbackMod();}catch(Exception){blockedSchema=true;}Expect(blockedSchema&&Hash(Root(plugin))==ResourceHash("mod"),"rollback blocks incompatible v7 profile",log);
     File.WriteAllText(fixtureProfile,"{\"Version\":8,\"BeerChargeMilli\":0}");Expect(HasSkillProfiles(8),"detect v8 reserve profile",log);blockedSchema=false;try{RollbackMod();}catch(Exception){blockedSchema=true;}Expect(blockedSchema&&Hash(Root(plugin))==ResourceHash("mod"),"rollback blocks incompatible v8 profile",log);
     File.WriteAllText(fixtureProfile,"{\"Version\":9,\"TreeResetCount\":1}");Expect(HasSkillProfiles(9),"detect v9 reset profile",log);blockedSchema=false;try{RollbackMod();}catch(Exception){blockedSchema=true;}Expect(blockedSchema&&Hash(Root(plugin))==ResourceHash("mod"),"rollback blocks incompatible v9 profile",log);
        File.WriteAllText(fixtureProfile,"{\"Version\":10,\"PointExchanges\":1}");Expect(HasSkillProfiles(10),"detect v10 balance profile",log);blockedSchema=false;try{RollbackMod();}catch(Exception){blockedSchema=true;}Expect(blockedSchema&&Hash(Root(plugin))==ResourceHash("mod"),"rollback blocks incompatible v10 profile",log);
   File.WriteAllText(fixtureProfile,"{\"Version\":2,\"Points\":2443}");
   File.WriteAllText(fixtureProfile,"{\"Version\":11,\"BagGearLevel\":20}");Expect(HasSkillProfiles(11),"detect v11 gear profile",log);blockedSchema=false;try{RollbackMod();}catch(Exception){blockedSchema=true;}Expect(blockedSchema&&Hash(Root(plugin))==ResourceHash("mod"),"rollback blocks incompatible v11 gear profile",log);
   File.WriteAllText(fixtureProfile,"{\"Version\":2,\"Points\":2443}");
   string rb = RollbackMod();
   Expect(File.ReadAllText(Root(plugin)) == "old build 0.3.4" && Hash(Root(plugin + ".bak")) == ResourceHash("mod"), "відкат плагіна", log);
   Expect(rb.Contains("0.3.4"), "повідомлення відкату містить версію", log);
   UpdateMod();
   Expect(Hash(Root(plugin)) == ResourceHash("mod"), "повернення до " + ModVersion + " після відкату", log);
   // update / rollback while disabled
   Toggle();
   File.WriteAllText(Root(plugin + ".off"), "old off 0.3.4");
   UpdateMod();
   Expect(Hash(Root(plugin + ".off")) == ResourceHash("mod") && !File.Exists(Root(plugin)), "оновлення вимкненого моду", log);
   RollbackMod();
   Expect(File.ReadAllText(Root(plugin + ".off")) == "old off 0.3.4", "відкат вимкненого моду", log);
   UpdateMod();
   Toggle();
   Expect(Hash(Root(plugin)) == ResourceHash("mod"), "стан після серії оновлень", log);
   // diagnostics
   string dataDir = Root(data); Directory.CreateDirectory(dataDir);
   File.WriteAllText(Path.Combine(dataDir, "Original-0.diag.txt"), string.Join("\r\n", new[] {
    "time=2026-12-25 19:00:00","version=0.3.5","profile=Original-0","slot=1","edition=Original","started=true","profileVersion=2","lastSave=19:00:00","saveError=","lastError=Тестова помилка","auto=on","sale=on","autoStage=5","autoReason=Працює","saleReason=","flightCount=4","flightAvgMs=200","flightRawAvgMs=600","saleCount=2","saleLastAmount=321","saleLastDelayMs=1200","saleLastPayMs=900","saleLastFlightMs=250","saleTimeouts=0","reconciled=1","pendingOps=0","needsCheck=false","journal=3","hooks=17/17"
   }) + "\r\n", new UTF8Encoding(false));
   File.WriteAllText(Path.Combine(dataDir, "BlueEdition-1.diag.txt"), "version=0.3.5\nprofile=BlueEdition-1\nslot=2\nedition=BlueEdition\nstarted=true\nprofileVersion=2\nlastSave=19:05:00\nauto=off\nautoReason=Автозбір вимкнено\nsale=off\nflightCount=0\nsaleLastAmount=0\nsaleCount=0\njournal=0\nhooks=17/17\n", new UTF8Encoding(false));
   File.WriteAllText(Path.Combine(dataDir, "Original-1.json"), "{\"Version\":2,\"Started\":true}", new UTF8Encoding(false));
   string reportPath;
   string diag = BuildDiagnostics(out reportPath);
   Expect(diag.Contains("Original-0") && diag.Contains("слот 1") && diag.Contains("мод 0.3.5"), "діагностика: профіль, слот, версія", log);
   Expect(diag.Contains("Політ: 200 мс"), "діагностика: час польоту", log);
   Expect(diag.Contains("$321"), "діагностика: сума продажу", log);
   Expect(diag.Contains("Причина зупинки автоматики: Працює"), "діагностика: причина зупинки", log);
   Expect(diag.Contains("Остання помилка: Тестова помилка"), "діагностика: остання помилка", log);
   Expect(diag.Contains("BlueEdition-1") && diag.Contains("Автозбір вимкнено"), "діагностика: другий профіль", log);
   Expect(diag.Contains("Original-1") && diag.Contains("профіль v2"), "діагностика: профіль без телеметрії", log);
   Expect(File.Exists(reportPath) && reportPath.StartsWith(temp, StringComparison.OrdinalIgnoreCase), "звіт збережено локально", log);
   Expect(reportPath.StartsWith(Path.Combine(home, "Reports"), StringComparison.OrdinalIgnoreCase), "звіт міститься в локальній папці Reports", log);
   // Independent mode has nested generation directories.
   string modeRel = Path.Combine("EmpireNative", "g-sample", "0");
   string modeFile = Path.Combine(home, modeRel);
   Directory.CreateDirectory(Path.GetDirectoryName(modeFile)); File.WriteAllText(modeFile, "mode save");
   // restore from backup taken after the diagnostics files appeared
   string backup2 = Backup();
   Directory.Delete(dataDir, true); Directory.CreateDirectory(dataDir);
   File.WriteAllText(modeFile, "changed");
   RestoreFrom(backup2);
   Expect(File.Exists(Path.Combine(dataDir, "Original-0.diag.txt")), "відновлення профілів із копії", log);
   Expect(File.Exists(modeFile) && File.ReadAllText(modeFile)=="mode save", "відновлення окремих слотів Recycling Empire", log);
   Expect(Hash(Root(plugin)) == ResourceHash("mod") && File.Exists(Root(plugin)), "відновлення плагіна з копії", log);
   // restore from outside backups is rejected
   bool rejected = false; try { RestoreFrom(game); } catch { rejected = true; }
   Expect(rejected, "відновлення лише з папки резервних копій", log);
   // uninstall leaves no loader and archives profiles
   Uninstall();
   Expect(!File.Exists(Root("winhttp.dll")) && !Directory.Exists(Root("BepInEx")), "видалення прибирає завантажувач", log);
   Expect(Directory.GetDirectories(game, "Expanded-removed-*").Length == 1, "видалення архівує файли", log);
   Expect(File.Exists(Path.Combine(home, "Profiles", "Original-0.diag.txt")), "видалення зберігає профілі", log);
   Expect(File.Exists(modeFile) && File.ReadAllText(modeFile)=="mode save", "окремі слоти залишаються після видалення", log);
   // clean reinstall and foreign plugin protection
   Install();
   Expect(File.Exists(Root(plugin)), "перевстановлення після видалення", log);
   File.WriteAllText(Root("BepInEx\\plugins\\OtherPlugin.dll"), "foreign");
   bool blocked = false; try { Uninstall(); } catch { blocked = true; }
   Expect(blocked && File.Exists(Root("BepInEx\\plugins\\OtherPlugin.dll")), "захист сторонніх плагінів", log);
   File.Delete(Root("BepInEx\\plugins\\OtherPlugin.dll"));
   Uninstall();
   Expect(!File.Exists(Root("winhttp.dll")), "остаточне видалення", log);
   log.Add("MANAGER VERIFY OK: " + log.Count(l => l.StartsWith("PASS")) + " checks");
   code = 0;
  } catch(Exception ex) {
   log.Add("FAIL: " + ex.Message);
  } finally {
   try { if(Directory.Exists(temp)) Directory.Delete(temp, true); } catch { }
   home = savedHome; saves = savedSaves;
   try { File.WriteAllLines(Path.Combine(Environment.CurrentDirectory, "manager-verify.log"), log, new UTF8Encoding(false)); } catch { }
  }
  return code;
 }

 static string LanguageFile=>Path.Combine(home,"launcher-language.txt");
 static string LanguageChoice(){try{var value=File.ReadAllText(LanguageFile).Trim();if(value=="uk"||value=="ru"||value=="en")return value;}catch{}return "auto";}
 static string EffectiveLanguage(string choice)=>choice=="auto"?UiLocale.Resolve(System.Globalization.CultureInfo.CurrentUICulture.Name):choice;
 [STAThread]
 static int Main(string[] args) {
  game = FindGame();
  bool verify = args.Length == 1 && args[0] == "--verify";
  
  UiLocale.Set(verify?"uk":EffectiveLanguage(LanguageChoice()));
  Application.EnableVisualStyles();
  Application.SetCompatibleTextRenderingDefault(false); if(verify) return Verify(game);
  Application.Run(new Manager());
  return 0;
 }
}

internal sealed class ReportForm : Form {
 internal ReportForm(string title, string body, string note) {
  Text = UiLocale.Tr(title); StartPosition = FormStartPosition.CenterParent; ClientSize = new Size(840, 620); BackColor=LauncherTheme.Blue; MinimumSize = new Size(680, 440);
  Font = new Font("Segoe UI", 9.5f);
  var box = new TextBox {
   Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font("Consolas", 9.5f),
   BackColor = LauncherTheme.Paper, ForeColor = LauncherTheme.Ink,
   Location = new Point(12, 12), Size = new Size(816, 536), Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
   Text = UiLocale.Tr(body).Replace("\r\n", "\n").Replace("\n", "\r\n")
  };
  var noteLabel = new Label { Text = UiLocale.Tr(note), AutoEllipsis = true, Left = 12, Top = 566, Width = 540, Height = 22, Anchor = AnchorStyles.Bottom | AnchorStyles.Left, ForeColor = Color.FromArgb(70, 90, 100) };
  var copy = new ComicButton("Копіювати",LauncherTheme.Blue) { Left = 604, Top = 558, Width = 110, Height = 32, Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
  var close = new ComicButton("Закрити",LauncherTheme.Green) { Left = 722, Top = 558, Width = 106, Height = 32, Anchor = AnchorStyles.Bottom | AnchorStyles.Right, DialogResult = DialogResult.OK };
  copy.Click += delegate { try { Clipboard.SetText(body); } catch { } };
  Controls.AddRange(new Control[] { box, noteLabel, copy, close });
  AcceptButton = close; CancelButton = close;
 }
}
