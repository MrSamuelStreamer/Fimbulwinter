using LudeonTK;
using RimWorld;
using Verse;

namespace Fimbulwinter.Ragnarok
{
    public static class RagnarokDebugActions
    {
        private const string Category = "Fimbulwinter";

        [DebugAction(Category, "Mark game as Ragnarok origin", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void MarkOrigin() => GameComponent_Ragnarok.Instance?.MarkAsOrigin();

        [DebugAction(Category, "Ragnarok now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void RagnarokNow()
        {
            if (RagnarokFlow.ShouldTakeOver(out GameComponent_Ragnarok comp))
                RagnarokFlow.Begin(comp);
            else
                Messages.Message("MSSV_Ragnarok_NotOrigin".Translate(), MessageTypeDefOf.RejectInput, false);
        }

        [DebugAction(Category, "Apply pending carry-over (skip checks)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void ApplyPending() => CarryOverApplier.TryApplyPending(GameComponent_Ragnarok.Instance, force: true);

        [DebugAction(Category, "Sync VQE Generator study from colonists", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void SyncGeneratorStudy()
        {
            int raised = GeneratorCarry.SyncFromColonists();
            Messages.Message(raised < 0
                ? "VQE The Generator is not active."
                : $"VQE Generator study flags raised: {raised}.", MessageTypeDefOf.NeutralEvent, false);
        }

        [DebugAction(Category, "Clear carry-over", allowedGameStates = AllowedGameStates.Playing)]
        public static void ClearCarryOver() => CarryOverStore.ClearWithMessage();
    }
}
