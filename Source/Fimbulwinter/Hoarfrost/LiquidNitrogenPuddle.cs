using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Fimbulwinter
{
    public class LiquidNitrogenPuddle : ThingWithComps
    {
        private const int DefaultDurationTicks = 2100; // ~35 seconds
        private const int DamageIntervalTicks = 45;    // ~0.75 seconds
        private const float FrostbiteDamage = 9f;
        private const float HypothermiaGain = 0.085f;

        private int ticksLeft = DefaultDurationTicks;

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            if (!respawningAfterLoad)
            {
                ticksLeft = Rand.Range(DefaultDurationTicks - 250, DefaultDurationTicks + 350);
            }
        }

        public void RefreshDuration()
        {
            ticksLeft = Mathf.Max(ticksLeft, DefaultDurationTicks);
        }

        protected override void Tick()
        {
            base.Tick();

            if (!Spawned || Map == null)
            {
                return;
            }

            ticksLeft--;
            if (ticksLeft <= 0)
            {
                FleckMaker.ThrowAirPuffUp(DrawPos, Map);
                Destroy(DestroyMode.Vanish);
                return;
            }

            // Continuous boiling cryogenic mist visual
            if (this.IsHashIntervalTick(35) && Rand.Chance(0.55f))
            {
                Vector3 pos = DrawPos + new Vector3(Rand.Range(-0.35f, 0.35f), 0f, Rand.Range(-0.35f, 0.35f));
                FleckMaker.ThrowAirPuffUp(pos, Map);
            }

            // Apply serious frostbite and hypothermia to anyone standing in the liquid nitrogen
            if (this.IsHashIntervalTick(DamageIntervalTicks))
            {
                ApplyHazardToCell();
            }
        }

        private void ApplyHazardToCell()
        {
            List<Thing> things = Position.GetThingList(Map);
            for (int i = things.Count - 1; i >= 0; i--)
            {
                if (things[i] is Pawn pawn && !pawn.Dead && !pawn.RaceProps.IsMechanoid)
                {
                    // Hovering pawns float above the puddle
                    ModExtension_Hoarfrost ext = pawn.def.GetModExtension<ModExtension_Hoarfrost>();
                    if (ext != null && ext.hoverIgnoreSnow)
                    {
                        continue;
                    }

                    ApplyLiquidNitrogenFrostbite(pawn, this, FrostbiteDamage, HypothermiaGain);
                }
            }
        }

        public static void ApplyLiquidNitrogenFrostbite(Pawn victim, Thing instigator, float frostbiteAmount, float hypothermiaAmount)
        {
            if (victim == null || victim.Dead || victim.RaceProps.IsMechanoid)
            {
                return;
            }

            // Pick a lower-body or exposed part when available so stepping in liquid nitrogen causes gnarly frostbite
            BodyPartRecord targetPart = null;
            List<BodyPartRecord> parts = victim.health?.hediffSet?.GetNotMissingParts(BodyPartHeight.Bottom, BodyPartDepth.Outside)?.InRandomOrder() != null
                ? new List<BodyPartRecord>(victim.health.hediffSet.GetNotMissingParts(BodyPartHeight.Bottom, BodyPartDepth.Outside))
                : null;

            if (!parts.NullOrEmpty())
            {
                targetPart = parts.RandomElement();
            }

            DamageInfo dinfo = new DamageInfo(
                DamageDefOf.Frostbite,
                frostbiteAmount,
                armorPenetration: 0.55f,
                angle: -1f,
                instigator: instigator,
                hitPart: targetPart);

            victim.TakeDamage(dinfo);

            if (!victim.Dead && hypothermiaAmount > 0f)
            {
                HealthUtility.AdjustSeverity(victim, HediffDefOf.Hypothermia, hypothermiaAmount);
            }

            if (victim.Spawned && victim.Map != null)
            {
                FleckMaker.ThrowAirPuffUp(victim.DrawPos, victim.Map);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref ticksLeft, "ticksLeft", DefaultDurationTicks);
        }

        public override string GetInspectString()
        {
            string baseStr = base.GetInspectString();
            string extra = "MSSV_LiquidNitrogenInspect".Translate(ticksLeft.ToStringTicksToPeriod());
            return baseStr.NullOrEmpty() ? extra : (baseStr + "\n" + extra);
        }
    }
}
