using UnityEngine;

namespace Bubba.Backend
{
    /// Fighter cards: every fighter has a level (from XP earned in fights) and
    /// power-up stars (bought with points). Both raise its damage and health.
    ///
    /// The numbers here must match firebase/firestore.rules (maxXpPerFight,
    /// promoteCost, promoteXp) and game/Web/bubba-firebase.js (ECONOMY).
    public static class FighterCards
    {
        public const int MaxLevel = 20;
        public const int MaxStars = 5;
        /// The most XP one fighter can get from one fight (the rules check this).
        public const int MaxXpPerFight = 60;

        public const int XpWin = 40, XpDraw = 20, XpLoss = 15, XpLadderBonus = 10;

        /// Damage and health go up this much per level past 1, and per star.
        public const float PerLevel = 0.03f, PerStar = 0.06f;

        /// XP needed to go from this level to the next: 30, 60, 90...
        public static long XpToNext(int level) => 30L * level;

        /// Total XP needed to reach this level from level 1.
        public static long XpForLevel(int level) => 15L * level * (level - 1);

        public static int Level(long xp)
        {
            int l = 1;
            while (l < MaxLevel && xp >= XpForLevel(l + 1)) l++;
            return l;
        }

        /// 0..1 of the way to the next level (1 at the top level).
        public static float Progress(long xp)
        {
            int l = Level(xp);
            if (l >= MaxLevel) return 1f;
            return Mathf.Clamp01((xp - XpForLevel(l)) / (float)XpToNext(l));
        }

        /// Points to buy this star (1 to 5).
        public static long PromoteCost(int star) => star switch { 1 => 200, 2 => 400, 3 => 700, 4 => 1000, 5 => 1500, _ => -1 };

        /// The level a card needs before it can get this star: 4, 8, 12, 16, 20.
        public static int PromoteLevel(int star) => star * 4;

        public static float Multiplier(int level, int stars) => 1f + PerLevel * (Mathf.Clamp(level, 1, MaxLevel) - 1) + PerStar * Mathf.Clamp(stars, 0, MaxStars);

        public static long XpFor(MatchResult result, bool ladder) =>
            (result == MatchResult.Win ? XpWin : result == MatchResult.Draw ? XpDraw : XpLoss) + (ladder ? XpLadderBonus : 0);

        public static long XpOf(PlayerProfile p, string fighterId) =>
            p != null && p.xp.TryGetValue(fighterId, out var x) ? x : 0;

        public static int StarsOf(PlayerProfile p, string fighterId) =>
            p != null && p.stars.TryGetValue(fighterId, out var s) ? s : 0;

        public static int LevelOf(PlayerProfile p, string fighterId) => Level(XpOf(p, fighterId));

        public static float MultiplierOf(PlayerProfile p, string fighterId) =>
            Multiplier(LevelOf(p, fighterId), StarsOf(p, fighterId));

        /// The card's numbers: damage (the fighter's punch power x 100) and health.
        public static int CardDamage(float power, float mult) => Mathf.RoundToInt(power * 100f * mult);
        public static int CardHealth(float maxHealth, float mult) => Mathf.RoundToInt(maxHealth * 2f * mult);
    }
}
