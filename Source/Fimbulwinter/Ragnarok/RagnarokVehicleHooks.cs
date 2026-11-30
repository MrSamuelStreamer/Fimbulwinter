using System;
using System.Collections.Generic;
using System.Xml.Linq;
using Verse;

namespace Fimbulwinter.Ragnarok
{
    /// <summary>
    /// Vehicle support, filled in by the Vehicle Framework compat assembly
    /// (Compatibility/SmashPhil.VehicleFramework) only when that mod is active.
    /// The core assembly never references Vehicle Framework itself.
    /// </summary>
    public static class RagnarokVehicleHooks
    {
        /// <summary>Player vehicles that can be carried over.</summary>
        public static Func<List<Thing>> Candidates;

        public static Func<Thing, bool> IsVehicle;

        /// <summary>Stores a vehicle as an XML payload.</summary>
        public static Func<Thing, XElement> Capture;

        /// <summary>Rebuilds a vehicle from its payload and spawns it on the map. Null on failure.</summary>
        public static Func<XElement, Map, Thing> Restore;

        public static bool Available => Candidates != null && IsVehicle != null && Capture != null && Restore != null;
    }
}
