using System;
using HarmonyLib;
using UnityEngine;
namespace DeepSpaceAE.GameAdapter;

// Keep the native select -> target -> callbacks path. Only network authorization
// and invalidation are added; this code never edits component tags or pours twice.
internal static class NativeLiquidSelection
{
    internal static GameItem? Source, Terminal;
    internal static VirtualInventory.ItemTile? Hit(GameItem item)
    {
        if(ModEntry.ActiveSession?.IsLiquidEntry(item)!=true || RenderHandler.current==null) return null;
        var tile=RenderHandler.RaycastFindParentElement<VirtualInventory.ItemTile>(Input.mousePosition);
        return tile?.Surface.IsLiquid==true && ReferenceEquals(tile.Item,item)
            && ReferenceEquals(tile.Surface.At(Input.mousePosition),item)?tile:null;
    }
    internal static void Clear() { Source=null; Terminal=null; }
    internal static void EndFor(GameItem? terminal)
    { if(terminal!=null && ReferenceEquals(Terminal,terminal)) { Clear(); ItemSelectHandler.current?.EndSelect(); } }
}
[HarmonyPatch(typeof(ItemSelectHandler),"SelectItem")]
internal static class LiquidSelectionPatch
{
    [HarmonyPostfix]
    private static void Postfix(GameItem __0)
    {
        ModEntry.ActiveSession?.TraceWrenchGesture(__0, null, "select");
        NativeLiquidSelection.Clear(); var tile=NativeLiquidSelection.Hit(__0);
        if(tile!=null) { NativeLiquidSelection.Source=__0; NativeLiquidSelection.Terminal=tile.Surface.Owner; }
    }
}
[HarmonyPatch(typeof(ItemSelectHandler),"OnEventReset")]
internal static class LiquidSelectionResetPatch
{
    [HarmonyPostfix]
    private static void Postfix()=>NativeLiquidSelection.Clear();
}
[HarmonyPatch(typeof(GameItem),nameof(GameItem.Target))]
internal static class LiquidNativeTargetPatch
{
    [HarmonyPrefix]
    private static bool Prefix(GameItem __instance,GameItem __0,out bool __state)
    {
        __state=false; var targetTile=__0==null?null:NativeLiquidSelection.Hit(__0);
        var sourceTerminal=ReferenceEquals(NativeLiquidSelection.Source,__instance)?NativeLiquidSelection.Terminal:null;
        if(sourceTerminal==null && targetTile==null) return true;
        return ModEntry.ActiveSession?.BeginLiquidAction(__instance,__0!,sourceTerminal,targetTile?.Surface.Owner,out __state)==true;
    }
    [HarmonyFinalizer]
    private static Exception? Finalizer(Exception? __exception,bool __state)
    { if(__state) ModEntry.ActiveSession?.EndLiquidAction(__exception); return __exception; }
}
[HarmonyPatch(typeof(WaterHelper),nameof(WaterHelper.TransferLiquid))]
internal static class LiquidNativeTransferPatch
{
    [HarmonyPrefix]
    private static bool Prefix(GameItem __0,GameItem __1,out int? __state)
    {
        __state=LiquidStorage.SplitLimit;
        LiquidStorage.SplitLimit=null;
        bool exact=ReferenceEquals(LiquidStorage.ExactTarget,__1)
            || FluidDrawer.IsDrawer(__1) && ModEntry.ActiveSession?.TerminalPour==true;
        if(!exact) return true;
        int allowed=LiquidStorage.ExactFill(LiquidStorage.Read(__0).Composition,LiquidStorage.Read(__1));
        if(allowed==0) return false;
        LiquidStorage.SplitLimit=allowed;
        return true;
    }
    [HarmonyFinalizer]
    private static void Restore(int? __state)=>LiquidStorage.SplitLimit=__state;
    [HarmonyPostfix]
    private static void Postfix(GameItem __0,GameItem __1,bool __runOriginal)
    { if(__runOriginal) ModEntry.ActiveSession?.LiquidChanged(__0,__1); }
}
[HarmonyPatch(typeof(WaterHelper),nameof(WaterHelper.SplitProportionally))]
internal static class ExactPourAmountPatch
{
    [HarmonyPrefix]
    private static void Prefix(ref int amount)
    {
        if(LiquidStorage.SplitLimit is not int limit) return;
        amount=Math.Min(amount,limit);
        LiquidStorage.SplitLimit=null;
    }
}
[HarmonyPatch(typeof(GameItemElement),nameof(GameItemElement.GetTooltip))]
internal static class LiquidTooltipPatch
{
    [HarmonyPrefix]
    internal static bool Prefix(GameItemElement __instance,ref RichText __result)
    {
        var tile=NativeLiquidSelection.Hit(__instance); if(tile==null) return true;
        __result=tile.GetTooltip(); return false;
    }
}
[HarmonyPatch(typeof(GameItemElement),nameof(GameItemElement.GetTooltipAdvanced))]
internal static class LiquidAdvancedTooltipPatch
{
    [HarmonyPrefix]
    private static bool Prefix(GameItemElement __instance,ref RichText __result)=>LiquidTooltipPatch.Prefix(__instance,ref __result);
}

