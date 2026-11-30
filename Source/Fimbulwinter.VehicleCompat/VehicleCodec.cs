using System;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;

namespace Fimbulwinter.VehicleCompat
{
    /// <summary>
    /// Stores a vehicle as its def, paint, retexture and unlocked upgrades. It comes back
    /// with fresh health and full fuel; crew and cargo are not carried.
    /// </summary>
    public static class VehicleCodec
    {
        private const float NearSearchRadius = 25f;

        public static XElement Capture(VehiclePawn vehicle)
        {
            PatternData pattern = vehicle.patternData;
            XElement el = new XElement("vehicle",
                new XAttribute("def", vehicle.def.defName),
                new XAttribute("pattern", pattern?.patternDef?.defName ?? ""),
                new XAttribute("color", Format(pattern?.color ?? vehicle.DrawColor)),
                new XAttribute("colorTwo", Format(pattern?.colorTwo ?? vehicle.DrawColorTwo)),
                new XAttribute("colorThree", Format(pattern?.colorThree ?? vehicle.DrawColorThree)),
                new XAttribute("tiles", vehicle.Tiles.ToString("R", CultureInfo.InvariantCulture)),
                new XAttribute("displacement", Format(vehicle.Displacement)),
                new XAttribute("retexture", vehicle.Retexture?.defName ?? ""));

            CompUpgradeTree tree = vehicle.CompUpgradeTree;
            if (tree?.Props?.def?.nodes != null)
            {
                foreach (UpgradeNode node in tree.Props.def.nodes.Where(tree.NodeUnlocked))
                    el.Add(new XElement("upgrade", new XAttribute("key", node.key)));
            }
            return el;
        }

        /// <summary>Rebuilds the vehicle and spawns it on the map. Null if it cannot.</summary>
        public static Thing Restore(XElement el, Map map)
        {
            string defName = (string)el.Attribute("def");
            VehicleDef def = DefDatabase<VehicleDef>.GetNamedSilentFail(defName);
            if (def == null)
            {
                Log.Warning($"[Fimbulwinter] Carry-over vehicle {defName} no longer exists; skipped.");
                return null;
            }

            try
            {
                VehiclePawn vehicle = VehicleSpawner.GenerateVehicle(def, Faction.OfPlayer);
                if (vehicle == null) return null;

                ApplyPaint(vehicle, el);
                RetextureDef retexture = DefDatabase<RetextureDef>.GetNamedSilentFail((string)el.Attribute("retexture") ?? "");
                if (retexture != null) vehicle.SetRetexture(retexture);
                vehicle.CompFueledTravel?.Refuel(vehicle.CompFueledTravel.FuelCapacity);

                if (!TryFindSpawnCell(map, def, out IntVec3 cell))
                {
                    Log.Warning($"[Fimbulwinter] No room to place carry-over vehicle {def.defName}.");
                    return null;
                }

                GenSpawn.Spawn(vehicle, cell, map, Rot4.North, WipeMode.VanishOrMoveAside);
                vehicle.Notify_ColorChanged();
                // Unlock after spawning: unlocking plays a sound at the vehicle and fires its events.
                UnlockUpgrades(vehicle, el);
                return vehicle;
            }
            catch (Exception ex)
            {
                Log.Error($"[Fimbulwinter] Could not restore carry-over vehicle {def.defName}: {ex}");
                return null;
            }
        }

        private static void ApplyPaint(VehiclePawn vehicle, XElement el)
        {
            PatternDef patternDef = DefDatabase<PatternDef>.GetNamedSilentFail((string)el.Attribute("pattern") ?? "");
            if (patternDef != null) vehicle.patternData.patternDef = patternDef;

            vehicle.DrawColor = ParseColor((string)el.Attribute("color"), vehicle.DrawColor);
            vehicle.DrawColorTwo = ParseColor((string)el.Attribute("colorTwo"), vehicle.DrawColorTwo);
            vehicle.DrawColorThree = ParseColor((string)el.Attribute("colorThree"), vehicle.DrawColorThree);
            if (float.TryParse((string)el.Attribute("tiles"), NumberStyles.Float, CultureInfo.InvariantCulture, out float tiles))
                vehicle.Tiles = tiles;
            vehicle.Displacement = ParseVector((string)el.Attribute("displacement"), vehicle.Displacement);
        }

        private static void UnlockUpgrades(VehiclePawn vehicle, XElement el)
        {
            CompUpgradeTree tree = vehicle.CompUpgradeTree;
            if (tree?.Props?.def == null) return;

            foreach (XElement upgrade in el.Elements("upgrade"))
            {
                UpgradeNode node = tree.Props.def.GetNode((string)upgrade.Attribute("key"));
                if (node != null && !tree.NodeUnlocked(node))
                    tree.FinishUnlock(node);
            }
        }

        /// <summary>Near the drop spot first, then anywhere (a boat may need distant water).</summary>
        private static bool TryFindSpawnCell(Map map, VehicleDef def, out IntVec3 cell)
        {
            bool Fits(IntVec3 c) => !c.Fogged(map) && Ext_Vehicles.CellRectStandable(def, map, c, Rot4.North);
            IntVec3 center = DropCellFinder.TradeDropSpot(map);
            return CellFinder.TryFindRandomCellNear(center, map, (int)NearSearchRadius, Fits, out cell)
                   || CellFinder.TryFindRandomCell(map, Fits, out cell);
        }

        private static string Format(Color c) => string.Join(",",
            new[] { c.r, c.g, c.b, c.a }.Select(v => v.ToString("R", CultureInfo.InvariantCulture)));

        private static string Format(Vector2 v) =>
            v.x.ToString("R", CultureInfo.InvariantCulture) + "," + v.y.ToString("R", CultureInfo.InvariantCulture);

        private static float[] ParseFloats(string text, int count)
        {
            if (text.NullOrEmpty()) return null;
            string[] parts = text.Split(',');
            if (parts.Length != count) return null;
            float[] values = new float[count];
            for (int i = 0; i < count; i++)
            {
                if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out values[i]))
                    return null;
            }
            return values;
        }

        private static Color ParseColor(string text, Color fallback)
        {
            float[] v = ParseFloats(text, 4);
            return v == null ? fallback : new Color(v[0], v[1], v[2], v[3]);
        }

        private static Vector2 ParseVector(string text, Vector2 fallback)
        {
            float[] v = ParseFloats(text, 2);
            return v == null ? fallback : new Vector2(v[0], v[1]);
        }
    }
}
