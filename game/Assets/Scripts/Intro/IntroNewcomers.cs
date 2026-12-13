using System;
using System.Collections;
using Bubba.Gorilla;
using UnityEngine;

namespace Bubba.Intro
{
    /// The four newest fighters' close-ups, after Phantom Warrior's and before the boss: each a short
    /// burst of action, then the freeze frame with the name card, like the others.
    ///   Fire King draws the lava sword off his back and chops it into the floor: lava erupts.
    ///   Chrome Sea floats in fast, low over the floor (her Tide Dash), and stops in a splash of chrome.
    ///   Megaton, seen from low down so he towers over the camera: a Piston Punch, then both fists into the floor.
    ///   Ice Queen, at the night shrine: a Frost Bolt from her hand, then Glacier Spikes: a downward palm blast and a line of
    ///   ice spikes bursts out across a patch of frost (palm strikes, never kicks: her gown hides her legs).
    public partial class IntroCinematic
    {
        private const float NewFreeze = 1.6f; // film seconds into each new close-up when it freezes

        private static readonly Color LavaGlow = new Color(1f, 0.4f, 0.05f);
        private static readonly Color ChromeGlow = new Color(0.55f, 0.95f, 1f);
        private static readonly Color SteelGlow = new Color(0.8f, 0.85f, 0.95f);
        private static readonly Color IceGlow = new Color(0.65f, 0.9f, 1f);

        /// Fire King's and the Phantom Mask's swords are their own models: 1 in the hand, 0 on the back, -1 as the fight says.
        private static void SwordIn(GorillaFighter f, int force)
        {
            var s = f != null ? f.GetComponentInChildren<GorillaHeldSword>() : null;
            if (s != null) s.force = force;
        }

        private static string ClipOf(GorillaFighter f, params string[] names)
        {
            foreach (var n in names) if (f.anim.Has(n)) return n;
            return names[names.Length - 1];
        }

        /// Plays a clip that the shot then poses by hand (DrivenPart, 0 to 1 through the clip).
        private static void Drive(GorillaFighter f, string clip, float blend = 0.12f)
        {
            f.anim.Play(clip, false, 1f, true, blend);
            f.anim.Driven = true;
            f.anim.DrivenPart = 0f;
        }

        private void NewHeroSetup(GorillaFighter f, int who, IntroSets.Kind set, float freeze = NewFreeze)
        {
            OnlyShow(who);
            PlaceHero(f);
            Widen(f, clock, freeze);
            SetStage(0.2f, 0.4f);
            UseSet(set); sets.SetLevel(0.85f);
            f.anim.Play(ClipOf(f, "FightIdle", "BoxIdle", "Idle"), true);
            Flash(0.3f); // a 2-frame flash on the cut (0.8 washed the whole first second out to white)
            shake = 0.5f;
            SetLights(2.5f, 4.6f, 3.4f, 0.6f);
            SetLook();
        }

        private IEnumerator NewHeroLoop(GorillaFighter f, int who, float start, Action<float> act, float len = NewLen, float freeze = NewFreeze)
        {
            while (clock < start + len)
            {
                float t = clock - start;
                if (!frozen) act(t);
                if (!frozen && t >= freeze) FreezeCard(who, start + len);
                yield return null;
            }
            frozen = false;
            f.anim.Driven = false;
            f.transform.position = Vector3.zero;
            SwordIn(f, -1);
            // Rings, flashes and flames were frozen with the freeze frame: clear them before the next shot.
            foreach (var fx in FindObjectsByType<GorillaSuperFx>(FindObjectsSortMode.None)) Destroy(fx.gameObject);
            foreach (var ps in temp) if (ps != null) Destroy(ps.gameObject);
            temp.Clear();
            foreach (var g in tempGo) if (g != null) Destroy(g);
            tempGo.Clear();
        }

        private readonly System.Collections.Generic.List<ParticleSystem> temp = new System.Collections.Generic.List<ParticleSystem>();
        private readonly System.Collections.Generic.List<GameObject> tempGo = new System.Collections.Generic.List<GameObject>();

        /// Megaton's super at this size: the power-up glow and the white flash balls cover him, so they're removed.
        /// (They used to be swapped for small rings facing the camera; seen edge-on, a ring's white core read as an egg on the floor.)
        private IEnumerator NoFlashBlobs(float from, float to)
        {
            while (clock < to)
            {
                if (clock >= from)
                    foreach (var fx in FindObjectsByType<GorillaSuperFx>(FindObjectsSortMode.None))
                    {
                        string n = fx.gameObject.name;
                        if (n != "Super flash" && n != "Super aura") continue;
                        Destroy(fx.gameObject);
                    }
                yield return null;
            }
        }

