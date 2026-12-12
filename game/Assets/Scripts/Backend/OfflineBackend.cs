using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace Bubba.Backend
{
    /// Used in the editor, and on the web until Firebase is set up. It follows
    /// the same rules as the server and saves on this device (PlayerPrefs; in
    /// a browser that's the browser's own storage), so coins survive a reload.
    /// Anyone can edit local data, so the real game uses the Firebase save.
    public class OfflineBackend : IGameBackend
    {
        public string Name => "Saved on this device";

        private const string SaveKey = "bubba.save.v1";

        [Serializable]
        private class Save
        {
            public long fightPoints = 100;
            public string selectedFighter = "gorilla";
            public string[] owned = ShopCatalog.StarterItems;
            public string[] equippedAbilities = { "roar", "pounce" };
            public string[] equippedWeapons = new string[0];
            public string dailyDay = "";
            public long dailyEarned;
            public string[] trophies = new string[0];
            // Fighter cards (JsonUtility can't save dictionaries): ids with their XP and stars.
            public string[] cardIds = new string[0];
            public long[] cardXp = new long[0];
            public int[] cardStars = new int[0];
        }

        private readonly PlayerProfile profile = new PlayerProfile();
        private readonly List<CatalogAbility> catalog = ShopCatalog.All();
        private readonly Dictionary<string, float> openMatches = new Dictionary<string, float>();
        private string dailyDay = "";
        private long dailyEarned;

        public OfflineBackend()
        {
            Save s = null;
            try
            {
                if (PlayerPrefs.HasKey(SaveKey)) s = JsonUtility.FromJson<Save>(PlayerPrefs.GetString(SaveKey));
            }
            catch (Exception e)
            {
                Debug.LogWarning("Couldn't read the saved game, starting fresh: " + e.Message);
            }
            s ??= new Save();
            profile.fightPoints = s.fightPoints;
            profile.selectedFighter = s.selectedFighter;
            profile.ownedAbilities = new HashSet<string>(s.owned ?? ShopCatalog.StarterItems);
            profile.equippedAbilities = (s.equippedAbilities ?? new string[0]).ToList();
            profile.equippedWeapons = (s.equippedWeapons ?? new string[0]).ToList();
            dailyDay = s.dailyDay ?? "";
            dailyEarned = s.dailyEarned;
            profile.trophies = (s.trophies ?? new string[0]).ToList();
            var ids = s.cardIds ?? new string[0];
            for (int i = 0; i < ids.Length; i++)
            {
                if (s.cardXp != null && i < s.cardXp.Length && s.cardXp[i] > 0) profile.xp[ids[i]] = s.cardXp[i];
                if (s.cardStars != null && i < s.cardStars.Length && s.cardStars[i] > 0) profile.stars[ids[i]] = s.cardStars[i];
            }
        }

        private void Store()
        {
            var s = new Save
            {
                fightPoints = profile.fightPoints,
                selectedFighter = profile.selectedFighter,
                owned = profile.ownedAbilities.ToArray(),
                equippedAbilities = profile.equippedAbilities.ToArray(),
                equippedWeapons = profile.equippedWeapons.ToArray(),
                dailyDay = dailyDay,
                dailyEarned = dailyEarned,
                trophies = profile.trophies.ToArray(),
            };
            var cards = profile.xp.Keys.Union(profile.stars.Keys).ToArray();
            s.cardIds = cards;
            s.cardXp = cards.Select(id => FighterCards.XpOf(profile, id)).ToArray();
            s.cardStars = cards.Select(id => FighterCards.StarsOf(profile, id)).ToArray();
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(s));
            PlayerPrefs.Save();
        }

        public Task SignInAsync() => Task.CompletedTask;

        public bool SupportsAccounts => false;
        public Task<PlayerProfile> OpenAccountAsync() => throw new BackendException("Accounts work in the web version.");
        public Task<PlayerProfile> SignOutAsync() => throw new BackendException("Accounts work in the web version.");
        public Task<PlayerProfile> GrantAllAsync(IList<string> itemIds) => throw new BackendException("Accounts work in the web version.");


        public Task<PlayerProfile> LoadProfileAsync() => Task.FromResult(profile);

        public Task<PlayerProfile> AwardTrophyAsync(string trophyId)
        {
            if (!profile.trophies.Contains(trophyId))
            {
                profile.trophies.Add(trophyId);
                Store();
            }
            return Task.FromResult(profile);
        }

        public Task<List<CatalogAbility>> LoadAbilityCatalogAsync() => Task.FromResult(catalog);

        private CatalogAbility Find(string id) => catalog.FirstOrDefault(a => a.id == id);

        public Task SetSelectedFighterAsync(string fighterId)
        {
            profile.selectedFighter = fighterId;
            profile.equippedAbilities = profile.equippedAbilities
                .Where(id => Find(id)?.UsableBy(fighterId) == true).ToList();
            Store();
            return Task.CompletedTask;
        }

        public Task<string> StartMatchAsync(string fighterId, string opponentId)
        {
            string id = Guid.NewGuid().ToString("N");
            openMatches[id] = Time.realtimeSinceStartup;
            return Task.FromResult(id);
        }

        public Task<PlayerProfile> PromoteFighterAsync(string fighterId)
        {
            int star = FighterCards.StarsOf(profile, fighterId) + 1;
            if (star > FighterCards.MaxStars) throw new BackendException("That fighter is fully powered up.");
            if (FighterCards.LevelOf(profile, fighterId) < FighterCards.PromoteLevel(star))
                throw new BackendException($"Reach level {FighterCards.PromoteLevel(star)} first.");
            long cost = FighterCards.PromoteCost(star);
            if (profile.fightPoints < cost) throw new BackendException("Not enough points.");
            profile.fightPoints -= cost;
            profile.stars[fighterId] = star;
            Store();
            return Task.FromResult(profile);
        }

        public Task<MatchReport> EndMatchAsync(string matchId, MatchResult result, IDictionary<string, long> xp = null)
        {
            if (!openMatches.TryGetValue(matchId, out float started))
            {
                throw new BackendException("That match is already finished.");
            }
            openMatches.Remove(matchId);
            string today = DateTime.UtcNow.ToString("yyyy-M-d");
            if (dailyDay != today) { dailyDay = today; dailyEarned = 0; }
            float seconds = Time.realtimeSinceStartup - started;
            long full = result == MatchResult.Win ? 100 : result == MatchResult.Draw ? 50 : 25;
            string reason = "ok";
            long award = full;
            if (seconds < 20f) { award = 0; reason = "too-short"; }
            else if (seconds > 30 * 60) { award = 0; reason = "abandoned"; }
            else if (dailyEarned + full > 1000) { award = Math.Max(0, 1000 - dailyEarned); reason = "daily-cap"; }
            profile.fightPoints += award;
            dailyEarned += award;
            var gained = new Dictionary<string, long>();
            var totals = new Dictionary<string, long>();
            if (xp != null && reason != "too-short" && reason != "abandoned")
                foreach (var kv in xp.Take(2))
                {
                    long add = Math.Max(0, Math.Min(FighterCards.MaxXpPerFight, kv.Value));
                    profile.xp[kv.Key] = FighterCards.XpOf(profile, kv.Key) + add;
                    gained[kv.Key] = add;
                    totals[kv.Key] = profile.xp[kv.Key];
                }
            Store();
            return Task.FromResult(new MatchReport { pointsAwarded = award, fightPoints = profile.fightPoints, reason = reason, xpAwarded = gained, xpTotal = totals });
        }

        public Task<long> PurchaseAbilityAsync(string abilityId)
        {
            var a = Find(abilityId) ?? throw new BackendException("That item does not exist.");
            if (profile.ownedAbilities.Contains(abilityId)) throw new BackendException("You already own that.");
            if (a.premiumOnly && !profile.isPremium) throw new BackendException("That needs the premium version.");
            if (profile.fightPoints < a.cost) throw new BackendException("Not enough points.");
            profile.fightPoints -= a.cost;
            profile.ownedAbilities.Add(abilityId);
            Store();
            return Task.FromResult(profile.fightPoints);
        }

        public Task EquipAbilitiesAsync(IList<string> abilityIds)
        {
            if (abilityIds.Count > 2) throw new BackendException("You can equip at most 2 abilities.");
            foreach (var id in abilityIds)
            {
                if (!profile.ownedAbilities.Contains(id)) throw new BackendException($"You don't own {id}.");
                if (Find(id)?.UsableBy(profile.selectedFighter) != true)
                {
                    throw new BackendException($"{id} can't be used by {profile.selectedFighter}.");
                }
            }
            profile.equippedAbilities = abilityIds.ToList();
            Store();
            return Task.CompletedTask;
        }

        public Task EquipWeaponsAsync(IList<string> weaponIds)
        {
            foreach (var id in weaponIds)
            {
                if (!profile.ownedAbilities.Contains(id)) throw new BackendException($"You don't own {id}.");
            }
            profile.equippedWeapons = weaponIds.ToList();
            Store();
            return Task.CompletedTask;
        }
    }
}
