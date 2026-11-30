using System;
using System.Collections.Generic;
using System.Xml.Linq;
using RimWorld;
using Verse;

namespace Fimbulwinter.Ragnarok
{
    public enum CarryOverExtraKind
    {
        Item,
        Building,
        Vehicle,
    }

    /// <summary>
    /// The one extra non-pawn thing carried into the next cycle, stored by def so it
    /// can be rebuilt in another save. An extra colonist is stored as a pawn entry instead.
    /// Per-thing comp state (art descriptions, ingredients, biocoding) is not kept.
    /// </summary>
    public class CarryOverExtra
    {
        private const int NoQuality = -1;

        public CarryOverExtraKind kind;
        public string defName;
        public string stuffDefName;
        public int quality = NoQuality;
        public int hitPoints;
        public int stackCount = 1;
        public string label;

        /// <summary>Vehicle state from the Vehicle Framework compat assembly. Null for other kinds.</summary>
        public XElement payload;

        public static CarryOverExtra FromThing(Thing thing)
        {
            if (RagnarokVehicleHooks.Available && RagnarokVehicleHooks.IsVehicle(thing))
            {
                return new CarryOverExtra
                {
                    kind = CarryOverExtraKind.Vehicle,
                    defName = thing.def.defName,
                    label = thing.LabelCap,
                    payload = RagnarokVehicleHooks.Capture(thing),
                };
            }

            // A building packed into a crate is carried as the building inside it.
            Thing source = thing is MinifiedThing minified ? minified.InnerThing : thing;
            bool isBuilding = source.def.category == ThingCategory.Building;

            return new CarryOverExtra
            {
                kind = isBuilding ? CarryOverExtraKind.Building : CarryOverExtraKind.Item,
                defName = source.def.defName,
                stuffDefName = source.Stuff?.defName,
                quality = source.TryGetQuality(out QualityCategory q) ? (int)q : NoQuality,
                hitPoints = source.HitPoints,
                stackCount = isBuilding ? 1 : thing.stackCount,
                label = thing.LabelCap,
            };
        }

        /// <summary>
        /// Rebuilds an item or building as things ready to drop. Empty if its def is gone.
        /// Vehicles cannot travel by drop pod; the applier spawns them through the hooks.
        /// </summary>
        public List<Thing> Restore()
        {
            List<Thing> result = new List<Thing>();
            if (kind == CarryOverExtraKind.Vehicle) return result;
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            ThingDef stuff = stuffDefName.NullOrEmpty() ? null : DefDatabase<ThingDef>.GetNamedSilentFail(stuffDefName);
            if (def == null)
            {
                Log.Warning($"[Fimbulwinter] Carry-over extra {defName} no longer exists; skipped.");
                return result;
            }
            if (def.MadeFromStuff && stuff == null)
                stuff = GenStuff.DefaultStuffFor(def);

            if (kind == CarryOverExtraKind.Building)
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
            return thing;
        }

        public XElement ToXml() => new XElement("extra",
            new XAttribute("kind", kind),
            new XAttribute("def", defName),
            new XAttribute("stuff", stuffDefName ?? ""),
            new XAttribute("quality", quality),
            new XAttribute("hp", hitPoints),
            new XAttribute("count", stackCount),
            new XAttribute("label", label ?? defName),
            payload);

        public static CarryOverExtra FromXml(XElement e)
        {
            if (e == null) return null;
            return new CarryOverExtra
            {
                kind = (CarryOverExtraKind)Enum.Parse(typeof(CarryOverExtraKind), (string)e.Attribute("kind")),
                defName = (string)e.Attribute("def"),
                stuffDefName = (string)e.Attribute("stuff"),
                quality = (int)e.Attribute("quality"),
                hitPoints = (int)e.Attribute("hp"),
                stackCount = (int)e.Attribute("count"),
                label = (string)e.Attribute("label"),
                payload = e.Element("vehicle"),
            };
        }
    }
}
