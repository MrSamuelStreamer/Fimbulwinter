using System;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace Fimbulwinter.Ragnarok
{
    /// <summary>
    /// Pawns that a mod keeps outside every map and outside WorldPawns, so PawnsFinder never
    /// sees them. Only known holders are handled: spawning a pawn that an unknown component
    /// still deep-saves would save it twice and break the next load.
    /// </summary>
    public static class OffWorldPawns
    {
        // Vanilla Quests Expanded - The Generator: the inventor is deep-saved in this
        // component until the quest spawns her, then saved by reference.
        private static readonly Type GenetronType =
            GenTypes.GetTypeInAnyAssembly("VanillaQuestsExpandedTheGenerator.Genetron_GameComponent");
        private static readonly FieldInfo InventorField = GenetronType == null ? null : AccessTools.Field(GenetronType, "inventor");
        private static readonly FieldInfo InventorSpawnedField = GenetronType == null ? null : AccessTools.Field(GenetronType, "inventorSpawned");

        /// <summary>The held pawn with this ThingID, or null.</summary>
        public static Pawn Find(string thingId)
        {
            Pawn inventor = UnspawnedInventor(out _);
            return inventor != null && inventor.ThingID == thingId ? inventor : null;
        }

        /// <summary>
        /// Tells the holder the pawn has left it. For the inventor: marks her as spawned, so the
        /// quest never spawns her again and the component saves her by reference from now on.
        /// </summary>
        public static void Release(Pawn pawn)
        {
            Pawn inventor = UnspawnedInventor(out object component);
            if (inventor != pawn) return;
            InventorSpawnedField.SetValue(component, true);
        }

        private static Pawn UnspawnedInventor(out object component)
        {
            component = null;
            if (InventorField == null || InventorSpawnedField == null || Current.Game == null) return null;
            try
            {
                component = Current.Game.components.Find(c => GenetronType.IsInstanceOfType(c));
                if (component == null || (bool)InventorSpawnedField.GetValue(component)) return null;
                return InventorField.GetValue(component) as Pawn;
            }
            catch (Exception ex)
            {
                Log.ErrorOnce($"[Fimbulwinter] Could not read the Generator quest inventor: {ex}", 0x4d535657);
                return null;
            }
        }
    }
}
