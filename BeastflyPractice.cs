using System;
using System.Reflection;
using System.Reflection.Emit;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using GlobalEnums;

// Restore objects in place so cached references in the hero, inventory and FSMs stay valid.
sealed class Snapshot : IEqualityComparer<object> {
    public new bool Equals(object a,object b){return ReferenceEquals(a,b);}
    public int GetHashCode(object a){return RuntimeHelpers.GetHashCode(a);}
    readonly HashSet<object> seen;
    readonly List<Action> undo=new List<Action>();
    public Snapshot(params object[] roots){
        seen=new HashSet<object>(this);
        foreach(object root in roots) Visit(root);
    }
    const BindingFlags Fields=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly;
    void Visit(object o){
        if(o==null || o is string || o is UnityEngine.Object || o is Delegate || o is Type || o is MemberInfo) return;
        Type t=o.GetType();
        if(t.IsPrimitive || t.IsEnum || t==typeof(decimal) || t==typeof(IntPtr) || t==typeof(UIntPtr) || !seen.Add(o))return;
        if(seen.Count>150000)throw new InvalidOperationException("Snapshot limit");
        Array a=o as Array;
        if(a!=null){
            Array backup=(Array)a.Clone();
            undo.Add(delegate{Array.Copy(backup,a,a.Length);});
            if(!t.GetElementType().IsPrimitive)foreach(object item in a)Visit(item);
            return;
        }
        if(t.Assembly!=typeof(PlayerData).Assembly && t.Assembly!=typeof(List<>).Assembly && t.Assembly!=typeof(HashSet<>).Assembly)return;
        for(Type c=t;c!=null;c=c.BaseType)foreach(FieldInfo f in c.GetFields(Fields)){
            if(typeof(Delegate).IsAssignableFrom(f.FieldType) || f.FieldType.IsPointer)continue;
            object value=f.GetValue(o);
            if(!t.IsValueType && !f.IsInitOnly)Remember(o,f,value);
            if(!f.FieldType.IsPrimitive && !f.FieldType.IsEnum)Visit(value);
        }
    }
    void Remember(object o,FieldInfo f,object value){undo.Add(delegate{f.SetValue(o,value);});}
    public void Restore(){foreach(Action action in undo)action();}
}

static class PracticeRules {
    public static int SpellLevel(int original,bool maxPractice,bool spell){
        return maxPractice && spell ? 3 : original;
    }
    public static int SpellBase(int original,bool maxPractice,bool spell){
        return maxPractice && spell ? 17 : original;
    }
    public static void Apply(PlayerData data){
        if(data.silkRegenMax==0){
            data.silkRegenMax=1;
            if(data.silk==0)data.silk=1;
        }
        data.UnlockedBaySubmersible=true;
        data.hasDash=true;
        data.hasBrolly=true;
        data.hasHarpoonDash=true;
        data.hasDoubleJump=true;
        if(data.nailUpgrades==4)data.nailUpgrades=2;
    }
}

