using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace Fimbulwinter.Ragnarok
{
    /// <summary>What the player may pick as extras, by tab.</summary>
    public static class RagnarokCandidates
    {
        /// <summary>
        /// Humanlike colonists eligible as an extra. Cyclic ones are auto-saved so they
        /// are NOT returned here; the dialog shows them as greyed rows via <see cref="Cyclic"/>.
        /// </summary>
        public static List<Pawn> Colonists(ICollection<Pawn> cyclic) =>
            PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction
                .Where(p => p.RaceProps.Humanlike && p.IsColonist && !cyclic.Contains(p))
                .OrderBy(p => p.LabelShort)
                .ToList();

        /// <summary>Cyclic humanlike colonists already handled automatically, for display-only rows.</summary>
        public static List<Pawn> Cyclic(ICollection<Pawn> cyclic) =>
            cyclic.Where(p => p != null).OrderBy(p => p.LabelShort).ToList();

        /// <summary>Tame player-faction animals on any home map or in caravans/transporters.</summary>
        public static List<Pawn> Animals() =>
            PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction
                .Where(p => p.RaceProps.Animal)
                .OrderBy(p => p.LabelShort)
                .ToList();

        /// <summary>
        /// How many extras the player may pick: one guaranteed slot on cycle 1, plus
        /// extraSlotsPerCycle for every completed cycle, capped (0 = no cap). Preserves
        /// the pre-feature single-extra default.
        /// </summary>
        public static int ExtraSlotsFor(GameComponent_Ragnarok comp)
        {
            RagnarokSettings settings = RagnarokMod.Settings;
            if (comp == null) return 1;
            int cycles = Math.Max(0, comp.lastAppliedCycle);
            int slots = 1 + cycles * Math.Max(1, settings.extraSlotsPerCycle);
            if (settings.extraSlotCap > 0) slots = Math.Min(slots, settings.extraSlotCap);
            return Math.Max(1, slots);
        }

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
