using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace Fimbulwinter
{
    public class JobDriver_MaintainCryoCooler : JobDriver
    {
        private const TargetIndex CoolerInd = TargetIndex.A;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(CoolerInd);
            yield return Toils_Goto.GotoThing(CoolerInd, PathEndMode.Touch);

            CompCryoMaintenance comp = TargetThingA.TryGetComp<CompCryoMaintenance>();
            int workTicks = comp?.Props.maintainWorkTicks ?? 360;

            Toil maintain = Toils_General.Wait(workTicks, CoolerInd)
                .FailOnCannotTouch(CoolerInd, PathEndMode.Touch)
                .WithProgressBarToilDelay(CoolerInd)
                .WithEffect(EffecterDefOf.ConstructMetal, CoolerInd);

            maintain.tickAction = delegate
            {
                pawn.skills?.Learn(SkillDefOf.Construction, 0.05f);
            };
            yield return maintain;

            yield return Toils_General.Do(delegate
            {
                CompCryoMaintenance maintenanceComp = TargetThingA?.TryGetComp<CompCryoMaintenance>();
                maintenanceComp?.PerformMaintenance(pawn);
                SoundDefOf.Building_Complete.PlayOneShot(new TargetInfo(TargetThingA.Position, Map));
            });
        }
    }
}
