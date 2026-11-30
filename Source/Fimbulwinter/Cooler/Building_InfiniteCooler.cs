using RimWorld;
using UnityEngine;
using Verse;

namespace Fimbulwinter
{
    public class Building_InfiniteCooler : Building_TempControl
    {
        private CompCryoMaintenance compMaintenance;

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            compMaintenance = GetComp<CompCryoMaintenance>();
        }

        public override void TickRare()
        {
            if (!Spawned || Map == null || compTempControl == null)
            {
                return;
            }

            // Requires NO power — cools continuously using its salvaged Hoarfrost cryo-core
            Room room = Position.GetRoom(Map);
            if (room != null && !room.UsesOutdoorTemperature)
            {
                float energyPerSecond = compTempControl.Props.energyPerSecond; // e.g., -200
                float energyLimit = energyPerSecond * 4.1666665f;
                float tempChange = GenTemperature.ControlTemperatureTempChange(Position, Map, energyLimit, compTempControl.TargetTemperature);
                bool cooling = !Mathf.Approximately(tempChange, 0f);
                if (cooling)
                {
                    room.Temperature += tempChange;
                    if (Rand.Chance(0.5f))
                    {
                        FleckMaker.ThrowAirPuffUp(DrawPos + new Vector3(0f, 0f, 0.25f), Map);
                    }
                }
                compTempControl.operatingAtHighPower = cooling;
            }
            else
            {
                compTempControl.operatingAtHighPower = false;
            }

            // Also tick rare on maintenance comp (handled by ThingWithComps, but ensure ice storm state is synced)
            compMaintenance?.CheckRunawayVisuals();
        }
    }
}
