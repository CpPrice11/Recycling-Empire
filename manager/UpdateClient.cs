using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

internal static class UpdateClient {
 internal const string ManifestName="recycling-empire-update.txt",ChannelManifest="recycling-empire-channel.txt";
 internal const string LoaderName="BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.794+54792c7.zip";
 internal const string LoaderUrl="https://builds.bepinex.dev/projects/bepinex_be/794/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.794%2B54792c7.zip";
 internal const string LoaderSha="0DB23E255F957D8C8E1EB5FA4C3A02487B14B9440EB2864ABF30E9EC76CA1F60";
 internal const int MaxPackage=100*1024*1024;
 internal sealed class Release { internal Version Version; internal string Asset,Sha256,Tag; internal long Size; }
 internal static string Channel(string value){
  value=(value??"").Trim();
  if(value.Length==0)return "";
  if(!Regex.IsMatch(value,@"\A[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9_.-]{1,100}\z")||value.EndsWith("/.")||value.EndsWith("/.."))
   throw new InvalidDataException("Канал оновлень: власник/репозиторій GitHub.");
  return value;
 }
 internal static Release Parse(string text){
  if(text==null||text.Length>8192)throw new InvalidDataException("Некоректний маніфест.");
  var kv=new System.Collections.Generic.Dictionary<string,string>(StringComparer.Ordinal);
  foreach(var raw in text.Split('\n')){
   string line=raw.Trim();if(line.Length==0)continue;
   int split=line.IndexOf('=');if(split<=0||kv.ContainsKey(line.Substring(0,split)))throw new InvalidDataException("Некоректний маніфест.");
   kv.Add(line.Substring(0,split),line.Substring(split+1));
  }
  if(kv.Count!=4||!kv.TryGetValue("version",out var v)||!Regex.IsMatch(v,@"\A[0-9]{1,4}\.[0-9]{1,4}\.[0-9]{1,4}\z")||!Version.TryParse(v,out var ver)||
     !kv.TryGetValue("asset",out var asset)||asset!="KotamonManager-"+ver+".exe"||
     !kv.TryGetValue("sha256",out var sha)||!Regex.IsMatch(sha,@"\A[0-9a-fA-F]{64}\z")||
     !kv.TryGetValue("size",out var size)||!long.TryParse(size,out var len)||len<2||len>MaxPackage)
    throw new InvalidDataException("Маніфест релізу не пройшов перевірку.");
  return new Release{Version=ver,Asset=asset,Sha256=sha.ToUpperInvariant(),Size=len};
 }
 internal sealed class ChannelRelease { internal Release Manager,Mod; }
 internal static ChannelRelease ParseChannel(string text){
  if(text==null||text.Length>8192)throw new InvalidDataException("Некоректний маніфест каналів.");
  var kv=new System.Collections.Generic.Dictionary<string,string>(StringComparer.Ordinal);
  foreach(var raw in text.TrimStart('\uFEFF').Split('\n')){
   string line=raw.Trim();if(line.Length==0)continue;int i=line.IndexOf('=');
   if(i<=0||kv.ContainsKey(line.Substring(0,i)))throw new InvalidDataException("Некоректний маніфест каналів.");
   kv.Add(line.Substring(0,i),line.Substring(i+1));
  }
  if(kv.Count!=10)throw new InvalidDataException("Очікується два незалежних пакети.");
  Release Read(string key,string prefix,string ext){
   if(!kv.TryGetValue(key+".version",out var v)||!Regex.IsMatch(v,@"\A[0-9]{1,4}\.[0-9]{1,4}\.[0-9]{1,4}\z")||!Version.TryParse(v,out var ver)||
      !kv.TryGetValue(key+".asset",out var asset)||asset!=prefix+ver+ext||
      !kv.TryGetValue(key+".sha256",out var sha)||!Regex.IsMatch(sha,@"\A[0-9a-fA-F]{64}\z")||
      !kv.TryGetValue(key+".size",out var sz)||!long.TryParse(sz,out long len)||len<2||len>MaxPackage||
      !kv.TryGetValue(key+".tag",out var tag)||!ValidTag(tag))
      throw new InvalidDataException("Некоректний пакет "+key+".");
   return new Release{Version=ver,Asset=asset,Sha256=sha.ToUpperInvariant(),Size=len,Tag=tag};
  }
  return new ChannelRelease{Manager=Read("manager","KotamonManager-",".exe"),Mod=Read("mod","KotamonExpanded-",".dll")};
 }
 static bool ValidTag(string tag)=>Regex.IsMatch(tag??"",@"\A(?:(?:launcher|mod)-)?v[0-9]+\.[0-9]+\.[0-9]+\z");
 internal static bool IsNewer(Release release,string current)=>release!=null&&Version.TryParse(current,out var v)&&release.Version>v;
 internal static bool VersionAtLeast(string a,string b)=>Version.TryParse(a,out var va)&&Version.TryParse(b,out var vb)&&va>=vb;
 internal static string Endpoint(string repo,string asset,string tag=null){
  repo=Channel(repo);
  if(repo==""||!(asset==ManifestName||asset==ChannelManifest||Regex.IsMatch(asset,@"\A(?:KotamonManager-[0-9]+\.[0-9]+\.[0-9]+\.exe|KotamonExpanded-[0-9]+\.[0-9]+\.[0-9]+\.dll)\z")))
   throw new InvalidDataException("Некоректна адреса релізу.");
  if(tag!=null&&!ValidTag(tag))throw new InvalidDataException("Некоректний тег релізу.");
  return "https://github.com/"+repo+"/releases/"+(tag==null?"latest/download/":"download/"+tag+"/")+asset;
 }
 static void Fetch(string url,Stream target,long limit){
  ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
  var request=(HttpWebRequest)WebRequest.Create(url);
  request.UserAgent="RecyclingEmpireLauncher/"+Manager.ManagerVersion;
  request.Timeout=15000;request.ReadWriteTimeout=15000;request.AllowAutoRedirect=true;request.MaximumAutomaticRedirections=5;
  using(var response=(HttpWebResponse)request.GetResponse()){
   if(response.ResponseUri.Scheme!="https"||response.StatusCode!=HttpStatusCode.OK||response.ContentLength>limit)
    throw new IOException("Некоректна відповідь сервера оновлень.");
   using(var stream=response.GetResponseStream()){
    var buffer=new byte[32768];long total=0;int n;
    while((n=stream.Read(buffer,0,buffer.Length))>0){
     total+=n;if(total>limit)throw new IOException("Файл оновлення перевищує допустимий розмір.");
     target.Write(buffer,0,n);
    }
   }
  }
 }
 internal static Release Check(string repo){
  using(var ms=new MemoryStream()){
   Fetch(Endpoint(repo,ManifestName),ms,8192);
   return Parse(Encoding.UTF8.GetString(ms.ToArray()).TrimStart('\uFEFF'));
  }
 }
 internal static ChannelRelease CheckChannel(string repo){
  using(var ms=new MemoryStream()){Fetch(Endpoint(repo,ChannelManifest),ms,8192);return ParseChannel(Encoding.UTF8.GetString(ms.ToArray()));}
 }
 internal static byte[] LoaderBytes(string cache){
  Directory.CreateDirectory(cache);string path=Path.Combine(cache,LoaderName);
  if(!File.Exists(path)){
   string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))Fetch(LoaderUrl,stream,MaxPackage);
    if(!LoaderValid(tmp))throw new IOException("SHA-256 архіву BepInEx не збіглася.");File.Move(tmp,path);
   }finally{if(File.Exists(tmp))File.Delete(tmp);}
  }
  if(!LoaderValid(path))throw new IOException("Архів BepInEx у кеші пошкоджено. Видаліть його і повторіть встановлення.");
  return File.ReadAllBytes(path);
 }
 internal static bool LoaderValid(string path){
  if(!File.Exists(path)||new FileInfo(path).Length>MaxPackage)return false;
  using(var f=File.OpenRead(path))using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(f)).Replace("-","")==LoaderSha;
 }
 internal static bool ValidFile(string file,Release release){
  if(!File.Exists(file)||new FileInfo(file).Length!=release.Size)return false;
  using(var stream=File.OpenRead(file))using(var sha=SHA256.Create()){
   if(stream.ReadByte()!=77||stream.ReadByte()!=90)return false;
   stream.Position=0;
   return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")==release.Sha256;
  }
 }
 internal static string Download(string repo,Release release,string folder){
  Directory.CreateDirectory(folder);
  string path=Path.Combine(folder,release.Asset),temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  if(ValidFile(path,release))return path;
  if(File.Exists(path))throw new IOException("У папці оновлень вже є файл з іншою контрольною сумою.");
  try{
   using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
    Fetch(Endpoint(repo,release.Asset,release.Tag??"v"+release.Version),file,release.Size);
   if(!ValidFile(temp,release))throw new IOException("Контрольна сума або розмір оновлення не збіглися.");
   File.Move(temp,path);return path;
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
}
