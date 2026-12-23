using UnityEngine;

namespace Bubba.Gorilla
{
    /// Hydraulic Slam (Megaton, the boss): steam blasts out of his metal arms and they glow hot. He grabs the
    /// dazed one by the neck, lifts them one-handed high over his head, holds them there while the hydraulics
    /// hiss, then piledrives them down into the mat so hard they're buried to the knees in a crater, and topple.
    /// Nothing gory: steam, sparks, dust and a crater.
    public partial class GorillaFinisher
    {
        private const float SlamGrab = 0.45f, SlamHeld = 0.65f, SlamUp = 1.25f, SlamDrop = 1.7f, SlamHit = 1.9f,
                            SlamTopple = 2.35f, SlamLength = 3.1f;
        private static readonly Color Steam = new Color(0.92f, 0.94f, 0.96f, 0.55f);
        private static readonly Color HotMetal = new Color(1f, 0.45f, 0.12f);
        private Transform slamHold;
        private Light slamGlow;
        private Vector3 slamNeckFrom, slamFloor;
        private float slamPuff;
        private bool slamGot, slamLanded, slamFell;

        private void BeginSlam()
        {
            if (winner == null) return;
            winner.Announce("HYDRAULICS ENGAGED.");
            winner.FinisherMove(0.8f, "Flex", "Taunt");
            slamHold = new GameObject("Hydraulic hold").transform;
            made.Add(slamHold.gameObject);
            var lightGo = new GameObject("Hydraulic glow");
            made.Add(lightGo);
            slamGlow = lightGo.AddComponent<Light>();
            slamGlow.type = LightType.Point;
            slamGlow.color = HotMetal;
            slamGlow.range = 3f * winner.scale;
            slamGlow.intensity = 0f;
            slamFloor = new Vector3(spot.x, 0f, spot.z);
            Vents(1.4f);
        }

        /// Steam blasting out of both forearms, and a few sparks.
        private void Vents(float size)
        {
            if (winner == null) return;
            foreach (var name in new[] { "LeftForeArm", "RightForeArm" })
            {
                var b = winner.Bone(name);
                if (b == null) continue;
                for (int i = 0; i < 3; i++)
                    GorillaSuperFx.Puff(b.position + Random.insideUnitSphere * 0.1f * winner.scale + Vector3.up * 0.1f * i, Steam, 0.35f * size * winner.scale, 0.6f);
                if (Random.value < 0.5f) GorillaSuperFx.Flash(b.position, HotMetal, 0.25f * winner.scale, 0.12f);
            }
        }

        private Transform VictimNeck() => victim.Bone("Neck") ?? victim.Bone("Head") ?? victim.Bone("Spine2");

        /// Where his right hand is this frame: on their neck, up over his head, then down into the floor.
        private Vector3 SlamHandAt(float t)
        {
            float s = winner.scale;
            Vector3 face = away;
            var sh = winner.Bone("RightArm");
            var el = winner.Bone("RightForeArm");
            var ha = winner.Bone("RightHand");
            float reach = sh != null && el != null && ha != null
                ? (sh.position - el.position).magnitude + (el.position - ha.position).magnitude
                : 0.7f * s;
            Vector3 shoulder = sh != null ? sh.position : winner.transform.position + Vector3.up * winner.height * 0.8f;
            Vector3 overhead = shoulder + Vector3.up * reach * 0.92f + face * reach * 0.3f;
            // Buried to the knees: their neck ends up this far below where it was when they stood.
            Vector3 buried = new Vector3(slamFloor.x, slamNeckFrom.y - 0.45f * S, slamFloor.z);
            if (t < SlamHeld) return slamNeckFrom;
            if (t < SlamUp) return Vector3.Lerp(slamNeckFrom, overhead, Mathf.SmoothStep(0f, 1f, (t - SlamHeld) / (SlamUp - SlamHeld)));
            if (t < SlamDrop) return overhead + Random.insideUnitSphere * 0.02f * s; // straining, shaking
            float k = Mathf.Clamp01((t - SlamDrop) / (SlamHit - SlamDrop));
            return Vector3.Lerp(overhead, buried, k * k);
        }

