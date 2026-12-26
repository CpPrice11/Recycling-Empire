using System;
using System.IO;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Expanded;

// All native game files are copies in a private generation. An artwork
// change stages a new generation, leaving the previous one recoverable.
internal static class EmpireSaves {
 internal sealed class Generation {
  internal string Style, Directory;
 }
 internal static string Prefix(string style) => style=="Original"?"":style=="BlueEdition"?"BlueEdition-":throw new ArgumentException("Unsupported edition");
 internal static string Slot(string directory,string style,int slot){
  if(slot<0||slot>1)throw new ArgumentOutOfRangeException(nameof(slot));
  return Path.Combine(directory,Prefix(style)+slot);
 }
 internal static string Global(string directory,string style)=>Path.Combine(directory,Prefix(style)+"globalSave");
 internal static bool Same(string a,string b)=>!string.IsNullOrEmpty(a)&&!string.IsNullOrEmpty(b)&&
   string.Equals(Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar),Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase);
 internal static Generation Read(string root){
  string manifest=Path.Combine(root,"active.txt");
  if(!File.Exists(manifest))return null;
  var lines=File.ReadAllLines(manifest);
  if(lines.Length!=2||!Regex.IsMatch(lines[1],@"^g-[0-9a-f]{32}$"))throw new InvalidDataException("Invalid mode manifest");
  Prefix(lines[0]);string dir=Path.Combine(root,lines[1]);
  if(!Directory.Exists(dir))throw new DirectoryNotFoundException(dir);
  return new Generation{Style=lines[0],Directory=dir};
 }
 // The manifest tracks the active generation, not whether the user enabled
 // the mode. Keep the preference separately and atomically.
 internal static bool ResumePreference(string root,bool previouslyPlayed){
  string flag=Path.Combine(root,"mode.enabled");
  if(File.Exists(flag))return File.ReadAllText(flag).Trim()=="1";
  return previouslyPlayed&&Read(root)!=null;
 }
 internal static void SavePreference(string root,bool enabled){
  Directory.CreateDirectory(root);
  string path=Path.Combine(root,"mode.enabled"),tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   File.WriteAllText(tmp,enabled?"1":"0");
   if(File.Exists(path))File.Replace(tmp,path,null,true);else File.Move(tmp,path);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 internal static Generation Prepare(string root,string style){
  Prefix(style);
  var previous=Read(root);
  if(previous!=null&&previous.Style==style)return previous;
  string dir=Path.Combine(root,"g-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(dir);
  var result=new Generation{Style=style,Directory=dir};
  if(previous!=null){
   // Preserve both complete native branches in a fresh isolated generation.
   // The target inherits current shared progress, but its own DLC-specific
   // collectible/case state and local achievement history remain separate.
   foreach(string edition in new[]{"Original","BlueEdition"})
    foreach(string name in new[]{"0","1","globalSave","0.tmp.bak","1.tmp.bak","globalSave.tmp.bak"}){
     string source=Path.Combine(previous.Directory,Prefix(edition)+name);
     if(File.Exists(source))File.Copy(source,Path.Combine(dir,Prefix(edition)+name),false);
    }
   for(int slot=0;slot<2;slot++){
    string shared=Slot(previous.Directory,previous.Style,slot),target=Slot(dir,style,slot);
    if(!File.Exists(shared))continue;
    string own=File.Exists(target)?File.ReadAllText(target):null;
    string composed=ComposeEditionSlot(File.ReadAllText(shared),own);
    File.WriteAllText(target,composed);
    File.Copy(target,target+".tmp.bak",true);
   }
   string sharedGlobal=Global(previous.Directory,previous.Style),targetGlobal=Global(dir,style);
   if(File.Exists(sharedGlobal)){File.Copy(sharedGlobal,targetGlobal,true);File.Copy(targetGlobal,targetGlobal+".tmp.bak",true);}
  }
  return result;
 }
 internal static void Commit(string root,Generation g){
  Prefix(g.Style);
  string name=Path.GetFileName(g.Directory);
  if(!Regex.IsMatch(name,@"^g-[0-9a-f]{32}$")||!Same(Path.GetDirectoryName(g.Directory),root))throw new InvalidDataException("Invalid generation");
  Directory.CreateDirectory(root);
  string path=Path.Combine(root,"active.txt");
  string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  File.WriteAllLines(tmp,new[]{g.Style,name});
  if(File.Exists(path))File.Replace(tmp,path,path+".bak",true);
  else File.Move(tmp,path);
 }

 // Parse just the ES3 session object. ES3 permits unquoted numeric dictionary
 // keys, so use a bounded structural scanner rather than a full JSON parser.
 // Preserve the original bytes of all unrelated fields and unknown metadata.
 static int SkipWhite(string s,int i){while(i<s.Length&&char.IsWhiteSpace(s[i]))i++;return i;}
 static int StringEnd(string s,int i){
  if(i>=s.Length||s[i]!='"')throw new InvalidDataException("Expected string");
  for(i++;i<s.Length;i++){if(s[i]=='\\'){i++;continue;}if(s[i]=='"')return i+1;}
  throw new InvalidDataException("Unclosed ES3 string");
 }
 static int ValueEnd(string s,int i){
  i=SkipWhite(s,i);if(i>=s.Length)throw new InvalidDataException("Missing ES3 value");
  if(s[i]=='"')return StringEnd(s,i);
  if(s[i]=='{'||s[i]=='['){
   var stack=new System.Collections.Generic.Stack<char>();stack.Push(s[i]=='{'?'}':']');
   for(i++;i<s.Length;i++){
    char c=s[i];if(c=='"'){i=StringEnd(s,i)-1;continue;}
    if(c=='{'||c=='[')stack.Push(c=='{'?'}':']');
    else if(c=='}'||c==']'){if(stack.Count==0||stack.Pop()!=c)throw new InvalidDataException("Invalid ES3 nesting");if(stack.Count==0)return i+1;}
   }
   throw new InvalidDataException("Unclosed ES3 object");
  }
  int start=i;while(i<s.Length&&s[i]!=','&&s[i]!='}'&&s[i]!=']'&&!char.IsWhiteSpace(s[i]))i++;
  if(i==start)throw new InvalidDataException("Empty ES3 value");return i;
 }
 static Dictionary<string,(int start,int end)> Fields(string s,int start){
  var result=new Dictionary<string,(int,int)>(StringComparer.Ordinal);int i=SkipWhite(s,start);
  if(i>=s.Length||s[i]!='{')throw new InvalidDataException("Expected ES3 object");
  i=SkipWhite(s,i+1);
  while(i<s.Length&&s[i]!='}'){
   string key;
   if(s[i]=='"'){int end=StringEnd(s,i);key=JsonSerializer.Deserialize<string>(s.Substring(i,end-i));i=end;}
   else {int begin=i;while(i<s.Length&&s[i]!=':'&&!char.IsWhiteSpace(s[i]))i++;key=s.Substring(begin,i-begin);if(key.Length==0)throw new InvalidDataException("Empty ES3 key");}
   i=SkipWhite(s,i);if(i>=s.Length||s[i]!=':')throw new InvalidDataException("Expected ES3 colon");
   i=SkipWhite(s,i+1);int e=ValueEnd(s,i);if(result.ContainsKey(key))throw new InvalidDataException("Duplicate ES3 field "+key);result.Add(key,(i,e));
   i=SkipWhite(s,e);if(i>=s.Length)throw new InvalidDataException("Unclosed ES3 object");if(s[i]=='}')break;
   if(s[i]!=',')throw new InvalidDataException("Expected ES3 comma");i=SkipWhite(s,i+1);
  }
  if(i>=s.Length||s[i]!='}')throw new InvalidDataException("Unclosed ES3 object");
  return result;
 }
 static Dictionary<string,(int start,int end)> SessionFields(string s){
  var root=Fields(s,0);if(!root.TryGetValue("sessionSave",out var session))throw new InvalidDataException("Missing sessionSave");
  var wrapper=Fields(s,session.start);if(!wrapper.TryGetValue("value",out var value))throw new InvalidDataException("Missing session value");
  return Fields(s,value.start);
 }
 static string Raw(string s,Dictionary<string,(int start,int end)> fields,string key,string fallback){
  if(s!=null&&fields!=null&&fields.TryGetValue(key,out var r))return s.Substring(r.start,r.end-r.start);return fallback;
 }
 static string FigureBranch(string shared,string own){
  // EJunkType.Collectible == 1 and Case == 4; tapes == 6 stay shared.
  var values=Fields(shared,0);var target=own!=null?Fields(own,0):null;
  var parts=new List<string>();
  foreach(var pair in values){
   if(pair.Key=="1"||pair.Key=="4")continue;
   if(!int.TryParse(pair.Key,out int number))throw new InvalidDataException("Unexpected collectible key");
   parts.Add(number+":"+shared.Substring(pair.Value.start,pair.Value.end-pair.Value.start));
  }
  if(target!=null)foreach(string key in new[]{"1","4"})if(target.TryGetValue(key,out var r))parts.Add(key+":"+own.Substring(r.start,r.end-r.start));
  return "{"+string.Join(",",parts)+"}";
 }
 // No Steam unlock calls or synthetic achievements. Native gameplay sees
 // the real shared cards, while each edition's cosplay and figures have
 // their own earned progress. First visit starts only those DLC fields fresh.
 static readonly Dictionary<string,string> EditionDefaults=new(StringComparer.Ordinal){
  {"caseSpawnedCount","0"},{"caseDeliveredCount","0"},{"caseTargetOpenOrder","0"},{"caseAssignedZoneId","0"},
  {"caseObject","null"},{"casePileSpawnBlockedUntilZoneReset","false"},{"officeCaseIntroShown","false"},{"bedroomReComicsLastIndexes","{}"},
  {"collectibleTargetOpenOrder","0"},{"collectibleSpawnGoalCount","0"},{"collectibleSpawnedOpenOrdersSinceReset","[]"},
  {"collectibleAssignedZoneId","0"},{"collectiblePickupDataId","0"},{"collectibleObject","null"},
  {"collectiblePickupDataIds","[]"},{"collectibleObjects","[]"},{"collectibleSpawnedPickupDataIds","[]"},
  {"collectiblePileSpawnBlockedUntilZoneReset","false"},{"localUnlockedAchievementIds","[]"}
 };
 internal static string ComposeEditionSlot(string shared,string own){
  var fields=SessionFields(shared);var target=own!=null?SessionFields(own):null;
  if(!fields.ContainsKey("cards")||!fields.ContainsKey("parameters"))throw new InvalidDataException("Not a native collection save");
  var changes=new List<(int start,int end,string value)>();
  foreach(var pair in EditionDefaults)if(fields.TryGetValue(pair.Key,out var range))
   changes.Add((range.start,range.end,Raw(own,target,pair.Key,pair.Value)));
  foreach(string key in new[]{"collectibles","collectShelfSpawns","collectShelfSpawnPointIndexes"})if(fields.TryGetValue(key,out var range))
   changes.Add((range.start,range.end,FigureBranch(shared.Substring(range.start,range.end-range.start),Raw(own,target,key,null))));
  changes.Sort((a,b)=>b.start.CompareTo(a.start));
  foreach(var change in changes)shared=shared.Substring(0,change.start)+change.value+shared.Substring(change.end);
  return shared;
 }
 // ES3 wraps game data in JSON-like syntax with numeric dictionary keys.
 // Only the three validated, ordinary JSON arrays are touched in the copy.
 static (int start,int length) ArrayRange(string text,string name){
  var m=Regex.Match(text,"\x22"+Regex.Escape(name)+"\x22\\s*:\\s*\\[");
  if(!m.Success)throw new InvalidDataException("Missing "+name);
  int start=m.Index+m.Length-1,depth=0;bool quoted=false,escaped=false;
  for(int i=start;i<text.Length;i++){
   char c=text[i];
   if(quoted){if(escaped)escaped=false;else if(c=='\\')escaped=true;else if(c=='"')quoted=false;continue;}
   if(c=='"'){quoted=true;continue;}
   if(c=='[')depth++;
   else if(c==']'&&--depth==0)return (start,i-start+1);
  }
  throw new InvalidDataException("Unclosed "+name);
 }
 static JsonDocument Array(string text,string name){
  var range=ArrayRange(text,name);
  return JsonDocument.Parse(text.Substring(range.start,range.length));
 }
 static string ReplaceArray(string text,string name,string replacement){
  var r=ArrayRange(text,name);return text.Substring(0,r.start)+replacement+text.Substring(r.start+r.length);
 }
 internal sealed class Stack { public int Set{get;set;} public int Quality{get;set;} public int Id{get;set;} public int Count{get;set;} }
 static Dictionary<(int,int),Stack> ReadStacks(string text){
  using var doc=Array(text,"cards");var result=new Dictionary<(int,int),Stack>();
  foreach(var row in doc.RootElement.EnumerateArray()){
   var item=new Stack{Set=row.GetProperty("Set").GetInt32(),Quality=row.GetProperty("Quality").GetInt32(),Id=row.GetProperty("Id").GetInt32(),Count=row.GetProperty("Count").GetInt32()};
   if(item.Count<=0||item.Quality<0||item.Quality>4||item.Set<0||item.Set>5||item.Id==0)continue;
   var key=(item.Id,item.Quality);
   if(result.TryGetValue(key,out var existing)){
    if(existing.Set!=item.Set)throw new InvalidDataException("Conflicting card set");
    existing.Count=checked(existing.Count+item.Count);
   }else result.Add(key,item);
  }
  return result;
 }
 static string UnionIds(string primary,string secondary,string name){
  var ids=new HashSet<int>();using var a=Array(primary,name);using var b=Array(secondary,name);
  foreach(var element in a.RootElement.EnumerateArray())ids.Add(element.GetInt32());
  foreach(var element in b.RootElement.EnumerateArray())ids.Add(element.GetInt32());
  var sorted=new List<int>(ids);sorted.Sort();return JsonSerializer.Serialize(sorted);
 }
 internal static string MergeCollection(string primary,string secondary){
  var a=ReadStacks(primary);var b=ReadStacks(secondary);
  foreach(var pair in b){
   if(a.TryGetValue(pair.Key,out var old)){
    if(old.Set!=pair.Value.Set)throw new InvalidDataException("Conflicting editions' card sets");
    old.Count=Math.Max(old.Count,pair.Value.Count);
   }else a.Add(pair.Key,pair.Value);
  }
  // Do not synthesize or transfer achievement flags, currency, or progress
  // from the secondary game. Only genuinely owned card data is combined.
  string foil=UnionIds(primary,secondary,"foilCardIds");
  string limited=UnionIds(primary,secondary,"droppedLimitedCardIds");
  string result=ReplaceArray(primary,"cards",JsonSerializer.Serialize(a.Values));
  result=ReplaceArray(result,"foilCardIds",foil);
  return ReplaceArray(result,"droppedLimitedCardIds",limited);
 }
 internal static void Import(string source,string secondary,string sourceProfile,string sourceGlobal,Generation target,int slot,string targetProfile){
  string dest=Slot(target.Directory,target.Style,slot);
  if(!File.Exists(source))throw new FileNotFoundException("Вихідне збереження не знайдено",source);
  if(File.Exists(dest)||File.Exists(targetProfile)||File.Exists(dest+".tmp.bak"))throw new IOException("Слот Recycling Empire вже зайнятий");
  string staging=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
  string global=Global(target.Directory,target.Style);
  bool madeNative=false,madeProfile=false,madeGlobal=false;
  try{
   if(string.IsNullOrEmpty(secondary))File.Copy(source,staging,false);
   else{
    if(!File.Exists(secondary))throw new FileNotFoundException("Друге збереження не знайдено",secondary);
    File.WriteAllText(staging,MergeCollection(File.ReadAllText(source),File.ReadAllText(secondary)));
   }
   File.Move(staging,dest);madeNative=true;
   if(File.Exists(sourceProfile)){Directory.CreateDirectory(Path.GetDirectoryName(targetProfile));File.Copy(sourceProfile,targetProfile,false);madeProfile=true;}
   if(!File.Exists(global)&&File.Exists(sourceGlobal)){File.Copy(sourceGlobal,global,false);madeGlobal=true;}
  }catch{
   if(madeGlobal)File.Delete(global);
   if(madeProfile)File.Delete(targetProfile);
   if(madeNative)File.Delete(dest);
   throw;
  }finally{if(File.Exists(staging))File.Delete(staging);}
 }
}