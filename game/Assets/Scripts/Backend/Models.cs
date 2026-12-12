using System;
using System.Collections.Generic;

namespace Bubba.Backend
{
    public class PlayerProfile
    {
        public string displayName = "Fighter";
        public long fightPoints;
        public bool isPremium;
        public string selectedFighter = "jacke";
        public List<string> equippedAbilities = new List<string>();
        /// At most one weapon per fighter.
        public List<string> equippedWeapons = new List<string>();
        /// The username when signed in to an account, empty for a guest.
        public string account = "";
        public HashSet<string> ownedAbilities = new HashSet<string>();
        /// Trophies won, e.g. "ladder-gorilla" (beat the Ladder with that fighter) or
        /// "tag-dino+gorilla" (beat the Tag Team Ladder with that pair).
        public List<string> trophies = new List<string>();
    }

    public class CatalogAbility
    {
        public string id;
        public string name;
        public string description;
        public long cost;
        public int tier;
        public string fighterId = "any";
        public bool premiumOnly;
        /// "special", "weapon" or "fighter".
        public string kind = "special";
        /// Weapons only: which strikes get stronger ("hammer", "blade", "fists", "feet", "jaws" or "tail").
        public string gear;
        /// Weapons only: damage multiplier on those strikes, e.g. 1.2 = 20% harder.
        public float boost = 1f;

        public bool IsWeapon => kind == "weapon";
        public bool IsFighter => kind == "fighter";
        public bool IsSpecial => kind == "special";
        public bool UsableBy(string fighter) => fighterId == "any" || fighterId == fighter;
    }

    public class MatchReport
    {
        public long pointsAwarded;
        public long fightPoints;
        /// "ok", "daily-cap", "too-short", "abandoned" or "not-saved".
        public string reason;
    }

    public enum MatchResult { Win, Loss, Draw }

    /// A friendly error the game can show, e.g. "Not enough points."
    public class BackendException : Exception
    {
        public BackendException(string message, Exception inner = null) : base(message, inner) { }
    }
}
