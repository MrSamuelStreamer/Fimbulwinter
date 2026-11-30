using RimWorld;

namespace Fimbulwinter.Ragnarok
{
    /// <summary>Vanilla credits that load the origin save when they close, instead of the main menu.</summary>
    public class Screen_RagnarokCredits : Screen_Credits
    {
        public Screen_RagnarokCredits(string preCreditsMessage) : base(preCreditsMessage)
        {
        }

        public override void PostClose()
        {
            base.PostClose();
            RagnarokFlow.LoadOrigin();
        }
    }
}
