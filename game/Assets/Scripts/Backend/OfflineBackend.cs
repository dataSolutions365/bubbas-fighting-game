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

        public Task<MatchReport> EndMatchAsync(string matchId, MatchResult result)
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
            Store();
            return Task.FromResult(new MatchReport { pointsAwarded = award, fightPoints = profile.fightPoints, reason = reason });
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
