using System;
using System.Reflection;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
namespace UnityEngine{public class Object{}}
class PlayerData {
 public bool hasDash,hasBrolly,hasHarpoonDash,hasDoubleJump,UnlockedBaySubmersible;
 public int nailUpgrades,silkRegenMax,silk;
 public bool defeated;
 public int health=7;
 public List<int> tools=new List<int>{2,3};
 public Dictionary<string,HashSet<string>> scenes=new Dictionary<string,HashSet<string>>();
 public PlayerData self;
 public static void Main(){
  for(int n=0;n<=4;n++)for(int bits=0;bits<32;bits++)for(int hearts=0;hearts<=3;hearts++)foreach(int silk in new[]{0,1,6}){
   var d=new PlayerData{nailUpgrades=n,hasHarpoonDash=(bits&1)>0,hasDoubleJump=(bits&2)>0};
   d.UnlockedBaySubmersible=(bits&4)>0;
   d.hasDash=(bits&8)>0;d.hasBrolly=(bits&16)>0;
   d.silkRegenMax=hearts;d.silk=silk;
   var old=new Snapshot(d);
   PracticeRules.Apply(d);
   if(d.silkRegenMax!=Math.Max(1,hearts)||d.silk!=(hearts==0 && silk==0?1:silk))throw new Exception("Silk");
   foreach(bool spell in new[]{false,true})foreach(bool active in new[]{false,true}){
    int lv=active?d.nailUpgrades:n;
    int expected=active && n==4 && spell?3:lv;
    if(PracticeRules.SpellLevel(lv,active && n==4,spell)!=expected ||
       PracticeRules.SpellBase(5+4*lv,active && n==4,spell)!=5+4*expected)throw new Exception("Scaling");
   }
   if(!d.hasDash||!d.hasBrolly||!d.UnlockedBaySubmersible||!d.hasHarpoonDash||!d.hasDoubleJump||d.nailUpgrades!=(n==4?2:n))throw new Exception("Balance");
   old.Restore();
   if(d.silkRegenMax!=hearts||d.silk!=silk)throw new Exception("Silk restore");
   if(d.hasDash!=((bits&8)>0)||d.hasBrolly!=((bits&16)>0)||d.UnlockedBaySubmersible!=((bits&4)>0))throw new Exception("Submersible rollback");
   if(d.nailUpgrades!=n||d.hasHarpoonDash!=((bits&1)>0)||d.hasDoubleJump!=((bits&2)>0))throw new Exception("Restore");
  }
  Console.WriteLine("PASS: 1920 silk, ability, damage and rollback cases");
  var p=new PlayerData();p.self=p;
  var original=p.tools;
  p.scenes["Bay_Armada"]=new HashSet<string>{"armada"};
  var s=new Snapshot(p);
  for(int i=0;i<3;i++){
   p.defeated=true;p.health=0;p.tools.Clear();for(int j=0;j<200;j++)p.tools.Add(j);
   p.tools=new List<int>();p.scenes["Bay_Armada"].Clear();p.scenes.Remove("Bay_Armada");p.self=null;
   s.Restore();
   if(p.defeated||p.health!=7||p.tools!=original||p.tools.Count!=2||p.tools[1]!=3||!p.scenes["Bay_Armada"].Contains("armada")||p.self!=p)throw new Exception();
  }
  Console.WriteLine("PASS: 3 restores, collections, identity, cycles");
 }
}
