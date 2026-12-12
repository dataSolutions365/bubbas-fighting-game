using System;
using System.Collections;
using Bubba.Gorilla;
using UnityEngine;

namespace Bubba.Intro
{
    /// The three newest fighters' close-ups, after Phantom Warrior's and before the boss: each a short
    /// burst of action, then the freeze frame with the name card, like the others.
    ///   Fire King draws the lava sword off his back and chops it into the floor: lava erupts.
    ///   Chrome Sea floats in fast, low over the floor (her Tide Dash), and stops in a splash of chrome.
    ///   Megaton, seen from low down so he towers over the camera: a Piston Punch, then both fists into the floor.
    public partial class IntroCinematic
    {
        private const float NewFreeze = 1.6f; // film seconds into each new close-up when it freezes

        private static readonly Color LavaGlow = new Color(1f, 0.4f, 0.05f);
        private static readonly Color ChromeGlow = new Color(0.55f, 0.95f, 1f);
        private static readonly Color SteelGlow = new Color(0.8f, 0.85f, 0.95f);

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

        private void NewHeroSetup(GorillaFighter f, int who, IntroSets.Kind set)
        {
            OnlyShow(who);
            PlaceHero(f);
            Widen(f, clock);
            SetStage(0.2f, 0.4f);
            UseSet(set); sets.SetLevel(0.85f);
            f.anim.Play(ClipOf(f, "FightIdle", "BoxIdle", "Idle"), true);
            Flash(0.8f);
            shake = 0.5f;
            SetLights(2.5f, 4.6f, 3.4f, 0.6f);
            SetLook();
        }

        private IEnumerator NewHeroLoop(GorillaFighter f, int who, float start, Action<float> act)
        {
            while (clock < start + NewLen)
            {
                float t = clock - start;
                if (!frozen) act(t);
                if (!frozen && t >= NewFreeze) FreezeCard(who, start + NewLen);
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
        }

        private readonly System.Collections.Generic.List<ParticleSystem> temp = new System.Collections.Generic.List<ParticleSystem>();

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
                        GorillaSuperFx.Ring(a, SteelGlow, 0.5f * s, 0.3f, dir);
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
