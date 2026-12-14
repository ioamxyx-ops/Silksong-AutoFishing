using System;
using System.Reflection;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace SilksongAutoFishing {
internal enum Step { Wait, Cast, Reel, Stop }
internal sealed class Cycle {
    public bool pending, hooked;
    public int misses;
    public float scale=1;
    float start, next, ready=-1;
    bool aborting;
    public Step Tick(string state,bool busy,bool can,float now,float speed,bool smart,bool retry,bool fastReel) {
        bool pull=state=="Caster Hook" || state=="Caster Attack";
        if (pull || busy || state.StartsWith("Caster ",StringComparison.Ordinal)) {
            if (!pending) { pending=true; start=now; }
            ready=-1;
            if (now-start>120) return Step.Stop;
            if (pull) {
                hooked=true; misses=0;
                if (now>=next) { next=now+(fastReel ? .035f : .095f)/speed; return Step.Reel; }
            }
            if (retry && !hooked && !aborting && state=="Caster Fishing" && now-start>30) {
                aborting=true; return Step.Reel;
            }
            return Step.Wait;
        }
        if (pending && now-start>120) return Step.Stop;
        if (!can || (pending && now-start<.9f)) { ready=-1; return Step.Wait; }
        if (ready<0) ready=now;
        if (now-ready<.65f/speed) return Step.Wait;
        if (pending && !hooked) {
            if (++misses>=(smart ? 4 : 2)) return Step.Stop;
            if (smart) scale=misses==1 ? 1.25f : misses==2 ? .78f : 1.5f;
        }
        pending=true; hooked=false; aborting=false; start=now; ready=-1;
        return Step.Cast;
    }
}
internal static class Rules {
    public static bool OldDrop(bool previous,bool assigned,bool attemptedNow) {
        return attemptedNow || (previous && !assigned);
    }
    public static bool QuotaMet(int goal,int received) {
        return goal>0 && received>=goal;
    }
    public static bool NeedsPickup(int limit,bool targeted) {return limit>0 || targeted;}
    // A species can occur more than once with different lures.
    public static int TargetIndex(string wanted,string[] ids,bool[] allowed) {
        int result=-1;
        for(int i=0;i<ids.Length;i++) if(ids[i]==wanted) {
            if(allowed[i]) return i;
            result=-2;
        }
        return result;
    }
    public static bool TargetAllowed(string behaviour,bool listed,bool filter) {
        return (Ordinary(behaviour) && listed) || (filter && behaviour=="Junk");
    }
    public static bool CountsForGoal(string targetId,string caughtId) {
        return !string.IsNullOrEmpty(caughtId) && (string.IsNullOrEmpty(targetId) || targetId==caughtId);
    }
    public static bool DeferStop(bool waiting,bool alreadyRequested) {return waiting && !alreadyRequested;}
    public static bool MatchDrop(bool known,bool same,bool fishParent,bool old,bool taken,float distance) {
        return !old && !taken && distance<=15f && (known ? same : fishParent);
    }
    public static int IncludeCast(int attempts,int successes) {return Math.Max(attempts,successes+1);}
    public static bool Ordinary(string b) {
        return b=="Flip" || b=="Plop" || b=="Flop" || b=="Roll" || b=="Coral";
    }
    public static bool Eligible(int required,int equipped,bool ignore) {
        return ignore || required<0 || required==equipped;
    }
    public static bool Replace(string behaviour,bool collected,bool missing,bool prefer,bool clean) {
        if (behaviour=="Junk") return clean;
        return Ordinary(behaviour) && prefer && missing && collected;
    }
    public static int Draw(List<float> weights,double roll) {
        double total=0;
        foreach(float w in weights) total+=w;
        if (total<=0) return -1;
        double r=roll*total;
        for(int i=0;i<weights.Count;i++) if ((r-=weights[i])<0) return i;
        return weights.Count-1;
    }
}
[BepInPlugin("local.silksong.autofishing","AutoFishing","2.1.0")]
public sealed class Plugin : BaseUnityPlugin {
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static readonly FieldInfo target=typeof(HeroController).GetField("toolEventTarget",Flags);
    static readonly FieldInfo selected=typeof(HeroController).GetField("willThrowTool",Flags);
    static readonly MethodInfo throwTool=typeof(HeroController).GetMethod("ThrowTool",Flags,null,new Type[]{typeof(bool)},null);
    static readonly FieldInfo groupField=typeof(ReelbugSource).GetField("reelbugGroup",Flags);
    static readonly FieldInfo special=typeof(ReelbugSource).GetField("caughtReelbugPersistent",Flags);
    static readonly FieldInfo rows=typeof(ReelbugGroup).GetField("reelbugGroup",Flags);
    static FieldInfo fishField,weightField;

    static Plugin self;
    readonly Harmony harmony=new Harmony("local.silksong.autofishing.v2");
    readonly System.Random rnd=new System.Random();
    ConfigEntry<bool> autoBag,smart,retry,background,bite,reel,clean,prefer,world,ignore,complete;
    ConfigEntry<float> speed;
    ConfigEntry<int> goal;
    ConfigEntry<string> species;
    int progress,tab;
    bool finishing;
    string targetLabel="",query="",stopAfter="";
    float started,elapsed;
    readonly Dictionary<string,int> totals=new Dictionary<string,int>();
    readonly Dictionary<string,string> labels=new Dictionary<string,string>();
    readonly List<string> catalog=new List<string>();
    Vector2 fishScroll;
    bool Targeted { get {return !string.IsNullOrEmpty(species.Value);} }
    string GoalText {get{return goal.Value==0 ? "不限" : goal.Value.ToString();}}
    string sessionGoal="不限";
    static string FishName(CollectableItemReelbug item) {
        string name=item.GetCollectionName();
        return string.IsNullOrEmpty(name) ? item.name : name;
    }
    void ReadNames(List<Entry> list) {
        labels.Clear(); catalog.Clear();
        foreach(var e in list) if(!labels.ContainsKey(e.item.name)) {
            labels.Add(e.item.name,FishName(e.item)); catalog.Add(e.item.name);
        }
        catalog.Sort(delegate(string a,string b){return string.Compare(labels[a],labels[b],StringComparison.CurrentCulture);});
        targetLabel=!Targeted ? "任意普通鱼" : labels.ContainsKey(species.Value) ? labels[species.Value] : "目标不可用，请重选";
    }
    void SelectFish(string id) {
        species.Value=id; targetLabel=id=="" ? "任意普通鱼" : labels[id];
        if(id!="") { autoBag.Value=true; complete.Value=false; }
        refresh=0;
    }
    HeroController hero;
    PlayMakerFSM fsm,lure;
    ToolItem rod;
    Vector2 origin;
    bool right,menu,book,oldBg,changedBg,scaled,ordinary,patched,notified,counted;
    Cycle cycle;
    string message="",summary="",details="",place="尚未抛竿",lastState="";
    float until,refresh;
    int casts,landings,initial=-1,gained;
    ReelbugGroup pool;
    Font font;
    Vector2 scroll,scroll2;
    GUIStyle panel,txt,btn,tog,search;
    ConfigEntry<bool> Option(string key,string label,bool def) { return Config.Bind("Fishing",key,def,label); }
    void Awake() {
        self=this;
        goal=Config.Bind("Fishing","BagLimit",0,new ConfigDescription("本次目标入包数，0 不限",new AcceptableValueRange<int>(0,999)));
        species=Config.Bind("Fishing","TargetFish","","目标鱼种内部名称；留空则不限");
        autoBag=Option("AutoBag","自动拾取本竿普通鱼",true);
        smart=Option("SmartCast","空竿后调整距离",true);
        retry=Option("Retry","等待超过 30 秒重抛",true);
        background=Option("Background","失去焦点时继续运行",false);
        bite=Option("Bite","快速咬钩",false);
        reel=Option("Reel","快速收线",false);
        clean=Option("Filter","过滤垃圾",false);
        prefer=Option("Prefer","优先未收集鱼种",false);
        world=Option("World","全地图选鱼",false);
        ignore=Option("IgnoreLure","忽略选鱼时的鱼饵限制",false);
        complete=Option("Stop","当前范围集齐后停止",false);
        speed=Config.Bind("Fishing","Speed",1f,new ConfigDescription("抛竿、收线和等待速度",new AcceptableValueRange<float>(1f,4f)));
        try {
            if(rows==null || !rows.FieldType.IsArray) throw new MissingFieldException("ReelbugGroup.reelbugGroup");
            var row=rows.FieldType.GetElementType();
            fishField=row.GetField("Reelbug",Flags);
            weightField=row.BaseType.GetField("Probability",Flags);
            if (special==null || groupField==null || weightField==null || fishField==null) throw new MissingFieldException();
            harmony.Patch(AccessTools.Method(typeof(ReelbugSource),"GetReelbug"),
                new HarmonyMethod(typeof(Plugin),"BeforePick"),new HarmonyMethod(typeof(Plugin),"AfterPick"));
            harmony.Patch(AccessTools.Method(typeof(CollectableItemPickup),"SetItem"),null,new HarmonyMethod(typeof(Plugin),"Assigned"));
            patched=true;
        } catch(Exception e) { harmony.UnpatchSelf(); Logger.LogError(e); }
        Logger.LogInfo("AutoFishing 2.1.0 ready, fish selection patch: "+patched);
    }
    void OnDestroy() { if(self==this){self=null; harmony.UnpatchSelf();} if(font) Destroy(font); }
    void OnDisable(){ if(cycle!=null) Stop("已关闭"); }
    void OnApplicationFocus(bool focus){ if(!focus && cycle!=null && !background.Value) Stop("切出游戏，已停止"); }
    void Background() {
        if(cycle!=null && background.Value && !changedBg) {
            oldBg=Application.runInBackground; Application.runInBackground=true; changedBg=true;
        } else if ((cycle==null || !background.Value) && changedBg) {
            Application.runInBackground=oldBg; changedBg=false;
        }
    }
    void Stop(string reason) {
        if(cycle!=null) elapsed=Time.time-started;
        finishing=false; stopAfter="";
        cycle=null; lure=null; ordinary=false; deadline=0; expected=null; Background(); message=reason;
        until=Time.realtimeSinceStartup+4; Logger.LogInfo(reason);
    }
    static void BeforePick(ReelbugSource __instance,out bool __state) {
        __state=self && self.cycle!=null && (bool)special.GetValue(__instance);
    }
    static void AfterPick(ReelbugSource __instance,GameObject __0,ref Reelbug __result,bool __state) {
        Plugin p=self;
        if (!p || p.cycle==null || !p.fsm || !__0 || !p.hero) return;
        try {
            var cast=p.fsm.FsmVariables.FindFsmGameObject("Linecaster Lure");
            if (cast==null || !cast.Value || (cast.Value!=__0 && !__0.transform.IsChildOf(cast.Value.transform))) return;
            p.ordinary=false; p.lure=null; p.expected=null; p.identified=false; p.pool=null; p.place="待识别";
            if (!__state && (bool)special.GetValue(__instance)) return;
            ReelbugGroup g=(ReelbugGroup)groupField.GetValue(__instance);
            if (!g) g=GlobalSettings.Reelbugs.GetGroupForMapZone(GameManager.instance.gameMap.GetCurrentMapZone());
            if (!g) return;
            p.pool=g; p.identified=true; p.unknown=0; p.place=g.name; p.refresh=0;
            if (!__result) return;
            foreach(var x in cast.Value.GetComponents<PlayMakerFSM>()) if(x.FsmName=="Control") {p.lure=x;break;}
            Reelbug choice=p.Pick(__result);
            p.ordinary=Rules.Ordinary(choice.GetBehaviour()) && choice.ShowInCollection && choice.GetCollectibleReelbug();
            if(p.ordinary && p.autoBag.Value) {
                p.expected=choice.GetCollectibleReelbug();
                p.before=p.expected.CollectedAmount;
                p.Logger.LogInfo("本竿普通鱼 "+p.expected.name+" / 数量 "+p.before);
            }
            __result=choice;
        } catch(Exception e) { p.Logger.LogError(e); p.Stop("选鱼失败，保留游戏原结果"); }
    }
    sealed class Entry {
        public Reelbug fish; public CollectableItemReelbug item; public float weight;
        public bool Missing {get{return !item.IsListedInCollection();}}
    }
    static void Add(List<Entry> list,Reelbug f,float w) {
        if(!f || !(w>0) || !f.ShowInCollection || !Rules.Ordinary(f.GetBehaviour())) return;
        var item=f.GetCollectibleReelbug(); if(!item) return;
        foreach(var old in list) if(old.item==item && old.fish.GetRequiredLureType()==f.GetRequiredLureType()) {
            old.weight+=w; return;
        }
        list.Add(new Entry{fish=f,item=item,weight=w});
    }
    List<Entry> ListFish(bool all) {
        List<Entry> result=new List<Entry>();
        if(all) {foreach(var f in GlobalSettings.Reelbugs.GetAllReelbugs()) Add(result,f,1);}
        else if(pool) foreach(object row in (Array)rows.GetValue(pool)) if(row!=null)
            Add(result,(Reelbug)fishField.GetValue(row),(float)weightField.GetValue(row));
        return result;
    }
    bool Allowed(Entry e){return Rules.Eligible((int)e.fish.GetRequiredLureType(),PlayerData.instance.LinecasterToolState,ignore.Value);}
    Reelbug Pick(Reelbug original) {
        string b=original.GetBehaviour();
        if ((!Targeted && !prefer.Value && !clean.Value) || (!Rules.Ordinary(b) && b!="Junk")) return original;
        if (b=="Junk" && !clean.Value) return original;
        var item=original.GetCollectibleReelbug();
        if(Targeted) {
            if(!Rules.TargetAllowed(b,item && original.ShowInCollection,clean.Value)) return original;
            if(item && item.name==species.Value) return original;
            var candidates=ListFish(world.Value);
            int index=Rules.TargetIndex(species.Value,
                candidates.ConvertAll<string>(delegate(Entry e){return e.item.name;}).ToArray(),
                candidates.ConvertAll<bool>(Allowed).ToArray());
            if(index>=0) return candidates[index].fish;
            stopAfter=index==-2 ? "目标需要换饵，已保留本竿原结果" : "当前鱼池没有目标鱼，请换钓点";
            return original;
        }
        if (b!="Junk" && (!item || !original.ShowInCollection || !item.IsListedInCollection())) return original;
        var list=ListFish(world.Value);
        list.RemoveAll(delegate(Entry e){return !Allowed(e);});
        bool missing=list.Exists(delegate(Entry e){return e.Missing;});
        if (!Rules.Replace(b,true,missing,prefer.Value,clean.Value)) return original;
        if (prefer.Value && missing) list.RemoveAll(delegate(Entry e){return !e.Missing;});
        int i=Rules.Draw(list.ConvertAll<float>(delegate(Entry e){return e.weight;}),rnd.NextDouble());
        return i<0 ? original : list[i].fish;
    }
    static int Count(List<Entry> list,bool missing) {
        HashSet<CollectableItemReelbug> seen=new HashSet<CollectableItemReelbug>();
        foreach(var e in list) if(!missing || e.Missing) seen.Add(e.item);
        return seen.Count;
    }
    bool RefreshBook() {
        var all=ListFish(true); var local=ListFish(false);
        if(catalog.Count==0 && all.Count>0) ReadNames(all);
        int total=Count(all,false),got=total-Count(all,true);
        if (cycle!=null) { if(initial<0) initial=got; gained=Math.Max(0,got-initial); }
        summary="普通鱼图鉴  "+got+" / "+total+"    本轮新增  "+gained;
        var range=world.Value ? all : local;
        var names=new List<string>();
        int available=0;
        foreach(var e in range) if(e.Missing) {
            bool ok=Allowed(e); if(ok) available++;
            string name=e.item.GetCollectionName();
            if(string.IsNullOrEmpty(name)) name=e.item.name;
            string line=(ok ? "可选    " : "换饵    ")+name;
            if(!names.Contains(line)) names.Add(line);
        }
        details="本次钓点  "+place+"\n";
        if(pool) {
            details+="本池未收集  "+Count(local,true)+" / "+Count(local,false)+"\n";
            if(world.Value) foreach(var e in local) if(e.Missing)
                details+="· "+e.item.GetCollectionName()+"\n";
        }
        if(casts>0) details+="本轮收线成功率  "+(100f*landings/casts).ToString("0")+"%\n";
        details+=(world.Value ? "全地图" : "当前鱼池")+"缺失清单\n";
        details+=range.Count==0 ? "暂无数据，请先成功抛竿入水。" : names.Count==0 ? "已集齐" : string.Join("\n",names.ToArray());
        refresh=Time.unscaledTime+1;
        return !Targeted && range.Count>0 && available==0;
    }
    void Adjust(string state) {
        if (!scaled && state=="Caster Throw Antic" && smart.Value && cycle.scale!=1) {
            var x=fsm.FsmVariables.FindFsmFloat("Throw Velocity X");
            if(x!=null) {x.Value*=cycle.scale; scaled=true;}
        }
        if(!ordinary || !lure || !lure.isActiveAndEnabled) return;
        string phase=lure.ActiveStateName;
        var vars=lure.FsmVariables;
        if(phase=="Wait For Reelbug") {
            var wait=vars.FindFsmFloat("Wait Time");
            if(wait!=null) {
                if(bite.Value) wait.Value=0;
                else if(speed.Value>1) wait.Value=Mathf.Max(0,wait.Value-Time.deltaTime*(speed.Value-1));
            }
            if(bite.Value) {var n=vars.FindFsmInt("Nibbles"); if(n!=null)n.Value=0;}
        }
        if(reel.Value && (phase=="Hooked" || phase=="Attack Start" || phase=="Attack")) {
            var hp=vars.FindFsmInt("Attack HP"); if(hp!=null && hp.Value>1) hp.Value=1;
        }
    }
    static ToolItem FindRod() {
        for(int i=0;i<3;i++) {
            ToolItem t=ToolItemManager.GetBoundAttackTool((AttackToolBinding)i,ToolEquippedReadSource.Active);
            if(t && t.Usage.FsmEventName=="LINECASTER") return t;
        }
        return null;
    }
    static readonly MethodInfo pickup=AccessTools.Method(typeof(CollectableItemPickup),"DoPickupInstant");
    static readonly FieldInfo taken=AccessTools.Field(typeof(CollectableItemPickup),"activatedRead");
    static readonly FieldInfo allowedAt=AccessTools.Field(typeof(CollectableItemPickup),"canPickupTime");
    static void Assigned(CollectableItemPickup __instance) {
        Plugin p=self;
        if(!p || p.cycle==null || !p.autoBag.Value || !p.expected || p.attempted || !__instance) return;
        if(__instance.Item!=p.expected || !__instance.GetComponentInParent<ReelbugEnemy>(true)) return;
        p.fresh=__instance;
        p.Logger.LogInfo("新鱼绑定 "+__instance.GetInstanceID()+" / "+p.expected.name+" / 复用 "+p.existing.Contains(__instance.GetInstanceID()));
    }
    CollectableItemPickup fresh;
    bool attempted;
    string lastReason;
    readonly HashSet<int> existing=new HashSet<int>();
    CollectableItemReelbug expected;
    int before,bagged,unknown;
    float deadline,scanAt;
    bool identified;
    void BeginCast() {
        fresh=null; attempted=false; lastReason=""; expected=null; deadline=0; existing.Clear(); identified=false;
        if(autoBag.Value) foreach(var v in UnityEngine.Object.FindObjectsByType<CollectableItemPickup>(FindObjectsSortMode.None))
            if(v && v.isActiveAndEnabled && v.Item is CollectableItemReelbug && !(bool)taken.GetValue(v)) existing.Add(v.GetInstanceID());
    }
    // Only an actual new drop is eligible. Never grant inventory directly.
    bool AwaitPickup() {
        if(!autoBag.Value || deadline==0) return false;
        if(expected && expected.CollectedAmount>before) {
            bagged++; refresh=0;
            if(Rules.CountsForGoal(species.Value,expected.name)) progress++;
            string key=expected.name;
            if(!totals.ContainsKey(key)) totals.Add(key,0);
            totals[key]++;
            if(initial>=0) RefreshBook();
            Logger.LogInfo("鱼获入包 "+expected.name+" "+before+" -> "+expected.CollectedAmount);
            expected=null; deadline=0; return false;
        }
        if(Time.time>deadline) {
            if(!expected) { deadline=0; return false; }
            Stop("鱼获未入包，请检查落点或背包");
            return true;
        }
        if(Time.time<scanAt) return true;
        scanAt=Time.time+.16f;
        var choices=fresh ? new CollectableItemPickup[]{fresh} : UnityEngine.Object.FindObjectsByType<CollectableItemPickup>(FindObjectsSortMode.None);
        foreach(var v in choices) {
            if(!v) continue;
            var item=v.Item as CollectableItemReelbug;
            if(!item || (expected && expected!=item)) continue;
            bool old=Rules.OldDrop(existing.Contains(v.GetInstanceID()),fresh==v,attempted);
            bool claimed=(bool)taken.GetValue(v);
            float distance=Vector2.Distance(hero.transform.position,v.transform.position);
            string reason=old ? "旧对象或已尝试" : !v.gameObject.activeInHierarchy ? "等待落地" :
                claimed ? "已拾取标记" : CollectableItemPickup.IsPickupPaused ? "暂停拾取" :
                Time.timeAsDouble<(double)allowedAt.GetValue(v) ? "冷却" : distance>15f ? "距离" : "就绪";
            if(reason!=lastReason) { Logger.LogDebug("拾取 "+v.GetInstanceID()+" "+reason);lastReason=reason; }
            if(reason!="就绪" || !Rules.MatchDrop(expected,item==expected,v.GetComponentInParent<ReelbugEnemy>(),old,claimed,distance)) continue;
            if(!v.Item.CanGetMore()) { Stop("鱼获已达持有上限");return true; }
            if(!expected) { expected=item; before=item.CollectedAmount; deadline=Time.time+4; }
            attempted=true;
            Logger.LogInfo("尝试原生拾取 "+v.name+" / "+expected.name);
            pickup.Invoke(v,null);
            break;
        }
        return true;
    }
    void ToggleRun() {
        if(cycle!=null) {
            if(Rules.DeferStop(deadline>0 || (autoBag.Value && expected && cycle.hooked),finishing)) {
                finishing=true; return;
            }
            Stop("已停止自动钓鱼"); return;
        }
        if(target==null || selected==null || throwTool==null || target.FieldType!=typeof(PlayMakerFSM) ||
           selected.FieldType!=typeof(ToolItem)) {Stop("游戏抛竿接口已变更，已禁用自动钓鱼");return;}
        if(Rules.NeedsPickup(goal.Value,Targeted) && !autoBag.Value) {Stop("指定鱼种或数量需要开启自动拾取");return;}
        hero=HeroController.SilentInstance;
        if(!hero || !hero.cState.onGround || hero.cState.isPaused) {Stop("请先站到岸边");return;}
        rod=FindRod();
        if(!rod) {Stop("请先装备鱼竿");return;}
        fsm=(PlayMakerFSM)target.GetValue(hero);
        if(!fsm || selected==null || throwTool==null) {Stop("当前游戏版本不兼容"); return;}
        if(autoBag.Value && (pickup==null || taken==null || allowedAt==null)) {Stop("拾取接口不可用，请关闭自动拾取");return;}
        if(!patched && (Targeted || autoBag.Value || prefer.Value || clean.Value || complete.Value || bite.Value || reel.Value)) {
            Stop("接口不可用，请关闭拾取并选择休闲模式");return;
        }
        origin=hero.transform.position; right=hero.cState.facingRight;
        sessionGoal=GoalText; totals.Clear(); progress=0; started=Time.time; elapsed=0; finishing=false; stopAfter="";
        ReadNames(ListFish(true));
        if(Targeted && !labels.ContainsKey(species.Value)) { Stop("目标鱼种不可用，请在 F9 重新选择");return; }
        pool=null; place="等待入水"; initial=-1; casts=landings=gained=bagged=unknown=0;
        BeginCast();
        if(hero.cState.lineCasterActive) casts=1;
        lastState=""; scaled=notified=counted=false; refresh=0;
        cycle=new Cycle(); RefreshBook(); Background(); Logger.LogInfo("AutoFishing ON");
    }
    void LateUpdate() {
        try {
            if(Input.GetKeyDown(KeyCode.F9)) {menu=!menu;if(menu && Screen.width<910)book=false;}
            if(Input.GetKeyDown(KeyCode.F10)) {book=!book; if(book && Screen.width<910)menu=false; refresh=0;}
            if(Input.GetKeyDown(KeyCode.F8)) ToggleRun();
            if(cycle==null && !book && !menu) return;
            var current=HeroController.SilentInstance;
            if(!current || current!=hero) {pool=null;place="等待入水";summary=details=""; if(cycle==null) {hero=current; catalog.Clear(); labels.Clear(); refresh=0;}}
            if((book || (menu && catalog.Count==0) || (cycle!=null && refresh==0)) && current && Time.unscaledTime>=refresh) RefreshBook();
            if(cycle==null) return;
            Background();
            if(!hero || !fsm || hero!=current || !hero.isActiveAndEnabled || (!Application.isFocused && !background.Value)) {
                Stop("场景或窗口已切换");return;
            }
            var s=hero.cState;
            if(s.dead || s.transitioning || s.hazardDeath || s.hazardRespawning || s.recoiling ||
                s.isInCutsceneMovement || s.facingRight!=right || !s.onGround ||
                Vector2.Distance(origin,hero.transform.position)>.4f) {Stop("移动或受击，已停止");return;}
            if(s.isPaused || Time.timeScale<=0 || !fsm.isActiveAndEnabled) return;
            string state=fsm.ActiveStateName ?? "";
            if(state!=lastState) {
                if(state.StartsWith("Caster ") || state=="Reel In") Logger.LogDebug("Rod: "+state);
                if(!counted && (state=="Reel Vox Hooked" || state=="Reel In")) {
                    var hit=fsm.FsmVariables.FindFsmBool("Linecaster Hooked");
                    if(state=="Reel Vox Hooked" || (hit!=null && hit.Value)) {casts=Rules.IncludeCast(casts,landings);
                        landings++; counted=true; refresh=0;
                        if(autoBag.Value && (expected || !identified)) {deadline=Time.time+(expected ? 13f : 3f);scanAt=Time.time+.7f;}}
                }
                lastState=state;
            }
            Adjust(state);
            bool busy=s.lineCasterActive || s.isToolThrowing;
            if(AwaitPickup()) return;
            if(Rules.QuotaMet(goal.Value,progress)) {Stop("目标完成，已入包 "+progress+" 条");return;}
            if((finishing || stopAfter!="") && !busy && !state.StartsWith("Caster ",StringComparison.Ordinal)) {
                Stop(stopAfter!="" ? stopAfter : "本竿已结束，停止自动钓鱼");return;
            }
            bool can=!busy && hero.CanInput() && hero.CanThrowTool(false);
            Step step=cycle.Tick(state,busy,can,Time.time,speed.Value,smart.Value,retry.Value,reel.Value);
            if(step==Step.Stop){Stop("连续空竿或超时，请检查钓点");return;}
            if(step==Step.Reel) fsm.SendEvent("REEL");
            if(step!=Step.Cast) return;
            if(!rod || FindRod()!=rod) {Stop("装备已变化"); return;}
            if(RefreshBook() && complete.Value && (world.Value || identified)) {
                Stop(details.EndsWith("已集齐") ? "当前范围已集齐" : "当前鱼饵已无缺失鱼种，请换饵或换点");return;
            }
            if(casts>0 && !identified) unknown++;
            if(unknown>=3 && patched && (Targeted || prefer.Value || clean.Value || complete.Value)) {Stop("未识别到普通鱼池，请换钓点");return;}
            if(casts>0 && !pool && !notified) {
                Logger.LogWarning("No standard fish pool detected yet."); notified=true;
            }
            BeginCast();
            lure=null; ordinary=scaled=counted=false;
            object previous=selected.GetValue(hero);
            try {selected.SetValue(hero,rod);throwTool.Invoke(hero,new object[]{false});casts++;refresh=0;}
            finally {selected.SetValue(hero,previous);}
        } catch(Exception ex) {Stop("运行异常，请查看 BepInEx 日志");book=menu=false; Logger.LogError(ex);}
    }
    void Preset(int n) {
        SelectFish(""); goal.Value=0; smart.Value=retry.Value=true;
        bite.Value=reel.Value=clean.Value=n>=1;
        prefer.Value=world.Value=ignore.Value=complete.Value=n==2;
        speed.Value=n==0 ? 1 : 2; refresh=0;
    }
    void Styles() {
        if(txt!=null) return;
        font=Font.CreateDynamicFontFromOSFont(new string[]{"Microsoft YaHei","SimHei","Arial"},16);
        txt=new GUIStyle(GUI.skin.label); btn=new GUIStyle(GUI.skin.button);
        panel=new GUIStyle(GUI.skin.box);tog=new GUIStyle(GUI.skin.toggle);
        foreach(var s in new GUIStyle[]{txt,btn,panel,tog}) {if(font)s.font=font;s.fontSize=16;s.normal.textColor=Color.white;}
        search=new GUIStyle(GUI.skin.textField);
        search.font=txt.font; search.fontSize=16; search.normal.textColor=search.focused.textColor=Color.white;
        btn.onNormal.textColor=new Color(.4f,1f,.88f);
        txt.wordWrap=true;
    }
    void Check(ConfigEntry<bool> opt,string label) {
        bool v=GUILayout.Toggle(opt.Value,label,tog,GUILayout.Height(27));
        if(v!=opt.Value){opt.Value=v;refresh=0;}
    }
    void Shade(Rect r) {
        Color save=GUI.color;
        GUI.color=new Color(.025f,.055f,.09f,.96f);
        GUI.DrawTexture(r,Texture2D.whiteTexture);
        GUI.color=new Color(.24f,.84f,.76f,1f);
        GUI.DrawTexture(new Rect(r.x,r.y,r.width,3),Texture2D.whiteTexture);
        GUI.color=save;
    }
    string Status() {
        if(finishing) return "本竿结束后停止";
        if(deadline>0) return "等待入包";
        if(lastState=="Caster Fishing" || lastState=="Caster Nibble") return "等待咬钩";
        if(lastState=="Caster Hook" || lastState=="Caster Attack" || lastState=="Reel In") return "正在收线";
        return "准备抛竿";
    }
    void SetGoal(int value) {
        goal.Value=Mathf.Clamp(value,0,999);
        if(goal.Value>0) autoBag.Value=true;
    }
    void TargetPage() {
        GUILayout.Label("目标  "+targetLabel+"    入包上限  "+GoalText,txt);
        GUILayout.BeginHorizontal();
        if(GUILayout.Button("−10",btn)) SetGoal(goal.Value-10);
        if(GUILayout.Button("−1",btn)) SetGoal(goal.Value-1);
        if(GUILayout.Button("不限",btn)) SetGoal(0);
        if(GUILayout.Button("+1",btn)) SetGoal(goal.Value+1);
        if(GUILayout.Button("+10",btn)) SetGoal(goal.Value+10);
        GUILayout.EndHorizontal();
        GUILayout.Label("只按实际入包计数。指定鱼种优先于补图鉴。",txt);
        Check(world,"允许跨区域选鱼（可能提前解锁）");
        Check(ignore,"忽略选鱼饵种限制");
        GUILayout.BeginHorizontal();
        GUILayout.Label("搜索",txt,GUILayout.Width(48));
        string q=GUILayout.TextField(query,48,search,GUILayout.Height(30));
        if(q!=query) {query=q;fishScroll=Vector2.zero;}
        if(GUILayout.Button("清空",btn,GUILayout.Width(64))) {query="";fishScroll=Vector2.zero;}
        GUILayout.EndHorizontal();
        if(GUILayout.Button("任意普通鱼",btn)) SelectFish("");
        fishScroll=GUILayout.BeginScrollView(fishScroll);
        if(catalog.Count==0) GUILayout.Label("请进入存档后选择鱼种。",txt);
        foreach(string id in catalog) {
            if(labels[id].IndexOf(query,StringComparison.OrdinalIgnoreCase)<0 && id.IndexOf(query,StringComparison.OrdinalIgnoreCase)<0) continue;
            if(GUILayout.Button((species.Value==id ? "✓  " : "")+labels[id],btn)) SelectFish(id);
        }
        GUILayout.EndScrollView();
    }
    void OnGUI() {
        if(!menu && !book && cycle==null && Time.realtimeSinceStartup>=until) return;
        Styles();
        float w=Mathf.Min(440,Screen.width-20);
        if(cycle!=null || Time.realtimeSinceStartup<until) {
            var bar=new Rect(10,8,w,60); Shade(bar);
            GUI.Box(bar,cycle==null ? message : Status()+"    F8 停止    目标 "+progress+" / "+sessionGoal+"\\n抛竿 "+casts+"    收线 "+landings+"    入包 "+bagged+"    新增 "+gained,panel);
        }
        if(menu) {
            var area=new Rect(10,76,w,Mathf.Min(600,Screen.height-88)); Shade(area);
            GUILayout.BeginArea(area,panel);
            GUILayout.Label("自动钓鱼   2.1.0     F9 收起     F10 图鉴",txt);
            tab=GUILayout.Toolbar(tab,new string[]{"挂机设置","鱼种与数量","本轮统计"},btn);
            bool enabledBefore=GUI.enabled;
            GUI.enabled=enabledBefore && (cycle==null || tab==2);
            if(cycle!=null && tab!=2) GUILayout.Label("按 F8 停止后可修改设置",txt);
            if(tab==1) TargetPage();
            else {
                scroll=GUILayout.BeginScrollView(scroll);
                if(tab==0) {
                    GUILayout.BeginHorizontal();
                    if(GUILayout.Button("休闲",btn)) Preset(0);
                    if(GUILayout.Button("效率",btn)) Preset(1);
                    if(GUILayout.Button("毕业",btn)) Preset(2);
                    GUILayout.EndHorizontal();
                    GUILayout.Label("切换预设将清除目标。毕业模式可跨区域。",txt);
                    bool lockBag=Rules.NeedsPickup(goal.Value,Targeted) && autoBag.Value;
                    bool prev=GUI.enabled;
                    GUI.enabled=prev && !lockBag;
                    Check(autoBag,lockBag ? "自动拾取（指定鱼种或数量时必开）" : "自动拾取本竿普通鱼");
                    GUI.enabled=prev;
                    Check(smart,"空竿后调整距离");Check(retry,"等待 30 秒后重抛");
                    Check(background,"允许后台运行（游戏暂停时等待）");
                    Check(bite,"快速咬钩");Check(reel,"快速收线");Check(clean,"过滤垃圾");
                    Check(prefer,"优先未收集鱼种");Check(world,"全地图候选池");Check(ignore,"忽略选鱼饵种限制");
                    if(!Targeted) Check(complete,"可选鱼种集齐后停止");
                    GUILayout.Label("速度  "+speed.Value.ToString("0.0")+" ×",txt);
                    float value=GUILayout.HorizontalSlider(speed.Value,1f,4f);
                    if(Mathf.Abs(value-speed.Value)>.01f) speed.Value=Mathf.Round(value*10)/10;
                    GUILayout.Label(patched ? "设置自动保存。F8 开始或停止。" : "选鱼接口不可用，请关闭自动拾取。",txt);
                } else {
                    float sec=cycle==null ? elapsed : Time.time-started;
                    GUILayout.Label("时长  "+(int)(sec/60)+" 分 "+(int)(sec%60)+" 秒     入包 "+bagged+" 条",txt);
                    GUILayout.Label("抛竿 "+casts+"    收线 "+landings+"    新增 "+gained,txt);
                    GUILayout.Label("目标进度  "+progress+" / "+sessionGoal+"    每小时 "+(sec<60 ? "统计中" : (bagged*3600/sec).ToString("0")+" 条"),txt);
                    foreach(var entry in totals) GUILayout.Label((labels.ContainsKey(entry.Key)?labels[entry.Key]:entry.Key)+"    × "+entry.Value,txt);
                }
                GUILayout.EndScrollView();
            }
            GUI.enabled=enabledBefore;
            GUILayout.EndArea();
        }
        if(book && (!menu || Screen.width>=910)) {
            var r=new Rect(Screen.width-w-10,76,w,Mathf.Min(540,Screen.height-88));Shade(r);
            GUILayout.BeginArea(r,panel);
            GUILayout.Label("F10  鱼类图鉴",txt);
            GUILayout.Label(summary,txt);
            scroll2=GUILayout.BeginScrollView(scroll2);
            GUILayout.Label(details,txt);GUILayout.EndScrollView();GUILayout.EndArea();
        }
    }
}
}
