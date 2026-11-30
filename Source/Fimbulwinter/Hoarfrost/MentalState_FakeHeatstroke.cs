using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Fimbulwinter
{
    public class MentalState_FakeHeatstroke : MentalState
    {
        public override bool AllowRestingInBed => false;

        public override RandomSocialMode SocialModeMax() => RandomSocialMode.Off;

        public override void MentalStateTick(int delta)
        {
            base.MentalStateTick(delta);

            if (pawn != null && pawn.Spawned && !pawn.Dead && pawn.IsHashIntervalTick(180, delta))
            {
                if (Rand.Chance(0.55f))
                {
                    MoteMaker.ThrowText(
                        pawn.DrawPos + new Vector3(0f, 0f, 0.45f),
                        pawn.Map,
                        "MSSV_Mote_BurningUp".Translate(),
                        new Color(1f, 0.55f, 0.25f),
                        2.5f);
                }
            }
        }
    }

    public class JobGiver_StripFakeHeatstroke : ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn)
        {
            if (pawn?.apparel == null || pawn.Downed || !pawn.Spawned)
            {
                return null;
            }

            List<Apparel> worn = pawn.apparel.WornApparel;
            if (worn.NullOrEmpty())
            {
                return null;
            }

            // Pick the warmest removable piece of clothing first so the pawn strips off parkas/coats immediately
            Apparel bestToRemove = null;
            float bestColdInsulation = float.MinValue;

            for (int i = 0; i < worn.Count; i++)
            {
                Apparel ap = worn[i];
                if (ap == null || pawn.apparel.IsLocked(ap))
                {
                    continue;
                }

                float coldInsul = ap.GetStatValue(StatDefOf.Insulation_Cold);
                // Prefer outer layers as a tiebreaker
                float score = coldInsul + (ap.def.apparel.LastLayer?.drawOrder ?? 0) * 0.01f;
                if (score > bestColdInsulation)
                {
                    bestColdInsulation = score;
                    bestToRemove = ap;
                }
            }

            if (bestToRemove == null)
            {
                return null;
            }

            Job job = JobMaker.MakeJob(MSSVDefOf.MSSV_Job_StripFakeHeatstroke, bestToRemove);
            job.haulDroppedApparel = false;
            return job;
        }
    }

    public class JobDriver_StripFakeHeatstroke : JobDriver
    {
        private int duration;

        private Apparel TargetApparel => job.GetTarget(TargetIndex.A).Thing as Apparel;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref duration, "duration", 30);
        }

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return true;
        }

        public override void Notify_Starting()
        {
            base.Notify_Starting();
            if (TargetApparel != null)
            {
                // Frantically tear off clothes much faster than normal unequipping
                float baseTicks = TargetApparel.GetStatValue(StatDefOf.EquipDelay) * 60f;
                duration = Mathf.Clamp(Mathf.RoundToInt(baseTicks * 0.4f), 18, 65);
            }
            else
            {
                duration = 25;
            }
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedOrNull(TargetIndex.A);

            Toil waitToil = Toils_General.Wait(duration).WithProgressBarToilDelay(TargetIndex.A);
            if (TargetApparel?.def?.apparel?.soundRemove != null)
            {
                waitToil.PlaySustainerOrSound(TargetApparel.def.apparel.soundRemove);
            }
            yield return waitToil;

            yield return Toils_General.Do(delegate
            {
                Apparel ap = TargetApparel;
                if (ap == null || pawn.apparel == null || !pawn.apparel.WornApparel.Contains(ap))
                {
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }

                if (pawn.apparel.TryDrop(ap, out _))
                {
                    EndJobWith(JobCondition.Succeeded);
                }
                else
                {
                    EndJobWith(JobCondition.Incompletable);
                }
            });
        }
    }
}
