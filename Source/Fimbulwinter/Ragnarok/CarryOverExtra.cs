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
    /// Items and buildings are stored as a <see cref="CarriedItem"/>.
    /// </summary>
    public class CarryOverExtra
    {
        public CarryOverExtraKind kind;

        /// <summary>The stored thing. For a vehicle only its def and label are used.</summary>
        public CarriedItem item = new CarriedItem();

        /// <summary>Vehicle state from the Vehicle Framework compat assembly. Null for other kinds.</summary>
        public XElement payload;

        // The fields this class had before CarriedItem, kept settable for existing callers.
        public string defName { get => item.defName; set => item.defName = value; }
        public string stuffDefName { get => item.stuffDefName; set => item.stuffDefName = value; }
        public int quality { get => item.quality; set => item.quality = value; }
        public int hitPoints { get => item.hitPoints; set => item.hitPoints = value; }
        public int stackCount { get => item.stackCount; set => item.stackCount = value; }
        public string label { get => item.label ?? item.defName; set => item.label = value; }

        public static CarryOverExtra FromThing(Thing thing)
        {
            if (RagnarokVehicleHooks.Available && RagnarokVehicleHooks.IsVehicle(thing))
            {
                return new CarryOverExtra
                {
                    kind = CarryOverExtraKind.Vehicle,
                    item = new CarriedItem { defName = thing.def.defName, label = thing.LabelCap },
                    payload = RagnarokVehicleHooks.Capture(thing),
                };
            }

            Thing source = thing is MinifiedThing minified ? minified.InnerThing : thing;
            return new CarryOverExtra
            {
                kind = source.def.category == ThingCategory.Building
                    ? CarryOverExtraKind.Building
                    : CarryOverExtraKind.Item,
                item = CarriedItem.FromThing(thing),
            };
        }

        /// <summary>
        /// Rebuilds an item or building as things ready to drop. Empty if its def is gone.
        /// Vehicles cannot travel by drop pod; the applier spawns them through the hooks.
        /// </summary>
        public List<Thing> Restore()
        {
            if (kind == CarryOverExtraKind.Vehicle || item == null) return new List<Thing>();
            return item.Restore();
        }

        public XElement ToXml()
        {
            XElement e = new XElement("extra", new XAttribute("kind", kind));
            item?.WriteAttributes(e);
            if (payload != null) e.Add(payload);
            return e;
        }

        public static CarryOverExtra FromXml(XElement e)
        {
            if (e == null) return null;
            return new CarryOverExtra
            {
                kind = (CarryOverExtraKind)Enum.Parse(typeof(CarryOverExtraKind), (string)e.Attribute("kind")),
                item = CarriedItem.FromXml(e),
                payload = e.Element("vehicle"),
            };
        }
    }
}
