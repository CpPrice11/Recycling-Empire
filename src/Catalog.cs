using System;
using System.Collections.Generic;
using UnityEngine;
using Project.Code.Gameplay.Configs;
using Project.Code.Gameplay.Data;
using Project.Code.Gameplay.Interactions;
using Project.Code.Gameplay.Player.Controllers;
using static Expanded.Game;

namespace Expanded;
public sealed class CardEntry {
 public int Id,Index;
 public string Name,Source;
 public ESetType Set;
 public ERarityType Rarity;
 public Texture Icon;
 public bool Special,Kotalion,Standard,Limit,SourceConfirmed;
}
public static class Catalog {
 public static readonly string[] SetNames={"Вода","Світло","Вогонь","Темрява","Бій","Лімітовані"};
 public static readonly string[] RarityNames={"Звичайна","Рідкісна","Епічна","Легендарна"};
 public static readonly string[] QualityNames={"Порвана","Зім’ята","Хороша","Ідеальна","Фольга"};
 static CardEntry[] items;
 static int edition=-999;
 public static CardEntry[] Items(PlayerCollectionController book){
  if(!book||book._cardsSettings==null)return new CardEntry[0];
  var cards=book._cardsSettings.Cards;if(cards==null)return new CardEntry[0];
  int ed=Saves!=null?(int)Saves.Mode:-1;
  if(items!=null&&edition==ed)return items;
  var list=new List<CardEntry>(cards.Length);
  var seen=new HashSet<int>();
  for(int i=0;i<cards.Length;i++){
   var d=cards[i]; if(!d||d.CardData==null) continue;
   if(d.Id==0||!seen.Add(d.Id)) continue;
   var c=d.CardData;
   bool special=CardsSettings.IsSpecialCard(d);
   bool kotalion=CardsSettings.IsKotalion(d);
   bool standard=CardsSettings.IsStandardSet(c.SetType);
   bool limit=c.SetType==ESetType.Limit;
   string source; bool confirmed=false;
   if(limit){ source="Набір Limit • особлива умова (не підтверджено)"; }
   else if(special){ source="Особлива картка • умова гри (не підтверджено)"; }
   else if(kotalion){ source="Коталіон • особлива умова (не підтверджено)"; }
   else { source="Джерело не підтверджено"; }
   string name=!string.IsNullOrEmpty(c.BlueName)?c.BlueName:d.name;
   list.Add(new CardEntry{Id=d.Id,Index=c.Index,Name=name,Source=source,Set=c.SetType,Rarity=c.Rarity,Icon=c.Icon,Special=special,Kotalion=kotalion,Standard=standard,Limit=limit,SourceConfirmed=confirmed});
  }
  list.Sort((a,b)=>{int x=((int)a.Set).CompareTo((int)b.Set); if(x!=0)return x; x=((int)a.Rarity).CompareTo((int)b.Rarity); if(x!=0)return x; x=a.Index.CompareTo(b.Index); if(x!=0)return x; return a.Id.CompareTo(b.Id);});
  items=list.ToArray(); edition=ed;
  return items;
 }
 public static void Reset(){items=null;edition=-999;}
 public static CardEntry Find(PlayerCollectionController book,int id){var all=Items(book); for(int i=0;i<all.Length;i++) if(all[i].Id==id) return all[i]; return null;}
 public static int OwnedCount(PlayerCollectionController book,int id){
  if(!book||book.Cards==null)return 0;
  int n=0;var cards=book.Cards; for(int i=0;i<cards.Count;i++){var c=cards[i]; if(c!=null&&c.Id==id) n+=c.Count;} return n;
 }
 public static bool HasFoil(PlayerCollectionController book,int id){
  if(!book||book.Cards==null)return false;
  var cards=book.Cards; for(int i=0;i<cards.Count;i++){var c=cards[i]; if(c!=null&&c.Id==id&&c.Quality==EQualityType.Foil&&c.Count>0) return true;} return false;
 }
 public static int BestQuality(PlayerCollectionController book,int id){
  if(!book||book.Cards==null)return -1;
  int best=-1;var cards=book.Cards; for(int i=0;i<cards.Count;i++){var c=cards[i]; if(c!=null&&c.Id==id&&c.Count>0&&(int)c.Quality>best) best=(int)c.Quality;} return best;
 }
}