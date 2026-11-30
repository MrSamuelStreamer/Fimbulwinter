using RimWorld;
using Verse;

namespace Fimbulwinter
{
    public class Projectile_Icicle : Bullet
    {
        private const float HypothermiaOnHit = 0.04f;
        private const float BonusFrostbiteDamage = 4f;

        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Map map = base.Map;
            base.Impact(hitThing, blockedByShield);

            if (hitThing is Pawn victim && !victim.Dead && !blockedByShield)
            {
                if (!victim.RaceProps.IsMechanoid)
                {
                    HealthUtility.AdjustSeverity(victim, HediffDefOf.Hypothermia, HypothermiaOnHit);

                    DamageInfo frostDinfo = new DamageInfo(
                        DamageDefOf.Frostbite,
                        BonusFrostbiteDamage,
                        armorPenetration: 0.25f,
                        angle: ExactRotation.eulerAngles.y,
                        instigator: launcher,
                        weapon: equipmentDef);
                    victim.TakeDamage(frostDinfo);
                }

                if (map != null)
                {
                    FleckMaker.ThrowAirPuffUp(victim.DrawPos, map);
                }
            }
        }
    }
}
