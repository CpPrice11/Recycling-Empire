using System;
namespace Expanded;
public sealed partial class Empire {
 public const int GloveMax=20;
 public int GloveLevel,GloveGrade,GloveCharge,GloveManual,GloveExtra,GloveCategory=-1;
 public bool GloveEnabled=true;
 public static int GloveLevelPrice(int next)=>next>=1&&next<=GloveMax?300+125*(next-1):0;
 public static int GloveGradeLevel(int next)=>next>=1&&next<=6?new[]{3,6,9,12,16,20}[next-1]:0;
 public static int GloveGradeManual(int next)=>next>=1&&next<=6?new[]{100,350,800,1500,2800,4500}[next-1]:0;
 public static int GloveGradeUses(int next)=>next>=1&&next<=6?new[]{1,3,6,12,20,35}[next-1]:0;
 public static int GloveGradePrice(int next)=>next>=1&&next<=6?new[]{750,1800,4000,8500,16000,25000}[next-1]:0;
 public static int GloveNeed(int level,int grade)=>Math.Max(14,41-Math.Max(1,level)-(level>=20?1:0)-grade);
 public int GloveNeed()=>GloveNeed(GloveLevel,GloveGrade);
 public int GloveRangeCm()=>160+10*GloveGrade;
 public bool GlovePriority(int category)=>GloveGrade>=4&&BagGearGrade<BagGradeMax&&System.Linq.Enumerable.Any(BagCategoryGoals(BagGearGrade+1),g=>g.id==category&&BagCategoryCounts[g.id]<g.goal);
 public bool CanGloveLevel()=>Started&&GloveLevel<GloveMax;
 public bool CanGloveGrade()=>Started&&GloveGrade<6&&GloveLevel>=GloveGradeLevel(GloveGrade+1)&&GloveManual>=GloveGradeManual(GloveGrade+1)&&GloveExtra>=GloveGradeUses(GloveGrade+1)&&(GloveGrade<5||BranchMastered(0));
 public bool GloveReady()=>Started&&GloveEnabled&&GloveLevel>0&&GloveCharge>=GloveNeed();
 public bool GloveLevelUp(){if(!CanGloveLevel())return false;GloveLevel++;GloveCharge=Math.Min(GloveCharge,GloveNeed());Note("Рукавички • рівень "+GloveLevel);return true;}
 public bool GloveGradeUp(){if(!CanGloveGrade())return false;GloveGrade++;GloveCharge=Math.Min(GloveCharge,GloveNeed());Note("Рукавички • "+Grades[GloveGrade]);return true;}
 public void GloveManualPickup(){if(GloveLevel<=0)return;if(GloveManual<int.MaxValue)GloveManual++;GloveCharge=Math.Min(GloveNeed(),GloveCharge+1);Dirty=true;}
 public bool GloveConfirm(){if(GloveLevel<=0||GloveCharge<GloveNeed())return false;GloveCharge=0;if(GloveGrade>=5&&CoreSeriesAlive())Last=coreSeconds;if(GloveExtra<int.MaxValue)GloveExtra++;Note("Подвійний захват • +1 предмет");return true;}
 public void CoreAssistPickup(){if(!Started)return;if(Picked<int.MaxValue)Picked++;Dirty=true;}
 public bool GloveShape()=>GloveLevel>=0&&GloveLevel<=GloveMax&&GloveGrade>=0&&GloveGrade<=6&&(GloveLevel>0||GloveGrade==0)&&GloveCharge>=0&&GloveCharge<=Math.Max(80,GloveNeed())&&GloveManual>=0&&GloveExtra>=0&&GloveCategory>=-1&&GloveCategory<10;
}