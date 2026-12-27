using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;
internal static class UiLocale {
 static readonly Dictionary<string,string[]> phrases=new Dictionary<string,string[]>(StringComparer.OrdinalIgnoreCase);
 static readonly Regex matcher;
 static string language="uk";
 static UiLocale(){
  using(var stream=typeof(UiLocale).Assembly.GetManifestResourceStream("ui.locale")){
   if(stream!=null)using(var reader=new StreamReader(stream)){
    string line;while((line=reader.ReadLine())!=null){var parts=line.Split('|');if(parts.Length!=3||parts[0].Length==0)continue;phrases[parts[0].Replace("\\n","\n")]=new[]{parts[1].Replace("\\n","\n"),parts[2].Replace("\\n","\n")};}
   }
  }
  var keys=phrases.Keys.OrderByDescending(k=>k.Length).Select(k=>(char.IsLetter(k[0])?@"(?<!\p{L})":"")+Regex.Escape(k)+(char.IsLetter(k[k.Length-1])?@"(?!\p{L})":"")).ToArray();
  if(keys.Length>0)matcher=new Regex(string.Join("|",keys),RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 }
 internal static string Language=>language;
 internal static string Resolve(string code,string name=""){
  code=(code??"").Trim().ToLowerInvariant();name=(name??"").Trim().ToLowerInvariant();
  if(code=="uk"||code.StartsWith("uk-")||name.Contains("ukrain")||name.Contains("україн"))return "uk";
  if(code=="ru"||code.StartsWith("ru-")||name.Contains("russian")||name.Contains("русск"))return "ru";
  return code==""&&name==""?"uk":"en";
 }
 internal static void Set(string code){language=Resolve(code);}
 internal static string Tr(string text){
  if(string.IsNullOrEmpty(text)||language=="uk"||matcher==null)return text;
  return matcher.Replace(text,m=>{
   if(!phrases.TryGetValue(m.Value,out var pair))return m.Value;
   string result=pair[language=="ru"?0:1];
   if(m.Value.Any(char.IsLetter)&&m.Value==m.Value.ToUpperInvariant())return result.ToUpperInvariant();
   if(char.IsUpper(m.Value[0])&&result.Length>0)return char.ToUpperInvariant(result[0])+result.Substring(1);
   return result;
  });
 }
}