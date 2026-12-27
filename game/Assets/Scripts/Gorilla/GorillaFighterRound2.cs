using UnityEngine;

namespace Bubba.Gorilla
{
    /// Metal Zinc and Sir Aurelius:
    ///   Metal Zinc   Q Saw Dash (straight through, saws first), G Buzz Saw (throws a spinning saw blade),
    ///                V Saw Storm (the Steel Storm combo with saws).
    ///   Sir Aurelius Q Javelin Throw, G Golden Lance (a charging sword thrust),
    ///                V Royal Joust (his armoured war horse gallops through them, then he cuts them down).
    public partial class GorillaFighter
    {
        private static readonly Color Gold = new Color(1f, 0.82f, 0.3f);

        private static bool IsRound2Sig(Signature s) =>
            s == Signature.SawDash || s == Signature.BuzzSaw || s == Signature.JavelinThrow || s == Signature.GoldenLance;

        private static bool IsRound2Super(Signature s) => s == Signature.SawStorm || s == Signature.RoyalJoust;

        private static bool IsGoldSig(Signature s) => s == Signature.JavelinThrow || s == Signature.GoldenLance || s == Signature.RoyalJoust;

        private static string Round2Name(Signature s) => s switch
        {
            Signature.SawDash => "Saw Dash",
            Signature.BuzzSaw => "Buzz Saw",
            Signature.SawStorm => "Night Train",
            Signature.JavelinThrow => "Javelin Throw",
            Signature.GoldenLance => "Golden Lance",
            Signature.RoyalJoust => "Royal Joust",
            _ => ZincName(s),
        };

        private Transform heldJavelin;

        private void StartRound2()
        {
            switch (activeSig)
            {
                case Signature.SawDash:
                    Begin(new GorillaMove(Clip(moves.runClip, moves.walkClip), 1f) { passThrough = true, airFrom = -1f, airTo = 2f });
                    anim.Play(Current.clip, true, 2.6f);
                    Said?.Invoke(this, "SAW DASH!");
                    break;
                case Signature.BuzzSaw:
                    Begin(new GorillaMove(Clip("Cross", "Hook", "Jab"), 0.8f)); // Cross: the saw leaves the right hand, so a right-hand throw
                    break;
                case Signature.JavelinThrow:
                    Begin(new GorillaMove(Clip("Cross", "Jab", "PowerPunch"), 0.75f));
                    break;
                default: // Golden Lance
                    Begin(new GorillaMove(Clip(moves.runClip, moves.walkClip), 1f) { passThrough = true, airFrom = -1f, airTo = 2f });
                    anim.Play(Current.clip, true, 2.2f);
                    Said?.Invoke(this, "GOLDEN LANCE!");
                    break;
            }
        }

        private void RunRound2()
        {
            switch (activeSig)
            {
                case Signature.SawDash:
                    int before = wildCount;
                    RunTideDash();
                    if (wildCount > before && opponent != null) GorillaSlash.At(ChestOf(opponent), 1.2f * scale, 3, new Color(1f, 0.75f, 0.3f)); // sparks off the saws
                    break;
                case Signature.BuzzSaw: RunThrow(GorillaThrownProp.Kind.Saw); break;
                case Signature.JavelinThrow: RunThrow(GorillaThrownProp.Kind.Javelin); break;
                default: RunGoldenLance(); break;
            }
        }

        private void Round2Cleanup()
        {
            var carried = GetComponentInChildren<GorillaHeldSword>();
            if (carried != null) carried.thrown = false;
            if (heldJavelin != null) Destroy(heldJavelin.gameObject);
            heldJavelin = null;
            if (horse != null) Destroy(horse.gameObject);
            horse = null;
            JoustCleanup();
            FactoryCleanup();
            StreetCleanup();
            PinballCleanup();
            RooftopCleanup();
            LavaRiverCleanup();
            SunkenThroneCleanup();
            NightTrainCleanup();
            ZincCleanup();
        }

        /// Buzz Saw and Javelin Throw: let go when the throwing hand is all the way out.
        private void RunThrow(GorillaThrownProp.Kind kind)
        {
            float p = Progress;
            TurnToward(ToOpponent);
            var hand = Bone("RightHand");
            if (wildPhase == 0 && kind == GorillaThrownProp.Kind.Javelin && hand != null)
            {
                // The javelin in his fist, point forward and a little up, until he lets go.
                if (heldJavelin == null) heldJavelin = GorillaThrownProp.MakeJavelin(scale);
                // That javelin is his weapon, so the one he carries (his sword prop) goes until the move is over.
                var carried = GetComponentInChildren<GorillaHeldSword>();
                if (carried != null) carried.thrown = true;
                heldJavelin.position = hand.position;
                heldJavelin.rotation = Quaternion.LookRotation((wildDir + Vector3.up * 0.25f).normalized);
            }
            if (wildPhase == 0 && StrikeLands("RightHand", false))
            {
                wildPhase = 1;
                if (heldJavelin != null) { Destroy(heldJavelin.gameObject); heldJavelin = null; }
                Vector3 from = hand != null ? hand.position : transform.position + Vector3.up * height * 0.6f;
                from += wildDir * 0.25f * scale;
                Vector3 chestHigh = opponent.transform.position + Vector3.up * opponent.height * 0.6f;
                Vector3 dir = chestHigh - from; if (flat) dir.z = 0f;
                GorillaThrownProp.Throw(this, kind, from, dir.normalized, scale);
                Said?.Invoke(this, kind == GorillaThrownProp.Kind.Saw ? "BUZZ SAW!" : "JAVELIN!");
            }
            if (p >= 1f) EndWild();
        }

