using HarmonyLib;
using RimWorld;
using Verse;

namespace Fimbulwinter.Ragnarok
{
    /// <summary>
    /// Records Cyclical player colonists as they die, so Ragnarok can keep them dead.
    /// Runs on every death in the game, so it bails out early.
    /// </summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class Patch_Pawn_Kill
    {
        public static void Postfix(Pawn __instance)
        {
            if (__instance.Dead) NemesisCarry.NoteDeath(__instance);
            if (!__instance.Dead || __instance.Faction == null || __instance.Faction != Faction.OfPlayerSilentFail) return;
            if (__instance.story?.traits?.HasTrait(MSSVDefOf.MSSV_Cyclic) != true) return;
            GameComponent_Ragnarok.Instance?.RecordCyclicDeath(__instance);
        }
    }
}
