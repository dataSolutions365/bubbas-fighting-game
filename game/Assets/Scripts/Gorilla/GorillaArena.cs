using System.Linq;
using Bubba.Abilities;
using Bubba.Backend;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Bubba.Gorilla
{
    /// Builds a 3D test arena with two armored gorillas: you against the CPU.
    /// Open Assets/Scenes/GorillaArena.unity and press Play, or add this one
    /// component to an empty GameObject in any scene.
    ///
    /// Keys: WASD move anywhere in the ring (camera-relative), J hammer (J again
    /// for a side swing), K kicks, I flip kick, Space jump attack, L lunge,
    /// Shift block (hold), E pick up a dropped hammer, Q/1/2 special abilities (when the meter is full), R restart.
    /// Damage, reach and speed of every move are under "Moves" in the Inspector.
    /// Landing hits fills the special meter. A win earns points (through
    /// GameSession, the same as the rest of the game) to buy more specials.
    public class GorillaArena : MonoBehaviour
    {
        /// One character on the Choose Your Fighter screen.
        [System.Serializable]
        public class FighterDef
        {
            public string displayName = "Armored Gorilla";
            [Tooltip("Folder under Resources with <folder>.fbx, <folder>_Color.png and <folder>_Normal.png.")]
            public string folder = "ArmoredGorilla";
            [Tooltip("Fighter id for points and which special abilities it may equip.")]
            public string fighterId = "gorilla";
            [Tooltip("Height in metres.")]
            public float height = 1.9f;
            [Tooltip("1 = the model's own legs. 1.2 = thighs 20% longer.")]
            public float legLength = 1f;
            public float maxHealth = 100f;
            public float walkSpeed = 1.3f;
            [Tooltip("Carries the hammer (the model file has one in its right hand).")]
            public bool hasHammer = true;
            [Tooltip("Boss: small hits don't stop it, and it builds up rage. Off = quick: hits in a row give a speed boost.")]
            public bool tough = true;
            [Tooltip("How far its hits send the other fighter. 1 = normal.")]
            public float impact = 1.9f;
            [Tooltip("What it fights with, for the select screen.")]
            public string weapons = "War hammer";
            [Tooltip("Fights with the sword in its right hand (the model file has a SwordTip bone).")]
            public bool hasSword;
            [Tooltip("How hard it hits. 1 = the numbers in Moves.")]
            public float power = 1f;
            [Tooltip("Its own special on Q.")]
            public GorillaFighter.Signature signature = GorillaFighter.Signature.SkyPound;
            [Tooltip("Its wildest special, on G.")]
            public GorillaFighter.Signature ultimate = GorillaFighter.Signature.FootSlam;
            [Tooltip("The specials this fighter can bring on 1 and 2. The first two come free, the rest are in the shop.")]
            public string[] abilities = { "roar", "arena-smash" };
            [TextArea] public string blurb = "";
        }

        [Tooltip("The fighters you can pick. Add more here as characters are ready.")]
        public FighterDef[] roster =
        {
            new FighterDef { displayName = "Armored Gorilla", folder = "ArmoredGorilla", fighterId = "gorilla", height = 2.4f, legLength = 1.18f,
                             maxHealth = 135f, walkSpeed = 1.15f, hasHammer = true, power = 1.2f, signature = GorillaFighter.Signature.SkyPound, ultimate = GorillaFighter.Signature.FootSlam,
                             abilities = new[] { "roar", "arena-smash", "charge", "thick-hide", "chest-beat" },
                             blurb = "The boss. Slow, but small hits don't stop him. Getting hit makes him angry, and rage makes him stronger." },
            new FighterDef { displayName = "Hedgehog", folder = "Hedgehog", fighterId = "hedgehog", height = 1.75f, legLength = 1f,
                             maxHealth = 110f, walkSpeed = 1.6f, hasHammer = false, power = 1.05f, signature = GorillaFighter.Signature.DizzyDash, ultimate = GorillaFighter.Signature.WorldRun,
                             abilities = new[] { "punch-flurry", "speed-kick", "spiky-ball", "quill-burst", "frenzy" },
                             tough = false, impact = 1f, weapons = "Fists and feet",
                             blurb = "Small and quick. Land hits in a row without getting hit for a speed boost, then slow motion!" },
            new FighterDef { displayName = "Dino", folder = "Dino", fighterId = "dino", height = 2.6f, legLength = 1f,
                             maxHealth = 125f, walkSpeed = 1.2f, hasHammer = false, power = 1.05f, signature = GorillaFighter.Signature.HornCharge, ultimate = GorillaFighter.Signature.HornBeam,
                             tough = true, impact = 1.7f, weapons = "Jaws, claws and tail",
                             abilities = new[] { "quake-slam", "roar", "tail-whirl", "thick-hide", "frenzy" },
                             blurb = "Bites, claws, stomps and tail smacks. His horn has black widow venom that stuns, and it fires a beam!" },
            new FighterDef { displayName = "Hooded Warrior", folder = "Warrior", fighterId = "warrior", height = 1.9f, legLength = 1f,
                             maxHealth = 115f, walkSpeed = 1.4f, hasHammer = false, hasSword = true, power = 1.1f, signature = GorillaFighter.Signature.ShadowStep, ultimate = GorillaFighter.Signature.BladeStorm,
                             tough = false, impact = 1f, weapons = "Sword",
                             abilities = new[] { "whirlwind", "sky-cutter", "frenzy" },
                             blurb = "A masked swordsman. His blade reaches further than any fist. He can vanish in smoke and strike from behind." },
        };
        [Tooltip("Damage, reach and speed of every move, shared by all fighters. Changes apply when a fight starts.")]
        public GorillaMoveSet moves = new GorillaMoveSet();
        [Tooltip("Extra turn for the models, in degrees. Our Blender export already faces them forward.")]
        public float modelYaw = 0f;
        public float startDistance = 3.5f;
        [Tooltip("Half the width of the square ring the fighters fight in.")]
        public float ringHalfWidth = 6.3f;
        [Tooltip("Tint for the CPU when both players pick the same fighter.")]
        public Color rivalTint = new Color(1f, 0.55f, 0.45f);
        [Tooltip("The hammer that flies off when it's knocked out of a hand.")]
        public string hammerProp = "ArmoredGorilla/HammerProp";

        private bool selecting = true;
        private int playerPick = 0;
        private int rivalPick = 1;
        [Tooltip("The arena picked on the select screen.")]
        public ArenaKind arenaPick = ArenaKind.BoxingRing;
        [Tooltip("Fight left and right, seen from the side by a steady camera. Untick for the old all-around 3D fight.")]
        public bool flat = true;
        [Tooltip("Testing and showing off: the computer plays both fighters.")]
        public bool cpuVsCpu;
        private readonly GorillaCpu playerCpu = new GorillaCpu();
        private float camX, camDist;
        private GorillaStage stage;
        private GorillaGlobe globe;
        private bool onGlobe;

        // The arena picked for this fight, to go back to after being knocked into others.
        private ArenaKind homeArena;
        private float whiteUntil;
        private readonly System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<string>> loadouts = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<string>>();

        private GorillaFighter player;
        private GorillaFighter rival;
        private readonly GorillaCpu cpu = new GorillaCpu();
        private AbilityLibrary abilityLibrary;
        private readonly System.Collections.Generic.List<GorillaWeaponPickup> pickups = new System.Collections.Generic.List<GorillaWeaponPickup>();
        private Camera cam;
        private float hitFlashUntil;
        private string banner = "FIGHT!";
        private float bannerUntil;
        private string matchId;
        private bool matchReported;
        private string popup;
        private float popupUntil;
        private float shakeSize = 0.05f;
        private GorillaImpact impact;

        private float camYaw;
        private bool camReady;
        private float orbitYaw;
        private float zoom = 1f;
        private GorillaTouch touch;
        // Each gorilla's body material, so a hit can make it flash.
        private readonly System.Collections.Generic.Dictionary<GorillaFighter, Material> flashMats = new System.Collections.Generic.Dictionary<GorillaFighter, Material>();
        private readonly System.Collections.Generic.Dictionary<GorillaFighter, float> flashUntil = new System.Collections.Generic.Dictionary<GorillaFighter, float>();
        private readonly System.Collections.Generic.Dictionary<GorillaFighter, bool> flashBlocked = new System.Collections.Generic.Dictionary<GorillaFighter, bool>();

        /// A faint flash on a hit (the special meter on screen shows when the special is ready).
        private void UpdateFlashes()
        {
            foreach (var kv in flashMats)
            {
                var f = kv.Key;
                if (kv.Value == null || !kv.Value.HasProperty("_EmissionColor")) continue;
                Color c = Color.black;
                if (f.IsRaging) c = new Color(0.16f, 0.015f, 0f) * (0.75f + 0.25f * Mathf.Sin(Time.time * 9f));
                else if (f.IsSlowed) c = new Color(0.02f, 0.05f, 0.16f);
                if (flashUntil.TryGetValue(f, out var until) && Time.time < until)
                    c = flashBlocked.TryGetValue(f, out var b) && b ? new Color(0.01f, 0.015f, 0.03f) : new Color(0.1f, 0.07f, 0.05f);
                kv.Value.SetColor("_EmissionColor", c);
            }
        }

        /// Dust blown outward along the floor by a Sky Pound or a Roar.
        private void Shockwave(Vector3 at) => impact.DustRing(new Vector3(at.x, 0.08f, at.z));

        private void Awake()
        {
            if (GameSession.Instance == null) new GameObject("GameSession").AddComponent<GameSession>();
            abilityLibrary = AbilityLibrary.CreateDefaults();
            touch = new GorillaTouch();
            if (Application.isMobilePlatform)
            {
                // Keep it smooth on phones.
                QualitySettings.antiAliasing = 0;
                QualitySettings.shadowResolution = ShadowResolution.Low;
                QualitySettings.shadowCascades = 1;
                QualitySettings.pixelLightCount = 1;
            }
            BuildStage();
            selecting = true; // the Choose Your Fighter screen comes first
        }

        /// Builds both fighters from the picks on the select screen and starts the fight.
        private void StartFight()
        {
            selecting = false;
            camReady = false;
            homeArena = arenaPick;
            if (stage == null || stage.kind != arenaPick) BuildArena();
            foreach (var i in stage.items) if (i != null) Destroy(i.gameObject);
            stage.items.Clear();
            ringHalfWidth = stage.Half;
            foreach (var f in new[] { player, rival })
            {
                if (f != null) Destroy(f.gameObject);
            }
            foreach (var p in pickups)
            {
                if (p != null) Destroy(p.gameObject);
            }
            pickups.Clear();
            flashMats.Clear();
            var me = roster[Mathf.Clamp(playerPick, 0, roster.Length - 1)];
            var them = roster[Mathf.Clamp(rivalPick, 0, roster.Length - 1)];
            player = BuildGorilla(me, "You", PlayerStart, Color.white);
            rival = BuildGorilla(them, "Rival", RivalStart, playerPick == rivalPick ? rivalTint : Color.white);
            if (player == null || rival == null) return;
            player.opponent = rival;
            rival.opponent = player;
            player.FaceOpponentNow();
            rival.FaceOpponentNow();
            foreach (var f in new[] { player, rival })
            {
                f.GotHit += (victim, dmg, blocked) =>
                {
                    hitFlashUntil = Time.time + (blocked ? 0.06f : 0.15f);
                    shakeSize = blocked ? 0.01f : Mathf.Clamp(dmg * 0.006f, 0.01f, 0.12f);
                    var foe = victim.opponent;
                    var limb = foe != null && foe.Current != null && foe.Current.limb != "" && foe.Current.weaponReach <= 0f ? foe.Bone(foe.Current.limb) : victim.Bone("Spine1");
                    impact.Hit(limb != null ? limb.position : victim.transform.position + Vector3.up, dmg, blocked);
                    flashUntil[victim] = Time.time + 0.1f;
                    flashBlocked[victim] = blocked;
                };
                f.WeaponDropped += OnWeaponDropped;
                f.Boosted += (who, text) =>
                {
                    Popup((who == player ? "" : "RIVAL: ") + text);
                    if (who.tough) { Shockwave(who.transform.position); hitFlashUntil = Time.time + 0.25f; shakeSize = 0.08f; }
                };
                f.Travelled += OnTravelled;
                f.WildHit += (at, n) =>
                {
                    bool slam = player.IsSlamming || rival.IsSlamming;
                    if (slam) { impact.Slam(at); Shockwave(at); } else impact.Hit(at, 6f, false);
                    hitFlashUntil = Time.time + (slam ? 0.2f : 0.08f);
                    shakeSize = slam ? 0.12f : 0.04f;
                    Popup(n + (n == 1 ? " HIT!" : " HITS!"));
                };
                f.Smashed += (who, prop, at) =>
                {
                    impact.Slam(at);
                    impact.Crash();
                    hitFlashUntil = Time.time + 0.3f;
                    shakeSize = 0.14f;
                    Popup(prop.car ? "SLAMMED ONTO A CAR!" : "SMASHED INTO THE DUMPSTER!");
                };
                f.Grappled += (who, text, at, slam) =>
                {
                    if (slam) { impact.Slam(at); Shockwave(at); } else impact.Hit(at, 5f, false);
                    hitFlashUntil = Time.time + (slam ? 0.25f : 0.08f);
                    shakeSize = slam ? 0.12f : 0.03f;
                    if (text != null) Popup(text);
                };
                f.FellOff += who => Popup(who == player ? "YOU FELL OFF THE CLIFF!" : "KNOCKED OFF THE CLIFF!");
                f.Said += (who, text) => Popup((who == player ? "" : "RIVAL: ") + text);
                f.Pounded += who => { impact.Slam(who.transform.position); Shockwave(who.transform.position); hitFlashUntil = Time.time + 0.4f; shakeSize = 0.15f; };
                f.GuardBroke += victim => Popup(victim == player ? "YOUR GUARD BROKE!" : "GUARD BROKEN!");
                f.GotBackHit += victim => Popup(victim == player ? "HIT FROM BEHIND!" : "BACK HIT! x1.5");
                f.UsedSpecial += (who, name) =>
                {
                    Popup((who == player ? "YOU: " : "RIVAL: ") + name.ToUpper() + "!");
                    if (name == "Roar" || name == "Quill Burst") { Shockwave(who.transform.position); hitFlashUntil = Time.time + 0.3f; shakeSize = 0.08f; }
                };
            }
            UseArena();
            rival.specials = them.abilities.Take(2).Select(id => abilityLibrary.Find(id)).ToArray();
            StartRound();
        }

        /// Tells both fighters about the arena they're in: its size, cliff, ice, cars and dumpsters.
        private void UseArena()
        {
            foreach (var f in new[] { player, rival })
            {
                f.arenaHalfWidth = ringHalfWidth;
                f.ledge = arenaPick == ArenaKind.Cliff;
                f.slippery = arenaPick == ArenaKind.Ice;
                f.propAt = stage.PropAt;
                f.nearestCar = stage.NearestCar;
            }
        }

        private void ClearPickups()
        {
            foreach (var p in pickups)
            {
                if (p != null) Destroy(p.gameObject);
            }
            pickups.Clear();
        }

        private void GoToArena(ArenaKind kind)
        {
            arenaPick = kind;
            BuildArena();
            ClearPickups();
            player.NewPlace();
            rival.NewPlace();
            UseArena();
        }

        /// Somebody is being hit so hard that they end up in another arena.
        private void OnTravelled(GorillaFighter who, int step)
        {
            if (step == 1)
            {
                int n = GorillaStage.Names.Length;
                GoToArena((ArenaKind)(((int)arenaPick + Random.Range(1, n)) % n));
                whiteUntil = Time.time + 0.45f;
                camReady = false;
                return;
            }
            impact.Slam(who.opponent.transform.position);
            if (step == 0) impact.Crash();
            else
            {
                Shockwave(who.opponent.transform.position);
                Popup("WELCOME TO THE " + GorillaStage.Names[(int)arenaPick].ToUpper() + "!");
            }
            hitFlashUntil = Time.time + 0.35f;
            shakeSize = 0.15f;
        }

        private FighterDef PlayerDef => roster[Mathf.Clamp(playerPick, 0, roster.Length - 1)];

        /// Equips the player's specials from their profile and opens a match record.
        private async void StartRound()
        {
            banner = "FIGHT!";
            bannerUntil = Time.time + 1.5f;
            matchReported = false;
            matchId = null;
            var me = player;
            var def = PlayerDef;
            me.specials = def.abilities.Take(2).Select(id => abilityLibrary.Find(id)).ToArray();

            var session = GameSession.Instance;
            while (session != null && !session.Ready) await System.Threading.Tasks.Task.Yield();
            if (session == null || this == null) return;
            // Every fighter brings its own specials, and keeps the ones you picked for it.
            if (session.Profile.selectedFighter != def.fighterId)
            {
                loadouts[session.Profile.selectedFighter ?? ""] = session.Profile.equippedAbilities.ToList();
                await session.SelectFighter(def.fighterId);
                if (loadouts.TryGetValue(def.fighterId, out var mine)) await session.Equip(mine);
            }
            if (session.Profile.equippedAbilities.Count == 0 || session.Profile.equippedAbilities.Any(id => !def.abilities.Contains(id)))
                await session.Equip(def.abilities.Take(2).ToList());
            if (this == null || player != me) return; // another fight has started meanwhile
            var equipped = session.Profile.equippedAbilities.Where(id => def.abilities.Contains(id)).Select(id => abilityLibrary.Find(id)).Where(a => a != null).ToArray();
            if (equipped.Length > 0) me.specials = equipped;
            matchId = await session.StartMatch(me.fighterId, rival.fighterId);
        }

        private async void ReportMatch(MatchResult result)
        {
            matchReported = true;
            var session = GameSession.Instance;
            if (session == null || string.IsNullOrEmpty(matchId)) return;
            await session.EndMatch(matchId, result);
            Popup(session.Status);
        }

        private void Popup(string text)
        {
            popup = text;
            popupUntil = Time.time + 2.5f;
        }

        private void OnWeaponDropped(GorillaFighter who)
        {
            var prefab = Resources.Load<GameObject>(hammerProp);
            if (prefab == null) return;
            var go = Instantiate(prefab);
            go.name = "Dropped Hammer";
            go.transform.localScale = Vector3.one * who.scale;
            var pickup = go.AddComponent<GorillaWeaponPickup>();
            pickups.Add(pickup);
            pickup.arenaHalfWidth = who.arenaHalfWidth;
            pickup.Launch(who.transform.position + Vector3.up * 1.2f, -who.ToOpponent + (flat ? Vector3.zero : Random.insideUnitSphere * 0.5f));
            Popup(who == player ? "Your hammer got knocked away! Grab it!" : "You knocked the hammer away!");
        }

        /// The dropped hammer a gorilla with empty hands is standing next to, or null.
        private GorillaWeaponPickup PickupNear(GorillaFighter f)
        {
            if (f.weapon == null || f.HasWeapon || f.IsKO || f.Current != null) return null;
            foreach (var p in pickups)
            {
                if (!p.Landed) continue;
                Vector3 d = p.transform.position - f.transform.position; d.y = 0f;
                if (d.magnitude <= 1.1f * f.scale) return p;
            }
            return null;
        }

        /// A gorilla with empty hands standing next to the dropped hammer grabs it
        /// when it presses pick up (E for the player; the CPU grabs it on its own).
        private void CheckPickup(bool playerPressed)
        {
            foreach (var f in new[] { player, rival })
            {
                var pickup = PickupNear(f);
                if (pickup == null || (f == player && !playerPressed)) continue;
                f.PickUpWeapon();
                pickups.Remove(pickup);
                Destroy(pickup.gameObject);
                Popup(f == player ? "You grabbed the hammer!" : "The rival grabbed the hammer!");
                break;
            }
        }

        private Vector3 PlayerStart => new Vector3(-startDistance / 2f, 0f, 0f);
        private Vector3 RivalStart => new Vector3(startDistance / 2f, 0f, 0f);

        private GorillaFighter BuildGorilla(FighterDef def, string label, Vector3 start, Color tint)
        {
            string folder = def.folder;
            if (impact == null) impact = gameObject.AddComponent<GorillaImpact>();
            var prefab = Resources.Load<GameObject>(folder + "/" + folder);
            var clips = Resources.LoadAll<AnimationClip>(folder)
                .Where(c => !c.name.StartsWith("__preview__")).ToArray();
            if (prefab == null || clips.Length == 0)
            {
                Debug.LogError($"GorillaArena: couldn't find the model or its moves in Resources/{folder}.");
                return null;
            }

            var root = new GameObject(label);
            root.transform.position = start;
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            var yaw = new GameObject("ModelYaw").transform;
            yaw.SetParent(body, false);
            yaw.localRotation = Quaternion.Euler(0f, modelYaw, 0f);

            var model = Instantiate(prefab, yaw);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;


            // Same size for every model: scale to gorillaHeight and stand on the floor.
            // Only the gorilla body: the hammer keeps its own materials and is not counted in the height.
            var renderers = model.GetComponentsInChildren<SkinnedMeshRenderer>()
                .Where(r => !r.name.Contains("Hammer")).ToArray<Renderer>();
            // Measured on the real skin in the fighting stance.
            var stance = clips.FirstOrDefault(c => c.name.EndsWith("BoxIdle"));
            if (stance != null) stance.SampleAnimation(model, 0f);
            var baked = new Mesh();
            ((SkinnedMeshRenderer)renderers[0]).BakeMesh(baked, true);
            var skin = renderers[0].transform;
            float low = float.MaxValue, high = float.MinValue;
            foreach (var v in baked.vertices)
            {
                float y = skin.TransformPoint(v).y;
                low = Mathf.Min(low, y); high = Mathf.Max(high, y);
            }
            Destroy(baked);
            var bounds = new Bounds(new Vector3(0f, (low + high) / 2f, 0f), new Vector3(1f, high - low, 1f));
            float scale = def.height / Mathf.Max(0.01f, bounds.size.y);
            model.transform.localScale *= scale;
            model.transform.localPosition = new Vector3(0f, -(bounds.min.y - root.transform.position.y) * scale, 0f);

            // Keeps feet on the floor, stretches the legs and makes strikes touch.
            var pose = root.AddComponent<GorillaBody>();
            pose.model = model.transform;
            pose.legStretch = def.legLength;
            pose.thighs = new[] { FindDeep(model.transform, "LeftUpLeg"), FindDeep(model.transform, "RightUpLeg") }.Where(t => t != null).ToArray();
            pose.Init((SkinnedMeshRenderer)renderers[0]);

            var bodyMat = ApplyMaterial(folder, renderers, tint);
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;

            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.applyRootMotion = false;
            var f = root.AddComponent<GorillaFighter>();
            f.moves = MovesFor(def);
            f.body = body;
            f.scale = scale;
            f.pose = pose;
            f.height = def.height;
            f.power = def.power;
            f.MeasureReach(model, clips);
            var anim = root.AddComponent<GorillaAnimator>();
            anim.Init(animator, clips);
            f.arenaHalfWidth = ringHalfWidth;
            f.flat = flat;
            f.modelTurn = model.transform.localRotation;
            flashMats[f] = bodyMat;
            f.weapon = model.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name.Contains("Hammer"));
            var back = FindDeep(model.transform, "Spine2");
            var prop = def.hasHammer ? Resources.Load<GameObject>(hammerProp) : null;
            if (f.weapon != null && back != null && prop != null)
            {
                // The hammer hangs across the back while the fighter uses its fists.
                var holder = new GameObject("Back hammer").transform;
                holder.position = back.position - f.Forward * 0.42f * scale + Vector3.up * 0.1f * scale;
                holder.rotation = Quaternion.LookRotation(f.Forward) * Quaternion.Euler(-12f, 0f, 35f);
                var h = Instantiate(prop, holder);
                h.transform.localPosition = Vector3.zero;
                holder.localScale = Vector3.one * scale;
                holder.SetParent(back, true);
                f.backHammer = holder.gameObject;
            }
            f.anim = anim;
            f.displayName = def.displayName;
            f.fighterId = def.fighterId;
            f.signature = def.signature;
            f.ultimate = def.ultimate;
            f.tough = def.tough;
            f.quick = !def.tough;
            f.impact = def.impact;
            pose.hips = FindDeep(model.transform, "Hips"); pose.chest = FindDeep(model.transform, "Spine2"); pose.head = FindDeep(model.transform, "Head");
            pose.arms = new[] { "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand" }.Select(n => FindDeep(model.transform, n)).ToArray();
            if (!def.tough)
            {
                var trail = root.AddComponent<GorillaSpeedTrail>();
                trail.skin = (SkinnedMeshRenderer)renderers[0];
                if (def.hasSword) trail.color = new Color(0.85f, 0.1f, 0.12f); // red like his mask
                trail.Init(def.height);
            }
            var swordTip = def.hasSword ? FindDeep(model.transform, "SwordTip") : null;
            if (swordTip != null) GorillaSwordTrail.Add(f, swordTip, scale);
            f.ResetFighter(start);
            return f;
        }

        private static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var hit = FindDeep(c, name);
                if (hit != null) return hit;
            }
            return null;
        }

        /// A copy of the shared move numbers, adjusted for this fighter.
        private GorillaMoveSet MovesFor(FighterDef def)
        {
            var m = JsonUtility.FromJson<GorillaMoveSet>(JsonUtility.ToJson(moves));
            m.maxHealth = def.maxHealth;
            m.walkSpeed = def.walkSpeed;
            if (def.fighterId == "dino") DinoMoves(m);
            else if (def.hasSword) SwordMoves(m);
            else if (!def.hasHammer)
            {
                m.walkLoopDistance = 1.38f; // the hedgehog's legs cover more ground per step for its size
                m.runClip = "GorillaRun";
                m.runLoopDistance = 1.51f;
                m.runSpeed = 2.8f; m.runBoost = 1.9f; // a blur: about 9 metres a second
                m.walkBoost = 1.6f;
                m.runWhenFartherThan = 2.2f;
                // Speedy: fast punches and kicks that chain into each other.
                foreach (var p in new[] { m.jab, m.cross, m.hook, m.body, m.body2 }) p.speed *= 1.4f;
                foreach (var p in new[] { m.power, m.uppercut, m.lowKick, m.sweep, m.knee, m.kick1, m.kick2, m.kick3 }) p.speed *= 1.3f;
                // Short arms: it darts in further to land a punch.
                foreach (var p in new[] { m.jab, m.cross, m.hook, m.body, m.body2, m.power, m.uppercut, m.lowKick, m.sweep, m.kick1, m.kick2, m.kick3 }) p.stepIn = 1.1f;
                // Space is a flying knee.
                m.slam.clip = "FlyingKnee"; m.slam.speed = 1.3f; m.slam.travel = 2.2f; m.slam.hitAt = 0.4f; m.slam.airFrom = 0.15f; m.slam.airTo = 0.52f; m.slam.endAt = 0.95f;
                m.tauntClips = new[] { "Speedbag", "Taunt", "Capoeira", "Macaco" };
                m.comboWindow = 0.6f;
            }
            else
            {
                // Heavy: its strikes take longer to throw.
                foreach (var p in new[] { m.jab, m.cross, m.hook, m.body, m.body2, m.power, m.uppercut, m.lowKick, m.sweep, m.knee, m.kick1, m.kick2, m.kick3, m.swing, m.swing2 }) p.speed *= 0.88f;
                // Too heavy for flips: the gorilla's big kick is a drop kick.
                m.flipKick.clip = "DropKick"; m.flipKick.speed = 1.3f; m.flipKick.travel = 0.9f; m.flipKick.solid = true; m.flipKick.hitAt = 0.46f; m.flipKick.airFrom = 0.28f; m.flipKick.airTo = 0.5f; m.flipKick.endAt = 0.97f;
            }
            return m;
        }

        /// The dino bites, claws, stomps and swings his tail instead of punching and kicking.
        /// Clip timings come from tools/blender/2_dino_rig_moves.py.
        private static void DinoMoves(GorillaMoveSet m)
        {
            m.idleClip = "Idle"; m.guardClip = "BoxIdle";
            m.walkClip = "GorillaWalk"; m.walkLoopDistance = 1.1f;
            m.runClip = "GorillaRun"; m.runLoopDistance = 1.6f; m.runSpeed = 1.15f; m.runWhenFartherThan = 3f;
            // J: claw swipes (J J J = left, right, big right rake). Hold F for low swipes.
            m.jab = new GorillaMove("Jab", 1f, damage: 3f, hitAt: 0.5f) { limb = "LeftHand", aimAt = "Head" };
            m.cross = new GorillaMove("Cross", 1f, damage: 5f, hitAt: 0.28f) { limb = "RightHand", aimAt = "Head" };
            m.hook = new GorillaMove("ClawSwipe", 1f, damage: 7f, hitAt: 0.35f) { limb = "RightHand", aimAt = "Spine2" };
            m.body = new GorillaMove("BodyJab", 1f, damage: 3f, hitAt: 0.55f) { limb = "LeftHand", aimAt = "Spine1" };
            m.body2 = new GorillaMove("BodyCross", 1f, damage: 5f, hitAt: 0.25f) { limb = "RightHand", aimAt = "Spine1" };
            // U: the Jaw Clamp Spin. Bite, hold on, spin round, fling (see GorillaFighterDino). Uppercut = both claws rake up.
            m.power = new GorillaMove("JawClampSpin", 1f, damage: 6f, hitAt: 0.17f, cooldown: 2.4f, disarmChance: 0.3f) { limb = "Head", aimAt = "Spine2", stepIn = 1.1f };
            m.uppercut = new GorillaMove("Uppercut", 1f, damage: 11f, hitAt: 0.3f, bigHit: true, disarmChance: 0.3f) { limb = "RightHand", aimAt = "Head" };
            // K: Foot Stomp, a high stomping kick, then the Tail Smack. F+K = small stomp, then a low tail sweep.
            m.kick1 = new GorillaMove("FootStomp", 1.1f, damage: 7f, hitAt: 0.43f) { limb = "RightFoot", aimAt = "LeftLeg" };
            m.kick2 = new GorillaMove("HighKick", 1.1f, damage: 8f, hitAt: 0.43f) { limb = "LeftFoot", aimAt = "Spine1", stepIn = 1f };
            m.kick3 = new GorillaMove("TailSmack", 1.1f, damage: 12f, range: 2.1f, hitAt: 0.46f, bigHit: true, disarmChance: 0.4f) { limb = "" };
            m.lowKick = new GorillaMove("KickFront", 1.2f, damage: 4f, hitAt: 0.45f) { limb = "RightFoot", aimAt = "LeftLeg" };
            m.sweep = new GorillaMove("Sweep", 1.1f, damage: 8f, range: 2f, hitAt: 0.44f, bigHit: true) { limb = "" };
            m.knee = new GorillaMove("Knee", 1.1f, damage: 7f, hitAt: 0.37f) { limb = "Head", aimAt = "Head" };
            // I: Jump Slam. Space is a jump (flat fight), or the Jump Slam in the 3D fight.
            m.flipKick = new GorillaMove("JumpSlam", 1.05f, travel: 1.2f, damage: 14f, range: 1.9f, hitAt: 0.6f, cooldown: 1.5f, bigHit: true, disarmChance: 0.4f)
                { passThrough = true, solid = true, airFrom = 0.15f, airTo = 0.6f };
            m.slam = m.flipKick.Copy();
            // L: run in, then a big claw rake.
            m.lunge = new GorillaMove("ClawSwipe", 1.1f, damage: 13f, hitAt: 0.35f, cooldown: 2.5f, bigHit: true, disarmChance: 0.5f) { limb = "RightHand", aimAt = "Spine2", stepIn = 1.2f };
            m.tauntClips = new[] { "Taunt", "Capoeira" };
        }

        /// The hooded warrior: J, U and H swing the sword, I is the flipping sword attack.
        /// All swings and flips are Preston's Mixamo sword and flip moves (6_sword_moves.py).
        ///   J J J  stab, outward cut, chop     U  heavy cut     J J U / J U  rising cut
        private static void SwordMoves(GorillaMoveSet m)
        {
            m.walkLoopDistance = 1.71f; // his stride, measured in Blender
            m.runLoopDistance = 1.88f;
            m.runSpeed = 1.5f; m.runBoost = 1.4f;
            m.runWhenFartherThan = 3f;
            m.idleClip = "SwordGuard";
            m.guardClip = "SwordGuard";
            Blade(m.jab, "Cross", 1.15f, 5f, 0.27f);
            Blade(m.cross, "SwordOutward", 1.2f, 6f, 0.31f);
            Blade(m.hook, "SwordChop", 1.3f, 8f, 0.47f);
            Blade(m.power, "SwordHeavy", 1.1f, 11f, 0.5f);
            Blade(m.uppercut, "Uppercut", 1.1f, 13f, 0.3f);
            Blade(m.lunge, "SlideSlash", 1.2f, 14f, 0.59f); // charge (L) ends in a sliding cut
            // I: a front twisting flip, cutting on the way down.
            var f = m.flipKick;
            f.clip = "FlipSlash"; f.speed = 1.3f; f.travel = 2.2f; f.damage = 16f; f.range = 1.9f;
            f.hitAt = 0.68f; f.airFrom = 0.15f; f.airTo = 0.72f; f.endAt = 0.92f; f.disarmChance = 0.4f;
            m.tauntClips = new[] { "Taunt", "SwordPowerUp", "Cartwheel" };
            m.comboWindow = 0.55f;
        }

        /// Turns a punch into a sword cut. Reach is measured at the point of the blade.
        private static void Blade(GorillaMove p, string clip, float speed, float damage, float hitAt)
        {
            p.clip = clip; p.speed = speed; p.damage = damage; p.hitAt = hitAt;
            p.limb = "SwordTip"; p.weaponReach = 0f; p.stepIn = 0.5f; p.aimAt = "Spine2";
        }

        private Material ApplyMaterial(string folder, Renderer[] renderers, Color tint)
        {
            var color = Resources.Load<Texture2D>(folder + "/" + folder + "_Color");
            var normal = Resources.Load<Texture2D>(folder + "/" + folder + "_Normal");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null || UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null) shader = Shader.Find("Standard");
            var mat = new Material(shader) { color = tint };
            if (color != null)
            {
                mat.mainTexture = color;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", color);
            }
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.3f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.3f);
            foreach (var r in renderers) r.sharedMaterial = mat;
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            return mat;
        }

        private void BuildStage()
        {
            cam = Camera.main;
            if (cam == null)
            {
                cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
            }
            cam.fieldOfView = 38f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.022f, 0.03f);

            foreach (var l in FindObjectsOfTypeSafe()) l.enabled = false;
            QualitySettings.shadowDistance = 40f;
            QualitySettings.pixelLightCount = 8;
            BuildArena();
        }

        private static Light[] FindObjectsOfTypeSafe() => Resources.FindObjectsOfTypeAll<Light>().Where(l => l.gameObject.scene.IsValid()).ToArray();

        /// Hides ropes and posts that are between the camera and the fight.
        private void HideNearRopes()
        {
            if (stage == null) return;
            Vector3 c = cam.transform.position;
            foreach (var r in stage.edges)
            {
                if (r == null) continue;
                Vector3 p = r.transform.position, e = r.transform.lossyScale * 0.5f;
                bool xSide = Mathf.Abs(p.x) > ringHalfWidth && e.x < 10f, zSide = Mathf.Abs(p.z) > ringHalfWidth;
                // Only the ends of a street (cars) count on X; buildings line the Z sides.
                if (zSide && Mathf.Abs(p.z) > ringHalfWidth + 1.2f) xSide = false;
                bool near = (xSide && c.x * Mathf.Sign(p.x) > Mathf.Abs(p.x) - e.x - 1.6f) || (zSide && c.z * Mathf.Sign(p.z) > Mathf.Abs(p.z) - e.z - 1.6f);
                r.enabled = !near;
            }
            // Cars and dumpsters go as a whole, and only when they really block the view.
            bool someoneUp = player != null && (player.IsOnCar || rival.IsOnCar);
            foreach (var prop in stage.props)
            {
                if (prop == null || player == null) continue;
                bool blocks = prop.Touches(c, 0.6f) && c.y < prop.top + 0.6f;
                if (!(someoneUp && prop.car))
                    blocks = blocks || prop.Blocks(c, player.transform.position + Vector3.up) || prop.Blocks(c, rival.transform.position + Vector3.up);
                // Out of the way when it stands between the camera and the fight.
                Vector3 mid = (player.transform.position + rival.transform.position) * 0.5f, view = c - mid, to = prop.transform.position - mid;
                view.y = to.y = 0f;
                if (!(someoneUp && prop.car) && Vector3.Dot(to, view.normalized) > 2.2f) blocks = true;
                prop.Show(!blocks);
            }
        }

        private void Update()
        {
            if (selecting)
            {
                // Arrow keys / A-D pick your fighter, W-S the rival, Enter or Space starts.
                if (Key(KeyCode.A, true) || Key(KeyCode.LeftArrow, true)) playerPick = (playerPick + roster.Length - 1) % roster.Length;
                if (Key(KeyCode.D, true) || Key(KeyCode.RightArrow, true)) playerPick = (playerPick + 1) % roster.Length;
                if (Key(KeyCode.W, true) || Key(KeyCode.UpArrow, true)) rivalPick = (rivalPick + roster.Length - 1) % roster.Length;
                if (Key(KeyCode.S, true) || Key(KeyCode.DownArrow, true)) rivalPick = (rivalPick + 1) % roster.Length;
                if (Key(KeyCode.Q, true)) PickArena(-1);
                if (Key(KeyCode.E, true)) PickArena(1);
                if (Key(KeyCode.Return, true) || Key(KeyCode.Space, true)) StartFight();
                OrbitIdleCamera();
                return;
            }
            if (player == null || rival == null) return;

            touch.Tick(player, player.IsKO || rival.IsKO);
            if (Key(KeyCode.C, true) || touch.Pressed("Menu"))
            {
                selecting = true;
                if (arenaPick != homeArena) GoToArena(homeArena);
                return;
            }
            if (Key(KeyCode.R, true) || touch.Pressed("Rematch")) Restart();
            if (Key(KeyCode.M, true)) player.FillSpecial(); // testing: M fills your special meter

            Vector3? pickupAt = null;
            foreach (var p in pickups)
            {
                if (p.Landed) { pickupAt = p.transform.position; break; }
            }

            var keys = cpuVsCpu ? playerCpu.Decide(player, pickupAt) : ReadKeys();
            player.Tick(keys);
            if (!player.IsKO) rival.Tick(cpu.Decide(rival, pickupAt));
            else rival.Tick(GorillaCommand.None);
            bool nearHammer = PickupNear(player) != null;
            CheckPickup(keys.pickUp);
            stage.Tick(player, rival, keys.pickUp && !nearHammer, Popup);

            if ((player.IsKO || rival.IsKO) && Time.time > bannerUntil && banner != "K.O.!")
            {
                banner = "K.O.!";
                bannerUntil = Time.time + 999f;
            }
            if ((player.IsKO || rival.IsKO) && !matchReported)
                ReportMatch(player.IsKO ? MatchResult.Loss : MatchResult.Win);

            UpdateFlashes();
            UpdateCamera();
        }

        /// The camera looks at the fight from the side, and swings around as the
        /// gorillas circle each other. Hold the right mouse button and drag to look
        /// around; the mouse wheel zooms.
        private void UpdateCamera()
        {
            // Around the World: cut to planet Earth, then back.
            var runner = player.OnGlobe ? player : rival.OnGlobe ? rival : null;
            if (runner != null && globe == null) globe = GorillaGlobe.Create();
            if (globe != null) globe.gameObject.SetActive(runner != null);
            RenderSettings.fog = runner == null && arenaPick != ArenaKind.BoxingRing;
            cam.backgroundColor = runner != null ? new Color(0.005f, 0.006f, 0.02f) : stage.sky;
            if (runner != null)
            {
                onGlobe = true;
                cam.transform.position = GorillaGlobe.Home + new Vector3(0f, 1.2f, -15.5f);
                cam.transform.rotation = Quaternion.LookRotation(GorillaGlobe.Home - cam.transform.position);
                return;
            }

            if (flat) { SideCamera(); return; }

            Vector3 a = player.transform.position, b = rival.transform.position;
            // Stay with the one left behind while the other runs off, and don't follow anyone all the way down a cliff.
            if (player.IsWorldRunning) a = b - Vector3.right * 0.01f;
            if (rival.IsWorldRunning) b = a + Vector3.right * 0.01f;
            a.y = Mathf.Max(a.y, -3f); b.y = Mathf.Max(b.y, -3f);
            Vector3 mid = (a + b) * 0.5f;
            Vector3 axis = b - a; axis.y = 0f;
            if (axis.sqrMagnitude < 0.01f) axis = Vector3.right;
            // Swing around with the fighters, smoothly, on whichever side the camera is already on.
            // Hold still while the hedgehog runs circles.
            Vector3 side = Vector3.Cross(Vector3.up, axis.normalized);
            float want = Mathf.Atan2(side.x, side.z) * Mathf.Rad2Deg;
            if (!camReady) { camYaw = want; camReady = true; }
            if (Mathf.Abs(Mathf.DeltaAngle(camYaw, want)) > 90f) want += 180f;
            bool slamming = player.IsSlamming || rival.IsSlamming || player.IsLifting || rival.IsLifting;
            if (!player.IsDashing && !rival.IsDashing && !slamming && axis.magnitude > 0.6f)
                camYaw += Mathf.Clamp(Mathf.DeltaAngle(camYaw, want) * 3f, -100f, 100f) * Time.deltaTime;

            orbitYaw += MouseOrbit();
            zoom = Mathf.Clamp(zoom - MouseScroll() * 0.1f, 0.6f, 2.2f);
            Vector3 dir = Quaternion.Euler(0f, camYaw + orbitYaw, 0f) * Vector3.forward;
            // Far enough to see the tallest fighter from head to toe; further back during slams.
            float dist = Mathf.Clamp(axis.magnitude * 1.1f + 5.4f, slamming ? 8.5f : 7f, 15f) * zoom;
            dist *= Mathf.Clamp(1.6f / Mathf.Max(0.1f, cam.aspect), 1f, 1.8f); // a narrow window needs more room
            if (slamming) mid += Vector3.up * 0.5f;
            Vector3 target = mid + dir * dist + Vector3.up * (1.1f + dist * 0.1f);
            float shake = Time.time < hitFlashUntil ? shakeSize : 0f;
            cam.transform.position = Vector3.Lerp(cam.transform.position, target, onGlobe ? 1f : 1f - Mathf.Exp(-5f * Time.deltaTime))
                                     + Random.insideUnitSphere * shake;
            cam.transform.rotation = Quaternion.LookRotation(mid + Vector3.up * 1.0f - cam.transform.position);
            onGlobe = false;
            HideNearRopes();
        }

        /// A steady camera for the flat fight. It never turns. It only glides left and right
        /// when the fight moves well off centre, and slowly backs up when the two are far apart.
        private void SideCamera()
        {
            float a = Mathf.Clamp(player.transform.position.x, -ringHalfWidth - 1f, ringHalfWidth + 1f), b = Mathf.Clamp(rival.transform.position.x, -ringHalfWidth - 1f, ringHalfWidth + 1f);
            if (player.IsWorldRunning) a = b;
            if (rival.IsWorldRunning) b = a;
            if (player.IsTravelling || rival.IsTravelling) a = b = Mathf.Clamp((player.IsTravelling ? rival : player).transform.position.x * 0.5f, -2f, 2f); // they fly out of view
            float wide = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 2f * Mathf.Max(0.3f, cam.aspect); // metres seen per metre of distance
            // On a phone the buttons cover the right side, so the fight is shown a bit to the left.
            float aside = touch.Active ? 0.1f * wide : 0f;
            wide -= aside * 2f;
            zoom = Mathf.Clamp(zoom - MouseScroll() * 0.1f, 0.6f, 2.2f);
            float wantDist = Mathf.Clamp((Mathf.Abs(a - b) + 3.4f) / wide, 8.2f, 16f) * zoom;
            float mid = (a + b) * 0.5f, loose = 0.5f;
            if (!camReady) { camReady = true; camX = mid; camDist = wantDist; onGlobe = true; }
            float wantX = Mathf.Abs(mid - camX) > loose ? mid - Mathf.Sign(mid - camX) * loose : camX;
            // Both have to stay in view.
            float room = Mathf.Max(0f, wantDist * wide * 0.5f - 1.3f);
            wantX = Mathf.Clamp(wantX, Mathf.Max(a, b) - room, Mathf.Max(Mathf.Min(a, b) + room, Mathf.Max(a, b) - room));
            camX = Mathf.Lerp(camX, wantX, 1f - Mathf.Exp(-3.5f * Time.deltaTime));
            camDist = Mathf.Lerp(camDist, wantDist, 1f - Mathf.Exp((wantDist > camDist ? -3f : -0.8f) * Time.deltaTime));
            float shake = Time.time < hitFlashUntil ? shakeSize * 0.3f : 0f;
            cam.transform.position = new Vector3(camX + aside * camDist, 1.75f + camDist * 0.07f, -camDist) + (Vector3)(Random.insideUnitCircle * shake);
            cam.transform.rotation = Quaternion.Euler(4.5f, 0f, 0f);
            onGlobe = false;
            HideNearRopes();
        }

        private void PickArena(int step)
        {
            int n = GorillaStage.Names.Length;
            arenaPick = (ArenaKind)(((int)arenaPick + step + n) % n);
            BuildArena();
        }

        private void BuildArena()
        {
            if (stage != null) Destroy(stage.gameObject);
            stage = new GameObject("Arena").AddComponent<GorillaStage>();
            stage.flat = flat;
            stage.Build(arenaPick);
            cam.backgroundColor = stage.sky;
            ringHalfWidth = stage.Half;
        }

        private static float MouseOrbit()
        {
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            return m != null && m.rightButton.isPressed ? m.delta.ReadValue().x * 0.25f : 0f;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return UnityEngine.Input.GetMouseButton(1) ? UnityEngine.Input.GetAxis("Mouse X") * 4f : 0f;
#else
            return 0f;
#endif
        }

        private static float MouseScroll()
        {
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            return m != null ? m.scroll.ReadValue().y / 120f : 0f;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return UnityEngine.Input.mouseScrollDelta.y;
#else
            return 0f;
#endif
        }

        private void Restart()
        {
            if (arenaPick != homeArena) GoToArena(homeArena);
            player.ResetFighter(PlayerStart);
            rival.ResetFighter(RivalStart);
            orbitYaw = 0f;
            camReady = false;
            ClearPickups();
            StartRound();
        }

        /// W/A/S/D move the way the camera looks: D is right on screen, W is into the screen.
        private GorillaCommand ReadKeys()
        {
            var c = GorillaCommand.None;
            float h = 0f, v = 0f;
            if (Key(KeyCode.A, false) || Key(KeyCode.LeftArrow, false)) h -= 1f;
            if (Key(KeyCode.D, false) || Key(KeyCode.RightArrow, false)) h += 1f;
            if (Key(KeyCode.W, false) || Key(KeyCode.UpArrow, false)) v += 1f;
            if (Key(KeyCode.S, false) || Key(KeyCode.DownArrow, false)) v -= 1f;
            Vector3 right = cam.transform.right; right.y = 0f; right.Normalize();
            Vector3 fwd = cam.transform.forward; fwd.y = 0f; fwd.Normalize();
            if (touch.Active) { h += touch.Stick.x; v += touch.Stick.y; }
            c.worldMove = Vector3.ClampMagnitude(right * h + fwd * v, 1f);
            c.swing = Key(KeyCode.J, true) || touch.Pressed("Punch");
            c.heavy = Key(KeyCode.U, true) || touch.Pressed("Power");
            c.hammer = Key(KeyCode.H, true) || touch.Pressed("Hammer");
            c.low = Key(KeyCode.F, false) || (flat && v < -0.6f);
            c.kick = Key(KeyCode.K, true) || touch.Pressed("Kick");
            c.flipKick = Key(KeyCode.I, true);
            c.slam = Key(KeyCode.Space, true) || touch.Pressed("Jump") || (flat && (Key(KeyCode.W, true) || Key(KeyCode.UpArrow, true)));
            if (flat) c.worldMove = Vector3.right * Mathf.Clamp(Mathf.Abs(h) < 0.3f ? 0f : Mathf.Sign(h), -1f, 1f);
            c.taunt = Key(KeyCode.T, true);
            c.lunge = Key(KeyCode.L, true);
            c.grab = Key(KeyCode.O, true) || touch.Pressed("Grab");
            c.pickUp = Key(KeyCode.E, true) || touch.Pressed("Item");
            c.block = Key(KeyCode.LeftShift, false) || Key(KeyCode.B, false) || touch.Held("Block");
            c.signature = Key(KeyCode.Q, true) || touch.Pressed("Signature");
            c.ultimate = Key(KeyCode.G, true) || touch.Pressed("Ultimate");
            if (Key(KeyCode.Alpha1, true) || Key(KeyCode.Keypad1, true) || touch.Pressed("Special0")) c.special = 0;
            if (Key(KeyCode.Alpha2, true) || Key(KeyCode.Keypad2, true) || touch.Pressed("Special1")) c.special = 1;
            return c;
        }

        private static bool Key(KeyCode key, bool down)
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k == null) return false;
            var control = key switch
            {
                KeyCode.A => k.aKey, KeyCode.D => k.dKey, KeyCode.W => k.wKey, KeyCode.S => k.sKey,
                KeyCode.J => k.jKey, KeyCode.K => k.kKey, KeyCode.L => k.lKey, KeyCode.R => k.rKey, KeyCode.E => k.eKey, KeyCode.Q => k.qKey, KeyCode.M => k.mKey, KeyCode.I => k.iKey, KeyCode.O => k.oKey, KeyCode.T => k.tKey, KeyCode.B => k.bKey, KeyCode.U => k.uKey, KeyCode.G => k.gKey, KeyCode.H => k.hKey, KeyCode.F => k.fKey, KeyCode.LeftShift => k.leftShiftKey, KeyCode.C => k.cKey, KeyCode.Return => k.enterKey,
                KeyCode.Keypad1 => k.numpad1Key, KeyCode.Keypad2 => k.numpad2Key,
                KeyCode.Space => k.spaceKey, KeyCode.Alpha1 => k.digit1Key, KeyCode.Alpha2 => k.digit2Key,
                KeyCode.LeftArrow => k.leftArrowKey, KeyCode.RightArrow => k.rightArrowKey,
                KeyCode.UpArrow => k.upArrowKey, KeyCode.DownArrow => k.downArrowKey,
                _ => null,
            };
            return control != null && (down ? control.wasPressedThisFrame : control.isPressed);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return down ? UnityEngine.Input.GetKeyDown(key) : UnityEngine.Input.GetKey(key);
