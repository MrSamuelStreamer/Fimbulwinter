using System.Collections.Generic;
using RimWorld;
using Verse;

namespace Fimbulwinter
{
    public class Alert_HoarfrostImmune : Alert_Critical
    {
        private readonly List<Thing> pillars = new List<Thing>();

        public Alert_HoarfrostImmune()
        {
            defaultLabel = "MSSV_Alert_HoarfrostImmune".Translate(0);
            defaultExplanation = "MSSV_Alert_HoarfrostImmuneDesc".Translate();
        }

        public override string GetLabel()
        {
            return "MSSV_Alert_HoarfrostImmune".Translate(pillars.Count);
        }

        public override AlertReport GetReport()
        {
            pillars.Clear();
            List<Map> maps = Find.Maps;
            for (int m = 0; m < maps.Count; m++)
            {
                List<Thing> bosses = maps[m].listerThings.ThingsOfDef(MSSVDefOf.MSSV_Mech_Hoarfrost);
                for (int i = 0; i < bosses.Count; i++)
                {
                    CompHoarfrostPillars comp = bosses[i].TryGetComp<CompHoarfrostPillars>();
                    if (comp != null && comp.IsImmune)
                    {
                        pillars.AddRange(comp.StandingPillars);
                    }
                }
            }
            return AlertReport.CulpritsAre(pillars);
        }
    }
}
