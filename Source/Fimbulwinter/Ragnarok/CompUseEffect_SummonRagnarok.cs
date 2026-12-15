using RimWorld;
using Verse;

namespace Fimbulwinter.Ragnarok
{
    /// <summary>
    /// Attached to the Digital Gjallarhorn Replica. Confirms with the player,
    /// triggers the Ragnarok flow, and destroys the parent item.
    /// Only usable in a game marked as a Ragnarok origin.
    /// </summary>
    public class CompUseEffect_SummonRagnarok : CompUseEffect
    {
        public override AcceptanceReport CanBeUsedBy(Pawn p)
        {
            if (!RagnarokFlow.ShouldTakeOver(out _))
                return "MSSV_Ragnarok_NotOrigin".Translate();
            return true;
        }

        public override TaggedString ConfirmMessage(Pawn p) =>
            "MSSV_Gjallarhorn_ConfirmSummon".Translate();

        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);

            if (!RagnarokFlow.ShouldTakeOver(out GameComponent_Ragnarok comp))
            {
                Messages.Message("MSSV_Ragnarok_NotOrigin".Translate(),
                    MessageTypeDefOf.RejectInput, false);
                return;
            }

            // Destroy the horn first; Ragnarok flow pauses and swaps saves.
            if (parent != null && !parent.Destroyed)
                parent.Destroy(DestroyMode.Vanish);

            RagnarokFlow.Begin(comp);
        }
    }
}
