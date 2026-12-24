using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Abilities
{
    /// Every ability the game knows how to play, looked up by id.
    [CreateAssetMenu(menuName = "Bubba/Ability Library", fileName = "AbilityLibrary")]
    public class AbilityLibrary : ScriptableObject
    {
        public List<AbilityDefinition> abilities = new List<AbilityDefinition>();

        public AbilityDefinition Find(string abilityId)
        {
            foreach (var a in abilities)
            {
                if (a != null && a.abilityId == abilityId) return a;
            }
            return null;
        }

        /// The prototype set, matching firebase/seed/catalog.json, built in
        /// code so the game runs before any assets are created.
        public static AbilityLibrary CreateDefaults()
        {
            var lib = CreateInstance<AbilityLibrary>();
            lib.abilities.Add(AbilityDefinition.Create("roar", "Roar", AbilityEffect.Stagger, 12f, range: 2.5f, duration: 0.9f));
            lib.abilities.Add(AbilityDefinition.Create("pounce", "Pounce", AbilityEffect.Strike, 8f, damage: 70f, range: 1.8f, dash: 2.5f));
            lib.abilities.Add(AbilityDefinition.Create("charge", "Charge", AbilityEffect.Strike, 10f, damage: 90f, range: 1.8f, dash: 4f));
            lib.abilities.Add(AbilityDefinition.Create("thick-hide", "Thick Hide", AbilityEffect.Armor, 20f, duration: 4f, magnitude: 0.5f, bars: 2));
            lib.abilities.Add(AbilityDefinition.Create("maul", "Maul", AbilityEffect.Strike, 15f, damage: 180f, range: 1.6f, dash: 0.8f, bars: 2));
            lib.abilities.Add(AbilityDefinition.Create("chest-beat", "Chest Beat", AbilityEffect.PowerBuff, 18f, duration: 6f, magnitude: 1.3f, bars: 2));
            lib.abilities.Add(AbilityDefinition.Create("frenzy", "Frenzy", AbilityEffect.Haste, 25f, duration: 5f, magnitude: 1.4f, bars: 2));
            // The 3D arena's own moves for one fighter.
            lib.abilities.Add(AbilityDefinition.Create("arena-smash", "Arena Smash", AbilityEffect.Signature, 15f, bars: 2));
            lib.abilities.Add(AbilityDefinition.Create("speed-kick", "Speed Kick", AbilityEffect.Signature, 15f, bars: 2));
            lib.abilities.Add(AbilityDefinition.Create("punch-flurry", "Punch Flurry", AbilityEffect.Signature, 12f));
            lib.abilities.Add(AbilityDefinition.Create("spiky-ball", "Spiky Ball", AbilityEffect.Signature, 12f));
            lib.abilities.Add(AbilityDefinition.Create("whirlwind", "Whirlwind", AbilityEffect.Signature, 12f));
            lib.abilities.Add(AbilityDefinition.Create("sky-cutter", "Sky Cutter", AbilityEffect.Signature, 15f, bars: 2));
            lib.abilities.Add(AbilityDefinition.Create("shuriken", "Shuriken", AbilityEffect.Signature, 10f));
            lib.abilities.Add(AbilityDefinition.Create("hurricane-kick", "Hurricane Kick", AbilityEffect.Signature, 14f, bars: 2));
            lib.abilities.Add(AbilityDefinition.Create("quill-burst", "Quill Burst", AbilityEffect.Stagger, 14f, damage: 60f, range: 2.5f, duration: 0.6f, bars: 2));
            lib.abilities.Add(AbilityDefinition.Create("quake-slam", "Quake Slam", AbilityEffect.Signature, 12f));
            lib.abilities.Add(AbilityDefinition.Create("tail-whirl", "Tail Whirl", AbilityEffect.Signature, 12f));
            lib.abilities.Add(AbilityDefinition.Create("fire-tornado", "Fire Tornado", AbilityEffect.Signature, 15f, bars: 2));
            // Metal Zinc's robot specials.
            lib.abilities.Add(AbilityDefinition.Create("saw-frenzy", "Saw Frenzy", AbilityEffect.Signature, 12f));
            lib.abilities.Add(AbilityDefinition.Create("frisbee-saws", "Frisbee Saws", AbilityEffect.Signature, 14f, bars: 2));
            lib.abilities.Add(AbilityDefinition.Create("gatling-arms", "Gatling Arms", AbilityEffect.Signature, 15f, bars: 2));
            lib.abilities.Add(AbilityDefinition.Create("magnet-pull", "Magnet Pull", AbilityEffect.Signature, 12f));
            lib.abilities.Add(AbilityDefinition.Create("rocket-stomp", "Rocket Stomp", AbilityEffect.Signature, 12f));
            // Each of the other fighters' own two.
            lib.abilities.Add(AbilityDefinition.Create("flame-wave", "Flame Wave", AbilityEffect.Signature, 12f));
            lib.abilities.Add(AbilityDefinition.Create("magma-lunge", "Magma Lunge", AbilityEffect.Signature, 12f));
            lib.abilities.Add(AbilityDefinition.Create("chrome-whip", "Chrome Whip", AbilityEffect.Signature, 12f));
            lib.abilities.Add(AbilityDefinition.Create("mercury-geyser", "Mercury Geyser", AbilityEffect.Signature, 14f, bars: 2));
            lib.abilities.Add(AbilityDefinition.Create("piston-punch", "Piston Punch", AbilityEffect.Signature, 12f));
            lib.abilities.Add(AbilityDefinition.Create("megaton-drop", "Megaton Drop", AbilityEffect.Signature, 15f, bars: 2));
            lib.abilities.Add(AbilityDefinition.Create("frost-nova", "Frost Nova", AbilityEffect.Signature, 12f));
            lib.abilities.Add(AbilityDefinition.Create("blizzard", "Blizzard", AbilityEffect.Signature, 15f, bars: 2));
            lib.abilities.Add(AbilityDefinition.Create("knights-riposte", "Knight's Riposte", AbilityEffect.Signature, 10f));
            lib.abilities.Add(AbilityDefinition.Create("javelin-rain", "Javelin Rain", AbilityEffect.Signature, 15f, bars: 2));
            return lib;
        }
    }
}