        /// The game's block of ice reads as a white slab at this size, under the bloom: here it's clear, pale blue ice.
        private IEnumerator ClearIce(GorillaFighter f, float from, float to)
        {
            while (clock < to)
            {
                if (clock >= from)
                    foreach (Transform c in f.transform)
                        if (c.name == "Ice block")
                        {
                            var r = c.GetComponent<Renderer>();
                            if (r != null && r.sharedMaterial.name != "Intro ice") r.material = IceGlass(0.16f);
                        }
                yield return null;
            }
        }

        private static Material IceGlass(float alpha)
        {
            return new Material(Shader.Find("Sprites/Default")) { name = "Intro ice", color = new Color(0.42f, 0.72f, 1f, alpha) };
        }

        /// During Chrome Sea's montage dash: no big flash spheres or thick streaks (they turned Intaragias white),
        /// just thin cyan water streaks behind her and a small ring on each hit.
        private IEnumerator SoftTideDash(float from, float to, int who = ChromeSea)
        {
            var f = fighters[who];
            Color glow = who == MetalZinc ? SparkColor : ChromeGlow;
            Vector3 last = f.transform.position;
            while (clock < to)
            {
                if (clock >= from)
                {
                    foreach (var fx in FindObjectsByType<GorillaSuperFx>(FindObjectsSortMode.None))
                    {
                        string n = fx.gameObject.name;
                        if (n == "Super flash" || n == "Super aura" || (n == "Super streak" && fx.transform.localScale.x > 0.12f))
                        {
                            if (n == "Super flash" && who != MetalZinc) GorillaSuperFx.Ring(new Vector3(fx.transform.position.x, 0.04f, fx.transform.position.z), glow, 0.18f, 0.5f);
                            Destroy(fx.gameObject);
                        }
                    }
                    // Metal Zinc's saw sparks (the game's slash marks) sit right in front of the camera here and bloom
                    // into one white blob: smaller and orange instead, once each.
                    if (who == MetalZinc)
                        foreach (var cut in FindObjectsByType<GorillaSlash>(FindObjectsSortMode.None))
                            if (cut.name == "Sword cut") { cut.name = "Intro saw spark"; cut.transform.localScale *= 0.45f; }
                    Vector3 p = f.transform.position;
                    if ((p - last).magnitude > 0.05f && Time.frameCount % 2 == 0)
                    {
                        Vector3 back = (last - p).normalized * 1.0f;
                        for (int i = -1; i <= 1; i += 2)
                        {
                            Vector3 a = p + Vector3.up * (0.55f + 0.25f * i) * f.height / 1.68f;
                            GorillaSuperFx.Streak(a, a + back, glow, 0.03f, 0.2f);
                        }
                    }
                    last = p;
                }
                yield return null;
            }
        }

        // ----- Fire King

        private IEnumerator FireKingHero()
        {
            var f = fighters[FireKing];
            float start = TNew, s = f.height / 1.8f;
            NewHeroSetup(f, FireKing, IntroSets.Kind.Pit);
            SwordIn(f, 0); // starts on his back
            Shot(HeroCam(f, 1, NewFreeze, new Vector3(1.6f, -0.6f, -4.3f), new Vector3(1.15f, -0.45f, -3.1f), 0.5f, 38f, 33f));
            var tip = f.Bone("SwordTip"); var hand = f.Bone("RightHand");
            string draw = ClipOf(f, "SwordPowerUp", "SwordGuard"), chop = ClipOf(f, "SwordHeavy", "SwordChop");
            int step = 0;
            yield return NewHeroLoop(f, FireKing, start, t =>
            {
                if (step == 0 && t >= 0.12f) { step = 1; Drive(f, draw); snd.PlayAt(clock + 0.15f, IntroSound.Sfx.Swish, 0.8f); }
                if (step == 1)
                {
                    f.anim.DrivenPart = 0.9f * Smooth(t, 0.12f, 0.85f);
                    if (t >= 0.3f) SwordIn(f, 1); // the hand comes over the shoulder and the sword comes with it
                }
                if (step == 1 && t >= 0.85f) { step = 2; Drive(f, chop, 0.08f); snd.PlayAt(clock + 0.2f, IntroSound.Sfx.Swish, 1f); }
                if (step == 2)
                {
                    float u = Mathf.Clamp01((t - 0.85f) / 0.7f);
                    f.anim.DrivenPart = 0.55f * (1f - Mathf.Pow(1f - u, 2f));
                    Vector3 p = tip != null ? tip.position : hand != null ? hand.position : f.transform.position;
                    if (t >= 1.42f || (t > 1.15f && p.y < 0.35f * s))
                    {
                        step = 3;
                        Vector3 at = (tip != null ? tip.position : f.transform.position + f.Forward * 1.2f * s);
                        Eruption(new Vector3(at.x, 0f, at.z), s);
                    }
                }
            });
        }

