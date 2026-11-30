using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace Fimbulwinter
{
    public class CompProperties_HoarfrostBoss : CompProperties
    {
        public float psychicTriggerRadius = 5.5f;
        public float psychicEffectRadius = 6.5f;
        public int psychicWaveCooldownTicks = 780;
        public int smokeIntervalTicks = 28;
        public float vialBonusDamage = 55f;
        public float vialLeakRadius = 2.6f;
        public float vialSplashFrostbite = 14f;
        public float vialSplashHypothermia = 0.18f;

        public CompProperties_HoarfrostBoss()
        {
            compClass = typeof(CompHoarfrostBoss);
        }
    }

    public class CompHoarfrostBoss : ThingComp
    {
        private int psychicCooldownTicks;
        private List<int> rupturedVialIndices = new List<int>();
        private bool applyingVialBonusDamage;

        public CompProperties_HoarfrostBoss Props => (CompProperties_HoarfrostBoss)props;

        private Pawn Pawn => parent as Pawn;

        public bool IsActiveBoss
        {
            get
            {
                Pawn pawn = Pawn;
                if (pawn == null || !pawn.Spawned || pawn.Dead)
                {
                    return false;
                }
                CompCanBeDormant dormant = pawn.TryGetComp<CompCanBeDormant>();
                if (dormant != null && !dormant.Awake)
                {
                    return false;
                }
                return true;
            }
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            if (!respawningAfterLoad)
            {
                RecordExistingMissingVials();
            }
            if (IsActiveBoss)
            {
                EnsureBlizzardCondition();
            }
        }

        private void RecordExistingMissingVials()
        {
            Pawn pawn = Pawn;
            if (pawn?.health?.hediffSet == null || MSSVDefOf.MSSV_CryoVial == null)
            {
                return;
            }

            List<BodyPartRecord> allParts = pawn.RaceProps.body.AllParts;
            for (int i = 0; i < allParts.Count; i++)
            {
                BodyPartRecord part = allParts[i];
                if (part.def == MSSVDefOf.MSSV_CryoVial && pawn.health.hediffSet.PartIsMissing(part))
                {
                    if (!rupturedVialIndices.Contains(part.Index))
                    {
                        rupturedVialIndices.Add(part.Index);
                    }
                }
            }
        }

        public override void CompTick()
        {
            base.CompTick();

            Pawn pawn = Pawn;
            if (pawn == null || !pawn.Spawned || pawn.Dead)
            {
                return;
            }

            if (psychicCooldownTicks > 0)
            {
                psychicCooldownTicks--;
            }

            if (!IsActiveBoss)
            {
                return;
            }

            // Ensure sun-blocking smoke & rapid temperature drop condition is active while Hoarfrost lives
            if (pawn.IsHashIntervalTick(120))
            {
                EnsureBlizzardCondition();
            }

            // Emit dark frost-chilled smoke from the top exhaust pipes
            if (Props.smokeIntervalTicks > 0 && pawn.IsHashIntervalTick(Props.smokeIntervalTicks))
            {
                EmitPipeSmoke(pawn);
            }

            // Trigger melee-range psychic "Fake Heatstroke" wave when hostile organic pawns close in
            if (psychicCooldownTicks <= 0 && !pawn.Downed && !pawn.stances.stunner.Stunned && pawn.IsHashIntervalTick(20))
            {
                if (HasHostileTargetInMeleeRange(pawn))
                {
                    TriggerPsychicHeatstrokeWave(pawn);
                }
            }
        }

        private void EnsureBlizzardCondition()
        {
            Map map = parent.Map;
            if (map == null || MSSVDefOf.MSSV_HoarfrostBlizzard == null)
            {
                return;
            }

            GameCondition existing = map.gameConditionManager.GetActiveCondition(MSSVDefOf.MSSV_HoarfrostBlizzard);
            if (existing == null)
            {
                GameCondition cond = GameConditionMaker.MakeConditionPermanent(MSSVDefOf.MSSV_HoarfrostBlizzard);
                cond.conditionCauser = parent;
                map.gameConditionManager.RegisterCondition(cond);
            }
            else if (existing.conditionCauser == null || existing.conditionCauser.Destroyed || (existing.conditionCauser is Pawn p && p.Dead))
            {
                existing.conditionCauser = parent;
            }
        }

        private void EmitPipeSmoke(Pawn pawn)
        {
            Map map = pawn.Map;
            if (map == null)
            {
                return;
            }

            Vector3 drawPos = pawn.DrawPos;
            // Offset upward to match the pipes at the top of the Hoarfrost chassis
            Vector3 leftPipe = drawPos + new Vector3(-0.35f + Rand.Range(-0.12f, 0.12f), 0f, 0.85f + Rand.Range(-0.08f, 0.12f));
            Vector3 rightPipe = drawPos + new Vector3(0.35f + Rand.Range(-0.12f, 0.12f), 0f, 0.85f + Rand.Range(-0.08f, 0.12f));

            FleckMaker.ThrowSmoke(leftPipe, map, Rand.Range(1.2f, 1.9f));
            FleckMaker.ThrowSmoke(rightPipe, map, Rand.Range(1.2f, 1.9f));

            if (Rand.Chance(0.45f))
            {
                FleckMaker.ThrowAirPuffUp(drawPos + new Vector3(Rand.Range(-0.5f, 0.5f), 0f, 0.7f), map);
            }
        }

        private bool HasHostileTargetInMeleeRange(Pawn caster)
        {
            Map map = caster.Map;
            if (map == null)
            {
                return false;
            }

            float radiusSq = Props.psychicTriggerRadius * Props.psychicTriggerRadius;
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn target = pawns[i];
                if (IsValidHeatstrokeVictim(caster, target) && (target.Position - caster.Position).LengthHorizontalSquared <= radiusSq)
                {
                    return true;
                }
            }
            return false;
        }

        public static bool IsValidHeatstrokeVictim(Pawn caster, Pawn target)
        {
            if (target == null || target == caster || !target.Spawned || target.Dead || target.Downed)
            {
                return false;
            }
            if (!target.RaceProps.Humanlike)
            {
                return false;
            }
            if (!caster.HostileTo(target))
            {
                return false;
            }
            if (target.InMentalState && target.MentalStateDef == MSSVDefOf.MSSV_FakeHeatstroke)
            {
                return false;
            }
            if (target.GetStatValue(StatDefOf.PsychicSensitivity) <= 0.01f)
            {
                return false;
            }
            return true;
        }

        public void TriggerPsychicHeatstrokeWave(Pawn caster)
        {
            Map map = caster.Map;
            if (map == null)
            {
                return;
            }

            psychicCooldownTicks = Props.psychicWaveCooldownTicks;

            // Keep the displayed ability cooldown in sync if present
            Ability ability = caster.abilities?.GetAbility(MSSVDefOf.MSSV_PsychicHeatstrokeWave);
            if (ability != null && !ability.OnCooldown)
            {
                ability.StartCooldown(Props.psychicWaveCooldownTicks);
            }

            ApplyPsychicHeatstrokeWave(caster, Props.psychicEffectRadius);
        }

        public static void ApplyPsychicHeatstrokeWave(Pawn caster, float radius)
        {
            Map map = caster.Map;
            if (map == null)
            {
                return;
            }

            if (MSSVDefOf.PsychicPulseGlobal != null)
            {
                MSSVDefOf.PsychicPulseGlobal.PlayOneShot(new TargetInfo(caster.Position, map));
            }

            if (MSSVDefOf.MSSV_Mote_HeatstrokePulse != null)
            {
                MoteMaker.MakeAttachedOverlay(caster, MSSVDefOf.MSSV_Mote_HeatstrokePulse, Vector3.zero, 2.6f);
            }

            if (MSSVDefOf.PsycastAreaEffect != null)
            {
                FleckMaker.Static(caster.Position, map, MSSVDefOf.PsycastAreaEffect, radius * 0.45f);
            }

            float radiusSq = radius * radius;
            List<Pawn> victims = new List<Pawn>();
            IReadOnlyList<Pawn> allPawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < allPawns.Count; i++)
            {
                Pawn target = allPawns[i];
                if (IsValidHeatstrokeVictim(caster, target) && (target.Position - caster.Position).LengthHorizontalSquared <= radiusSq)
                {
                    victims.Add(target);
                }
            }

            for (int i = 0; i < victims.Count; i++)
            {
                Pawn victim = victims[i];
                float sensitivity = Mathf.Clamp(victim.GetStatValue(StatDefOf.PsychicSensitivity), 0.2f, 2.5f);
                int durationTicks = Mathf.RoundToInt(Rand.Range(1100, 1650) * sensitivity);

                bool started = victim.mindState.mentalStateHandler.TryStartMentalState(
                    MSSVDefOf.MSSV_FakeHeatstroke,
                    reason: "MSSV_FakeHeatstrokeReason".Translate(caster.LabelShort),
                    forced: true,
                    forceWake: true,
                    causedByMood: false,
                    otherPawn: caster,
                    transitionSilently: false,
                    causedByDamage: false,
                    causedByPsycast: true);

                if (started && victim.MentalState != null)
                {
                    victim.MentalState.forceRecoverAfterTicks = durationTicks;
                    MoteMaker.ThrowText(victim.DrawPos, map, "MSSV_Mote_FakeHeatstroke".Translate(), new Color(1f, 0.55f, 0.2f), 3.5f);
                    FleckMaker.ThrowMicroSparks(victim.DrawPos, map);
                }
            }
        }

        public override void PostPostApplyDamage(DamageInfo dinfo, float totalDamageDealt)
        {
            base.PostPostApplyDamage(dinfo, totalDamageDealt);

            if (applyingVialBonusDamage)
            {
                return;
            }

            Pawn pawn = Pawn;
            if (pawn == null || pawn.Dead || pawn.MapHeld == null || MSSVDefOf.MSSV_CryoVial == null)
            {
                return;
            }

            List<BodyPartRecord> allParts = pawn.RaceProps.body.AllParts;
            for (int i = 0; i < allParts.Count; i++)
            {
                BodyPartRecord part = allParts[i];
                if (part.def != MSSVDefOf.MSSV_CryoVial)
                {
                    continue;
                }

                if (pawn.health.hediffSet.PartIsMissing(part) && !rupturedVialIndices.Contains(part.Index))
                {
                    rupturedVialIndices.Add(part.Index);
                    OnCryoVialDestroyed(pawn, part, dinfo.Instigator);
                }
            }
        }

        private void OnCryoVialDestroyed(Pawn pawn, BodyPartRecord vialPart, Thing instigator)
        {
            Map map = pawn.MapHeld;
            IntVec3 pos = pawn.PositionHeld;

            if (map != null)
            {
                if (MSSVDefOf.GestatorGlassShattered != null)
                {
                    MSSVDefOf.GestatorGlassShattered.PlayOneShot(new TargetInfo(pos, map));
                }

                MoteMaker.ThrowText(
                    pawn.DrawPos + new Vector3(0f, 0f, 0.5f),
                    map,
                    "MSSV_CryoVialRuptured".Translate(vialPart.LabelCap),
                    new Color(0.55f, 0.9f, 1f),
                    4.2f);

                // Spawn frosty burst flecks
                for (int i = 0; i < 6; i++)
                {
                    FleckMaker.ThrowAirPuffUp(pawn.DrawPos + new Vector3(Rand.Range(-0.9f, 0.9f), 0f, Rand.Range(-0.9f, 0.9f)), map);
                }

                // Leak liquid nitrogen puddles onto the ground around the Hoarfrost
                SpawnLiquidNitrogenLeak(map, pos, pawn);
            }

            // Deal extra shatter/shock damage to the Hoarfrost's core thorax as reward for destroying the vial
            if (!pawn.Dead && Props.vialBonusDamage > 0f)
            {
                applyingVialBonusDamage = true;
                try
                {
                    BodyPartRecord core = pawn.RaceProps.body.corePart;
                    DamageInfo bonusDamage = new DamageInfo(
                        DamageDefOf.Crush,
                        Props.vialBonusDamage,
                        armorPenetration: 1.0f,
                        angle: -1f,
                        instigator: instigator,
                        hitPart: core);
                    bonusDamage.SetIgnoreArmor(true);
                    pawn.TakeDamage(bonusDamage);
                }
                finally
                {
                    applyingVialBonusDamage = false;
                }
            }
        }

        private void SpawnLiquidNitrogenLeak(Map map, IntVec3 center, Pawn hoarfrost)
        {
            if (MSSVDefOf.MSSV_LiquidNitrogen == null)
            {
                return;
            }

            int numCells = GenRadial.NumCellsInRadius(Props.vialLeakRadius);
            for (int i = 0; i < numCells; i++)
            {
                IntVec3 cell = center + GenRadial.RadialPattern[i];
                if (!cell.InBounds(map) || !cell.Walkable(map))
                {
                    continue;
                }

                // Always spawn near center, probabilistic on outer edge for organic puddle shape
                float dist = cell.DistanceTo(center);
                if (dist > 1.5f && !Rand.Chance(0.65f))
                {
                    continue;
                }

                LiquidNitrogenPuddle existing = cell.GetFirstThing<LiquidNitrogenPuddle>(map);
                if (existing != null)
                {
                    existing.RefreshDuration();
                }
                else
                {
                    Thing puddle = ThingMaker.MakeThing(MSSVDefOf.MSSV_LiquidNitrogen);
                    GenSpawn.Spawn(puddle, cell, map);
                }

                // Add fresh frost/snow layer where nitrogen hits
                map.snowGrid.AddDepth(cell, 0.35f);

                // Immediately splash nearby non-mechanoid pawns with serious frostbite
                List<Thing> things = cell.GetThingList(map);
                for (int j = things.Count - 1; j >= 0; j--)
                {
                    if (things[j] is Pawn victim && victim != hoarfrost && !victim.Dead && !victim.RaceProps.IsMechanoid)
                    {
                        LiquidNitrogenPuddle.ApplyLiquidNitrogenFrostbite(victim, hoarfrost, Props.vialSplashFrostbite, Props.vialSplashHypothermia);
                    }
                }
            }
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref psychicCooldownTicks, "psychicCooldownTicks", 0);
            Scribe_Collections.Look(ref rupturedVialIndices, "rupturedVialIndices", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && rupturedVialIndices == null)
            {
                rupturedVialIndices = new List<int>();
            }
        }
    }
}
