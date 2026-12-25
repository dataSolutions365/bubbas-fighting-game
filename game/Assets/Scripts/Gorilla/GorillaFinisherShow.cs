using System.Linq;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// The big-show finishers (Preston's ideas):
    ///   Big Daddy   (Intaragias):   he roars for his dad: a gigantic T. rex rises up behind the ring, leans down
    ///                               and gulps the opponent in one bite, then sinks away. A cartoon gulp: no gore.
    ///   F5          (Speed Zinc):   a huge dark tornado. Crates, barrels and signs whip round in it and smack
    ///                               into the opponent again and again, then it flings them far away out of the arena.
    ///   Mind Tide   (Chrome Sea):   she lifts them into the air with her mind, a towering wave of chrome rises
    ///                               behind them, and she slams them down into it.
    ///   Tommy Gun   (Jacke Nelson): he pulls a tommy gun from inside his suit jacket and lets rip: muzzle flashes,
    ///                               tracers and sparks knock them back across the floor. No blood.
    public partial class GorillaFinisher
    {
        private static bool IsShow(Kind k) => k == Kind.BigDaddy || k == Kind.F5 || k == Kind.MindTide || k == Kind.TommyGun || k == Kind.GiantZinc || k == Kind.RoyalDecree || k == Kind.MeteorDrop || k == Kind.DragonForm || k == Kind.HydraulicSlam || k == Kind.CriticalMass;

        private static float ShowLength(Kind k) => k switch
        {
            Kind.BigDaddy => BDEnd,
            Kind.F5 => 3.8f,
            Kind.MindTide => 2.9f,
            Kind.GiantZinc => 3.5f,
            Kind.RoyalDecree => 2.9f,
            Kind.MeteorDrop => MeteorLength,
            Kind.DragonForm => DragonLength,
            Kind.HydraulicSlam => SlamLength,
            Kind.CriticalMass => CMLength,
            _ => 2.6f + GunDraw - 0.25f, // Tommy Gun (the draw used to take 0.25 s)
        };

        private static float ShowShake(Kind k) => k switch
        {
            Kind.BigDaddy => BDBite,
            Kind.F5 => 2.75f,
            Kind.MindTide => 1.9f,
            Kind.GiantZinc => 1.95f,
            Kind.RoyalDecree => 2.05f,
            Kind.MeteorDrop => MeteorHit,
            Kind.DragonForm => DragonBlast,
            Kind.HydraulicSlam => SlamHit,
            Kind.CriticalMass => CMHit,
            _ => GunDraw + 0.05f,
        };

        private Transform giant, gun, gunTip;
        private Transform[] giantFrom, giantTo;
        private Vector3 giantBase = Vector3.one;
        private Vector3 behind;          // flat, pointing away from the camera
        private ParticleSystem tornado, tornadoDust, waveSpray;
        private Transform[] debris;
        private float[] debrisAngle, debrisRadius, debrisHeight, debrisSpeed;
        private float nextShot, jolt;
        private bool winnerHeld;
        private Light flashLamp;

        private void BeginShow()
        {
            var cam = Camera.main;
            behind = cam != null ? cam.transform.forward : Vector3.forward;
            behind.y = 0f;
            behind = behind.sqrMagnitude > 1e-4f ? behind.normalized : Vector3.forward;
            switch (kind)
            {
                case Kind.BigDaddy:
                    winner?.FinisherMove(0.9f, "RoarMutant", "Taunt");
                    winner?.Announce("DAAAD!");
                    break;
                case Kind.F5:
                    winner?.Announce("F5!");
                    tornado = GorillaStage.Flames(null, spot, new Vector3(1.8f, 0.1f, 1.8f), 0f, 0.8f);
                    made.Add(tornado.gameObject);
                    // Solid smoky grey, not glowing: a glow on top of a bright arena (the volcano) all but vanished.
                    Solid(tornado);
                    Recolor(tornado, new Color(0.78f, 0.78f, 0.82f), new Color(0.3f, 0.3f, 0.34f), 0.75f);
                    Spiral(tornado, 3.5f, 6.5f, 6f, 9f);
                    var m = tornado.main; m.startLifetime = new ParticleSystem.MinMaxCurve(1f, 1.6f); m.maxParticles = 1500;
                    tornadoDust = GorillaStage.Flames(null, spot, new Vector3(3.5f, 0.1f, 3.5f), 0f, 1.1f);
                    made.Add(tornadoDust.gameObject);
                    Solid(tornadoDust);
                    Recolor(tornadoDust, Dust, new Color(0.35f, 0.3f, 0.25f), 0.6f);
                    Spiral(tornadoDust, 0.6f, 1.6f, 5f, 7f);
                    MakeDebris();
                    break;
                case Kind.MindTide:
                    winner?.FinisherMove(0.8f, "Taunt", "Flex");
                    winner?.Announce("MIND OVER MATTER!");
                    // Glittering chrome light swirls round them as her mind takes hold.
                    var grip = GorillaStage.Flames(victim.transform, Vector3.up * victim.height * 0.5f, new Vector3(0.9f, victim.height * 0.8f, 0.9f), 90f, 0.25f);
                    made.Add(grip.gameObject);
                    Recolor(grip, Color.white, ChromeBlue, 0.7f);
                    Spiral(grip, 0.3f, 0.8f, 3f, 5f);
                    if (winner != null)
                    {
                        var hands = winner.Bone("RightHand");
                        if (hands != null)
                        {
                            var glow = GorillaStage.Flames(hands, Vector3.zero, Vector3.one * 0.1f, 60f, 0.2f);
                            made.Add(glow.gameObject);
                            Recolor(glow, Color.white, ChromeBlue, 0.8f);
                        }
                    }
                    break;
                case Kind.RoyalDecree:
                    winner?.FinisherMove(0.9f, "SwordPowerUp", "Flex");
                    winner?.Announce("BY ROYAL DECREE!");
                    rdCamSet = false; rdBeam = null; rdCrest = null; rdPool = null;
                    break;
                case Kind.MeteorDrop:
                    BeginMeteor();
                    break;
                case Kind.DragonForm:
                    BeginDragon();
                    break;
                case Kind.HydraulicSlam:
                    BeginSlam();
                    break;
                case Kind.CriticalMass:
                    BeginCriticalMass();
                    break;
                case Kind.GiantZinc:
                    winner?.FinisherMove(1f, "Flex", "Taunt");
                    winner?.Announce("SYSTEM OVERRIDE!");
                    break;
                default:
                    winner?.Holster(); // the hammer goes on his back: both hands for the gun
                    winner?.Announce("TIME TO PAY UP!");
                    MakeGun();
                    break;
            }
        }

        /// Drawn like smoke (it covers what's behind) instead of glowing light (which adds to it).
        private static void Solid(ParticleSystem ps)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            var sh = Shader.Find("Sprites/Default");
            if (r != null && sh != null) r.material = new Material(sh) { mainTexture = r.material.mainTexture };
        }

        private static void Spiral(ParticleSystem ps, float upMin, float upMax, float spinMin, float spinMax)
        {
            var v = ps.velocityOverLifetime;
            v.x = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            v.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            v.y = new ParticleSystem.MinMaxCurve(upMin, upMax);
            v.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
            v.orbitalY = new ParticleSystem.MinMaxCurve(spinMin, spinMax);
            v.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
            // Wider at the top, like a funnel.
            v.radial = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        }

        // ----- each frame -----

        private void RunShow(float t)
        {
            switch (kind)
            {
                case Kind.BigDaddy: RunBigDaddy(t); break;
                case Kind.F5: RunF5(t); break;
                case Kind.MindTide: RunMindTide(t); break;
                case Kind.GiantZinc: RunGiantZinc(t); break;
                case Kind.RoyalDecree: RunRoyalDecree(t); break;
                case Kind.MeteorDrop: RunMeteor(t); break;
                case Kind.DragonForm: RunDragon(t); break;
                case Kind.HydraulicSlam: RunSlam(t); break;
                case Kind.CriticalMass: RunCriticalMass(t); break;
                default: RunTommyGun(t); break;
            }
        }

        private void MoveShow(float t, out Vector3 move, out float turn)
        {
            move = Vector3.zero; turn = 0f;
            switch (kind)
            {
                case Kind.F5:
                {
                    float lift = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.3f) / 1f)) * 2.4f;
                    // Bobbing and jolted about by the flying junk.
                    move = Vector3.up * (lift + Mathf.Sin(t * 9f) * 0.12f * Mathf.Clamp01(t - 0.5f));
                    move += Quaternion.Euler(0f, t * 400f, 0f) * Vector3.forward * 0.5f * Mathf.Clamp01(t - 0.3f);
                    move += away * jolt * 0.25f;
                    turn = 360f * t * t;
                    if (t > F5Fling)
                    {
                        // Out of the funnel in an arc, spinning, and down hard into the mat (F5Land), where they stay.
                        float k = Mathf.Clamp01((t - F5Fling) / (F5Land - F5Fling));
                        move = Vector3.up * (Mathf.Lerp(2.4f, 0f, k * k) + 1.4f * Mathf.Sin(k * Mathf.PI) * (1f - k)) + away * F5Throw * S * k;
                        turn = 360f * F5Fling * F5Fling + 1100f * (Mathf.Min(t, F5Land) - F5Fling);
                    }
                    break;
                }
                case Kind.MindTide:
                {
                    // Up into the air (0.1 to 0.9 s), turning slowly, then slammed down into the wave (1.6 to 1.85 s).
                    float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.1f) / 0.8f)) * 2f;
                    float slam = Mathf.Clamp01((t - 1.6f) / 0.25f);
                    move = Vector3.up * (up * (1f - slam * slam) + Mathf.Sin(t * 3f) * 0.08f) + away * 1.2f * slam;
                    turn = t * 60f;
                    break;
                }
                case Kind.TommyGun:
                {
                    // Knocked back a little with every burst.
                    float k = Mathf.Clamp01((t - GunDraw) / 1.3f);
                    move = away * (2.4f * k + jolt * 0.06f);
                    break;
                }
                case Kind.RoyalDecree:
                {
                    // Raised slowly into the light, turning, then gone.
                    float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.6f) / 1.4f)) * 1.6f;
                    move = Vector3.up * (up + Mathf.Sin(t * 2.5f) * 0.05f);
                    turn = t * 40f;
                    break;
                }
                case Kind.MeteorDrop:
                    move = MeteorPush(t);
                    break;
                case Kind.HydraulicSlam:
                    move = SlamMove(t);
                    break;
                case Kind.CriticalMass:
                    move = CriticalMassMove(t);
                    break;
                case Kind.BigDaddy:
                    move = BigDaddyLift(t);
                    break;
            }
        }

        // ----- Big Daddy -----

        /// A giant copy of the winner (Giant Zinc, the meteor; Big Daddy is posed on his own: GorillaFinisherBigDaddy.cs).

        private void MakeGiant(string name, float size)
        {
            var src = winner != null ? winner.GetComponentInChildren<Animator>() : null;
            if (src == null) return;
            var go = Instantiate(src.gameObject);
            go.name = name;
            // He moves exactly like his son: every bone copies Intaragias's pose each frame (same skeleton).
            giantFrom = src.GetComponentsInChildren<Transform>(true);
            giantTo = go.GetComponentsInChildren<Transform>(true);
            made.Add(go);
            giant = go.transform;
            giantBase = src.transform.lossyScale;
            giant.localScale = giantBase * size;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.enabled = r is SkinnedMeshRenderer || r is MeshRenderer;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
            }
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>()) Destroy(ps.gameObject);
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>()) Destroy(mb);
            var animator = go.GetComponent<Animator>();
            if (animator != null) animator.enabled = false; // posed by copying below
            Pose(0.45f);
            if (kind == Kind.BigDaddy) { giantFrom = null; giantTo = null; BeginBigDaddy(go); } // he walks on his own (BigDaddy)
        }

        /// The giant's pose this frame: roaring (mouth wide) on the way in, snapping shut on the bite.
        private void Pose(float t)
        {
            if (giantFrom == null || giantTo == null || giantFrom.Length != giantTo.Length) return;
            for (int i = 1; i < giantTo.Length; i++) // not the top (that's where we put him)
            {
                if (giantFrom[i] == null || giantTo[i] == null) continue;
                giantTo[i].localRotation = giantFrom[i].localRotation;
                giantTo[i].localPosition = giantFrom[i].localPosition;
            }
        }

        // ----- Royal Decree (Sir Aurelius) -----
        // He raises his sword to the sky: a pillar of golden light comes down on them, lifts them off the floor
        // in a storm of gold sparkles, and they vanish in a flash.

        private static readonly Color RoyalGold = new Color(1f, 0.85f, 0.35f);
        private Light pillarLamp;

        private void RunRoyalDecree(float t)
        {
            if (rdCrest == null && rdBeam == null && t > RDCrest) MakeCrest();
            if (step == 0 && t > RDBeam)
            {
                step = 1;
                // A beam of golden light (GorillaFinisherCrest.cs).
                MakeBeam();
                var lampGo = new GameObject("Royal light");
                made.Add(lampGo);
                lampGo.transform.position = spot + Vector3.up * 4f;
                pillarLamp = lampGo.AddComponent<Light>();
                pillarLamp.type = LightType.Spot;
                pillarLamp.spotAngle = 30f;
                pillarLamp.range = 12f;
                pillarLamp.color = RoyalGold;
                lampGo.transform.rotation = Quaternion.LookRotation(Vector3.down);
                Burst(spot + Vector3.up * 0.2f, 30, Color.white, RoyalGold, 3f, 0.08f, -0.3f, true, 1.2f);
            }
            PlaceDecree(t);
            if (pillarLamp != null) pillarLamp.intensity = 3.2f * Mathf.Clamp01((t - RDBeam) / 0.4f) * (1f - Mathf.Clamp01((t - RDFade) / 0.5f));
            if (step == 1 && t > 2.05f)
            {
                step = 2;
                MoveShow(t, out var lifted, out _);
                Vector3 at = Chest + lifted;
                Hide();
                Burst(at, 80, Color.white, RoyalGold, 5f, 0.09f, -0.2f, true, 1.1f);
                GorillaSuperFx.Flash(at, RoyalGold, 1.4f, 0.3f);
                winner?.Announce("BANISHED.");
            }
        }

        // ----- Giant Zinc (Metal Zinc) -----
        // He overrides his own limits: steam and sparks burst off him and he grows into a robot four and a half
        // times his size, steps over them, lifts his foot and stomps them into the floor. Then he shrinks back.

        private readonly System.Collections.Generic.List<Renderer> winnerHidden = new System.Collections.Generic.List<Renderer>();
        private Vector3 zincFrom, zincTo, zincFace;
        private float zincFootTop;
        private Animator zincAnimator;
        private AnimatorCullingMode zincCull;

        /// How tall the giant on screen is right now (0 when there is none), so the camera can back off to fit him in.
        public static float GiantHeight { get; private set; }

        /// A camera shot the finisher wants right now (the arena camera uses it instead of its own while it's set).
        public static bool HasShot { get; private set; }
        public static Vector3 ShotPos { get; private set; }
        public static Vector3 ShotLook { get; private set; }
        /// The lens for that shot, in degrees (0 = the arena camera's own). A portrait close-up uses a long lens from further back,
        /// so a face isn't stretched by the camera being right up against it.
        public static float ShotFov { get; private set; }

        /// Giant Zinc's two shots, both from the side so the one on the floor is always in the picture:
        /// a wide one, low down and looking up, while he grows (the whole robot and them at his feet), then a cut
        /// to a shot at floor level for the stomp (his legs, and the foot coming down on them).
        private void ZincShot(float t)
        {
            if (winner == null || t < ZincGrow || t > ZincShrink + 0.1f) { HasShot = false; return; }
            Vector3 side = Vector3.Cross(Vector3.up, away);
            if (Vector3.Dot(side, -behind) < 0f) side = -side; // stay on the side the camera was already on
            float half = Mathf.Tan(19f * Mathf.Deg2Rad);
            var cam = Camera.main;
            if (cam != null) half = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float narrow = cam != null ? Mathf.Clamp(1.6f / Mathf.Max(0.1f, cam.aspect), 1f, 1.8f) : 1f; // a tall phone screen needs more room
            Vector3 floor = new Vector3(spot.x, 0f, spot.z);
            if (t < ZincGrown + 0.15f)
            {
                float tall = winner.height * ZincSize * 1.15f;
                Vector3 mid = Vector3.Lerp(floor, zincTo, 0.5f);
                float dist = tall * 0.55f / half * narrow;
                ShotPos = mid + side * dist + Vector3.up * 1.5f;
                ShotLook = mid + Vector3.up * tall * 0.45f;
            }
            else
            {
                // Down on the mat beside them, looking up a little: them lying there, his legs, the foot overhead.
                Vector3 mid = floor - away * 0.6f * winner.scale;
                float dist = 5.5f * narrow;
                ShotPos = mid + side * dist + Vector3.up * 0.45f + away * 0.4f;
                ShotLook = mid + Vector3.up * 1.6f;
            }
            HasShot = true;
        }
        private const float ZincSize = 4.5f, ZincGrow = 0.35f, ZincGrown = 1.25f, ZincShrink = 2.75f, ZincEnd = 3.3f;

        private void RunGiantZinc(float t)
        {
            if (step == 0 && t > ZincGrow)
            {
                step = 1;
                if (winner != null)
                {
                    zincFrom = new Vector3(winner.transform.position.x, 0f, winner.transform.position.z);
                    zincFace = away;
                    // His front foot comes down on them: the giant ends up standing just behind where they lie.
                    zincTo = new Vector3(spot.x, 0f, spot.z) - away * 0.35f * ZincSize * winner.scale;
                    MakeGiant("Giant Metal Zinc", 1f);
                    foreach (var r in winner.GetComponentsInChildren<Renderer>())
                        if (r.enabled && giant != null && !r.transform.IsChildOf(giant)) { r.enabled = false; winnerHidden.Add(r); }
                    // With all his renderers off his Animator would stop moving his bones, and the giant copies those bones.
                    zincAnimator = winner.GetComponentInChildren<Animator>();
                    if (zincAnimator != null) { zincCull = zincAnimator.cullingMode; zincAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
                }
                Burst(zincFrom + Vector3.up, 50, Color.white, new Color(0.75f, 0.75f, 0.8f), 5f, 0.4f, -0.2f, false, 1.2f); // steam
                Burst(zincFrom + Vector3.up, 30, new Color(1f, 0.9f, 0.5f), new Color(1f, 0.5f, 0.1f), 7f, 0.06f, 1f, true, 0.6f); // sparks
            }
            if (step == 1 && t > ZincGrown)
            {
                step = 2;
                zincFootTop = 0f;
                winner?.Announce("MAXIMUM SIZE.");
                winner?.FinisherMove(1f, "Knee", "FrontKick", "KickFront"); // full speed: the foot is back down at about 2.4 s, before he shrinks
            }
            if (step == 2)
            {
                // The stomp lands when a foot that went up high comes back down to the floor.
                float foot = ZincFootHeight();
                zincFootTop = Mathf.Max(zincFootTop, foot);
                // Measured against his size: at 4.5x a planted foot bone is already about half a metre up.
                float size = giant != null ? giant.localScale.y / Mathf.Max(0.001f, giantBase.y) : 1f;
                if ((zincFootTop > 0.28f * size && foot < 0.15f * size) || t > 2.6f)
                {
                    step = 3;
                    Hide();
                    Dent(spot, 1.0f); // about his footprint: at 2.6 it was a 7 m black disc that read as a big shadow once they were gone
                    Shockwave(spot, 9f);
                    Burst(spot + Vector3.up * 0.3f, 60, Dust, new Color(0.35f, 0.3f, 0.25f), 6f, 0.5f, 0.3f, false, 1.4f);
                    Burst(spot + Vector3.up * 0.3f, 40, new Color(1f, 0.9f, 0.5f), new Color(1f, 0.45f, 0.1f), 9f, 0.07f, 1.2f, true, 0.7f);
                    winner?.Announce("TERMINATED.");
                }
            }
        }

        private float ZincFootHeight()
        {
            if (giantTo == null) return 0f;
            float high = 0f;
            foreach (var b in giantTo)
                if (b != null && (b.name == "LeftFoot" || b.name == "RightFoot")) high = Mathf.Max(high, b.position.y);
            return high;
        }

        private void PlaceZinc(float t)
        {
            if (giant == null) { GiantHeight = 0f; return; }
            if (t > ZincEnd)
            {
                Destroy(giant.gameObject);
                giant = null;
                GiantHeight = 0f;
                RestoreZincAnimator();
                foreach (var r in winnerHidden) if (r != null) r.enabled = true;
                winnerHidden.Clear();
                return;
            }
            Pose(t);
            float grow = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - ZincGrow) / (ZincGrown - ZincGrow)));
            float shrink = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - ZincShrink) / (ZincEnd - ZincShrink)));
            float size = Mathf.Lerp(1f, ZincSize, grow * (1f - shrink));
            giant.localScale = giantBase * size;
            GiantHeight = winner != null ? winner.height * size : 0f;
            // As he grows he steps forward over them, and shrinks back where he stood.
            Vector3 at = Vector3.Lerp(zincFrom, zincTo, grow * (1f - shrink));
            if (t < ZincGrown) at += Random.insideUnitSphere * 0.04f * size; // shuddering as he grows
            at.y = 0f;
            giant.position = at;
            giant.rotation = Quaternion.LookRotation(zincFace);
        }

        // ----- F5 -----

        private void MakeDebris()
        {
            const int n = 16;
            debris = new Transform[n];
            debrisAngle = new float[n]; debrisRadius = new float[n]; debrisHeight = new float[n]; debrisSpeed = new float[n];
            for (int i = 0; i < n; i++)
            {
                Transform d = JunkModel(i);
                if (d != null) d.name = "Junk"; // Preston's crate, barrel and tire models (GorillaFinisherJunk.cs)
                else if (i % 3 == 0)
                {
                    d = Shape(PrimitiveType.Cylinder, "Barrel", new Color(0.45f, 0.25f, 0.12f, 1f));
                    d.localScale = new Vector3(0.45f, 0.32f, 0.45f);
                }
                else if (i % 3 == 1)
                {
                    d = Shape(PrimitiveType.Cube, "Crate", new Color(0.7f, 0.52f, 0.3f, 1f));
                    d.localScale = Vector3.one * Random.Range(0.4f, 0.6f);
                }
                else
                {
                    d = Shape(PrimitiveType.Cube, "Sign", i % 2 == 0 ? new Color(0.9f, 0.75f, 0.15f, 1f) : new Color(0.75f, 0.15f, 0.12f, 1f));
                    d.localScale = new Vector3(0.9f, 0.6f, 0.04f);
                }
                if (d.GetComponent<Renderer>() != null && d.name != "Junk") Lit(d);
                d.rotation = Random.rotation;
                debris[i] = d;
                debrisAngle[i] = i * 360f / n;
                debrisRadius[i] = Random.Range(1.6f, 3.2f);
                debrisHeight[i] = Random.Range(0.5f, 5f);
                debrisSpeed[i] = Random.Range(220f, 360f);
            }
        }

        /// Solid things get real lighting (crates and barrels, not paper cut-outs).
        private void Lit(Transform d)
        {
            var r = d.GetComponent<Renderer>();
            var c = r.sharedMaterial.color;
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { color = new Color(c.r, c.g, c.b, 1f) };
            mats.Add(m);
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        private void RunF5(float t)
        {
            float grow = Mathf.Clamp01(t / 0.4f) * (1f - Mathf.Clamp01((t - 2.8f) / 0.5f));
            if (tornado != null) { var e = tornado.emission; e.rateOverTime = 380f * grow; tornado.transform.position = spot; }
            if (tornadoDust != null) { var e = tornadoDust.emission; e.rateOverTime = 250f * grow; tornadoDust.transform.position = spot; }
            jolt = Mathf.MoveTowards(jolt, 0f, Time.deltaTime * 8f);
            if (debris != null)
            {
                for (int i = 0; i < debris.Length; i++)
                {
                    var d = debris[i];
                    if (d == null) continue;
                    debrisAngle[i] += debrisSpeed[i] * Time.deltaTime;
                    float r = debrisRadius[i] * (0.6f + 0.4f * Mathf.Clamp01(t * 2f)) * Mathf.Lerp(1f, 3f, Mathf.Clamp01((t - 2.8f) / 0.5f));
                    float y = debrisHeight[i] * (0.35f + 0.65f * Mathf.Clamp01(t * 1.5f)) + Mathf.Sin(t * 2f + i) * 0.3f;
                    d.position = spot + Quaternion.Euler(0f, debrisAngle[i], 0f) * Vector3.forward * r + Vector3.up * y;
                    d.position = ClearOfView(d.position, d.lossyScale.x * 0.6f); // never between the camera and Speed Zinc
                    d.Rotate(new Vector3(200f, 300f, 120f) * (0.5f + 0.25f * (i % 5)) * Time.deltaTime, Space.Self); // each its own spin
                }
            }
            // Every so often a piece flies in and smacks them.
            if (t > 0.7f && t < 2.6f && t > nextShot && debris != null)
            {
                nextShot = t + 0.22f;
                var d = debris[Random.Range(0, debris.Length)];
                Vector3 at = victim.transform.position + Vector3.up * (victim.height * 0.5f + 2.4f);
                if (d != null) GorillaSuperFx.Streak(d.position, at, new Color(1f, 1f, 1f), 0.08f, 0.12f);
                GorillaSlash.At(at, 0.9f * S, 1, Color.white);
                Burst(at, 10, new Color(1f, 0.95f, 0.7f), Dust, 3f, 0.15f, 0f, true, 0.4f);
                jolt = 1f;
            }
            if (step == 0 && t > F5Fling) { step = 1; winner?.Announce("SEE YOU ON THE MAT!"); }
            // Flung out of the funnel and slammed into the mat: a crater, dust and a shockwave, and they lie there.
            if (step == 1 && t > F5Land)
            {
                step = 2;
                Vector3 land = new Vector3(spot.x, 0f, spot.z) + away * F5Throw * S;
                Dent(land, 1.7f * S);
                Shockwave(land, 6f * S);
                GorillaSuperFx.Ring(land + Vector3.up * 0.05f, Color.white, 2f * S, 0.5f);
                Burst(land + Vector3.up * 0.1f, 80, Dust, new Color(0.35f, 0.3f, 0.25f), 5f, 0.7f, 0.25f, false, 1.4f);
                Burst(land + Vector3.up * 0.3f, 24, new Color(0.75f, 0.6f, 0.4f), Dust, 6f, 0.25f, 1f, true, 0.8f);
                victim.FallNow();
                jolt = 1f;
            }
        }

        // ----- Mind Tide -----

        private void RunMindTide(float t)
        {
            Vector3 waveAt = spot + away * 1.8f;
            if (step == 0 && t > WaveRise)
            {
                step = 1;
                MakeWave();
                // A towering wall of chrome water rises behind them.
                waveSpray = GorillaStage.Flames(null, waveAt, new Vector3(5.5f, 0.1f, 0.8f), 0f, 1f);
                made.Add(waveSpray.gameObject);
                waveSpray.transform.rotation = Quaternion.LookRotation(away);
                Recolor(waveSpray, ChromeBlue, new Color(0.15f, 0.45f, 0.8f), 0.4f);
                var v = waveSpray.velocityOverLifetime;
                v.y = new ParticleSystem.MinMaxCurve(5f, 8f);
                v.z = new ParticleSystem.MinMaxCurve(-1.6f, -0.6f); // curling over toward them
                var m = waveSpray.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.3f); m.maxParticles = 2000;
                m.gravityModifier = 0.6f;
                foam = SoftDisc("Chrome foam", new Color(ChromeBlue.r, ChromeBlue.g, ChromeBlue.b, 0.6f));
                foam.position = new Vector3(waveAt.x, 0.014f, waveAt.z);
                foam.rotation = Quaternion.LookRotation(Vector3.down, away);
                winner?.Announce("RISE!");
            }
            PlaceWave(t);
            // With the model, the spray and foam run along the foot of its face as it rolls in.
            if (mtWave != null && t < WaveCrash) waveAt = new Vector3(mtWave.position.x, 0f, mtWave.position.z) - away * (mtWaveSize.z * 0.45f);
            else if (mtWave != null && waveSpray != null) waveAt = waveSpray.transform.position; // stays where it broke
            if (mtWave != null) waveAt = new Vector3(spot.x, 0f, spot.z) + away * Mathf.Max(Vector3.Dot(waveAt - spot, away), -0.2f * S); // never past them onto her
            if (waveSpray != null) waveSpray.transform.position = waveAt;
            if (foam != null) foam.position = new Vector3(waveAt.x, 0.014f, waveAt.z);
            if (waveSpray != null)
            {
                float h = Mathf.Clamp01((t - 0.6f) / 0.6f) * (1f - Mathf.Clamp01((t - 2.1f) / 0.5f));
                var e = waveSpray.emission; e.rateOverTime = 600f * h;
                foam.localScale = new Vector3(6.5f * Mathf.Max(0.02f, h), 2.5f * Mathf.Max(0.02f, h), 1f);
            }
            if (step == 1 && t > 1.85f)
            {
                step = 2;
                // Slammed down into it: a huge splash, and the water takes them.
                Hide();
                Burst((mtWave != null ? spot : waveAt) + Vector3.up * 0.3f, mtWave != null ? 160 : 90, ChromeBlue, new Color(0.15f, 0.45f, 0.8f), 7f, 0.45f, 1.2f, true, 1f);
                Shockwave(waveAt, 4.5f);
                winner?.Announce("SPLASHDOWN!");
            }
        }

        // ----- Tommy Gun -----

        private void MakeGun()
        {
            if (winner == null) return;
            gun = new GameObject("Tommy gun").transform;
            made.Add(gun.gameObject);
            var prefab = Resources.Load<GameObject>("JackeNelson2/TommyGun");
            float s = winner.scale;
            if (prefab != null)
            {
                var model = Instantiate(prefab, gun, false);
                model.name = "Tommy gun model";
                // The model is built with its barrel along -Z (stock at +Z): turned round so the barrel leads.
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * model.transform.localRotation;
            }
            else
            {
                // A stand-in built from shapes until the real model arrives.
                var steel = new Color(0.15f, 0.15f, 0.17f, 1f);
                var wood = new Color(0.42f, 0.24f, 0.12f, 1f);
                Part(PrimitiveType.Cube, steel, new Vector3(0f, 0f, 0.15f), new Vector3(0.07f, 0.09f, 0.42f), Vector3.zero);
                Part(PrimitiveType.Cylinder, steel, new Vector3(0f, 0.01f, 0.52f), new Vector3(0.035f, 0.17f, 0.035f), new Vector3(90f, 0f, 0f));
                Part(PrimitiveType.Cylinder, steel, new Vector3(0f, -0.1f, 0.18f), new Vector3(0.2f, 0.04f, 0.2f), new Vector3(0f, 0f, 90f)); // the drum
                Part(PrimitiveType.Cube, wood, new Vector3(0f, -0.02f, -0.2f), new Vector3(0.06f, 0.11f, 0.3f), new Vector3(-8f, 0f, 0f)); // stock
                Part(PrimitiveType.Cube, wood, new Vector3(0f, -0.09f, 0.0f), new Vector3(0.05f, 0.12f, 0.06f), new Vector3(15f, 0f, 0f)); // grip
                Part(PrimitiveType.Cube, wood, new Vector3(0f, -0.08f, 0.36f), new Vector3(0.05f, 0.1f, 0.06f), new Vector3(15f, 0f, 0f)); // front grip
            }
            gunTip = new GameObject("Muzzle").transform;
            gunTip.SetParent(gun, false);
            gunTip.localPosition = new Vector3(0f, 0.13f, 0.72f); // the end of the barrel on the real model
            // The model is 1.17 m long: at his full scale it came out nearly two metres, too long for his arms to reach
            // both grips. Three quarters keeps it about half his height, like a real one.
            gun.localScale = Vector3.one * s * GunSize;
            var lampGo = new GameObject("Muzzle light");
            lampGo.transform.SetParent(gunTip, false);
            flashLamp = lampGo.AddComponent<Light>();
            flashLamp.type = LightType.Point;
            flashLamp.color = new Color(1f, 0.8f, 0.4f);
            flashLamp.range = 4f;
            flashLamp.intensity = 0f;
            AimGun(0f);
        }

        private void Part(PrimitiveType type, Color c, Vector3 at, Vector3 size, Vector3 euler)
        {
            var p = Shape(type, "Gun part", c);
            p.SetParent(gun, false);
            p.localPosition = at;
            p.localRotation = Quaternion.Euler(euler);
            p.localScale = size;
        }

        /// In his right hand, pointed at them.
        private const float GunSize = 0.75f;

        /// How long the draw takes before the first shot.
        private const float GunDraw = 1.25f;
        private bool gunOut;
        private Transform leftHold;
        private Renderer[] gunLooks;

        private void AimGun(float t)
        {
            if (gun == null || winner == null) return;
            // The draw, like a film: his left hand takes the edge of his coat and pulls it open (0 to 0.5 s), his right
            // hand reaches in under it (to 0.6 s) and comes out with the gun, barrel down, then sweeps it out and down
            // to his hip as the coat falls shut (0.6 to 1.05 s); the left hand takes the front grip if it can reach, a
            // beat to settle, and it fires. Every target is well inside his arms' reach, so the arms bend, never stretch.
            var body = BodyFrame();
            Vector3 at = body.chest;
            Vector3 dir = Chest - at; dir.y *= 0.3f;
            var face = dir.sqrMagnitude > 1e-4f ? dir.normalized : winner.Forward;
            Vector3 right = Vector3.Cross(Vector3.up, face).normalized;
            float s = winner.scale, k = body.k;
            Vector3 hip = at + face * 0.2f * s + Vector3.down * 0.12f * s;
            Vector3 aim = face;
            var rSh = winner.Bone("RightArm"); var rEl = winner.Bone("RightForeArm"); var rHa = winner.Bone("RightHand");
            var lSh = winner.Bone("LeftArm"); var lEl = winner.Bone("LeftForeArm"); var lHa = winner.Bone("LeftHand");
            float reach = 1f, lReach = 1f;
            if (rSh != null && rEl != null && rHa != null && lSh != null)
            {
                reach = (rSh.position - rEl.position).magnitude + (rEl.position - rHa.position).magnitude;
                lReach = lEl != null && lHa != null ? (lSh.position - lEl.position).magnitude + (lEl.position - lHa.position).magnitude : reach;
                // Firing from the hip, in front of him: the pistol grip just in front of his belly, a little to his
                // right, the gun lying across the front of his body toward them (he stands side-on, left shoulder to
                // them), so his body is behind the gun, never in front of it. Pulled in until the elbow is bent.
                hip = body.chest - body.left * 0.08f * k + body.fwd * 0.29f * k - body.up * 0.16f * k;
                for (int i = 0; i < 8 && (hip - rSh.position).magnitude > 0.85f * reach; i++)
                    hip = Vector3.Lerp(hip, rSh.position + body.fwd * 0.3f * k, 0.15f);
                Vector3 toThem = Chest - hip; toThem.y *= 0.3f;
                aim = toThem.sqrMagnitude > 1e-4f ? toThem.normalized : body.left;
                // never pointing back into him
                if (Vector3.Dot(aim, body.fwd) < 0f) aim = Vector3.ProjectOnPlane(aim, body.fwd).normalized;
                float g = 0.34f * GunSize * s; // pistol grip to front grip
                Vector3 baseAim = aim;
                for (int i = 0; i <= 10; i++)
                {
                    // swung a little more out in front of him until his left hand reaches the front grip
                    aim = Vector3.Slerp(baseAim, body.fwd, i * 0.06f).normalized;
                    if ((hip + aim * g - lSh.position).magnitude < 0.82f * lReach) break;
                }
            }
            // Inside his coat on the left of his chest, just under the cloth, where the gun hangs.
            Vector3 inside = body.chest + body.left * 0.17f * k + body.fwd * 0.17f * k - body.up * 0.08f * k;
            Vector3 clear = inside + body.fwd * 0.3f * k + body.up * 0.02f * k; // out past the coat before it swings down
            float pull = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.6f) / 0.45f));
            Vector3 grip = pull <= 0f ? inside : Vector3.Lerp(Vector3.Lerp(inside, clear, pull), Vector3.Lerp(clear, hip, pull), pull);
            // A short settle as it comes level (1.05 to 1.2 s), like racking it.
            float settle = Mathf.Sin(Mathf.Clamp01((t - 1.05f) / 0.15f) * Mathf.PI) * 0.6f;
            Quaternion hang = Quaternion.LookRotation(-body.up - body.fwd * 0.45f, body.fwd); // barrel down and tucked in against him, inside the coat
            gun.rotation = Quaternion.Slerp(hang, Quaternion.LookRotation(aim), pull) * Quaternion.Euler(-4f * jolt - 6f * settle, 0f, 0f);
            gun.position = grip - gun.rotation * (GripLocal * GunSize * s) - aim * 0.035f * s * jolt;
            // Out of sight until his hand is in the coat: it comes out from inside, it doesn't appear in the air.
            if (gunLooks == null) gunLooks = gun.GetComponentsInChildren<Renderer>(true);
            if (t > 0.62f) gunOut = true;
            foreach (var r in gunLooks) if (r != null) r.enabled = gunOut;
            // The coat: open from 0.2 to 0.5 s, falling shut again as the gun comes out.
            coatOpen = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.2f) / 0.3f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.75f) / 0.3f)));
            var p = winner.pose;
            if (p != null)
            {
                p.holding = null;
                p.swap = 1f;
                // Right hand: in to the coat (0.15 to 0.45 s), then it carries the gun.
                if (rightHold == null) { rightHold = new GameObject("Right hand hold").transform; made.Add(rightHold.gameObject); }
                rightHold.position = grip;
                p.rightAt = new GorillaBody.Anchor { bone = rightHold, local = Vector3.zero };
                p.holdRight = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.15f) / 0.3f));
                // Left hand: on the edge of the coat (it swings out with it), then on to the front grip if it reaches.
                if (leftHold == null) { leftHold = new GameObject("Left hand hold").transform; made.Add(leftHold.gameObject); }
                Vector3 lapel = CoatEdge(body, coatOpen * CoatAngle);
                // The front grip if his left hand reaches it; if not, the furthest spot along the gun it does reach
                // (under the drum), so the left hand is always on the gun, never left waving.
                Vector3 front = gun.TransformPoint(new Vector3(0f, -0.01f, 0.34f));
                bool reaches = false;
                for (float z = 0.34f; z > 0.1f && lSh != null; z -= 0.03f)
                {
                    front = gun.TransformPoint(new Vector3(0f, -0.03f, z));
                    if ((front - lSh.position).magnitude < 0.88f * lReach) { reaches = true; break; }
                }
                if (!reaches && lSh != null)
                {
                    // Out of reach this moment (his shoulder pulled back by the clip): as near the drum as the arm
                    // goes, still holding toward it, not thrown up in the air.
                    Vector3 drum = gun.TransformPoint(new Vector3(0f, -0.03f, 0.13f));
                    front = lSh.position + Vector3.ClampMagnitude(drum - lSh.position, 0.9f * lReach);
                    reaches = true;
                }
                float toGrip = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.8f) / 0.25f));
                leftHold.position = Vector3.Lerp(lapel, front, reaches ? toGrip : 0f);
                p.leftAt = new GorillaBody.Anchor { bone = leftHold, local = Vector3.zero };
                p.holdLeft = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.2f)) * (reaches ? 1f : 1f - toGrip);
                p.elbowsOut = new Vector3(0.35f, -0.7f, 0f);
                handsOnGun = true;
            }
            // In close on his chest from the front, a little to his left, to see the coat open and the gun come out;
            // then closer on the gun as it fires.
            if (t < GunDraw + 0.1f)
            {
                ShotLook = body.chest + body.fwd * 0.15f * k + body.left * 0.12f * k;
                ShotPos = ShotLook + (body.fwd * 1.8f - body.left * 0.8f + body.up * 0.15f) * k;
                HasShot = true;
            }
            else
            {
                Vector3 gunMid = gun.TransformPoint(new Vector3(0f, 0f, 0.3f));
                var headBone = winner.Bone("Head");
                if (t < GunDraw + 0.7f && headBone != null)
                {
                    // First, from where they stand (a little in front of him): his face as he looks at them and
                    // laughs, the gun across his belly firing toward the camera.
                    Vector3 toThem = Chest - headBone.position; toThem.y = 0f;
                    toThem = toThem.sqrMagnitude > 1e-4f ? toThem.normalized : body.left;
                    ShotLook = Vector3.Lerp(headBone.position, gunMid, 0.25f);
                    ShotPos = headBone.position + (toThem * 1.3f + body.fwd * 0.8f + body.up * 0.45f) * k;
                }
                else
                {
                    // Then three-quarters from the front on his right, the gun between him and the camera and them
                    // beyond its muzzle, knocked back.
                    ShotLook = Vector3.Lerp(gunMid, Chest, 0.25f) + body.up * 0.3f * k;
                    ShotPos = gunMid + (body.fwd * 2.1f - body.left * 1.25f + body.up * 0.35f) * k;
                }
                HasShot = true;
            }
        }

        /// The wrist on the pistol grip, in the gun's own frame (as the model is built: rear grip at the origin,
        /// barrel along +Z), before scaling.
        private static readonly Vector3 GripLocal = new Vector3(0f, -0.04f, -0.03f) / GunSize;
        private const float CoatAngle = 60f;
        private float coatOpen;
        private Transform rightHold, leftCoat;

        private struct Frame { public Vector3 chest, up, left, fwd; public float k; }

        /// His chest and which way it faces (not where he looks: he stands side-on to them), and how big he is
        /// against the model he was made from (0.48 between the shoulders).
        private Frame BodyFrame()
        {
            var f = new Frame();
            var hips = winner.Bone("Hips"); var sp2 = winner.Bone("Spine2") ?? winner.Bone("Spine1");
            var ls = winner.Bone("LeftArm"); var rs = winner.Bone("RightArm");
            f.chest = sp2 != null ? sp2.position : winner.transform.position + Vector3.up * winner.height * 0.6f;
            f.up = hips != null && sp2 != null ? (sp2.position - hips.position).normalized : Vector3.up;
            f.left = ls != null && rs != null ? Vector3.ProjectOnPlane(ls.position - rs.position, f.up) : -Vector3.Cross(Vector3.up, winner.Forward);
            f.k = ls != null && rs != null ? (ls.position - rs.position).magnitude / 0.48f : winner.scale;
            f.left = f.left.sqrMagnitude > 1e-6f ? f.left.normalized : Vector3.left;
            f.fwd = Vector3.Cross(f.up, f.left).normalized;
            return f;
        }

        /// The edge of his coat at the chest (where his left hand pulls it), opened by this many degrees on its seam.
        private Vector3 CoatEdge(Frame b, float degrees)
        {
            Vector3 hinge = b.chest + b.left * 0.27f * b.k - b.fwd * 0.02f * b.k + b.up * 0.13f * b.k;
            Vector3 edge = -b.left * 0.16f * b.k + b.fwd * 0.22f * b.k - b.up * 0.15f * b.k;
            return hinge + Quaternion.AngleAxis(CoatSign(b) * degrees, b.up) * edge;
        }

        /// Which way round the seam opens the coat: the edge swings forward, away from his chest.
        private static float CoatSign(Frame b)
        {
            Vector3 edge = -b.left * 0.16f + b.fwd * 0.22f;
            return Vector3.Dot(Quaternion.AngleAxis(10f, b.up) * edge, b.fwd) > Vector3.Dot(edge, b.fwd) ? 1f : -1f;
        }

        /// After he's posed: his coat front swung open (the model keeps it folded away otherwise), and the gun put
        /// where his right hand really is, so it's always in his hand.
        private void LateGun(float t)
        {
            if (gun == null || winner == null || !gun.gameObject.activeSelf) return;
            if (leftCoat == null) leftCoat = winner.Bone("LeftCoat");
            if (leftCoat != null && coatOpen > 0.01f)
            {
                var b = BodyFrame();
                leftCoat.localScale = Vector3.one;
                leftCoat.rotation = Quaternion.AngleAxis(CoatSign(b) * coatOpen * CoatAngle, b.up) * leftCoat.rotation;
            }
            Laugh(t);
            var hand = winner.Bone("RightHand");
            if (hand != null && winner.pose != null && winner.pose.holdRight > 0.99f && gunOut)
                gun.position += hand.position - gun.TransformPoint(GripLocal);
        }

        /// While he fires: he looks them in the eye and laughs, a fast "ha-ha-ha" with his mouth wide open, his head
        /// rocking back and his chest bouncing on each "ha". Done after he's posed, before the gun is put back in his
        /// hand, so the bounce can't take the gun out of it.
        private void Laugh(float t)
        {
            float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - (GunDraw - 0.15f)) / 0.15f))
                    * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - (GunDraw + 1.22f)) / 0.15f)));
            if (jaw == null) jaw = winner.GetComponent<GorillaJaw>();
            if (w < 0.01f) { if (jaw != null && laughing) { jaw.Override = -1f; jaw.Snap = false; } laughing = false; return; }
            if (!laughing)
            {
                laughing = true;
                GorillaImpact.Current?.Say(winner, GorillaImpact.Voice.Win); // his deep laugh, through the game's own voices
            }
            var b = BodyFrame();
            float ha = 0.5f + 0.5f * Mathf.Sin((t - GunDraw) * 2f * Mathf.PI * 6.5f); // 0 shut .. 1 on the "ha"
            if (jaw != null) { jaw.Snap = true; jaw.Override = w * (0.25f + 0.75f * ha); }
            // The chest bounces up and back a little on each "ha".
            var sp2 = winner.Bone("Spine2");
            Vector3 side = Vector3.Cross(b.up, b.fwd).normalized; // his right
            if (sp2 != null) sp2.rotation = Quaternion.AngleAxis(-2.5f * ha * w, side) * sp2.rotation;
            // Head and neck turned to look at their chest (the neck 40%, the head 60%), within what a neck can do.
            var neck = winner.Bone("Neck"); var head = winner.Bone("Head");
            if (neck == null || head == null) return;
            if (!lookSet) { lookLocal = Quaternion.Inverse(head.rotation) * b.fwd; lookSet = true; }
            Vector3 cur = head.rotation * lookLocal, target = Chest + b.up * 0.25f * b.k - head.position; // their face, about
            if (target.sqrMagnitude < 1e-4f) return;
            target.Normalize();
            float yaw = Mathf.Clamp(Vector3.SignedAngle(Vector3.ProjectOnPlane(cur, b.up), Vector3.ProjectOnPlane(target, b.up), b.up), -60f, 60f);
            Quaternion q1 = Quaternion.AngleAxis(yaw, b.up);
            Vector3 cur1 = q1 * cur, pitchAxis = Vector3.Cross(b.up, cur1).normalized; // his right: + tips the chin down
            float pitch = Vector3.SignedAngle(cur1, Vector3.ProjectOnPlane(target, pitchAxis), pitchAxis);
            // Up to 30° up, but only a little down, so his chin stays clear of his shoulder and his mouth shows.
            Quaternion q2 = Quaternion.AngleAxis(Mathf.Clamp(pitch, -30f, 8f), pitchAxis);
            Quaternion total = q2 * q1;
            neck.rotation = Quaternion.Slerp(Quaternion.identity, total, 0.4f * w) * neck.rotation;
            head.rotation = Quaternion.Slerp(Quaternion.identity, total, 0.6f * w) * head.rotation;
            // Rocking back on each laugh.
            Vector3 faceNow = head.rotation * lookLocal;
            Vector3 headSide = Vector3.Cross(b.up, faceNow).normalized;
            if (headSide.sqrMagnitude > 1e-4f) head.rotation = Quaternion.AngleAxis(-9f * ha * w, headSide) * head.rotation;
        }

        private GorillaJaw jaw;
        private bool laughing, lookSet;
        private Vector3 lookLocal;

        private bool handsOnGun;

        private void HandsOffGun()
        {
            if (!handsOnGun || winner == null || winner.pose == null) return;
            handsOnGun = false;
            var p = winner.pose;
            p.holdLeft = p.holdRight = 0f;
            p.leftAt = p.rightAt = default;
            p.elbowsOut = Vector3.zero;
            if (jaw != null) { jaw.Override = -1f; jaw.Snap = false; }
            laughing = false; lookSet = false;
        }

        private void RunTommyGun(float t)
        {
            if (gun != null && gun.gameObject.activeSelf) AimGun(t); // before the body is posed, so the hands land on it
            // He holds the gun out: the pose stops partway into the jab.
            jolt = Mathf.MoveTowards(jolt, 0f, Time.deltaTime * 6f);
            if (flashLamp != null) flashLamp.intensity = Mathf.MoveTowards(flashLamp.intensity, 0f, Time.deltaTime * 60f);
            if (t > GunDraw) victim.FallNow(); // still standing dazed through the draw (FINISH THEM): the first shots put them down
            if (t > GunDraw && t < GunDraw + 1.35f && t > nextShot && gunTip != null)
            {
                nextShot = t + 0.07f;
                Vector3 tip = gunTip.position;
                MoveShow(t, out var pushed, out _);
                Vector3 hit = Chest + pushed + Random.insideUnitSphere * 0.25f * S;
                GorillaSuperFx.Flash(tip, new Color(1f, 0.8f, 0.3f), 0.22f, 0.06f);
                GorillaSuperFx.Streak(tip, hit, new Color(1f, 0.85f, 0.4f), 0.025f, 0.06f);
                Burst(hit, 6, new Color(1f, 0.95f, 0.6f), new Color(1f, 0.5f, 0.1f), 3.5f, 0.08f, 1f, true, 0.3f);
                if (flashLamp != null) flashLamp.intensity = 3f;
                // A spent shell kicked out of the side.
                var shell = Shape(PrimitiveType.Cylinder, "Shell", new Color(0.85f, 0.65f, 0.2f, 1f));
                shell.position = gunTip.position - gunTip.forward * 0.4f;
                shell.localScale = new Vector3(0.025f, 0.03f, 0.025f);
                var fly = shell.gameObject.AddComponent<GorillaSuperRubble>();
                fly.vel = Vector3.Cross(Vector3.up, gunTip.forward) * Random.Range(1.5f, 2.5f) + Vector3.up * Random.Range(2f, 3f);
                Destroy(shell.gameObject, 1f);
                jolt = 1f;
            }
            if (step == 0 && t > GunDraw + 1.37f)
            {
                step = 1;
                winner?.Announce("NOTHING PERSONAL.");
                if (gun != null) gun.gameObject.SetActive(false); // back inside the jacket before he celebrates
                HasShot = false;
                HandsOffGun();
            }
        }

        /// Follows the hand after the fighter is posed this frame.
        private void LateShow(float t)
        {
            if (kind == Kind.BigDaddy) { if (trex != null) PlaceTRex(t); else PlaceBigDaddy(t); BigDaddyShot(t); }
            if (kind == Kind.GiantZinc) { PlaceZinc(t); ZincShot(t); }
            if (kind == Kind.MeteorDrop) { PlaceMeteor(t); MeteorShot(t); }
            if (kind == Kind.DragonForm) { PlaceDragon(t); DragonShot(t); }
            if (kind == Kind.MindTide) WaveShot(t);
            if (kind == Kind.F5) F5Shot(t);
            if (kind == Kind.RoyalDecree) DecreeShot(t);
            if (kind == Kind.HydraulicSlam) SlamShot(t);
            if (kind == Kind.CriticalMass) LateCriticalMass(t);
            if (kind == Kind.TommyGun) LateGun(t);
        }

        private void RestoreZincAnimator()
        {
            if (zincAnimator != null) zincAnimator.cullingMode = zincCull;
            zincAnimator = null;
        }

        private void ReleaseShow()
        {
            GiantHeight = 0f;
            HasShot = false;
            RestoreZincAnimator();
            if (winnerHeld && winner != null) winner.HoldPose(false);
            winnerHeld = false;
            foreach (var r in winnerHidden) if (r != null) r.enabled = true;
            winnerHidden.Clear();
            HandsOffGun();
            if (kind == Kind.CriticalMass) ReleaseCriticalMass();
        }
    }
}
