using System.Collections.Generic;
using System.Linq;
using Fimbulwinter.Ragnarok;
using RimWorld;
using Vehicles;
using Verse;

namespace Fimbulwinter.VehicleCompat
{
    /// <summary>Plugs Vehicle Framework into the Ragnarok extra pick.</summary>
    [StaticConstructorOnStartup]
    public static class VehicleCompat
    {
        static VehicleCompat()
        {
            RagnarokVehicleHooks.IsVehicle = thing => thing is VehiclePawn;
            RagnarokVehicleHooks.Candidates = Candidates;
            RagnarokVehicleHooks.Capture = thing => VehicleCodec.Capture((VehiclePawn)thing);
            RagnarokVehicleHooks.Restore = VehicleCodec.Restore;
        }

        private static List<Thing> Candidates() =>
            Find.Maps.Where(m => m.IsPlayerHome)
                .SelectMany(m => m.mapPawns.AllPawnsSpawned)
                .OfType<VehiclePawn>()
                .Where(v => v.Faction == Faction.OfPlayer)
                .OrderBy(v => v.LabelCap.ToString())
                .Cast<Thing>()
                .ToList();
    }
}
