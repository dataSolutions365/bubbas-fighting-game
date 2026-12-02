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
            [Tooltip("Its own special on Q.")]
            public GorillaFighter.Signature signature = GorillaFighter.Signature.SkyPound;
            [TextArea] public string blurb = "";
        }

        [Tooltip("The fighters you can pick. Add more here as characters are ready.")]
        public FighterDef[] roster =
        {
            new FighterDef { displayName = "Armored Gorilla", folder = "ArmoredGorilla", fighterId = "gorilla", height = 2.5f, legLength = 1.18f,
                             maxHealth = 130f, walkSpeed = 1.15f, hasHammer = true, signature = GorillaFighter.Signature.SkyPound,
                             blurb = "The boss. Huge, tough and carries a war hammer. Slower, but every hit hurts." },
            new FighterDef { displayName = "Hedgehog", folder = "Hedgehog", fighterId = "hedgehog", height = 1.7f, legLength = 1f,
                             maxHealth = 100f, walkSpeed = 1.6f, hasHammer = false, signature = GorillaFighter.Signature.DizzyDash,
                             blurb = "Small and quick. Fights with boxing gloves and kicks, and jumps and flips over bigger fighters." },
        };
        [Tooltip("Damage, reach and speed of every move, shared by all fighters. Changes apply when a fight starts.")]
        public GorillaMoveSet moves = new GorillaMoveSet();
        [Tooltip("Extra turn for the models, in degrees. The game already turns them to face their feet forward; use 180 if they still face the wrong way.")]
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

        [Tooltip("Specials the CPU uses.")]
        public string[] rivalSpecials = { "roar", "pounce" };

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
        private float orbitYaw;
        private float zoom = 1f;
        // Each gorilla's body material, so a hit can make it flash.
        private readonly System.Collections.Generic.Dictionary<GorillaFighter, Material> flashMats = new System.Collections.Generic.Dictionary<GorillaFighter, Material>();
        private readonly System.Collections.Generic.Dictionary<GorillaFighter, float> flashUntil = new System.Collections.Generic.Dictionary<GorillaFighter, float>();
        private readonly System.Collections.Generic.Dictionary<GorillaFighter, bool> flashBlocked = new System.Collections.Generic.Dictionary<GorillaFighter, bool>();

        /// White flash on a clean hit, blue on a blocked one, gold glow while the special is ready.
        private void UpdateFlashes()
        {
            foreach (var kv in flashMats)
            {
                var f = kv.Key;
                if (kv.Value == null || !kv.Value.HasProperty("_EmissionColor")) continue;
                Color c = Color.black;
                if (flashUntil.TryGetValue(f, out var until) && Time.time < until)
                    c = flashBlocked.TryGetValue(f, out var b) && b ? new Color(0.2f, 0.4f, 1f) : new Color(1f, 1f, 1f) * 0.9f;
                else if (f.SpecialReady)
                    c = new Color(1f, 0.7f, 0.1f) * (0.25f + 0.2f * Mathf.Sin(Time.time * 8f));
                kv.Value.SetColor("_EmissionColor", c);
            }
        }

        /// An expanding gold ring on the floor for specials like Roar.
        private void Shockwave(Vector3 at)
        {
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Shockwave";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.position = new Vector3(at.x, 0.05f, at.z);
            var r = ring.GetComponent<Renderer>();
            r.material.color = new Color(1f, 0.8f, 0.2f);
            StartCoroutine(GrowRing(ring.transform, r.material));
        }

        private System.Collections.IEnumerator GrowRing(Transform ring, Material m)
        {
            for (float t = 0f; t < 0.45f; t += Time.deltaTime)
            {
                float k = t / 0.45f;
                ring.localScale = new Vector3(0.5f + 7f * k, 0.02f, 0.5f + 7f * k);
                m.color = Color.Lerp(new Color(1f, 0.85f, 0.3f), new Color(0.6f, 0.3f, 0f), k);
                yield return null;
            }
            Destroy(ring.gameObject);
        }

        private void Awake()
        {
            if (GameSession.Instance == null) new GameObject("GameSession").AddComponent<GameSession>();
            abilityLibrary = AbilityLibrary.CreateDefaults();
            BuildStage();
            selecting = true; // the Choose Your Fighter screen comes first
        }

        /// Builds both fighters from the picks on the select screen and starts the fight.
        private void StartFight()
        {
            selecting = false;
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
            foreach (var f in new[] { player, rival })
            {
                f.GotHit += (victim, dmg, blocked) =>
                {
                    hitFlashUntil = Time.time + (blocked ? 0.06f : 0.15f);
                    shakeSize = blocked ? 0.03f : Mathf.Clamp(dmg * 0.012f, 0.05f, 0.25f);
                    flashUntil[victim] = Time.time + 0.1f;
                    flashBlocked[victim] = blocked;
                };
                f.WeaponDropped += OnWeaponDropped;
                f.Pounded += who => { Shockwave(who.transform.position); hitFlashUntil = Time.time + 0.4f; shakeSize = 0.35f; };
                f.GotBackHit += victim => Popup(victim == player ? "HIT FROM BEHIND!" : "BACK HIT! x1.5");
                f.UsedSpecial += (who, name) =>
                {
                    Popup((who == player ? "YOU: " : "RIVAL: ") + name.ToUpper() + "!");
                    Shockwave(who.transform.position);
                    hitFlashUntil = Time.time + 0.3f;
                    shakeSize = 0.2f;
                };
            }
            rival.specials = rivalSpecials.Select(id => abilityLibrary.Find(id)).ToArray();
            StartRound();
        }

        /// Equips the player's specials from their profile and opens a match record.
        private async void StartRound()
        {
            banner = "FIGHT!";
            bannerUntil = Time.time + 1.5f;
            matchReported = false;
            matchId = null;
            player.specials = new[] { abilityLibrary.Find("roar"), abilityLibrary.Find("pounce") };

            var session = GameSession.Instance;
            while (session != null && !session.Ready) await System.Threading.Tasks.Task.Yield();
            if (session == null || this == null) return;
            if (session.Profile.selectedFighter != player.fighterId) await session.SelectFighter(player.fighterId);
            var equipped = session.Profile.equippedAbilities.Select(id => abilityLibrary.Find(id)).Where(a => a != null).ToArray();
            if (equipped.Length > 0) player.specials = equipped;
            matchId = await session.StartMatch(player.fighterId, rival.fighterId);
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
            pickup.Launch(who.transform.position + Vector3.up * 1.2f, -who.ToOpponent + Random.insideUnitSphere * 0.5f);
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
            yaw.localRotation = Quaternion.Euler(0f, FaceForwardYaw(model, clips) + modelYaw, 0f);

            // Same size for every model: scale to gorillaHeight and stand on the floor.
            // Only the gorilla body: the hammer keeps its own materials and is not counted in the height.
            var renderers = model.GetComponentsInChildren<SkinnedMeshRenderer>()
                .Where(r => !r.name.Contains("Hammer")).ToArray<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            float scale = def.height / Mathf.Max(0.01f, bounds.size.y);
            model.transform.localScale *= scale;
            model.transform.localPosition = new Vector3(0f, -(bounds.min.y - root.transform.position.y) * scale, 0f);

            // Longer legs: stretch the thighs, and lift the body so the feet stay on the floor.
            if (Mathf.Abs(def.legLength - 1f) > 0.01f)
            {
                var hips = FindDeep(model.transform, "Hips");
                var foot = FindDeep(model.transform, "LeftFoot");
                var thighs = new[] { FindDeep(model.transform, "LeftUpLeg"), FindDeep(model.transform, "RightUpLeg") }.Where(t => t != null).ToArray();
                if (hips != null && foot != null && thighs.Length == 2)
                {
                    float legLen = hips.position.y - foot.position.y;
                    model.transform.localPosition += Vector3.up * legLen * (def.legLength - 1f);
                    var legs = model.AddComponent<GorillaLegs>();
                    legs.thighs = thighs;
                    legs.stretch = def.legLength;
                }
            }

            var bodyMat = ApplyMaterial(folder, renderers, tint);
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;

            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.applyRootMotion = false;
            var anim = root.AddComponent<GorillaAnimator>();
            anim.Init(animator, clips);

            var f = root.AddComponent<GorillaFighter>();
            f.moves = MovesFor(def);
            f.arenaHalfWidth = ringHalfWidth;
            flashMats[f] = bodyMat;
            f.weapon = model.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name.Contains("Hammer"));
            f.anim = anim;
            f.body = body;
            f.displayName = def.displayName;
            f.fighterId = def.fighterId;
            f.signature = def.signature;
            f.scale = scale;
            f.ResetFighter(start);
            return f;
        }

        /// Degrees to turn the model so its toes point along +Z (the gorilla faces where its feet point).
        private static float FaceForwardYaw(GameObject model, AnimationClip[] clips)
        {
            var idle = clips.FirstOrDefault(c => c.name.EndsWith("Idle"));
            if (idle != null) idle.SampleAnimation(model, 0f);
            Vector3 fwd = Vector3.zero;
            foreach (var side in new[] { "Left", "Right" })
            {
                var foot = FindDeep(model.transform, side + "Foot");
                var toe = FindDeep(model.transform, side + "ToeBase");
                if (foot != null && toe != null) fwd += toe.position - foot.position;
            }
            fwd = model.transform.InverseTransformDirection(fwd);
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-6f) return 0f;
            return -Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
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
            if (!def.hasHammer)
            {
                // Fights with fists and feet: full damage, and moves the model has instead of the hammer ones.
                m.unarmedDamage = 1f;
                m.walkLoopDistance = 1.38f; // the hedgehog's legs cover more ground per step for its size
                m.runClip = "GorillaRun";
                m.runLoopDistance = 1.51f;
                m.runSpeed = 2.1f; // speedy: legs spin fast and it covers ground about twice as fast as the gorilla
                m.runWhenFartherThan = 2.5f;
                // Speedy: fast punches and kicks that chain into each other.
                m.punch.speed *= 1.7f; m.swipe.speed *= 1.6f;
                m.kick1.speed *= 1.35f; m.kick2.speed *= 1.35f; m.kick3.speed *= 1.3f;
                m.comboWindow = 0.6f;
                m.lunge.clip = "JumpAttack";
                m.lunge.speed = 2.0f;
                m.lunge.travel = 1.6f;
                m.lunge.hitAt = 0.5f;
                m.getUp.clip = "HitBody"; // played backward: getting up off the floor
                m.getUp.speed = -1.4f;
            }
            return m;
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
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.25f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.25f);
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
            cam.backgroundColor = new Color(0.16f, 0.18f, 0.24f);

            if (RenderSettings.sun == null)
            {
                var sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.intensity = 1.2f;
                sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.5f);

            // A square ring you can walk all the way around, with ropes on every side.
            float half = ringHalfWidth;
            float edge = half + 0.4f;
            Block("Ground", new Vector3(0f, -0.6f, 0f), new Vector3(60f, 0.2f, 60f), new Color(0.12f, 0.13f, 0.16f));
            Block("Ring floor", new Vector3(0f, -0.25f, 0f), new Vector3(edge * 2f + 1f, 0.5f, edge * 2f + 1f), new Color(0.42f, 0.33f, 0.24f));
            Block("Ring mat", new Vector3(0f, 0.005f, 0f), new Vector3(half * 2f, 0.01f, half * 2f), new Color(0.32f, 0.36f, 0.5f));
            var postColor = new Color(0.75f, 0.75f, 0.78f);
            var ropeColor = new Color(0.85f, 0.1f, 0.1f);
            for (int i = -1; i <= 1; i += 2)
            for (int j = -1; j <= 1; j += 2)
                Block("Post", new Vector3(edge * i, 0.8f, edge * j), new Vector3(0.3f, 2.1f, 0.3f), postColor);
            for (int h = 0; h < 3; h++)
            {
                float y = 0.6f + h * 0.5f;
                Block("Rope", new Vector3(0f, y, edge), new Vector3(edge * 2f, 0.06f, 0.06f), ropeColor);
                Block("Rope", new Vector3(0f, y, -edge), new Vector3(edge * 2f, 0.06f, 0.06f), ropeColor);
                Block("Rope", new Vector3(edge, y, 0f), new Vector3(0.06f, 0.06f, edge * 2f), ropeColor);
                Block("Rope", new Vector3(-edge, y, 0f), new Vector3(0.06f, 0.06f, edge * 2f), ropeColor);
            }
        }

        private static void Block(string name, Vector3 pos, Vector3 size, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = size;
            Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().material.color = color;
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
                if (Key(KeyCode.Return, true) || Key(KeyCode.Space, true)) StartFight();
                OrbitIdleCamera();
                return;
            }
            if (player == null || rival == null) return;

            if (Key(KeyCode.C, true)) { selecting = true; return; }
            if (Key(KeyCode.R, true)) Restart();
            if (Key(KeyCode.M, true)) player.FillSpecial(); // testing: M fills your special meter

            Vector3? pickupAt = null;
            foreach (var p in pickups)
            {
                if (p.Landed) { pickupAt = p.transform.position; break; }
            }

            var keys = ReadKeys();
            player.Tick(keys);
            if (!player.IsKO) rival.Tick(cpu.Decide(rival, pickupAt));
            else rival.Tick(GorillaCommand.None);
            CheckPickup(keys.pickUp);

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
            Vector3 a = player.transform.position, b = rival.transform.position;
            Vector3 mid = (a + b) * 0.5f;
            Vector3 axis = b - a; axis.y = 0f;
            if (axis.sqrMagnitude < 0.01f) axis = Vector3.right;
            Vector3 side = Vector3.Cross(Vector3.up, axis.normalized);
            // Stay on whichever side the camera is already on, so it doesn't flip when they pass each other.
            Vector3 camFlat = cam.transform.position - mid; camFlat.y = 0f;
            if (Vector3.Dot(side, Quaternion.Euler(0f, -orbitYaw, 0f) * camFlat) < 0f) side = -side;

            orbitYaw += MouseOrbit();
            zoom = Mathf.Clamp(zoom - MouseScroll() * 0.1f, 0.6f, 1.6f);
            Vector3 dir = Quaternion.Euler(0f, orbitYaw, 0f) * side;
            float dist = Mathf.Clamp(axis.magnitude * 1.1f + 4.5f, 6f, 13f) * zoom;
            Vector3 target = mid + dir * dist + Vector3.up * (1.8f + dist * 0.12f);
            float shake = Time.time < hitFlashUntil ? shakeSize : 0f;
            cam.transform.position = Vector3.Lerp(cam.transform.position, target, 1f - Mathf.Exp(-5f * Time.deltaTime))
                                     + Random.insideUnitSphere * shake;
            cam.transform.rotation = Quaternion.LookRotation(mid + Vector3.up * 1.0f - cam.transform.position);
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
            player.ResetFighter(PlayerStart);
            rival.ResetFighter(RivalStart);
            orbitYaw = 0f;
            foreach (var p in pickups)
            {
                if (p != null) Destroy(p.gameObject);
            }
            pickups.Clear();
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
            c.worldMove = Vector3.ClampMagnitude(right * h + fwd * v, 1f);
            c.swing = Key(KeyCode.J, true);
            c.kick = Key(KeyCode.K, true);
            c.flipKick = Key(KeyCode.I, true);
            c.slam = Key(KeyCode.Space, true);
            c.taunt = Key(KeyCode.T, true);
            c.lunge = Key(KeyCode.L, true);
            c.pickUp = Key(KeyCode.E, true);
            c.block = Key(KeyCode.LeftShift, false) || Key(KeyCode.B, false);
            c.signature = Key(KeyCode.Q, true);
            if (Key(KeyCode.Alpha1, true) || Key(KeyCode.Keypad1, true)) c.special = 0;
            if (Key(KeyCode.Alpha2, true) || Key(KeyCode.Keypad2, true)) c.special = 1;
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
                KeyCode.J => k.jKey, KeyCode.K => k.kKey, KeyCode.L => k.lKey, KeyCode.R => k.rKey, KeyCode.E => k.eKey, KeyCode.Q => k.qKey, KeyCode.M => k.mKey, KeyCode.I => k.iKey, KeyCode.T => k.tKey, KeyCode.B => k.bKey, KeyCode.LeftShift => k.leftShiftKey, KeyCode.C => k.cKey, KeyCode.Return => k.enterKey,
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
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? w * 0.27f - colW / 2f : w * 0.73f - colW / 2f;
                float y = h * 0.18f;
                GUI.Label(new Rect(x, y, colW, 34 * s), side == 0 ? "YOU  (A / D)" : "RIVAL CPU  (W / S)", head);
                y += 40 * s;
                for (int i = 0; i < roster.Length; i++)
                {
                    bool picked = (side == 0 ? playerPick : rivalPick) == i;
                    GUI.backgroundColor = picked ? new Color(1f, 0.8f, 0.2f) : Color.gray;
                    if (GUI.Button(new Rect(x, y, colW, 54 * s), (picked ? "► " : "") + roster[i].displayName, button))
                    {
                        if (side == 0) playerPick = i; else rivalPick = i;
                    }
                    GUI.backgroundColor = Color.white;
                    y += 60 * s;
                }
                var def = roster[side == 0 ? playerPick : rivalPick];
                GUI.Label(new Rect(x, y + 6 * s, colW, 90 * s), def.blurb, label);
                GUI.Label(new Rect(x, y + 96 * s, colW, 30 * s),
                    $"Health {def.maxHealth:0}   Speed {def.walkSpeed:0.0}   {(def.hasHammer ? "War hammer" : "Fists and feet")}", label);
            }

            GUI.backgroundColor = new Color(0.9f, 0.2f, 0.15f);
            if (GUI.Button(new Rect(w / 2f - 130 * s, h * 0.8f, 260 * s, 64 * s), "FIGHT!  (Enter)", new GUIStyle(button) { fontSize = (int)(28 * s) }))
                StartFight();
            GUI.backgroundColor = Color.white;
        }

        private void OnGUI()
        {
            float w = Screen.width, s = Mathf.Max(1f, Screen.height / 720f);
            if (selecting)
            {
                SelectScreen(s);
                return;
            }
            if (player == null || rival == null) return;
            var big = new GUIStyle(GUI.skin.label) { fontSize = (int)(22 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            var small = new GUIStyle(GUI.skin.label) { fontSize = (int)(15 * s) };

            Bar(new Rect(20 * s, 20 * s, w * 0.4f, 26 * s), player.Health / player.moves.maxHealth, false);
            Bar(new Rect(w - 20 * s - w * 0.4f, 20 * s, w * 0.4f, 26 * s), rival.Health / rival.moves.maxHealth, true);
            GUI.Label(new Rect(20 * s, 48 * s, 300 * s, 30 * s), "YOU  " + player.displayName, small);
            var right = new GUIStyle(small) { alignment = TextAnchor.UpperRight };
            GUI.Label(new Rect(w - 320 * s, 48 * s, 300 * s, 30 * s), rival.displayName + "  CPU", right);

            // Special meters under the names.
            Meter(new Rect(20 * s, 76 * s, w * 0.25f, 14 * s), player, false);
            Meter(new Rect(w - 20 * s - w * 0.25f, 76 * s, w * 0.25f, 14 * s), rival, true);
            var gold = new GUIStyle(small) { fontStyle = FontStyle.Bold };
            gold.normal.textColor = new Color(1f, 0.85f, 0.2f);
            string specials = string.Join("   ", player.specials.Select((a, i) => a == null ? "" : $"{i + 1} {a.displayName}"));
            GUI.Label(new Rect(20 * s, 92 * s, w * 0.5f, 26 * s),
                player.SpecialReady ? $"SPECIAL READY!  {specials}" : $"Special: {specials}", player.SpecialReady ? gold : small);
            string status = (player.HasWeapon ? "" : PickupNear(player) != null ? "Press E to pick up the hammer!   " : "No hammer! Walk to it and press E.   ") + (player.BuffText != null ? player.BuffText + " active" : "");
            GUI.Label(new Rect(20 * s, 114 * s, w * 0.6f, 26 * s), status, gold);

            var session = GameSession.Instance;
            if (session != null && session.Ready)
                GUI.Label(new Rect(w - 320 * s, 92 * s, 300 * s, 26 * s), $"Points: {session.Profile.fightPoints}", new GUIStyle(right) { fontStyle = FontStyle.Bold });

            string lunge = player.LungeReadyIn > 0f ? $"({player.LungeReadyIn:0.0}s)" : "";
            GUI.Label(new Rect(20 * s, Screen.height - 34 * s, w - 40 * s, 30 * s),
                $"WASD move  J hammer (J,J)  K kick (K,K,K)  I flip kick  Space jump attack  L lunge {lunge}  Shift block  E pick up  Q signature  1/2 special  T taunt  R restart  C change fighters  Right-drag: look around", small);

            if (player.SpecialReady && !player.IsKO && Mathf.Repeat(Time.time * 2f, 1f) < 0.75f)
            {
                string one = player.specials.Length > 0 && player.specials[0] != null ? player.specials[0].displayName : "";
                string two = player.specials.Length > 1 && player.specials[1] != null ? player.specials[1].displayName : "";
                var prompt = new GUIStyle(big) { fontSize = (int)(30 * s) };
                prompt.normal.textColor = new Color(1f, 0.8f, 0.15f);
                GUI.Label(new Rect(0, Screen.height - 110 * s, w, 50 * s), $"SPECIAL READY!   Q = {GorillaFighter.SignatureName(player.signature).ToUpper()}     1 = {one}     2 = {two}", prompt);
            }

            if (Time.time < popupUntil && !string.IsNullOrEmpty(popup))
                GUI.Label(new Rect(0, Screen.height * 0.2f, w, 40 * s), popup, new GUIStyle(big) { normal = { textColor = new Color(1f, 0.85f, 0.2f) } });

            if (Time.time < bannerUntil)
                GUI.Label(new Rect(0, Screen.height * 0.3f, w, 80 * s), banner == "K.O.!" ? (player.IsKO ? "K.O.!  Press R" : "YOU WIN!  Press R") : banner,
                    new GUIStyle(big) { fontSize = (int)(54 * s) });

            if ((player.IsKO || rival.IsKO) && session != null && session.Ready) Shop(session, s);
        }

        /// After a fight: spend points on new specials and pick which two to bring.
        private void Shop(GameSession session, float s)
        {
            var list = session.Catalog.Where(a => a.UsableBy(player.fighterId)).ToList();
            float rowH = 30 * s, width = 520 * s;
            var box = new Rect((Screen.width - width) / 2f, Screen.height * 0.42f, width, rowH * (list.Count + 2));
            GUI.Box(box, "");
            var label = new GUIStyle(GUI.skin.label) { fontSize = (int)(15 * s) };
            var button = new GUIStyle(GUI.skin.button) { fontSize = (int)(14 * s) };
            GUI.Label(new Rect(box.x + 10 * s, box.y + 4 * s, width, rowH),
                $"SPECIALS SHOP   Points: {session.Profile.fightPoints}   (bring 2, then press R, or C to change fighters)", new GUIStyle(label) { fontStyle = FontStyle.Bold });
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
