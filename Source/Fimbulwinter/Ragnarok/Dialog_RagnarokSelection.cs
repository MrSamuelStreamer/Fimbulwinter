using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Fimbulwinter.Ragnarok
{
    /// <summary>
    /// End-of-cycle pick: the Cyclic pawns go automatically, the player adds ONE extra
    /// colonist, item or building, or nothing. The result is a Thing (or null).
    /// </summary>
    public class Dialog_RagnarokSelection : Window
    {
        private enum Tab
        {
            Colonist,
            Item,
            Building,
            Vehicle,
        }

        private const float RowHeight = 32f;

        private readonly List<Pawn> cyclic;
        private readonly Action<Thing> onConfirm;
        private readonly Dictionary<Tab, List<Thing>> candidates;
        private readonly QuickSearchWidget search = new QuickSearchWidget();

        private Tab tab = Tab.Colonist;
        private Thing chosen;
        private Vector2 scroll;

        public Dialog_RagnarokSelection(List<Pawn> cyclic, Action<Thing> onConfirm)
        {
            this.cyclic = cyclic;
            this.onConfirm = onConfirm;
            candidates = new Dictionary<Tab, List<Thing>>
            {
                { Tab.Colonist, RagnarokCandidates.Colonists(cyclic).Cast<Thing>().ToList() },
                { Tab.Item, RagnarokCandidates.Items() },
                { Tab.Building, RagnarokCandidates.Buildings() },
            };
            if (RagnarokVehicleHooks.Available)
                candidates[Tab.Vehicle] = RagnarokVehicleHooks.Candidates();

            forcePause = true;
            absorbInputAroundWindow = true;
            closeOnCancel = false;
            closeOnAccept = false;
            doCloseX = false;
        }

        public override Vector2 InitialSize => new Vector2(640f, 720f);

        public override void DoWindowContents(Rect inRect)
        {
            float y = DrawHeader(inRect);

            Rect tabsRect = new Rect(inRect.x, y + TabDrawer.TabHeight, inRect.width, 0f);
            TabDrawer.DrawTabs(tabsRect, TabRecords());
            y = tabsRect.y + 4f;

            search.OnGUI(new Rect(inRect.x, y, inRect.width, 24f));
            y += 30f;

            Rect footer = new Rect(inRect.x, inRect.yMax - 40f, inRect.width, 40f);
            DrawList(new Rect(inRect.x, y, inRect.width, footer.y - y - 8f));
            DrawFooter(footer);
        }

        private float DrawHeader(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 34f), "MSSV_Ragnarok_SelectTitle".Translate());
            Text.Font = GameFont.Small;

            string names = cyclic.Count > 0
                ? cyclic.Select(p => p.LabelShort).ToCommaList()
                : "MSSV_Ragnarok_NoneSaved".Translate().ToString();
            string remembered = "MSSV_Ragnarok_SelectRemembered".Translate(names);
            float height = Text.CalcHeight(remembered, inRect.width);
            Widgets.Label(new Rect(inRect.x, inRect.y + 38f, inRect.width, height), remembered);
            return inRect.y + 38f + height + 8f;
        }

        private List<TabRecord> TabRecords()
        {
            List<TabRecord> tabs = new List<TabRecord>
            {
                MakeTab(Tab.Colonist, "MSSV_Ragnarok_TabColonist"),
                MakeTab(Tab.Item, "MSSV_Ragnarok_TabItem"),
                MakeTab(Tab.Building, "MSSV_Ragnarok_TabBuilding"),
            };
            if (candidates.ContainsKey(Tab.Vehicle))
                tabs.Add(MakeTab(Tab.Vehicle, "MSSV_Ragnarok_TabVehicle"));
            return tabs;
        }

        private TabRecord MakeTab(Tab value, string key) =>
            new TabRecord(key.Translate(), () => { tab = value; scroll = Vector2.zero; }, tab == value);

        private void DrawList(Rect outRect)
        {
            List<Thing> rows = candidates[tab].Where(t => search.filter.Matches(t.LabelCap)).ToList();
            if (rows.Count == 0)
            {
                Widgets.Label(outRect, "MSSV_Ragnarok_NoCandidates".Translate());
                return;
            }

            Rect viewRect = new Rect(0f, 0f, outRect.width - 16f, rows.Count * RowHeight);
            Widgets.BeginScrollView(outRect, ref scroll, viewRect);
            for (int i = 0; i < rows.Count; i++)
                DrawRow(new Rect(0f, i * RowHeight, viewRect.width, RowHeight), rows[i], i);
            Widgets.EndScrollView();
        }

        private void DrawRow(Rect row, Thing thing, int index)
        {
            if (index % 2 == 1) Widgets.DrawLightHighlight(row);
            Widgets.ThingIcon(new Rect(row.x + 4f, row.y + 2f, 28f, 28f), thing);
            Rect labelRect = new Rect(row.x + 40f, row.y, row.width - 40f, row.height);
            if (Widgets.RadioButtonLabeled(labelRect, thing.LabelCap, chosen == thing))
                chosen = thing;
        }

        private void DrawFooter(Rect footer)
        {
            Rect nothing = new Rect(footer.x, footer.y, footer.width / 2f, footer.height);
            if (Widgets.RadioButtonLabeled(nothing, "MSSV_Ragnarok_BringNothing".Translate(), chosen == null))
                chosen = null;

            Rect confirm = new Rect(footer.xMax - 180f, footer.y, 180f, footer.height);
            if (Widgets.ButtonText(confirm, "MSSV_Ragnarok_Confirm".Translate()))
            {
                Close();
                onConfirm(chosen);
            }
        }
    }
}
