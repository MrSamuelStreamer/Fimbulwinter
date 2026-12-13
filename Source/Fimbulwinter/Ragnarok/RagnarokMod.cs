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
            DrawExtraSettings(list);
            DrawItemSettings(list);
            list.CheckboxLabeled("MSSV_Ragnarok_CarryNemeses".Translate(), ref Settings.carryNemeses,
                "MSSV_Ragnarok_CarryNemesesTip".Translate());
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

        private static void DrawExtraSettings(Listing_Standard list)
        {
            Settings.extraSlotsPerCycle = Mathf.RoundToInt(list.SliderLabeled(
                "MSSV_Ragnarok_ExtraSlotsPerCycle".Translate(Settings.extraSlotsPerCycle),
                Settings.extraSlotsPerCycle, 1f, 5f, 0.6f,
                "MSSV_Ragnarok_ExtraSlotsPerCycleTip".Translate()));
            string cap = Settings.extraSlotCap > 0
                ? Settings.extraSlotCap.ToString()
                : "MSSV_Ragnarok_ItemSlotNoCap".Translate().ToString();
            Settings.extraSlotCap = Mathf.RoundToInt(list.SliderLabeled(
                "MSSV_Ragnarok_ExtraSlotCap".Translate(cap), Settings.extraSlotCap, 0f, 20f, 0.6f,
                "MSSV_Ragnarok_ExtraSlotCapTip".Translate()));
        }

        private static void DrawItemSettings(Listing_Standard list)
        {
            list.CheckboxLabeled("MSSV_Ragnarok_CarryItems".Translate(), ref Settings.carryItems,
                "MSSV_Ragnarok_CarryItemsTip".Translate());
            if (!Settings.carryItems) return;

            Settings.itemSlotsPerCycle = Mathf.RoundToInt(list.SliderLabeled(
                "MSSV_Ragnarok_ItemSlotsPerCycle".Translate(Settings.itemSlotsPerCycle),
                Settings.itemSlotsPerCycle, 1f, 5f, 0.6f));
            string cap = Settings.itemSlotCap > 0
                ? Settings.itemSlotCap.ToString()
                : "MSSV_Ragnarok_ItemSlotNoCap".Translate().ToString();
            Settings.itemSlotCap = Mathf.RoundToInt(list.SliderLabeled(
                "MSSV_Ragnarok_ItemSlotCap".Translate(cap), Settings.itemSlotCap, 0f, 20f, 0.6f,
                "MSSV_Ragnarok_ItemSlotCapTip".Translate()));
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
