using System;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Fimbulwinter.Ragnarok
{
    /// <summary>
    /// Replaces the vanilla planetkiller game over (a "Main menu" dialog) with the
    /// Ragnarök flow, but only in a game marked as a Ragnarök origin.
    /// </summary>
    [HarmonyPatch(typeof(GameCondition_Planetkiller), "Impact")]
    public static class Patch_Planetkiller_Impact
    {
        public static bool Prefix()
        {
            if (!RagnarokFlow.ShouldTakeOver(out GameComponent_Ragnarok comp)) return true;

            try
            {
                RagnarokFlow.Begin(comp);
                return false;
            }
            catch (Exception ex)
            {
                Log.Error($"[Fimbulwinter] Ragnarok failed, falling back to the vanilla game over: {ex}");
                return true;
            }
        }
    }
}
