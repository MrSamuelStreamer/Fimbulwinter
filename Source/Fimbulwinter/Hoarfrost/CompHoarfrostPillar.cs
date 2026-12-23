using Verse;

namespace Fimbulwinter
{
    /// <summary>Tells the player what a pillar does when they select it.</summary>
    public class CompHoarfrostPillar : ThingComp
    {
        public override string CompInspectStringExtra()
        {
            return "MSSV_HoarfrostPillarInspect".Translate();
        }
    }
}
