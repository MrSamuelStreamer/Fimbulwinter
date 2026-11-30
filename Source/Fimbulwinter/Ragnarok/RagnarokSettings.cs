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

        public bool UsesBundledOrigin => originSave.NullOrEmpty();

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref enabled, "enabled", true);
            Scribe_Values.Look(ref originSave, "originSave", BundledOrigin);
            Scribe_Values.Look(ref stripGear, "stripGear", false);
            Scribe_Values.Look(ref grantCyclicToExtra, "grantCyclicToExtra", true);
        }
    }
}