        private void RunSlam(float t)
        {
            if (winner == null || slamHold == null) return;
            if (!slamGot && t > SlamGrab)
            {
                slamGot = true;
                var n = VictimNeck();
                slamNeckFrom = n != null ? n.position : Chest + Vector3.up * victim.height * 0.3f;
                slamFloor = new Vector3(victim.transform.position.x, 0f, victim.transform.position.z);
            }
            // Steam vents as he powers up, and again while he holds them up there.
            bool venting = t < SlamGrab || (t > SlamUp && t < SlamDrop) || (t > SlamHit && t < SlamHit + 0.6f);
            if (venting && GorillaClock.time > slamPuff) { slamPuff = GorillaClock.time + 0.06f; Vents(t > SlamHit ? 1.2f : 0.9f); }
            if (slamGot)
            {
                slamHold.position = SlamHandAt(t);
                slamHold.rotation = Quaternion.LookRotation(away);
                var p = winner.pose;
                if (p != null)
                {
                    float w = t < SlamHit ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - SlamGrab) / 0.2f))
                                          : 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - SlamHit - 0.35f) / 0.3f));
                    p.holding = null;
                    p.swap = 1f;
                    p.rightAt = new GorillaBody.Anchor { bone = slamHold, local = Vector3.zero };
                    p.holdRight = w;
                    p.elbowsOut = new Vector3(0.4f, -0.5f, 0f);
                    handsOnGun = true; // let go when the finisher ends (HandsOffGun)
                }
            }
            if (slamGlow != null)
            {
                var ha = winner.Bone("RightHand");
                slamGlow.transform.position = ha != null ? ha.position : winner.transform.position + Vector3.up;
                slamGlow.intensity = t < SlamHit ? 3.5f * Mathf.Clamp01(t / 0.4f) : Mathf.Max(0f, 3.5f - (t - SlamHit) * 3f);
            }
            if (step == 0 && t > SlamUp) { step = 1; winner.Announce("YOU'RE NOTHING."); }
            if (!slamLanded && t > SlamHit)
            {
                slamLanded = true;
                Dent(slamFloor, 1.8f * S);
                Shockwave(slamFloor, 7f * S);
                GorillaSuperFx.Ring(slamFloor + Vector3.up * 0.05f, Color.white, 2f * S, 0.5f);
                GorillaSuperFx.Flash(slamFloor + Vector3.up * 0.5f, HotMetal, 2.4f * S, 0.3f);
                Burst(slamFloor + Vector3.up * 0.1f, 80, Dust, new Color(0.35f, 0.3f, 0.25f), 5f, 0.7f, 0.25f, false, 1.4f);
                Burst(slamFloor + Vector3.up * 0.3f, 60, new Color(1f, 0.9f, 0.5f), new Color(1f, 0.4f, 0.1f), 8f, 0.08f, 1.2f, true, 0.8f);
                winner.Announce("CRUSHED.");
            }
            if (!slamFell && t > SlamTopple)
            {
                slamFell = true;
                victim.FallNow();
                Burst(slamFloor + Vector3.up * 0.1f, 30, Dust, new Color(0.4f, 0.36f, 0.3f), 2.5f, 0.5f, 0.2f, false, 1f);
            }
        }

        /// Their neck goes where his hand is; after the slam they stay buried to the knees, then topple and lie in the crater.
        private Vector3 SlamMove(float t)
        {
            if (!slamGot || winner == null) return Vector3.zero;
            if (t < SlamHit + 0.35f)
            {
                var n = VictimNeck();
                Vector3 neck = n != null ? n.position : Chest + Vector3.up * victim.height * 0.3f;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - SlamGrab) / 0.2f));
                return (SlamHandAt(Mathf.Min(t, SlamHit)) - neck) * k;
            }
            // Buried, then as they topple they come up out of the hole to lie in the crater.
            float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - SlamTopple) / 0.4f));
            return Vector3.down * Mathf.Lerp(0.45f, 0.12f, up) * S;
        }

        /// From the front and to the side, low: Megaton, and them held high over his head, and the crater.
        private void SlamShot(float t)
        {
            if (winner == null || t > SlamLength - 0.1f) { HasShot = false; return; }
            Vector3 side = Vector3.Cross(Vector3.up, away);
            if (Vector3.Dot(side, -behind) < 0f) side = -side;
            var cam = Camera.main;
            float narrow = cam != null ? Mathf.Clamp(1.6f / Mathf.Max(0.1f, cam.aspect), 1f, 1.8f) : 1f;
            float s = winner.scale;
            Vector3 mid = Vector3.Lerp(new Vector3(winner.transform.position.x, 0f, winner.transform.position.z), slamFloor, 0.5f);
            float up = t < SlamUp ? Mathf.Lerp(1.3f, 2f, Mathf.Clamp01((t - SlamHeld) / (SlamUp - SlamHeld))) : t < SlamHit ? 2f : 1.1f;
            ShotPos = mid + side * 6.5f * narrow * s + away * 1.2f * s + Vector3.up * 0.8f;
            ShotLook = mid + Vector3.up * up * s;
            HasShot = true;
        }
    }
}