        /// Lava out of the floor where the sword lands: a ring, a flash, a column of fire and dust.
        private void Eruption(Vector3 at, float s)
        {
            at.y = 0.03f;
            GorillaSuperFx.Ring(at, LavaGlow, 0.45f * s, 0.6f);
            var fire = GorillaStage.Flames(null, at, new Vector3(0.5f, 0.9f, 0.5f) * s, 220f, 0.6f * s);
            if (fire != null) temp.Add(fire);
            var lick = GorillaStage.Flames(null, at + Vector3.up * 0.4f * s, new Vector3(0.25f, 0.5f, 0.25f) * s, 90f, 0.9f * s);
            if (lick != null) temp.Add(lick);
            arena.IntroImpact.DustRing(at, 1.3f);
            shake = Mathf.Max(shake, 0.9f);
            Flash(0.4f);
            punchAt = clock;
            snd.PlayAt(clock, IntroSound.Sfx.Slam, 0.9f);
        }

        // ----- Chrome Sea

        /// Chrome Sea never touches the floor in the intro: the game's own float (GorillaHover), set a little
        /// higher here, plus a soft chrome light under her and a ripple ring on the floor every 0.4 s.
        private IEnumerator ChromeFloat()
        {
            var f = fighters[ChromeSea];
            if (f == null) yield break;
            var hover = f.GetComponent<GorillaHover>();
            if (hover != null) { hover.height = 0.42f; hover.bob = 0.07f; }
            var glow = new GameObject("Intro hover glow");
            var l = glow.AddComponent<Light>();
            l.type = LightType.Point; l.color = ChromeGlow; l.range = 1.5f; l.intensity = 0f; l.shadows = LightShadows.None;
            float next = 0f;
            while (true)
            {
                Vector3 p = f.transform.position;
                bool here = f.gameObject.activeInHierarchy && new Vector2(p.x, p.z).magnitude < 60f && !f.IsKO && !f.IsDown && f.heldBy == null;
                Vector3 at = new Vector3(p.x, 0.03f, p.z);
                glow.transform.position = at + Vector3.up * 0.2f;
                l.intensity = Mathf.MoveTowards(l.intensity, here ? 2.4f : 0f, Time.deltaTime * 12f);
                if (here && Time.time >= next)
                {
                    next = Time.time + 0.4f;
                    GorillaSuperFx.Ring(at, ChromeGlow, 0.12f * f.height / 1.68f, 0.9f);
                }
                yield return null;
            }
        }

        private IEnumerator ChromeSeaHero()
        {
            var f = fighters[ChromeSea];
            float start = TNew + NewLen, s = f.height / 1.8f;
            NewHeroSetup(f, ChromeSea, IntroSets.Kind.Temple);
            float from = 2.8f * s;
            f.transform.position = new Vector3(0f, 0f, from);
            Shot(HeroCam(f, -1, NewFreeze, new Vector3(-1.45f, -0.35f, -3.9f), new Vector3(-1.05f, -0.25f, -2.9f), 0.5f, 42f, 38f));
            // She glides, she doesn't run: her floating idle (legs hanging, toes down) carried along in the air.
            string idle = ClipOf(f, "FightIdle", "BoxIdle", "Idle"), run = idle;
            int step = 0;
            Vector3 last = f.transform.position;
            yield return NewHeroLoop(f, ChromeSea, start, t =>
            {
                if (step == 0 && t >= 0.25f) { step = 1; f.anim.Play(run, true, 1f, true, 0.08f); snd.PlayAt(clock, IntroSound.Sfx.Whoosh, 1f); }
                if (step == 1)
                {
                    // Low and fast at the camera, slowing hard at the end.
                    float u = Smooth(t, 0.25f, 0.85f);
                    f.transform.position = new Vector3(0f, 0f, Mathf.Lerp(from, 0f, u));
                    Vector3 c = Chest(f), back = Vector3.forward * 1.1f * s;
                    if ((f.transform.position - last).magnitude > 0.02f && Time.frameCount % 2 == 0) GorillaSuperFx.Streak(c - Vector3.up * 0.3f * s, c - Vector3.up * 0.3f * s + back, ChromeGlow, 0.06f * s, 0.18f);
                    last = f.transform.position;
                    if (t >= 0.85f)
                    {
                        step = 2;
                        f.anim.Play(idle, true, 1f, true, 0.15f);
                        Vector3 at = new Vector3(f.transform.position.x, 0.04f, f.transform.position.z);
                        GorillaSuperFx.Ring(at, ChromeGlow, 0.32f * s, 0.6f);
                        arena.IntroImpact.DustRing(at, 0.9f);
                        shake = Mathf.Max(shake, 0.5f);
                        Flash(0.25f);
                        snd.PlayAt(clock, IntroSound.Sfx.Swish, 0.9f);
                    }
                }
            });
        }

