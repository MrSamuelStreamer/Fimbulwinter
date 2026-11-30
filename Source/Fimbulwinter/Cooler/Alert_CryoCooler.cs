using System.Collections.Generic;
using RimWorld;
using Verse;

namespace Fimbulwinter
{
    public class Alert_CryoCoolerRunaway : Alert_Critical
    {
        private readonly List<Thing> runawayCoolers = new List<Thing>();

        public Alert_CryoCoolerRunaway()
        {
            defaultLabel = "MSSV_Alert_CryoCoolerRunaway".Translate();
            defaultExplanation = "MSSV_Alert_CryoCoolerRunawayDesc".Translate();
        }

        private List<Thing> RunawayCoolers()
        {
            runawayCoolers.Clear();
            if (MSSVDefOf.MSSV_InfiniteCooler == null)
            {
                return runawayCoolers;
            }

            List<Map> maps = Find.Maps;
            for (int m = 0; m < maps.Count; m++)
            {
                List<Thing> coolers = maps[m].listerThings.ThingsOfDef(MSSVDefOf.MSSV_InfiniteCooler);
                for (int i = 0; i < coolers.Count; i++)
                {
                    Thing t = coolers[i];
                    if (t.Faction == Faction.OfPlayer)
                    {
                        CompCryoMaintenance comp = t.TryGetComp<CompCryoMaintenance>();
                        if (comp != null && comp.IsRunaway)
                        {
                            runawayCoolers.Add(t);
                        }
                    }
                }
            }
            return runawayCoolers;
        }

        public override AlertReport GetReport()
        {
            return AlertReport.CulpritsAre(RunawayCoolers());
        }
    }

    public class Alert_CryoCoolerNeedsMaintenance : Alert
    {
        private readonly List<Thing> dueCoolers = new List<Thing>();

        public Alert_CryoCoolerNeedsMaintenance()
        {
            defaultLabel = "MSSV_Alert_CryoCoolerMaintenance".Translate();
            defaultExplanation = "MSSV_Alert_CryoCoolerMaintenanceDesc".Translate();
            defaultPriority = AlertPriority.High;
        }

        private List<Thing> DueCoolers()
        {
            dueCoolers.Clear();
            if (MSSVDefOf.MSSV_InfiniteCooler == null)
            {
                return dueCoolers;
            }

            List<Map> maps = Find.Maps;
            for (int m = 0; m < maps.Count; m++)
            {
                List<Thing> coolers = maps[m].listerThings.ThingsOfDef(MSSVDefOf.MSSV_InfiniteCooler);
                for (int i = 0; i < coolers.Count; i++)
                {
                    Thing t = coolers[i];
                    if (t.Faction == Faction.OfPlayer)
                    {
                        CompCryoMaintenance comp = t.TryGetComp<CompCryoMaintenance>();
                        if (comp != null && comp.NeedsMaintenance && !comp.IsRunaway)
                        {
                            dueCoolers.Add(t);
                        }
                    }
                }
            }
            return dueCoolers;
        }

        public override AlertReport GetReport()
        {
            return AlertReport.CulpritsAre(DueCoolers());
        }
    }
}
