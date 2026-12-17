using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

// The reply classes below are filled in by JsonUtility, which the compiler can't see.
#pragma warning disable 0649

namespace Bubba.Backend
{
    /// The web build's save: Firebase sign-in and Firestore, through
    /// game/Web/bubba-firebase.js on the page (the Firebase Unity SDK doesn't
    /// run in browsers). Free Spark plan: firebase/firestore.rules checks
    /// every write, so this class can't hand out coins the rules won't allow.
    public class WebFirebaseBackend : IGameBackend
    {
        public string Name => "Firebase";

        /// SignInAsync throws this when bubba-firebase.js has no config yet.
        public const string NotConfigured = "not-configured";

        private PlayerProfile profile;
        private readonly List<CatalogAbility> catalog = ShopCatalog.All();
        private CatalogAbility Find(string id) => catalog.FirstOrDefault(a => a.id == id);

        public async Task SignInAsync()
        {
            profile = ToProfile(await WebFirebaseBridge.Send("init", new WebFirebaseBridge.Args { fighter = "gorilla" }, 30f));
        }

        public async Task<PlayerProfile> LoadProfileAsync()
        {
            profile = ToProfile(await WebFirebaseBridge.Send("profile", new WebFirebaseBridge.Args()));
            return profile;
        }

        public Task<List<CatalogAbility>> LoadAbilityCatalogAsync() => Task.FromResult(catalog);

        public async Task SetSelectedFighterAsync(string fighterId)
        {
            var keep = profile.equippedAbilities.Where(id => Find(id)?.UsableBy(fighterId) == true).ToArray();
            profile = ToProfile(await WebFirebaseBridge.Send("settings", new WebFirebaseBridge.Args
            {
                fields = new[] { "selectedFighter", "equippedAbilities" },
                selectedFighter = fighterId,
                equippedAbilities = keep,
            }));
        }

        public async Task<string> StartMatchAsync(string fighterId, string opponentId)
        {
            string id = Guid.NewGuid().ToString("N");
            // The rules refuse a match with a fighter the player hasn't unlocked.
            await WebFirebaseBridge.Send("start", new WebFirebaseBridge.Args { matchId = id, fighter = fighterId, opponent = opponentId });
            return id;
        }

        public async Task<MatchReport> EndMatchAsync(string matchId, MatchResult result, IDictionary<string, long> xp = null)
        {
            var give = (xp ?? new Dictionary<string, long>()).Take(2).ToArray();
            string json = await WebFirebaseBridge.Send("finish", new WebFirebaseBridge.Args
            {
                result = result.ToString().ToLowerInvariant(),
                fields = give.Select(kv => kv.Key).ToArray(),
                amounts = give.Select(kv => Math.Max(0, Math.Min(FighterCards.MaxXpPerFight, kv.Value))).ToArray(),
            });
            var r = JsonUtility.FromJson<Finish>(json);
            var gained = new Dictionary<string, long>();
            var totals = new Dictionary<string, long>();
            for (int i = 0; r.xpIds != null && r.xpGained != null && r.xpTotal != null && i < r.xpIds.Length && i < r.xpGained.Length && i < r.xpTotal.Length; i++)
            {
                gained[r.xpIds[i]] = r.xpGained[i];
                totals[r.xpIds[i]] = r.xpTotal[i];
                if (profile != null) profile.xp[r.xpIds[i]] = r.xpTotal[i];
            }
            if (profile != null) profile.fightPoints = r.fightPoints;
            return new MatchReport { pointsAwarded = r.pointsAwarded, fightPoints = r.fightPoints, reason = r.reason, xpAwarded = gained, xpTotal = totals };
        }

        public async Task<PlayerProfile> PromoteFighterAsync(string fighterId)
        {
            int star = FighterCards.StarsOf(profile, fighterId) + 1;
            if (star > FighterCards.MaxStars) throw new BackendException("That fighter is fully powered up.");
            if (FighterCards.LevelOf(profile, fighterId) < FighterCards.PromoteLevel(star))
                throw new BackendException($"Reach level {FighterCards.PromoteLevel(star)} first.");
            profile = ToProfile(await WebFirebaseBridge.Send("promote", new WebFirebaseBridge.Args { itemId = fighterId, price = FighterCards.PromoteCost(star) }));
            return profile;
        }

        public async Task<long> PurchaseAbilityAsync(string abilityId)
        {
            var item = Find(abilityId) ?? throw new BackendException("That item does not exist.");
            if (item.premiumOnly && !profile.isPremium) throw new BackendException("That needs the premium version.");
            profile = ToProfile(await WebFirebaseBridge.Send("buy", new WebFirebaseBridge.Args { itemId = abilityId, price = item.cost }));
            return profile.fightPoints;
        }

        public async Task EquipAbilitiesAsync(IList<string> abilityIds)
        {
            if (abilityIds.Count > 2) throw new BackendException("You can equip at most 2 abilities.");
            profile = ToProfile(await WebFirebaseBridge.Send("settings", new WebFirebaseBridge.Args
            {
                fields = new[] { "equippedAbilities" },
                equippedAbilities = abilityIds.ToArray(),
            }));
        }

        public async Task EquipWeaponsAsync(IList<string> weaponIds)
        {
            profile = ToProfile(await WebFirebaseBridge.Send("settings", new WebFirebaseBridge.Args
            {
                fields = new[] { "equippedWeapons" },
                equippedWeapons = weaponIds.ToArray(),
            }));
        }

        public bool SupportsAccounts => true;

