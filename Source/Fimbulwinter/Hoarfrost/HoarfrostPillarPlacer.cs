using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Fimbulwinter
{
    /// <summary>Finds open, reachable, well separated sites for the Hoarfrost's pillars.</summary>
    public static class HoarfrostPillarPlacer
    {
        private const int MinDistFromMapEdge = 12;

        /// <summary>Share of the wanted spacing and colony distance to insist on, strictest first, for small or crowded maps.</summary>
        private static readonly float[] DistanceFactors = { 1f, 0.6f, 0.3f };

        public static List<Thing> SpawnPillars(Map map, Faction faction, CompProperties_HoarfrostPillars props)
        {
            List<Thing> pillars = new List<Thing>();
            for (int i = 0; i < props.pillarCount; i++)
            {
                if (!TryFindSite(map, props, pillars, out IntVec3 site))
                {
                    break;
                }

                Thing pillar = ThingMaker.MakeThing(props.pillarDef);
                pillar.SetFaction(faction);
                pillars.Add(GenSpawn.Spawn(pillar, site, map));
                ThrowArrivalEffects(pillar);
            }
            return pillars;
        }

        private static bool TryFindSite(Map map, CompProperties_HoarfrostPillars props, List<Thing> placed, out IntVec3 site)
        {
            float spacing = Mathf.Min(map.Size.x, map.Size.z) * props.minSpacingFraction;
            for (int i = 0; i < DistanceFactors.Length; i++)
            {
                float minSpacing = spacing * DistanceFactors[i];
                float minColonyDist = props.minDistFromColony * DistanceFactors[i];
                bool found = CellFinderLoose.TryFindRandomNotEdgeCellWith(
                    MinDistFromMapEdge,
                    c => IsValidSite(c, map, props.pillarDef, placed, minSpacing, minColonyDist),
                    map,
                    out site);
                if (found)
                {
                    return true;
                }
            }
            site = IntVec3.Invalid;
            return false;
        }

        private static bool IsValidSite(IntVec3 center, Map map, ThingDef pillarDef, List<Thing> placed, float minSpacing, float minColonyDist)
        {
            for (int i = 0; i < placed.Count; i++)
            {
                if (center.InHorDistOf(placed[i].Position, minSpacing))
                {
                    return false;
                }
            }

            foreach (IntVec3 cell in GenAdj.OccupiedRect(center, Rot4.North, pillarDef.size))
            {
                if (!IsClearCell(cell, map, pillarDef))
                {
                    return false;
                }
            }

            List<Building> colonyBuildings = map.listerBuildings.allBuildingsColonist;
            for (int i = 0; i < colonyBuildings.Count; i++)
            {
                if (center.InHorDistOf(colonyBuildings[i].Position, minColonyDist))
                {
                    return false;
                }
            }

            return map.reachability.CanReachColony(center);
        }

        private static bool IsClearCell(IntVec3 cell, Map map, ThingDef pillarDef)
        {
            if (!cell.InBounds(map) || cell.Fogged(map) || cell.Roofed(map) || !cell.Walkable(map))
            {
                return false;
            }
            if (map.areaManager.Home[cell] || !cell.SupportsStructureType(map, pillarDef.terrainAffordanceNeeded))
            {
                return false;
            }

            List<Thing> things = cell.GetThingList(map);
            for (int i = 0; i < things.Count; i++)
            {
                ThingCategory category = things[i].def.category;
                if (category == ThingCategory.Building || category == ThingCategory.Item || category == ThingCategory.Pawn)
                {
                    return false;
                }
            }
            return true;
        }

        private static void ThrowArrivalEffects(Thing pillar)
        {
            foreach (IntVec3 cell in pillar.OccupiedRect())
            {
                FleckMaker.ThrowDustPuff(cell, pillar.Map, 2f);
            }
            if (MSSVDefOf.PsycastAreaEffect != null)
            {
                FleckMaker.Static(pillar.TrueCenter(), pillar.Map, MSSVDefOf.PsycastAreaEffect, 4f);
            }
        }
    }
}
