using System;
using System.Collections.Generic;
using System.Globalization;
using System.Xml.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Fimbulwinter.Ragnarok
{
    /// <summary>
    /// One item or building stored by def, so it can be rebuilt in another save.
    /// Keeps stuff, quality, hit points, stack size, Ideology style and dye colour.
    /// Other comp state (art descriptions, ingredients, biocoding) is not kept.
    /// </summary>
    public class CarriedItem
    {
        private const int NoQuality = -1;
        private const int NoPrecept = -1;

        public string defName;
        public string stuffDefName;
        public int quality = NoQuality;
        public int hitPoints;
        public int stackCount = 1;
        public string label;

        public string styleDefName;
        public int stylePreceptId = NoPrecept;
        public string stylePreceptLabel;
        public Color? color;

        /// <summary>Captures a thing. A building packed into a crate is stored as the building.</summary>
        public static CarriedItem FromThing(Thing thing)
        {
            Thing source = thing is MinifiedThing minified ? minified.InnerThing : thing;
            bool isBuilding = source.def.category == ThingCategory.Building;
            Precept_ThingStyle precept = source.StyleSourcePrecept;

            return new CarriedItem
            {
                defName = source.def.defName,
                stuffDefName = source.Stuff?.defName,
                quality = source.TryGetQuality(out QualityCategory q) ? (int)q : NoQuality,
                hitPoints = source.HitPoints,
                stackCount = isBuilding ? 1 : thing.stackCount,
                label = thing.LabelCap,
                styleDefName = source.StyleDef?.defName,
                stylePreceptId = precept?.Id ?? NoPrecept,
                stylePreceptLabel = precept?.Label,
                color = source.TryGetComp<CompColorable>() is CompColorable c && c.Active ? c.Color : (Color?)null,
            };
        }

        /// <summary>
        /// Rebuilds the things, ready to drop or spawn. Buildings come minified where possible and
        /// owned by the player; large stacks are split by stack limit. Empty if the def is gone.
        /// </summary>
        public List<Thing> Restore()
        {
            List<Thing> result = new List<Thing>();
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null)
            {
                Log.Warning($"[Fimbulwinter] Carried item {defName} no longer exists; skipped.");
                return result;
            }
            ThingDef stuff = stuffDefName.NullOrEmpty() ? null : DefDatabase<ThingDef>.GetNamedSilentFail(stuffDefName);
            if (def.MadeFromStuff && stuff == null)
                stuff = GenStuff.DefaultStuffFor(def);

            if (def.category == ThingCategory.Building)
            {
                Thing building = MakeOne(def, stuff);
                if (def.CanHaveFaction) building.SetFactionDirect(Faction.OfPlayer);
                result.Add(def.Minifiable ? building.MakeMinified() : building);
                return result;
            }

            int remaining = Math.Max(1, stackCount);
            while (remaining > 0)
            {
                Thing item = MakeOne(def, stuff);
                item.stackCount = Math.Min(remaining, def.stackLimit);
                remaining -= item.stackCount;
                result.Add(item);
            }
            return result;
        }

        private Thing MakeOne(ThingDef def, ThingDef stuff)
        {
            Thing thing = ThingMaker.MakeThing(def, stuff);
            if (quality != NoQuality && thing.TryGetComp<CompQuality>() is CompQuality comp)
                comp.SetQuality((QualityCategory)quality, ArtGenerationContext.Outsider);
            if (hitPoints > 0 && thing.def.useHitPoints)
                thing.HitPoints = Math.Min(hitPoints, thing.MaxHitPoints);
            ApplyAppearance(thing);
            return thing;
        }

        /// <summary>Setting the precept can pick its own style, so the stored style goes on after it.</summary>
        private void ApplyAppearance(Thing thing)
        {
            if (thing.TryGetComp<CompStyleable>() != null)
            {
                Precept_ThingStyle precept = FindStylePrecept();
                if (precept != null)
                    thing.StyleSourcePrecept = precept;
                ThingStyleDef style = styleDefName.NullOrEmpty()
                    ? null
                    : DefDatabase<ThingStyleDef>.GetNamedSilentFail(styleDefName);
                if (style != null)
                    thing.StyleDef = style;
            }

            if (color.HasValue && thing.TryGetComp<CompColorable>() != null)
                thing.SetColor(color.Value);
        }

        /// <summary>
        /// The precept that styled the thing, if it exists in this game. IDs can collide
        /// across games, so the label must match too. Null leaves the style alone in place.
        /// </summary>
        private Precept_ThingStyle FindStylePrecept()
        {
            if (stylePreceptId == NoPrecept || stylePreceptLabel.NullOrEmpty() || Find.IdeoManager == null)
                return null;

            foreach (Ideo ideo in Find.IdeoManager.IdeosListForReading)
            foreach (Precept precept in ideo.PreceptsListForReading)
                if (precept.Id == stylePreceptId && precept is Precept_ThingStyle style && style.Label == stylePreceptLabel)
                    return style;
            return null;
        }

        public XElement ToXml(string elementName = "item")
        {
            XElement e = new XElement(elementName);
            WriteAttributes(e);
            return e;
        }

        public static CarriedItem FromXml(XElement e)
        {
            if (e == null) return null;
            return new CarriedItem
            {
                defName = (string)e.Attribute("def"),
                stuffDefName = (string)e.Attribute("stuff"),
                quality = (int?)e.Attribute("quality") ?? NoQuality,
                hitPoints = (int?)e.Attribute("hp") ?? 0,
                stackCount = (int?)e.Attribute("count") ?? 1,
                label = (string)e.Attribute("label"),
                styleDefName = (string)e.Attribute("style"),
                stylePreceptId = (int?)e.Attribute("stylePrecept") ?? NoPrecept,
                stylePreceptLabel = (string)e.Attribute("stylePreceptLabel"),
                color = ParseColor((string)e.Attribute("color")),
            };
        }

        /// <summary>Writes the item as attributes, so a caller can add its own to the same element.</summary>
        public void WriteAttributes(XElement e)
        {
            e.SetAttributeValue("def", defName);
            e.SetAttributeValue("stuff", stuffDefName ?? "");
            e.SetAttributeValue("quality", quality);
            e.SetAttributeValue("hp", hitPoints);
            e.SetAttributeValue("count", stackCount);
            e.SetAttributeValue("label", label ?? defName);
            if (!styleDefName.NullOrEmpty())
                e.SetAttributeValue("style", styleDefName);
            if (stylePreceptId != NoPrecept && !stylePreceptLabel.NullOrEmpty())
            {
                e.SetAttributeValue("stylePrecept", stylePreceptId);
                e.SetAttributeValue("stylePreceptLabel", stylePreceptLabel);
            }
            if (color.HasValue)
            {
                Color c = color.Value;
                e.SetAttributeValue("color", string.Format(CultureInfo.InvariantCulture,
                    "RGBA({0:F3},{1:F3},{2:F3},{3:F3})", c.r, c.g, c.b, c.a));
            }
        }

        private static Color? ParseColor(string text)
        {
            if (text.NullOrEmpty()) return null;
            try
            {
                return ParseHelper.FromString<Color>(text);
            }
            catch (Exception ex)
            {
                Log.Warning($"[Fimbulwinter] Carried item colour '{text}' is unreadable; skipped: {ex.Message}");
                return null;
            }
        }
    }
}
