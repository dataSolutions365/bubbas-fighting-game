using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Critical Mass (Megaton, the top boss): Preston's two designs put together.
    ///   1 Charge-up     He slams both fists together. A shockwave blows the dust off the stage, and the picture
    ///                   holds on his face while the arm vents hiss and the arms glow reactor red.
    ///   2 The catch     One steel hand round their neck and up they go: their feet dangle well off the floor,
    ///                   and the low camera shows the size of him next to them. (A big fighter, 8 to 9 ft, he takes
    ///                   round the chest instead.)
    ///   3 Rocket fist   The right forearm fires off its elbow on a chain into their gut, the chain yanks it back
    ///                   and it locks on again with a clank.
    ///   4 Overclock     Both arms pound them; the sparks go white, then orange, then red, and the arms glow hotter.
    ///   5 Tectonic      He flips them upside down, leaps high, and drives them head first into the floor with both
    ///     Piledriver    steel arms (forearm thrusters fire on the way down against a big fighter). The floor splits
    ///                   in glowing molten cracks, a shockwave rolls across the whole arena, and a mushroom-shaped
    ///                   blast cloud rises behind him.
    ///   6 Cooldown      Steam pours off his arms as he stands in the crater and brushes the dust off his tank top.
    /// The leap is a copy of him (the real one is hidden and keeps animating so the copy follows his pose), like the
    /// Meteor Drop, so the real fighter never leaves his spot. Nothing gory: steam, sparks, dust, light and a crater.
    public partial class GorillaFinisher
    {
        private const float CMClap = 0.3f, CMFreeze = 0.34f, CMCatch = 0.82f, CMLifted = 1.3f, CMCock = 1.45f, CMFire = 1.62f,
                            CMStrike = 1.74f, CMYank = 1.86f, CMLock = 2.06f, CMBarrage = 2.2f, CMBarrageEnd = 3.25f,
                            CMFlip = 3.3f, CMCrouch = 3.62f, CMTakeoff = 3.8f, CMApex = 4.22f, CMHit = 4.6f,
                            CMTopple = 5.05f, CMBrush = 5.35f, CMLength = 6.3f;
        private const int CMPunches = 9;
        private static readonly Color CMSteam = new Color(0.92f, 0.95f, 0.98f, 0.55f);

        private Transform cmLeft, cmRight;   // where each of his hands goes this frame (the arm IK follows)
        private Vector3 cmNeckFrom, cmFloor, cmGut, cmJump, cmClapL;
        private GorillaMegatonArms cmArms;
        private ArmGlow cmCopyGlow;
        private bool cmBig, cmGot, cmLanded, cmFired, cmHitGut, cmFell, cmFroze, cmCopy, cmLocked;
        private int cmPunch;
        private float cmPuff, cmCloudFrom, cmCloudNext, cmJolt;
        private Light cmLamp;
        private readonly List<Renderer> cmCracks = new List<Renderer>();
        // The victim flipped upside down (posed in LateShow, taken back first thing next frame in Unsink).
        private bool cmTurned;
        private Vector3 cmTurnedFromPos;
        private Quaternion cmTurnedFromRot;
        private float cmToppled = -1f;

        private void BeginCriticalMass()
        {
            if (winner == null) return;
            cmArms = GorillaMegatonArms.For(winner);
            cmBig = victim.height > 2.3f;
            cmLeft = new GameObject("Critical Mass left hand").transform;
            cmRight = new GameObject("Critical Mass right hand").transform;
            made.Add(cmLeft.gameObject); made.Add(cmRight.gameObject);
            var lightGo = new GameObject("Critical Mass light");
            made.Add(lightGo);
            cmLamp = lightGo.AddComponent<Light>();
            cmLamp.type = LightType.Point;
            cmLamp.color = GorillaMegatonArms.Reactor;
            cmLamp.range = 6f * winner.scale;
            cmLamp.intensity = 0f;
            cmFloor = new Vector3(spot.x, 0f, spot.z);
            // The knockout can leave them metres apart: he's put at arm's length while the screen is still black
            // from LIGHTS OUT, squared up to them.
            Vector3 gap = cmFloor - WinnerFloor;
            float want = winner.Radius + victim.Radius + 0.3f * WS;
            if (gap.magnitude > want + 0.1f || gap.magnitude < want - 0.3f)
            {
                Vector3 to = cmFloor - away * want;
                winner.transform.position = new Vector3(to.x, winner.transform.position.y, to.z);
            }
            if (winner.body != null) winner.body.rotation = Quaternion.LookRotation(away);
            winner.FinisherMove(1f, "BoxIdle", "FightIdle", "Idle");
            winner.Announce("CRITICAL MASS.");
            cmArms.Glow(4, 0.5f, 1f);
            BeginBehemoth(); // Protocol: Behemoth, the robot form, when its model is in the build
        }

        // ----- where things are -----

        private float WS => winner != null ? winner.scale : 1f;
        private Vector3 WinnerFloor => winner != null ? new Vector3(winner.transform.position.x, 0f, winner.transform.position.z) : cmFloor - away;
        private Transform WBone(string n) => winner != null ? winner.Bone(n) : null;
        private Vector3 Shoulder(string side) { var b = WBone(side + "Arm"); return b != null ? b.position : WinnerFloor + Vector3.up * winner.height * 0.8f; }
        private float ArmReach
        {
            get
            {
                var sh = WBone("RightArm"); var el = WBone("RightForeArm"); var ha = WBone("RightHand");
                return sh != null && el != null && ha != null ? (sh.position - el.position).magnitude + (el.position - ha.position).magnitude : 0.75f * WS;
            }
        }
        private Vector3 Side => Vector3.Cross(Vector3.up, away).normalized; // his left, looking at them... (sign doesn't matter: used both ways)
        private Transform VictimHips() => victim.Bone("Hips");

        /// Where the held one's neck is pulled to: out in front at arm's length, shoulder high, feet dangling.
        private Vector3 HoldNeck()
        {
            Vector3 sh = Shoulder("Left");
            return sh + away * ArmReach * 0.78f + Vector3.down * ArmReach * 0.12f;
        }

        /// The piledriver grip: their hips at his chest (carried), driven down to his knees at the hit.
        private Vector3 PileAt(float t)
        {
            float g = BhGrowth; // bigger as the robot
            float chest = winner.height * 0.55f * g, low = winner.height * 0.36f * g;
            float drive = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - (CMHit - 0.22f)) / 0.22f));
            float h = Mathf.Lerp(chest, low, drive);
            return WinnerFloor + away * (0.42f * WS * g + victim.Radius * 0.6f) + Vector3.up * h;
        }

        /// How high he is off the floor in the leap (with a crouch before it and after the landing).
        private float JumpHeight(float t)
        {
            float top = 3.4f * Mathf.Max(1f, WS * 0.7f);
            if (t < CMTakeoff || t >= CMHit) return 0f;
            if (t < CMApex) { float k = (t - CMTakeoff) / (CMApex - CMTakeoff); return top * (1f - (1f - k) * (1f - k)); }
            float d = (t - CMApex) / (CMHit - CMApex);
            return top * (1f - d * d);
        }

        // ----- each frame -----

        private void RunCriticalMass(float t)
        {
            if (winner == null || cmLeft == null) return;
            var p = winner.pose;
            // Keep him busy in a stance (or he'd start celebrating and turn round to the crowd).
            if (!winner.InFinisherMove && t < CMLength - 0.2f && (t < CMCrouch || t > CMHit + 0.2f)) winner.FinisherMove(1f, "BoxIdle", "FightIdle", "Idle");

            // 1 Charge-up: both fists come together in front of his chest and slam.
            if (t < CMFreeze + 0.05f && p != null)
            {
                Vector3 meet = (Shoulder("Left") + Shoulder("Right")) * 0.5f + away * ArmReach * 0.55f + Vector3.down * ArmReach * 0.25f;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / CMClap));
                cmLeft.position = Vector3.Lerp(Shoulder("Left") + away * ArmReach * 0.5f, meet + Side * 0.06f * WS, k);
                cmRight.position = Vector3.Lerp(Shoulder("Right") + away * ArmReach * 0.5f, meet - Side * 0.06f * WS, k);
                Hands(1f, 1f, new Vector3(0.6f, -0.3f, 0f));
            }
            if (step == 0 && t > CMClap)
            {
                step = 1;
                Vector3 meet = (cmLeft.position + cmRight.position) * 0.5f;
                GorillaSuperFx.Flash(meet, GorillaMegatonArms.Reactor, 1.3f * WS, 0.3f);
                GorillaSuperFx.Ring(meet, Color.white, 0.5f * WS, 0.3f, away);
                Shockwave(WinnerFloor, 6f * WS);
                GorillaSuperFx.Ring(WinnerFloor + Vector3.up * 0.04f, Dust, 2.6f * WS, 0.7f);
                Burst(WinnerFloor + Vector3.up * 0.1f, 70, Dust, new Color(0.4f, 0.36f, 0.3f), 7f, 0.5f, 0.1f, false, 1.1f);
                cmArms.Glow(4, 1f, 2.5f);
                cmArms.Steam(0.6f, 1.6f);
            }
            // The picture holds on his face while the vents hiss.
            if (!cmFroze && t > CMFreeze) { cmFroze = true; cmClapL = cmLeft.position; winner.HoldPose(true); victim.HoldPose(true); }
            if (cmFroze && step == 1 && t > CMCatch) { step = 2; winner.HoldPose(false); victim.HoldPose(false); }
            if (t > CMFreeze && t < CMCatch && Time.time > cmPuff) { cmPuff = Time.time + 0.05f; cmArms.Steam(0.1f, 1.8f); }

            // 2 The catch: the left hand round their neck (a big one round the chest), and up.
            if (!cmGot && t > CMCatch)
            {
                cmGot = true;
                var n = cmBig ? (victim.Bone("Spine2") ?? VictimNeck()) : VictimNeck();
                cmNeckFrom = n != null ? n.position : Chest + Vector3.up * victim.height * 0.3f;
                winner.Announce(cmBig ? "NOT BIG ENOUGH." : "UP YOU GO.");
            }
            if (cmGot && t < CMFlip)
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - CMCatch) / (CMLifted - CMCatch)));
                Vector3 hold = HoldNeck();
                if (cmBig) hold += Vector3.down * 0.35f * S; // a big one only comes up off the floor a little
                // From the clap, the left hand shoots out to their neck, then lifts.
                float reach = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - CMCatch) / 0.15f));
                cmLeft.position = Vector3.Lerp(cmClapL, Vector3.Lerp(cmNeckFrom, hold, k) + away * cmJolt * 0.12f * S, reach);
                float wl = 1f;
                float wr = 1f - reach; // the right hand drops out of the clap
                // 3 The rocket fist: the right arm cocks back, the forearm fires on its chain and comes home.
                if (t > CMCock && t < CMBarrage)
                {
                    wr = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - CMCock) / 0.12f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - CMLock) / 0.12f)));
                    cmRight.position = Shoulder("Right") - away * 0.15f * WS + Vector3.down * 0.25f * WS + Side * -0.1f * WS;
                }
                else if (t >= CMLock) wr = 0f;
                // 4 Overclock barrage: both arms in turn, hitting harder and hotter.
                if (t >= CMBarrage && t < CMBarrageEnd)
                {
                    float u = (t - CMBarrage) / (CMBarrageEnd - CMBarrage) * CMPunches;
                    int i = Mathf.Min(CMPunches - 1, Mathf.FloorToInt(u));
                    float f = u - i; // 0 to 1 through this punch
                    float out_ = f < 0.45f ? Mathf.SmoothStep(0f, 1f, f / 0.45f) : 1f - Mathf.SmoothStep(0f, 1f, (f - 0.45f) / 0.55f);
                    bool left = i % 2 == 0;
                    Vector3 target = i % 4 < 2 ? Chest + cmLift : Chest + cmLift + Vector3.down * victim.height * 0.12f;
                    Vector3 cock = Shoulder(left ? "Left" : "Right") + away * 0.2f * WS + Vector3.down * 0.15f * WS;
                    Vector3 rest = Shoulder(left ? "Right" : "Left") + away * 0.25f * WS + Vector3.down * 0.3f * WS;
                    (left ? cmLeft : cmRight).position = Vector3.Lerp(cock, target, out_);
                    (left ? cmRight : cmLeft).position = Vector3.Lerp((left ? cmRight : cmLeft).position, rest, 0.3f);
                    wl = 1f; wr = 1f;
                    if (i >= cmPunch && f > 0.42f)
                    {
                        cmPunch = i + 1;
                        float heat = i / (float)(CMPunches - 1);
                        Color spark = heat < 0.5f ? Color.Lerp(Color.white, new Color(1f, 0.55f, 0.1f), heat * 2f) : Color.Lerp(new Color(1f, 0.55f, 0.1f), new Color(1f, 0.12f, 0.05f), (heat - 0.5f) * 2f);
                        GorillaSlash.At(target, 1.1f * S, 3, spark);
                        GorillaSuperFx.Flash(target, spark, (0.45f + 0.45f * heat) * S, 0.14f);
                        Burst(target, 10, Color.white, spark, 4f, 0.05f, 0.6f, true, 0.4f);
                        cmArms.Heat(Color.Lerp(GorillaMegatonArms.Molten, new Color(1f, 0.78f, 0.25f), heat), 0.6f + 0.4f * heat, 1.2f, 3);
                        cmJolt = 1f;
                        if (i == 0) winner.Announce("OVERCLOCK!");
                    }
                }
                Hands(wl, wr, new Vector3(0.45f, -0.45f, 0f));
            }
            if (!cmFired && t > CMFire)
            {
                cmFired = true;
                cmArms.Glow(2, 1f, 0.6f);
                cmArms.Launch();
                cmGut = Chest + cmLift + Vector3.down * victim.height * 0.1f;
            }
            if (cmFired && !cmLocked && cmArms.ArmOut)
            {
                // Out to their gut, a beat there, then the chain yanks it home.
                Vector3 elbow = cmArms.Elbow;
                Vector3 dir = cmGut - elbow;
                Vector3 hit = cmGut - dir.normalized * cmArms.FistLength;
                float k = t < CMStrike ? Mathf.Clamp01((t - CMFire) / (CMStrike - CMFire)) : t < CMYank ? 1f : 1f - Mathf.Pow(Mathf.Clamp01((t - CMYank) / (CMLock - CMYank)), 2f);
                cmArms.Fly(Vector3.Lerp(elbow, hit, k * k), dir, GorillaMegatonArms.Vent);
            }
            if (!cmHitGut && t > CMStrike)
            {
                cmHitGut = true;
                GorillaSuperFx.Flash(cmGut, GorillaMegatonArms.Vent, 1f * S, 0.18f);
                GorillaSuperFx.Ring(cmGut, Color.white, 0.45f * S, 0.25f, away);
                Burst(cmGut, 16, Color.white, GorillaMegatonArms.Vent, 5f, 0.05f, 0.6f, true, 0.4f);
                cmJolt = 1.6f;
            }
            if (!cmLocked && t > CMLock)
            {
                cmLocked = true;
                cmArms.Relock();
                winner.Announce("CLANK.");
            }
            cmJolt = Mathf.MoveTowards(cmJolt, 0f, Time.deltaTime * 8f);

            // 5 The Tectonic Piledriver: both hands round their middle, upside down, a crouch, and up.
            if (t >= CMFlip && t < CMTopple)
            {
                Vector3 at = PileAt(t) + Vector3.down * 0.1f * S;
                // Over from the last punch to round their middle, quickly but not in one frame.
                float ease = t < CMFlip + 0.12f ? 0.35f : 1f;
                cmLeft.position = Vector3.Lerp(cmLeft.position, at + Side * victim.Radius * 0.9f, ease);
                cmRight.position = Vector3.Lerp(cmRight.position, at - Side * victim.Radius * 0.9f, ease);
                Hands(1f, 1f, new Vector3(0.7f, -0.2f, 0f));
                if (step < 3) { step = 3; winner.Announce("TECTONIC..."); cmArms.Glow(4, 1f, 2f); }
            }
            if (step == 3 && t > CMCrouch)
            {
                step = 4;
                winner.FinisherMove(1.1f, "JumpAttack", "Fling", "BoxIdle");
            }
            if (!cmCopy && t > CMTakeoff - 0.05f) StartLeap();
            if (step == 4 && t > CMTakeoff)
            {
                step = 5;
                Burst(WinnerFloor + Vector3.up * 0.1f, 50, Dust, new Color(0.4f, 0.36f, 0.3f), 4.5f, 0.55f, 0.2f, false, 1.1f);
                GorillaSuperFx.Ring(WinnerFloor + Vector3.up * 0.05f, Color.white, 1.4f * WS, 0.4f);
                cmArms.Steam(0.8f, 2f);
            }
            // Forearm thrusters against a big one: they fire on the way down, forcing all that weight into the floor.
            if (cmBig && cmCopy && t > CMApex && t < CMHit && Time.time > cmPuff && giantTo != null)
            {
                cmPuff = Time.time + 0.03f;
                foreach (var s in new[] { "LeftForeArm", "RightForeArm" })
                {
                    var b = CopyBone(s);
                    if (b == null) continue;
                    GorillaSuperFx.Flash(b.position + Vector3.up * 0.15f * WS, new Color(1f, 0.6f, 0.2f), 0.5f * WS, 0.12f);
                    GorillaSuperFx.Puff(b.position + Vector3.up * 0.45f * WS, CMSteam, 0.45f * WS, 0.4f);
                }
            }
            if (!cmLanded && t > CMHit)
            {
                cmLanded = true;
                Impact();
            }
            if (cmLanded) Cloud(t);
            if (cmLamp != null)
            {
                cmLamp.transform.position = cmFloor + Vector3.up * 0.4f;
                cmLamp.intensity = cmLanded ? Mathf.Max(0.8f, 3.5f - (t - CMHit) * 4f) * (0.85f + 0.15f * Mathf.Sin(t * 20f)) : 0f;
            }
            // The cracks glow and throb like lava, and cool a little.
            if (cmLanded)
                foreach (var r in cmCracks)
                    if (r != null) r.sharedMaterial.color = new Color(1f, 0.45f + 0.2f * Mathf.Sin(t * 9f + (r.GetHashCode() & 63)), 0.08f, Mathf.Clamp01(1.2f - (t - CMHit) * 0.25f));

            // 6 Cooldown: they topple out of the hole; steam off his arms, and he brushes the dust off his chest.
            if (!cmFell && t > CMTopple)
            {
                cmFell = true;
                victim.FallNow();
                victim.anim.Skip(0.7f);
                cmToppled = t;
                cmArms.Glow(4, 0.8f, 0.2f, 1.4f);
                cmArms.Steam(CMLength - t, 1.6f);
                winner.FinisherMove(1f, "BoxIdle", "Idle");
            }
            if (cmFell && t < CMBrush) { float w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - CMTopple) / 0.25f)); Hands(w, w, new Vector3(0.7f, -0.2f, 0f)); }
            if (t > CMBrush && t < CMLength - 0.15f)
            {
                var chest = WBone("Spine2") ?? WBone("Spine1");
                if (chest != null)
                {
                    float b = (t - CMBrush) / 0.28f;
                    float swipe = Mathf.PingPong(b, 1f);
                    Vector3 top = chest.position + Side * 0.16f * WS + away * 0.18f * WS + Vector3.up * 0.18f * WS;
                    Vector3 bottom = top + Vector3.down * 0.4f * WS - Side * 0.05f * WS;
                    cmRight.position = Vector3.Lerp(top, bottom, Mathf.SmoothStep(0f, 1f, swipe));
                    float w = Mathf.Clamp01((t - CMBrush) / 0.15f) * Mathf.Clamp01((CMLength - 0.15f - t) / 0.2f);
                    Hands(0f, w, new Vector3(0.3f, -0.6f, 0f));
                    if (Time.time > cmPuff) { cmPuff = Time.time + 0.07f; GorillaSuperFx.Puff(cmRight.position, new Color(Dust.r, Dust.g, Dust.b, 0.5f), 0.22f * WS, 0.6f); }
                }
                if (step == 5) { step = 6; winner.Announce("COOLING DOWN."); }
            }
            if (t >= CMLength - 0.15f) Hands(0f, 0f, Vector3.zero);
        }

        private void Hands(float left, float right, Vector3 elbows)
        {
            var p = winner != null ? winner.pose : null;
            if (p == null) return;
            p.holding = null;
            p.swap = 1f;
            p.leftAt = new GorillaBody.Anchor { bone = cmLeft, local = Vector3.zero };
            p.rightAt = new GorillaBody.Anchor { bone = cmRight, local = Vector3.zero };
            p.holdLeft = left;
            p.holdRight = right;
            p.elbowsOut = elbows;
            handsOnGun = left > 0f || right > 0f; // let go when the finisher ends (HandsOffGun)
        }

        private Transform CopyBone(string name)
        {
            if (giantTo == null) return null;
            foreach (var b in giantTo) if (b != null && b.name.EndsWith(name)) return b;
            return null;
        }

        /// The leap: a copy of him jumps (the real one is hidden, and animates so the copy can follow his pose).
        private void StartLeap()
        {
            cmCopy = true;
            Vector3 pile = PileAt(CMHit);
            cmFloor = new Vector3(pile.x, 0f, pile.z); // where their head goes into the floor
            MakeGiant("Critical Mass Megaton", 1f);
            if (giant == null) return;
            foreach (var r in winner.GetComponentsInChildren<Renderer>())
                if (r.enabled && !r.transform.IsChildOf(giant)) { r.enabled = false; winnerHidden.Add(r); }
            zincAnimator = winner.GetComponentInChildren<Animator>();
            if (zincAnimator != null) { zincCull = zincAnimator.cullingMode; zincAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
            cmCopyGlow = ArmGlow.Build(GorillaMegatonArms.Skin(giant), "Critical Mass copy glow");
        }

        private void EndLeap()
        {
            if (giant != null) Destroy(giant.gameObject);
            giant = null;
            giantFrom = giantTo = null;
            RestoreZincAnimator();
            foreach (var r in winnerHidden) if (r != null) r.enabled = true;
            winnerHidden.Clear();
            if (cmCopyGlow != null) cmCopyGlow.Destroy();
            cmCopyGlow = null;
        }

        /// Head first into the floor: a crater, glowing molten cracks, a shockwave across the arena, rubble and sparks.
        private void Impact()
        {
            Vector3 at = cmFloor;
            Dent(at, 2.4f * S);
            Shockwave(at, 16f * S);
            GorillaSuperFx.Ring(at + Vector3.up * 0.05f, Color.white, 3.2f * S, 0.6f);
            GorillaSuperFx.Ring(at + Vector3.up * 0.06f, GorillaMegatonArms.Reactor, 2.2f * S, 0.9f);
            GorillaSuperFx.Patch(at, new Color(1f, 0.42f, 0.08f, 0.75f), 1.6f * S, 2f);
            GorillaSuperFx.Flash(at + Vector3.up * 0.6f, new Color(1f, 0.55f, 0.2f), 3.4f * S, 0.45f);
            Burst(at + Vector3.up * 0.1f, 90, Dust, new Color(0.35f, 0.3f, 0.25f), 7f, 0.75f, 0.25f, false, 1.6f);
            Burst(at + Vector3.up * 0.3f, 70, new Color(1f, 0.9f, 0.5f), new Color(1f, 0.35f, 0.08f), 9f, 0.08f, 1.2f, true, 0.9f);
            for (int i = 0; i < 12; i++)
                GorillaSuperRubble.Throw(at + Random.insideUnitSphere * 0.5f * S + Vector3.up * 0.2f, Random.Range(0.06f, 0.16f) * S,
                    new Vector3(Random.Range(-3f, 3f), Random.Range(3.5f, 7f), Random.Range(-3f, 3f)));
            Cracks(at);
            cmCloudFrom = Time.time;
            winner?.Announce("PILEDRIVER!");
        }

        /// Molten fissures: jagged glowing lines racing out across the floor from the crater.
        private void Cracks(Vector3 at)
        {
            int lines = 9;
            for (int l = 0; l < lines; l++)
            {
                float ang = l * 360f / lines + Random.Range(-14f, 14f);
                Vector3 p = at + Quaternion.Euler(0f, ang, 0f) * Vector3.forward * 0.5f * S;
                float dirAng = ang;
                int segs = Random.Range(4, 7);
                for (int s = 0; s < segs; s++)
                {
                    dirAng += Random.Range(-35f, 35f);
                    float len = Random.Range(0.3f, 0.55f) * S;
                    Vector3 d = Quaternion.Euler(0f, dirAng, 0f) * Vector3.forward;
                    var seg = Shape(PrimitiveType.Cube, "Molten crack", new Color(1f, 0.5f, 0.1f, 1f));
                    seg.position = new Vector3(p.x, 0.018f, p.z) + d * len * 0.5f;
                    seg.rotation = Quaternion.LookRotation(d);
                    float width = Mathf.Lerp(0.09f, 0.025f, s / (float)segs) * S;
                    seg.localScale = new Vector3(width, 0.012f, len);
                    cmCracks.Add(seg.GetComponent<Renderer>());
                    p += d * len;
                }
            }
        }

        /// The mushroom cloud: a column of dust and fire boiling up from behind him, and a rolling cap on top.
        private void Cloud(float t)
        {
            float age = Time.time - cmCloudFrom;
            if (age > 2.2f || Time.time < cmCloudNext) return;
            cmCloudNext = Time.time + 0.02f;
            Vector3 root = WinnerFloor - away * 1.6f * WS;
            float capY = Mathf.Lerp(1.5f, 6.5f, Mathf.SmoothStep(0f, 1f, age / 1.4f)) * Mathf.Max(1f, S);
            float capR = Mathf.Lerp(0.5f, 2.4f, Mathf.Clamp01(age / 1.2f)) * Mathf.Max(1f, S);
            float lit = Mathf.Clamp01(1f - age / 1.3f);
            // The stem.
            float h = Random.Range(0.2f, capY * 0.9f);
            Color stem = Color.Lerp(new Color(0.3f, 0.26f, 0.22f, 0.6f), new Color(1f, 0.55f, 0.2f, 0.75f), lit * (1f - h / capY));
            for (int j = 0; j < 2; j++)
                GorillaSuperFx.Puff(root + Vector3.up * Random.Range(0.2f, capY * 0.9f) + Random.insideUnitSphere * 0.3f * S, stem, Random.Range(0.7f, 1.1f) * S, 1.4f);
            // The cap: a ring of big puffs rolling outward, lit orange underneath and dark smoke on top.
            for (int i = 0; i < 5; i++)
            {
                float a = Random.Range(0f, 360f);
                Vector3 o = Quaternion.Euler(0f, a, 0f) * Vector3.forward * capR * Random.Range(0.4f, 1f);
                bool under = Random.value < 0.5f;
                Color c = under ? Color.Lerp(new Color(0.4f, 0.32f, 0.26f, 0.65f), new Color(1f, 0.5f, 0.15f, 0.8f), lit)
                                : new Color(0.22f, 0.2f, 0.19f, 0.7f);
                GorillaSuperFx.Puff(root + Vector3.up * (capY + (under ? -0.3f : 0.25f) * S) + o, c, Random.Range(1.1f, 1.7f) * S, 1.6f);
            }
            if (age < 0.4f) GorillaSuperFx.Flash(root + Vector3.up * 0.6f, new Color(1f, 0.5f, 0.15f), 1.8f * S, 0.3f);
        }

        private Vector3 cmLift; // how far up (and over) the held one has been pulled this frame

        /// The held one's neck goes where his left hand is (before the piledriver).
        private Vector3 CriticalMassMove(float t)
        {
            cmLift = Vector3.zero;
            if (!cmGot || winner == null || t >= CMFlip) return Vector3.zero;
            var n = cmBig ? (victim.Bone("Spine2") ?? VictimNeck()) : VictimNeck();
            Vector3 neck = n != null ? n.position : Chest + Vector3.up * victim.height * 0.3f;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - CMCatch) / 0.15f));
            Vector3 want = Vector3.Lerp(cmNeckFrom, HoldNeck() + (cmBig ? Vector3.down * 0.35f * S : Vector3.zero), Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - CMCatch) / (CMLifted - CMCatch))));
            want += away * cmJolt * 0.12f * S; // knocked back a touch by each blow
            cmLift = (want - neck) * k;
            return cmLift;
        }

        /// After the fighters are posed: the piledriver (upside down in his hands, in the leap) and the camera.
        private void LateCriticalMass(float t)
        {
            if (winner == null) return;
            if (cmCopy && giant != null)
            {
                Pose(t);
                var src = winner.GetComponentInChildren<Animator>();
                float y = JumpHeight(t);
                cmJump = Vector3.up * y;
                if (src != null) giant.SetPositionAndRotation(src.transform.position + cmJump, src.transform.rotation);
                if (cmCopyGlow != null) { cmCopyGlow.Set(GorillaMegatonArms.Reactor, 0.9f + 0.1f * Mathf.Sin(t * 30f)); cmCopyGlow.Visible(true); }
                if (t > CMHit + 0.02f) EndLeap();
            }
            else cmJump = Vector3.zero;
            if (t >= CMFlip && (cmToppled < 0f || t < cmToppled + 0.4f)) TurnVictim(t);
            CriticalMassShot(t);
        }

        /// Turns them upside down round their hips and puts the hips in his grip; after the hit they topple over.
        private void TurnVictim(float t)
        {
            var hips = VictimHips();
            Vector3 pivot = hips != null ? hips.position : Chest;
            Vector3 axis = Side;
            float flip = 180f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - CMFlip) / 0.28f));
            Vector3 grip = PileAt(t) + cmJump;
            float buried = 0f;
            if (cmToppled >= 0f)
            {
                // Over they go: on past upside down until they lie on their back in the crater.
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - cmToppled) / 0.4f));
                flip = 180f * (1f - k);
                grip = Vector3.Lerp(grip, new Vector3(pivot.x, pivot.y, pivot.z), k);
            }
            else if (t > CMHit) buried = 0.25f * S; // head first into the crater
            cmTurnedFromPos = victim.transform.position;
            cmTurnedFromRot = victim.transform.rotation;
            cmTurned = true;
            Quaternion q = Quaternion.AngleAxis(flip, axis);
            victim.transform.rotation = q * victim.transform.rotation;
            victim.transform.position = pivot + q * (victim.transform.position - pivot);
            victim.transform.position += grip - pivot + Vector3.down * buried;
        }

        /// Taken back first thing every frame, so the fighter's own code sees them where they really are.
        private void UnturnVictim()
        {
            if (!cmTurned || victim == null) return;
            cmTurned = false;
            victim.transform.SetPositionAndRotation(cmTurnedFromPos, cmTurnedFromRot);
        }

        private void CriticalMassShot(float t)
        {
            if (t > CMLength - 0.05f) { HasShot = false; return; }
            Vector3 side = Side;
            if (Vector3.Dot(side, -behind) < 0f) side = -side; // stay on the side the camera was already on
            var cam = Camera.main;
            float narrow = cam != null ? Mathf.Clamp(1.6f / Mathf.Max(0.1f, cam.aspect), 1f, 1.8f) : 1f;
            float s = WS;
            Vector3 mid = Vector3.Lerp(WinnerFloor, cmFloor, 0.5f);
            if (t < CMFreeze)
            {
                ShotPos = mid + side * 5.5f * narrow * s + Vector3.up * 1.6f;
                ShotLook = WinnerFloor + Vector3.up * winner.height * 0.6f;
            }
            else if (t < CMCatch)
            {
                // Close on his face, from the side and a little in front, so a big rival never stands in the way.
                var head = WBone("Head");
                Vector3 face = head != null ? head.position : WinnerFloor + Vector3.up * winner.height * 0.92f;
                ShotPos = face + side * 1.7f * s + away * 0.7f * s + Vector3.down * 0.1f * s;
                ShotLook = face;
            }
            else if (t < CMCock)
            {
                // Low and wide: the whole of him, and their feet dangling well off the floor.
                ShotPos = mid + side * 5f * narrow * s + Vector3.up * 1.2f;
                ShotLook = mid + Vector3.up * winner.height * 0.55f;
            }
            else if (t < CMFlip)
            {
                ShotPos = mid + side * 4.8f * narrow * s - away * 0.6f * s + Vector3.up * winner.height * 0.6f;
                ShotLook = Chest + cmLift;
            }
            else if (t < CMHit)
            {
                // Wide and low, tilting up after the leap.
                ShotPos = mid + side * 8f * narrow * s + Vector3.up * 1f;
                ShotLook = mid + Vector3.up * (winner.height * 0.5f + Mathf.Min(cmJump.y, 3.5f));
            }
            else if (t < CMTopple)
            {
                // The hit: high enough to see the cracks race out and the cloud start up behind him.
                ShotPos = mid + side * 8.5f * narrow * s + away * 1.5f * s + Vector3.up * 2.8f;
                ShotLook = mid + Vector3.up * 1.2f * s;
            }
            else
            {
                // Cooldown: from out past the crater, looking back at him with the mushroom cloud rising behind.
                ShotPos = cmFloor + away * 4.2f * narrow * s + side * 2f * s + Vector3.up * 1.1f;
                ShotLook = WinnerFloor + Vector3.up * winner.height * 0.75f;
            }
            HasShot = true;
        }

        private void ReleaseCriticalMass()
        {
            ReleaseBehemoth();
            UnturnVictim();
            if (cmFroze) { winner?.HoldPose(false); victim?.HoldPose(false); }
            if (cmArms != null) cmArms.Relock(false);
            if (cmCopyGlow != null) cmCopyGlow.Destroy();
            cmCopyGlow = null;
            cmCracks.Clear();
        }
    }
}
