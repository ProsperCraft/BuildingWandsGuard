using System.Collections;
using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace ProsperCraft.BuildingWandsGuard;

/// <summary>
/// QP's Building Wands 1.0.2 computes the blocks to fill on the client and sends the list to the server, which places
/// them after checking land claims, reinforcement and inventory, but not range, count, or whether a wand is held.
/// This server-only add-on runs before that handler and drops requests a normal client could not have sent.
/// It does not change or redistribute the original mod.
/// </summary>
public sealed class GuardSystem : ModSystem
{
    public const string HarmonyId="prospercraft.buildingwandsguard";
    public const string TargetType="buildingwands.buildingwandsModSystem";
    public const string TargetMethod="HandleBlockPlacementPacket";
    public const string WandClass="ItemBuildingWand";
    internal static GuardSystem? Instance;

    ICoreServerAPI sapi=null!;
    Harmony? harmony;
    GuardConfig config=new();
    readonly Dictionary<string,long> lastUse=new();
    int refused;

    public override bool ShouldLoad(EnumAppSide side) => side==EnumAppSide.Server;

    public override void StartServerSide(ICoreServerAPI api)
    {
        sapi=api;
        try { config=api.LoadModConfig<GuardConfig>("BuildingWandsGuard.json") ?? new(); }
        catch(Exception ex) { api.Logger.Warning("[WandGuard] Bad config, using defaults: {0}",ex.Message); config=new(); }
        api.StoreModConfig(config,"BuildingWandsGuard.json");
        var target=FindTarget();
        if(target==null)
        {
            api.Logger.Error("[WandGuard] Building Wands handler not found; nothing is guarded. Is buildingwands 1.0.2 installed?");
            return;
        }
        Instance=this;
        harmony=new Harmony(HarmonyId);
        harmony.Patch(target,prefix:new HarmonyMethod(typeof(GuardSystem),nameof(Prefix)));
        api.Event.PlayerDisconnect+=p=>lastUse.Remove(p.PlayerUID);
        api.Logger.Notification("[WandGuard] Active: wand held, <= {0} blocks, within reach + {1}, connected, <= {2} blocks away, {3} ms cooldown.",
            config.MaxBlocks,config.ReachSlack,config.MaxDistance,config.CooldownMs);
    }

    public static MethodInfo? FindTarget() => AccessTools.Method(AccessTools.TypeByName(TargetType),TargetMethod);

    /// <summary>Runs before the wand's own handler. Returning false skips it.</summary>
    public static bool Prefix(IPlayer fromplayer,object networkmessage)
    {
        if(Instance is not { } guard) return true;
        try { return guard.Allow(fromplayer,networkmessage); }
        catch(Exception ex)
        {
            guard.sapi.Logger.Warning("[WandGuard] Check failed, request dropped: {0}",ex.Message);
            return false;
        }
    }

    bool Allow(IPlayer? player,object? packet)
    {
        if(player?.Entity is not { } entity || packet==null) return false;
        if(player.WorldData.CurrentGameMode==EnumGameMode.Creative) return true;
        string? reason=null;
        var slot=player.InventoryManager?.ActiveHotbarSlot;
        if(slot?.Itemstack?.Collectible is not { } held || held.Class!=WandClass) reason="not holding a building wand";
        long now=Environment.TickCount64;
        if(reason==null && lastUse.TryGetValue(player.PlayerUID,out long last) && now-last<config.CooldownMs) reason="used again too quickly";
        if(reason==null)
        {
            var cells=ReadCells(packet);
            var eye=entity.Pos.XYZ.Add(entity.LocalEyePos);
            double reach=player.WorldData.PickingRange;
            reason=cells==null ? "unreadable request" : GuardRules.Check(cells,eye.X,eye.Y,eye.Z,reach,config);
        }
        if(reason==null) { lastUse[player.PlayerUID]=now; return true; }
        refused++;
        if(config.LogRejections) sapi.Logger.Notification("[WandGuard] Refused wand use by {0}: {1} (total refused {2}).",player.PlayerName,reason,refused);
        if(player is IServerPlayer sp) sapi.SendMessage(sp,GlobalConstants.GeneralChatGroup,"Building wand: "+reason+".",EnumChatType.Notification);
        return false;
    }

    static List<Cell>? ReadCells(object packet)
    {
        if(AccessTools.Field(packet.GetType(),"positions")?.GetValue(packet) is not IEnumerable list) return null;
        var cells=new List<Cell>();
        foreach(var o in list) { if(o is not BlockPos p) return null; cells.Add(new Cell(p.X,p.Y,p.Z)); }
        return cells;
    }

    public override void Dispose()
    {
        harmony?.UnpatchAll(HarmonyId);
        if(ReferenceEquals(Instance,this)) Instance=null;
        base.Dispose();
    }
}
