using Verse;

namespace Fimbulwinter.Ragnarok
{
    public class RagnarokSettings : ModSettings
    {
        /// <summary>Empty origin name means the save bundled with the mod.</summary>
        public const string BundledOrigin = "";

        public bool enabled = true;
        public string originSave = BundledOrigin;
        public bool stripGear;
        public bool grantCyclicToExtra = true;

        /// <summary>Items carried =cycles already carried over x per cycle, up to the cap (0 = no cap).</summary>
        public bool carryItems = true;
        public int itemSlotsPerCycle = 1;
        public int itemSlotCap;

        /// <summary>
        /// Extras (colonists, animals, buildings, vehicles) carried on top of the automatic
        /// Cyclic pawns. Cycle 1 always has at least one slot; each completed cycle adds this
        /// many more, up to the cap (0 = no cap). The guaranteed first slot preserves the
        /// pre-feature single-extra behaviour.
        /// </summary>
        public int extraSlotsPerCycle = 1;
        public int extraSlotCap;

        /// <summary>Carry Rimesis nemeses into the next cycle. Does nothing without Rimesis.</summary>
        public bool carryNemeses = true;

        public bool UsesBundledOrigin => originSave.NullOrEmpty();

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref enabled, "enabled", true);
            Scribe_Values.Look(ref originSave, "originSave", BundledOrigin);
            Scribe_Values.Look(ref stripGear, "stripGear", false);
            Scribe_Values.Look(ref grantCyclicToExtra, "grantCyclicToExtra", true);
            Scribe_Values.Look(ref carryItems, "carryItems", true);
            Scribe_Values.Look(ref itemSlotsPerCycle, "itemSlotsPerCycle", 1);
            Scribe_Values.Look(ref itemSlotCap, "itemSlotCap", 0);
            Scribe_Values.Look(ref extraSlotsPerCycle, "extraSlotsPerCycle", 1);
            Scribe_Values.Look(ref extraSlotCap, "extraSlotCap", 0);
            Scribe_Values.Look(ref carryNemeses, "carryNemeses", true);
        }
    }
}
