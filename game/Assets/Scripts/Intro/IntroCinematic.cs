using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Bubba.Gorilla;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Bubba.Intro
{
    /// The game's action-movie intro, made in the engine with the real fighters, moves and effects:
    ///   1. Cold open: darkness, a rumble, flashes of each fighter.
    ///   2. A hero close-up for each fighter: slow push-in, a move in slow motion, freeze frame, name card.
    ///      Jacke Nelson, the boss, comes last.
    ///   3. A fast fight montage: real hits and hit reactions, speed ramps on every impact, a super.
    ///   4. Face-off, whip to the title, FIGHT!, fade to black.
    /// About 44 seconds. Any key or tap skips it (Finished fires either way). It isn't hooked into
    /// the start of the game yet: open Assets/Scenes/Intro.unity and press Play to watch it.
    ///
    /// Menu Bubba > Record Intro Frames films it to 1920x1080 JPG frames plus a WAV soundtrack.
    [DefaultExecutionOrder(-100)]
    public class IntroCinematic : MonoBehaviour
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

        // Roster order in GorillaArena: 0 Jacke Nelson (gorilla), 1 Speed Zinc (hedgehog), 2 Intaragias (dino), 3 Phantom Warrior.
        private const int Gorilla = 0, Hog = 1, Dino = 2, Ninja = 3;
        private static readonly Color[] Colors =
        {
            new Color(1f, 0.68f, 0.12f),   // Jacke Nelson: gold
            new Color(0.15f, 0.55f, 1f),   // Speed Zinc: electric blue
            new Color(0.45f, 0.9f, 0.15f), // Intaragias: venom green
            new Color(0.85f, 0.08f, 0.1f), // Phantom Warrior: blood red
        };

        // The timeline, in film seconds.
        private const float HeroLen = 4.6f, BossLen = 6f;
        private const float T1 = 3.6f, T2 = T1 + HeroLen, T3 = T2 + HeroLen, TBoss = T3 + HeroLen, TMontage = TBoss + BossLen, TFinale = TMontage + 13.2f, TEnd = TFinale + 7.4f;

        private GorillaArena arena;
        private readonly GorillaFighter[] fighters = new GorillaFighter[4];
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
        private RenderTexture rt;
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
            cam.farClipPlane = 200f;
            QualitySettings.shadowDistance = 30f;
            QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
            QualitySettings.antiAliasing = recording ? 8 : QualitySettings.antiAliasing;

            ui = IntroOverlay.Create(cam);
            snd = gameObject.AddComponent<IntroSound>();

            Vector3 away = new Vector3(500f, 0f, 0f);
            for (int i = 0; i < 4; i++)
            {
                fighters[i] = arena.IntroFighter(i, away + Vector3.right * i * 20f);
                var f = fighters[i];
                if (f == null) { Debug.LogError("Intro: couldn't build fighter " + i); enabled = false; return; }
                f.GotHit += OnHit;
                f.SuperImpact += (who, at, size, color) => { superLanded = true; rush = 1f; Slow(0.12f, 0.6f); shake = 1.2f; Flash(0.6f); punchAt = clock; snd.HitAt(clock, true); };
                f.SuperSlowMo += (s, sec) => { }; // the intro does its own slow motion
            }

            key = MakeLight("Key", LightType.Spot, new Color(1f, 0.86f, 0.7f), true);
            rimA = MakeLight("Rim A", LightType.Spot, Color.white, false);
            rimB = MakeLight("Rim B", LightType.Spot, new Color(0.55f, 0.7f, 1f), false);
            fill = MakeLight("Fill", LightType.Point, new Color(0.4f, 0.45f, 0.6f), false);
            embers = Embers();
            UseArena(ArenaKind.BoxingRing);

            if (recording)
            {
                Directory.CreateDirectory(RecordFolder);
                Time.captureFramerate = recordFps;
                rt = new RenderTexture(recordWidth, recordHeight, 24) { antiAliasing = 8 };
                cam.targetTexture = rt;
                ui.view.targetTexture = rt;
            }

            Cues();
            snd.Build(TEnd + 1f);
            if (!recording) snd.Play();
            ui.Bars(1f);
            ui.Fade(0f);
            StartCoroutine(Run());
        }

        private Light MakeLight(string name, LightType type, Color c, bool shadows)
        {
            var l = new GameObject("Intro " + name).AddComponent<Light>();
            l.type = type; l.color = c; l.intensity = 0f; l.range = 14f; l.spotAngle = 42f;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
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

        private void UseArena(ArenaKind kind)
        {
            arena.IntroArena(kind);
            stageLights.Clear();
            foreach (var l in arena.IntroStage.GetComponentsInChildren<Light>()) stageLights.Add((l, l.intensity));
            ambSky = RenderSettings.ambientSkyColor; ambEq = RenderSettings.ambientEquatorColor; ambGround = RenderSettings.ambientGroundColor;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = arena.IntroStage.sky;
            SetStage(stageLight, ambient);
        }

        /// Dims the stage's own lights and the ambient light (1 = as in a fight).
        private void SetStage(float lights, float amb)
        {
            stageLight = lights; ambient = amb;
            foreach (var (l, p) in stageLights) if (l != null) l.intensity = p * lights;
            RenderSettings.ambientSkyColor = ambSky * amb; RenderSettings.ambientEquatorColor = ambEq * amb; RenderSettings.ambientGroundColor = ambGround * amb;
        }

        /// The music cues, matched to the timeline.
        private void Cues()
        {
            snd.Add(IntroSound.Cue.Rumble, 0f, T1 + 0.4f, 1f);
            foreach (var t in new[] { 0.35f, 1.6f, 1.95f }) snd.Add(IntroSound.Cue.Boom, t, 1f, 0.9f);
            snd.Add(IntroSound.Cue.Boom, 3.05f, 1f, 1.3f);
            snd.Add(IntroSound.Cue.Riser, 2.3f, T1 - 2.3f, 1f);
            foreach (var h in new[] { T1, T2, T3 })
            {
                snd.Add(IntroSound.Cue.BigBoom, h, 1f, 0.8f);
                for (int i = 1; i < 6; i++) snd.Add(IntroSound.Cue.Taiko, h + i * 0.4f, 1f, i % 2 == 1 ? 0.8f : 0.55f);
                snd.Add(IntroSound.Cue.Whoosh, h + HeroFreeze - 0.55f, 0.6f, 0.8f);
                snd.Add(IntroSound.Cue.Braam, h + HeroFreeze, 1.6f, 1f);
                snd.Add(IntroSound.Cue.Boom, h + HeroFreeze, 1f, 1f);
                snd.Add(IntroSound.Cue.Whoosh, h + HeroLen - 0.45f, 0.45f, 0.6f);
            }
            // The boss: lights slam on one by one, a heartbeat, then the big reveal.
            snd.Add(IntroSound.Cue.Rumble, TBoss, BossFreeze + 0.2f, 0.8f);
            foreach (var t in BossLightsOn) snd.Add(IntroSound.Cue.Boom, TBoss + t, 1f, 1.1f);
            for (int i = 0; i < 3; i++) snd.Add(IntroSound.Cue.Heartbeat, TBoss + 2.2f + i * 0.55f, 1f, 0.9f);
            snd.Add(IntroSound.Cue.Riser, TBoss + 2.4f, BossFreeze - 2.4f, 1.1f);
            snd.Add(IntroSound.Cue.BossBraam, TBoss + BossFreeze, 2.2f, 1.2f);
            snd.Add(IntroSound.Cue.BigBoom, TBoss + BossFreeze, 1f, 1.2f);
            // Fight montage.
            snd.Add(IntroSound.Cue.Beat, TMontage, TFinale - TMontage, 0.95f);
            snd.Add(IntroSound.Cue.Crash, TMontage, 1f, 0.8f);
            // Finale.
            snd.Add(IntroSound.Cue.Rumble, TFinale, 4.4f, 0.9f);
            snd.Add(IntroSound.Cue.Riser, TFinale + 0.6f, FinaleWhip - 0.6f, 1.2f);
            snd.Add(IntroSound.Cue.Whoosh, TFinale + FinaleWhip - 0.15f, 0.4f, 1f);
            snd.Add(IntroSound.Cue.BigBoom, TFinale + FinaleTitle, 1f, 1.3f);
            snd.Add(IntroSound.Cue.BossBraam, TFinale + FinaleTitle, 2.6f, 1f);
            snd.Add(IntroSound.Cue.BigBoom, TFinale + FinaleFight, 1f, 1.4f);
            snd.Add(IntroSound.Cue.Crash, TFinale + FinaleFight, 1f, 1f);
        }

        // ------------------------------------------------------------------ the film

        private IEnumerator Run()
        {
            yield return ColdOpen();
            yield return Hero(Hog, T1, "BoxIdle", "FlyingKnee", 0.0f, 0.32f, 1f, true);
            yield return Hero(Dino, T2, "BoxIdle", "RoarMutant", 0.0f, 0.14f, 1f, false);
            yield return Hero(Ninja, T3, "SwordGuard", "SwordHeavy", 0.0f, 0.43f, 1f, false);
            yield return Boss();
            yield return Montage();
            yield return Finale();
            Finish();
        }

        private IEnumerator Until(float t) { while (clock < t) yield return null; }

        private void Shot(Action<float> place) { shot = place; shotStart = clock; }

        // ----- 1. Cold open

        private IEnumerator ColdOpen()
        {
            SetStage(0f, 0.05f);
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
                if (i == 0) ui.Words("FOUR FIGHTERS.", new Color(0.92f, 0.92f, 0.92f), 0.05f, 0f, 0.75f, 0).hideAt = 1.5f;
                if (i == 2) ui.Words("ONE CHAMPION.", new Color(0.92f, 0.92f, 0.92f), 0.05f, 0f, 2.25f, 0).hideAt = 2.95f;
                yield return Until(at + 0.32f);
                ui.Fade(1f); // back to black
                SetLights(0f, 0f, 0f, 0f);
            }
            yield return Until(T1);
            ui.Fade(0f);
        }

        // ----- 2. Hero close-ups

        private const float HeroFreeze = 2.85f;

        private IEnumerator Hero(int who, float start, string idle, string move, float pFrom, float pFreeze, float speed, bool flip)
        {
            var f = fighters[who];
            OnlyShow(who);
            PlaceHero(f);
            SetStage(0.2f, 0.4f);
            embers.gameObject.SetActive(true);
            f.anim.Play(idle, true);
            float s = f.height / 1.8f;
            int side = who == Ninja ? -1 : 1;
            Flash(0.8f);
            shake = 0.5f;

            // The move plays at normal speed, then slows to a crawl, and freezes at its peak exactly on HeroFreeze.
            float len = f.anim.Length(move);
            float rate = speed / Mathf.Max(0.05f, len);
            const float slowK = 0.22f, slowFor = 0.75f;
            float moveAt = HeroFreeze - slowFor - (pFreeze - pFrom - rate * slowK * slowFor) / rate;
            float p = pFrom;
            bool started = false;
            IntroOverlay.Card card = null;
            Vector3 look = Head(f);
            Shot(t =>
            {
                Vector3 head = Head(f), chest = Chest(f);
                float push = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / HeroFreeze));
                float drift = Mathf.Max(0f, t - HeroFreeze);
                Vector3 from = new Vector3(side * 1.2f, -0.35f, -3.7f) * s, to = new Vector3(side * 0.75f, -0.2f, -2.3f) * s;
                if (flip) to = new Vector3(side * 1.0f, -0.45f, -3.2f) * s; // a flip needs room
                Vector3 off = Vector3.Lerp(from, to, push) + new Vector3(side * -0.05f, 0.02f, 0.08f) * drift * s;
                look = Vector3.Lerp(look, Vector3.Lerp(chest, head, who == Dino ? 0.85f : 0.55f), 1f - Mathf.Exp(-10f * RealDt));
                Vector3 basePos = new Vector3(0f, head.y, 0f);
                if (flip) basePos.y = 1.75f * s; // don't follow the flip up and down: let it fly through the frame
                Cam(basePos + off, look, Mathf.Lerp(34f, 28f, push), side * Mathf.Lerp(2f, -3f, push));
                AimLights(f, chest);
            });
            SetLights(2.5f, 4.6f, 3.4f, 0.6f);
            rimA.color = Colors[who];

            while (clock < start + HeroLen)
            {
                float t = clock - start;
                if (!started && t >= moveAt)
                {
                    started = true;
                    f.anim.Play(move, false, 1f, true, 0.12f);
                    f.anim.Driven = true;
                    if (flip) f.pose.airborne = true;
                }
                if (started && !frozen)
                {
                    float k = t < HeroFreeze - slowFor ? 1f : slowK;
                    p += rate * k * RealDt;
                    f.anim.DrivenPart = Mathf.Min(p, 1f);
                }
                if (!frozen && t >= HeroFreeze)
                {
                    frozen = true;
                    Flash(1f);
                    shake = 0.9f;
                    punchAt = clock;
                    var def = arena.roster[who];
                    card = ui.NameCard(def.displayName.ToUpper(), "THE " + def.role, Colors[who], clock, false);
                    card.hideAt = start + HeroLen - 0.05f;
                    rimA.intensity *= 1.4f;
                }
                yield return null;
            }
            frozen = false;
            f.anim.Driven = false;
            f.pose.airborne = false;
        }

        // ----- The boss reveal

        private static readonly float[] BossLightsOn = { 0.35f, 0.95f, 1.6f };
        private const float BossFreeze = 4.25f;

        private IEnumerator Boss()
        {
            var f = fighters[Gorilla];
            OnlyShow(Gorilla);
            PlaceHero(f);
            SetStage(0f, 0.04f);
            embers.gameObject.SetActive(true);
            SetLights(0f, 0f, 0f, 0f);
            f.anim.Play("FightIdle", true);
            float s = f.height / 1.8f;
            const string move = "Victory"; // both fists up, chest out
            float len = f.anim.Length(move), rate = 1f / Mathf.Max(0.05f, len);
            const float pFrom = 0.0f, pFreeze = 0.2f, slowK = 0.25f, slowFor = 1f;
            float moveAt = BossFreeze - slowFor - (pFreeze - pFrom - rate * slowK * slowFor) / rate;
            float p = pFrom;
            bool started = false;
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
            rimA.color = Colors[Gorilla];
            int lightsOn = 0;
            while (clock < start + BossLen)
            {
                float t = clock - start;
                // The lights slam on one at a time: gold rim, blue rim, then the key light and the stage.
                while (lightsOn < BossLightsOn.Length && t >= BossLightsOn[lightsOn])
                {
                    lightsOn++;
                    shake = 0.5f;
                    Flash(0.25f);
                    if (lightsOn == 1) rimA.intensity = 5f;
                    if (lightsOn == 2) rimB.intensity = 3.6f;
                    if (lightsOn == 3) { key.intensity = 1.3f; fill.intensity = 0.4f; SetStage(0.12f, 0.25f); }
                }
                if (!started && t >= moveAt)
                {
                    started = true;
                    f.anim.Play(move, false, 1f, true, 0.2f);
                    f.anim.Driven = true;
                }
                if (started && !frozen)
                {
                    p += rate * (t < BossFreeze - slowFor ? 1f : slowK) * RealDt;
                    f.anim.DrivenPart = Mathf.Min(p, 1f);
                }
                if (!frozen && t >= BossFreeze)
                {
                    frozen = true;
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
            f.anim.Driven = false;
        }

        // ----- 3. Fight montage

        private IEnumerator Montage()
        {
            embers.gameObject.SetActive(false);
            float t0 = TMontage;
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
            yield return Fight(t0 + 6.3f, 1.4f, ArenaKind.BoxingRing, Hog, Gorilla, Presses((0.05f, Swing), (0.25f, Swing), (0.45f, Heavy)), None,
                (a, b, t) => Low(a, b, 1, -10f, t));
            // Intaragias bites Phantom Warrior and spins him round.
            yield return Fight(t0 + 7.7f, 1.3f, ArenaKind.BoxingRing, Dino, Ninja, Presses((0.05f, Heavy)), None,
                (a, b, t) => Wide(a, b, -1, -6f, t));
            // Jacke Nelson's super, Canopy Crash, on Phantom Warrior.
            yield return Fight(t0 + 9f, TFinale - (t0 + 9f), ArenaKind.BoxingRing, Gorilla, Ninja, Presses((0.05f, Super)), None,
                (a, b, t) => SuperCam(a, b, t), superReady: true);
            fighting = false;
            brains.Clear();
        }

        private static GorillaCommand Swing => new GorillaCommand { special = -1, swing = true };
        private static GorillaCommand Heavy => new GorillaCommand { special = -1, heavy = true };
        private static GorillaCommand Kick => new GorillaCommand { special = -1, kick = true };
        private static GorillaCommand Hammer => new GorillaCommand { special = -1, hammer = true };
        private static GorillaCommand Super => new GorillaCommand { special = -1, super = true };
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

        private IEnumerator Fight(float start, float len, ArenaKind kind, int a, int b, Func<float, GorillaCommand> brainA, Func<float, GorillaCommand> brainB, Action<GorillaFighter, GorillaFighter, float> camera, bool superReady = false)
        {
            yield return Until(start);
            var A = fighters[a]; var B = fighters[b];
            if (arena.IntroStage.kind != kind) UseArena(kind);
            SetStage(0.6f, 0.6f);
            OnlyShow(a, b);
            A.opponent = B; B.opponent = A;
            float gap = A.Radius + B.Radius + 0.9f * Mathf.Max(1f, A.scale);
            A.ResetFighter(new Vector3(-gap / 2f, 0f, 0f));
            B.ResetFighter(new Vector3(gap / 2f, 0f, 0f));
            A.FaceOpponentNow(); B.FaceOpponentNow();
            if (superReady) A.FillSpecial();
            brains.Clear();
            brains[A] = brainA; brains[B] = brainB;
            fightTime = 0f;
            fighting = true;
            rimFollow = true; rimPower = 3.4f;
            rimA.color = Colors[a]; rimB.color = Colors[b];
            key.intensity = 0.6f; fill.intensity = 0f;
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
            float d = Mathf.Max(6f, span * 2.3f + 4.5f) * (second ? 0.85f : 1f);
            // The long flight up and back down plays fast (a speed ramp); the slam itself goes slow.
            rush = Mathf.Max(ca.y, cb.y) > 3.2f && !superLanded ? 2.4f : 1f;
            spanD = t < 0.05f ? d : Mathf.Lerp(spanD, d, 1f - Mathf.Exp(-5f * RealDt));
            float yaw = (second ? 35f : -25f) + t * (second ? 6f : -5f);
            Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Vector3 pos = focus - dir * spanD + Vector3.up * (second ? -1.2f : 0.6f);
            pos.y = Mathf.Max(pos.y, 0.4f);
            Cam(pos, focus, 46f, second ? -10f : 5f);
        }

        // ----- 4. Finale

        private const float FinaleWhip = 2.6f, FinaleTitle = 2.95f, FinaleFight = 5.7f;

        private IEnumerator Finale()
        {
            float start = TFinale;
            yield return Until(start);
            rush = 1f;
            UseArena(ArenaKind.BoxingRing);
            SetStage(0.55f, 0.5f);
            embers.gameObject.SetActive(true);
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
            rimA.color = Colors[Gorilla]; rimB.color = Colors[Hog];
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
            ui.Words("BUBBA'S", new Color(1f, 0.8f, 0.25f), 0.07f, 0.2f, clock, 1).hideAt = start + FinaleFight - 0.05f;
            ui.Words("FIGHTING GAME", Color.white, 0.135f, 0.07f, clock, 1).hideAt = start + FinaleFight - 0.05f;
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
            if (recording && frame > 0) SaveFrame(frame - 1);
            frame++;
            if (shot != null) shot(clock - shotStart);
            KeepCameraOut();
            ApplyShake();
            if (rimFollow) FollowRims();
            ui.Tick(clock);
            FadeFlash();
            if (recording && done && !wrote) { wrote = true; StartCoroutine(Wrap()); }
        }

        private bool wrote;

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
            snd.HitAt(clock, dmg >= 8f);
            if (blocked) return;
            if (clock - slowAt > 0.75f) Slow(dmg >= 9f ? 0.12f : 0.2f, dmg >= 9f ? 0.45f : 0.28f);
            shake = Mathf.Max(shake, Mathf.Clamp(dmg / 10f, 0.4f, 1.2f));
            punchAt = clock;
            flash = Mathf.Max(flash, dmg >= 9f ? 0.45f : 0.2f);
        }

        private void Slow(float to, float hold) { slowAt = clock; slowTo = to; slowHold = hold; }

        // ------------------------------------------------------------------ camera, lights, flashes

        private Vector3 camPos;
        private float camRoll;

        private void Cam(Vector3 pos, Vector3 look, float fov, float roll)
        {
            Vector3 dir = look - pos;
            if (dir.sqrMagnitude < 1e-6f) dir = Vector3.forward;
            cam.transform.position = pos;
            cam.transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, roll);
            // A quick push-in when a hit lands.
            float since = clock - punchAt;
            float punch = since >= 0f && since < 0.6f ? (1f - Mathf.Exp(-30f * since)) * Mathf.Exp(-6f * since) : 0f;
            cam.fieldOfView = fov * (1f - 0.12f * punch);
            camPos = pos; camRoll = roll;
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
            for (int i = 0; i < 4; i++)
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
