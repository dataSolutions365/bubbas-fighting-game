using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Home arenas: each fighter owns an arena. Fighting there gives it a level up:
    /// +1 on its Power, Speed and Tough bars, which in the fight means it hits 10% harder,
    /// moves and attacks 10% quicker and takes 10% less damage. Knocked into another
    /// arena, the boost goes away until it's back home.
    public partial class GorillaArena
    {
        /// Who owns which arena, by fighter id. Every fighter owns one; the Boxing Ring is neutral.
        /// A fighter with two arenas uses the second only if the first's picture is missing. Change or add owners here.
        public static readonly Dictionary<string, ArenaKind[]> HomeArenas = new Dictionary<string, ArenaKind[]>
        {
            { "gorilla", new[] { ArenaKind.Temple } },                       // Jacke Nelson: the jungle temple
            { "hedgehog", new[] { ArenaKind.Street } },                      // Speed Zinc: the street
            { "dino", new[] { ArenaKind.DinoValley, ArenaKind.Cliff } },     // Intaragias: dino valley (cliff until then)
            { "warrior", new[] { ArenaKind.Shrine } },                       // Phantom Warrior: the moonlit shrine
            { "fireking", new[] { ArenaKind.Fire } },                        // Fire King: the ring of fire
            { "chromesea", new[] { ArenaKind.Harbor, ArenaKind.Rooftop } },  // Chrome Sea: the harbor (rooftop until then)
            { "megaton", new[] { ArenaKind.Foundry, ArenaKind.Pit } },       // Megaton: the steel foundry (fight pit until then)
            { "icequeen", new[] { ArenaKind.FrozenPalace, ArenaKind.Ice } }, // Ice Queen: her frozen palace
            // Fighters still on their way into the game: these ids are what their roster entries should use.
            { "metalzinc", new[] { ArenaKind.RobotFactory } },               // Metal Zinc: the robot factory
            { "siraurelius", new[] { ArenaKind.Castle } },                   // Sir Aurelius: the castle tournament
        };

        /// The fighter's home: the first of its arenas that's in the game.
        public static bool HomeOf(string fighterId, out ArenaKind home)
        {
            home = ArenaKind.BoxingRing;
            if (fighterId == null || !HomeArenas.TryGetValue(fighterId, out var list)) return false;
            foreach (var k in list)
                if (GorillaStage.Ready(k)) { home = k; return true; }
            return false;
        }

        /// How much stronger, quicker and tougher a fighter is at home. 1.1 = 10%.
        public const float HomeBoost = 1.1f;
        /// The select screen's stat bars go up this much at home.
        public const int HomeStatBonus = 1;

        private float homeBannerUntil;
        private string homeBanner;

        public static bool IsHome(string fighterId, ArenaKind arena) =>
            HomeOf(fighterId, out var home) && home == arena;

        /// The fighters (from the roster) who own this arena, like "MEGATON".
        private string HomeOwnerOf(ArenaKind arena)
        {
            foreach (var def in roster)
                if (IsHome(def.fighterId, arena)) return def.displayName;
            return null;
        }

        /// Called whenever the fighters land in an arena (the start of a fight, or knocked into
        /// another one): fighters at home get their boost, everyone else fights as normal.
        private void UseHomeArena()
        {
            string owners = null;
            foreach (var f in AllFighters)
            {
                if (f == null) continue;
                bool home = IsHome(f.fighterId, arenaPick);
                bool was = f.AtHome;
                f.homeBoost = home ? HomeBoost : 1f;
                if (home && !was && f.gameObject.activeInHierarchy)
                    owners = owners == null ? f.displayName : owners + " & " + f.displayName;
            }
            if (owners == null) return;
            homeBanner = $"{owners.ToUpper()}'S HOME ARENA!   +{HomeStatBonus} POWER · SPEED · TOUGH";
            homeBannerUntil = GorillaClock.time + 3f;
        }

        /// In the fight: a gold HOME badge under a fighter's name while it's in its own arena,
        /// and a line under the FIGHT! banner when the fight starts there.
        private void HomeBadges(float w, float s, GUIStyle small)
        {
            HomeBadge(new Rect(20 * s, 138 * s, 0, 0), player, false, s, small);
            HomeBadge(new Rect(w - 20 * s, 118 * s, 0, 0), rival, true, s, small);
            if (GorillaClock.time < homeBannerUntil && !string.IsNullOrEmpty(homeBanner))
            {
                var style = new GUIStyle(small) { fontSize = (int)(24 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
                float wide = style.CalcSize(new GUIContent(homeBanner)).x;
                if (wide > w - 40 * s) style.fontSize = Mathf.Max(10, (int)(style.fontSize * (w - 40 * s) / wide));
                float y = Screen.height * (touch.Active ? 0.19f : 0.3f) + 78 * s;
                style.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
                GUI.Label(new Rect(2 * s, y + 2 * s, w, 34 * s), homeBanner, style);
                style.normal.textColor = new Color(1f, 0.82f, 0.2f);
                GUI.Label(new Rect(0, y, w, 34 * s), homeBanner, style);
            }
        }

        private void HomeBadge(Rect at, GorillaFighter f, bool fromRight, float s, GUIStyle small)
        {
            if (f == null || !f.AtHome) return;
            var style = new GUIStyle(small) { fontSize = (int)(12 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            style.normal.textColor = new Color(0.15f, 0.08f, 0f);
            const string text = "HOME ARENA  +1 LEVEL";
            float bw = style.CalcSize(new GUIContent(text)).x + 14 * s, bh = 20 * s;
            var r = new Rect(fromRight ? at.x - bw : at.x, at.y, bw, bh);
            float pulse = 0.85f + 0.15f * Mathf.Sin(GorillaClock.time * 4f);
            Fill(r, new Color(1f * pulse, 0.75f * pulse, 0.15f, 0.95f));
            GUI.Label(r, text, style);
        }

        /// Select screen: under the arena's blurb, whose home it is.
        private string ArenaOwnerLine(ArenaKind arena)
        {
            string owner = HomeOwnerOf(arena);
            return owner == null ? null : $"HOME OF {owner.ToUpper()}  ·  {owner} gets +{HomeStatBonus} Power, Speed and Tough here";
        }
    }
}
