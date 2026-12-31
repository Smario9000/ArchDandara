using ArchDandara.Game;
using System;

using System.Collections.Generic;
using MelonLoader;

using HarmonyLib;
using UnityEngine;
namespace CampTravel {
internal class Plugin {
    readonly HarmonyLib.Harmony HarmonyInstance = new HarmonyLib.Harmony("ArchDandara.Travel");
    internal static readonly Travel State = new Travel();
    internal static volatile bool Enabled;
    internal static bool Active {
        get {
            if (!Enabled || !SaveSync.IsGameSaveActive || !APSaveProfileService.HasActiveProfile || !GameManager.instance) return false;
            var scene=GameManager.instance.GetCurrentScene();
            return !String.IsNullOrEmpty(scene) && !Travel.Vanilla(scene);
        }
    }
    internal static TeleportList Menu;
    internal static int Building;
    static string notice;
    static float until;
    internal static string Pending;
    static HarmonyMethod Hook(Type type,string method) {
        var mi=AccessTools.Method(type,method);
        return mi==null?null:new HarmonyMethod(mi);
    }
    void Install(Type type,string method,Type hook) {
        HarmonyInstance.Patch(AccessTools.Method(type,method),Hook(hook,"Prefix"),Hook(hook,"Postfix"),null,Hook(hook,"Finalizer"),null);
    }
    internal static void Reset() {
        State.Received.Clear();
        State.Known.Clear();
        Pending=null;
        notice=null;
        until=0;
    }
    internal static void Discover(string scene) {
        if (!Active) return;
        int i=State.Index(scene);
        if (i<0) return;
        State.Known.Add(scene);
        long id=183+i;
        if (!SaveSync.HasCheckedLocation(id) && Souls.Pending.Add(id)) {
            SaveSync.Save();
            Say(State.Label(scene)+" / "+State.Status(scene));
        }
    }
    internal void InstallHooks() {
        Install(typeof(Camp), "Interact", typeof(Interact));
        Install(typeof(Camp), "TouchedFeedback", typeof(Interact));
        Install(typeof(Camp), "JustSpawnedPlayer", typeof(CampSpawn));
        Install(typeof(TeleportList), "UpdateTeleportContent", typeof(BuildMenu));
        Install(typeof(TeleportPointManager), "GetAvailablePoints", typeof(Destinations));
        Install(typeof(TeleportList), "Sleep", typeof(Confirm));
        Install(typeof(Camp), "Spawn", typeof(Arrival));
        Install(typeof(TeleportPointManager), "SaveNewTeleportPoint", typeof(Discovery));
    }
    internal static void Say(string s) {
        notice=s; until=Time.realtimeSinceStartup+3f;
        MelonLogger.Msg("[Camp] "+s);
    }
    internal static string Selected(TeleportList list) {
        if (!list) return null;
        var snap=Traverse.Create(list).Field("currentVerticalScrollSnap").GetValue<UnityEngine.UI.Extensions.VerticalScrollSnap>();
        if (!snap || snap.ChildObjects==null || snap.CurrentPage<0 || snap.CurrentPage>=snap.ChildObjects.Length) return null;
        var child=snap.ChildObjects[snap.CurrentPage];
        if (!child) return null;
        var page=child.GetComponent<TeleportPage>();
        return page ? Traverse.Create(page).Field("sceneId").GetValue<string>() : null;
    }
    static bool Showing {get {return Menu && Menu.isActiveAndEnabled;}}
    internal static void Draw() {
        if (!Active) return;
        bool open=Showing;
        string target=open?Selected(Menu):null;
        bool message=Time.realtimeSinceStartup<until;
        if (target==null && !message) return;
        string line=target==null?"":State.Label(target)+"   /   "+State.Status(target);
        string hint=Travel.Vanilla(target)?"Original game rules":message?notice:"Receive the camp to unlock travel and recovery";
        var skin=new GUIStyle(GUI.skin.label);
        skin.alignment=TextAnchor.MiddleCenter;
        skin.fontSize=Math.Max(11,Math.Min(19,Screen.width/58));
        skin.normal.textColor=Color.white;
        float w=Math.Min(820,Screen.width-8);
        var r=new Rect((Screen.width-w)/2,5,w,76);
        GUI.DrawTexture(r,Texture2D.blackTexture);
        GUI.Label(r,"CAMP    "+line+"\n"+hint,skin);
    }
}
static class BuildMenu {
    static void Prefix(TeleportList __instance) {
        Plugin.Pending=null;
        Plugin.Menu=__instance;
        Plugin.Building++;
    }
    static void Finalizer() {Plugin.Building--;}
}
static class Destinations {
    static void Postfix(TeleportPointManager.PointType __0, ref IList<string> __result) {
        if (!Plugin.Active || Plugin.Building<=0 || __0!=TeleportPointManager.PointType.Camp || __result==null) return;
        var map=MapManager.instance ? MapManager.instance.CurrentMap : null;

        __result=Plugin.State.Choices(__result,id=>map && map.GetRelatedMapRoom(id)!=null);
    }
}
static class Confirm {
    static bool Prefix(TeleportList __instance) {
        if (!Plugin.Active) return true;
        var id=Plugin.Selected(__instance);
        if (Travel.Vanilla(id)) return false;
        if (Plugin.State.CanTravel(id)) {
            Plugin.Pending=id;
            Plugin.Say("Travelling to "+id);
            return true;
        }
        Plugin.Say(id==null?"Wait for a destination":"Locked destination: "+id);
        return false;
    }
}
static class Arrival {
    static void Postfix() {
        if (!Plugin.Active) return;
        var id=GameManager.instance.GetCurrentScene();
        bool arriving=String.Equals(id,Plugin.Pending,StringComparison.OrdinalIgnoreCase);
        Plugin.Pending=null;
        if (!Travel.Vanilla(id) && arriving && Plugin.State.CanTravel(id))
            TeleportPointManager.instance.SaveNewTeleportPoint(id,TeleportPointManager.PointType.Camp);
    }
}
static class Discovery {
    static void Postfix(string __0, TeleportPointManager.PointType __1, bool __result) {
        if (!Plugin.Active || __1!=TeleportPointManager.PointType.Camp) return;
        if (Travel.Vanilla(__0)) return;
        Plugin.Discover(__0);
    }
}
static class Interact {
    static void Prefix() {
        if (Plugin.Active) Plugin.Discover(GameManager.instance.GetCurrentScene());
    }
}
static class CampSpawn {
    internal static bool Locked;
    static void Prefix() {
        Locked=false;
        if (!Plugin.Active) return;
        string scene=GameManager.instance.GetCurrentScene();
        Locked=Plugin.State.Index(scene)>=0 && !Plugin.State.CanTravel(scene);
    }
    static void Finalizer() { Locked=false; }
}
// Only suppress the health and inventory parts of a camp rest. Death recovery,
// save cleanup, weapon reset and the shop continue to use game logic.
[HarmonyPatch(typeof(PlayerController), "RestoreStatus")]
static class CampRecovery {
    static bool Skip() { return CampSpawn.Locked; }
    static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> input, System.Reflection.Emit.ILGenerator generator) {
        var code=new List<CodeInstruction>(input);
        int health=code.FindIndex(c=>c.Calls(AccessTools.Method(typeof(HealthContainer),"ResetState")));
        int inventory=code.FindIndex(c=>c.Calls(AccessTools.Method(typeof(Dandara.Inventory.InventoryManager),"RefillAllToMax")));
        if (health<0 || inventory<health+3 || inventory+1>=code.Count) {
            MelonLogger.Warning("[Camp] Unexpected RestoreStatus layout. Recovery unchanged.");
            return code;
        }
        Guard(code,generator,inventory-2,inventory+1);
        Guard(code,generator,0,health+1);
        return code;
    }
    static void Guard(List<CodeInstruction> code,System.Reflection.Emit.ILGenerator generator,int start,int end) {
        var label=generator.DefineLabel();
        code[end].labels.Add(label);
        code.Insert(start,new CodeInstruction(System.Reflection.Emit.OpCodes.Brtrue,label));
        code.Insert(start,new CodeInstruction(System.Reflection.Emit.OpCodes.Call,AccessTools.Method(typeof(CampRecovery),"Skip")));
    }
}
}
