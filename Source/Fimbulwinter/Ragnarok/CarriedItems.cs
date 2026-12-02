using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using Verse;

namespace Fimbulwinter.Ragnarok
{
    /// <summary>
    /// The items picked to carry into the next cycle, one item each, on top of the one extra.
    /// Each item is stored with the same codec as the extra (CarryOverExtra), so any fix to how
    /// items are kept (style, quality, stuff) applies here too. Keep all codec calls in this file.
    /// </summary>
    public static class CarriedItems
    {
        private const string Element = "carried";

        /// <summary>
        /// How many items the player may carry: one slot set per cycle already carried into
        /// this save line. The first cycle has none.
        /// </summary>
        public static int SlotsFor(GameComponent_Ragnarok comp)
        {
            RagnarokSettings settings = RagnarokMod.Settings;
            if (!settings.carryItems || comp == null) return 0;

            int slots = Math.Max(0, comp.lastAppliedCycle) * settings.itemSlotsPerCycle;
            if (settings.itemSlotCap > 0) slots = Math.Min(slots, settings.itemSlotCap);
            return slots;
        }

        /// <summary>Each pick carries a single item, never the whole stack it was taken from.</summary>
        public static List<CarryOverExtra> Capture(IEnumerable<Thing> things) =>
            things.Select(CaptureOne).ToList();

        private static CarryOverExtra CaptureOne(Thing thing)
        {
            CarryOverExtra item = CarryOverExtra.FromThing(thing);
            item.stackCount = 1;
            item.label = thing.LabelCapNoCount;
            return item;
        }

        /// <summary>Null when nothing is carried, so the manifest has no empty element.</summary>
        public static XElement ToXml(List<CarryOverExtra> items) =>
            items.NullOrEmpty() ? null : new XElement(Element, items.Select(i => i.ToXml()));

        /// <summary>Manifests from before this feature have no element: an empty list.</summary>
        public static List<CarryOverExtra> FromXml(XElement root) =>
            root.Element(Element)?.Elements().Select(CarryOverExtra.FromXml).Where(i => i != null).ToList()
            ?? new List<CarryOverExtra>();

        /// <summary>Rebuilds each item into <paramref name="arriving"/>; ones that cannot be rebuilt go to <paramref name="failed"/>.</summary>
        public static void Restore(List<CarryOverExtra> items, List<Thing> arriving, List<string> failed)
        {
            foreach (CarryOverExtra item in items)
            {
                List<Thing> things = item.Restore();
                if (things.Count > 0) arriving.AddRange(things);
                else failed.Add(item.label);
            }
        }

        public static IEnumerable<string> Labels(List<CarryOverExtra> items) => items.Select(i => i.label);
    }
}
