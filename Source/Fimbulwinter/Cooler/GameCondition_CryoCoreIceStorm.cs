using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Fimbulwinter
{
    public class GameCondition_CryoCoreIceStorm : GameCondition
    {
        // Continuously drops temperature with no friendly floor until maintained!
        // Starts at -15C and drops an additional -30C per in-game day (60,000 ticks), capped only at physical floor -180C.
        private const float BaseTempDrop = -15f;
        private const float TempDropPerDay = -30f;
        private const float AbsoluteFloorTempOffset = -180f;

        private const float SkyGlow = 0.5f;
        private const float MaxSkyLerp = 0.5f;
        private const int FadeOutDuration = 1800;

        private int runawayTicks;
        private bool resolved;
        private int fadeOutTicks;
        private float peakTempOffset = BaseTempDrop;

        private readonly SkyColorSet StormSkyColors = new SkyColorSet(
            new Color(0.58f, 0.72f, 0.88f),
            new Color(0.84f, 0.91f, 0.98f),
            new Color(0.45f, 0.58f, 0.75f),
            0.6f);

        public override int TransitionTicks => 1500;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref runawayTicks, "runawayTicks", 0);
            Scribe_Values.Look(ref resolved, "resolved", false);
            Scribe_Values.Look(ref fadeOutTicks, "fadeOutTicks", 0);
            Scribe_Values.Look(ref peakTempOffset, "peakTempOffset", BaseTempDrop);
        }

        public override void GameConditionTick()
        {
            base.GameConditionTick();

            if (!resolved)
            {
                runawayTicks++;
                float daysElapsed = runawayTicks / 60000f;
                peakTempOffset = Mathf.Max(AbsoluteFloorTempOffset, BaseTempDrop + TempDropPerDay * daysElapsed);

                if (Find.TickManager.TicksGame % 120 == 0 && !AnyRunawayCoolerOnMap())
                {
                    resolved = true;
                    fadeOutTicks = 0;
                }
            }
            else
            {
                fadeOutTicks++;
                if (fadeOutTicks >= FadeOutDuration)
                {
                    End();
                }
            }
        }

        private bool AnyRunawayCoolerOnMap()
        {
            Map map = SingleMap;
            if (map == null || MSSVDefOf.MSSV_InfiniteCooler == null)
            {
                return false;
            }

            List<Thing> coolers = map.listerThings.ThingsOfDef(MSSVDefOf.MSSV_InfiniteCooler);
            for (int i = 0; i < coolers.Count; i++)
            {
                Thing cooler = coolers[i];
                if (cooler != null && cooler.Spawned && !cooler.Destroyed)
                {
                    CompCryoMaintenance comp = cooler.TryGetComp<CompCryoMaintenance>();
                    if (comp != null && comp.IsRunaway)
                    {
                        conditionCauser = cooler;
                        return true;
                    }
                }
            }
            return false;
        }

        public override float TemperatureOffset()
        {
            if (resolved)
            {
                float fade = 1f - Mathf.Clamp01((float)fadeOutTicks / FadeOutDuration);
                return peakTempOffset * fade;
            }

            float initialRamp = Mathf.Clamp01(runawayTicks / 900f);
            float daysElapsed = runawayTicks / 60000f;
            float target = Mathf.Max(AbsoluteFloorTempOffset, BaseTempDrop + TempDropPerDay * daysElapsed);
            return target * initialRamp;
        }

        public override float SkyTargetLerpFactor(Map map)
        {
            float ramp = Mathf.Clamp01(runawayTicks / 1500f);
            float fade = resolved ? (1f - Mathf.Clamp01((float)fadeOutTicks / FadeOutDuration)) : 1f;
            return MaxSkyLerp * ramp * fade;
        }

        public override SkyTarget? SkyTarget(Map map)
        {
            return new SkyTarget(SkyGlow, StormSkyColors, 1f, 1f);
        }

        public override WeatherDef ForcedWeather()
        {
            return resolved ? null : MSSVDefOf.MSSV_HoarfrostBlizzardWeather;
        }

        public override float MinWindSpeed()
        {
            return resolved ? 0f : 1.6f;
        }

        public override bool AllowEnjoyableOutsideNow(Map map)
        {
            return false;
        }

        public override string TooltipString
        {
            get
            {
                return base.TooltipString + "\n\n" + "MSSV_CryoStormTempDropTooltip".Translate(TemperatureOffset().ToStringTemperatureOffset("F0"));
            }
        }
    }
}
