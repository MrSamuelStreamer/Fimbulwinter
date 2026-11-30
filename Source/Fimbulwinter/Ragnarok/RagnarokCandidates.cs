using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace Fimbulwinter.Ragnarok
{
    /// <summary>What the player may pick as the one extra thing, by tab.</summary>
    public static class RagnarokCandidates
    {
        public static List<Pawn> Colonists(ICollection<Pawn> cyclic) =>
            PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction
                .Where(p => p.RaceProps.Humanlike && p.IsColonist && !cyclic.Contains(p))
                .OrderBy(p => p.LabelShort)
                .ToList();

        public static List<Thing> Items() =>
            HomeMaps()
                .SelectMany(m => m.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver))
                .Where(t => t.Spawned && !(t is Pawn) && !(t is Corpse) && !(t is MinifiedThing)
                            && MoveColonyUtility.IsBringableItem(t))
                .OrderByDescending(t => t.MarketValue * t.stackCount)
                .ToList();

        /// <summary>Player buildings that can be packed into a crate, plus ones already packed.</summary>
        public static List<Thing> Buildings()
        {
            IEnumerable<Thing> placed = HomeMaps()
                .SelectMany(m => m.listerBuildings.allBuildingsColonist)
                .Where(b => b.def.Minifiable)
                .Cast<Thing>();
            IEnumerable<Thing> packed = HomeMaps()
                .SelectMany(m => m.listerThings.ThingsInGroup(ThingRequestGroup.MinifiedThing))
                .Where(t => t.Spawned && !t.Position.Fogged(t.Map));

            return placed.Concat(packed).OrderByDescending(t => t.MarketValue).ToList();
        }

        private static IEnumerable<Map> HomeMaps() => Find.Maps.Where(m => m.IsPlayerHome);
    }
}
