using System.Linq;
using UnityEngine;
using Verse;

namespace Fimbulwinter.Ragnarok
{
    /// <summary>
    /// Mod settings for the Ragnarök loop. Harmony patching stays in FimbulwinterMod.
    /// </summary>
    public class RagnarokMod : Mod
    {
        private static readonly Color WarningColor = new Color(1f, 0.45f, 0.45f);

        public static RagnarokSettings Settings { get; private set; }
        public static ModContentPack ContentPack { get; private set; }

        public RagnarokMod(ModContentPack content) : base(content)
        {
            ContentPack = content;
            Settings = GetSettings<RagnarokSettings>();
        }

        public override string SettingsCategory() => "MSSV_Ragnarok_SettingsCategory".Translate();

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Listing_Standard list = new Listing_Standard();
            list.Begin(inRect);

            list.CheckboxLabeled("MSSV_Ragnarok_Enabled".Translate(), ref Settings.enabled,
                "MSSV_Ragnarok_EnabledTip".Translate());
            list.CheckboxLabeled("MSSV_Ragnarok_StripGear".Translate(), ref Settings.stripGear,
                "MSSV_Ragnarok_StripGearTip".Translate());
            list.CheckboxLabeled("MSSV_Ragnarok_GrantCyclic".Translate(), ref Settings.grantCyclicToExtra,
                "MSSV_Ragnarok_GrantCyclicTip".Translate());
            list.Gap();

            string current = Settings.UsesBundledOrigin
                ? "MSSV_Ragnarok_BundledOrigin".Translate().ToString()
                : Settings.originSave;
            if (list.ButtonTextLabeled("MSSV_Ragnarok_OriginSave".Translate(), current))
                Find.WindowStack.Add(new FloatMenu(OriginSave.MenuOptions().ToList()));
            if (!OriginSave.IsAvailable(out string reason))
                list.Label(reason.Colorize(WarningColor));
            list.Gap();

            DrawGameButtons(list);
            list.End();
        }

        private static void DrawGameButtons(Listing_Standard list)
        {
            if (Current.ProgramState != ProgramState.Playing)
                list.Label("MSSV_Ragnarok_InGameOnly".Translate());
            else if (list.ButtonText("MSSV_Ragnarok_MarkOrigin".Translate()))
                GameComponent_Ragnarok.Instance?.MarkAsOrigin();

            if (list.ButtonText("MSSV_Ragnarok_ClearCarryOver".Translate()))
                CarryOverStore.ClearWithMessage();
        }
    }
}