        // ----- Ice Queen

        private IEnumerator IceQueenHero()
        {
            var f = fighters[IceQueen];
            float start = TNew + 3f * NewLen, s = f.height / 1.8f;
            NewHeroSetup(f, IceQueen, IntroSets.Kind.Shrine);
            Shot(HeroCam(f, -1, NewFreeze, new Vector3(-1.55f, -0.5f, -4.2f), new Vector3(-1.1f, -0.4f, -3.0f), 0.5f, 40f, 35f));
            var hand = f.Bone("RightHand");
            // Her game clips: Cross for the Frost Bolt, PowerPunch for the Glacier Spikes palm blast.
            string cast = ClipOf(f, "Cross", "Jab"), pound = ClipOf(f, "PowerPunch");
            int step = 0, spikes = 0;
            float spikeAt = 0f;
            Vector3 aim = new Vector3(1f, 0f, -0.35f).normalized; // out past the camera's side
            yield return NewHeroLoop(f, IceQueen, start, t =>
            {
                if (step == 0 && t >= 0.1f) { step = 1; f.anim.Play(cast, false, 1.25f, true, 0.08f); snd.PlayAt(clock + 0.12f, IntroSound.Sfx.Whoosh, 0.9f); }
                if (step == 1 && t >= 0.36f)
                {
                    // Frost Bolt: a thin ice streak off her hand.
                    step = 2;
                    Vector3 from = hand != null ? hand.position : f.transform.position + Vector3.up * 1.2f * s;
                    GorillaSuperFx.Streak(from, from + aim * 5f + Vector3.up * 0.1f, IceGlow, 0.07f * s, 0.35f);
                    GorillaSuperFx.Ring(from, IceGlow, 0.1f * s, 0.3f, aim);
                    punchAt = clock;
                    snd.PlayAt(clock, IntroSound.Sfx.Swish, 0.9f);
                }
                if (step == 2 && t >= 0.75f) { step = 3; f.anim.Play(pound, false, 1.2f, true, 0.1f); }
                if (step == 3 && t >= 1.12f)
                {
                    // The palm blast hits the floor: frost spreads round her and a line of ice spikes bursts out.
                    step = 4; spikeAt = t;
                    Vector3 at = new Vector3(f.transform.position.x, 0f, f.transform.position.z) + f.Forward * 0.5f * s;
                    tempGo.Add(Frost(at, 1.6f * s));
                    GorillaSuperFx.Ring(at + Vector3.up * 0.03f, IceGlow, 0.35f * s, 0.6f);
                    shake = Mathf.Max(shake, 0.7f);
                    Flash(0.3f);
                    punchAt = clock;
                    snd.PlayAt(clock, IntroSound.Sfx.Slam, 0.85f);
                }
                if (step == 4 && spikes < 5 && t >= spikeAt + spikes * 0.07f)
                {
                    Vector3 dir = (f.Forward + Vector3.right * 0.35f).normalized;
                    Vector3 at = new Vector3(f.transform.position.x, 0f, f.transform.position.z) + dir * (0.9f + spikes * 0.55f) * s;
                    tempGo.Add(IceSpike(at, (0.7f + spikes * 0.12f) * s));
                    spikes++;
                }
            });
        }

        /// A pale patch of frost on the floor that spreads out and stays.
        private GameObject Frost(Vector3 at, float size)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(g.GetComponent<Collider>());
            g.name = "Intro frost";
            g.GetComponent<Renderer>().material = new Material(Shader.Find("Sprites/Default")) { color = new Color(0.78f, 0.93f, 1f, 0.2f) };
            g.transform.position = new Vector3(at.x, 0.015f, at.z);
            StartCoroutine(Grow(g.transform, new Vector3(0.2f, 0.005f, 0.2f) * size, new Vector3(1f, 0.005f, 1f) * size, 0.35f));
            return g;
        }