        /// A saw blade or javelin reached somebody. Called by GorillaThrownProp. True when it hit.
        public bool ThrownPropReached(GorillaFighter who, Vector3 at, bool saw, float damage = -1f, bool big = true)
        {
            if (who != opponent || who.IsKO || who.IsDown || who.IsDucking || (who.IsAirborne && !who.LowJump) || (who.jumping && !who.LowJump)) return false;
            float dealt = who.TakeHit((damage > 0f ? damage : saw ? 14f : 11f) * Strength * power, big, 0f, transform.position, special: true);
            GainForHit(who, dealt, 0.5f);
            if (!who.lastBlocked && !who.IsKO)
            {
                Vector3 push = who.transform.position - transform.position; push.y = 0f;
                who.Knockback(push.sqrMagnitude > 1e-4f ? push.normalized : Forward, !big ? 1.5f : saw ? 5f : 6f);
            }
            if (saw) GorillaSlash.At(at, 1.1f * scale, 3, new Color(1f, 0.75f, 0.3f));
            WildHit?.Invoke(at, 1);
            Hitstop(saw ? 0.08f : 0.07f);
            return true;
        }

        /// Sir Aurelius charges in and drives the point of his sword through their guard.
        private void RunGoldenLance()
        {
            if (wildPhase == 0)
            {
                if (!RushIn(10f, 0.5f * scale, 1.4f)) return;
                wildPhase = 1;
                wildAt = moveElapsed;
                anim.Play(Clip("SwordOutward", "SwordHeavy", "SwordChop", "Cross"), false, 1.3f, true, 0.1f);
                return;
            }
            float t = moveElapsed - wildAt;
            TurnToward(ToOpponent);
            if (!sigHit && t >= 0.24f)
            {
                sigHit = true;
                Vector3 at = ChestOf(opponent);
                if (!opponent.IsKO && Distance <= Gap + 0.9f * scale)
                {
                    SpecialHit(13f, true, 0.12f);
                    if (!opponent.lastBlocked && !opponent.IsKO) opponent.Knockback(ToOpponent, 8f);
                    GorillaSuperFx.Flash(at, Gold, 0.9f);
                    GorillaSlash.At(at, 1.4f * scale, 3, Gold);
                    WildHit?.Invoke(at, 1);
                }
            }
            if (t >= 0.65f) EndWild();
        }

        // ----- Royal Joust -----

        private Transform horse;
        /// True while his war horse is out (the Royal Joust and its show-off): the arena keeps the ring's ropes away.
        public bool HorseOut => horse != null;
        private readonly Transform[] horseLegs = new Transform[4];
        private readonly Quaternion[] horseLegRest = new Quaternion[4];
        private Vector3 horseFrom, horseTo;
        private float horseBorn;
        private const float HorseRun = 1.3f;

        private void MakeHorse(Vector3 from, Vector3 to)
        {
            if (horse != null) Destroy(horse.gameObject);
            horse = new GameObject("War horse").transform;
            var prefab = Resources.Load<GameObject>("SirAurelius/Horse");
            if (prefab != null)
            {
                var m = Instantiate(prefab, horse, false);
                foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);
                string[] names = { "FrontLeft", "FrontRight", "BackLeft", "BackRight" };
                for (int i = 0; i < 4; i++)
                {
                    horseLegs[i] = FindChild(m.transform, names[i]);
                    if (horseLegs[i] != null) horseLegRest[i] = horseLegs[i].localRotation;
                }
            }
            horse.localScale = Vector3.one * Mathf.Max(0.8f, height / 1.95f); // a man of about 1.95 m stands at its shoulder
            horseFrom = from; horseTo = to;
            horse.position = from;
            horse.rotation = Quaternion.LookRotation(to - from);
            horseBorn = moveElapsed;
        }

        private static Transform FindChild(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++) { var f = FindChild(t.GetChild(i), name); if (f != null) return f; }
            return null;
        }

        /// The horse at full gallop: legs swinging in a gallop beat, the body rising and falling with it.
        private void TickHorse()
        {
            if (horse == null) return;
            float t = moveElapsed - horseBorn, k = t / HorseRun;
            if (k >= 1f) { Destroy(horse.gameObject); horse = null; return; }
            float beat = t * Mathf.PI * 2f * 2.6f;
            Vector3 p = Vector3.Lerp(horseFrom, horseTo, k);
            p.y = Mathf.Abs(Mathf.Sin(beat)) * 0.08f * horse.localScale.y;
            horse.position = p;
            float[] lag = { 0f, 0.18f, 0.5f, 0.68f };
            for (int i = 0; i < 4; i++)
                if (horseLegs[i] != null) horseLegs[i].localRotation = horseLegRest[i] * Quaternion.Euler(Mathf.Sin(beat + lag[i] * Mathf.PI * 2f) * 32f, 0f, 0f);
            if (GorillaClock.frame % 4 == 0)
                GorillaSuperFx.Streak(new Vector3(p.x, 0.05f, p.z), new Vector3(p.x, 0.05f, p.z) - horse.forward * 1.2f, new Color(0.6f, 0.52f, 0.42f, 0.5f), 0.3f, 0.35f);
        }

        /// Which way the war horse runs: toward the camera and away from him, 35 degrees off the camera's view.
        private Vector3 HorseRunDir(Vector3 side)
        {
            var c = Camera.main;
            Vector3 toCam = c != null ? -c.transform.forward : side; toCam.y = 0f;
            if (toCam.sqrMagnitude < 1e-4f) toCam = side;
            Vector3 run = toCam.normalized * Mathf.Cos(35f * Mathf.Deg2Rad) + wildDir * Mathf.Sin(35f * Mathf.Deg2Rad);
            run.y = 0f;
            return run.sqrMagnitude > 1e-4f ? run.normalized : side;
        }
    }
}
