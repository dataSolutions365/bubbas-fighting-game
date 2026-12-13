using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Bubba.Gorilla;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Bubba.Intro
{
    /// The game's action-movie intro, made in the engine with the real fighters, moves and effects:
    ///   1. Cold open: darkness, a rumble, flashes of each fighter.
    ///   2. A hero close-up for each fighter, ending in a freeze frame and name card: Speed Zinc's flying knee
    ///      in the rainy alley, Intaragias roaring at the volcano, Phantom Warrior's sword demonstration at the
    ///      moonlit shrine, and last Jacke Nelson, the boss, beating his chest in the jungle temple.
    ///   3. A fast fight montage: real hits and hit reactions, speed ramps on every impact, a super.
    ///   4. Face-off, whip to the title, FIGHT!, fade to black.
    /// The sets are Preston's painted backdrops with matching 3D floors, lights and weather (IntroSets),
    /// and the picture gets a film look (IntroPost). About 46 seconds. Any key or tap skips it (Finished fires either way). It isn't hooked into
    /// the start of the game yet: open Assets/Scenes/Intro.unity and press Play to watch it.
    ///
    /// Menu Bubba > Record Intro Frames films it to 1920x1080 JPG frames plus a WAV soundtrack.
    [DefaultExecutionOrder(-100)]
    public partial class IntroCinematic : MonoBehaviour
    {
        [Tooltip("Any key, click or tap skips the intro.")]
        public bool skippable = true;
        [Tooltip("Scene to load when the intro ends or is skipped. Empty = stay (not hooked into the start flow yet).")]
        public string nextScene = "";
        /// Fires when the intro ends or is skipped.
        public event Action Finished;

        /// When set (by the recorder in the editor), every frame is saved here as a JPG, plus intro.wav.
        public static string RecordFolder;
        public int recordWidth = 1920, recordHeight = 1080, recordFps = 30;

        // Roster order in GorillaArena: 0 Jacke Nelson (gorilla), 1 Speed Zinc (hedgehog), 2 Intaragias (dino), 3 Phantom Warrior,
        // 4 Fire King, 5 Chrome Sea, 6 Megaton, 7 Ice Queen, 8 Metal Zinc, 9 Sir Aurelius.
        private const int Gorilla = 0, Hog = 1, Dino = 2, Ninja = 3, FireKing = 4, ChromeSea = 5, Megaton = 6, IceQueen = 7, MetalZinc = 8, SirAurelius = 9, FighterCount = 10;
        private static readonly Color[] Colors =
        {
            new Color(1f, 0.68f, 0.12f),   // Jacke Nelson: gold
            new Color(0.15f, 0.55f, 1f),   // Speed Zinc: electric blue
            new Color(0.45f, 0.9f, 0.15f), // Intaragias: venom green
            new Color(0.85f, 0.08f, 0.1f), // Phantom Warrior: blood red
            new Color(1f, 0.42f, 0.06f),   // Fire King: lava orange
            new Color(0.05f, 0.62f, 0.8f), // Chrome Sea: deep sea (white letters read on it)
            new Color(0.78f, 0.82f, 0.9f), // Megaton: steel
            new Color(0.3f, 0.55f, 0.95f), // Ice Queen: glacier blue
            new Color(0.55f, 0.3f, 0.95f), // Metal Zinc: chrome purple
            new Color(0.92f, 0.74f, 0.28f), // Sir Aurelius: royal gold
        };

        // The timeline, in film seconds.
        private const float HeroLen = 4.6f, DinoLen = 5.2f, NinjaLen = 6.0f, BossLen = 6f;
        // The four newest fighters get a short close-up each after Phantom Warrior (TNew), and open the fight montage.
        private const float NewLen = 2.3f, IceMontage = 1.6f, ZincMontage = 1.3f, KnightMontage = 1.5f, NewMontage = 3.4f + IceMontage + ZincMontage + KnightMontage;
        // Metal Zinc's and Sir Aurelius's close-ups are longer: a stare-down with Speed Zinc, and the war horse.
        private const float ZincLen = 3.4f, ZincFreeze = 2.5f, KnightLen = 3.6f, KnightFreeze = 2.75f;
        // Then the gorilla grabs Speed Zinc, lifts him overhead and slams him (the game's real grab).
        private const float GrabLen = 2.9f;
        // The last montage shot is this much longer: room for Megaton's drop, or the gorilla's whole roar (2.6 s).
        private const float LastShotExtra = 1.3f;
        private const float T1 = 3.6f, T2 = T1 + HeroLen, T3 = T2 + DinoLen, TNew = T3 + NinjaLen, TBoss = TNew + 4f * NewLen + ZincLen + KnightLen, TMontage = TBoss + BossLen, TFinale = TMontage + NewMontage + GrabLen + 13.2f + LastShotExtra, TEnd = TFinale + 7.4f;

        private GorillaArena arena;
        private readonly GorillaFighter[] fighters = new GorillaFighter[FighterCount];
        private Camera cam;
        private IntroOverlay ui;
        private IntroSound snd;
        private Light key, rimA, rimB, fill;
        private ParticleSystem embers;
        private readonly List<(Light light, float power)> stageLights = new List<(Light, float)>();
        private Color ambSky, ambEq, ambGround;

        private float clock;          // film seconds (real time, not slowed by slow motion)
        private bool recording, done;
        private int frame;
        private RenderTexture rt, big;
        private int supersample = 2;
        private IntroPost post;
        private IntroSets sets;
        private Action<float> shot;   // places the camera; gets seconds since the shot started
        private float shotStart;
        private readonly Dictionary<GorillaFighter, Func<float, GorillaCommand>> brains = new Dictionary<GorillaFighter, Func<float, GorillaCommand>>();
        private float fightTime;      // game seconds since the fight shot started (slowed by slow motion)
        private bool fighting;
        private bool frozen;
        private float slowAt = -99f, slowTo = 0.15f, slowHold = 0.4f;
        private float shake, punchAt = -99f;
        private bool rimFollow;
        private float rimPower = 3f;
        private Vector3 focus;
        private float stageLight = 1f, ambient = 1f;

        // ------------------------------------------------------------------ setup

        private void Start()
        {
            if (string.IsNullOrEmpty(RecordFolder)) RecordFolder = Environment.GetEnvironmentVariable("BUBBA_INTRO_RECORD");
            recording = !string.IsNullOrEmpty(RecordFolder);
            cam = Camera.main;
            if (cam == null) { cam = new GameObject("Main Camera").AddComponent<Camera>(); cam.tag = "MainCamera"; }
            var listener = FindFirstObjectByType<AudioListener>();
            if (listener == null) cam.gameObject.AddComponent<AudioListener>();

            // The arena builds the stage and fighters, then sleeps: the intro runs everything itself.
            var go = new GameObject("Intro arena");
            go.SetActive(false);
            arena = go.AddComponent<GorillaArena>();
            go.SetActive(true);
            arena.enabled = false;
            var impact = arena.IntroImpact;
            foreach (var src in go.GetComponents<AudioSource>()) src.volume = 0f; // the intro mixes its own hit sounds

            cam.fieldOfView = 32f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 300f;
            cam.allowHDR = true;
            // Offline quality: it's a film, not a game running on a phone.
            QualitySettings.shadowDistance = 40f;
            QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
            QualitySettings.shadowCascades = 4;
            QualitySettings.pixelLightCount = 16;
            QualitySettings.softParticles = true;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            QualitySettings.antiAliasing = recording ? 8 : QualitySettings.antiAliasing;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            post = cam.gameObject.AddComponent<IntroPost>();
            arena.IntroStage.gameObject.SetActive(false); // the intro uses its own sets with Preston's backdrops

            ui = IntroOverlay.Create(cam);
            snd = gameObject.AddComponent<IntroSound>();
            gameObject.AddComponent<IntroLate>().late = () => bend?.Invoke();
            // Test recordings: only save frames between BUBBA_INTRO_FROM and BUBBA_INTRO_TO (film seconds), every BUBBA_INTRO_STEP-th.
            float.TryParse(Environment.GetEnvironmentVariable("BUBBA_INTRO_FROM") ?? "", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out recFrom);
            if (!float.TryParse(Environment.GetEnvironmentVariable("BUBBA_INTRO_TO") ?? "", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out recTo)) recTo = 999f;
            if (!int.TryParse(Environment.GetEnvironmentVariable("BUBBA_INTRO_STEP") ?? "", out recStep) || recStep < 1) recStep = 1;
            if (!int.TryParse(Environment.GetEnvironmentVariable("BUBBA_INTRO_SS") ?? "", out supersample) || supersample < 1) supersample = 2;

            Vector3 away = new Vector3(500f, 0f, 0f);
            // Preston's height chart for the newest fighters (the intro's own copy of the roster; the game is untouched):
            // Fire King 6'1", Chrome Sea 5'6", Megaton a 9-foot giant.
            foreach (var d in arena.roster)
            {
                if (d.fighterId == "fireking") d.height = 1.85f;
                if (d.fighterId == "chromesea") d.height = 1.68f;
                if (d.fighterId == "megaton") d.height = 2.74f;
            }
            Debug.Log("INTRO roster: " + string.Join(", ", arena.roster.Select(d => d.displayName + "/" + d.folder)));
            for (int i = 0; i < FighterCount; i++)
            {
                fighters[i] = arena.IntroFighter(i, away + Vector3.right * i * 20f);
                var f = fighters[i];
                if (f == null) { Debug.LogError("Intro: couldn't build fighter " + i); enabled = false; return; }
                f.GotHit += OnHit;
                f.SuperImpact += (who, at, size, color) => { superLanded = true; rush = 1f; Slow(0.12f, 0.6f); shake = 1.2f; Flash(0.6f); punchAt = clock; snd.HitAt(clock, true); snd.PlayAt(clock, IntroSound.Sfx.Slam, 1f); };
                f.SuperSlowMo += (s, sec) => { }; // the intro does its own slow motion
            }
            // Sir Aurelius's gold sword trail reads as a white slab under the intro's bloom in the sunny castle: thinner and fainter here.
            foreach (var tr in fighters[SirAurelius].GetComponentsInChildren<TrailRenderer>(true))
                if (tr.name == "Sword trail") { tr.startColor = new Color(1f, 0.78f, 0.35f, 0.35f); tr.widthMultiplier *= 0.55f; }
            if (Environment.GetEnvironmentVariable("BUBBA_INTRO_SIZES") == "1")
                foreach (var f in fighters)
                {
                    var b = new Bounds(f.transform.position, Vector3.zero);
                    foreach (var r in f.GetComponentsInChildren<SkinnedMeshRenderer>()) { r.updateWhenOffscreen = true; b.Encapsulate(r.bounds); }
                    var head = f.Bone("Head");
                    Debug.Log($"INTRO size {f.displayName}: height={f.height:0.00} scale={f.scale:0.000} bounds={b.size.y:0.00} head={(head != null ? head.position.y - f.transform.position.y : -1f):0.00}");
                }

            key = MakeLight("Key", LightType.Spot, new Color(1f, 0.86f, 0.7f), true);
            rimA = MakeLight("Rim A", LightType.Spot, Color.white, true); // rims cast shadows too: no light glowing through bodies
            rimB = MakeLight("Rim B", LightType.Spot, new Color(0.55f, 0.7f, 1f), true);
            fill = MakeLight("Fill", LightType.Point, new Color(0.4f, 0.45f, 0.6f), false);
            embers = Embers();

            if (recording)
            {
                Directory.CreateDirectory(RecordFolder);
                Time.captureFramerate = recordFps;
                // Rendered bigger and shrunk (supersampling) for clean edges; the overlay draws on the final size.
                rt = new RenderTexture(recordWidth, recordHeight, 24) { antiAliasing = 8 };
                big = new RenderTexture(recordWidth * supersample, recordHeight * supersample, 24, RenderTextureFormat.DefaultHDR) { antiAliasing = supersample > 1 ? 2 : 8 };
                cam.targetTexture = big;
                post.output = rt;
                ui.view.targetTexture = rt;
            }
            sets = IntroSets.Build(cam, recording ? recordWidth : Screen.width, recording ? recordHeight : Screen.height);
            UseSet(IntroSets.Kind.Alley);

#if UNITY_EDITOR
            // The trailer track lives outside Resources (the intro is recorded in the editor), so it adds nothing to the web download.
            snd.UseTrack(UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/IntroAudio/intro_trailer.mp3"));
#endif
            Cues();
            snd.Build(TEnd + 1f);
            if (!recording) snd.Play();
            ui.Bars(0.45f); // thin bars: more of each stage shows (Preston found the old 2.39:1 frame too close)
            ui.Fade(0f);
            StartCoroutine(Run());
            StartCoroutine(ChromeFloat());
        }

        private Light MakeLight(string name, LightType type, Color c, bool shadows)
        {
            var l = new GameObject("Intro " + name).AddComponent<Light>();
            l.type = type; l.color = c; l.intensity = 0f; l.range = 14f; l.spotAngle = 42f;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            l.shadowResolution = UnityEngine.Rendering.LightShadowResolution.VeryHigh;
            l.shadowBias = 0.02f; l.shadowNormalBias = 0.25f; // tight contact shadows without acne
            l.renderMode = LightRenderMode.ForcePixel;
            return l;
        }

        private ParticleSystem Embers()
        {
            var ps = GorillaStage.Particles(transform, Vector3.zero, GorillaStage.Soft(), true);
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(3f, 6f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.15f, 0.9f), new Color(1f, 0.85f, 0.4f, 0.7f));
            m.maxParticles = 400;
            var v = ps.velocityOverLifetime; v.enabled = true;
            v.x = new ParticleSystem.MinMaxCurve(-0.1f, 0.15f); v.y = new ParticleSystem.MinMaxCurve(0.15f, 0.45f); v.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(7f, 3f, 5f);
            var em = ps.emission; em.rateOverTime = 45f;
            ps.transform.position = new Vector3(0f, 1.2f, 0.5f);
            ps.Play();
            ps.Simulate(4f, true, true);
            ps.Play();
            return ps;
        }

        /// Switches to one of the intro's sets (a backdrop picture with a matching floor, lights and weather).
        private void UseSet(IntroSets.Kind kind)
        {
            sets.Use(kind);
            var look = sets.Now;
            ambSky = look.ambSky; ambEq = look.ambEq; ambGround = look.ambGround;
            embers.gameObject.SetActive(kind == IntroSets.Kind.Volcano || kind == IntroSets.Kind.Pit);
            SetStage(stageLight, ambient);
        }

        /// The set colours on the intro's own lights: key, both rims and the fill match the picture's light.
        private void SetLook()
        {
            var look = sets.Now;
            key.color = look.key; rimA.color = look.rimA; rimB.color = look.rimB; fill.color = look.fill;
        }

        private static IntroSets.Kind SetFor(ArenaKind kind) =>
            kind == ArenaKind.Street ? IntroSets.Kind.Alley : kind == ArenaKind.Fire ? IntroSets.Kind.Volcano
            : kind == ArenaKind.Ice || kind == ArenaKind.Shrine ? IntroSets.Kind.Shrine
            : kind == ArenaKind.RobotFactory ? IntroSets.Kind.Factory : kind == ArenaKind.Castle ? IntroSets.Kind.Castle : IntroSets.Kind.Pit;

        /// Dims the ambient light (1 = as in a fight). lights: kept for the old stage lights (none in the sets).
        private void SetStage(float lights, float amb)
        {
            stageLight = lights; ambient = amb;
            foreach (var (l, p) in stageLights) if (l != null) l.intensity = p * lights;
            float k = Mathf.Lerp(0.12f, 1f, Mathf.Clamp01(amb * 1.6f));
            RenderSettings.ambientSkyColor = ambSky * k; RenderSettings.ambientEquatorColor = ambEq * k; RenderSettings.ambientGroundColor = ambGround * k;
        }

        /// The music cues, matched to the timeline. The trailer track carries the music; the cues made in
        /// code are the booms, whooshes and risers that punch the cuts and freezes on top of it.
        private void Cues()
        {
            // The track in two pieces: the first puts its hits on Speed Zinc's landing and the end of the
            // sword demo; the second (cut in as the boss's lights go out) lines its build up with the chest
            // beats, goes quiet for the finale's riser and drops on the title.
            const float trackBoss = T3 + NinjaLen + 11.0f; // where the track was at the boss reveal before the new fighters
            snd.Piece(0f, TNew, 2.13f);
            snd.Piece(TNew, TBoss, T2 + 2.13f);           // under the new close-ups: the dino and sword sections' hits again
            snd.Piece(TBoss, TMontage + NewMontage + GrabLen, trackBoss);
            // The montage as before; LastShotExtra seconds of the track play twice near the end of the last shot (where the
            // music is dipped under it), so the finale still lands on the track.
            const float splice = TFinale - 0.3f, montageStart = TMontage + NewMontage + GrabLen;
            snd.Piece(montageStart, splice, trackBoss + BossLen);
            snd.Piece(splice, TEnd + 1f, trackBoss + BossLen + (splice - montageStart) - LastShotExtra);
            snd.Dip(T2 + 0.1f, T2 + 0.85f, 0.7f);                                  // under the dino's growl
            snd.Dip(T2 + RoarAt - 0.1f, T2 + DinoFreeze + 0.2f, 0.35f, 0.25f);     // under his roar
            snd.Dip(TBoss + BellowAt + 0.35f, TBoss + BellowAt + 2.0f, 0.45f, 0.25f); // under the gorilla's bellow
            snd.Dip(TFinale - VictoryBeforeFinale + 0.2f, TFinale + 0.7f, 0.6f, 0.25f); // under his victory roar
            snd.Dip(TEnd - 1.3f, TEnd + 5f, 0f, 1.1f);                             // fade out with the picture

            snd.Add(IntroSound.Cue.Rumble, 0f, T1 + 0.4f, 0.6f);
            foreach (var t in new[] { 0.35f, 1.6f, 1.95f }) snd.Add(IntroSound.Cue.Boom, t, 1f, 0.9f);
            snd.Add(IntroSound.Cue.Boom, 3.05f, 1f, 1.3f);
            snd.Add(IntroSound.Cue.Riser, 2.3f, T1 - 2.3f, 0.7f);
            // Close-ups: a boom on the cut and on the freeze, whooshes out.
            foreach (var (h, freeze, len) in new[] { (T1, HeroFreeze, HeroLen), (T2, DinoFreeze, DinoLen), (T3, NinjaFreeze, NinjaLen),
                                                     (TNew, NewFreeze, NewLen), (TNew + NewLen, NewFreeze, NewLen), (TNew + 2f * NewLen, NewFreeze, NewLen), (TNew + 3f * NewLen, NewFreeze, NewLen),
                                                     (TNew + 4f * NewLen, ZincFreeze, ZincLen), (TNew + 4f * NewLen + ZincLen, KnightFreeze, KnightLen) })
            {
                snd.Add(IntroSound.Cue.BigBoom, h, 1f, 0.6f);
                snd.Add(IntroSound.Cue.BigBoom, h + freeze, 1f, 0.9f);
                snd.Add(IntroSound.Cue.Whoosh, h + len - 0.45f, 0.45f, 0.6f);
            }
            snd.Add(IntroSound.Cue.Whoosh, T1 + 0.05f, 0.7f, 0.9f);   // Speed Zinc blurs in
            snd.Add(IntroSound.Cue.Whoosh, T1 + HogJump - 0.1f, 0.9f, 0.8f);
            snd.Add(IntroSound.Cue.Riser, T1 + HogJump, HeroFreeze - HogJump, 0.9f); // the track goes quiet under the slow-motion flip
            // The boss: lights slam on one by one as he pounds his chest, then the big reveal.
            foreach (var t in BossLightsOn) snd.Add(IntroSound.Cue.Boom, TBoss + t, 1f, 1.1f);
            snd.Add(IntroSound.Cue.BigBoom, TBoss + BossFreeze, 1f, 1.2f);
            // Fight montage: the track's hits carry it.
            snd.Add(IntroSound.Cue.Crash, TMontage, 1f, 0.6f);
            snd.Add(IntroSound.Cue.Crash, TMontage + NewMontage, 1f, 0.6f);
            snd.Add(IntroSound.Cue.Crash, TMontage + NewMontage + GrabLen, 1f, 0.6f);
            // Finale: the track goes quiet, so the rumble and riser fill it, and everything drops on the title.
            snd.Add(IntroSound.Cue.Rumble, TFinale, 3.2f, 0.9f);
            snd.Add(IntroSound.Cue.Riser, TFinale + 0.6f, FinaleWhip - 0.6f, 1.2f);
            snd.Add(IntroSound.Cue.Whoosh, TFinale + FinaleWhip - 0.15f, 0.4f, 1f);
            snd.Add(IntroSound.Cue.BigBoom, TFinale + FinaleTitle, 1f, 1.2f);
            snd.Add(IntroSound.Cue.BigBoom, TFinale + FinaleFight, 1f, 1.3f);
            snd.Add(IntroSound.Cue.Crash, TFinale + FinaleFight, 1f, 0.9f);
        }

        // ------------------------------------------------------------------ the film

        private IEnumerator Run()
        {
            dofNow = 0.004f;
            yield return ColdOpen();
            dofNow = 0.0035f; // hero shots: the stage behind goes soft as the camera pushes in (0.006 was too much)
            yield return HogShowcase();
            yield return DinoRoar();
            yield return NinjaKata();
            yield return FireKingHero();
            yield return ChromeSeaHero();
            yield return MegatonHero();
            yield return IceQueenHero();
            yield return MetalZincHero();
            yield return SirAureliusHero();
            yield return Boss();
            widen = null;
            dofNow = 0.0025f;
            yield return Montage();
            dofNow = 0.002f;
            yield return Finale();
            Finish();
        }

        private IEnumerator Until(float t) { while (clock < t) yield return null; }

        private void Shot(Action<float> place) { shot = place; shotStart = clock; }

        // ----- 1. Cold open

        private IEnumerator ColdOpen()
        {
            SetStage(0f, 0.05f);
            sets.SetLevel(0.4f);
            embers.gameObject.SetActive(false);
            SetLights(0f, 0f, 0f, 0f);
            Shot(t => Cam(new Vector3(0f, 1.5f, -6f), new Vector3(0f, 1.4f, 0f), 30f, 0f));
            ui.Fade(1f);
            var flashes = new[] { (Dino, 0.35f), (Ninja, 1.6f), (Hog, 1.95f), (Gorilla, 3.05f) };
            yield return Until(0.75f - 0.4f);
            for (int i = 0; i < flashes.Length; i++)
            {
                var (who, at) = flashes[i];
                yield return Until(at);
                OnlyShow(who);
                var f = fighters[who];
                PlaceHero(f);
                f.anim.Play(who == Ninja ? "SwordGuard" : "BoxIdle", true);
                SwordIn(f, who == Ninja ? 1 : -1);
                float s = f.height / 1.8f;
                int side = i % 2 == 0 ? 1 : -1;
                float start = clock;
                Shot(t =>
                {
                    // An extreme close-up of the face, lit for a moment by a white flash from behind.
                    Vector3 face = Head(f) + new Vector3(0f, 0.07f, -0.12f) * s;
                    Vector3 eye = face + new Vector3(side * 0.38f * s, 0.02f * s, -(0.85f + t * 0.3f) * s);
                    Cam(eye, face, 30f, side * -5f);
                    float k = Mathf.Exp(-(clock - start) * 6f);
                    rimA.intensity = 9f * k; rimB.intensity = 7f * k; key.intensity = 2.2f * k; fill.intensity = 0f;
                    AimLights(f, face);
                });
                rimA.color = Colors[who];
                ui.Fade(0f);
                Flash(0.15f);
                shake = 0.6f;
                if (i == 0) ui.Words("TEN FIGHTERS.", Color.white, 0.05f, 0f, 0.75f, 0, overFade: true).hideAt = 1.5f;
                if (i == 2) ui.Words("ONE CHAMPION.", Color.white, 0.05f, 0f, 2.25f, 0, overFade: true).hideAt = 2.95f;
                yield return Until(at + 0.32f);
                ui.Fade(1f); // back to black
                SetLights(0f, 0f, 0f, 0f);
            }
            yield return Until(T1);
            ui.Fade(0f);
        }

        // ----- 2. Hero close-ups

        private const float HeroFreeze = 2.85f;

        // ----- Speed Zinc: a blur down the alley straight at the camera, a leap into a slow-motion flip,
        // and a landing that throws out a ring of quills and spray. The freeze lands on the music's hit.

        private const float HogJump = 0.85f;   // film seconds into the shot when he leaves the ground
        private const float HogAir = 0.8f;     // game seconds in the air (most of it in slow motion)
        private const float HogFrom = 15f, HogTakeoff = 2.6f, HogPeak = 1.9f;
        private const float HogLandPart = 0.8f, HogStandPart = 0.88f; // where in the flip clip he touches down, and stands tall

        private IEnumerator HogShowcase()
        {
            var f = fighters[Hog];
            float start = T1, s = f.height / 1.8f;
            OnlyShow(Hog);
            PlaceHero(f);
            Widen(f, clock, HeroFreeze);
            SetStage(0.2f, 0.4f);
            UseSet(IntroSets.Kind.Alley); sets.SetLevel(0.85f);
            SetLights(2.5f, 4.6f, 3.4f, 0.6f);
            SetLook();
            var names = new[] { "Crouch", "Duck", "CrouchIdle", "Land", "Landing", "HeroLanding", "Kneel", "FlipOver", "TwistFlip", "Backflip", "GorillaRun", "RunArc", "Roll", "Capoeira", "Macaco", "Taunt", "Victory" };
            Debug.Log("INTRO hog clips: " + string.Join(", ", Array.FindAll(names, n => f.anim.Has(n)).Select(n => n + "=" + f.anim.Length(n).ToString("0.00"))));

            string flip = f.anim.Has("FlipOver") ? "FlipOver" : f.anim.Has("TwistFlip") ? "TwistFlip" : "Backflip";
            string run = f.anim.Has("GorillaRun") ? "GorillaRun" : "RunArc";
            float runSpeed = (HogFrom - HogTakeoff) / HogJump;
            f.anim.Play(run, true, runSpeed / (1.51f * s) * f.anim.Length(run), true, 0f);
            f.pose.airborne = true; // lets him leave the floor
            Vector3 Ground(float z) => new Vector3(0f, 0f, z);
            f.transform.position = Ground(HogFrom);

            Vector3 look = Chest(f);
            float air = 0f;           // game seconds since take-off
            bool jumped = false, landed = false, slowed = false;
            float landClock = 0f;
            Shot(t =>
            {
                Vector3 chest = Chest(f);
                // Low by the floor while he races in; up and out to the side for the flip; in close for the landing.
                Vector3 runPos = new Vector3(1.45f, 0.5f, -3.1f) * s, airPos = new Vector3(2.7f, 0.75f, -2.0f) * s, landPos = new Vector3(1.75f, 0.6f, -3.4f) * s;
                float up = Smooth(t, HogJump - 0.1f, HogJump + 0.5f), down = landed ? Smooth(clock - landClock, 0f, 0.35f) : 0f;
                Vector3 pos = Vector3.Lerp(Vector3.Lerp(runPos, airPos, up), landPos, down);
                pos += new Vector3(-0.04f, 0.015f, 0.06f) * Mathf.Max(0f, t - HeroFreeze) * s;
                Vector3 aim = Vector3.Lerp(chest + Vector3.up * 0.1f * s, Vector3.Lerp(chest, Head(f), 0.45f), down);
                look = Vector3.Lerp(look, aim, t < 0.05f ? 1f : 1f - Mathf.Exp(-14f * RealDt));
                Cam(pos, look, Mathf.Lerp(Mathf.Lerp(36f, 42f, up), 34f, down), Mathf.Lerp(Mathf.Lerp(3f, -6f, up), -2f, down));
                AimLights(f, chest);
            });

            while (clock < start + HeroLen)
            {
                float t = clock - start;
                if (!jumped)
                {
                    // The dash: a straight blur toward the camera (the speed trail and afterimages come on by themselves).
                    float z = Mathf.Lerp(HogFrom, HogTakeoff, Mathf.Clamp01(t / HogJump));
                    f.transform.position = Ground(z);
                    if (t >= HogJump)
                    {
                        jumped = true;
                        f.anim.Play(flip, false, 1f, true, 0.08f);
                        f.anim.Driven = true;
                        snd.PlayAt(clock, IntroSound.Sfx.Whoosh, 0.9f);
                    }
                }
                else if (!landed)
                {
                    if (!slowed && t >= HogJump + 0.18f) { slowed = true; Slow(0.2f, 1.15f); }
                    air += Time.deltaTime;
                    float u = Mathf.Clamp01(air / HogAir);
                    f.transform.position = Ground(Mathf.Lerp(HogTakeoff, 0f, u)) + Vector3.up * HogPeak * s * 4f * u * (1f - u);
                    f.anim.DrivenPart = Mathf.Lerp(0.05f, HogLandPart, u);
                    if (u >= 1f)
                    {
                        landed = true;
                        landClock = clock;
                        Debug.Log($"INTRO hog landed at {t:0.00}s");
                        f.transform.position = Ground(0f);
                        Vector3 at = f.transform.position;
                        GorillaQuill.Burst(at + Vector3.up * 0.45f * s, 1.1f);
                        IntroSpray.Burst(at + Vector3.up * 0.05f, 1.2f * s);
                        arena.IntroImpact.DustRing(at + Vector3.up * 0.05f, 1.3f);
                        Flash(0.25f);
                        shake = 0.9f;
                        punchAt = clock;
                        snd.PlayAt(clock, IntroSound.Sfx.Slam, 0.55f);
                        snd.PlayAt(clock, IntroSound.Sfx.HitHeavy, 0.6f);
                    }
                }
                // After touching down he rises into the flip's landing pose and holds it, looking up.
                if (landed && !frozen) f.anim.DrivenPart = Mathf.Lerp(HogLandPart, HogStandPart, Smooth(clock - landClock, 0f, 0.14f));
                if (!frozen && t >= HeroFreeze) FreezeCard(Hog, start + HeroLen);
                yield return null;
            }
            frozen = false;
            f.anim.Driven = false;
            f.pose.airborne = false;
            f.transform.position = Vector3.zero;
            // The quills and drops were frozen in the air with the freeze frame: clear them before the next shot.
            foreach (var q in FindObjectsByType<GorillaQuill>(FindObjectsSortMode.None)) Destroy(q.gameObject);
            foreach (var d in FindObjectsByType<IntroSpray>(FindObjectsSortMode.None)) Destroy(d.gameObject);
        }

        /// Freeze frame: white flash, a kick of the camera, and the fighter's name card until the shot ends.
        private void FreezeCard(int who, float shotEnd)
        {
            frozen = true;
            freezeClock = clock;
            Flash(0.35f); // (1, then 0.6, whited out the freeze frame)
            shake = 0.9f;
            punchAt = clock;
            var def = arena.roster[who];
            var card = ui.NameCard(def.displayName.ToUpper(), "THE " + def.role, Colors[who], clock, who == Gorilla);
            card.hideAt = shotEnd - 0.05f;
            rimA.intensity *= 1.4f;
        }

        /// The usual close-up camera: a slow push-in from low and to one side, on the head and chest.
        private Action<float> HeroCam(GorillaFighter f, int side, float freezeAt, Vector3 from, Vector3 to, float headMix, float fovFrom, float fovTo)
        {
            float s = f.height / 1.8f;
            Vector3 look = Vector3.Lerp(Chest(f), Head(f), headMix);
            return t =>
            {
                Vector3 head = Head(f), chest = Chest(f);
                float push = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / freezeAt));
                float drift = Mathf.Max(0f, t - freezeAt);
                Vector3 off = Vector3.Lerp(from, to, push) * s + new Vector3(side * -0.05f, 0.02f, 0.08f) * drift * s;
                look = Vector3.Lerp(look, Vector3.Lerp(chest, head, headMix), 1f - Mathf.Exp(-10f * RealDt));
                Vector3 basePos = new Vector3(f.transform.position.x, head.y, f.transform.position.z);
                Cam(basePos + off, look, Mathf.Lerp(fovFrom, fovTo, push), side * Mathf.Lerp(2f, -3f, push));
                AimLights(f, chest);
            };
        }

        private float freezeClock;
        private Action bend; // bends bones after the animation (run by IntroLate)

        // ----- Intaragias: a low growl with his head down, then he throws his head up to the sky and roars,
        // seen from low down so he towers over the camera

        private const float DinoFreeze = 3.95f, RoarAt = 0.95f;

        private IEnumerator DinoRoar()
        {
            var f = fighters[Dino];
            float start = T2;
            OnlyShow(Dino);
            PlaceHero(f);
            Widen(f, clock, DinoFreeze);
            SetStage(0.2f, 0.4f);
            UseSet(IntroSets.Kind.Volcano); sets.SetLevel(0.85f);
            f.anim.Play("BoxIdle", true);
            Flash(0.3f); // a 2-frame flash on the cut (0.8 washed the first moments out)
            shake = 0.5f;
            Shot(HeroCam(f, 1, DinoFreeze, new Vector3(2.0f, -1.45f, -3.7f), new Vector3(1.5f, -1.15f, -2.5f), 0.75f, 38f, 33f)); // low three-quarter view, looking up at the open jaws
            SetLights(2.5f, 4.6f, 3.4f, 0.6f);
            SetLook();

            var jaw = new BoneFix(f.Bone("Jaw"));
            var neck = new BoneFix(f.Bone("Neck") != null ? f.Bone("Neck") : f.Bone("Spine2"));
            var head = new BoneFix(f.Bone("Head"));
            Debug.Log($"INTRO dino bones jaw={jaw.bone != null} neck={neck.bone?.name} head={head.bone != null}");
            // How wide the jaws are open (0 to 1): a snarl with the growl, then the roar.
            float Open(float t)
            {
                float growl = 0.22f * Smooth(t, 0.15f, 0.45f) * (1f - Smooth(t, 0.7f, 0.9f));
                float roar = Smooth(t, RoarAt, RoarAt + 0.32f) * (1f + 0.07f * Mathf.Sin(t * 2f * Mathf.PI * 9f));
                return Mathf.Max(growl, roar);
            }
            bend = () =>
            {
                jaw.Begin(); neck.Begin(); head.Begin();
                float t = (frozen ? freezeClock : clock) - start;
                float j = Open(t), thrust = Smooth(t, RoarAt - 0.05f, RoarAt + 0.5f);
                float dip = Smooth(t, 0.1f, 0.5f) * (1f - thrust); // head low and snarling during the growl
                Vector3 fwd = f.body.forward; fwd.y = 0f; fwd.Normalize();
                Vector3 tilt = Vector3.Cross(fwd, Vector3.down).normalized; // turning about this tips the nose down
                if (neck.bone != null) neck.bone.rotation = Quaternion.AngleAxis(DinoNeck * thrust + 6f * dip, tilt) * neck.bone.rotation;
                if (head.bone != null) head.bone.rotation = Quaternion.AngleAxis(DinoHead * thrust + 10f * dip, tilt) * head.bone.rotation;
                if (jaw.bone != null) jaw.bone.rotation = Quaternion.AngleAxis(DinoJaw * j, tilt) * jaw.bone.rotation;
                jaw.End(); neck.End(); head.End();
            };

            const string move = "RoarMutant";
            bool growled = false, roared = false, started = false;
            while (clock < start + DinoLen)
            {
                float t = clock - start;
                if (!growled && t >= 0.12f) { growled = true; snd.PlayAt(clock, IntroSound.Sfx.Growl, 0.75f); }
                if (!roared && t >= RoarAt - 0.06f) { roared = true; snd.PlayAt(clock, IntroSound.Sfx.Roar, 1.1f); }
                if (!started && t >= RoarAt - 0.15f)
                {
                    started = true;
                    f.anim.Play(move, false, 1f, true, 0.2f);
                    f.anim.Driven = true;
                }
                if (started && !frozen)
                {
                    // The roar pose builds fast, then holds and creeps on into the freeze.
                    float u = Mathf.Clamp01((t - (RoarAt - 0.15f)) / (DinoFreeze - RoarAt + 0.15f));
                    f.anim.DrivenPart = DinoPose * (1f - Mathf.Pow(1f - u, 2.2f));
                }
                if (!frozen && t > RoarAt && t < DinoFreeze) shake = Mathf.Max(shake, 0.5f * Smooth(t, RoarAt, RoarAt + 0.3f) * (1f - Smooth(t, 3.2f, 3.9f)) + 0.12f);
                if (!frozen && t >= DinoFreeze) FreezeCard(Dino, start + DinoLen);
                yield return null;
            }
            frozen = false;
            bend = null;
            f.anim.Driven = false;
        }

        // Tuned from test stills.
        private const float DinoJaw = 42f, DinoNeck = -22f, DinoHead = -30f, DinoPose = 0.15f; // negative: nose up

        private static float Smooth(float t, float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - a) / (b - a)));

        // ----- Phantom Warrior: a sword demonstration. Cuts back and forth in front of him, stepping in
        // and back, the sword twirling in his hand between cuts, a spinning slash, then a final heavy cut.

        private const float NinjaFreeze = 4.9f;

        private struct KataStep
        {
            public string clip; public float at, len, pFrom, pTo, step; public bool easeOut;
            public KataStep(string c, float a, float l, float pf, float pt, float st, bool e = false) { clip = c; at = a; len = l; pFrom = pf; pTo = pt; step = st; easeOut = e; }
        }

        private static readonly KataStep[] Kata =
        {
            new KataStep("SwordOutward", 0.35f, 0.85f, 0.0f, 1.0f, 0.3f),   // forward: a flat cut across
            new KataStep("Cross",        1.15f, 0.62f, 0.0f, 1.0f, 0.4f),   // forward again: a backhand cut
            new KataStep("Uppercut",     2.0f, 0.8f, 0.05f, 0.9f, 0.2f),    // a rising cut
            new KataStep("SwordOutward", 2.8f, 0.7f, 0.0f, 0.95f, 0.3f),   // stepping back: cut across again
            new KataStep("Cross",        3.45f, 0.6f, 0.0f, 1.0f, 0.3f),    // in again: backhand
            new KataStep("SwordHeavy",   4.05f, 0.85f, 0.0f, 0.43f, 0.5f, true), // the last cut, slowing into the freeze
        };
        // The sword spins twice round in his hand (start, end).
        private static readonly (float a, float b)[] Twirls = { (1.66f, 1.98f), (3.18f, 3.45f) };

        private IEnumerator NinjaKata()
        {
            var f = fighters[Ninja];
            float start = T3;
            OnlyShow(Ninja);
            PlaceHero(f);
            Widen(f, clock, NinjaFreeze);
            SetStage(0.2f, 0.4f);
            UseSet(IntroSets.Kind.Shrine); sets.SetLevel(0.85f);
            f.anim.Play("SwordGuard", true);
            SwordIn(f, 1); // the Phantom Mask's sword is its own model: in his hand for the whole kata
            float s = f.height / 1.8f;
            Flash(0.3f);
            shake = 0.5f;
            Shot(HeroCam(f, -1, NinjaFreeze, new Vector3(-1.45f, -0.3f, -4.9f), new Vector3(-1.05f, -0.2f, -3.5f), 0.45f, 37f, 32f));
            SetLights(2.5f, 4.6f, 3.4f, 0.6f);
            SetLook();

            // A long red-white trail on the sword's point.
            var tipBone = f.Bone("SwordTip");
            TrailRenderer trail = null;
            if (tipBone != null)
            {
                var go = new GameObject("Intro sword trail");
                go.transform.SetParent(tipBone, false);
                trail = go.AddComponent<TrailRenderer>();
                trail.time = 0.14f;
                trail.minVertexDistance = 0.02f;
                trail.widthMultiplier = 0.13f * s;
                trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
                trail.material = new Material(Shader.Find("Sprites/Default"));
                trail.startColor = new Color(1f, 0.85f, 0.85f, 0.55f);
                trail.endColor = new Color(0.9f, 0.08f, 0.1f, 0f);
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                trail.emitting = false;
            }

            var hand = new BoneFix(f.Bone("RightHand"));
            var fore = f.Bone("RightForeArm");
            Vector3 lastTip = tipBone != null ? tipBone.position : Vector3.zero;
            float lastSwish = -9f;
            bool fast = false;
            bend = () =>
            {
                hand.Begin();
                float t = (frozen ? freezeClock : clock) - start;
                foreach (var (a, b) in Twirls)
                {
                    if (t <= a || t >= b || hand.bone == null || fore == null) continue;
                    float k = Mathf.SmoothStep(0f, 1f, (t - a) / (b - a));
                    Vector3 axis = (hand.bone.position - fore.position).normalized;
                    hand.bone.rotation = Quaternion.AngleAxis(720f * k, axis) * hand.bone.rotation;
                }
                hand.End();
                // A swish each time the blade really whips through the air.
                if (tipBone == null || frozen) return;
                float speed = (tipBone.position - lastTip).magnitude / RealDt;
                lastTip = tipBone.position;
                bool now = speed > 7.5f * s && t > 0.2f;
                if (now && (!fast || clock - lastSwish > 0.24f) && clock - lastSwish > 0.14f)
                {
                    lastSwish = clock;
                    snd.PlayAt(clock, IntroSound.Sfx.Swish, Mathf.Clamp(speed / (16f * s), 0.45f, 1f));
                    Debug.Log($"INTRO swish t={t:0.00} speed={speed / s:0.0}");
                }
                fast = now;
            };

            int step = -1;
            float z0 = 0f;
            while (clock < start + NinjaLen)
            {
                float t = clock - start;
                while (step + 1 < Kata.Length && t >= Kata[step + 1].at)
                {
                    step++;
                    var k = Kata[step];
                    f.anim.Play(k.clip, false, 1f, true, step == 0 ? 0.15f : 0.1f);
                    f.anim.Driven = true;
                    f.pose.airborne = k.clip == "Whirlwind";
                    if (trail != null) trail.emitting = true;
                    z0 = f.transform.position.z;
                }
                if (step >= 0 && !frozen)
                {
                    var k = Kata[step];
                    float u = Mathf.Clamp01((t - k.at) / k.len);
                    float e = k.easeOut ? 1f - Mathf.Pow(1f - u, 2.2f) : u;
                    f.anim.DrivenPart = Mathf.Lerp(k.pFrom, k.pTo, e);
                    // Step toward the camera on the first cuts, back on the third, then in again.
                    float dir = step == 3 ? 1f : -1f;
                    float z = z0 + dir * k.step * s * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 1.6f));
                    f.transform.position = new Vector3(0f, 0f, Mathf.Clamp(z, -1.3f * s, 0.4f * s));
                }
                if (!frozen && t >= NinjaFreeze) FreezeCard(Ninja, start + NinjaLen);
                yield return null;
            }
            frozen = false;
            bend = null;
            f.anim.Driven = false;
            f.pose.airborne = false;
            SwordIn(f, -1);
            if (trail != null) Destroy(trail.gameObject);
        }

        // ----- The boss reveal

        private static readonly float[] BossLightsOn = { 0.51f, 1.16f, 1.5f }; // on the music's hits
        private const float BossFreeze = 4.25f;
        private const float BellowAt = 1.6f; // hoots, then the roar as the fast beating starts

        private IEnumerator Boss()
        {
            var f = fighters[Gorilla];
            OnlyShow(Gorilla);
            PlaceHero(f);
            Widen(f, clock, BossFreeze);
            SetStage(0f, 0.04f);
            UseSet(IntroSets.Kind.Temple); sets.SetLevel(0.06f);
            SetLights(0f, 0f, 0f, 0f);
            // He stands tall in the victory pose (fists up, chest out); the chest beat bends his arms down
            // onto his chest on top of it, and when it stops the fists fly up for the freeze.
            f.anim.Play("Victory", false, 1f, true, 0f);
            f.anim.Driven = true;
            f.anim.DrivenPart = BossPose;
            float s = f.height / 1.8f;
            IntroOverlay.Card card = null;
            Vector3 look = Head(f);
            float start = TBoss;
            Shot(t =>
            {
                // Low and looking up: he towers over the camera.
                Vector3 head = Head(f), chest = Chest(f);
                float push = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / BossFreeze));
                Vector3 off = Vector3.Lerp(new Vector3(1.5f, -1.75f, -4.8f) * s, new Vector3(0.85f, -1.2f, -3.6f) * s, push);
                off += new Vector3(-0.04f, 0.015f, 0.05f) * Mathf.Max(0f, t - BossFreeze) * s;
                look = Vector3.Lerp(look, Vector3.Lerp(chest, head, 0.8f) + Vector3.up * 0.12f * s, 1f - Mathf.Exp(-8f * RealDt));
                Vector3 pos = new Vector3(0f, head.y, 0f) + off;
                pos.y = Mathf.Max(pos.y, 0.25f);
                Cam(pos, look, Mathf.Lerp(36f, 31f, push), Mathf.Lerp(-4f, 2f, push));
                AimLights(f, chest);
            });
            SetLook();

            // The beats: three slow heavy ones as the lights slam on (right, left, right), then a fast flurry.
            var beats = new List<(float t, int hand, bool big)>();
            for (int i = 0; i < BossLightsOn.Length; i++) beats.Add((BossLightsOn[i], i % 2 == 0 ? 1 : -1, true));
            for (int i = 0; i < 11; i++) beats.Add((2.1f + i * 0.12f, i % 2 == 0 ? -1 : 1, false));
            float lastBeat = beats[beats.Count - 1].t;
            const float release = 0.45f; // after the last beat the fists fly up
            var arms = new[] { "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand" };
            var fix = new BoneFix[6];
            for (int i = 0; i < 6; i++) fix[i] = new BoneFix(f.Bone(arms[i]));
            var spine = f.Bone("Spine2");
            var neck = new BoneFix(f.Bone("Neck"));
            var head = new BoneFix(f.Bone("Head"));
            Debug.Log($"INTRO gorilla bones neck={neck.bone != null} head={head.bone != null}");
            var jaw = f.GetComponent<Bubba.Gorilla.GorillaJaw>();
            // He throws his head back and roars while he beats his chest (and keeps some of it for the freeze).
            float Roar(float t) => Smooth(t, BellowAt + 0.4f, BellowAt + 0.75f) * (1f - 0.65f * Smooth(t, lastBeat + 0.15f, BossFreeze));

            // How far a hand is pulled back from the chest (0 = on it, 1 = all the way back).
            float Away(float t, int hand)
            {
                float prev = -9f, next = -9f;
                foreach (var b in beats)
                {
                    if (b.hand != hand) continue;
                    if (b.t <= t) prev = b.t;
                    else { next = b.t; break; }
                }
                if (next < 0f) return Smooth(t, prev, prev + 0.12f);
                if (prev < 0f) prev = next - 0.6f;
                float u = (t - prev) / (next - prev);
                if (u < 0.12f) return 0f;
                if (u < 0.6f) return Mathf.SmoothStep(0f, 1f, (u - 0.12f) / 0.48f);
                float v = (u - 0.6f) / 0.4f;
                return 1f - v * v; // speeding up into the chest
            }
            bend = () =>
            {
                foreach (var b in fix) b.Begin();
                float t = (frozen ? freezeClock : clock) - start;
                float w = 1f - Smooth(t, lastBeat + 0.1f, lastBeat + release);
                if (w > 0.001f && spine != null && fix[0].bone != null && fix[3].bone != null)
                {
                    Vector3 fwd = f.body.forward; fwd.y = 0f; fwd.Normalize();
                    Vector3 across = fix[3].bone.position - fix[0].bone.position; // left shoulder to right
                    float width = across.magnitude; across /= Mathf.Max(1e-4f, width);
                    for (int side = 0; side < 2; side++)
                    {
                        int hand = side == 0 ? -1 : 1;
                        var up = fix[side * 3]; var lo = fix[side * 3 + 1]; var tip = fix[side * 3 + 2];
                        if (lo.bone == null || tip.bone == null) continue;
                        bool big = t < 2f;
                        Vector3 on = spine.position + fwd * BeatDepth * s + across * hand * BeatSpread * width + Vector3.up * BeatHigh * s;
                        Vector3 back = on + (fwd * (big ? 0.42f : 0.24f) + across * hand * 0.12f + Vector3.up * 0.06f) * s;
                        Vector3 goal = Vector3.Lerp(on, back, Away(t, hand));
                        Vector3 pole = across * hand + Vector3.down * 0.6f - fwd * 0.2f;
                        TwoBone(up.bone, lo.bone, tip.bone, Vector3.Lerp(tip.bone.position, goal, w), pole);
                    }
                }
                foreach (var b in fix) b.End();
                neck.Begin(); head.Begin();
                float r = Roar(t) * (1f + 0.04f * Mathf.Sin(t * 2f * Mathf.PI * 7f));
                // His mouth opens with the bellow (the sound starts at BellowAt) and stays wide through the roar.
                if (jaw != null) jaw.Override = Smooth(t, BellowAt + 0.02f, BellowAt + 0.25f) * (1f - 0.5f * Smooth(t, lastBeat + 0.15f, BossFreeze));
                if (r > 0.001f)
                {
                    Vector3 fw = f.body.forward; fw.y = 0f; fw.Normalize();
                    Vector3 tilt = Vector3.Cross(fw, Vector3.down).normalized; // turning about this tips the nose down
                    if (neck.bone != null) neck.bone.rotation = Quaternion.AngleAxis(BossNeck * r, tilt) * neck.bone.rotation;
                    if (head.bone != null) head.bone.rotation = Quaternion.AngleAxis(BossHead * r, tilt) * head.bone.rotation;
                }
                neck.End(); head.End();
            };

            int lightsOn = 0, beat = 0;
            bool bellowed = false;
            while (clock < start + BossLen)
            {
                float t = clock - start;
                // The lights slam on one at a time: gold rim, blue rim, then the key light and the stage.
                while (lightsOn < BossLightsOn.Length && t >= BossLightsOn[lightsOn])
                {
                    lightsOn++;
                    Flash(0.25f);
                    sets.SetLevel(lightsOn == 1 ? 0.3f : lightsOn == 2 ? 0.55f : 0.85f);
                    if (lightsOn == 1) rimA.intensity = 5f;
                    if (lightsOn == 2) rimB.intensity = 3.6f;
                    if (lightsOn == 3) { key.intensity = 1.3f; fill.intensity = 0.4f; SetStage(0.12f, 0.25f); }
                }
                if (!bellowed && t >= BellowAt) { bellowed = true; snd.PlayAt(clock, IntroSound.Sfx.Bellow, 1.05f); }
                while (beat < beats.Count && t >= beats[beat].t)
                {
                    var b = beats[beat++];
                    snd.PlayAt(clock, b.big ? IntroSound.Sfx.ThumpBig : IntroSound.Sfx.Thump, b.big ? 1f : 0.75f);
                    shake = Mathf.Max(shake, b.big ? 0.6f : 0.35f);
                }
                if (!frozen) f.anim.DrivenPart = BossPose + 0.02f * Smooth(t, lastBeat, BossFreeze);
                if (!frozen && t >= BossFreeze)
                {
                    frozen = true;
                    freezeClock = clock;
                    Flash(1f);
                    shake = 1.4f;
                    punchAt = clock;
                    arena.IntroImpact.DustRing(f.transform.position + Vector3.up * 0.05f, 1.6f);
                    var def = arena.roster[Gorilla];
                    card = ui.NameCard(def.displayName.ToUpper(), "THE " + def.role, Colors[Gorilla], clock, true);
                    card.hideAt = start + BossLen - 0.05f;
                    rimA.intensity = 7f;
                }
                yield return null;
            }
            frozen = false;
            if (jaw != null) jaw.Override = -1f;
            bend = null;
            f.anim.Driven = false;
        }

        // Tuned from test stills.
        private const float BossPose = 0.2f, BeatDepth = 0.36f, BeatSpread = 0.36f, BeatHigh = -0.1f;
        private const float BossNeck = -12f, BossHead = -18f; // negative: nose up (less than before, so the open mouth shows)

        /// Two-bone reach with the elbow pushed toward the pole direction.
        private static void TwoBone(Transform upper, Transform lower, Transform tip, Vector3 target, Vector3 pole)
        {
            Vector3 a = upper.position, b = lower.position;
            float l1 = Vector3.Distance(a, b), l2 = Vector3.Distance(b, tip.position);
            Vector3 dir = target - a;
            if (dir.sqrMagnitude < 1e-6f) return;
            float d = Mathf.Clamp(dir.magnitude, Mathf.Abs(l1 - l2) * 1.05f + 0.001f, (l1 + l2) * 0.995f);
            dir.Normalize();
            Vector3 bendDir = Vector3.ProjectOnPlane(pole, dir);
            if (bendDir.sqrMagnitude < 1e-6f) bendDir = Vector3.ProjectOnPlane(b - a, dir);
            float x = (l1 * l1 - l2 * l2 + d * d) / (2f * d);
            Vector3 elbow = a + dir * x + bendDir.normalized * Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - x * x));
            upper.rotation = Quaternion.FromToRotation(b - a, elbow - a) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(tip.position - lower.position, a + dir * d - lower.position) * lower.rotation;
        }

        // ----- 3. Fight montage

        private IEnumerator Montage()
        {

            // The new fighters open it: Fire King's lava sword on Speed Zinc, Megaton's Piston Punch on
            // Phantom Warrior, Chrome Sea's Tide Dash straight through Intaragias, Ice Queen freezing the Fire King.
            yield return Fight(TMontage, 1.1f, ArenaKind.Street, FireKing, Hog, Presses((0.05f, Swing), (0.45f, Swing)), None,
                (a, b, t) => Low(a, b, 1, 9f, t));
            // Megaton on Phantom Warrior, from low down: the ninja's head comes up to the giant's chest.
            yield return Fight(TMontage + 1.1f, 1.2f, ArenaKind.Fire, Megaton, Ninja, Presses((0.05f, Signature)), None,
                (a, b, t) => Towering(a, b, t), superReady: true);
            // The Tide Dash's own flash and thick streaks wash Intaragias out to white at this size: the intro swaps
            // them for a thin cyan rim and water streaks while this shot is on.
            // Her strikes, not the Tide Dash: its flash turned Intaragias white, and she reads better as a fighter.
            yield return Fight(TMontage + 2.3f, 1.1f, ArenaKind.BoxingRing, ChromeSea, Dino, Presses((0.05f, Swing), (0.33f, Swing), (0.64f, Kick)), None,
                (a, b, t) => Low(a, b, -1, -11f, t), superReady: true);
            // Ice Queen's Frost Bolt (her real Q) freezes the Fire King solid, at her night shrine.
            StartCoroutine(NoFlashBlobs(TMontage + 3.4f, TMontage + NewMontage));
            StartCoroutine(FrostOver(fighters[FireKing], TMontage + 3.4f, TMontage + 3.4f + IceMontage));
            yield return Fight(TMontage + 3.4f, IceMontage, ArenaKind.Ice, IceQueen, FireKing, Presses((0.05f, Signature)), None,
                (a, b, t) => Low(a, b, 1, 9f, t), superReady: true);
            // Metal Zinc's Saw Dash rips through Speed Zinc in the robot factory: the twin against the original.
            float tz = TMontage + 3.4f + IceMontage;
            StartCoroutine(SoftTideDash(tz, tz + ZincMontage, MetalZinc)); // the Saw Dash is the Tide Dash with saws: same soft streaks
            yield return Fight(tz, ZincMontage, ArenaKind.RobotFactory, MetalZinc, Hog, Presses((0.05f, Signature)), None,
                (a, b, t) => Low(a, b, -1, -10f, t), superReady: true);
            // Sir Aurelius's sword on Phantom Warrior at the castle tournament: blade on blade.
            yield return Fight(tz + ZincMontage, KnightMontage, ArenaKind.Castle, SirAurelius, Ninja, Presses((0.05f, Swing), (0.42f, Swing), (0.85f, Heavy)), None,
                (a, b, t) => Low(a, b, 1, 9f, t));

            // The gorilla grabs Speed Zinc, then grabs again: up over his head and down into the floor.
            yield return Fight(TMontage + NewMontage, GrabLen, ArenaKind.Street, Gorilla, Hog, GrabAndSlam(fighters[Gorilla]), None,
                (a, b, t) => GrabCam(a, b, t), gapScale: 0.4f);

            float t0 = TMontage + NewMontage + GrabLen;
            // Who has the last word: Megaton, the top boss (Steel Storm, then the Megaton Drop). BUBBA_INTRO_GORILLA_FINALE=1
            // films Jacke Nelson's Canopy Crash and victory roar here instead, for checking the roar.
            bool gorillaLast = Environment.GetEnvironmentVariable("BUBBA_INTRO_GORILLA_FINALE") == "1";
            // Phantom Warrior's sword combo on Speed Zinc, over Speed Zinc's shoulder.
            yield return Fight(t0, 1.6f, ArenaKind.Street, Ninja, Hog, Presses((0.05f, Swing), (0.34f, Swing), (0.64f, Swing)), None,
                (a, b, t) => OverShoulder(b, a, 1.8f, 1.8f, 9f, t));
            // Speed Zinc answers with three kicks, low and tilted.
            yield return Fight(t0 + 1.6f, 1.5f, ArenaKind.Street, Hog, Ninja, Presses((0.05f, Kick), (0.36f, Kick), (0.7f, Kick)), None,
                (a, b, t) => Low(a, b, -1, -13f, t));
            // Intaragias: stomp, kick and tail smack on Jacke Nelson, in the ring of fire.
            yield return Fight(t0 + 3.1f, 1.7f, ArenaKind.Fire, Dino, Gorilla, Presses((0.05f, Kick), (0.45f, Kick), (0.9f, Kick)), None,
                (a, b, t) => Wide(a, b, 1, 4f, t));
            // Jacke Nelson's hammer.
            yield return Fight(t0 + 4.8f, 1.5f, ArenaKind.Fire, Gorilla, Dino, Presses((0.05f, Hammer), (0.75f, Hammer)), None,
                (a, b, t) => Low(a, b, 1, 10f, t));
            // Speed Zinc: jab, jab, uppercut on the boss.
            yield return Fight(t0 + 6.3f, gorillaLast ? 1.4f : 1.05f, ArenaKind.BoxingRing, Hog, Gorilla, Presses((0.05f, Swing), (0.25f, Swing), (0.45f, Heavy)), None,
                (a, b, t) => Low(a, b, 1, -10f, t));
            // Intaragias bites Phantom Warrior and spins him round.
            yield return Fight(gorillaLast ? t0 + 7.7f : t0 + 7.35f, gorillaLast ? 1.3f : 0.85f, ArenaKind.BoxingRing, Dino, Ninja, Presses((0.05f, Heavy)), None,
                (a, b, t) => Wide(a, b, -1, -6f, t));
            // Megaton's super, Steel Storm, on the Fire King, filmed from low down, then the Megaton Drop (MegatonDrop).
            // His super is 0.8 s shorter than the gorilla's Canopy Crash, so it starts that much earlier.
            float tLast = gorillaLast ? t0 + 9f : t0 + 8.2f;
            if (!gorillaLast) StartCoroutine(NoFlashBlobs(tLast, TFinale));
            if (gorillaLast)
                yield return Fight(tLast, TFinale - tLast, ArenaKind.BoxingRing, Gorilla, Ninja, Presses((0.05f, Super)), None,
                    (a, b, t) => { SuperCam(a, b, t); VictoryRoar(a, t); }, superReady: true);
            else
                yield return Fight(tLast, TFinale - tLast, ArenaKind.BoxingRing, Megaton, FireKing, Presses((MegatonPress, Super)), None,
                    (a, b, t) => { SuperCam(a, b, t); VictoryRoar(a, t); }, superReady: true);
            fighting = false;
            brains.Clear();
            bend = null;
            foreach (var ff in fighters) ff.anim.Driven = false;
            var vj = fighters[Gorilla].GetComponent<Bubba.Gorilla.GorillaJaw>();
            if (vj != null) vj.Override = -1f;
        }

        private static GorillaCommand Swing => new GorillaCommand { special = -1, swing = true };
        private static GorillaCommand Heavy => new GorillaCommand { special = -1, heavy = true };
        private static GorillaCommand Kick => new GorillaCommand { special = -1, kick = true };
        private static GorillaCommand Hammer => new GorillaCommand { special = -1, hammer = true };
        private static GorillaCommand Super => new GorillaCommand { special = -1, super = true };
        private static GorillaCommand Signature => new GorillaCommand { special = -1, signature = true };
        private static Func<float, GorillaCommand> None => t => GorillaCommand.None;

        /// Button presses at set times (game seconds since the shot began); each one is sent once.
        private static Func<float, GorillaCommand> Presses(params (float at, GorillaCommand cmd)[] list)
        {
            int next = 0;
            return t =>
            {
                if (next < list.Length && t >= list[next].at) return list[next++].cmd;
                return GorillaCommand.None;
            };
        }

        private IEnumerator Fight(float start, float len, ArenaKind kind, int a, int b, Func<float, GorillaCommand> brainA, Func<float, GorillaCommand> brainB, Action<GorillaFighter, GorillaFighter, float> camera, bool superReady = false, float gapScale = 0.9f)
        {
            yield return Until(start);
            var A = fighters[a]; var B = fighters[b];
            if (sets.Current != SetFor(kind)) UseSet(SetFor(kind));
            SetStage(0.6f, 0.6f);
            OnlyShow(a, b);
            A.opponent = B; B.opponent = A;
            float gap = A.Radius + B.Radius + gapScale * Mathf.Max(1f, A.scale);
            A.ResetFighter(new Vector3(-gap / 2f, 0f, 0f));
            B.ResetFighter(new Vector3(gap / 2f, 0f, 0f));
            A.FaceOpponentNow(); B.FaceOpponentNow();
            if (superReady) A.FillSpecial();
            brains.Clear();
            brains[A] = brainA; brains[B] = brainB;
            fightTime = 0f;
            fighting = true;
            rimFollow = true;
            // Jacke's pale fur blows out under the full rim light in the fight pit: less light on him there.
            bool paleInPit = (a == Gorilla || b == Gorilla) && (SetFor(kind) == IntroSets.Kind.Pit || SetFor(kind) == IntroSets.Kind.Alley); // (and under the alley's neon)
            rimPower = paleInPit ? 2.1f : 3.4f;
            SetLook();
            key.intensity = paleInPit ? 0.4f : 0.6f; fill.intensity = 0f;
            Flash(0.3f);
            Shot(t => camera(A, B, t));
            yield return Until(start + len);
            rimFollow = false;
        }

        // ----- Fight cameras

        private Vector3 Axis(GorillaFighter a, GorillaFighter b)
        {
            Vector3 d = b.transform.position - a.transform.position; d.y = 0f;
            return d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.right;
        }

        /// Over the shoulder of `near`, looking at `far`'s face. side: how far out to the side (negative = other side).
        private void OverShoulder(GorillaFighter near, GorillaFighter far, float back, float side, float roll, float t)
        {
            Vector3 axis = Axis(far, near);                     // from far toward near
            Vector3 right = Vector3.Cross(Vector3.up, axis);
            float s = Mathf.Max(near.height, 1.6f) / 1.8f;
            Vector3 nh = Head(near);
            Vector3 pos = new Vector3(near.transform.position.x, nh.y + 0.1f * s, near.transform.position.z) + axis * back * s + right * side * s;
            pos += axis * -0.25f * t; // creep in
            Vector3 look = Vector3.Lerp(Chest(far), Head(far), 0.5f);
            Cam(pos, look, 34f, roll);
        }

        /// Low behind the attacker, looking up past them at the other fighter.
        private void Low(GorillaFighter a, GorillaFighter b, int side, float roll, float t)
        {
            Vector3 axis = Axis(a, b), right = Vector3.Cross(Vector3.up, axis) * side;
            float s = Mathf.Max(a.height, b.height) / 1.8f;
            Vector3 mid = (a.transform.position + b.transform.position) * 0.5f;
            Vector3 pos = mid - axis * 2.3f * s + right * -2.7f * s + Vector3.up * 0.45f;
            pos += right * 0.35f * t;
            Cam(pos, mid + Vector3.up * 1.0f * s, 40f, roll);
        }

        /// A grab: walk in, grab (held a few frames, like a real press), and once he has hold, grab again
        /// 0.3 s later: the game's own grab follow-up (the gorilla lifts them overhead and slams them).
        private static Func<float, GorillaCommand> GrabAndSlam(GorillaFighter me)
        {
            float grabAt = -1f, heldAt = -1f;
            return t =>
            {
                var cmd = GorillaCommand.None;
                var foe = me.opponent;
                if (foe == null) return cmd;
                if (grabAt < 0f)
                {
                    if (me.Distance > me.Radius + foe.Radius + 0.3f * me.scale) { cmd.worldMove = me.ToOpponent; return cmd; }
                    if (me.Current != null) return cmd;
                    grabAt = t;
                }
                if (t - grabAt < 0.1f) { cmd.grab = true; return cmd; }
                if (heldAt < 0f && me.IsHolding) heldAt = t;
                if (heldAt >= 0f && t - heldAt > 0.3f && t - heldAt < 0.4f && me.IsHolding) cmd.grab = true;
                return cmd;
            };
        }

        /// Side on and a little high, far enough back that the body going up over his head stays in frame.
        private void GrabCam(GorillaFighter a, GorillaFighter b, float t)
        {
            Vector3 axis = Axis(a, b), side = Vector3.Cross(Vector3.up, axis);
            float tall = Mathf.Max(a.height, b.height);
            Vector3 mid = (a.transform.position + b.transform.position) * 0.5f;
            Vector3 focus = mid + Vector3.up * tall * 0.78f;
            Vector3 look = (-side * 0.85f - axis * 0.35f).normalized;
            Vector3 pos = focus + look * (tall * 2.75f + 0.5f - 0.2f * t) - Vector3.up * tall * 0.12f;
            Cam(pos, focus, 40f, -4f);
        }

        /// Low and to the side, both fighters whole in frame, looking up at the bigger one (a in Megaton's shot).
        private void Towering(GorillaFighter a, GorillaFighter b, float t)
        {
            Vector3 axis = Axis(a, b), right = Vector3.Cross(Vector3.up, axis);
            float big = Mathf.Max(a.height, b.height);
            Vector3 mid = (a.transform.position + b.transform.position) * 0.5f;
            Vector3 pos = mid - right * (1.55f * big + 0.6f) - axis * 0.35f * big + Vector3.up * 0.35f + right * 0.25f * t;
            Cam(pos, mid + Vector3.up * 0.5f * big, 50f, 4f);
        }

        /// A wider side view that slides along with the fight.
        private void Wide(GorillaFighter a, GorillaFighter b, int side, float roll, float t)
        {
            Vector3 axis = Axis(a, b), right = Vector3.Cross(Vector3.up, axis) * side;
            float s = Mathf.Max(a.height, b.height) / 1.8f;
            Vector3 mid = (a.transform.position + b.transform.position) * 0.5f;
            Vector3 pos = mid - right * 4.6f * s + Vector3.up * 0.7f * s - axis * (0.9f - t * 0.6f) * s;
            Cam(pos, mid + Vector3.up * 1.05f * s, 36f, roll);
        }

        /// Follows the super the way the game does, but closer, with one hard cut halfway.
        private float spanD;
        private float rush = 1f;
        private bool superLanded;

        private void SuperCam(GorillaFighter a, GorillaFighter b, float t)
        {
            // A two-shot that always keeps both of them in frame, even high in the air.
            Vector3 ca = Chest(a), cb = Chest(b);
            Vector3 focusAt = Vector3.Lerp(ca, cb, 0.5f);
            if (a.InSuper && a.SuperPoweringUp) focusAt = Vector3.Lerp(ca, focusAt, 0.3f); // on the gorilla while he powers up
            focus = Vector3.Lerp(focus, focusAt, t < 0.05f ? 1f : 1f - Mathf.Exp(-9f * RealDt));
            float span = Vector3.Distance(ca, cb);
            bool second = t > 1.9f;
            bool giant = a.height > 2.6f; // Megaton: lower, so he towers
            float d = Mathf.Max(6f, span * 2.3f + 4.5f) * (second ? 0.85f : 1f);
            // The long flight up and back down plays fast (a speed ramp); the slam itself goes slow.
            rush = Mathf.Max(ca.y, cb.y) > 3.2f && !superLanded ? 2.4f : 1f;
            spanD = t < 0.05f ? d : Mathf.Lerp(spanD, d, 1f - Mathf.Exp(-5f * RealDt));
            float yaw = (second ? 35f : -25f) + t * (second ? 6f : -5f);
            Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Vector3 pos = focus - dir * spanD + Vector3.up * (giant ? (second ? -1.7f : -0.6f) : second ? -1.2f : 0.6f);
            pos.y = Mathf.Max(pos.y, 0.4f);
            Cam(pos, focus, 46f, second ? -10f : 5f);
        }

        // After Canopy Crash, Jacke Nelson throws his arms up and roars in victory (Preston: "he should roar
        // in victory when he puts his arms up"): head back a little, mouth wide, his roar over the music,
        // and the camera eases in to his face so the open mouth shows.
        private float victoryAt = -1f;
        // When the roar starts, measured in the recording ("INTRO victory roar at film 36.80"), for the music dip.
        private const float VictoryBeforeFinale = 1.8f + LastShotExtra;
        private const float VictoryNeck = -8f, VictoryHead = -12f;
        /// Seconds the gorilla holds his arms-up roar (his roar sound is 2.6 s; the arms come down at the end of it).
        private const float RoarHoldFor = 2.05f;
        /// When Megaton presses for his super (film seconds into the last montage shot), set so his victory roar
        /// starts VictoryBeforeFinale before the finale (measured: see the "INTRO victory roar" log line).
        private const float MegatonPress = 0.05f;

        private void VictoryRoar(GorillaFighter f, float t)
        {
            if (victoryAt < 0f)
            {
                string clip = f.anim.CurrentClip;
                if (!superLanded || clip == null || !clip.EndsWith("Victory")) return;
                victoryAt = clock;
                bool giant = f == fighters[Megaton]; // (by who he is: the gorilla is a big fighter too)
                Debug.Log($"INTRO {(giant ? "Megaton drop" : "victory roar")} at film {clock:0.00} ({f.displayName})");
                if (!giant) snd.PlayAt(clock + 0.15f, IntroSound.Sfx.Bellow, 1.05f);
                // The gorilla's mouth: the game's own victory roar (GorillaJaw) now eases open, holds and eases shut.
                var jaw = (Bubba.Gorilla.GorillaJaw)null;
                if (giant) { MegatonDrop(f); return; }
                // The arms-up roar is held for the whole roar sound: the Victory clip plays at its own speed until his
                // hands stop rising, stays there, and finishes (arms down) as the roar ends. The game would end the
                // super 0.75 s in and go back to his stance (Preston: the jaw "quickly goes back to the non roar").
                jaw = f.GetComponent<Bubba.Gorilla.GorillaJaw>();
                string vclip = f.anim.CurrentClip;
                float vlen = Mathf.Max(0.1f, f.anim.Duration(vclip, 1f));
                var lh = f.Bone("LeftHand"); var rh = f.Bone("RightHand");
                float handTop = -9f, peakPart = -1f, part = 0f;
                const float armsDownAt = RoarHoldFor, armsDownLen = 0.45f;
                string idle = ClipOf(f, "FightIdle", "BoxIdle", "Idle");
                var neck = new BoneFix(f.Bone("Neck"));
                var head = new BoneFix(f.Bone("Head"));
                bend = () =>
                {
                    float v = clock - victoryAt;
                    if (v < armsDownAt)
                    {
                        if (peakPart < 0f)
                        {
                            part = Mathf.Clamp01(v / vlen);
                            float hy = lh != null && rh != null ? (lh.position.y + rh.position.y) * 0.5f - f.transform.position.y : 0f;
                            handTop = Mathf.Max(handTop, hy);
                            // Held when his hands are up high and stop rising (the clip starts low, so not before).
                            if (handTop > 0.72f * f.height && hy < handTop - 0.03f * f.height) peakPart = Mathf.Max(0f, part - 0.03f);
                        }
                        else part = peakPart;
                    }
                    if (v < armsDownAt)
                    {
                        if (f.anim.CurrentClip != vclip) f.anim.Play(vclip, false, 1f, true, 0.05f);
                        f.anim.Driven = true;
                        f.anim.DrivenPart = part;
                    }
                    else if (f.anim.CurrentClip == vclip || f.anim.Driven)
                        f.anim.Play(idle, true, 1f, true, armsDownLen); // the roar over: the arms ease down into his stance
                    float r = Smooth(v, 0.1f, 0.45f) * (1f + 0.04f * Mathf.Sin(v * 2f * Mathf.PI * 7f)) * (1f - Smooth(v, armsDownAt, armsDownAt + armsDownLen));
                    // The mouth: eases open (0.15 s), wide for the roar, and shuts as the arms come down.
                    if (jaw != null) jaw.Override = Smooth(v, 0.05f, 0.2f) * (1f - Smooth(v, armsDownAt - 0.05f, armsDownAt + 0.25f));
                    neck.Begin(); head.Begin();
                    Vector3 fw = f.body.forward; fw.y = 0f; fw.Normalize();
                    Vector3 tilt = Vector3.Cross(fw, Vector3.down).normalized;
                    if (neck.bone != null) neck.bone.rotation = Quaternion.AngleAxis(VictoryNeck * r, tilt) * neck.bone.rotation;
                    if (head.bone != null) head.bone.rotation = Quaternion.AngleAxis(VictoryHead * r, tilt) * head.bone.rotation;
                    neck.End(); head.End();
                };
            }
            if (f == fighters[Megaton]) { MegatonDropCam(f); return; }
            // Ease from the two-shot in to a low three-quarter view of his face.
            float k = Smooth(clock - victoryAt, 0.3f, 0.95f); // after the slam's debris has flown past
            float s = f.height / 1.8f;
            Vector3 fwd = f.body.forward; fwd.y = 0f; fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 h = Head(f);
            // (more from the front than before: from the side, the open mouth's inside showed past the corners of his lips)
            Vector3 near = h + (fwd * 3.0f + right * 0.45f + Vector3.down * 0.45f) * s;
            Vector3 nearLook = h + Vector3.down * 0.25f * s;
            Vector3 pos = Vector3.Lerp(cam.transform.position, near, k);
            Vector3 look = Vector3.Lerp(cam.transform.position + cam.transform.forward * focusDist, nearLook, k);
            Cam(pos, look, Mathf.Lerp(46f, 36f, k), Mathf.Lerp(-10f, 0f, k));
        }

        // After Steel Storm, Megaton finishes the Fire King off (Preston: "Megaton shouldn't roar, maybe body slam or
        // do some vicious move to finish off the opponent"): the Megaton Drop. He leaps and drops his whole body on the
        // fallen fighter, shoulder first: the floor cracks, dust, the camera shakes. Then he stands over him, silent,
        // looking down, fists clenched, filmed from the floor beside the beaten fighter so the 9-foot giant towers.
        private const float DropLeap = 0.15f, DropLand = 0.72f, DropRise = 1.2f, DropStand = 1.7f, DropApex = 1.5f;
        private Vector3 dropFrom, dropTo, dropDir, dropVictim;

        private void MegatonDrop(GorillaFighter f)
        {
            var victim = f.opponent;
            dropFrom = f.transform.position; dropFrom.y = 0f;
            dropVictim = victim != null ? victim.transform.position : dropFrom + f.body.forward * 2f; dropVictim.y = 0f;
            dropDir = dropVictim - dropFrom; dropDir.y = 0f;
            if (dropDir.sqrMagnitude < 0.01f) dropDir = f.body.forward;
            dropDir.Normalize();
            // He comes down flat, shoulder first: his feet land this far short, so his shoulder lands on the fallen fighter.
            dropTo = dropVictim - dropDir * 0.68f * f.height;
            string punch = ClipOf(f, "Idle", "FightIdle", "BoxIdle"); // arms tucked in his guard as he dives
            string stand = ClipOf(f, "Idle", "FightIdle", "BoxIdle"); // his stance, steel fists up and clenched, held still (his Victory throws his arms up)
            float plen = Mathf.Max(0.1f, f.anim.Duration(punch, 1f));
            bool landed = false;
            float startPart = -1f;
            snd.PlayAt(clock + DropLeap, IntroSound.Sfx.Whoosh, 1f);
            var hips = new BoneFix(f.Bone("Hips"));
            var spine = new BoneFix(f.Bone("Spine1") ?? f.Bone("Spine"));
            var neck = new BoneFix(f.Bone("Neck"));
            var head = new BoneFix(f.Bone("Head"));
            f.anim.Play(punch, false, 1f, true, 0.1f);
            Quaternion bodyRest = f.body != null ? f.body.localRotation : Quaternion.identity;
            var lfoot = f.Bone("LeftFoot"); var rfoot = f.Bone("RightFoot");
            float restFoot = lfoot != null && rfoot != null ? Mathf.Min(lfoot.position.y, rfoot.position.y) - f.transform.position.y : 0f;
            bend = () =>
            {
                float v = clock - victoryAt;
                Vector3 side = Vector3.Cross(Vector3.up, dropDir);
                f.transform.rotation = Quaternion.LookRotation(dropDir);
                // Across and up, then down hard.
                float a = Mathf.Clamp01((v - DropLeap) / (DropLand - DropLeap));
                // (getting up, he steps in over him)
                Vector3 p = Vector3.Lerp(dropFrom, dropTo, Mathf.SmoothStep(0f, 1f, a)) + dropDir * 0.22f * f.height * Smooth(v, DropRise, DropStand);
                float up = a > 0.5f ? DropApex * (1f - Mathf.Pow((a - 0.5f) / 0.5f, 2f)) // falls hard
                                    : DropApex * (1f - Mathf.Pow(1f - a / 0.5f, 2f));
                if (v < DropLeap || v >= DropLand) up = 0f;
                f.transform.position = p;
                if (f.body != null) f.body.localPosition = Vector3.up * up;
                // The shoulder drop: his whole body tips forward as he flies and turns a shoulder down, so he lands
                // flat on the fallen fighter, shoulder first (Preston: "drop a shoulder to the ground"); he lies
                // there a moment, then pushes himself back up.
                float tip = v < DropLeap ? 0f : v < DropLand ? Mathf.Pow(a, 1.6f) : 1f - Smooth(v, DropRise, DropStand);
                if (f.body != null)
                {
                    Quaternion pitch = Quaternion.AngleAxis(82f * tip, side);
                    if (Vector3.Dot(pitch * Vector3.up, dropDir) < 0f) pitch = Quaternion.AngleAxis(-82f * tip, side);
                    Quaternion roll = Quaternion.AngleAxis(28f * tip, dropDir);
                    f.body.rotation = pitch * roll * Quaternion.LookRotation(dropDir) * bodyRest;
                    if (v > DropStand + 0.05f) f.body.localRotation = bodyRest;
                    // Getting up, his feet stay on the floor (the game's own foot fitting lifts him after he's lain flat).
                    if (v > DropRise && lfoot != null && rfoot != null)
                    {
                        float footY = Mathf.Min(lfoot.position.y, rfoot.position.y);
                        float k = Smooth(v, DropRise, DropRise + 0.25f);
                        f.body.position += Vector3.down * (footY - restFoot) * k;
                    }
                }
                // Arms tucked in his guard through the dive; then he stands over him in it.
                if (v < DropRise)
                {
                    float part = 0.1f;
                    if (f.anim.CurrentClip != punch) f.anim.Play(punch, false, 1f, true, 0.05f);
                    f.anim.Driven = true;
                    f.anim.DrivenPart = part;
                }
                else
                {
                    // (the same clip he dived in: not restarted, since blending from the pose he had lying flat lifted him off the floor)
                    if (startPart < 0f) startPart = 0.1f;
                    if (f.anim.CurrentClip != stand) f.anim.Play(stand, false, 1f, true, 0.2f);
                    f.anim.Driven = true;
                    f.anim.DrivenPart = Mathf.Lerp(startPart, 0.2f, Smooth(v, DropRise, DropStand + 1f)); // barely moving: menacing
                }
                if (!landed && v >= DropLand)
                {
                    landed = true;
                    Vector3 at = dropVictim;
                    GorillaSuperFx.Crater(at, 1.5f);
                    GorillaSuperFx.Ring(at + Vector3.up * 0.05f, SteelGlow, 3.2f, 0.5f);
                    shake = 1.6f; Flash(0.35f); punchAt = clock;
                    snd.HitAt(clock, true);
                    snd.PlayAt(clock, IntroSound.Sfx.Slam, 1.2f);
                    snd.PlayAt(clock + 0.02f, IntroSound.Sfx.ThumpBig, 1.1f);
                    Slow(0.1f, 0.4f);
                }
                {
                }
                // He stays down: lying still at the end of his knockdown.
                if (victim != null && v >= DropLand - 0.1f)
                {
                    string down = victim.anim.Has("KnockDown") ? "KnockDown" : null;
                    if (down != null)
                    {
                        if (victim.anim.CurrentClip != down) victim.anim.Play(down, false, 1f, true, 0.15f);
                        victim.anim.Driven = true;
                        victim.anim.DrivenPart = 0.97f;
                    }
                    victim.transform.position = new Vector3(dropVictim.x, victim.transform.position.y, dropVictim.z);
                }
                // The fallen fighter jolts with the blow.
                if (victim != null && victim.body != null && v >= DropLand && v < DropLand + 0.5f)
                    victim.body.localPosition = Vector3.up * 0.22f * Mathf.Sin(Mathf.Clamp01((v - DropLand) / 0.35f) * Mathf.PI);
                // Leaning into the dive and the hit; then head down, looking at the beaten fighter.
                float lean = 0f; // (the whole body tips now, see above)
                float look = Smooth(v, DropRise, DropStand);
                Vector3 tilt = Vector3.Cross(dropDir, Vector3.down).normalized;
                hips.Begin(); spine.Begin(); neck.Begin(); head.Begin();
                if (hips.bone != null) hips.bone.rotation = Quaternion.AngleAxis(22f * lean, tilt) * hips.bone.rotation;
                if (spine.bone != null) spine.bone.rotation = Quaternion.AngleAxis(14f * lean + 9f * look, tilt) * spine.bone.rotation;
                if (neck.bone != null) neck.bone.rotation = Quaternion.AngleAxis(12f * look, tilt) * neck.bone.rotation;
                if (head.bone != null) head.bone.rotation = Quaternion.AngleAxis(20f * look, tilt) * head.bone.rotation;
                hips.End(); spine.End(); neck.End(); head.End();
            };
        }

        private void MegatonDropCam(GorillaFighter f)
        {
            float v = clock - victoryAt;
            float s = f.height / 1.8f;
            Vector3 side = Vector3.Cross(Vector3.up, dropDir);
            Vector3 mid = (dropFrom + dropVictim) * 0.5f;
            // From low at the side, the whole leap and the hit; then down beside the fallen fighter, looking up at him.
            Vector3 wide = mid + side * 3.7f * s + Vector3.up * 0.3f * s + dropDir * 0.3f * s;
            Vector3 wideLook = mid + Vector3.up * (1.1f + 0.5f * Mathf.Clamp01((v - DropLeap) / 0.3f)) * s;
            // (the fallen fighter at the bottom of the frame, Megaton looming over him)
            Vector3 low = dropVictim + dropDir * 1.3f * s + side * 1.1f * s + Vector3.up * 0.2f * s - dropDir * (v - DropStand) * 0.1f * s;
            Vector3 lowLook = Vector3.Lerp(f.transform.position + Vector3.up * 1.15f * s, dropVictim, 0.22f);
            float k = Smooth(v, DropLand + 0.45f, DropStand + 0.1f);
            float j = Smooth(v, 0f, 0.35f);
            Vector3 pos = Vector3.Lerp(Vector3.Lerp(cam.transform.position, wide, j), low, k);
            Vector3 lk = Vector3.Lerp(Vector3.Lerp(cam.transform.position + cam.transform.forward * focusDist, wideLook, j), lowLook, k);
            Cam(pos, lk, Mathf.Lerp(46f, 50f, k), Mathf.Lerp(-6f, 4f, k));
        }

        // ----- 4. Finale

        private const float FinaleWhip = 2.6f, FinaleTitle = 2.95f, FinaleFight = 5.7f;

        private IEnumerator Finale()
        {
            float start = TFinale;
            yield return Until(start);
            rush = 1f;
            UseSet(IntroSets.Kind.Pit);
            SetStage(0.55f, 0.5f);

            OnlyShow(Gorilla, Hog, Dino, Ninja);
            var g = fighters[Gorilla]; var h = fighters[Hog]; var d = fighters[Dino]; var n = fighters[Ninja];
            h.opponent = g; g.opponent = h; n.opponent = d; d.opponent = n;
            h.ResetFighter(new Vector3(-2.1f, 0f, -0.5f));
            n.ResetFighter(new Vector3(-3.7f, 0f, 1.2f));
            g.ResetFighter(new Vector3(2.4f, 0f, -0.5f));
            d.ResetFighter(new Vector3(4.3f, 0f, 1.5f));
            foreach (var f in fighters) { f.FaceOpponentNow(); brains[f] = None; }
            fightTime = 0f;
            fighting = true;
            rimFollow = true; rimPower = 4f;
            SetLook();
            key.intensity = 1.1f;
            Flash(0.4f);
            // Face-off: from the floor between their feet, the camera rises and pulls back to show all four.
            Shot(t =>
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / FinaleWhip));
                Vector3 pos = Vector3.Lerp(new Vector3(0.1f, 0.3f, -2.3f), new Vector3(0.2f, 2.3f, -10.5f), k);
                Vector3 look = Vector3.Lerp(new Vector3(0.6f, 2.1f, 0f), new Vector3(0.3f, 1.45f, 0.4f), k);
                Cam(pos, look, Mathf.Lerp(46f, 38f, k), Mathf.Lerp(-8f, 0f, k));
            });
            yield return Until(start + FinaleWhip);
            // Whip pan up and away.
            Vector3 wFrom = cam.transform.position;
            Quaternion rFrom = cam.transform.rotation;
            Shot(t =>
            {
                float k = Mathf.Clamp01(t / (FinaleTitle - FinaleWhip));
                k = k * k;
                cam.transform.position = wFrom + Vector3.up * k * 2f;
                cam.transform.rotation = rFrom * Quaternion.Euler(-55f * k, 75f * k, 0f);
                cam.fieldOfView = 38f;
            });
            yield return Until(start + FinaleTitle);
            // The title, over the four of them seen from high above the ring.
            Flash(1f);
            shake = 1.3f;
            ui.GameTitle(0.1f, 0.11f, clock).hideAt = start + FinaleFight - 0.05f;
            SetStage(0.35f, 0.3f);
            Shot(t =>
            {
                Vector3 pos = new Vector3(0.2f - t * 0.15f, 3.3f - t * 0.1f, -10.8f + t * 0.35f);
                Cam(pos, new Vector3(0.3f, 2.75f, 0.5f), 40f, 0f);
                ui.Dim(0.5f);
            });
            yield return Until(start + FinaleFight);
            // FIGHT! Back on the floor, everyone charges.
            ui.Dim(0f);
            Flash(1f);
            shake = 1.6f;
            SetStage(0.75f, 0.6f);
            ui.Words("FIGHT!", new Color(1f, 0.3f, 0.12f), 0.2f, 0f, clock, 2).hideAt = TEnd - 0.2f;
            fightTime = 0f;
            brains[h] = Presses((0.02f, new GorillaCommand { special = -1, worldMove = Vector3.right }), (0.15f, Kick));
            brains[g] = Presses((0.05f, Hammer));
            brains[n] = Presses((0.02f, Swing), (0.3f, Swing));
            brains[d] = Presses((0.02f, Kick));
            Shot(t =>
            {
                Vector3 pos = new Vector3(0.3f, 1.25f, -5.9f + t * 0.5f);
                Cam(pos, new Vector3(0.3f, 1.55f, 0.4f), 54f, 0f);
                float k = Mathf.Clamp01((clock - (TEnd - 1.1f)) / 0.9f);
                ui.Fade(k);
            });
            yield return Until(TEnd);
            fighting = false;
        }

        // ------------------------------------------------------------------ every frame

        private float RealDt => recording ? 1f / recordFps : Time.unscaledDeltaTime;

        private void Update()
        {
            if (done) return;
            clock += RealDt;
            if (skippable && !recording && clock > 0.3f && AnyInput()) { Finish(); return; }
            if (recording && clock > recTo) { Finish(); return; }

            // Speed ramps: slow motion on a hit, then back up to full speed. Frozen = a freeze frame.
            float k = 1f;
            float since = clock - slowAt;
            if (since >= 0f)
            {
                if (since < 0.05f) k = Mathf.Lerp(1f, slowTo, since / 0.05f);
                else if (since < 0.05f + slowHold) k = slowTo;
                else if (since < 0.3f + slowHold) k = Mathf.Lerp(slowTo, 1f, (since - 0.05f - slowHold) / 0.25f);
            }
            Time.timeScale = frozen ? 0f : k * (k >= 0.999f ? rush : 1f);

            if (fighting)
            {
                fightTime += Time.deltaTime;
                foreach (var kv in brains) kv.Key.Tick(kv.Value(fightTime));
            }
            arena.IntroTick();
            shake = Mathf.MoveTowards(shake, 0f, RealDt * 2.2f);
        }

        private void LateUpdate()
        {
            if (done && !recording) return;
            if (recording && frame > 0 && clock - RealDt >= recFrom && (frame - 1) % recStep == 0) SaveFrame(frame - 1);
            frame++;
            if (shot != null) shot(clock - shotStart);
            KeepCameraOut();
            ApplyShake();
            sets.Tick(clock);
            post.focusDistance = focusDist;
            post.focusRange = Mathf.Max(0.6f, focusDist * 0.35f);
            post.dof = dofNow;
            if (rimFollow) FollowRims();
            ui.Tick(clock);
            FadeFlash();
            if (recording && done && !wrote) { wrote = true; StartCoroutine(Wrap()); }
        }

        private bool wrote;
        private float recFrom, recTo = 999f;
        private int recStep = 1;

        private IEnumerator Wrap()
        {
            yield return null; yield return null;
            snd.WriteWav(Path.Combine(RecordFolder, "intro.wav"), clock);
            File.WriteAllText(Path.Combine(RecordFolder, "done.txt"), $"frames {frame - 1} seconds {clock:0.00}\n");
            Debug.Log("INTRO recorded " + (frame - 1) + " frames to " + RecordFolder);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
#endif
        }

        private void OnHit(GorillaFighter victim, float dmg, bool blocked)
        {
            if (!fighting) return;
            // A whoosh just before the hit (placed back in time: the recording mixes all sound at the end),
            // the hit itself, and steel ringing when the sword lands.
            var by = victim.opponent;
            snd.PlayAt(clock - 0.1f, IntroSound.Sfx.Whoosh, 0.55f);
            snd.HitAt(clock, dmg >= 8f);
            if (by != null && by == fighters[Ninja] && blocked) snd.PlayAt(clock, IntroSound.Sfx.Clang, 0.8f); // steel rings only on a block, never on a body
            if (blocked) return;
            if (clock - slowAt > 0.75f) Slow(dmg >= 9f ? 0.12f : 0.2f, dmg >= 9f ? 0.45f : 0.28f);
            shake = Mathf.Max(shake, Mathf.Clamp(dmg / 10f, 0.4f, 1.2f));
            punchAt = clock;
            flash = Mathf.Max(flash, by != null && by == fighters[MetalZinc] ? 0.1f : dmg >= 9f ? 0.45f : 0.2f); // (the Saw Dash hit washed out white)
        }

        private void Slow(float to, float hold) { slowAt = clock; slowTo = to; slowHold = hold; }

        // ------------------------------------------------------------------ camera, lights, flashes

        private Vector3 camPos;
        private float camRoll;
        private float focusDist = 4f, dofNow;

        // Hero shots open wide (an establishing look at the stage), glide in, and keep pushing in until the freeze
        // frame, where the fighter fills about 2/3 of the frame height and the background is soft.
        private GorillaFighter widen;
        private float widenStart;
        private const float WideOpen = 2.5f, WideHero = 1.8f, WideTight = 1.2f;
        private float widenTight = 1.6f; // seconds in when the push-in reaches WideTight: the fighter fills about 2/3 of the frame
        private const float WideRoom = 6.2f; // metres from the middle the wide shots may back off to

        private void Widen(GorillaFighter f, float start, float tightAt = 1.6f) { widen = f; widenStart = start; widenTight = tightAt; }

        private void Cam(Vector3 pos, Vector3 look, float fov, float roll)
        {
            if (widen != null)
            {
                // Opens wide on the stage, glides in, then keeps pushing in until the freeze: a real close-up.
                float e = Smooth(clock - widenStart, 0.2f, 1.4f);
                float k = Mathf.Lerp(WideOpen, WideHero, e);
                k = Mathf.Lerp(k, WideTight, Smooth(clock - widenStart, Mathf.Min(1.0f, widenTight * 0.5f), widenTight));
                Vector3 mid = widen.transform.position + Vector3.up * widen.height * 0.55f;
                Vector3 aim = Vector3.Lerp(look, mid, 0.5f);
                Vector3 far = aim + (pos - look) * k, near = aim + (pos - look);
                // Never back off the edge of the 3D floor (about 7 m round the middle of the set): past it the
                // floor ends mid-street and the picture shows through (Preston: "you can see through the streets",
                // on Speed Zinc's dash, which is filmed from the middle while he runs in from 15 m away).
                float r = new Vector2(far.x, far.z).magnitude;
                if (r > WideRoom)
                {
                    float lo = 0f, hi = 1f;
                    for (int i = 0; i < 12; i++)
                    {
                        float m = (lo + hi) * 0.5f;
                        Vector3 p = Vector3.Lerp(near, far, m);
                        if (new Vector2(p.x, p.z).magnitude > WideRoom) hi = m; else lo = m;
                    }
                    far = Vector3.Lerp(near, far, new Vector2(near.x, near.z).magnitude > WideRoom ? 0f : lo);
                }
                pos = far;
                pos.y = Mathf.Max(pos.y, 0.3f);
                look = aim;
            }
            Vector3 dir = look - pos;
            if (dir.sqrMagnitude < 1e-6f) dir = Vector3.forward;
            cam.transform.position = pos;
            cam.transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, roll);
            // A quick push-in when a hit lands.
            float since = clock - punchAt;
            float punch = since >= 0f && since < 0.6f ? (1f - Mathf.Exp(-30f * since)) * Mathf.Exp(-6f * since) : 0f;
            cam.fieldOfView = fov * (1f - 0.12f * punch);
            camPos = pos; camRoll = roll;
            focusDist = Vector3.Distance(pos, look);
        }

        /// Never let the camera end up inside a fighter: push it out to the side.
        private void KeepCameraOut()
        {
            if (!fighting) return;
            Vector3 c = cam.transform.position;
            foreach (var f in brains.Keys)
            {
                Vector3 p = f.transform.position;
                if (c.y > p.y + f.height * 1.15f) continue;
                float r = f.Radius * 2.4f + 0.25f;
                Vector3 d = c - p; d.y = 0f;
                float m = d.magnitude;
                if (m < r) c += (m > 1e-3f ? d / m : -cam.transform.forward) * (r - m);
            }
            cam.transform.position = c;
        }

        private void ApplyShake()
        {
            if (shake <= 0.001f) return;
            float t = clock * 26f;
            float a = shake * shake;
            Vector3 off = cam.transform.right * (Mathf.PerlinNoise(t, 0.3f) * 2f - 1f) + cam.transform.up * (Mathf.PerlinNoise(0.7f, t) * 2f - 1f);
            cam.transform.position += off * a * 0.07f;
            cam.transform.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, (Mathf.PerlinNoise(t * 0.8f, 5f) * 2f - 1f) * a * 2.2f);
        }

        private float flash;

        /// A white flash over the picture that fades out by itself.
        private void Flash(float a) => flash = Mathf.Max(flash, a);

        private void FadeFlash()
        {
            ui.Flash(flash);
            flash = Mathf.MoveTowards(flash, 0f, RealDt * 4.5f);
        }

        private void SetLights(float k, float a, float b, float f) { key.intensity = k; rimA.intensity = a; rimB.intensity = b; fill.intensity = f; }

        /// Key light from the front, two rim lights from behind, all on the fighter.
        private void AimLights(GorillaFighter f, Vector3 at)
        {
            float s = f.height / 1.8f;
            Vector3 front = cam.transform.position - at; front.y = 0f; front = front.sqrMagnitude > 1e-4f ? front.normalized : Vector3.back;
            Vector3 right = Vector3.Cross(Vector3.up, front);
            Place(key, at + (front * 2.6f - right * 1.5f + Vector3.up * 1.6f) * s, at, 30f);
            Place(rimA, at + (-front * 2.2f + right * 1.8f + Vector3.up * 1.7f) * s, at, 32f);
            Place(rimB, at + (-front * 2.2f - right * 1.9f + Vector3.up * 1.2f) * s, at, 32f);
            fill.transform.position = at + (front * 1.6f + Vector3.down * 0.7f) * s;
            fill.range = 4f * s;
        }

        private static void Place(Light l, Vector3 pos, Vector3 at, float angle)
        {
            l.transform.position = pos;
            l.transform.rotation = Quaternion.LookRotation(at - pos);
            l.spotAngle = angle;
            l.range = Vector3.Distance(pos, at) * 2.2f;
        }

        /// In the fight shots the rim lights stay behind the fighters from wherever the camera is.
        private void FollowRims()
        {
            Vector3 mid = Vector3.zero; int n = 0;
            foreach (var f in brains.Keys) { mid += Chest(f); n++; }
            if (n == 0) return;
            mid /= n;
            Vector3 front = cam.transform.position - mid; front.y = 0f; front = front.sqrMagnitude > 1e-4f ? front.normalized : Vector3.back;
            Vector3 right = Vector3.Cross(Vector3.up, front);
            Place(rimA, mid + -front * 3.2f + right * 2.6f + Vector3.up * 2.6f, mid, 55f);
            Place(rimB, mid + -front * 3.2f - right * 2.6f + Vector3.up * 2.2f, mid, 55f);
            Place(key, mid + front * 4f + right * 1.5f + Vector3.up * 3f, mid, 50f);
            rimA.intensity = rimB.intensity = rimPower;
        }

        // ------------------------------------------------------------------ fighters

        private static Vector3 Head(GorillaFighter f)
        {
            var b = f.Bone("Head");
            return b != null ? b.position : f.transform.position + Vector3.up * f.height * 0.9f;
        }

        private static Vector3 Chest(GorillaFighter f)
        {
            var b = f.Bone("Spine2");
            return b != null ? b.position : f.transform.position + Vector3.up * f.height * 0.65f;
        }

        /// Puts one fighter in the middle of the ring, facing the camera side.
        private static void PlaceHero(GorillaFighter f)
        {
            f.opponent = null;
            f.ResetFighter(Vector3.zero);
            f.body.rotation = Quaternion.LookRotation(Vector3.back);
            if (f.pose != null) f.pose.facing = Vector3.back;
        }

        /// The ones not in this shot wait far off stage.
        private void OnlyShow(params int[] ids)
        {
            for (int i = 0; i < FighterCount; i++)
            {
                if (Array.IndexOf(ids, i) >= 0) continue;
                fighters[i].opponent = null;
                fighters[i].transform.position = new Vector3(500f + i * 20f, 0f, 0f);
            }
        }

        // ------------------------------------------------------------------ the end

        private void Finish()
        {
            if (done) return;
            done = true;
            StopAllCoroutines();
            Time.timeScale = 1f;
            ui.Fade(1f);
            ui.ClearCards();
            if (!recording) snd.Stop(0.4f);
            Finished?.Invoke();
            if (!string.IsNullOrEmpty(nextScene)) UnityEngine.SceneManagement.SceneManager.LoadScene(nextScene);
        }

        private void SaveFrame(int index)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(recordWidth, recordHeight, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, recordWidth, recordHeight), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(RecordFolder, $"f{index:00000}.jpg"), tex.EncodeToJPG(94));
            Destroy(tex);
        }

        private static bool AnyInput()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) return true;
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame) return true;
            return false;
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (UnityEngine.Input.anyKeyDown) return true;
            for (int i = 0; i < UnityEngine.Input.touchCount; i++) if (UnityEngine.Input.GetTouch(i).phase == TouchPhase.Began) return true;
            return false;
#else
            return false;
#endif
        }
    }
}
