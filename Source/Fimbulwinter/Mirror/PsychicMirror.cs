using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Fimbulwinter.Mirror
{
    /// <summary>Marks a building as a psychic mirror: psycasts aimed at it land on the caster.</summary>
    public class ModExtension_PsychicMirror : DefModExtension
    {
    }

    /// <summary>Shared checks for the vanilla and VEF mirror patches.</summary>
    public static class PsychicMirror
    {
        private static readonly Func<object, object> CloneFunc =
            AccessTools.MethodDelegate<Func<object, object>>(AccessTools.Method(typeof(object), "MemberwiseClone"));

        private static readonly ConditionalWeakTable<TargetingParameters, TargetingParameters> Augmented =
            new ConditionalWeakTable<TargetingParameters, TargetingParameters>();

        private static readonly Dictionary<ThingDef, bool> MirrorDefs = new Dictionary<ThingDef, bool>();

        public static bool IsMirror(Thing thing)
        {
            if (thing?.def == null || !thing.Spawned)
            {
                return false;
            }

            if (!MirrorDefs.TryGetValue(thing.def, out bool isMirror))
            {
                isMirror = thing.def.HasModExtension<ModExtension_PsychicMirror>();
                MirrorDefs[thing.def] = isMirror;
            }

            return isMirror;
        }

        public static bool IsMirror(LocalTargetInfo target) => target.HasThing && IsMirror(target.Thing);

        /// <summary>True while the player is aiming this exact source, so AI and autocast scans never see mirrors.</summary>
        public static bool PlayerIsTargetingWith(object source)
        {
            if (Current.ProgramState != ProgramState.Playing)
            {
                return false;
            }

            Targeter targeter = Find.Targeter;
            return targeter != null && targeter.IsTargeting && ReferenceEquals(targeter.targetingSource, source);
        }

        /// <summary>A copy of the ability's targeting rules that also accepts mirror buildings.</summary>
        public static TargetingParameters WithMirrors(TargetingParameters original)
        {
            return original == null ? null : Augmented.GetValue(original, BuildAugmented);
        }

        private static TargetingParameters BuildAugmented(TargetingParameters original)
        {
            var copy = (TargetingParameters)CloneFunc(original);
            Predicate<TargetInfo> inner = original.validator;
            bool originalAllowsBuildings = original.canTargetBuildings;
            copy.canTargetBuildings = true;
            copy.mapObjectTargetsMustBeAutoAttackable = false;
            copy.validator = targ =>
            {
                Thing thing = targ.Thing;
                if (IsMirror(thing))
                {
                    return true;
                }

                if (thing != null && thing.def.category == ThingCategory.Building && !originalAllowsBuildings)
                {
                    return false;
                }

                return inner == null || inner(targ);
            };
            return copy;
        }

        /// <summary>The caster must be able to see its reflection.</summary>
        public static bool CasterSeesMirror(Pawn caster, Thing mirror)
        {
            return caster?.Map != null && caster.Map == mirror.Map
                && GenSight.LineOfSightToThing(caster.Position, mirror, caster.Map, skipFirstCell: true);
        }

        /// <summary>Would the ability's own pawn rules accept the caster, ignoring the self-target ban?</summary>
        public static bool RulesAcceptCaster(TargetingParameters original, Pawn caster, ITargetingSource source)
        {
            return original != null && original.canTargetPawns
                && original.CanTarget(new TargetInfo(caster), source);
        }
    }
}
