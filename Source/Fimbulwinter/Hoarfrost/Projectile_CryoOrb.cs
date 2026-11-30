using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.Sound;

namespace Fimbulwinter
{
    public class Projectile_CryoOrb : Projectile_Explosive
    {
        private const float FreezeRadius = 2.6f;
        private const float HypothermiaBurst = 0.14f;
        private const float SnowDeposit = 0.55f;

        protected override void Explode()
        {
            Map map = base.Map;
            IntVec3 pos = base.Position;

            if (map != null)
            {
                if (MSSVDefOf.GestatorGlassShattered != null)
                {
                    MSSVDefOf.GestatorGlassShattered.PlayOneShot(new TargetInfo(pos, map));
                }

                int cellCount = GenRadial.NumCellsInRadius(FreezeRadius);
                for (int i = 0; i < cellCount; i++)
                {
                    IntVec3 cell = pos + GenRadial.RadialPattern[i];
                    if (!cell.InBounds(map))
                    {
                        continue;
                    }

                    map.snowGrid.AddDepth(cell, SnowDeposit);

                    if (Rand.Chance(0.45f))
                    {
                        FleckMaker.ThrowAirPuffUp(cell.ToVector3Shifted(), map);
                    }

                    List<Thing> things = cell.GetThingList(map);
                    for (int j = things.Count - 1; j >= 0; j--)
                    {
                        if (things[j] is Pawn victim && !victim.Dead && !victim.RaceProps.IsMechanoid)
                        {
                            HealthUtility.AdjustSeverity(victim, HediffDefOf.Hypothermia, HypothermiaBurst);
                        }
                    }
                }
            }

            base.Explode();
        }
    }
}