        /// A clear blue ice spike that shoots up out of the floor and stays.
        private GameObject IceSpike(Vector3 at, float size)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(g.GetComponent<Collider>());
            g.name = "Intro ice spike";
            g.GetComponent<Renderer>().material = IceGlass(0.3f);
            g.transform.rotation = Quaternion.Euler(UnityEngine.Random.Range(-14f, 14f), UnityEngine.Random.Range(0f, 90f), UnityEngine.Random.Range(-14f, 14f)) * Quaternion.Euler(0f, 45f, 0f);
            g.transform.position = new Vector3(at.x, 0.45f * size, at.z);
            StartCoroutine(Grow(g.transform, new Vector3(0.18f, 0.05f, 0.18f) * size, new Vector3(0.09f, 0.85f, 0.09f) * size, 0.1f));
            GorillaSuperFx.Ring(new Vector3(at.x, 0.03f, at.z), IceGlow, 0.12f * size, 0.35f);
            snd.PlayAt(clock, IntroSound.Sfx.Swish, 0.35f);
            return g;
        }

        private IEnumerator Grow(Transform t, Vector3 from, Vector3 to, float seconds)
        {
            float t0 = clock;
            while (t != null && clock - t0 < seconds)
            {
                float k = (clock - t0) / seconds;
                t.localScale = Vector3.Lerp(from, to, 1f - (1f - k) * (1f - k));
                yield return null;
            }
            if (t != null) t.localScale = to;
        }

        // ----- Megaton

        private IEnumerator MegatonHero()
        {
            var f = fighters[Megaton];
            float start = TNew + 2f * NewLen, s = f.height / 1.8f;
            NewHeroSetup(f, Megaton, IntroSets.Kind.Alley);
            widen = null; // not pulled back: close and low on the floor, looking up, so the 9-foot giant fills the frame
            Shot(HeroCam(f, 1, NewFreeze, new Vector3(1.25f, -1.15f, -2.95f), new Vector3(1.1f, -1.12f, -2.7f), 0.4f, 56f, 52f));
            var fist = f.Bone("RightHand"); var leftFist = f.Bone("LeftHand");
            string punch = ClipOf(f, "PowerPunch", "Cross"), pound = ClipOf(f, "GroundPunch", "PowerPunch");
            int step = 0;
            yield return NewHeroLoop(f, Megaton, start, t =>
            {
                if (step == 0 && t >= 0.2f) { step = 1; Drive(f, punch); }
                if (step == 1)
                {
                    f.anim.DrivenPart = 0.75f * Smooth(t, 0.2f, 0.75f);
                    if (fist != null && Time.frameCount % 3 == 0) GorillaSuperFx.Flash(fist.position, SteelGlow, 0.06f + 0.08f * Smooth(t, 0.2f, 0.6f), 0.1f);
                    if (t >= 0.6f)
                    {
                        // The piston fires: a shockwave straight out of the steel fist.
                        step = 2;
                        Vector3 a = fist != null ? fist.position : Chest(f);
                        Vector3 dir = f.Forward; dir.y = 0f; dir.Normalize();
                        GorillaSuperFx.Streak(a, a + dir * 3.5f * s, SteelGlow, 0.08f * s, 0.25f);
                        // (no ring: facing the camera it was a big flat white disc over him)
                        shake = Mathf.Max(shake, 0.6f);
                        punchAt = clock;
                        snd.PlayAt(clock - 0.08f, IntroSound.Sfx.Whoosh, 0.7f);
                        snd.HitAt(clock, true);
                    }
                }
                if (step == 2) f.anim.DrivenPart = Mathf.Lerp(0.75f, 0.9f, Smooth(t, 0.6f, 0.8f));
                if (step == 2 && t >= 0.8f) { step = 3; Drive(f, pound, 0.1f); }
                if (step == 3)
                {
                    f.anim.DrivenPart = 0.62f * Smooth(t, 0.8f, 1.45f);
                    float low = Mathf.Min(fist != null ? fist.position.y : 9f, leftFist != null ? leftFist.position.y : 9f);
                    if (t >= 1.45f || (t > 1.1f && low < 0.25f * s))
                    {
                        step = 4;
                        Vector3 at = (fist != null ? fist.position : f.transform.position + f.Forward * 0.8f * s);
                        at = new Vector3(at.x, 0f, at.z);
                        // No crater or ring here: with the camera this low and close to the floor, their discs filled the frame.
                        arena.IntroImpact.DustRing(at, 1.8f);
                        shake = Mathf.Max(shake, 1.1f);
                        Flash(0.35f);
                        punchAt = clock;
                        snd.PlayAt(clock, IntroSound.Sfx.Slam, 1f);
                        snd.PlayAt(clock, IntroSound.Sfx.ThumpBig, 0.8f);
                    }
                }
            });
        }
    }
}
