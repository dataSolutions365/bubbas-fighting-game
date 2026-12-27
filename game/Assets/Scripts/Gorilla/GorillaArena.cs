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
    public partial class GorillaArena : MonoBehaviour
    {
        /// One character on the Choose Your Fighter screen.
        [System.Serializable]
        public class FighterDef
        {
            public string displayName = "Jacke Nelson";
            [Tooltip("Folder under Resources with <folder>.fbx, <folder>_Color.png and <folder>_Normal.png.")]
            public string folder = "ArmoredGorilla";
            [Tooltip("Fighter id for points and which special abilities it may equip.")]
            public string fighterId = "gorilla";
            [Tooltip("Height in metres. Matches the height chart (home-screen/height-chart.jpg): 9 ft = 2.74, 6 ft 1 = 1.85, 5 ft 8 = 1.73, 5 ft 6 = 1.68.")]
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
            [Tooltip("Its cinematic super, on V (a full meter).")]
            public GorillaFighter.Signature superMove = GorillaFighter.Signature.None;
            [Tooltip("The specials this fighter can bring on 1 and 2. The first two come free, the rest are in the shop.")]
            public string[] abilities = { "roar", "arena-smash" };
            [TextArea] public string blurb = "";
            [Tooltip("A word or two under the name on the select screen, like BOSS.")]
            public string role = "";
            [Header("Select screen bars, 1 to 10")]
            [Range(1, 10)] public int statPower = 5;
            [Range(1, 10)] public int statSpeed = 5;
            [Range(1, 10)] public int statToughness = 5;
            [Range(1, 10)] public int statReach = 5;
            [Header("New 3D fighters")]
            [Tooltip("A sword that is its own model, under Resources (like FireKing/FireKingSword). It hangs on the back and goes to the right hand for sword moves.")]
            public string swordProp = "";
            [Tooltip("The separate sword's blade glows with lava.")]
            public bool lavaSword;
            [Tooltip("Floats above the floor with a gentle bob (Chrome Sea).")]
            public bool hovers;
            [Tooltip("Heavy and slow without a hammer (Megaton): fists only.")]
            public bool heavyFists;
            [Tooltip("Only in the game once its model is in Resources/<folder>.")]
            public bool needsModel;
            [Tooltip("A newer model to use instead when it's in Resources (folder name). Its sword is <folder>Sword, if there is one.")]
            public string upgradeFolder = "";
            [Tooltip("A person, not an animal: never roars (no roar special, no roaring power-ups or victory roars).")]
            public bool human;
        }

        [Tooltip("The fighters you can pick. Add more here as characters are ready.")]
        public FighterDef[] roster =
        {
            new FighterDef { displayName = "Jacke Nelson", folder = "ArmoredGorilla", fighterId = "gorilla", height = 2.74f, legLength = 1.18f,
                             maxHealth = 135f, walkSpeed = 1.15f, hasHammer = true, power = 1.2f, signature = GorillaFighter.Signature.SkyPound, ultimate = GorillaFighter.Signature.FootSlam, superMove = GorillaFighter.Signature.CanopyCrash,
                             abilities = new[] { "roar", "arena-smash", "chest-beat", "charge", "thick-hide" },
                             role = "BOSS", statPower = 9, statSpeed = 3, statToughness = 10, statReach = 6,
                             blurb = "The boss. Slow, but small hits don't stop him. Getting hit makes him angry, and rage makes him stronger.",
                             upgradeFolder = "JackeNelson2" }, // the pinstripe suit (Rodin), with the war hammer added by tools/blender/2b_rodin_hammer.py
            new FighterDef { displayName = "Speed Zinc", folder = "Hedgehog", fighterId = "hedgehog", height = 1.85f, legLength = 1f,
                             maxHealth = 110f, walkSpeed = 1.6f, hasHammer = false, power = 1.05f, signature = GorillaFighter.Signature.DizzyDash, ultimate = GorillaFighter.Signature.WorldRun, superMove = GorillaFighter.Signature.TwisterRide,
                             abilities = new[] { "punch-flurry", "speed-kick", "spiky-ball", "quill-burst", "frenzy" },
                             tough = false, impact = 1f, weapons = "Fists and feet",
                             role = "SPEEDSTER", statPower = 5, statSpeed = 10, statToughness = 5, statReach = 3,
                             blurb = "Small and quick: the fastest feet and fists in the ring." },
            new FighterDef { displayName = "Intaragias", folder = "Dino", fighterId = "dino", height = 2.74f, legLength = 1f,
                             maxHealth = 125f, walkSpeed = 1.2f, hasHammer = false, power = 1.05f, signature = GorillaFighter.Signature.HornCharge, ultimate = GorillaFighter.Signature.HornBeam, superMove = GorillaFighter.Signature.MeteorStomp,
                             tough = true, impact = 1.7f, weapons = "Jaws, claws and tail",
                             abilities = new[] { "quake-slam", "tail-whirl", "roar", "thick-hide", "frenzy" },
                             role = "BRUISER", statPower = 8, statSpeed = 4, statToughness = 8, statReach = 7,
                             blurb = "Bites, claws, stomps and tail smacks. His horn has black widow venom that stuns, and it fires a beam!" },
            new FighterDef { displayName = "Phantom Warrior", folder = "Warrior", fighterId = "warrior", height = 1.73f, legLength = 1f,
                             maxHealth = 110f, walkSpeed = 1.75f, hasHammer = false, hasSword = true, power = 1.1f, signature = GorillaFighter.Signature.ShadowStep, ultimate = GorillaFighter.Signature.BladeStorm, superMove = GorillaFighter.Signature.HundredShadows,
                             tough = false, impact = 1f, weapons = "Sword",
                             abilities = new[] { "shuriken", "hurricane-kick", "whirlwind", "sky-cutter", "frenzy" },
                             role = "ASSASSIN", statPower = 6, statSpeed = 9, statToughness = 4, statReach = 8,
                             blurb = "A masked ninja assassin. Fast blade, spinning kicks and throwing stars. He flips over you, vanishes in smoke, and hits hardest from behind.",
                             upgradeFolder = "PhantomMask", human = true },
            new FighterDef { displayName = "Fire King", folder = "FireKing", fighterId = "fireking", height = 1.95f, legLength = 1f,
                             maxHealth = 120f, walkSpeed = 1.4f, hasHammer = false, hasSword = true, power = 1.15f, signature = GorillaFighter.Signature.Fireball, ultimate = GorillaFighter.Signature.Eruption, superMove = GorillaFighter.Signature.VolcanoCrown,
                             tough = true, impact = 1.4f, weapons = "Lava sword", swordProp = "FireKing/FireKingSword", lavaSword = true, needsModel = true, human = true,
                             abilities = new[] { "flame-wave", "fire-tornado", "magma-lunge", "thick-hide", "frenzy" },
                             role = "KING", statPower = 8, statSpeed = 5, statToughness = 7, statReach = 8,
                             blurb = "King of fire and lava. His sword rides on his back until he draws it, burning orange. His cuts set you on fire, and the floor erupts under you." },
            new FighterDef { displayName = "Chrome Sea", folder = "ChromeSea", fighterId = "chromesea", height = 1.65f, legLength = 1f,
                             maxHealth = 100f, walkSpeed = 1.7f, hasHammer = false, power = 1f, signature = GorillaFighter.Signature.TideDash, ultimate = GorillaFighter.Signature.Riptide, superMove = GorillaFighter.Signature.ChromeTsunami,
                             tough = false, impact = 1f, weapons = "Liquid chrome", hovers = true, needsModel = true, human = true,
                             abilities = new[] { "chrome-whip", "mercury-geyser", "thick-hide", "frenzy" },
                             role = "FLOATER", statPower = 5, statSpeed = 9, statToughness = 4, statReach = 6,
                             blurb = "The smallest fighter, and she never touches the ground. She skims straight through you, spins up a chrome whirlpool, and drowns you in a tidal wave." },
            new FighterDef { displayName = "Megaton", folder = "Megaton", fighterId = "megaton", height = 2.7f, legLength = 1f,
                             maxHealth = 145f, walkSpeed = 1.45f, hasHammer = false, heavyFists = true, power = 1.25f, signature = GorillaFighter.Signature.SparkPlug, ultimate = GorillaFighter.Signature.RocketFist, superMove = GorillaFighter.Signature.OverclockBarrage,
                             tough = true, impact = 2f, weapons = "Steel arms", needsModel = true, human = true,
                             abilities = new[] { "piston-punch", "megaton-drop", "thick-hide", "frenzy" },
                             role = "BOSS", statPower = 10, statSpeed = 6, statToughness = 9, statReach = 7,
                             blurb = "The top boss, last on the ladder. A 9-foot giant with two steel robot arms, quicker than he looks, and every punch is a wrecking ball. His right forearm fires off on a chain from across the ring, and when his arms overclock they glow molten." },
            new FighterDef { displayName = "Ice Queen", folder = "IceQueen", fighterId = "icequeen", height = 1.8f, legLength = 1f,
                             maxHealth = 105f, walkSpeed = 1.5f, hasHammer = false, power = 1.05f, signature = GorillaFighter.Signature.FrostBolt, ultimate = GorillaFighter.Signature.ChandelierDrop, superMove = GorillaFighter.Signature.SnowmanSlam,
                             tough = false, impact = 1.1f, weapons = "Ice", needsModel = true, human = true,
                             abilities = new string[0], // her three specials are her own: Frost Spear, Chandelier Drop, Polar Bear (SUPER!); the throne is in her LIGHTS OUT
                             role = "QUEEN", statPower = 6, statSpeed = 7, statToughness = 5, statReach = 8,
                             blurb = "A calm ice sorceress who never hurries. Every hit chills you, four in a row freeze you solid. She throws spears of ice, calls a giant snowman out of a snowstorm, and rules from her throne of ice." },
            new FighterDef { displayName = "Metal Zinc", folder = "MetalZinc", fighterId = "metalzinc", height = 1.89f, legLength = 1f,
                             maxHealth = 115f, walkSpeed = 1.55f, hasHammer = false, power = 1.1f, signature = GorillaFighter.Signature.SawDash, ultimate = GorillaFighter.Signature.BuzzSaw, superMove = GorillaFighter.Signature.SawStorm,
                             tough = false, impact = 1.2f, weapons = "Saw blades", needsModel = true, human = true, // a machine: no roars
                             abilities = new[] { "saw-frenzy", "frisbee-saws", "gatling-arms", "magnet-pull", "rocket-stomp" },
                             role = "MACHINE", statPower = 7, statSpeed = 8, statToughness = 6, statReach = 6,
                             blurb = "A chrome robot hedgehog with spinning saw blades for hands. He rips straight through you, throws buzz saws, sprays bullets from his arms, and when he wins he grows into a giant." },
            new FighterDef { displayName = "Sir Aurelius", folder = "SirAurelius", fighterId = "siraurelius", height = 1.95f, legLength = 1f,
                             maxHealth = 120f, walkSpeed = 1.45f, hasHammer = false, hasSword = true, power = 1.1f, signature = GorillaFighter.Signature.JavelinThrow, ultimate = GorillaFighter.Signature.GoldenLance, superMove = GorillaFighter.Signature.RoyalJoust,
                             tough = true, impact = 1.3f, weapons = "Javelin sword", swordProp = "SirAurelius/SirAureliusSword", needsModel = true, human = true,
                             abilities = new[] { "knights-riposte", "javelin-rain", "thick-hide", "frenzy" },
                             role = "KNIGHT", statPower = 7, statSpeed = 5, statToughness = 8, statReach = 9,
                             blurb = "A knight in golden armour. He hurls javelins, charges in with a golden lance thrust, and calls his armoured war horse to run you down." },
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
        /// Testing (the editor's specials check): drives the player instead of the keys, and the rival just stands there.
        private System.Func<GorillaFighter, GorillaCommand> testDriver = null; // set only by the editor check (CI builds without it)
        private System.Func<GorillaFighter, GorillaCommand> testRivalDriver = null; // the other side, for the same checks
        private int testNextArena = -1; // editor checks: where a Speed Kick or Arena Smash sends them (-1 = anywhere)
        private readonly GorillaCpu playerCpu = new GorillaCpu();
        private float camX, camDist, camLift, camDrop;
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
        private readonly System.Collections.Generic.Dictionary<GorillaFighter, float> flashPower = new System.Collections.Generic.Dictionary<GorillaFighter, float>();

        /// A faint flash on a hit (the special meter on screen shows when the special is ready).
        private void UpdateFlashes()
        {
            foreach (var kv in flashMats)
            {
                var f = kv.Key;
                if (kv.Value == null || !kv.Value.HasProperty("_EmissionColor")) continue;
                Color c = Color.black;
                if (f.IsRaging) c = new Color(0.16f, 0.015f, 0f) * (0.75f + 0.25f * Mathf.Sin(GorillaClock.time * 9f));
                else if (f.IsSlowed) c = new Color(0.02f, 0.05f, 0.16f);
                if (flashUntil.TryGetValue(f, out var until) && GorillaClock.time < until)
                {
                    // A white-hot flash the instant a hit lands, fading fast (a blocked hit only glints blue).
                    bool b = flashBlocked.TryGetValue(f, out var bl) && bl;
                    float k = Mathf.Clamp01((until - GorillaClock.time) / (b ? 0.1f : 0.16f));
                    float p = flashPower.TryGetValue(f, out var fp) ? fp : 0.5f;
                    c = b ? new Color(0.04f, 0.07f, 0.16f) * k : new Color(0.5f, 0.45f, 0.4f) * (k * k * p);
                }
                kv.Value.SetColor("_EmissionColor", c);
            }
        }

        /// Dust blown outward along the floor by a Sky Pound or a Roar.
        private void Shockwave(Vector3 at) => impact.DustRing(new Vector3(at.x, 0.08f, at.z));

        private void Awake()
        {
            if (GameSession.Instance == null) new GameObject("GameSession").AddComponent<GameSession>();
            abilityLibrary = AbilityLibrary.CreateDefaults();
            PrepareRoster();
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

        /// Leaves out new fighters whose 3D model isn't in the game yet, and swaps in newer models that are.
        private void PrepareRoster()
        {
            foreach (var def in roster)
            {
                if (string.IsNullOrEmpty(def.upgradeFolder) || Resources.Load<GameObject>(def.upgradeFolder + "/" + def.upgradeFolder) == null) continue;
                def.folder = def.upgradeFolder;
                // only a model that comes with its own sword gets one (Jacke Nelson's suit keeps his hammer)
                var sword = def.upgradeFolder + "/" + def.upgradeFolder + "Sword";
                if (Resources.Load<GameObject>(sword) != null) def.swordProp = sword;
                def.upgradeFolder = "";
            }
            roster = roster.Where(d => !d.needsModel || Resources.Load<GameObject>(d.folder + "/" + d.folder) != null).ToArray();
        }

        /// Builds both fighters from the picks on the select screen and starts the fight.
        private void StartFight()
        {
            DemoBeforeFight(); // LEARN MOVES: a demo starts, or any other fight leaves demo mode
            selecting = false;
            camReady = false;
            // In the ladder the game picks the arena: the opponent's home.
            if (InLadder && rivalPick >= 0 && rivalPick < roster.Length && HomeOf(roster[rivalPick].fighterId, out var turf)) arenaPick = turf;
            homeArena = arenaPick;
            if (stage == null || stage.kind != arenaPick) BuildArena();
            foreach (var i in stage.items) if (i != null) Destroy(i.gameObject);
            stage.items.Clear();
            ringHalfWidth = stage.Half;
            foreach (var f in AllFighters) Destroy(f.gameObject);
            playerMate = rivalMate = null;
            foreach (var p in pickups)
            {
                if (p != null) Destroy(p.gameObject);
            }
            pickups.Clear();
            flashMats.Clear();
            var me = roster[Mathf.Clamp(playerPick, 0, roster.Length - 1)];
            var them = roster[Mathf.Clamp(rivalPick, 0, roster.Length - 1)];
            player = BuildGorilla(me, "You", PlayerStart, Color.white);
            rival = BuildGorilla(them, "Rival", RivalStart, PlayerTeam.Contains(rivalPick) ? rivalTint : Color.white);
            if (player == null || rival == null) return;
            player.opponent = rival;
            rival.opponent = player;
            BuildPartners();
            ApplyCards();
            player.FaceOpponentNow();
            rival.FaceOpponentNow();
            foreach (var f in AllFighters)
            {
                f.GotHit += (victim, dmg, blocked) =>
                {
                    hitFlashUntil = GorillaClock.time + (blocked ? 0.1f : Mathf.Lerp(0.18f, 0.35f, dmg / 14f));
                    shakeSize = blocked ? 0.025f : Mathf.Clamp(dmg * 0.011f, 0.03f, 0.17f);
                    var foe = victim.opponent;
                    var limb = foe != null && foe.Current != null && foe.Current.limb != "" && foe.Current.weaponReach <= 0f ? foe.Bone(foe.Current.limb) : victim.Bone("Spine1");
                    Vector3 at = limb != null ? limb.position : victim.transform.position + Vector3.up;
                    impact.Hit(at, dmg, blocked, GorillaImpact.KindOf(foe), victim.SwordOut, foe != null ? foe.Current : null);
                    if (!blocked) impact.Say(victim, victim.IsKO ? GorillaImpact.Voice.KO : dmg >= 9f ? GorillaImpact.Voice.Heavy : GorillaImpact.Voice.Light);
                    HitFeel(victim, at, dmg, blocked);
                    flashUntil[victim] = GorillaClock.time + (blocked ? 0.1f : 0.16f);
                    flashPower[victim] = Mathf.Clamp(dmg / 12f, 0.35f, 1f);
                    flashBlocked[victim] = blocked;
                };
                f.Swung += (who, m) =>
                {
                    impact.Whoosh(m.damage / 5f * (who.impact > 1.5f ? 1.4f : 1f), m.limb == "SwordTip", m.limb.EndsWith("Foot") || m.limb.EndsWith("Leg"));
                    if (m.damage >= 8f) impact.Say(who, GorillaImpact.Voice.Effort);
                };
                impact.Watch(f);
                f.WeaponDropped += OnWeaponDropped;
                f.Boosted += (who, text) =>
                {
                    Popup((who == Mine ? "" : "RIVAL: ") + text);
                    if (who.tough) { Shockwave(who.transform.position); hitFlashUntil = GorillaClock.time + 0.25f; shakeSize = 0.08f; }
                };
                f.Travelled += OnTravelled;
                f.Laughed += who => impact.RobotLaugh();
                HookSuper(f);
                f.WildHit += (at, n) =>
                {
                    bool slam = player.IsSlamming || rival.IsSlamming;
                    if (slam) { impact.Slam(at); Shockwave(at); } else impact.Hit(at, 6f, false);
                    hitFlashUntil = GorillaClock.time + (slam ? 0.2f : 0.08f);
                    shakeSize = slam ? 0.12f : 0.04f;
                    Popup(n + (n == 1 ? " HIT!" : " HITS!"));
                };
                f.Smashed += (who, prop, at) =>
                {
                    impact.Slam(at);
                    impact.Crash();
                    hitFlashUntil = GorillaClock.time + 0.3f;
                    shakeSize = 0.14f;
                    Popup(prop.car ? "SLAMMED ONTO A CAR!" : "SMASHED INTO THE DUMPSTER!");
                };
                f.Grappled += (who, text, at, slam) =>
                {
                    if (slam) { impact.Slam(at); Shockwave(at); } else impact.Hit(at, 5f, false);
                    if (slam || text == "THROWN!") impact.Say(who.opponent, GorillaImpact.Voice.Heavy);
                    hitFlashUntil = GorillaClock.time + (slam ? 0.25f : 0.08f);
                    shakeSize = slam ? 0.12f : 0.03f;
                    if (text != null) Popup(text);
                };
                f.FellOff += who => Popup(who == Mine ? "YOU FELL OFF THE CLIFF!" : "KNOCKED OFF THE CLIFF!");
                f.FellOutOfRing += who => Popup(who == player ? "THROUGH THE ROPES!" : "OUT OF THE RING!");
                f.LandedOnFloor += who =>
                {
                    if (who.LastPowerLost > 0.5f) Popup(who == Mine ? "YOU HIT THE FLOOR! POWER LOST!" : "RIVAL HITS THE FLOOR! POWER LOST!");
                    impact.Slam(who.transform.position);
                    hitFlashUntil = GorillaClock.time + 0.15f;
                    shakeSize = 0.1f;
                };
                f.ClimbedBackIn += who => Popup(who == Mine ? "BACK IN THE RING!" : "RIVAL CLIMBS BACK IN!");
                f.Said += (who, text) => Popup((who == Mine ? "" : "RIVAL: ") + text);
                f.Bit += (who, at) =>
                {
                    impact.Bite(at);
                    impact.Say(who.opponent, GorillaImpact.Voice.Heavy);
                    hitFlashUntil = GorillaClock.time + 0.18f;
                    shakeSize = 0.1f;
                };
                f.Stomped += (who, at, big) =>
                {
                    impact.Slam(at);
                    impact.DustRing(at, big ? 1.6f : 1f);
                    hitFlashUntil = GorillaClock.time + (big ? 0.3f : 0.15f);
                    shakeSize = big ? 0.14f : 0.08f;
                };
                f.Pounded += who => { impact.Slam(who.transform.position); Shockwave(who.transform.position); hitFlashUntil = GorillaClock.time + 0.4f; shakeSize = 0.15f; };
                f.GuardBroke += victim => Popup(victim == Mine ? "YOUR GUARD BROKE!" : "GUARD BROKEN!");
                f.GotBackHit += victim => Popup(victim == player ? "HIT FROM BEHIND!" : "BACK HIT! x1.5");
                f.UsedSpecial += (who, name) =>
                {
                    impact.Special(who.fighterId, name, who.InSuper);
                    Popup((who == Mine ? "YOU: " : "RIVAL: ") + name.ToUpper() + "!");
                    if (name == "Roar" || name == "Quill Burst") { Shockwave(who.transform.position); hitFlashUntil = GorillaClock.time + 0.3f; shakeSize = 0.08f; }
                };
            }
            BenchPartners();
            UseArena();
            rival.specials = them.abilities.Take(2).Select(id => abilityLibrary.Find(id)).ToArray();
            if (rivalMate != null) rivalMate.specials = roster[rivalPartner].abilities.Take(2).Select(id => abilityLibrary.Find(id)).ToArray();
            StartRound();
        }

        /// Tells both fighters about the arena they're in: its size, cliff, ice, cars and dumpsters.
        private void UseArena()
        {
            foreach (var f in AllFighters)
            {
                f.arenaHalfWidth = ringHalfWidth;
                f.ledge = arenaPick == ArenaKind.Cliff;
                f.ringDrop = flat ? stage.RingDrop : 0f;
                f.apronHalf = stage.ApronHalf;
                f.floorHalf = stage.FloorHalf;
                f.slippery = arenaPick == ArenaKind.Ice || arenaPick == ArenaKind.FrozenPalace;
                f.propAt = stage.PropAt;
                f.nearestCar = stage.NearestCar;
            }
            UseHomeArena();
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
                int n = GorillaStage.Names.Length, next;
                do next = ((int)arenaPick + Random.Range(1, n)) % n; while (!GorillaStage.Ready((ArenaKind)next));
                if (testNextArena >= 0) next = testNextArena;
                GoToArena((ArenaKind)next);
                whiteUntil = GorillaClock.time + 0.45f;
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
            hitFlashUntil = GorillaClock.time + 0.35f;
            shakeSize = 0.15f;
        }

        private int roundSerial;

        private FighterDef PlayerDef => roster[Mathf.Clamp(playerPick, 0, roster.Length - 1)];

        /// Equips the player's specials from their profile and opens a match record.
        private async void StartRound()
        {
            EndSlowMotion();
            cardRewards.Clear();
            banner = FightBanner;
            bannerUntil = GorillaClock.time + 1.5f;
            // The next round of a best of three keeps the match record it already has.
            bool keep = keepMatch;
            if (!keep) ResetRounds();
            BeginReady(versus: !keep);
            matchReported = false;
            if (!keep) matchId = null;
            int round = ++roundSerial;
            var me = player;
            var def = PlayerDef;
            var mate = playerMate;
            var mateDef = PartnerDef;
            me.specials = def.abilities.Take(2).Select(id => abilityLibrary.Find(id)).ToArray();
            if (mate != null) mate.specials = mateDef.abilities.Take(2).Select(id => abilityLibrary.Find(id)).ToArray();
            if (demoing) return; // LEARN MOVES: a demo saves nothing, equips nothing and opens no match
            if (OnlineRoundStart()) return; // PLAY ONLINE: both fighters' specials come from the start message, and nothing is saved

            var session = GameSession.Instance;
            while (session != null && !session.Ready) await System.Threading.Tasks.Task.Yield();
            if (session == null || this == null) return;
            // Every fighter brings its own specials, and keeps the ones you picked for it.
            await SwitchLoadout(session, def);
            if (def.abilities.Length > 0 && (session.Profile.equippedAbilities.Count == 0 || session.Profile.equippedAbilities.Any(id => !def.abilities.Contains(id))))
                await session.Equip(def.abilities.Take(2).ToList());
            if (this == null || round != roundSerial) return; // another fight has started meanwhile
            var equipped = session.Profile.equippedAbilities.Where(id => def.abilities.Contains(id)).Select(id => abilityLibrary.Find(id)).Where(a => a != null).ToArray();
            if (equipped.Length > 0) me.specials = equipped;
            // The shop weapon this fighter carries, if one is equipped.
            var weapon = session.WeaponFor(def.fighterId);
            me.gear = weapon?.gear ?? "";
            me.gearBoost = weapon?.boost ?? 1f;
            if (weapon != null) Popup($"{weapon.name} equipped!");
            if (mate != null)
            {
                // Tag team partner: the specials you last picked for it, and its shop weapon.
                if (loadouts.TryGetValue(mateDef.fighterId, out var picked))
                {
                    var mine = picked.Where(id => mateDef.abilities.Contains(id) && session.Profile.ownedAbilities.Contains(id)).Select(id => abilityLibrary.Find(id)).Where(a => a != null).ToArray();
                    if (mine.Length > 0) mate.specials = mine;
                }
                var mateWeapon = session.WeaponFor(mateDef.fighterId);
                mate.gear = mateWeapon?.gear ?? "";
                mate.gearBoost = mateWeapon?.boost ?? 1f;
            }
            // One match record for the whole best of three: opened at round 1, reported once it's won.
            if (!keep || string.IsNullOrEmpty(matchId)) matchId = await session.StartMatch(me.fighterId, rival.fighterId);
        }

        /// Every fighter keeps its own two specials: put away the last fighter's and bring out this one's.
        private async System.Threading.Tasks.Task SwitchLoadout(GameSession session, FighterDef def)
        {
            if (session.Profile.selectedFighter == def.fighterId) return;
            loadouts[session.Profile.selectedFighter ?? ""] = session.Profile.equippedAbilities.ToList();
            await session.SelectFighter(def.fighterId);
            if (loadouts.TryGetValue(def.fighterId, out var mine)) await session.Equip(mine);
        }

        private async void ReportMatch(MatchResult result)
        {
            matchReported = true;
            // The last fight of a ladder: the trophy is won now, and saved after the points.
            bool trophy = LadderFinished && !cpuVsCpu;
            var session = GameSession.Instance;
            if (trophy && (session == null || string.IsNullOrEmpty(matchId)))
            {
                AwardTrophy();
                return;
            }
            if (session == null || string.IsNullOrEmpty(matchId)) return;
            var xp = FightXp(result);
            var before = xp.Keys.ToDictionary(id => id, id => global::Bubba.Backend.FighterCards.XpOf(session.Profile, id));
            var report = await session.EndMatch(matchId, result, xp);
            Popup(session.Status);
            if (this != null) ShowCardRewards(before, report);
            if (trophy) AwardTrophy();
        }

        private float popupLockUntil;

        private void Popup(string text)
        {
            if (GorillaClock.time < popupLockUntil) return; // a tag team "JUMPS IN!" is still showing
            popup = text;
            popupUntil = GorillaClock.time + 2.5f;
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
            Popup(who == Mine ? "Your hammer got knocked away! Grab it!" : "You knocked the hammer away!");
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

        /// True when pressing ITEM would do something right now: throw what the
        /// fighter is holding, or pick up a dropped hammer or a brick, rock,
        /// snowball or trash can within reach. The ITEM button only shows then.
        private bool ItemInReach(GorillaFighter f)
        {
            if (f == null || f.IsKO) return false;
            if (f.held != null || PickupNear(f) != null) return true;
            return stage != null && stage.ItemName != null && stage.Nearest(f) != null;
        }

        /// The arena has things to pick up, or this fighter can drop its hammer.
        private bool ArenaHasItems => (stage != null && stage.ItemName != null) || (player != null && player.weapon != null);

        /// A gorilla with empty hands standing next to the dropped hammer grabs it
        /// when it presses pick up (E for the player; the CPU grabs it on its own).
        /// rivalPressed: null when the computer plays the rival (it grabs the hammer by itself).
        private void CheckPickup(bool playerPressed, bool? rivalPressed = null)
        {
            foreach (var f in new[] { player, rival })
            {
                var pickup = PickupNear(f);
                if (pickup == null || (f == player && !playerPressed) || (f == rival && rivalPressed == false)) continue;
                f.PickUpWeapon();
                pickups.Remove(pickup);
                Destroy(pickup.gameObject);
                Popup(f == Mine ? "You grabbed the hammer!" : "The rival grabbed the hammer!");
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
            var smr0 = (SkinnedMeshRenderer)renderers[0];
            smr0.BakeMesh(baked, true);
            var skin = renderers[0].transform;
            // A sword is part of the same mesh and sticks up past the head in the stance, which
            // made the swordsman come out small. Leave out what the sword hand carries.
            var skipBones = new System.Collections.Generic.HashSet<int>();
            if (def.hasSword && smr0.bones != null)
                for (int b = 0; b < smr0.bones.Length; b++)
                {
                    var bone = smr0.bones[b];
                    for (var t = bone; t != null && t != model.transform; t = t.parent)
                        if (t.name.EndsWith("RightHand") || t.name.EndsWith("SwordTip")) { skipBones.Add(b); break; }
                }
            var weights = skipBones.Count > 0 ? smr0.sharedMesh.boneWeights : null;
            var verts = baked.vertices;
            float low = float.MaxValue, high = float.MinValue;
            for (int i = 0; i < verts.Length; i++)
            {
                if (weights != null && i < weights.Length && skipBones.Contains(weights[i].boneIndex0) && weights[i].weight0 > 0.5f) continue;
                float y = skin.TransformPoint(verts[i]).y;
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
            if (def.fighterId == "dino")
            {
                // His moves start and end in the fight stance: a slightly longer blend so nothing pops.
                anim.blendTime = anim.DefaultBlend = 0.16f;
                var tail = root.AddComponent<GorillaTailSpring>();
                tail.root = body;
                tail.bones = Enumerable.Range(1, 6).Select(i => FindDeep(model.transform, "Tail" + i)).Where(t => t != null).ToArray();
                tail.floorY = 0.05f * scale;
            }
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
            f.superMove = def.superMove;
            f.tough = def.tough;
            // Preston (Dec 24): no more speed boost and slow motion for hits in a row: it made fast fighters
            // land hits (and fill the power meter) too quickly.
            f.quick = false;
            f.impact = def.impact;
            f.ninja = def.hasSword && def.fighterId == "warrior";
            f.human = def.human;
            f.backstab = f.ninja ? 1.4f : 1f; // the assassin: hits from behind do 2.1 times the damage
            pose.hips = FindDeep(model.transform, "Hips"); pose.chest = FindDeep(model.transform, "Spine2"); pose.head = FindDeep(model.transform, "Head");
            f.feel = root.AddComponent<GorillaHitFeel>();
            f.feel.Init(f, model.transform);
            // The dino's skeleton and hand-made hit poses don't take the snap-back well; the big gorilla gets a lighter one.
            f.feel.amount = def.fighterId == "dino" ? 0.35f : def.tough ? 0.7f : 1f;
            if (def.fighterId != "dino") GorillaJaw.Add(f); // the gorilla's mouth (the dino's jaw is in his clips)
            pose.arms = new[] { "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand" }.Select(n => FindDeep(model.transform, n)).ToArray();
            if (!def.tough)
            {
                var trail = root.AddComponent<GorillaSpeedTrail>();
                trail.skin = (SkinnedMeshRenderer)renderers[0];
                if (def.hasSword) trail.color = new Color(0.85f, 0.1f, 0.12f); // red like his mask
                if (def.hovers) trail.color = new Color(0.4f, 0.9f, 1f); // chrome blue
                if (def.fighterId == "icequeen") trail.color = new Color(0.75f, 0.95f, 1f); // frost
                if (def.fighterId == "metalzinc") trail.color = new Color(0.6f, 0.35f, 0.95f); // chrome and purple
                trail.Init(def.height);
            }
            var swordTip = def.hasSword ? FindDeep(model.transform, "SwordTip") : null;
            if (swordTip != null) GorillaSwordTrail.Add(f, swordTip, scale, def.lavaSword ? new Color(1f, 0.35f, 0.02f, 0f) : def.fighterId == "siraurelius" ? new Color(1f, 0.82f, 0.3f, 0f) : (Color?)null);
            if (!string.IsNullOrEmpty(def.swordProp))
                GorillaHeldSword.Add(f, Resources.Load<GameObject>(def.swordProp), model.transform, scale, def.lavaSword);
            if (def.hovers) GorillaHover.Add(f, model.transform);
            GorillaContactShadow.Add(f);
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
            else if (def.hasSword) { SwordMoves(m); if (def.fighterId == "fireking") KingMoves(m); }
            else if (!def.hasHammer && !def.heavyFists)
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
                // Heavy: its strikes take longer to throw. Megaton, the top boss, is big but not slow: medium speed.
                float heavy = def.heavyFists ? 1.05f : 0.88f;
                foreach (var p in new[] { m.jab, m.cross, m.hook, m.body, m.body2, m.power, m.uppercut, m.lowKick, m.sweep, m.knee, m.kick1, m.kick2, m.kick3, m.swing, m.swing2 }) p.speed *= heavy;
                if (def.heavyFists) { m.runSpeed *= 1.25f; m.runWhenFartherThan = 2.6f; }
                // Too heavy for flips: the gorilla's big kick is a drop kick.
                m.flipKick.clip = "DropKick"; m.flipKick.speed = 1.3f; m.flipKick.travel = 0.9f; m.flipKick.solid = true; m.flipKick.hitAt = 0.46f; m.flipKick.airFrom = 0.28f; m.flipKick.airTo = 0.5f; m.flipKick.endAt = 0.97f;
            }
            if (def.fighterId == "icequeen") QueenMoves(m);
            // Metal Zinc holds his saws out at his sides, chest high, not up over his face (clips from tools/blender/9d_metalzinc_saw_stance.py).
            if (def.fighterId == "metalzinc") { m.guardClip = "SawGuard"; m.idleClip = "SawIdle"; }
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
            // Hit frames (hitAt) line up with the clips: the jaw shuts on frame 14 of 70, the stomp lands on 16 of 36.
            // U: the Jaw Clamp Spin. Bite, hold on, spin round, fling (see GorillaFighterDino). Uppercut = both claws rake up.
            m.power = new GorillaMove("JawClampSpin", 1f, damage: 6f, hitAt: 0.2f, cooldown: 2.4f, disarmChance: 0.3f) { limb = "Head", aimAt = "Spine2", stepIn = 1.1f, weaponReach = 0.4f }; // reach: the teeth are 0.4 m past the head bone
            m.uppercut = new GorillaMove("Uppercut", 1f, damage: 11f, hitAt: 0.3f, bigHit: true, disarmChance: 0.3f) { limb = "RightHand", aimAt = "Head" };
            // K: Foot Stomp, a high stomping kick, then the Tail Smack. F+K = small stomp, then a low tail sweep.
            m.kick1 = new GorillaMove("FootStomp", 1.05f, damage: 8f, hitAt: 0.444f) { limb = "RightFoot", aimAt = "LeftLeg", stepIn = 0.1f }; // stomps from where he stands, so the big knee lift stays in view
            m.kick2 = new GorillaMove("HighKick", 1.1f, damage: 8f, hitAt: 0.41f) { limb = "LeftFoot", aimAt = "Spine1", stepIn = 1f };
            m.kick3 = new GorillaMove("TailSmack", 1.1f, damage: 12f, range: 2.1f, hitAt: 0.457f, bigHit: true, disarmChance: 0.4f) { limb = "" };
            m.lowKick = new GorillaMove("KickFront", 1.2f, damage: 4f, hitAt: 0.45f) { limb = "RightFoot", aimAt = "LeftLeg" };
            m.sweep = new GorillaMove("Sweep", 1.1f, damage: 8f, range: 2f, hitAt: 0.441f, bigHit: true) { limb = "" };
            m.knee = new GorillaMove("Knee", 1.1f, damage: 7f, hitAt: 0.37f) { limb = "Head", aimAt = "Head" };
            // I: Jump Slam. Space is a jump (flat fight), or the Jump Slam in the 3D fight.
            m.flipKick = new GorillaMove("JumpSlam", 1.05f, travel: 1.2f, damage: 14f, range: 1.9f, hitAt: 0.6f, cooldown: 1.5f, bigHit: true, disarmChance: 0.4f)
                { passThrough = true, solid = true, airFrom = 0.15f, airTo = 0.6f };
            m.slam = m.flipKick.Copy();
            // L: run in, then a big claw rake.
            m.lunge = new GorillaMove("ClawSwipe", 1.1f, damage: 13f, hitAt: 0.35f, cooldown: 2.5f, bigHit: true, disarmChance: 0.5f) { limb = "RightHand", aimAt = "Spine2", stepIn = 1.2f };
            m.tauntClips = new[] { "Taunt", "Capoeira" };
        }

        /// The hooded warrior, a ninja assassin: quick sword cuts, roundhouse kicks, and flips when he jumps.
        /// Swings, kicks and flips are Preston's Mixamo moves (6_sword_moves.py, 6_flip_moves.py).
        ///   J J J  stab, outward cut, chop     U  heavy cut     J J U / J U  rising cut
        ///   K K K  front roundhouse, high roundhouse, spinning kick     F+K F+K  low kick, leg sweep
        private static void SwordMoves(GorillaMoveSet m)
        {
            m.walkLoopDistance = 1.71f; // his stride, measured in Blender
            m.runLoopDistance = 1.88f;
            m.runSpeed = 1.9f; m.runBoost = 1.5f;
            m.walkBoost = 1.3f;
            m.runWhenFartherThan = 2.6f;
            m.idleClip = "SwordGuard"; // low ninja stance, blade down
            m.guardClip = "SwordGuard";
            Blade(m.jab, "Cross", 1.3f, 5f, 0.27f);
            Blade(m.cross, "SwordOutward", 1.35f, 6f, 0.31f);
            Blade(m.hook, "SwordChop", 1.45f, 8f, 0.47f);
            Blade(m.power, "SwordHeavy", 1.25f, 11f, 0.5f);
            Blade(m.uppercut, "Uppercut", 1.25f, 13f, 0.3f);
            Blade(m.lunge, "SlideSlash", 1.3f, 14f, 0.59f); // charge (L) ends in a sliding cut
            m.lunge.travel = 1.6f; m.lunge.stepIn = 1f; // the slide carries him into them
            // Roundhouse kicks.
            m.kick1 = new GorillaMove("KickFront", 1.35f, damage: 6f, hitAt: 0.44f) { limb = "RightFoot", aimAt = "Spine1", stepIn = 1f };
            m.kick2.speed = 1.45f;
            m.kick3.speed = 1.45f; m.kick3.damage = 12f; m.kick3.stepIn = 1f; // spinning kick
            foreach (var p in new[] { m.lowKick, m.sweep, m.knee }) p.speed *= 1.2f;
            // I: a front twisting flip, cutting on the way down.
            var f = m.flipKick;
            f.clip = "FlipSlash"; f.speed = 1.4f; f.travel = 2.4f; f.damage = 16f; f.range = 1.9f;
            f.hitAt = 0.68f; f.airFrom = 0.15f; f.airTo = 0.72f; f.endAt = 0.92f; f.disarmChance = 0.4f;
            m.tauntClips = new[] { "Taunt", "SwordPowerUp", "Cartwheel", "Macaco" };
            m.comboWindow = 0.6f;
        }
        /// Fire King: the same sword set as the warrior, but heavier and harder. No ninja flips:
        /// his jumping attack is a downward chop.
        /// The Ice Queen fights in a floor-length gown: no kicks, knees or flips (her legs are hidden and the gown
        /// would tip over). She's a calm ice sorceress who never hurries: slow, heavy strikes, each one a moment.
        ///   J J J  Frost Palms: left palm, right palm, then a two-handed push of frost that blows them back
        ///   U      Ice Dagger: a dagger of ice forms in her hand for one heavy stab
        ///   K K K  Scepter Strikes: an ice scepter forms in her hand; swing, backhand, overhead smash
        ///   F+K    Frozen Floor: a slick of ice shoots along the floor and their feet go out from under them
        ///   I      Icicle Drop: she points up and a huge icicle falls on them (from up to 4 m away)
        ///   L      Glide Strike: she skates in on a sheet of ice and drives both palms into them
        /// The props and the heavy moment on the last hit are in GorillaFighterQueen.
        private static void QueenMoves(GorillaMoveSet m)
        {
            GorillaMove Palm(string clip, float speed, float damage, float hitAt, bool big = false, string hand = "RightHand") =>
                new GorillaMove(clip, speed, damage: damage, hitAt: hitAt, bigHit: big) { limb = hand, aimAt = "Spine1", stepIn = 0.9f };
            m.jab = Palm("Jab", 1f, 5f, 0.42f, hand: "LeftHand");
            m.cross = Palm("Cross", 1f, 6f, 0.33f);
            m.hook = Palm("SpellCast", 0.9f, 10f, 0.45f, big: true);
            m.power = Palm("PowerPunch", 0.9f, 11f, 0.47f, big: true);
            m.uppercut = Palm("Uppercut", 0.95f, 11f, 0.3f, big: true);
            m.kick1 = Palm("Hook", 1.05f, 6f, 0.4f);
            m.kick2 = Palm("Cross", 1.05f, 7f, 0.33f);
            m.kick3 = Palm("SpellCast2", 0.95f, 13f, 0.68f, big: true);
            m.lowKick = Palm("BodyJab", 1.1f, 4f, 0.4f, hand: "LeftHand");
            m.sweep = Palm("BodyCross", 1f, 8f, 0.42f, big: true);
            m.knee = Palm("Uppercut", 1f, 7f, 0.3f);
            m.flipKick = new GorillaMove("Uppercut", 0.85f, damage: 14f, range: 4f, hitAt: 0.55f, cooldown: 1.5f, bigHit: true) { limb = "", stepIn = 0f };
            m.slam = m.flipKick.Copy();
            m.lunge = new GorillaMove("SpellCast", 1f, travel: 2.2f, damage: 13f, hitAt: 0.45f, cooldown: 2f, bigHit: true) { limb = "RightHand", aimAt = "Spine1", stepIn = 1.2f };
            // She glides, never runs: the run is her walk, sped up, over a sheet of ice.
            m.runClip = m.walkClip;
            m.runSpeed = 1.9f; m.runBoost = 1.4f;
            m.tauntClips = new[] { "Taunt", "Flex" };
            m.comboWindow = 0.6f;
        }

        private static void KingMoves(GorillaMoveSet m)
        {
            foreach (var p in new[] { m.jab, m.cross, m.hook, m.power, m.uppercut, m.lunge })
            {
                p.speed *= 0.85f;
                p.damage *= 1.2f;
                p.bigHit = p.bigHit || p == m.power || p == m.uppercut;
            }
            m.runSpeed = 1.5f; m.runBoost = 1.3f;
            m.flipKick = new GorillaMove("SwordChop", 1.1f, travel: 1.2f, damage: 16f, range: 1.9f, hitAt: 0.47f, cooldown: 1.5f, bigHit: true, disarmChance: 0.4f)
                { limb = "SwordTip", aimAt = "Spine2", stepIn = 0.8f };
            m.tauntClips = new[] { "Taunt", "SwordPowerUp" };
            m.comboWindow = 0.5f;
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
            // Phones: one light per object and hard, shorter shadows (each extra light draws the fighters again).
            bool phone = Application.isMobilePlatform;
            QualitySettings.shadowDistance = phone ? 22f : 40f;
            QualitySettings.pixelLightCount = phone ? 1 : 8;
            if (phone) { QualitySettings.shadows = ShadowQuality.HardOnly; QualitySettings.realtimeReflectionProbes = false; }
            BuildArena();
        }

        private static Light[] FindObjectsOfTypeSafe() => Resources.FindObjectsOfTypeAll<Light>().Where(l => l.gameObject.scene.IsValid()).ToArray();

        /// Hides ropes and posts that are between the camera and the fight.
        private readonly System.Collections.Generic.Dictionary<Renderer, float> postFade = new System.Collections.Generic.Dictionary<Renderer, float>();

        /// A front corner post fades (never pops) to see-through while it would cover a fighter, and back.
        private void FadePost(Renderer r, float want)
        {
            if (!postFade.TryGetValue(r, out float a))
            {
                // A see-through-able copy of its look (the sprite shader is always in the build).
                var was = r.sharedMaterial != null ? r.sharedMaterial.color : Color.gray;
                r.material = new Material(Shader.Find("Sprites/Default")) { color = new Color(was.r * 0.42f, was.g * 0.42f, was.b * 0.45f, 1f) };
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                a = 1f;
            }
            a = Mathf.MoveTowards(a, want, Time.deltaTime / 0.15f);
            postFade[r] = a;
            var c = r.material.color; c.a = a; r.material.color = c;
            r.enabled = a > 0.02f;
        }

        /// True if a front corner post, seen from the camera, covers part of either fighter.
        private bool PostHidesFighter(Vector3 p, Vector3 half)
        {
            if (player == null || rival == null) return false;
            float a = cam.WorldToViewportPoint(p - Vector3.right * half.x).x, b = cam.WorldToViewportPoint(p + Vector3.right * half.x).x;
            float lo = Mathf.Min(a, b) - 0.09f, hi = Mathf.Max(a, b) + 0.09f; // a margin, so the fade is done before they reach it
            foreach (var f in new[] { player, rival })
            {
                float fx = cam.WorldToViewportPoint(f.transform.position).x, w = 0.6f * f.height / Mathf.Max(1f, Vector3.Distance(cam.transform.position, f.transform.position));
                if (fx + w > lo && fx - w < hi) return true;
            }
            return false;
        }

        private void HideNearRopes()
        {
            if (stage == null) return;
            if (player != null && player.HorseOut || rival != null && rival.HorseOut)
            {
                // A horse gallops right across the arena in the joust: no ropes or posts at all until it's gone.
                foreach (var e in stage.edges) if (e != null) e.enabled = false;
                return;
            }
            Vector3 c = cam.transform.position;
            foreach (var r in stage.edges)
            {
                if (r == null) continue;
                Vector3 p = r.transform.position, e = r.transform.lossyScale * 0.5f;
                bool xSide = Mathf.Abs(p.x) > ringHalfWidth && e.x < 10f, zSide = Mathf.Abs(p.z) > ringHalfWidth;
                // Only the ends of a street (cars) count on X; buildings line the Z sides.
                if (zSide && Mathf.Abs(p.z) > ringHalfWidth + 1.2f) xSide = false;
                // The side-on camera looks across the ring from the front: the ropes and posts at the left and right
                // ends never stand in its way, even when it slides along to follow someone knocked out of the ring.
                if (flat) xSide = false;
                bool near = (xSide && c.x * Mathf.Sign(p.x) > Mathf.Abs(p.x) - e.x - 1.6f) || (zSide && c.z * Mathf.Sign(p.z) > Mathf.Abs(p.z) - e.z - 1.6f);
                // Side-on, a corner post in front is just a thin upright at the end of the ring: keep it, so the
                // side ropes end at a post instead of stopping in mid-air.
                // (Unless it stands in front of a fighter on screen: close to the lens a post is a big slab.)
                if (flat && e.x < 0.5f && e.z < 0.5f && e.y > 0.5f && Mathf.Abs(p.x) > ringHalfWidth && (near || postFade.ContainsKey(r)))
                {
                    FadePost(r, near && PostHidesFighter(p, e) ? 0.12f : 1f);
                    continue;
                }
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
            if (OnlineUpdate()) return; // PLAY ONLINE: its own screens, or a frame spent waiting for the other player
            if (selecting)
            {
                StopDemo(); // back on a menu: the demo is over
                if (portraits == null) MakePortraits();
                if (HomeKeys())
                {
                    OrbitIdleCamera(); // the home and title screens cover it with Champions of the Realm art
                    return;
                }
                // Arrow keys / A-D pick your fighter, W-S the rival, Enter or Space starts.
                if (Key(KeyCode.A, true) || Key(KeyCode.LeftArrow, true)) playerPick = StepPick(playerPick, playerPartner, -1);
                if (Key(KeyCode.D, true) || Key(KeyCode.RightArrow, true)) playerPick = StepPick(playerPick, playerPartner, 1);
                if (Key(KeyCode.W, true) || Key(KeyCode.UpArrow, true)) rivalPick = StepPick(rivalPick, rivalPartner, -1);
                if (Key(KeyCode.S, true) || Key(KeyCode.DownArrow, true)) rivalPick = StepPick(rivalPick, rivalPartner, 1);
                if (Key(KeyCode.Q, true)) PickArena(-1);
                if (Key(KeyCode.E, true)) PickArena(1);
                if (Key(KeyCode.L, true)) ladderMode = !ladderMode;
                if (Key(KeyCode.Return, true) || Key(KeyCode.Space, true)) TryStartFight();
                OrbitIdleCamera();
                return;
            }
            if (ShowingTower)
            {
                // The ladder tower between fights: Enter, Space or the FIGHT button go on early.
                // The champion screen stays up until the player is done looking at the trophy.
                if (ChampionTower)
                {
                    if (GorillaClock.time - towerStart > TrophyPopAt + 0.6f && Key(KeyCode.Return, true)) FinishTower();
                }
                else if (GorillaClock.time - towerStart > TowerSeconds || Key(KeyCode.Return, true) || Key(KeyCode.Space, true)) FinishTower();
                OrbitIdleCamera();
                return;
            }
            if (player == null || rival == null) return;

            VersusTick(); // the VERSUS screen at the start of a match
            if (DemoKeys()) return; // LEARN MOVES: watching a move (Esc back, Enter replay)
            if (QuitTick()) return; // QUIT asked: the fight is paused until they answer
            touch.tagLabel = TagButtonText();
            touch.tagReady = CanTag(true);
            touch.Tick(Mine, MatchDecided && !OnlineFight, ItemInReach(Mine)); // online, the fight has its own REMATCH and LEAVE
            if (!OnlineFight && (Key(KeyCode.C, true) || touch.Pressed("Menu")))
            {
                ResetRounds();
                selecting = true;
                EndSlowMotion();
                if (arenaPick != homeArena) GoToArena(homeArena);
                return;
            }
            touch.rematchLabel = RematchLabel;
            if ((Key(KeyCode.R, true) || touch.Pressed("Rematch")) && !RoundBreak && !demoing && !OnlineFight) Rematch(); // not between rounds: that's no win yet
            if (Key(KeyCode.M, true) && !OnlineFight) player.FillSpecial(); // testing: M fills your special meter
#if UNITY_EDITOR
            if (Key(KeyCode.F9, true) && !rival.IsKO && !OnlineFight) rival.TakeHit(9999f, true, 0f, player.transform.position); // testing, in the Unity editor only: F9 knocks out the rival
#endif

            Vector3? pickupAt = null;
            foreach (var p in pickups)
            {
                if (p.Landed) { pickupAt = p.transform.position; break; }
            }

            // Online both fighters are people: their buttons arrive together, the same on both devices.
            var keys = OnlineFight ? OnlineCommand(onlineHostInput) : testDriver != null ? testDriver(player) : cpuVsCpu ? playerCpu.Decide(player, pickupAt) : ReadKeys();
            var rivalKeys = OnlineFight ? OnlineCommand(onlineGuestInput) : GorillaCommand.None;
            FinishThemTick(ref keys);
            if (OnlineFight) FinishThemSide(rival, player, playerMate, false, ref rivalKeys); // the right-hand player can finish them too
            if (Readying || RoundBreak) keys = rivalKeys = GorillaCommand.None; // READY...: nobody moves until FIGHT! (nor between rounds)
            player.Tick(keys);
            if (OnlineFight) rival.Tick(rivalKeys);
            else if (Readying) rival.Tick(GorillaCommand.None);
            else if (!player.IsKO) rival.Tick(testDriver != null ? (testRivalDriver != null ? testRivalDriver(rival) : GorillaCommand.None) : cpu.Decide(rival, pickupAt));
            else rival.Tick(GorillaCommand.None);
            bool nearHammer = PickupNear(player) != null;
            CheckPickup(keys.pickUp, OnlineFight ? rivalKeys.pickUp : (bool?)null);
            stage.Tick(player, rival, keys.pickUp && !nearHammer, Popup, OnlineFight ? rivalKeys.pickUp && PickupNear(rival) == null : (bool?)null, Mine);
            player.KeepLevel(); // a fighter knocked out of the raised ring stands on the floor below it
            rival.KeepLevel();
            TagTick(Key(KeyCode.P, true) || touch.Pressed("Tag") || touch.TagZoneTapped || partnerClicked);
            partnerClicked = false;

            // Best of three: a round's knockout leads to the next round; only the match's last one ends it.
            RoundsTick();
            // Let the knockout's slow-motion fall play out before the K.O. banner and the shop cover it.
            if (MatchDecided && slowMo == null && GorillaClock.time > bannerUntil && banner != "K.O.!")
            {
                banner = "K.O.!";
                bannerUntil = GorillaClock.time + 999f;
            }
            if (MatchDecided && slowMo == null && !matchReported)
            {
                if (OnlineFight) matchReported = true; // online fights save nothing
                else ReportMatch(PlayerBeaten ? MatchResult.Loss : MatchResult.Win);
            }

            UpdateFlashes();
            UpdateCamera();
        }

        private bool finisherLens; // a finisher shot changed the lens; put it back after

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

            // A finisher that has its own shot (Giant Zinc's low-angle stomp): cut to it.
            if (GorillaFinisher.HasShot)
            {
                cam.transform.position = GorillaFinisher.ShotPos + Shake(cam.transform.right, Vector3.up);
                cam.transform.rotation = Quaternion.LookRotation(GorillaFinisher.ShotLook - GorillaFinisher.ShotPos);
                if (GorillaFinisher.ShotFov > 0f) { cam.fieldOfView = GorillaFinisher.ShotFov; finisherLens = true; }
                else if (finisherLens) { cam.fieldOfView = 38f; finisherLens = false; }
                HideNearRopes();
                return;
            }
            if (finisherLens) { cam.fieldOfView = 38f; finisherLens = false; } // back to the fight lens after a finisher's portrait shot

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
            // A finisher giant (Metal Zinc at 4.5x): back off and look up until he fits, head to toe.
            float giantH = GorillaFinisher.GiantHeight;
            if (giantH > 0f)
            {
                dist = Mathf.Max(dist, giantH * 0.6f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
                mid += Vector3.up * Mathf.Max(0f, giantH * 0.45f - 1f);
            }
            Vector3 target = mid + dir * dist + Vector3.up * (1.1f + dist * 0.1f);
            target += (mid - target) * CameraPunch * 0.07f; // push in a little on big hits
            cam.transform.position = Vector3.Lerp(cam.transform.position - lastShake, target, onGlobe ? 1f : 1f - Mathf.Exp(-5f * Time.deltaTime));
            lastShake = Shake(cam.transform.right, Vector3.up);
            cam.transform.position += lastShake;
            cam.transform.rotation = Quaternion.LookRotation(mid + Vector3.up * 1.0f - cam.transform.position);
            onGlobe = false;
            HideNearRopes();
        }

        /// A steady camera for the flat fight. It never turns. It only glides left and right
        /// when the fight moves well off centre, and slowly backs up when the two are far apart.
        private void SideCamera()
        {
            float reach = player.ringDrop > 0f ? stage.FloorHalf : ringHalfWidth + 1f; // out of the raised ring, the camera follows them onto the floor
            float a = Mathf.Clamp(player.transform.position.x, -reach, reach), b = Mathf.Clamp(rival.transform.position.x, -reach, reach);
            if (player.IsWorldRunning) a = b;
            if (rival.IsWorldRunning) b = a;
            if (player.IsTravelling || rival.IsTravelling) a = b = Mathf.Clamp((player.IsTravelling ? rival : player).transform.position.x * 0.5f, -2f, 2f); // they fly out of view
            float wide = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 2f * Mathf.Max(0.3f, cam.aspect); // metres seen per metre of distance
            // On a phone the buttons cover the right side, so the fight is shown a bit to the left.
            float aside = touch.Active ? 0.1f * wide : 0f;
            wide -= aside * 2f;
            zoom = Mathf.Clamp(zoom - MouseScroll() * 0.1f, 0.6f, 2.2f);
            float wantDist = Mathf.Clamp((Mathf.Abs(a - b) + 3.4f) / wide, 8.2f, 16f) * zoom;
            // Up and down too: when one is thrown high (a super's launch, a big slam) the camera rises
            // and backs off so both stay in the picture, the one on the floor included.
            float half = cam.fieldOfView * 0.5f, pitch = 4.5f;
            float upSlope = 0.07f + Mathf.Tan((half - pitch) * Mathf.Deg2Rad), downSlope = Mathf.Tan((half + pitch) * Mathf.Deg2Rad) - 0.07f;
            bool travel = player.IsTravelling || rival.IsTravelling;
            float top = travel ? 0f : Mathf.Max(TopOf(player), TopOf(rival)) + 0.3f;
            // A finisher giant (Metal Zinc at 4.5x) counts too, head to toe: 30% over his height for the head spikes and the stomp.
            if (GorillaFinisher.GiantHeight > 0f) top = Mathf.Max(top, GorillaFinisher.GiantHeight * 1.3f + 0.3f);
            float low = travel ? 0f : Mathf.Max(0f, Mathf.Min(LowOf(player), LowOf(rival))) - 0.15f;
            float wantLift = 0f;
            if (top > 1.75f + upSlope * wantDist)
            {
                wantDist = Mathf.Clamp(Mathf.Max(wantDist, (top - low) / (upSlope + downSlope)), wantDist, 26f);
                wantLift = Mathf.Clamp(top - 1.75f - upSlope * wantDist, 0f, Mathf.Max(0f, low - 1.75f + downSlope * wantDist));
            }
            float mid = (a + b) * 0.5f, loose = 0.5f;
            if (!camReady) { camReady = true; camX = mid; camDist = wantDist; camLift = wantLift; onGlobe = true; }
            camLift = Mathf.Lerp(camLift, wantLift, 1f - Mathf.Exp((wantLift > camLift ? -10f : -1.5f) * Time.deltaTime));
            float wantX = Mathf.Abs(mid - camX) > loose ? mid - Mathf.Sign(mid - camX) * loose : camX;
            // Both have to stay in view.
            float room = Mathf.Max(0f, wantDist * wide * 0.5f - 1.3f);
            wantX = Mathf.Clamp(wantX, Mathf.Max(a, b) - room, Mathf.Max(Mathf.Min(a, b) + room, Mathf.Max(a, b) - room));
            camX = Mathf.Lerp(camX, wantX, 1f - Mathf.Exp(-3.5f * Time.deltaTime));
            camDist = Mathf.Lerp(camDist, wantDist, 1f - Mathf.Exp((wantDist > camDist ? (wantLift > 0f ? -10f : -3f) : -0.8f) * Time.deltaTime));
            float d = camDist * (1f - CameraPunch * 0.06f); // push in a little on big hits
            // Somebody down on the floor beside the raised ring: look a little lower so their feet stay in the picture.
            float wantDrop = player.IsOutside || rival.IsOutside ? -0.55f * player.ringDrop : 0f;
            camDrop = Mathf.Lerp(camDrop, wantDrop, 1f - Mathf.Exp(-2.5f * Time.deltaTime));
            cam.transform.position = new Vector3(camX + aside * d, 1.75f + camLift + camDrop + d * 0.07f, -d) + Shake(Vector3.right, Vector3.up);
            cam.transform.rotation = Quaternion.Euler(4.5f, 0f, 0f);
            onGlobe = false;
            HideNearRopes();
        }

        /// The top of the drawn body (the head, with room for horns and hair), wherever a move has put it.
        private static float TopOf(GorillaFighter f)
        {
            var head = f.Bone("Head");
            var hips = f.Bone("Hips");
            float top = head != null ? head.position.y + 0.7f * f.scale : f.transform.position.y + 2.2f;
            if (hips != null) top = Mathf.Max(top, hips.position.y + 1.1f * f.scale); // arms up, or upside down in a flip
            return top;
        }

        /// The bottom of the drawn body (roughly: the hips less a leg).
        private static float LowOf(GorillaFighter f)
        {
            var hips = f.Bone("Hips");
            return hips != null ? hips.position.y - 1.1f * f.scale : f.transform.position.y;
        }

        private void PickArena(int step)
        {
            int n = GorillaStage.Names.Length, dir = step < 0 ? -1 : 1;
            // Step over arenas whose picture isn't in yet.
            int next = ((int)arenaPick + step % n + n) % n;
            while (!GorillaStage.Ready((ArenaKind)next)) next = (next + dir + n) % n;
            arenaPick = (ArenaKind)next;
            BuildArena();
        }

        private void BuildArena()
        {
            postFade.Clear();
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
            GorillaIceProp.ClearAll(); // the Ice Queen's snowman, throne, icicles: nothing carries into the next round
            // The next round of a best of three: everyone's power meter carries over until they use it.
            var meters = keepMatch ? MetersNow() : null;
            if (arenaPick != homeArena) GoToArena(homeArena);
            if (TagFight)
            {
                // Everybody back in their corner with full health: build the four again.
                orbitYaw = 0f;
                StartFight();
                GiveMetersBack(meters);
                return;
            }
            player.ResetFighter(PlayerStart);
            rival.ResetFighter(RivalStart);
            GiveMetersBack(meters);
            orbitYaw = 0f;
            camReady = false;
            ClearPickups();
            StartRound();
        }

        private bool stickWasUp;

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
            // The joystick works like an arcade stick: up jumps (up-left or up-right jumps that way),
            // down ducks, and holding away from the other fighter blocks.
            bool stickUp = false;
            if (touch.Active)
            {
                Vector2 st = touch.Stick;
                stickUp = st.y > 0.55f && st.y > Mathf.Abs(st.x) * 0.55f;
                if (stickUp) st.x = Mathf.Abs(st.x) > 0.38f ? Mathf.Sign(st.x) : 0f; // a clear lean picks the jump's direction
                h += st.x; v += st.y;
            }
            bool jumpNow = stickUp && !stickWasUp; // one jump per push, so holding up doesn't keep hopping
            stickWasUp = stickUp;
            c.worldMove = Vector3.ClampMagnitude(right * h + fwd * v, 1f);
            c.swing = Key(KeyCode.J, true) || touch.Pressed("Punch");
            c.heavy = Key(KeyCode.U, true) || touch.Pressed("Power");
            c.hammer = Key(KeyCode.H, true) || touch.Pressed("Hammer");
            c.duck = flat && v < -0.6f;
            c.low = Key(KeyCode.F, false) || c.duck;
            c.backBlocks = flat;
            c.kick = Key(KeyCode.K, true) || touch.Pressed("Kick");
            c.flipKick = Key(KeyCode.I, true);
            c.slam = Key(KeyCode.Space, true) || (flat && (jumpNow || Key(KeyCode.W, true) || Key(KeyCode.UpArrow, true)));
            if (flat) c.worldMove = Vector3.right * Mathf.Clamp(Mathf.Abs(h) < 0.3f ? 0f : Mathf.Sign(h), -1f, 1f);
            c.taunt = Key(KeyCode.T, true);
            c.lunge = Key(KeyCode.L, true);
            c.grab = Key(KeyCode.O, true) || touch.Pressed("Grab");
            c.pickUp = Key(KeyCode.E, true) || touch.Pressed("Item");
            c.block = Key(KeyCode.LeftShift, false) || Key(KeyCode.B, false);
            c.signature = Key(KeyCode.Q, true) || touch.Pressed("Signature");
            c.ultimate = Key(KeyCode.G, true) || touch.Pressed("Ultimate");
            c.super = Key(KeyCode.V, true) || touch.Pressed("Super");
            if (Key(KeyCode.Alpha1, true) || Key(KeyCode.Keypad1, true) || touch.Pressed("Special0")) c.special = 0;
            if (Key(KeyCode.Alpha2, true) || Key(KeyCode.Keypad2, true) || touch.Pressed("Special1")) c.special = 1;
            MotionSpecials(ref c, h, v);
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
                KeyCode.J => k.jKey, KeyCode.K => k.kKey, KeyCode.L => k.lKey, KeyCode.R => k.rKey, KeyCode.E => k.eKey, KeyCode.Q => k.qKey, KeyCode.M => k.mKey, KeyCode.I => k.iKey, KeyCode.O => k.oKey, KeyCode.T => k.tKey, KeyCode.B => k.bKey, KeyCode.U => k.uKey, KeyCode.G => k.gKey, KeyCode.V => k.vKey, KeyCode.H => k.hKey, KeyCode.F => k.fKey, KeyCode.P => k.pKey, KeyCode.LeftShift => k.leftShiftKey, KeyCode.C => k.cKey, KeyCode.Return => k.enterKey, KeyCode.Escape => k.escapeKey, KeyCode.Backspace => k.backspaceKey,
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
            float a = GorillaClock.time * 10f * Mathf.Deg2Rad;
            cam.transform.position = new Vector3(Mathf.Sin(a) * 11f, 4.5f, -Mathf.Cos(a) * 11f);
            cam.transform.rotation = Quaternion.LookRotation(Vector3.up * 1f - cam.transform.position);
        }

        private void OnGUI()
        {
            VersusInput();
            DrawGui();
            SuperGui();
            DrawLightsOut();
            if (!selecting) DrawRoundFade();
            DrawVersus();
            if (GorillaClock.time >= whiteUntil || selecting) return;
            // A white flash while one arena is swapped for another.
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01((whiteUntil - GorillaClock.time) / 0.35f));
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
                if (OnlineOpen) OnlineScreen(s);
                else if (onHome) HomeScreen(s);
                else if (shopOpen) HomeShop(s);
                else if (trophyCaseOpen) TrophyCase(s);
                else if (cardsOpen) CardsScreen(s);
                else if (learnOpen) LearnScreen(s);
                else SelectScreen(s);
                return;
            }
            if (ShowingTower)
            {
                LadderTowerScreen(s);
                return;
            }
            if (player == null || rival == null) return;
            if (demoing) { DemoGui(s); return; } // LEARN MOVES: no fight HUD, just the move and REPLAY / BACK
            if (touch.Active) s *= 1.35f; // phones are small: bigger words
            var big = new GUIStyle(GUI.skin.label) { fontSize = (int)(22 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            var small = new GUIStyle(GUI.skin.label) { fontSize = (int)(15 * s) };

            Bar(new Rect(20 * s, 20 * s, w * 0.4f, 26 * s), player.Health / player.moves.maxHealth, false);
            Bar(new Rect(w - 20 * s - w * 0.4f, 20 * s, w * 0.4f, 26 * s), rival.Health / rival.moves.maxHealth, true);
            GUI.Label(new Rect(20 * s, 48 * s, 300 * s, 30 * s), (Mine == player ? "YOU  " : "RIVAL  ") + player.displayName, small);
            var right = new GUIStyle(small) { alignment = TextAnchor.UpperRight };
            GUI.Label(new Rect(w - 320 * s, 48 * s, 300 * s, 30 * s), rival.displayName + (!OnlineFight ? "  CPU" : Mine == rival ? "  YOU" : "  RIVAL"), right);
            OnlineHud(s);
            RoundDots(w, s);
            if (TagFight)
            {
                // The partners resting outside the ring, at the inner end of each health bar.
                float pw = w * 0.15f, ph = 26 * s;
                var mine = new Rect(20 * s + w * 0.4f - pw, 48 * s, pw, ph);
                PartnerPanel(mine, playerMate, false, CanTag(true), s);
                PartnerPanel(new Rect(w - 20 * s - w * 0.4f, 48 * s, pw, ph), rivalMate, true, false, s);
                // Tap (or click) your partner's picture to tag them in. A bit bigger than the panel, for a thumb.
                var zone = new Rect(mine.x - 10 * s, mine.y - 24 * s, mine.width + 20 * s, mine.height + 40 * s);
                touch.tagZone = zone;
                if (!touch.Active && GUI.Button(zone, GUIContent.none, GUIStyle.none)) partnerClicked = true;
            }
            else touch.tagZone = Rect.zero;

            // Guard: shown in blue above the special meter once it has been worn down.
            GuardBar(new Rect(20 * s, 68 * s, w * 0.25f, 6 * s), player, false);
            GuardBar(new Rect(w - 20 * s - w * 0.25f, 68 * s, w * 0.25f, 6 * s), rival, true);
            // Special meters under the names.
            BarMeter(new Rect(20 * s, 76 * s, w * 0.25f, 14 * s), player, false);
            BarMeter(new Rect(w - 20 * s - w * 0.25f, 76 * s, w * 0.25f, 14 * s), rival, true);
            BoostMeter(new Rect(20 * s + w * 0.25f + 8 * s, 76 * s, w * 0.12f, 14 * s), player, false, small, s);
            BoostMeter(new Rect(w - 28 * s - w * 0.37f, 76 * s, w * 0.12f, 14 * s), rival, true, small, s);
            var gold = new GUIStyle(small) { fontStyle = FontStyle.Bold };
            gold.normal.textColor = new Color(1f, 0.85f, 0.2f);
            string specials = $"{player.Bars}/{GorillaFighter.MaxBars} bars   " + string.Join("   ", player.specials.Select((a, i) => a == null ? "" : $"{i + 1} {a.displayName} ({GorillaFighter.BarsFor(a)})"));
            GUI.Label(new Rect(20 * s, 92 * s, w * 0.5f, 26 * s),
                player.SuperReady ? $"SUPER READY!  {specials}" : player.SpecialReady ? $"SPECIAL READY!  {specials}" : $"Special: {specials}", player.SpecialReady ? gold : small);
            string status = (player.HasWeapon || player.weapon == null ? "" : PickupNear(player) != null ? (touch.Active ? "Tap ITEM to pick up the hammer!   " : "Press E to pick up the hammer!   ") : "No hammer! Walk over to it.   ") + (player.BuffText != null ? player.BuffText + " active" : "");
            GUI.Label(new Rect(20 * s, 114 * s, w * 0.6f, 26 * s), status, gold);

            var session = GameSession.Instance;
            if (session != null && session.Ready)
                GUI.Label(new Rect(w - 320 * s, 92 * s, 300 * s, 26 * s), $"Points: {session.Profile.fightPoints}", new GUIStyle(right) { fontStyle = FontStyle.Bold });

            string lunge = player.LungeReadyIn > 0f ? $"({player.LungeReadyIn:0.0}s)" : "";
            if (touch.Active) touch.Draw();
            else GUI.Label(new Rect(20 * s, Screen.height - 56 * s, w - 40 * s, 54 * s),
                (flat ? "A/D move  W jump (W+A/D jumps that way, over them!)  hold S duck  hold back to block  " : "WASD move  hold F low  Space jump  ") + $"J punch  U power punch  K kick  H hammer  O grab  Shift block  L charge {lunge}  I flip kick  {(ArenaHasItems ? "E pick up  " : "")}{(TagFight ? "P TAG  " : "")}Q light  G heavy  V SUPER  1/2 specials  T taunt  R restart  C change fighters", small);

            if (player.IsHolding || player.CanEscape)
            {
                var hold = new GUIStyle(big) { fontSize = (int)(28 * s) };
                hold.normal.textColor = player.IsHolding ? new Color(0.5f, 1f, 0.5f) : new Color(1f, 0.4f, 0.3f);
                if (touch.Active) GUI.Label(new Rect(0, Screen.height * 0.28f, w, 50 * s), player.CanEscape ? "TAP PUNCH FAST TO BREAK FREE!" : "PICK A THROW!  (JOYSTICK + THROW = FLING)", hold);
                else GUI.Label(new Rect(0, Screen.height - 110 * s, w, 50 * s), player.CanEscape ? "MASH J TO BREAK FREE!"
                    : "O = THROW     " + (flat ? "A or D" : "WASD") + " + O = FLING     J = GROUND PUNCHES" + (player.CanChokeSlam ? "     U = CHOKE SLAM" : ""), hold);
            }
            else if (!touch.Active && player.SpecialReady && !player.IsKO && Mathf.Repeat(GorillaClock.time * 2f, 1f) < 0.75f)
            {
                var prompt = new GUIStyle(big) { fontSize = (int)((player.SuperReady ? 30 : 24) * s) };
                prompt.normal.textColor = player.SuperReady ? new Color(1f, 0.45f, 0.95f) : new Color(1f, 0.8f, 0.15f);
                GUI.Label(new Rect(0, Screen.height - 110 * s, w, 50 * s), SpecialPrompt(player), prompt);
            }

            if (GorillaClock.time < popupUntil && !string.IsNullOrEmpty(popup))
                GUI.Label(new Rect(0, Screen.height * 0.2f, w, 40 * s), popup, new GUIStyle(big) { normal = { textColor = new Color(1f, 0.85f, 0.2f) } });

            if (GorillaClock.time < bannerUntil)
            {
                // One line, shrunk to fit the screen (ladder team names can be long).
                string text = Readying ? ReadyText : banner == "K.O.!" ? KnockoutText() : banner;
                var style = new GUIStyle(big) { fontSize = (int)(54 * s), wordWrap = false, clipping = TextClipping.Overflow };
                float wide = style.CalcSize(new GUIContent(text)).x;
                if (wide > w - 40 * s) style.fontSize = Mathf.Max(10, (int)(style.fontSize * (w - 40 * s) / wide));
                GUI.Label(new Rect(0, Screen.height * (touch.Active ? 0.19f : banner == "K.O.!" ? 0.15f : 0.3f), w, 80 * s), text, style);
            }

            HomeBadges(w, s, small);

            // Fighter cards: the XP each of your fighters earned shows first, then the shop. Online fights earn
            // nothing and have no shop: their REMATCH and LEAVE buttons own that part of the screen.
            if (OnlineFight) { }
            else if (CardRewardShowing) CardRewardPanel(s);
            else if (MatchDecided && slowMo == null && session != null && session.Ready) Shop(session, s);
            QuitGui(w, s);
        }

        /// After a fight: spend points on new specials and weapons, and pick which two specials
        /// and which weapon to bring.
        private void Shop(GameSession session, float s) => Shop(session, s, PlayerDef, -1f);

        /// The shop for one fighter. A top below 0 puts it where it sits after a fight.
        private void Shop(GameSession session, float s, FighterDef def, float top)
        {
            var list = session.Catalog.Where(a => a.UsableBy(def.fighterId) && def.abilities.Contains(a.id)).ToList();
            var weapons = session.Catalog.Where(a => a.IsWeapon && a.fighterId == def.fighterId).ToList();
            if (top >= 0f && shopLeft >= 0f) { ShopPhone(session, s, def, top, list, weapons); return; }
            if (touch.Active) s *= 1.25f; // rows big enough for a finger
            float rowH = 28 * s, width = Mathf.Min(760 * s, Screen.width * 0.9f);
            int rows = list.Count + (weapons.Count > 0 ? weapons.Count + 1 : 0) + 2;
            var box = new Rect((Screen.width - width) / 2f, top >= 0f ? top : Screen.height * (touch.Active ? 0.3f : 0.27f), width, rowH * rows);
            if (touch.Active && top < 0f)
            {
                // After a fight on a phone: keep clear of the NEXT FIGHT / REMATCH and MENU buttons on the right.
                box.width = width = Mathf.Min(width, Screen.width - Screen.height * 0.32f - 12 * s);
                box.x = 8 * s;
            }
            box.y = Mathf.Min(box.y, Screen.height - box.height - 4 * s);
            GUI.Box(box, "");
            var label = new GUIStyle(GUI.skin.label) { fontSize = (int)(14 * s), wordWrap = false, clipping = TextClipping.Clip };
            var bold = new GUIStyle(label) { fontStyle = FontStyle.Bold };
            var button = new GUIStyle(GUI.skin.button) { fontSize = (int)(14 * s) };
            GUI.Label(new Rect(box.x + 10 * s, box.y + 4 * s, width, rowH),
                top >= 0f ? $"{def.displayName.ToUpper()}   Points: {session.Profile.fightPoints}   (bring 2 specials)"
                : $"SHOP   Points: {session.Profile.fightPoints}   (bring 2 specials{(touch.Active ? "" : ", then press R, or C to change fighters")})", bold);
            GUI.enabled = !session.Busy;
            int row = 1;
            foreach (var a in list)
            {
                int bars = GorillaFighter.BarsFor(abilityLibrary.Find(a.id));
                string title = $"{a.name} [{GorillaFighter.TierName(bars)}, {bars} bar{(bars > 1 ? "s" : "")}]";
                ShopRow(session, a, title, box, row++, rowH, width, s, label, button, session.Profile.equippedAbilities.Contains(a.id), () => session.ToggleEquip(a.id));
            }
            if (weapons.Count > 0)
            {
                GUI.enabled = true;
                GUI.Label(new Rect(box.x + 10 * s, box.y + rowH * row++ + 4 * s, width, rowH), "WEAPONS   (carry one at a time)", bold);
                GUI.enabled = !session.Busy;
                foreach (var a in weapons)
                {
                    ShopRow(session, a, a.name, box, row++, rowH, width, s, label, button, session.Profile.equippedWeapons.Contains(a.id), () => session.ToggleWeapon(a.id));
                }
            }
            GUI.enabled = true;
            if (!session.Status.StartsWith("Signed in (")) GUI.Label(new Rect(box.x + 10 * s, box.yMax - rowH, width, rowH), session.Status, label);
        }

        private static void ShopRow(GameSession session, Bubba.Backend.CatalogAbility a, string title, Rect box, int row, float rowH, float width, float s,
            GUIStyle label, GUIStyle button, bool equipped, System.Func<System.Threading.Tasks.Task> toggle)
        {
            float y = box.y + rowH * row + 4 * s;
            bool owned = session.Profile.ownedAbilities.Contains(a.id);
            GUI.Label(new Rect(box.x + 10 * s, y, width - 140 * s, rowH), $"{title}: {a.description}", label);
            var r = new Rect(box.xMax - 125 * s, y, 115 * s, rowH - 4 * s);
            if (!owned)
            {
                if (GUI.Button(r, $"Buy {a.cost}", button)) _ = session.Buy(a.id);
            }
            else if (GUI.Button(r, equipped ? "Equipped ✓" : "Equip", button)) _ = toggle();
        }

        /// Rage for the gorilla, hits in a row for the hedgehog.
        private static void BoostMeter(Rect r, GorillaFighter f, bool fromRight, GUIStyle small, float s)
        {
            if (f == null || (!f.tough && !f.quick)) return; // the hits-in-a-row speed boost is gone, so no bar for it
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
            bool flash = f.SpecialReady && Mathf.Repeat(GorillaClock.time * 3f, 1f) < 0.5f;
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
