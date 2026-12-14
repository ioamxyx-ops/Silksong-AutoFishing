using System;
using System.Collections.Generic;
using System.Reflection;
class Verify {
 static Type rules,cycle;
 static object c;
 static int n;
 static object Call(string name,params object[] a) {return rules.GetMethod(name).Invoke(null,a);}
 static void Eq(object got,object want) {n++; if(!got.Equals(want))throw new Exception(n+" got "+got+" expected "+want);}
 static void Init(){c=Activator.CreateInstance(cycle,true);}
 static void Step(float t,string state,string want,bool smart=true,bool retry=true,float speed=1,bool fast=false) {
   bool idle=state=="Idle";
   Eq(cycle.GetMethod("Tick").Invoke(c,new object[]{state,!idle,idle,t,speed,smart,retry,fast}).ToString(),want);
 }
 static void Main(){
  var lib=Assembly.LoadFrom("build/AutoFishing.dll");
  rules=lib.GetType("SilksongAutoFishing.Rules");cycle=lib.GetType("SilksongAutoFishing.Cycle");
  foreach(string b in new[]{"Boss","Junk","SnaggedItem","Item","Currency","NoReelbugs","Unknown"})Eq(Call("Ordinary",b),false);
  foreach(string b in new[]{"Flip","Flop","Plop","Roll","Coral"})Eq(Call("Ordinary",b),true);
  foreach(string b in new[]{"Boss","SnaggedItem","Item","Currency","NoReelbugs"})Eq(Call("Replace",b,true,true,true,true),false);
  Eq(Call("Replace","Flip",true,true,true,false),true);
  Eq(Call("Replace","Flip",false,true,true,false),false);
  Eq(Call("Replace","Flip",true,false,true,true),false);
  Eq(Call("Replace","Flip",true,true,false,true),false);
  Eq(Call("Replace","Junk",true,false,false,true),true);
  Eq(Call("Replace","Junk",true,true,true,false),false);
  Eq(Call("Eligible",-1,2,false),true); Eq(Call("Eligible",0,1,false),false);
  Eq(Call("Eligible",1,1,false),true); Eq(Call("Eligible",2,1,true),true);
  Eq(Call("Draw",new List<float>(),.2),-1);Eq(Call("Draw",new List<float>{0,0},.1),-1);
  Eq(Call("Draw",new List<float>{2,1},.66),0);Eq(Call("Draw",new List<float>{2,1},.67),1);
  Init();Step(0,"Idle","Wait");Step(.7f,"Idle","Cast");Step(1,"Caster Throw","Wait");Step(2,"Caster Fishing","Wait");
  Step(3,"Caster Nibble","Wait");Step(4,"Caster Hook","Reel");Step(4.02f,"Caster Attack","Wait");Step(4.11f,"Caster Attack","Reel");
  Step(4.15f,"Caster Attack","Wait");Step(5,"Reel In","Wait");Step(6,"Idle","Wait");Step(7,"Idle","Cast");
  Init();Step(0,"Caster Fishing","Wait");Step(31,"Caster Fishing","Reel");Step(32,"Caster Fishing","Wait");Step(121,"Caster Fishing","Stop");
  Init();Step(0,"Caster Fishing","Wait");Step(31,"Caster Fishing","Wait",true,false);
  Init();Step(0,"Idle","Wait");Step(1,"Idle","Cast");
  for(int i=1;i<=4;i++){Step(2*i,"Idle","Wait");Step(2*i+1,"Idle",i==4?"Stop":"Cast");if(i<4)Eq(cycle.GetField("scale").GetValue(c),new float[]{1,1.25f,.78f,1.5f}[i]);}
  Init();Step(0,"Caster Hook","Reel",true,true,2,true);Step(.02f,"Caster Attack","Reel",true,true,2,true);
  Init();Step(0,"Idle","Wait",false);Step(1,"Idle","Cast",false);Step(2,"Idle","Wait",false);Step(3,"Idle","Cast",false);Step(4,"Idle","Wait",false);Step(5,"Idle","Stop",false);
  Eq(Call("IncludeCast",0,0),1);Eq(Call("IncludeCast",3,1),3);
  Eq(Call("MatchDrop",true,true,false,false,false,3f),true);
  Eq(Call("MatchDrop",true,false,true,false,false,3f),false);
  Eq(Call("MatchDrop",false,false,true,false,false,3f),true);
  Eq(Call("MatchDrop",false,false,false,false,false,3f),false);
  Eq(Call("MatchDrop",true,true,true,true,false,3f),false);
  Eq(Call("MatchDrop",true,true,true,false,true,3f),false);
  Eq(Call("MatchDrop",true,true,true,false,false,16f),false);
  Eq(Call("OldDrop",true,true,false),false);
  Eq(Call("OldDrop",true,false,false),true);
  Eq(Call("OldDrop",true,true,true),true);
  Eq(Call("OldDrop",false,false,true),true);
  Eq(Call("OldDrop",false,false,false),false);
  Eq(Call("QuotaMet",0,20),false);
  Eq(Call("QuotaMet",3,2),false);
  Eq(Call("QuotaMet",3,3),true);
  Eq(Call("QuotaMet",3,4),true);
  Eq(Call("NeedsPickup",0,false),false);
  Eq(Call("NeedsPickup",1,false),true);
  Eq(Call("NeedsPickup",0,true),true);
  Eq(Call("CountsForGoal","","cod"),true);
  Eq(Call("CountsForGoal","cod","cod"),true);
  Eq(Call("CountsForGoal","cod","ray"),false);
  Eq(Call("CountsForGoal","",""),false);
  Eq(Call("DeferStop",true,false),true);
  Eq(Call("DeferStop",true,true),false);
  Eq(Call("DeferStop",false,false),false);
  Eq(Call("TargetAllowed","Flip",true,false),true);
  Eq(Call("TargetAllowed","Flip",false,true),false);
  Eq(Call("TargetAllowed","Junk",false,false),false);
  Eq(Call("TargetAllowed","Junk",false,true),true);
  foreach(string b in new[]{"Boss","SnaggedItem","Item","Currency","NoReelbugs","Unknown"})
    Eq(Call("TargetAllowed",b,true,true),false);
  string[] pool={"ray","cod","cod"};
  Eq(Call("TargetIndex","eel",pool,new[]{true,true,true}),-1);
  Eq(Call("TargetIndex","cod",pool,new[]{true,false,false}),-2);
  Eq(Call("TargetIndex","cod",pool,new[]{true,false,true}),2);
  Eq(Call("TargetIndex","cod",pool,new[]{true,true,true}),1);
  Eq(Call("TargetIndex","cod",new string[0],new bool[0]),-1);
  Console.WriteLine(n+" checks passed");
 }
}





