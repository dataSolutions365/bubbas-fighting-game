using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace Bubba.Backend
{
    /// Signs in, keeps the player's profile and the ability catalog, and
    /// wraps backend calls so the UI gets a friendly status message.
    public class GameSession : MonoBehaviour
    {
        public static GameSession Instance { get; private set; }

        public IGameBackend Backend { get; private set; }
        public PlayerProfile Profile { get; private set; }
        public List<CatalogAbility> Catalog { get; private set; } = new List<CatalogAbility>();
        public bool Ready { get; private set; }
        public bool Busy { get; private set; }
        public string Status { get; private set; } = "Connecting...";

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
#if FIREBASE_ENABLED
            Backend = new FirebaseBackend();
#elif UNITY_WEBGL && !UNITY_EDITOR
            Backend = new WebFirebaseBackend();
#else
            Backend = new OfflineBackend();
#endif
        }

        private async void Start()
        {
            await Run(async () =>
            {
                try
                {
                    await Backend.SignInAsync();
                }
                catch (BackendException e) when (Backend is WebFirebaseBackend)
                {
                    // Firebase isn't set up yet, or can't be reached: save on this device instead.
                    if (e.Message != WebFirebaseBackend.NotConfigured) Debug.LogWarning("Online save unavailable: " + e.Message);
                    Backend = new OfflineBackend();
                    await Backend.SignInAsync();
                }
                Catalog = await Backend.LoadAbilityCatalogAsync();
                Profile = await Backend.LoadProfileAsync();
                await UnlockAllForOwner();
                Ready = true;
                return $"Signed in ({Backend.Name}).";
            });
        }

        public CatalogAbility FindAbility(string id) => Catalog.FirstOrDefault(a => a.id == id);

        public Task Buy(string abilityId) => Run(async () =>
        {
            Profile.fightPoints = await Backend.PurchaseAbilityAsync(abilityId);
            Profile.ownedAbilities.Add(abilityId);
            return $"Bought {FindAbility(abilityId)?.name ?? abilityId}.";
        });

        /// Equips this weapon on its fighter, or takes it off. One weapon per fighter.
        public Task ToggleWeapon(string weaponId) => Run(async () =>
        {
            var weapon = FindAbility(weaponId);
            if (weapon == null) return "That weapon does not exist.";
            var next = Profile.equippedWeapons.Where(id => FindAbility(id)?.fighterId != weapon.fighterId).ToList();
            bool on = !Profile.equippedWeapons.Contains(weaponId);
            if (on) next.Add(weaponId);
            await Backend.EquipWeaponsAsync(next);
            Profile.equippedWeapons = next;
            return on ? $"{weapon.name} equipped." : $"{weapon.name} put away.";
        });

        /// Sign in or create an account (username and password).
        public Task OpenAccount() => Run(async () =>
        {
            Profile = await Backend.OpenAccountAsync();
            await UnlockAllForOwner();
            return string.IsNullOrEmpty(Profile.account) ? "Playing as a guest." : $"Signed in as {Profile.account}.";
        });

        /// Preston's account gets every fighter, special and weapon. These are
        /// Firebase user IDs (Authentication > Users > User UID), not usernames,
        /// so nobody can get them by signing up with a name. Must match
        /// ownerUids() in firebase/firestore.rules, which is what really decides.
        public static readonly string[] OwnerUids = { "rLV6OSe5W0NyT6F3QyaS6yumSXC3" };

        private async Task UnlockAllForOwner()
        {
            if (Profile == null || string.IsNullOrEmpty(Profile.uid) || !OwnerUids.Contains(Profile.uid)) return;
            var missing = Catalog.Select(a => a.id).Where(id => !Profile.ownedAbilities.Contains(id)).ToList();
            if (missing.Count > 0) Profile = await Backend.GrantAllAsync(missing);
        }

        /// True once this trophy is saved to the player's profile.
        public bool HasTrophy(string trophyId) => Profile != null && Profile.trophies.Contains(trophyId);

        /// Saves a trophy the player just won. Status says whether it was kept.
        public Task AwardTrophy(string trophyId) => Run(async () =>
        {
            if (Profile == null) return "Couldn't save the trophy: not signed in yet.";
            if (HasTrophy(trophyId)) return "Trophy saved.";
            var after = await Backend.AwardTrophyAsync(trophyId);
            if (after != null) Profile = after;
            // Keep it on screen this session even if the save came back without it.
            if (!Profile.trophies.Contains(trophyId)) Profile.trophies.Add(trophyId);
            return "Trophy saved.";
        });

        /// Fighter cards: buys the next power-up star for this fighter.
        public Task Promote(string fighterId) => Run(async () =>
        {
            var after = await Backend.PromoteFighterAsync(fighterId);
            if (after != null) Profile = after;
            return $"Powered up! {FighterCards.StarsOf(Profile, fighterId)} star{(FighterCards.StarsOf(Profile, fighterId) == 1 ? "" : "s")}.";
        });

        public Task SignOut() => Run(async () =>
        {
            Profile = await Backend.SignOutAsync();
            return "Signed out. Playing as a guest.";
        });

        /// True when this fighter is free or the player has bought it.
        public bool Unlocked(string fighterId)
        {
            var item = ShopCatalog.All().FirstOrDefault(a => a.id == ShopCatalog.FighterItem(fighterId));
            return item == null || (Profile != null && Profile.ownedAbilities.Contains(item.id));
        }

        /// The weapon this fighter carries into a match, or null.
        public CatalogAbility WeaponFor(string fighterId) =>
            Profile?.equippedWeapons.Select(FindAbility).FirstOrDefault(a => a != null && a.IsWeapon && a.fighterId == fighterId);

        public Task ToggleEquip(string abilityId) => Run(async () =>
        {
            var next = new List<string>(Profile.equippedAbilities);
            if (!next.Remove(abilityId))
            {
                if (next.Count >= 2) next.RemoveAt(0);
                next.Add(abilityId);
            }
            await Backend.EquipAbilitiesAsync(next);
            Profile.equippedAbilities = next;
            return "Loadout saved.";
        });

        public Task Equip(List<string> abilityIds) => Run(async () =>
        {
            await Backend.EquipAbilitiesAsync(abilityIds);
            Profile.equippedAbilities = abilityIds.ToList();
            return "Loadout saved.";
        });

        public Task SelectFighter(string fighterId) => Run(async () =>
        {
            await Backend.SetSelectedFighterAsync(fighterId);
            Profile = await Backend.LoadProfileAsync();
            return $"Selected {fighterId}.";
        });

        public async Task<string> StartMatch(string fighterId, string opponentId)
        {
            string id = null;
            await Run(async () =>
            {
                id = await Backend.StartMatchAsync(fighterId, opponentId);
                return "Fight!";
            });
            return id;
        }

        /// xp: fighter card XP for the fighters that fought (see FighterCards.XpFor).
        public async Task<MatchReport> EndMatch(string matchId, MatchResult result, IDictionary<string, long> xp = null)
        {
            MatchReport report = null;
            await Run(async () =>
            {
                report = await Backend.EndMatchAsync(matchId, result, xp);
                Profile.fightPoints = report.fightPoints;
                foreach (var kv in report.xpTotal) Profile.xp[kv.Key] = kv.Value;
                return report.reason switch
                {
                    "daily-cap" => $"+{report.pointsAwarded} points (daily limit reached).",
                    "too-short" => "Match too short to earn points.",
                    "abandoned" => "Match took too long to earn points.",
                    "not-saved" => "Couldn't save points for that match (check the clock on this device).",
                    _ => $"+{report.pointsAwarded} points!",
                };
            });
            return report;
        }

        private async Task Run(Func<Task<string>> action)
        {
            Busy = true;
            try
            {
                Status = await action();
            }
            catch (BackendException e)
            {
                Status = e.Message;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Status = "Something went wrong. Check the Console.";
            }
            finally
            {
                Busy = false;
            }
        }
    }
}