#else
            return false;
#endif
        }

        /// Slowly circles the empty ring behind the select screen.
        private void OrbitIdleCamera()
        {
            float a = Time.time * 10f * Mathf.Deg2Rad;
            cam.transform.position = new Vector3(Mathf.Sin(a) * 11f, 4.5f, -Mathf.Cos(a) * 11f);
            cam.transform.rotation = Quaternion.LookRotation(Vector3.up * 1f - cam.transform.position);
        }

        /// Choose Your Fighter: pick yourself and the CPU rival, then FIGHT.
        private void SelectScreen(float s)
        {
            float w = Screen.width, h = Screen.height;
            var title = new GUIStyle(GUI.skin.label) { fontSize = (int)(40 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            title.normal.textColor = new Color(1f, 0.85f, 0.2f);
            var label = new GUIStyle(GUI.skin.label) { fontSize = (int)(18 * s), alignment = TextAnchor.MiddleCenter, wordWrap = true };
            var head = new GUIStyle(label) { fontSize = (int)(22 * s), fontStyle = FontStyle.Bold };
            var button = new GUIStyle(GUI.skin.button) { fontSize = (int)(20 * s), fontStyle = FontStyle.Bold, wordWrap = true };

            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(0, h * 0.05f, w, 60 * s), "CHOOSE YOUR FIGHTER", title);

            float colW = Mathf.Min(420 * s, w * 0.42f);
            // Fighter buttons sit two to a row, and each part goes below the one before,
            // so the stats line never hides behind the ARENA row however many fighters there are.
            int perRow = roster.Length > 3 ? 2 : 1;
            float gap = 6 * s, btnW = (colW - gap * (perRow - 1)) / perRow, btnH = 50 * s;
            float infoBottom = 0f;
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? w * 0.27f - colW / 2f : w * 0.73f - colW / 2f;
                float y = h * 0.17f;
                GUI.Label(new Rect(x, y, colW, 34 * s), side == 0 ? (touch.Active ? "YOU" : "YOU  (A / D)") : touch.Active ? "RIVAL CPU" : "RIVAL CPU  (W / S)", head);
                y += 38 * s;
                for (int i = 0; i < roster.Length; i++)
                {
                    bool picked = (side == 0 ? playerPick : rivalPick) == i;
                    GUI.backgroundColor = picked ? new Color(1f, 0.8f, 0.2f) : Color.gray;
                    var r = new Rect(x + (i % perRow) * (btnW + gap), y + (i / perRow) * (btnH + gap), btnW, btnH);
                    if (GUI.Button(r, (picked ? "► " : "") + roster[i].displayName, button))
                    {
                        if (side == 0) playerPick = i; else rivalPick = i;
                    }
                    GUI.backgroundColor = Color.white;
                }
                y += ((roster.Length + perRow - 1) / perRow) * (btnH + gap) + 2 * s;
                var def = roster[side == 0 ? playerPick : rivalPick];
                float bh = label.CalcHeight(new GUIContent(def.blurb), colW);
                GUI.Label(new Rect(x, y, colW, bh), def.blurb, label);
                y += bh + 2 * s;
                var stats = new GUIStyle(label) { fontStyle = FontStyle.Bold };
                stats.normal.textColor = new Color(1f, 0.9f, 0.55f);
                string line = $"Health {def.maxHealth:0}   Power {def.power:0.0}   Speed {def.walkSpeed:0.0}   {def.weapons}";
                float sh = stats.CalcHeight(new GUIContent(line), colW);
                GUI.Label(new Rect(x, y, colW, sh), line, stats);
                infoBottom = Mathf.Max(infoBottom, y + sh);
            }

            // Arena: pick where you fight. The one you pick shows behind this screen.
            float ay = Mathf.Max(h * 0.64f, infoBottom + 44 * s), aw = Mathf.Min(190 * s, w * 0.18f);
            GUI.Label(new Rect(0, ay - 32 * s, w, 30 * s), touch.Active ? "ARENA" : "ARENA  (Q / E)", head);
            for (int i = 0; i < GorillaStage.Names.Length; i++)
            {
                bool picked = (int)arenaPick == i;
                GUI.backgroundColor = picked ? new Color(1f, 0.8f, 0.2f) : Color.gray;
                if (GUI.Button(new Rect(w / 2f + (i - GorillaStage.Names.Length / 2f) * (aw + 6 * s), ay, aw, 44 * s), GorillaStage.Names[i], new GUIStyle(button) { fontSize = (int)(16 * s) }) && !picked)
                    PickArena(i - (int)arenaPick);
            }
            GUI.Label(new Rect(0, ay + 46 * s, w, 28 * s), GorillaStage.Blurbs[(int)arenaPick], label);

            GUI.backgroundColor = new Color(0.9f, 0.2f, 0.15f);
            float fy = Mathf.Min(Mathf.Max(h * 0.8f, ay + 80 * s), h - 68 * s);
            if (GUI.Button(new Rect(w / 2f - 130 * s, fy, 260 * s, 64 * s), touch.Active ? "FIGHT!" : "FIGHT!  (Enter)", new GUIStyle(button) { fontSize = (int)(28 * s) }))
                StartFight();
            GUI.backgroundColor = Color.white;
        }

        private void OnGUI()
        {
            DrawGui();
            if (Time.time >= whiteUntil || selecting) return;
            // A white flash while one arena is swapped for another.
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01((whiteUntil - Time.time) / 0.35f));
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private void DrawGui()
        {
            float w = Screen.width, s = touch.Active ? Screen.height / 720f : Mathf.Max(1f, Screen.height / 720f);
            if (touch.Active && Screen.height > Screen.width)
            {
                // Standing up, a phone is too narrow for a fight.
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(0, 0, w, Screen.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(0, 0, w, Screen.height), "Turn your phone\nsideways to play", new GUIStyle(GUI.skin.label) { fontSize = (int)(w * 0.08f), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
                return;
            }
            if (selecting)
            {
                SelectScreen(s);
                return;
            }
            if (player == null || rival == null) return;
            if (touch.Active) s *= 1.35f; // phones are small: bigger words
            var big = new GUIStyle(GUI.skin.label) { fontSize = (int)(22 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            var small = new GUIStyle(GUI.skin.label) { fontSize = (int)(15 * s) };

            Bar(new Rect(20 * s, 20 * s, w * 0.4f, 26 * s), player.Health / player.moves.maxHealth, false);
            Bar(new Rect(w - 20 * s - w * 0.4f, 20 * s, w * 0.4f, 26 * s), rival.Health / rival.moves.maxHealth, true);
            GUI.Label(new Rect(20 * s, 48 * s, 300 * s, 30 * s), "YOU  " + player.displayName, small);
            var right = new GUIStyle(small) { alignment = TextAnchor.UpperRight };
            GUI.Label(new Rect(w - 320 * s, 48 * s, 300 * s, 30 * s), rival.displayName + "  CPU", right);

            // Guard: shown in blue above the special meter once it has been worn down.
            GuardBar(new Rect(20 * s, 68 * s, w * 0.25f, 6 * s), player, false);
            GuardBar(new Rect(w - 20 * s - w * 0.25f, 68 * s, w * 0.25f, 6 * s), rival, true);
            // Special meters under the names.
            Meter(new Rect(20 * s, 76 * s, w * 0.25f, 14 * s), player, false);
            Meter(new Rect(w - 20 * s - w * 0.25f, 76 * s, w * 0.25f, 14 * s), rival, true);
            BoostMeter(new Rect(20 * s + w * 0.25f + 8 * s, 76 * s, w * 0.12f, 14 * s), player, false, small, s);
            BoostMeter(new Rect(w - 28 * s - w * 0.37f, 76 * s, w * 0.12f, 14 * s), rival, true, small, s);
            var gold = new GUIStyle(small) { fontStyle = FontStyle.Bold };
            gold.normal.textColor = new Color(1f, 0.85f, 0.2f);
            string specials = string.Join("   ", player.specials.Select((a, i) => a == null ? "" : $"{i + 1} {a.displayName}"));
            GUI.Label(new Rect(20 * s, 92 * s, w * 0.5f, 26 * s),
                player.SpecialReady ? $"SPECIAL READY!  {specials}" : $"Special: {specials}", player.SpecialReady ? gold : small);
            string status = (player.HasWeapon || player.weapon == null ? "" : PickupNear(player) != null ? (touch.Active ? "Tap ITEM to pick up the hammer!   " : "Press E to pick up the hammer!   ") : "No hammer! Walk over to it.   ") + (player.BuffText != null ? player.BuffText + " active" : "");
            GUI.Label(new Rect(20 * s, 114 * s, w * 0.6f, 26 * s), status, gold);

            var session = GameSession.Instance;
            if (session != null && session.Ready)
                GUI.Label(new Rect(w - 320 * s, 92 * s, 300 * s, 26 * s), $"Points: {session.Profile.fightPoints}", new GUIStyle(right) { fontStyle = FontStyle.Bold });

            string lunge = player.LungeReadyIn > 0f ? $"({player.LungeReadyIn:0.0}s)" : "";
            if (touch.Active) touch.Draw();
            else GUI.Label(new Rect(20 * s, Screen.height - 56 * s, w - 40 * s, 54 * s),
                (flat ? "A/D move  W or Space jump (jump over them!)  hold S low  " : "WASD move  hold F low  Space jump  ") + $"J punch  U power punch  K kick  H hammer  O grab  Shift block  L charge {lunge}  I flip kick  E pick up  Q/G/1/2 specials  T taunt  R restart  C change fighters", small);

            if (player.IsHolding || player.CanEscape)
            {
                var hold = new GUIStyle(big) { fontSize = (int)(28 * s) };
                hold.normal.textColor = player.IsHolding ? new Color(0.5f, 1f, 0.5f) : new Color(1f, 0.4f, 0.3f);
                if (touch.Active) GUI.Label(new Rect(0, Screen.height * 0.28f, w, 50 * s), player.CanEscape ? "TAP PUNCH FAST TO BREAK FREE!" : "PICK A THROW!  (JOYSTICK + THROW = FLING)", hold);
                else GUI.Label(new Rect(0, Screen.height - 110 * s, w, 50 * s), player.CanEscape ? "MASH J TO BREAK FREE!"
                    : "O = THROW     " + (flat ? "A or D" : "WASD") + " + O = FLING     J = GROUND PUNCHES" + (player.CanChokeSlam ? "     U = CHOKE SLAM" : ""), hold);
            }
            else if (!touch.Active && player.SpecialReady && !player.IsKO && Mathf.Repeat(Time.time * 2f, 1f) < 0.75f)
            {
                string one = player.specials.Length > 0 && player.specials[0] != null ? player.specials[0].displayName : "";
                string two = player.specials.Length > 1 && player.specials[1] != null ? player.specials[1].displayName : "";
                var prompt = new GUIStyle(big) { fontSize = (int)(30 * s) };
                prompt.normal.textColor = new Color(1f, 0.8f, 0.15f);
                GUI.Label(new Rect(0, Screen.height - 110 * s, w, 50 * s), $"SPECIAL READY!   G = {GorillaFighter.SignatureName(player.ultimate).ToUpper()}     Q = {GorillaFighter.SignatureName(player.signature).ToUpper()}     1 = {one}     2 = {two}", prompt);
            }

            if (Time.time < popupUntil && !string.IsNullOrEmpty(popup))
                GUI.Label(new Rect(0, Screen.height * 0.2f, w, 40 * s), popup, new GUIStyle(big) { normal = { textColor = new Color(1f, 0.85f, 0.2f) } });

            if (Time.time < bannerUntil)
                GUI.Label(new Rect(0, Screen.height * (touch.Active ? 0.19f : 0.3f), w, 80 * s), banner == "K.O.!" ? (player.IsKO ? "K.O.!" : "YOU WIN!") + (touch.Active ? "" : "  Press R") : banner,
                    new GUIStyle(big) { fontSize = (int)(54 * s) });

            if ((player.IsKO || rival.IsKO) && session != null && session.Ready) Shop(session, s);
        }

        /// After a fight: spend points on new specials and pick which two to bring.
        private void Shop(GameSession session, float s)
        {
            var list = session.Catalog.Where(a => a.UsableBy(player.fighterId) && PlayerDef.abilities.Contains(a.id)).ToList();
            if (touch.Active) s *= 1.25f; // rows big enough for a finger
            float rowH = 30 * s, width = 520 * s;
            var box = new Rect((Screen.width - width) / 2f, Screen.height * (touch.Active ? 0.36f : 0.42f), width, rowH * (list.Count + 2));
            GUI.Box(box, "");
            var label = new GUIStyle(GUI.skin.label) { fontSize = (int)(15 * s) };
            var button = new GUIStyle(GUI.skin.button) { fontSize = (int)(14 * s) };
            GUI.Label(new Rect(box.x + 10 * s, box.y + 4 * s, width, rowH),
                $"SPECIALS SHOP   Points: {session.Profile.fightPoints}   (bring 2{(touch.Active ? "" : ", then press R, or C to change fighters")})", new GUIStyle(label) { fontStyle = FontStyle.Bold });
            GUI.enabled = !session.Busy;
            for (int i = 0; i < list.Count; i++)
            {
                var a = list[i];
                float y = box.y + rowH * (i + 1) + 4 * s;
                bool owned = session.Profile.ownedAbilities.Contains(a.id);
                bool equipped = session.Profile.equippedAbilities.Contains(a.id);
                GUI.Label(new Rect(box.x + 10 * s, y, width - 140 * s, rowH), $"{a.name}: {a.description}", label);
                var r = new Rect(box.xMax - 125 * s, y, 115 * s, rowH - 4 * s);
                if (!owned)
                {
                    if (GUI.Button(r, $"Buy {a.cost}", button)) _ = session.Buy(a.id);
                }
                else if (GUI.Button(r, equipped ? "Equipped ✓" : "Equip", button)) _ = session.ToggleEquip(a.id);
            }
            GUI.enabled = true;
            GUI.Label(new Rect(box.x + 10 * s, box.yMax - rowH, width, rowH), session.Status, label);
        }

        /// Rage for the gorilla, hits in a row for the hedgehog.
        private static void BoostMeter(Rect r, GorillaFighter f, bool fromRight, GUIStyle small, float s)
        {
            bool on = f.tough ? f.IsRaging : f.IsSpeedy;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = f.tough ? new Color(0.9f, 0.15f, 0.05f) : new Color(0.15f, 0.75f, 0.35f);
            float fw = (r.width - 4) * Mathf.Clamp01(f.BoostBar);
            GUI.DrawTexture(new Rect(fromRight ? r.xMax - 2 - fw : r.x + 2, r.y + 2, fw, r.height - 4), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(r.x, r.y - 3 * s, r.width, r.height + 6 * s), f.tough ? (on ? "RAGE!" : "RAGE") : on ? "SPEED!" : "HITS " + f.Streak,
                new GUIStyle(small) { fontSize = (int)(11 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
        }

        private static void GuardBar(Rect r, GorillaFighter f, bool fromRight)
        {
            if (f.Guard > 99f) return;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = f.GuardBroken ? new Color(0.9f, 0.2f, 0.15f) : new Color(0.35f, 0.65f, 1f);
            float fw = r.width * f.Guard / 100f;
            GUI.DrawTexture(new Rect(fromRight ? r.xMax - fw : r.x, r.y, fw, r.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private static void Meter(Rect r, GorillaFighter f, bool fromRight)
        {
            float t = f.Special / Mathf.Max(1f, f.moves.specialMax);
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            bool flash = f.SpecialReady && Mathf.Repeat(Time.time * 3f, 1f) < 0.5f;
            GUI.color = flash ? Color.white : new Color(1f, 0.75f, 0.1f);
            float fw = (r.width - 4) * Mathf.Clamp01(t);
            GUI.DrawTexture(new Rect(fromRight ? r.xMax - 2 - fw : r.x + 2, r.y + 2, fw, r.height - 4), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private static void Bar(Rect r, float t, bool fromRight)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.Lerp(new Color(0.9f, 0.15f, 0.1f), new Color(0.2f, 0.85f, 0.25f), t);
            float fw = (r.width - 4) * Mathf.Clamp01(t);
            GUI.DrawTexture(new Rect(fromRight ? r.xMax - 2 - fw : r.x + 2, r.y + 2, fw, r.height - 4), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }
}
