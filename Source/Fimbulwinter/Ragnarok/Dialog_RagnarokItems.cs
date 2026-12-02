using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Fimbulwinter.Ragnarok
{
    /// <summary>
    /// Second end-of-cycle pick, after the one extra: up to <c>slots</c> items from the
    /// home maps, one item from each chosen stack. Shown only when the player has earned slots (not in the first cycle).
    /// </summary>
    public class Dialog_RagnarokItems : Window
    {
        private const float RowHeight = 32f;

        private readonly int slots;
        private readonly Action<List<Thing>> onConfirm;
        private readonly List<Thing> candidates;
        private readonly HashSet<Thing> chosen = new HashSet<Thing>();
        private readonly QuickSearchWidget search = new QuickSearchWidget();

        private Vector2 scroll;

        /// <param name="exclude">The extra already picked, so the same stack is not carried twice.</param>
        public Dialog_RagnarokItems(int slots, Thing exclude, Action<List<Thing>> onConfirm)
        {
            this.slots = slots;
            this.onConfirm = onConfirm;
            candidates = RagnarokCandidates.Items().Where(t => t != exclude).ToList();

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
                "MSSV_Ragnarok_ItemsTitle".Translate(slots));
            Text.Font = GameFont.Small;

            string intro = "MSSV_Ragnarok_ItemsIntro".Translate(slots, chosen.Count);
            float height = Text.CalcHeight(intro, inRect.width);
            Widgets.Label(new Rect(inRect.x, inRect.y + 38f, inRect.width, height), intro);
            return inRect.y + 38f + height + 8f;
        }

        private void DrawList(Rect outRect)
        {
            List<Thing> rows = candidates.Where(t => search.filter.Matches(t.LabelCap)).ToList();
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

            bool wasOn = chosen.Contains(thing);
            bool on = wasOn;
            // A full hand locks the unticked rows; ticked ones can always be let go.
            bool full = chosen.Count >= slots;
            Rect labelRect = new Rect(row.x + 40f, row.y, row.width - 40f, row.height);
            Widgets.CheckboxLabeled(labelRect, thing.LabelCap, ref on, disabled: full && !wasOn);

            if (on && !wasOn) chosen.Add(thing);
            else if (!on && wasOn) chosen.Remove(thing);
        }

        private void DrawFooter(Rect footer)
        {
            Rect clear = new Rect(footer.x, footer.y, 180f, footer.height);
            if (chosen.Count > 0 && Widgets.ButtonText(clear, "MSSV_Ragnarok_ItemsClear".Translate()))
                chosen.Clear();

            Rect confirm = new Rect(footer.xMax - 180f, footer.y, 180f, footer.height);
            if (Widgets.ButtonText(confirm, "MSSV_Ragnarok_Confirm".Translate()))
            {
                Close();
                // Candidate order (most valuable first), not click order.
                onConfirm(candidates.Where(chosen.Contains).ToList());
            }
        }
    }
}
