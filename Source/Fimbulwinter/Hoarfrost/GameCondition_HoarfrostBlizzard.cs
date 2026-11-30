using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Fimbulwinter
{
    public class GameCondition_HoarfrostBlizzard : GameCondition
    {
        private const float MaxTempOffset = -48f;
        private const float TempRampTicks = 5500f; // Reaches full drop in ~2.2 in-game hours
        private const float SkyGlow = 0.42f;
        private const float MaxSkyLerp = 0.55f;

        private int activeTicks;
        private bool sourceGone;
        private int fadeOutTicks;
        private const int FadeOutDuration = 1200;

        private readonly SkyColorSet HoarfrostSkyColors = new SkyColorSet(
            new Color(0.55f, 0.65f, 0.78f),
            new Color(0.82f, 0.88f, 0.96f),
            new Color(0.42f, 0.52f, 0.65f),
            0.55f);

        public override int TransitionTicks => 1200;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref activeTicks, "activeTicks", 0);
            Scribe_Values.Look(ref sourceGone, "sourceGone", false);
            Scribe_Values.Look(ref fadeOutTicks, "fadeOutTicks", 0);
        }

        public override void GameConditionTick()
        {
            base.GameConditionTick();

            if (!sourceGone)
            {
                activeTicks++;
                if (Find.TickManager.TicksGame % 120 == 0 && !AnyActiveHoarfrostOnMap())
                {
                    sourceGone = true;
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

        private bool AnyActiveHoarfrostOnMap()
        {
            Map map = SingleMap;
            if (map == null)
            {
                return false;
            }

            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p.def == MSSVDefOf.MSSV_Mech_Hoarfrost && !p.Dead)
                {
                    CompHoarfrostBoss comp = p.TryGetComp<CompHoarfrostBoss>();
                    if (comp == null || comp.IsActiveBoss)
                    {
                        conditionCauser = p;
                        return true;
                    }
                }
            }
            return false;
        }

        private float CurrentStrengthFactor()
        {
            float rampUp = Mathf.Clamp01(activeTicks / TempRampTicks);
            if (!sourceGone)
            {
                return rampUp;
            }
            float fadeOut = 1f - Mathf.Clamp01((float)fadeOutTicks / FadeOutDuration);
            return rampUp * fadeOut;
        }

        public override float TemperatureOffset()
        {
            // Immediate noticeable chill (-8C) rapidly plunging down to MaxTempOffset
            float factor = CurrentStrengthFactor();
            float fade = sourceGone ? (1f - Mathf.Clamp01((float)fadeOutTicks / FadeOutDuration)) : Mathf.Clamp01(activeTicks / 400f);
            return Mathf.Lerp(-8f * fade, MaxTempOffset, factor);
        }

        public override float SkyTargetLerpFactor(Map map)
        {
            float ramp = Mathf.Clamp01(activeTicks / 1200f);
            float fade = sourceGone ? (1f - Mathf.Clamp01((float)fadeOutTicks / FadeOutDuration)) : 1f;
            return MaxSkyLerp * ramp * fade;
        }

        public override SkyTarget? SkyTarget(Map map)
        {
            return new SkyTarget(SkyGlow, HoarfrostSkyColors, 1f, 1f);
        }

        public override WeatherDef ForcedWeather()
        {
            return sourceGone ? null : MSSVDefOf.MSSV_HoarfrostBlizzardWeather;
        }

        public override float MinWindSpeed()
        {
            return sourceGone ? 0f : 1.5f;
        }

        public override bool AllowEnjoyableOutsideNow(Map map)
        {
            return false;
        }

        public override string TooltipString
        {
            get
            {
                return base.TooltipString + "\n\n" + "MSSV_HoarfrostTempDropTooltip".Translate(TemperatureOffset().ToStringTemperatureOffset("F0"));
            }
        }
    }
}
