using System.Collections.Generic;
using Verse;

namespace Fimbulwinter
{
    public class ModExtension_Hoarfrost : DefModExtension
    {
        public bool ignoreWeatherAccuracy = true;
        public bool hoverIgnoreSnow = true;
        public float hoverBobAmplitude = 0.08f;
        public float hoverBobSpeed = 2.6f;
        public List<HediffDef> immuneToHediffs;
    }
}