internal sealed partial class GameSession
{
    internal bool TerminalPour { get; private set; }
    internal bool IsLiquidEntry(GameItem item)=>terminalGrid?.IsLiquid==true && displayedView?.LiquidPolicies.ContainsKey(item)==true;
    internal void LiquidChanged(GameItem source,GameItem target)
    {
        ActivityItemValidated(source); ActivityItemValidated(target);
        InterfaceItemChanged(source); InterfaceItemChanged(target); QueueInterfaces();
        if(openTerminal==null) return;
        if((source.parentInventory!=null && observed.Contains(source.parentInventory))
            || (target.parentInventory!=null && observed.Contains(target.parentInventory)))
        { terminalDirty=true; ScheduleTerminalRefresh(); }
    }
    internal bool BeginLiquidAction(GameItem source,GameItem target,GameItem? sourceTerminal,GameItem? targetTerminal,out bool entered)
    {
        entered=false;
        try
        {
            if(writing || target==null) return false;
            // Native empty droppers draw from their target; all other native tools
            // apply to the target. Preserve the game's own volume/filter semantics.
            bool reverse=WaterHelper.IsFaucet(target) || (target.IsTag(WaterHelper.LIQUID_CONTAINER_TAG)
                && source.IsTag(WaterHelper.LIQUID_CONTAINER_DROPPER_TAG) && WaterHelper.IsEmpty(source));
            void Check(GameItem terminal,GameItem container,bool extract,bool insert)
            {
                var view=Read(terminal);
                if(!ReferenceEquals(openTerminal,terminal) || !view.LiquidPolicies.TryGetValue(container,out var policies))
                    throw new Rejected(UiText.Get("error_item_inaccessible"));
                var tags=PartStorage.Tags(container);
                if((extract && !policies.Exists(p=>p.CanExtract(container.identifier,tags)))
                    || (insert && !policies.Exists(p=>p.CanInsert(container.identifier,tags))))
                    throw new Rejected(UiText.Get("error_liquid_access"));
            }
            if(sourceTerminal!=null) Check(sourceTerminal,source,extract:!reverse,insert:reverse);
            if(targetTerminal!=null)
            {
                var access=TargetAccess(source,target,reverse);
                Check(targetTerminal,target,access.Extract,access.Insert);
            }
            writing=true; TerminalPour=true; entered=true; return true;
        }
        catch(Exception e) { Error(e); return false; }
    }
    private static (bool Extract,bool Insert) TargetAccess(GameItem source,GameItem target,bool reverse)
    {
        if(source.IsTag(WaterHelper.LIQUID_CONTAINER_TAG)) return (reverse,!reverse);
        if(source.IsTag(ChemicalHelper.SOLUBLE_TAG))
        {
            // Native DissolveInto displaces existing liquid if the reagent does not fit.
            bool displaces=ChemicalHelper.GetTotalVolume(source)>WaterHelper.GetFreeCapacity(target)
                && !WaterHelper.IsEmpty(target);
            return (displaces,true);
        }
        if(source.identifier is "water_test_strip" or "aquascan" or "chem_scanner") return (true,false);
        // Purifiers replace components. Other native or mod callbacks have unknown effects.
        return (true,true);
    }
    internal void EndLiquidAction(Exception? error)
    {
        if(error!=null) log.Error("Native liquid action failed: "+Diagnostics.ConsoleText(error.ToString()));
        TerminalPour=false; writing=false; terminalDirty=openTerminal!=null; ScheduleTerminalRefresh(); RefreshPartLater();
    }
}
