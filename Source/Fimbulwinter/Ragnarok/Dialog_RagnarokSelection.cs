using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Fimbulwinter.Ragnarok
{
    /// <summary>
    /// End-of-cycle pick: the Cyclic pawns go automatically. The player adds up to
    /// <see cref="RagnarokCandidates.ExtraSlotsFor"/> extras: any mix of colonist,
    /// animal, item, building or vehicle. Bringing nothing extra is still allowed.
    /// </summary>
    public class Dialog_RagnarokSelection : Window
    {
        private enum Tab
        {
            Colonist,
            Animal,
            Item,
            Building,
            Vehicle,
        }

        private const float RowHeight = 32f;

        private readonly GameComponent_Ragnarok comp;
        private readonly List<Pawn> cyclic;
        private readonly Action<HashSet<Thing>> onConfirm;
        private readonly Dictionary<Tab, List<Thing>> candidates;
        private readonly int maxSlots;
        private readonly HashSet<Thing> chosen = new HashSet<Thing>();
        private readonly QuickSearchWidget search = new QuickSearchWidget();

        private Tab tab = Tab.Colonist;
        private Vector2 scroll;

        public Dialog_RagnarokSelection(GameComponent_Ragnarok comp, List<Pawn> cyclic,
            Action<HashSet<Thing>> onConfirm)
        {
            this.comp = comp;
            this.cyclic = cyclic;
            this.onConfirm = onConfirm;
            maxSlots = RagnarokCandidates.ExtraSlotsFor(comp);
            candidates = new Dictionary<Tab, List<Thing>>
            {
                { Tab.Colonist, RagnarokCandidates.Colonists(cyclic).Cast<Thing>().ToList() },
                { Tab.Animal, RagnarokCandidates.Animals().Cast<Thing>().ToList() },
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

        public override Vector2 InitialSize => new Vector2(720f, 720f);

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
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 34f),
                "MSSV_Ragnarok_SelectTitle".Translate());
            Text.Font = GameFont.Small;

            string names = cyclic.Count > 0
                ? cyclic.Select(p => p.LabelShort).ToCommaList()
                : "MSSV_Ragnarok_NoneSaved".Translate().ToString();
            string remembered = "MSSV_Ragnarok_SelectRemembered".Translate(names, maxSlots);
            float height = Text.CalcHeight(remembered, inRect.width);
            Widgets.Label(new Rect(inRect.x, inRect.y + 38f, inRect.width, height), remembered);
            return inRect.y + 38f + height + 8f;
        }

        private List<TabRecord> TabRecords()
        {
            List<TabRecord> tabs = new List<TabRecord>
            {
                MakeTab(Tab.Colonist, "MSSV_Ragnarok_TabColonist"),
                MakeTab(Tab.Animal, "MSSV_Ragnarok_TabAnimal"),
                MakeTab(Tab.Item, "MSSV_Ragnarok_TabItem"),
                MakeTab(Tab.Building, "MSSV_Ragnarok_TabBuilding"),
            };
            if (candidates.ContainsKey(Tab.Vehicle))
                tabs.Add(MakeTab(Tab.Vehicle, "MSSV_Ragnarok_TabVehicle"));
            return tabs;
        }

        private TabRecord MakeTab(Tab value, string key) =>
            new TabRecord(key.Translate(),
                () => { tab = value; scroll = Vector2.zero; },
                tab == value);

        /// <summary>
        /// Rows for the current tab, in order: greyed "already saved" cyclic rows on the
        /// Colonist tab so the player sees the auto-saved pawns aren't missing bugs, then
        /// the picks. Each row is a checkbox against <see cref="chosen"/>; a locked row
        /// cannot be toggled.
        /// </summary>
        private void DrawList(Rect outRect)
        {
            List<Row> rows = BuildRows();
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

        private List<Row> BuildRows()
        {
            List<Row> rows = new List<Row>();
            if (tab == Tab.Colonist)
            {
                foreach (Pawn cyclicPawn in RagnarokCandidates.Cyclic(cyclic))
                    if (search.filter.Matches(cyclicPawn.LabelCap))
                        rows.Add(new Row(cyclicPawn, locked: true,
                            "MSSV_Ragnarok_AlreadySaved".Translate().ToString()));
            }
            foreach (Thing thing in candidates[tab].Where(t => search.filter.Matches(t.LabelCap)))
                rows.Add(new Row(thing, locked: false, suffix: null));
            return rows;
        }

        private void DrawRow(Rect row, Row entry, int index)
        {
            if (index % 2 == 1) Widgets.DrawLightHighlight(row);

            Thing thing = entry.thing;
            Widgets.ThingIcon(new Rect(row.x + 4f, row.y + 2f, 28f, 28f), thing);

            string label = entry.suffix.NullOrEmpty()
                ? thing.LabelCap
                : $"{thing.LabelCap} ({entry.suffix})";

            Rect labelRect = new Rect(row.x + 40f, row.y, row.width - 40f, row.height);
            if (entry.locked)
            {
                GUI.color = new Color(0.7f, 0.7f, 0.7f);
                Widgets.Label(labelRect, label);
                GUI.color = Color.white;
                return;
            }

            bool selected = chosen.Contains(thing);
            bool isFull = chosen.Count >= maxSlots;
            bool clickable = selected || !isFull;

            if (!clickable) GUI.color = new Color(0.7f, 0.7f, 0.7f);
            bool newSelected = selected;
            Widgets.CheckboxLabeled(labelRect, label, ref newSelected, disabled: !clickable);
            GUI.color = Color.white;

            if (newSelected == selected) return;
            if (newSelected) chosen.Add(thing);
            else chosen.Remove(thing);
        }

        private void DrawFooter(Rect footer)
        {
            Rect status = new Rect(footer.x, footer.y, footer.width - 220f, footer.height);
            Widgets.Label(status,
                "MSSV_Ragnarok_SlotsRemaining".Translate(chosen.Count, maxSlots));

            Rect confirm = new Rect(footer.xMax - 180f, footer.y, 180f, footer.height);
            if (Widgets.ButtonText(confirm, "MSSV_Ragnarok_Confirm".Translate()))
            {
                Close();
                onConfirm(chosen);
            }
        }

        private readonly struct Row
        {
            public readonly Thing thing;
            public readonly bool locked;
            public readonly string suffix;

            public Row(Thing thing, bool locked, string suffix)
            {
                this.thing = thing;
                this.locked = locked;
                this.suffix = suffix;
            }
        }
    }
}
