using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Fimbulwinter
{
    public class WorkGiver_MaintainCryoCooler : WorkGiver_Scanner
    {
        public override ThingRequest PotentialWorkThingRequest => ThingRequest.ForDef(MSSVDefOf.MSSV_InfiniteCooler);

        public override PathEndMode PathEndMode => PathEndMode.Touch;

        public override bool Prioritized => true;

        public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn)
        {
            return pawn.Map.listerThings.ThingsOfDef(MSSVDefOf.MSSV_InfiniteCooler);
        }

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            if (t == null || t.Faction != pawn.Faction)
            {
                return false;
            }
            if (t.IsForbidden(pawn))
            {
                return false;
            }
            CompCryoMaintenance comp = t.TryGetComp<CompCryoMaintenance>();
            if (comp == null)
            {
                return false;
            }
            if (!forced && !comp.NeedsMaintenance)
            {
                return false;
            }
            if (forced && comp.StabilityPercent >= 0.99f)
            {
                return false;
            }
            return pawn.CanReserve(t, 1, -1, null, forced);
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            return JobMaker.MakeJob(MSSVDefOf.MSSV_Job_MaintainCryoCooler, t);
        }

        public override float GetPriority(Pawn pawn, TargetInfo t)
        {
            CompCryoMaintenance comp = t.Thing?.TryGetComp<CompCryoMaintenance>();
            if (comp == null)
            {
                return 0f;
            }
            if (comp.IsRunaway)
            {
                return 100f;
            }
            return 10f * (1f - comp.StabilityPercent);
        }
    }
}