[BepInPlugin("local.silksong.beastflypractice","Armada Practice","0.4.2")]
public sealed partial class BeastflyPractice:BaseUnityPlugin {
    const string Arena="Bay_Armada";
    enum Stage {Off,Going,Fighting,Returning}
    Stage stage;
    static BeastflyPractice mod;
    static bool Active {get{return mod!=null && mod.stage!=Stage.Off;}}
    ConfigEntry<KeyCode> enter,exit;
    bool menu,leave,ownTransition,ready,unpausing;
    int capturing,skipUntil;
    string origin,gate,notice;
    float until,timer;
    Vector3 position;
    bool facingRight;
    bool originallyMax;
    static bool AdjustSpells {
        get{return Active && mod.originallyMax && mod.stage==Stage.Fighting && mod.gm.sceneName==Arena;}
    }
    static int HitLevel(int level,HitInstance hit){
        return PracticeRules.SpellLevel(level,AdjustSpells,hit.AttackType==AttackTypes.Spell);
    }
    static int AttackBase(int damage,DamageEnemies attack){
        return PracticeRules.SpellBase(damage,AdjustSpells,attack.attackType==AttackTypes.Spell);
    }
    // Only replace the value on the evaluation stack. Never change PlayerData during a hit.
    static IEnumerable<CodeInstruction> SpellScaling(IEnumerable<CodeInstruction> instructions,MethodBase original){
        bool scaling=original.DeclaringType==typeof(HealthManager);
        var upgrades=AccessTools.Field(typeof(PlayerData),"nailUpgrades");
        var damage=AccessTools.PropertyGetter(typeof(PlayerData),"nailDamage");
        int found=0;
        foreach(var op in instructions){
            yield return op;
            if(scaling ? op.opcode==OpCodes.Ldfld && upgrades.Equals(op.operand) :
               (op.opcode==OpCodes.Callvirt || op.opcode==OpCodes.Call) && damage.Equals(op.operand)){
                found++;
                yield return new CodeInstruction(scaling?OpCodes.Ldarg_1:OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(BeastflyPractice),scaling?"HitLevel":"AttackBase"));
            }
        }
        if(found!=1)throw new InvalidOperationException("Unexpected damage calculation in "+original);
    }
    int visit;
    Snapshot snapshot;
    GameManager gm;
    readonly FieldInfo clock=AccessTools.Field(typeof(GameManager),"sessionPlayTimer");
    void Awake(){
        mod=this;
        enter=Config.Bind("Keys","Enter",KeyCode.F6,"Practice");
        exit=Config.Bind("Keys","Exit",KeyCode.F7,"Return");
        Harmony h=new Harmony("local.silksong.beastflypractice");
        var spellPatch=new HarmonyMethod(typeof(BeastflyPractice),"SpellScaling");
        h.Patch(AccessTools.Method(typeof(HealthManager),"ApplyDamageScaling"),null,null,spellPatch);
        h.Patch(AccessTools.Method(typeof(DamageEnemies),"DoDamage",new[]{typeof(GameObject),typeof(bool)}),null,null,spellPatch);
        foreach(string name in new[]{"SaveGame","SaveGameWithAutoSave","SaveGameData","QueueSaveGame","QueueAutoSave","CreateRestorePoint","DoSaveRestorePoint","ClearSaveFile","AwardAchievement","QueueAchievement","QueueAchievementProgress","UpdateAchievementProgress","AwardQueuedAchievements"})
            Hook(h,typeof(GameManager),name,"Block");
        foreach(string name in new[]{"AwardAchievementToPlayer","QueueAchievement","QueueAchievementProgress","UpdateAchievementProgress","AwardQueuedAchievements"})
            Hook(h,typeof(AchievementHandler),name,"Block");
        Hook(h,typeof(GameManager),"BeginSceneTransition","Transition");
        h.Patch(AccessTools.Method(typeof(HeroController),"EnterSceneDreamGate"),
            new HarmonyMethod(typeof(BeastflyPractice),"PlaceBeforeCamera"),
            new HarmonyMethod(typeof(BeastflyPractice),"FinishReturn"));
        Hook(h,typeof(GameManager),"ReturnToMainMenu","Quit");
        Hook(h,typeof(HeroController),"Die","Death");
        h.Patch(AccessTools.Method(typeof(PlayerData),"TakeHealth"),null,new HarmonyMethod(typeof(BeastflyPractice),"Health"));
        if(clock==null)throw new MissingFieldException("sessionPlayTimer");
        h.Patch(AccessTools.Method(typeof(UIManager),"Start"),null,new HarmonyMethod(typeof(BeastflyPractice),"OptionsStarted"));
        Hook(h,typeof(UIManager),"UILeaveOptionsMenu","OptionsLeave");
        Hook(h,typeof(UnityEngine.UI.MenuSelectable),"OnCancel","OptionsCancel");
        ready=true;
        Logger.LogInfo("Armada Practice ready");
    }
    static void Hook(Harmony h,Type type,string name,string prefix){
        int count=0;
        foreach(MethodInfo m in AccessTools.GetDeclaredMethods(type))if(m.Name==name){
            h.Patch(m,new HarmonyMethod(typeof(BeastflyPractice),prefix));count++;
        }
        if(count==0)throw new MissingMethodException(type.Name,name);
    }
    static bool Block(object[] __args){
        if(!Active)return true;
        foreach(object arg in __args){Action<bool> done=arg as Action<bool>;if(done!=null)done(false);}
        return false;
    }
    static IEnumerator Empty(){yield break;}
    static bool Quit(ref IEnumerator __result){
        if(!Active)return true;
        mod.leave=true;__result=Empty();return false;
    }
    static bool Transition(){
        if(!Active || mod.ownTransition)return true;
        mod.leave=true;return false;
    }
    static void Health(PlayerData __instance){
        if(Active && __instance.health<=0){__instance.health=1;mod.leave=true;}
    }
    static bool Death(ref IEnumerator __result){
        if(!Active)return true;
        mod.gm.playerData.health=1;mod.leave=true;__result=Empty();return false;
    }
    void Say(string s){notice=s;until=Time.unscaledTime+4;Logger.LogInfo(s);}
    void OnGUI(){
        if(!ready)return;
        if(Active)GUI.Box(new Rect(12,12,270,30),leave?"Returning...":"Armada practice   |   "+exit.Value+"  Return");
        if(Time.unscaledTime<until)GUI.Box(new Rect(12,50,420,30),notice);
        if(inOptions){ReadOptionsKey();return;}
        if(!menu)return;
        GUILayout.BeginArea(new Rect(Screen.width/2-160,Screen.height/2-105,320,210),GUI.skin.box);
        GUILayout.Label("Armada Practice    /    F8");
        if(GUILayout.Button("Enter     "+enter.Value,GUILayout.Height(36)))capturing=1;
        if(GUILayout.Button("Return   "+exit.Value,GUILayout.Height(36)))capturing=2;
        GUILayout.Label(capturing==0?"Click a binding to change it":"Press a key   /   Esc cancels");
        if(GUILayout.Button("Close")){menu=false;capturing=0;}
        GUILayout.EndArea();
        Event e=Event.current;
        if(capturing!=0 && e.type==EventType.KeyDown && e.keyCode!=KeyCode.None){
            KeyCode k=e.keyCode;
            if(k!=KeyCode.Escape && k!=KeyCode.F8 && k!=(capturing==1?exit:enter).Value){
                (capturing==1?enter:exit).Value=k;
                Config.Save();
            }
            capturing=0;skipUntil=Time.frameCount+2;e.Use();
        }
    }
    static bool ReturningHere(){
        return Active && mod.stage==Stage.Returning && mod.gm.entryGateName=="dreamGate";
    }
    void Place(HeroController hero){
        var body=hero.GetComponent<Rigidbody2D>();
        body.position=position;
        body.linearVelocity=Vector2.zero;
        hero.transform.position=position;
        if(facingRight)hero.FaceRight();else hero.FaceLeft();
        hero.EnableRenderer();
    }
    static void PlaceBeforeCamera(HeroController __instance){
        if(!ReturningHere())return;
        mod.Place(__instance);
        __instance.enterWithoutInput=false;
        mod.Logger.LogInfo("Direct return before camera positioning: "+mod.origin+" "+mod.position);
    }
    static void FinishReturn(HeroController __instance){
        if(!ReturningHere())return;
        __instance.AffectedByGravity(true);
        __instance.EnableRenderer();
        mod.gm.FadeSceneIn();
    }
    void RefreshHud(){
        try{
            var spool=SilkSpool.Instance;
            if(spool)spool.RefreshSilk();
            foreach(var icon in UnityEngine.Object.FindObjectsByType<ToolHudIcon>(FindObjectsSortMode.None))
                if(icon && icon.isActiveAndEnabled)icon.UpdateDisplayInstant();
        }catch(Exception e){Logger.LogWarning(e);}
    }
    IEnumerator CheckArrival(int id,Stage expected,string scene){
        yield return null;
        if(id!=visit || stage!=expected || gm.IsInSceneTransition || gm.sceneName!=scene)yield break;
        RefreshHud();
        float limit=Time.unscaledTime+6f,blocked=0f;
        while(Time.unscaledTime<limit && id==visit && stage==expected && !gm.IsInSceneTransition && gm.sceneName==scene){
            var h=HeroController.instance;
            if(!h || gm.GameState!=GameState.PLAYING || !gm.HasFinishedEnteringScene ||
                h.cState.dead || h.cState.hazardRespawning || h.cState.hazardDeath || h.cState.transitioning){
                blocked=0f;
            }else{
                if(h.CanInput() && !h.controlReqlinquished && h.IsRendererEnabled)yield break;
                if(!h.cState.onGround)blocked=0f;
                else blocked+=Mathf.Min(Time.unscaledDeltaTime,0.1f);
                if(blocked>=(expected==Stage.Fighting?2.5f:0.3f)){
                    Logger.LogWarning("Recovering arrival: "+scene+" input="+h.acceptingInput+" controlReleased="+h.controlReqlinquished+" visible="+h.IsRendererEnabled);
                    h.EnableRenderer();
                    h.RegainControl();
                    yield break;
                }
            }
            yield return null;
        }
    }
    void Update(){
        if(!ready)return;
        if(inOptions){
            if(!page || !page.activeInHierarchy || !optionsOwner || optionsOwner.menuState!=MainMenuState.OPTIONS_MENU)CloseOptions(false);
            else return;
        }
        if(!Active && Input.GetKeyDown(KeyCode.F8)){menu=!menu;capturing=0;}
        bool keys=capturing==0 && Time.frameCount>skipUntil;
        if(!Active){
            if(keys && !menu && Input.GetKeyDown(enter.Value)){try{StartPractice();}catch(Exception ex){Logger.LogError(ex);Say("Practice unavailable - see BepInEx log");}}
            return;
        }
        if(keys && Input.GetKeyDown(exit.Value)){leave=true;menu=false;}
        if(gm.IsInSceneTransition)return;
        if(stage==Stage.Going && gm.sceneName==Arena && gm.HasFinishedEnteringScene){
            stage=Stage.Fighting;
            RefreshHud();
            StartCoroutine(CheckArrival(visit,stage,Arena));
        }
        if(stage==Stage.Fighting && leave){
            if(gm.GameState==GameState.PAUSED){
                if(!unpausing){unpausing=true;gm.StartCoroutine(gm.PauseGameToggle(false));}
                return;
            }
            if(gm.GameState==GameState.PLAYING || gm.GameState==GameState.CUTSCENE){
                stage=Stage.Returning;
                gm.NextSceneWillActivate+=Restore;
                Travel(origin,"dreamGate");
            }
        }
        if(stage==Stage.Returning && gm.sceneName==origin && gm.HasFinishedEnteringScene && gm.GameState==GameState.PLAYING){
            Restore();
            HeroController hero=HeroController.instance;
            gm.entryGateName=gate;
            Place(hero);
            if(!hero.acceptingInput || hero.controlReqlinquished)hero.RegainControl();
            RefreshHud();
            snapshot=null;stage=Stage.Off;leave=false;
            StartCoroutine(CheckArrival(visit,stage,origin));
            Say("Practice ended");
        }
    }
    void StartPractice(){
        gm=GameManager.instance;
        HeroController hero=HeroController.instance;
        if(!gm || !hero || gm.GameState!=GameState.PLAYING || gm.IsInSceneTransition || !gm.HasFinishedEnteringScene ||
            !hero.CanTakeControl() || hero.controlReqlinquished || !hero.IsRendererEnabled || !hero.cState.onGround || hero.cState.dead || string.IsNullOrEmpty(gm.sceneName) || gm.sceneName==Arena){
            Say("Stand on solid ground outside Bay_Armada first");return;
        }
        if((bool)AccessTools.Field(typeof(GameManager),"isSaveGameQueued").GetValue(gm) ||
           (bool)AccessTools.Field(typeof(GameManager),"isAutoSaveQueued").GetValue(gm)){Say("Save pending - try again shortly");return;}
        origin=gm.sceneName;gate=gm.entryGateName;position=hero.transform.position;
        facingRight=hero.cState.facingRight;
        visit++;
        gm.SaveLevelState();
        timer=(float)clock.GetValue(gm);
        snapshot=new Snapshot(gm.playerData,gm.sceneData);
        stage=Stage.Going;leave=false;unpausing=false;
        try{
            Logger.LogInfo("Practice origin="+origin+" subUnlocked="+gm.playerData.UnlockedBaySubmersible+" subLocation="+gm.playerData.BaySubmersibleLocation);
            originallyMax=gm.playerData.nailUpgrades==4;
            PracticeRules.Apply(gm.playerData);
            gm.playerData.BaySubmersibleLocation=BaySubTravelLocations.Armada;
            foreach(string key in new[]{"persistentBools","persistentInts","geoRocks"}){
                object data=AccessTools.Field(typeof(SceneData),key).GetValue(gm.sceneData);
                if(data!=null)((IDictionary)AccessTools.Field(data.GetType(),"scenes").GetValue(data)).Remove(Arena);
            }
            Travel(Arena,"bot_sub");
        }catch(Exception ex){Restore();stage=Stage.Off;Logger.LogError(ex);Say("Could not start practice");}
    }
    void Restore(){
        gm.NextSceneWillActivate-=Restore;
        snapshot.Restore();clock.SetValue(gm,timer);
    }
    void Travel(string scene,string door){
        ownTransition=true;
        try{gm.BeginSceneTransition(new GameManager.SceneLoadInfo{SceneName=scene,EntryGateName=door});}
        finally{ownTransition=false;}
    }
}
