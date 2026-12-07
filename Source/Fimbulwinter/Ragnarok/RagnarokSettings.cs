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
            Scribe_Values.Look(ref carryNemeses, "carryNemeses", true);
        }
    }
}
