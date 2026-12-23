using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Fimbulwinter
{
    public static class HoarfrostHelper
    {
        public static bool IgnoresWeatherAccuracy(Thing caster)
        {
            if (caster == null)
            {
                return false;
            }
            ModExtension_Hoarfrost ext = caster.def.GetModExtension<ModExtension_Hoarfrost>();
            return ext != null && ext.ignoreWeatherAccuracy;
        }

        public static bool HoversOverSnow(Pawn pawn)
        {
            if (pawn == null || pawn.Downed || pawn.Dead)
            {
                return false;
            }
            ModExtension_Hoarfrost ext = pawn.def.GetModExtension<ModExtension_Hoarfrost>();
            return ext != null && ext.hoverIgnoreSnow;
        }

        public static bool IsImmuneToHediff(Pawn pawn, HediffDef hediffDef)
        {
            if (pawn == null || hediffDef == null)
            {
                return false;
            }
            ModExtension_Hoarfrost ext = pawn.def.GetModExtension<ModExtension_Hoarfrost>();
            return ext?.immuneToHediffs != null && ext.immuneToHediffs.Contains(hediffDef);
        }
    }

    // 1. Accuracy unaffected by blizzard/weather due to Hoarfrost's many optical sensors
    [HarmonyPatch(typeof(ShotReport), nameof(ShotReport.HitReportFor))]
    public static class Patch_ShotReport_HitReportFor
    {
        private static readonly AccessTools.StructFieldRef<ShotReport, float> FactorFromWeatherRef =
            AccessTools.StructFieldRefAccess<ShotReport, float>("factorFromWeather");

        [HarmonyPostfix]
        public static void Postfix(Thing caster, ref ShotReport __result)
        {
            if (HoarfrostHelper.IgnoresWeatherAccuracy(caster))
            {
                FactorFromWeatherRef(ref __result) = 1f;
            }
        }
    }

    // 2. Hovering above snow: ignore blizzard/weather move speed penalty in TicksPerMove
    [HarmonyPatch(typeof(Pawn), "TicksPerMove", new Type[] { typeof(bool) })]
    public static class Patch_Pawn_TicksPerMove
    {
        [HarmonyPostfix]
        public static void Postfix(Pawn __instance, ref float __result)
        {
            if (!HoarfrostHelper.HoversOverSnow(__instance) || !__instance.Spawned || __instance.Map == null)
            {
                return;
            }

            if (!__instance.Map.roofGrid.Roofed(__instance.Position))
            {
                float weatherMult = __instance.Map.weatherManager.CurMoveSpeedMultiplier;
                if (weatherMult > 0.01f && weatherMult < 0.999f)
                {
                    __result = Mathf.Clamp(__result * weatherMult, 1f, 450f);
                }
            }
        }
    }

    // 3. Hovering above snow: remove snow depth path cost penalty when moving into snow-covered cells
    [HarmonyPatch(typeof(Pawn_PathFollower), "CostToMoveIntoCell", new Type[] { typeof(Pawn), typeof(IntVec3) })]
    public static class Patch_PawnPathFollower_CostToMoveIntoCell
    {
        [HarmonyPostfix]
        public static void Postfix(Pawn pawn, IntVec3 c, ref float __result)
        {
            if (!HoarfrostHelper.HoversOverSnow(pawn) || pawn.Map == null || !c.InBounds(pawn.Map))
            {
                return;
            }

            Map map = pawn.Map;
            int snowAddOn = WeatherBuildupUtility.MovementTicksAddOn(map.snowGrid.GetCategory(c));
            if (snowAddOn <= 0)
            {
                return;
            }

            // Recompute non-snow cell cost (terrain + things on cell) so we only subtract the snow penalty
            TerrainDef terrain = map.terrainGrid.TerrainAt(c);
            int nonSnowCost = terrain != null ? terrain.pathCost : 0;
            List<Thing> things = map.thingGrid.ThingsListAt(c);
            for (int i = 0; i < things.Count; i++)
            {
                int thingCost = things[i].def.pathCost;
                if (thingCost > nonSnowCost)
                {
                    nonSnowCost = thingCost;
                }
            }

            int excessSnowCost = snowAddOn - nonSnowCost;
            if (excessSnowCost > 0)
            {
                __result = Mathf.Max(1f, __result - excessSnowCost);
            }
        }
    }

    // 4. Visual hover bobbing above its ground shadow (100% thread-safe for parallel pre-render)
    [HarmonyPatch(typeof(PawnRenderer), "ParallelPreRenderPawnAt")]
    public static class Patch_PawnRenderer_ParallelPreRenderPawnAt
    {
        private static readonly AccessTools.FieldRef<PawnRenderer, Pawn> PawnFieldRef =
            AccessTools.FieldRefAccess<PawnRenderer, Pawn>("pawn");

        [HarmonyPrefix]
        public static void Prefix(PawnRenderer __instance, ref Vector3 drawLoc)
        {
            Pawn pawn = PawnFieldRef(__instance);
            if (!HoarfrostHelper.HoversOverSnow(pawn) || !pawn.Spawned)
            {
                return;
            }

            ModExtension_Hoarfrost ext = pawn.def.GetModExtension<ModExtension_Hoarfrost>();
            if (ext == null || ext.hoverBobAmplitude <= 0f)
            {
                return;
            }

            int ticks = Find.TickManager?.TicksGame ?? 0;
            float phase = (ticks * 0.05f * ext.hoverBobSpeed) + (pawn.thingIDNumber * 0.7f);
            float hoverOffset = 0.14f + Mathf.Sin(phase) * ext.hoverBobAmplitude;
            drawLoc.z += hoverOffset;
        }
    }

    // 5. Hide the built-in icicle vent array weapon on Hoarfrost's body (the vents are part of the body sprite; icicles only appear as projectiles)
    [HarmonyPatch(typeof(PawnRenderUtility), nameof(PawnRenderUtility.DrawEquipmentAiming))]
    public static class Patch_PawnRenderUtility_DrawEquipmentAiming
    {
        [HarmonyPrefix]
        public static bool Prefix(Thing eq)
        {
            if (eq != null && eq.def == MSSVDefOf.MSSV_Gun_IcicleVents)
            {
                return false;
            }
            return true;
        }
    }

    // 6. Hediff immunity from the mod extension. Vanilla makeImmuneTo only covers diseases, and weapons add hediffs directly through here.
    [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.AddHediff),
        new Type[] { typeof(Hediff), typeof(BodyPartRecord), typeof(DamageInfo?), typeof(DamageWorker.DamageResult) })]
    public static class Patch_PawnHealthTracker_AddHediff
    {
        [HarmonyPrefix]
        public static bool Prefix(Hediff hediff, Pawn ___pawn)
        {
            return !HoarfrostHelper.IsImmuneToHediff(___pawn, hediff?.def);
        }
    }
}
