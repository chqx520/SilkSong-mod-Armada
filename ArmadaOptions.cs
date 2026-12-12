using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using GlobalEnums;

public sealed partial class BeastflyPractice {
    UIManager optionsOwner;
    MenuScreen options;
    GameObject content,controls,page;
    MenuButton armada,entryKey,exitKey,back;
    Text title;
    readonly Text[] help=new Text[5];
    string previousTitle;
    bool inOptions;
    int captureFrame;
    EventSystem suspended;
    bool previousNavigation;

    static void OptionsStarted(UIManager __instance){
        if(mod==null || !__instance.optionsMenuScreen)return;
        try {mod.InstallOptions(__instance);}
        catch(Exception ex){mod.Logger.LogError(ex);}
    }
    static bool OptionsLeave(){
        if(mod==null || !mod.inOptions)return true;
        mod.BackToOptions();
        return false;
    }
    static bool OptionsCancel(MenuSelectable __instance){
        if(mod==null || !mod.inOptions || !mod.page || !__instance.transform.IsChildOf(mod.page.transform))return true;
        mod.BackToOptions();
        return false;
    }
    void InstallOptions(UIManager ui){
        if(armada && optionsOwner==ui)return;
        optionsOwner=ui;
        options=ui.optionsMenuScreen;
        content=options.transform.Find("Content").gameObject;
        controls=options.transform.Find("Controls").gameObject;
        title=options.transform.Find("Title").GetComponent<Text>();
        var template=content.transform.Find("GameOptions");
        var list=options.GetComponent<MenuButtonList>();
        var field=AccessTools.Field(typeof(MenuButtonList),"entries");
        var old=(Array)field.GetValue(list);
        Type item=old.GetType().GetElementType();
        var select=AccessTools.Field(item,"selectable");
        int index=old.Length;
        for(int i=0;i<old.Length;i++){
            var b=select.GetValue(old.GetValue(i)) as Selectable;
            if(b && b.name=="KeyboardOptionsButton"){index=i+1;break;}
            if(b==options.backButton){index=i;break;}
        }
        page=new GameObject("ArmadaSettings",typeof(RectTransform));
        page.SetActive(false);
        var rt=(RectTransform)page.transform;
        rt.SetParent(options.transform,false);
        rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(.5f,.5f);
        rt.sizeDelta=new Vector2(1800,800);
        entryKey=NewRow(template,rt,"EnterPractice",296,delegate{Capture(1);});
        exitKey=NewRow(template,rt,"ExitPractice",176,delegate{Capture(2);});
        back=NewRow(template,rt,"Back",-359,BackToOptions);
        Label(back).text="返回";
        Wire(entryKey,back,exitKey);Wire(exitKey,entryKey,back);Wire(back,exitKey,entryKey);
        for(int i=0;i<help.Length;i++){
            var line=new GameObject("ArmadaHelp"+i,typeof(RectTransform),typeof(Text)).GetComponent<Text>();
            line.transform.SetParent(rt,false);
            line.raycastTarget=false;
            line.rectTransform.sizeDelta=new Vector2(1560,60);
            line.rectTransform.anchoredPosition=new Vector2(0,49-70*i);
            line.font=Label(entryKey).font;
            line.color=Color.white;
            line.alignment=TextAnchor.MiddleCenter;
            line.fontSize=34;line.resizeTextForBestFit=true;
            line.resizeTextMinSize=22;line.resizeTextMaxSize=34;
            help[i]=line;
        }
        armada=NewRow(template,content.transform,"Armada",0,OpenOptions);
        Label(armada).text="Armada";
        var next=Array.CreateInstance(item,old.Length+1);
        Array.Copy(old,next,index);
        Array.Copy(old,index,next,index+1,old.Length-index);
        object row=Activator.CreateInstance(item,true);
        select.SetValue(row,armada);
        AccessTools.Field(item,"alsoAffectParent").SetValue(row,true);
        AccessTools.Field(item,"forceEnable").SetValue(row,true);
        next.SetValue(row,index);
        field.SetValue(list,next);
        if((bool)AccessTools.Field(typeof(MenuButtonList),"started").GetValue(list))
            AccessTools.Method(typeof(MenuButtonList),"SetupActive").Invoke(list,null);
        DrawOptions(null);
        Logger.LogInfo("Armada installed in Options at index "+index+"; "+next.Length+" entries");
    }
    static Text Label(MenuButton b){return b.GetComponentInChildren<Text>(true);}
    MenuButton NewRow(Transform template,Transform parent,string name,float y,UnityAction click){
        var row=(RectTransform)Instantiate(template,parent,false);
        row.name=name;
        var button=row.GetComponentInChildren<MenuButton>(true);
        button.name=name+"Button";
        foreach(var loc in row.GetComponentsInChildren<AutoLocalizeTextUI>(true)){
            loc.enabled=false;Destroy(loc);
        }
        var trigger=button.GetComponent<EventTrigger>();
        if(trigger)trigger.triggers.Clear();
        button.OnSubmitPressed=new UnityEvent();
        button.OnSubmitPressed.AddListener(click);
        if(parent==page.transform){
            row.anchorMin=row.anchorMax=row.pivot=new Vector2(.5f,.5f);
            row.sizeDelta=new Vector2(1700,100);
            row.anchoredPosition=new Vector2(0,y);
        }
        button.interactable=true;
        button.gameObject.SetActive(true);row.gameObject.SetActive(true);
        return button;
    }
    static void Wire(MenuButton b,MenuButton up,MenuButton down){
        b.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnUp=up,selectOnDown=down};
    }
    void OpenOptions(){
        if(inOptions)return;
        menu=false;capturing=0;
        inOptions=true;
        previousTitle=title.text;
        title.text="Armada";
        content.SetActive(false);controls.SetActive(false);page.SetActive(true);
        DrawOptions(null);
        StartCoroutine(SelectAfterLayout(entryKey,true));
    }
    System.Collections.IEnumerator SelectAfterLayout(MenuButton button,bool inside){
        yield return null;
        if(!button || !button.isActiveAndEnabled || inOptions!=inside || !optionsOwner ||
           optionsOwner.menuState!=MainMenuState.OPTIONS_MENU)yield break;
        button.Select();
    }
    void Capture(int target){
        if(capturing!=0 || Time.frameCount<=skipUntil)return;
        captureFrame=Time.frameCount;
        capturing=target;
        suspended=EventSystem.current;
        if(suspended){previousNavigation=suspended.sendNavigationEvents;suspended.sendNavigationEvents=false;}
        DrawOptions(null);
    }
    void EndCapture(){
        int target=capturing;
        if(suspended)suspended.sendNavigationEvents=previousNavigation;
        suspended=null;capturing=0;skipUntil=Time.frameCount+2;
        if(inOptions && target!=0)StartCoroutine(RestoreFocus(target==1?entryKey:exitKey));
    }
    System.Collections.IEnumerator RestoreFocus(MenuButton button){
        yield return null;
        if(!inOptions || capturing!=0 || !button || !button.isActiveAndEnabled || !EventSystem.current)yield break;
        // OnSubmit force-deselects the visual cursor even when the EventSystem still holds the button.
        EventSystem.current.SetSelectedGameObject(null);
        EventSystem.current.SetSelectedGameObject(button.gameObject);
    }
    void BackToOptions(){
        if(capturing!=0){EndCapture();DrawOptions(null);return;}
        CloseOptions(true);
    }
    void CloseOptions(bool select){
        EndCapture();inOptions=false;
        if(!options || !page)return;
        page.SetActive(false);title.text=previousTitle;
        content.SetActive(true);controls.SetActive(true);
        if(select)StartCoroutine(SelectAfterLayout(armada,false));
    }
    void DrawOptions(string hint){
        Label(entryKey).text="进入练习    "+(capturing==1?"请按键":KeyName(enter.Value));
        Label(exitKey).text="退出练习    "+(capturing==2?"请按键":KeyName(exit.Value));
        foreach(var line in help)line.font=Label(entryKey).font;
        help[0].text=capturing==0?"站稳后按进入键，挑战登船前的舰队连战。":"";
        help[1].text=capturing==0?"按退出键返回原处，恢复练习前的装备和消耗。":"";
        help[2].text=hint ?? (capturing!=0?"按下新的快捷键，或按 Esc 取消。":"练习时临时补齐冲刺、滑翔、飞针冲刺、二段跳和丝之心。");
        help[3].text=capturing==0?"考虑到平衡，练习时会降低过高的伤害。":"";
        help[4].text=capturing==0?"敬请期待 Armada 的新版本！":"";
    }
    static string KeyName(KeyCode k){
        return k>=KeyCode.Alpha0 && k<=KeyCode.Alpha9?((int)k-(int)KeyCode.Alpha0).ToString():k.ToString();
    }
    void ReadOptionsKey(){
        Event e=Event.current;
        if(capturing==0 || Time.frameCount<=captureFrame || e.type!=EventType.KeyDown || e.keyCode==KeyCode.None)return;
        var k=e.keyCode;e.Use();
        ApplyOptionsKey(k);
    }
    void ApplyOptionsKey(KeyCode k){
        if(!inOptions || capturing==0)return;
        if(k==KeyCode.Escape){BackToOptions();return;}
        if(k==KeyCode.F8 || k==(capturing==1?exit:enter).Value){
            DrawOptions("该键已占用，请选择其他按键。按 Esc 取消。");return;
        }
        (capturing==1?enter:exit).Value=k;
        EndCapture();Config.Save();DrawOptions(null);
    }
}
