using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace Fimbulwinter
{
    public class CompProperties_HoarfrostPillars : CompProperties
    {
        public ThingDef pillarDef;
        public int pillarCount = 3;
        public float minDistFromColony = 15f;
        /// <summary>Minimum distance between pillars, as a fraction of the shorter map side.</summary>
        public float minSpacingFraction = 0.3f;
        public int absorbedMoteIntervalTicks = 12;

        public CompProperties_HoarfrostPillars()
        {
            compClass = typeof(CompHoarfrostPillars);
        }
    }

    /// <summary>Spawns pillars across the map with the Hoarfrost and absorbs all damage to it while any still stand.</summary>
    public class CompHoarfrostPillars : ThingComp
    {
        private enum PillarPhase : byte
        {
            /// <summary>Loaded from a save made before pillars existed.</summary>
            Unknown,
            Pending,
            Spawned
        }

        private const int PillarCheckIntervalTicks = 15;
        private const float AbsorbedMoteScale = 3f;

        private static readonly Color VulnerableTextColor = new Color(0.55f, 0.9f, 1f);

        private PillarPhase phase = PillarPhase.Pending;
        private List<Thing> pillars = new List<Thing>();
        private int lastPillarCount;
        private int lastAbsorbedMoteTick = -9999;

        public CompProperties_HoarfrostPillars Props => (CompProperties_HoarfrostPillars)props;

        private Pawn Pawn => (Pawn)parent;

        public int StandingPillarCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < pillars.Count; i++)
                {
                    if (IsStanding(pillars[i]))
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        public bool IsImmune => !Pawn.Dead && Pawn.HostileTo(Faction.OfPlayer) && StandingPillarCount > 0;

        public IEnumerable<Thing> StandingPillars
        {
            get
            {
                for (int i = 0; i < pillars.Count; i++)
                {
                    if (IsStanding(pillars[i]))
                    {
                        yield return pillars[i];
                    }
                }
            }
        }

        private bool IsStanding(Thing pillar)
        {
            return pillar != null && pillar.Spawned && pillar.Map == parent.MapHeld;
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            // A Hoarfrost already fighting in an older save must not turn invulnerable halfway through.
            if (respawningAfterLoad && phase == PillarPhase.Unknown)
            {
                phase = PillarPhase.Spawned;
            }
        }

        public override void CompTick()
        {
            base.CompTick();

            if (phase != PillarPhase.Spawned)
            {
                TrySpawnPillars();
            }
            else if (lastPillarCount > 0 && parent.Spawned && parent.IsHashIntervalTick(PillarCheckIntervalTicks))
            {
                CheckPillarsLost();
            }
        }

        private void TrySpawnPillars()
        {
            CompHoarfrostBoss boss = parent.GetComp<CompHoarfrostBoss>();
            if (boss == null || !boss.IsActiveBoss || !Pawn.HostileTo(Faction.OfPlayer))
            {
                return;
            }

            phase = PillarPhase.Spawned;
            pillars = HoarfrostPillarPlacer.SpawnPillars(parent.Map, parent.Faction, Props);
            lastPillarCount = pillars.Count;

            if (pillars.Count == 0)
            {
                Log.Warning("[Fimbulwinter] Found no room for any Hoarfrost pillar, so it will not be immune to damage.");
                return;
            }

            Find.LetterStack.ReceiveLetter(
                "MSSV_LetterLabel_HoarfrostPillars".Translate(),
                "MSSV_Letter_HoarfrostPillars".Translate(parent.LabelShort, pillars.Count),
                LetterDefOf.ThreatBig,
                new LookTargets(pillars));
        }

        private void CheckPillarsLost()
        {
            int count = StandingPillarCount;
            if (count >= lastPillarCount)
            {
                return;
            }

            lastPillarCount = count;
            if (count > 0)
            {
                Messages.Message(
                    "MSSV_Msg_HoarfrostPillarDestroyed".Translate(parent.LabelShort, count),
                    new LookTargets(StandingPillars),
                    MessageTypeDefOf.PositiveEvent);
                return;
            }

            Messages.Message("MSSV_Msg_HoarfrostVulnerable".Translate(parent.LabelShort), parent, MessageTypeDefOf.PositiveEvent);
            MoteMaker.ThrowText(parent.DrawPos, parent.Map, "MSSV_Mote_HoarfrostVulnerable".Translate(), VulnerableTextColor, 4f);
        }

        public override void PostPreApplyDamage(ref DamageInfo dinfo, out bool absorbed)
        {
            base.PostPreApplyDamage(ref dinfo, out absorbed);
            if (absorbed || !IsImmune)
            {
                return;
            }

            absorbed = true;
            ThrowAbsorbedMote();

            // Absorbing here skips Pawn_HealthTracker.PreApplyDamage, which is what tells the lord about the attack.
            // Without this, shooting a staging Hoarfrost would not provoke its assault.
            if (parent.Spawned)
            {
                Pawn.GetLord()?.Notify_PawnDamaged(Pawn, dinfo);
            }
        }

        private void ThrowAbsorbedMote()
        {
            int ticksGame = Find.TickManager.TicksGame;
            if (!parent.Spawned || ticksGame < lastAbsorbedMoteTick + Props.absorbedMoteIntervalTicks)
            {
                return;
            }

            Vector3 loc = parent.DrawPos + new Vector3(Rand.Range(-0.9f, 0.9f), 0f, Rand.Range(0.4f, 1.4f));
            if (!loc.ShouldSpawnMotesAt(parent.Map))
            {
                return;
            }

            lastAbsorbedMoteTick = ticksGame;
            MoteThrown mote = (MoteThrown)ThingMaker.MakeThing(MSSVDefOf.MSSV_Mote_Absorbed);
            mote.exactPosition = loc;
            mote.Scale = AbsorbedMoteScale;
            mote.SetVelocity(Rand.Range(-20f, 20f), 0.8f);
            GenSpawn.Spawn(mote, loc.ToIntVec3(), parent.Map);
        }

        public override void Notify_Killed(Map prevMap, DamageInfo? dinfo = null)
        {
            base.Notify_Killed(prevMap, dinfo);
            for (int i = 0; i < pillars.Count; i++)
            {
                if (pillars[i] != null && !pillars[i].Destroyed)
                {
                    pillars[i].Destroy(DestroyMode.KillFinalize);
                }
            }
            pillars.Clear();
        }

        public override string CompInspectStringExtra()
        {
            return IsImmune ? "MSSV_HoarfrostImmuneInspect".Translate(StandingPillarCount).Resolve() : null;
        }

        public override void PostDrawExtraSelectionOverlays()
        {
            base.PostDrawExtraSelectionOverlays();
            foreach (Thing pillar in StandingPillars)
            {
                GenDraw.DrawLineBetween(parent.TrueCenter(), pillar.TrueCenter(), SimpleColor.Cyan);
            }
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                pillars.RemoveAll(p => p == null || p.Destroyed);
            }
            Scribe_Values.Look(ref phase, "pillarPhase", PillarPhase.Unknown);
            Scribe_Values.Look(ref lastPillarCount, "lastPillarCount", 0);
            Scribe_Collections.Look(ref pillars, "pillars", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                pillars ??= new List<Thing>();
                pillars.RemoveAll(p => p == null);
            }
        }
    }
}