        public async Task<PlayerProfile> OpenAccountAsync()
        {
            // The box is plain HTML; bubba-firebase.js keeps its key presses away from the game.
            // No time limit: the player may take a while to type.
            string json = await WebFirebaseBridge.Send("account", new WebFirebaseBridge.Args(), 3600f);
            if (!string.IsNullOrEmpty(json) && json != "null") profile = ToProfile(json);
            return profile;
        }

        public async Task<PlayerProfile> SignOutAsync()
        {
            profile = ToProfile(await WebFirebaseBridge.Send("signout", new WebFirebaseBridge.Args(), 30f));
            return profile;
        }

        public async Task<PlayerProfile> GrantAllAsync(IList<string> itemIds)
        {
            profile = ToProfile(await WebFirebaseBridge.Send("grant", new WebFirebaseBridge.Args { fields = itemIds.ToArray() }, 30f));
            return profile;
        }

        public async Task<PlayerProfile> AwardTrophyAsync(string trophyId)
        {
            profile = ToProfile(await WebFirebaseBridge.Send("trophy", new WebFirebaseBridge.Args { itemId = trophyId }, 30f));
            return profile;
        }

        [Serializable]
        private class Profile
        {
            public string account;
            public string uid;
            public string displayName;
            public long fightPoints;
            public bool isPremium;
            public string selectedFighter;
            public string[] equippedAbilities;
            public string[] equippedWeapons;
            public string[] owned;
            public string[] trophies;
            public Card[] cards;
        }

        [Serializable]
        private class Card
        {
            public string id;
            public long xp;
            public int stars;
        }

        [Serializable]
        private class Finish
        {
            public long pointsAwarded;
            public long fightPoints;
            public string reason;
            public string[] xpIds;
            public long[] xpGained;
            public long[] xpTotal;
        }

        private static PlayerProfile ToProfile(string json)
        {
            var p = JsonUtility.FromJson<Profile>(json);
            var made = new PlayerProfile
            {
                displayName = string.IsNullOrEmpty(p.displayName) ? "Fighter" : p.displayName,
                account = p.account ?? "",
                uid = p.uid ?? "",
                fightPoints = p.fightPoints,
                isPremium = p.isPremium,
                selectedFighter = p.selectedFighter,
                equippedAbilities = (p.equippedAbilities ?? new string[0]).ToList(),
                equippedWeapons = (p.equippedWeapons ?? new string[0]).ToList(),
                ownedAbilities = new HashSet<string>(p.owned ?? new string[0]),
                trophies = (p.trophies ?? new string[0]).ToList(),
            };
            foreach (var c in p.cards ?? new Card[0])
            {
                if (string.IsNullOrEmpty(c.id)) continue;
                if (c.xp > 0) made.xp[c.id] = c.xp;
                if (c.stars > 0) made.stars[c.id] = c.stars;
            }
            return made;
        }
    }

    /// Receives replies from the page. Created by the first request.
    public class WebFirebaseBridge : MonoBehaviour
    {
        [Serializable]
        public class Args
        {
            public string fighter;
            public string opponent;
            public string itemId;
            public long price;
            public string matchId;
            public string result;
            public string[] fields;
            public string selectedFighter;
            public string[] equippedAbilities;
            public string[] equippedWeapons;
            /// finish: XP for each fighter named in fields.
            public long[] amounts;
        }

        [Serializable]
        private class Request
        {
            public int id;
            public string action;
            public Args args;
        }

        [Serializable]
        private class Reply
        {
            public int id;
            public bool ok;
            public string error;
            public string data;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void BubbaFirebase_Send(string json);
#else
        private static void BubbaFirebase_Send(string json)
        {
            // Not a browser: there is no page to talk to.
            var r = JsonUtility.FromJson<Request>(json);
            instance.OnReply(JsonUtility.ToJson(new Reply { id = r.id, ok = false, error = WebFirebaseBackend.NotConfigured }));
        }
#endif

        private static WebFirebaseBridge instance;
        private static int nextId;
        private static readonly Dictionary<int, TaskCompletionSource<string>> pending = new Dictionary<int, TaskCompletionSource<string>>();
        private static readonly Dictionary<int, float> deadlines = new Dictionary<int, float>();

        /// Sends one request and waits for the reply's data (JSON).
        public static Task<string> Send(string action, Args args, float timeoutSeconds = 15f)
        {
            if (instance == null)
            {
                instance = new GameObject("WebFirebaseBridge").AddComponent<WebFirebaseBridge>();
                DontDestroyOnLoad(instance.gameObject);
            }
            int id = ++nextId;
            var done = new TaskCompletionSource<string>();
            pending[id] = done;
            deadlines[id] = Time.realtimeSinceStartup + timeoutSeconds;
            BubbaFirebase_Send(JsonUtility.ToJson(new Request { id = id, action = action, args = args }));
            return done.Task;
        }

        /// Called by the page with SendMessage.
        public void OnReply(string json)
        {
            var r = JsonUtility.FromJson<Reply>(json);
            if (r == null || !pending.TryGetValue(r.id, out var done)) return;
            pending.Remove(r.id);
            deadlines.Remove(r.id);
            if (r.ok) done.TrySetResult(r.data);
            else done.TrySetException(new BackendException(string.IsNullOrEmpty(r.error) ? "Save failed." : r.error));
        }

        private void Update()
        {
            if (deadlines.Count == 0) return;
            float now = Time.realtimeSinceStartup;
            foreach (var id in deadlines.Where(d => now > d.Value).Select(d => d.Key).ToList())
            {
                deadlines.Remove(id);
                if (pending.TryGetValue(id, out var done))
                {
                    pending.Remove(id);
                    done.TrySetException(new BackendException("The server took too long. Check your connection."));
                }
            }
        }
    }
}
