using UnityEngine;

namespace Bubba.Gorilla
{
    /// Castle Trebuchet (Sir Aurelius's LIGHTS OUT, Preston's pick and his notes): his giant siege catapult rolls in,
    /// its arm ends in a huge iron gauntlet that slams down on them and knocks them flat, two castle guards run out
    /// and roll them into its palm, he gives the order with his sword, and it hurls them high over the castle wall
    /// until they're a twinkle in the sky. Kid-safe: nobody gets hurt on screen, they just fly away.
    /// Filmed like a movie: its own shots, hard cuts.
    public partial class GorillaFinisher
    {
        // Beats (game seconds into the finisher).
        private const float TrebRollIn = 0.25f, TrebParked = 1.4f, TrebSlamStart = 1.55f, TrebSlamHit = 1.9f;
        private const float TrebTurn = 2.2f, TrebTurned = 2.8f, TrebGuardsIn = 2.3f, TrebGuardsAt = 3.2f;
        private const float TrebRoll = 3.3f, TrebRolled = 3.95f, TrebOrder = 4.2f, TrebChop = 4.6f;
        private const float TrebFire = 4.95f, TrebRelease = 5.5f, TrebSky = 6.1f, TrebTwinkle = 7.8f, TrebProud = 8.0f, TrebEnd = 9.1f;

        // The machine, in its own space (metres before scaling): it throws towards +Z.
        private const float TrebPivotY = 4.2f, TrebLong = 6.5f, TrebShort = 1.6f;
        private const float TrebRestAngle = 215f;  // the long arm pointing back and down to the ground
        private const float TrebReleaseAngle = 60f;
        private const float TrebStowed = 100f;     // upright while it rolls in
        private const float TrebHand = 1.1f;       // from the wrist to the middle of the palm

        private Transform treb, trebArm, trebWeight, trebHand;
        private readonly Transform[] trebWheels = new Transform[4];
        private readonly Transform[] trebGuards = new Transform[2];
        private readonly GameObject[] trebGuardModels = new GameObject[2];
        private readonly Vector3[] trebGuardFrom = new Vector3[2];
        private Vector3 trebFwd, trebSide, trebCamSide, trebBase, trebFrom, trebKnocked, trebFlyFrom;
        private float trebScale, trebFit, trebWheelTurn, lastTrebT, trebGuardY;
        private int trebStep;
        private Quaternion trebKnightRot;
        private bool trebKnightSet;
        private GorillaHeldSword trebSword;

        /// His sword goes back to doing what the fight says.
        private void ReleaseTrebSword()
        {
            if (trebSword != null) trebSword.force = -1;
            trebSword = null;
        }
        // Their whole transform is set while they're knocked, rolled and thrown; taken back first thing every frame.
        private bool trebMoved;
        private Vector3 trebMovedPos;
        private Quaternion trebMovedRot;

        private static readonly Color TrebWood = new Color(0.52f, 0.36f, 0.22f);
        private static readonly Color TrebDark = new Color(0.32f, 0.22f, 0.14f);
        private static readonly Color TrebIron = new Color(0.25f, 0.25f, 0.27f);
        private static readonly Color TrebSteel = new Color(0.86f, 0.7f, 0.36f); // gold, like his own armour

        private void BeginTrebuchet()
        {
            trebStep = 0; trebWheelTurn = 0f; lastTrebT = 0f; trebKnightSet = false; trebMoved = false;
            trebScale = Mathf.Max(0.9f, S) * 0.9f;
            // It throws away from the camera: in the Castle Tournament that's towards the castle wall.
            var cam = Camera.main;
            Vector3 f = cam != null ? cam.transform.forward : Vector3.forward;
            f.y = 0f;
            trebFwd = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
            trebSide = Vector3.Cross(Vector3.up, trebFwd);
            Vector3 knight = winner != null ? winner.transform.position : spot - trebSide * 2f;
            // The camera works from the side away from him, so he never stands in the way.
            trebCamSide = Vector3.Dot(knight - spot, trebSide) > 0f ? -trebSide : trebSide;
            // The gauntlet comes down right where they stand; the machine stands beyond them.
            trebFit = Mathf.Max(1f, victim.height / (1.8f * trebScale));
            Vector3 restTip = new Vector3(0f, TrebPivotY, 0f) + TrebDir(TrebRestAngle) * TrebLong;
            trebBase = spot + trebFwd * (-restTip.z + TrebHand * trebFit) * trebScale;
            trebBase.y = 0f;
            // Knocked back towards us by the blow, then rolled back into the palm.
            trebKnocked = spot - trebFwd * 1.7f * S;
            // It rolls in from far off behind them, on its own wheels, towards us.
            trebFrom = trebBase + trebFwd * 18f * trebScale;

            BuildTrebuchet();
            PlaceTrebuchet(trebFrom);
            PoseTreb(0f);
            MakeTrebGuards();

            // His sword out, in his hand, for the whole movie (the stance and the order need it).
            trebSword = winner != null ? winner.GetComponentInChildren<GorillaHeldSword>() : null;
            if (trebSword != null) trebSword.force = 1;
            winner?.FinisherMove(1f, "SwordGuard", "Idle");
            winner?.Announce("BRING FORTH THE TREBUCHET!");
        }

        /// Solid wood and iron with real light on it, not flat cut-outs.
        private Material TrebMat(Color c)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null || UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null) shader = Shader.Find("Standard");
            var m = new Material(shader) { color = c };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.15f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
            mats.Add(m);
            return m;
        }

        private Transform TrebPart(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 size, Quaternion rot, Material m)
        {
            var g = GameObject.CreatePrimitive(type);
            g.name = name;
            Destroy(g.GetComponent<Collider>());
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = rot;
            g.transform.localScale = size;
            return g.transform;
        }

        /// A beam from a to b (in the parent's space), thickness w.
        private Transform TrebBeam(string name, Transform parent, Vector3 a, Vector3 b, float w, Material m)
        {
            Vector3 d = b - a;
            return TrebPart(PrimitiveType.Cube, name, parent, (a + b) * 0.5f, new Vector3(w, w, d.magnitude), Quaternion.LookRotation(d), m);
        }

        /// The star that winks where they vanish, big enough to see from far off.
        private void TrebSparkle(Vector3 at)
        {
            var cam = Camera.main;
            float far = cam != null ? Vector3.Distance(cam.transform.position, at) : 60f;
            float size = Mathf.Max(1f, far * 0.06f);
            Quaternion face = Quaternion.LookRotation(cam != null ? cam.transform.forward : trebFwd);
            for (int i = 0; i < 4; i++)
            {
                var ray = Shape(PrimitiveType.Cube, "Twinkle", new Color(1f, 1f, 0.85f, 1f));
                ray.position = at;
                ray.rotation = face * Quaternion.Euler(0f, 0f, i * 45f);
                ray.localScale = new Vector3(size * (i % 2 == 0 ? 1f : 0.55f), size * 0.06f, 0.01f);
                Destroy(ray.gameObject, 0.5f);
            }
            GorillaSuperFx.Flash(at, Color.white, size * 0.4f, 0.45f);
        }

        /// Taken back first thing every frame, so the fighter's own code sees them where they really are.
        private void UnmoveTrebVictim()
        {
            if (!trebMoved || victim == null) return;
            trebMoved = false;
            victim.transform.SetPositionAndRotation(trebMovedPos, trebMovedRot);
        }

        private void BuildTrebuchet()
        {
            var wood = TrebMat(TrebWood);
            var dark = TrebMat(TrebDark);
            var iron = TrebMat(TrebIron);
            var steel = TrebMat(TrebSteel);
            if (steel.HasProperty("_Metallic")) steel.SetFloat("_Metallic", 0.6f);
            if (steel.HasProperty("_Glossiness")) steel.SetFloat("_Glossiness", 0.55f);
            if (steel.HasProperty("_Smoothness")) steel.SetFloat("_Smoothness", 0.55f);
            treb = new GameObject("Castle trebuchet").transform;
            made.Add(treb.gameObject);
            treb.localScale = Vector3.one * trebScale;

            // The base: two long rails, cross beams, four big wheels.
            for (int s = -1; s <= 1; s += 2)
            {
                TrebBeam("Rail", treb, new Vector3(1.1f * s, 0.75f, -3f), new Vector3(1.1f * s, 0.75f, 3f), 0.32f, wood);
                // The A-frame towers up to the axle, braced.
                TrebBeam("Tower back", treb, new Vector3(1.1f * s, 0.75f, -2.2f), new Vector3(1.1f * s, TrebPivotY, 0f), 0.26f, wood);
                TrebBeam("Tower front", treb, new Vector3(1.1f * s, 0.75f, 2.2f), new Vector3(1.1f * s, TrebPivotY, 0f), 0.26f, wood);
                TrebBeam("Brace", treb, new Vector3(1.1f * s, 2.2f, -1.25f), new Vector3(1.1f * s, 2.2f, 1.25f), 0.18f, dark);
            }
            foreach (float z in new[] { -2.8f, -1.2f, 1.2f, 2.8f })
                TrebBeam("Cross beam", treb, new Vector3(-1.25f, 0.75f, z), new Vector3(1.25f, 0.75f, z), 0.24f, dark);
            TrebPart(PrimitiveType.Cylinder, "Axle", treb, new Vector3(0f, TrebPivotY, 0f), new Vector3(0.24f, 1.35f, 0.24f), Quaternion.Euler(0f, 0f, 90f), iron);
            int w = 0;
            foreach (float z in new[] { -2.3f, 2.3f })
                for (int s = -1; s <= 1; s += 2)
                {
                    var wheel = new GameObject("Wheel").transform;
                    wheel.SetParent(treb, false);
                    wheel.localPosition = new Vector3(1.42f * s, 0.55f, z);
                    TrebPart(PrimitiveType.Cylinder, "Wheel rim", wheel, Vector3.zero, new Vector3(1.1f, 0.09f, 1.1f), Quaternion.Euler(0f, 0f, 90f), dark);
                    TrebPart(PrimitiveType.Cube, "Spoke", wheel, Vector3.zero, new Vector3(0.2f, 1.0f, 0.1f), Quaternion.identity, wood);
                    TrebPart(PrimitiveType.Cube, "Spoke", wheel, Vector3.zero, new Vector3(0.2f, 0.1f, 1.0f), Quaternion.identity, wood);
                    trebWheels[w++] = wheel;
                }

            // The throwing arm turns on the axle: long end towards +Z of its own space, short end back.
            trebArm = new GameObject("Arm").transform;
            trebArm.SetParent(treb, false);
            trebArm.localPosition = new Vector3(0f, TrebPivotY, 0f);
            TrebPart(PrimitiveType.Cube, "Arm beam", trebArm, new Vector3(0f, 0f, (TrebLong - TrebShort) * 0.5f), new Vector3(0.3f, 0.36f, TrebLong + TrebShort), Quaternion.identity, wood);
            TrebPart(PrimitiveType.Cube, "Arm band", trebArm, new Vector3(0f, 0f, TrebLong * 0.5f), new Vector3(0.34f, 0.4f, 0.14f), Quaternion.identity, iron);
            TrebPart(PrimitiveType.Cube, "Arm band", trebArm, new Vector3(0f, 0f, -TrebShort * 0.6f), new Vector3(0.34f, 0.4f, 0.14f), Quaternion.identity, iron);

            // The counterweight: a big iron-bound crate of stones that hangs straight down from the short end.
            trebWeight = new GameObject("Counterweight").transform;
            trebWeight.SetParent(treb, false);
            TrebPart(PrimitiveType.Cube, "Weight box", trebWeight, new Vector3(0f, -0.95f, 0f), new Vector3(1.5f, 1.3f, 1.3f), Quaternion.identity, dark);
            TrebPart(PrimitiveType.Cube, "Weight band", trebWeight, new Vector3(0f, -0.65f, 0f), new Vector3(1.56f, 0.14f, 1.36f), Quaternion.identity, iron);
            TrebPart(PrimitiveType.Cube, "Weight band", trebWeight, new Vector3(0f, -1.3f, 0f), new Vector3(1.56f, 0.14f, 1.36f), Quaternion.identity, iron);
            TrebBeam("Weight strap", trebWeight, new Vector3(-0.5f, -0.3f, 0f), new Vector3(0f, 0f, 0f), 0.08f, iron);
            TrebBeam("Weight strap", trebWeight, new Vector3(0.5f, -0.3f, 0f), new Vector3(0f, 0f, 0f), 0.08f, iron);

            // The giant gauntlet on the end of the arm. Its own space: the wrist at the origin, fingers towards +Z,
            // the palm facing +Y. Sized to whoever it has to hold (the machine itself is scaled already).
            trebHand = new GameObject("Gauntlet").transform;
            trebHand.SetParent(treb, false);
            trebHand.localScale = Vector3.one * trebFit;
            var hand = trebHand;
            TrebPart(PrimitiveType.Cylinder, "Cuff", hand, new Vector3(0f, 0.05f, -0.15f), new Vector3(0.95f, 0.3f, 0.75f), Quaternion.Euler(90f, 0f, 0f), steel);
            TrebPart(PrimitiveType.Cube, "Cuff rim", hand, new Vector3(0f, 0.05f, -0.42f), new Vector3(1.05f, 0.7f, 0.1f), Quaternion.identity, iron);
            TrebPart(PrimitiveType.Cube, "Palm", hand, new Vector3(0f, -0.05f, TrebHand * 0.85f), new Vector3(1.5f, 0.26f, 1.4f), Quaternion.identity, steel);
            // The back of the hand, domed, so it isn't a flat slab.
            TrebPart(PrimitiveType.Sphere, "Back of hand", hand, new Vector3(0f, -0.14f, TrebHand * 0.85f), new Vector3(1.62f, 0.42f, 1.55f), Quaternion.identity, steel);
            TrebPart(PrimitiveType.Capsule, "Knuckle plate", hand, new Vector3(0f, -0.2f, TrebHand * 0.85f + 0.6f), new Vector3(0.22f, 0.85f, 0.3f), Quaternion.Euler(0f, 0f, 90f), iron);
            float root = TrebHand * 0.85f + 0.75f;
            for (int i = 0; i < 4; i++)
            {
                float x = -0.57f + i * 0.38f;
                float len = i == 0 || i == 3 ? 0.85f : 1f; // the little and first fingers a bit shorter
                // Each finger: a round knuckle and three plates, bending up more at each joint like a cupped hand.
                TrebPart(PrimitiveType.Sphere, "Knuckle", hand, new Vector3(x, -0.02f, root), new Vector3(0.36f, 0.36f, 0.36f), Quaternion.identity, iron);
                Vector3 at = new Vector3(x, -0.02f, root);
                float bend = 0f;
                for (int j = 0; j < 3; j++)
                {
                    bend += j == 0 ? 10f : 32f;
                    float seg = (j == 0 ? 0.42f : j == 1 ? 0.34f : 0.28f) * len;
                    Vector3 dir = Quaternion.Euler(-bend, 0f, 0f) * Vector3.forward;
                    TrebPart(PrimitiveType.Capsule, "Finger", hand, at + dir * seg * 0.5f, new Vector3(0.3f, seg * 0.5f + 0.15f, 0.28f), Quaternion.FromToRotation(Vector3.up, dir), steel);
                    at += dir * seg;
                    if (j < 2) TrebPart(PrimitiveType.Sphere, "Joint", hand, at, new Vector3(0.26f, 0.26f, 0.26f), Quaternion.identity, iron);
                }
            }
            TrebPart(PrimitiveType.Sphere, "Thumb knuckle", hand, new Vector3(0.9f, 0.0f, TrebHand * 0.45f), new Vector3(0.42f, 0.42f, 0.42f), Quaternion.identity, iron);
            TrebPart(PrimitiveType.Capsule, "Thumb", hand, new Vector3(1.05f, 0.2f, TrebHand * 0.8f), new Vector3(0.34f, 0.45f, 0.32f), Quaternion.Euler(-35f, -30f, 0f) * Quaternion.Euler(90f, 0f, 0f), steel);
        }

        private void PlaceTrebuchet(Vector3 at)
        {
            treb.SetPositionAndRotation(at, Quaternion.LookRotation(trebFwd));
        }

        /// The arm's long end at elevation phi (degrees from straight ahead, up towards the sky), in the machine's space.
        private static Vector3 TrebDir(float phi) => new Vector3(0f, Mathf.Sin(phi * Mathf.Deg2Rad), Mathf.Cos(phi * Mathf.Deg2Rad));

        private Vector3 TrebTip(float phi) => treb.TransformPoint(new Vector3(0f, TrebPivotY, 0f) + TrebDir(phi) * TrebLong);

        /// The arm's angle at time t.
        private static float TrebArmAngle(float t)
        {
            if (t < TrebSlamStart) return TrebStowed;
            if (t < TrebSlamHit)
            {
                // Down it comes, faster and faster.
                float k = (t - TrebSlamStart) / (TrebSlamHit - TrebSlamStart);
                return Mathf.Lerp(TrebStowed, TrebRestAngle, k * k);
            }
            if (t < TrebTurn)
            {
                // A little bounce off the floor.
                float k = (t - TrebSlamHit) / (TrebTurn - TrebSlamHit);
                return TrebRestAngle - Mathf.Sin(k * Mathf.PI) * 6f;
            }
            if (t < TrebTurned)
            {
                // Lifts a little while the gauntlet turns palm up, and lays it back down.
                float k = (t - TrebTurn) / (TrebTurned - TrebTurn);
                return TrebRestAngle - Mathf.Sin(k * Mathf.PI) * 16f;
            }
            if (t < TrebFire) return TrebRestAngle;
            if (t < TrebRelease)
            {
                float k = (t - TrebFire) / (TrebRelease - TrebFire);
                return TrebRestAngle - (TrebRestAngle - TrebReleaseAngle) * k * k; // faster and faster as the weight drops
            }
            float u = t - TrebRelease;
            // On past upright in one big swing, then still (matches the speed at the release).
            return 90f - 30f * Mathf.Exp(-4f * u) * (Mathf.Cos(5f * u) + 4.55f * Mathf.Sin(5f * u));
        }

        /// How far the gauntlet has turned palm up (0: palm down, for the blow; 1: palm up, to hold them).
        private static float TrebPalmUp(float t) => Mathf.SmoothStep(0f, 1f, (t - TrebTurn - 0.05f) / (TrebTurned - TrebTurn - 0.15f));

        /// Puts the arm, weight and gauntlet where they are at time t.
        private void PoseTreb(float t)
        {
            float phi = TrebArmAngle(t);
            Vector3 d = TrebDir(phi);
            trebArm.localRotation = Quaternion.AngleAxis(-phi, Vector3.right); // +Z turned up to the angle
            trebWeight.localPosition = new Vector3(0f, TrebPivotY, 0f) - d * TrebShort;
            trebWeight.localRotation = Quaternion.identity;

            // The gauntlet: straight on from the arm in the air; laid flat on the floor when it comes down.
            Vector3 tip = TrebTip(phi);
            Vector3 along = treb.TransformDirection(d);
            float floor = Mathf.Clamp01(1f - (tip.y - 0.5f * trebScale) / (1.6f * trebScale));
            Vector3 fwd = Vector3.Slerp(along, -trebFwd, floor).normalized;
            Vector3 armUp = treb.TransformDirection(new Vector3(0f, Mathf.Cos(phi * Mathf.Deg2Rad), -Mathf.Sin(phi * Mathf.Deg2Rad)));
            Vector3 palm = Vector3.Slerp(armUp, Vector3.up, floor);
            // Palm down for the blow, turned over (round its own length) to hold them.
            float over = t < TrebTurn ? 0f : TrebPalmUp(t);
            palm = Quaternion.AngleAxis(180f * (1f - over), fwd) * palm;
            if (t >= TrebFire) palm = armUp; // holding them as it throws
            trebHand.SetPositionAndRotation(tip - Vector3.up * floor * 0.3f * trebScale, Quaternion.LookRotation(fwd, palm)); // resting on the floor
        }

        /// The middle of the palm, in the world.
        private Vector3 TrebPalm => trebHand.TransformPoint(new Vector3(0f, 0.1f, TrebHand * 0.85f));

        /// Two castle guards: copies of the knight in plain steel, posed by hand.
        private void MakeTrebGuards()
        {
            var model = winner != null && winner.pose != null ? winner.pose.model : null;
            if (model == null || winner.body == null) return;
            for (int i = 0; i < 2; i++)
            {
                var holder = new GameObject("Castle guard").transform;
                made.Add(holder.gameObject);
                holder.SetPositionAndRotation(winner.body.position, winner.body.rotation);
                var copy = Instantiate(model.gameObject, model.position, model.rotation);
                copy.name = "Guard model";
                foreach (var c in copy.GetComponentsInChildren<Collider>()) Destroy(c);
                var an = copy.GetComponent<Animator>();
                if (an != null) an.enabled = false;
                // Only the look comes along: the knight's own scripts (his sword trail) would run on the copy too.
                foreach (var mb in copy.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(mb);
                copy.transform.SetParent(holder, true);
                copy.transform.localScale = model.lossyScale * 0.92f;
                foreach (var r in copy.GetComponentsInChildren<Renderer>())
                {
                    var ms = r.materials; // copies: the knight keeps his gold
                    foreach (var m in ms)
                    {
                        mats.Add(m);
                        // Plain polished steel: his gold and purple painting left off, the dents and rivets kept.
                        Color c = new Color(0.72f, 0.74f, 0.78f);
                        m.mainTexture = null;
                        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
                        if (m.HasProperty("_Color")) m.color = c;
                        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.7f);
                        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.5f);
                        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.5f);
                    }
                    r.materials = ms;
                    if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
                }
                trebGuards[i] = holder;
                trebGuardModels[i] = copy;
                trebGuardY = winner.body.position.y;
                // They come running in from the side away from him.
                trebGuardFrom[i] = trebKnocked + trebCamSide * (9f + i * 1.5f) - trebFwd * (1.5f + i * 1.2f);
                holder.position = new Vector3(trebGuardFrom[i].x, trebGuardY, trebGuardFrom[i].z);
                holder.gameObject.SetActive(false);
            }
        }

        private Vector3 TrebGuardPush(int i) => trebKnocked - trebFwd * 0.85f * S + trebSide * (i == 0 ? 0.55f : -0.55f) * S;

        private void PoseTrebGuard(int i, float t)
        {
            var g = trebGuards[i];
            var copy = trebGuardModels[i];
            if (g == null || copy == null || winner == null || winner.anim == null) return;
            bool on = t > TrebGuardsIn && t < TrebFire; // marched off before the throw
            if (g.gameObject.activeSelf != on) g.gameObject.SetActive(on);
            if (!on) return;
            Vector3 push = TrebGuardPush(i);
            Vector3 at; Vector3 face; string clip; float part;
            float lag = i * 0.12f;
            if (t < TrebGuardsAt + lag)
            {
                // Running in.
                float k = Mathf.Clamp01((t - TrebGuardsIn - lag) / (TrebGuardsAt - TrebGuardsIn));
                at = Vector3.Lerp(trebGuardFrom[i], push, k);
                face = push - trebGuardFrom[i];
                clip = winner.anim.Has("RunArc") ? "RunArc" : "GorillaRun";
                part = Mathf.Repeat((t - TrebGuardsIn) * 1.6f, 1f);
            }
            else if (t < TrebRolled + 0.15f)
            {
                // Heave! Shoving them along as they roll.
                float k = Mathf.Clamp01((t - TrebRoll) / (TrebRolled - TrebRoll));
                at = push + trebFwd * (Vector3.Distance(trebKnocked, TrebPalm) - 0.6f * S) * Mathf.SmoothStep(0f, 1f, k) * 0.8f;
                face = trebFwd;
                clip = "ThrowA";
                part = Mathf.Lerp(0.15f, 0.55f, Mathf.Clamp01((t - TrebGuardsAt) / (TrebRolled - TrebGuardsAt)));
            }
            else
            {
                // Step back and stand to attention; turn to watch it fly.
                float k = Mathf.SmoothStep(0f, 1f, (t - TrebRolled - 0.15f) / 0.5f);
                Vector3 shoved = push + trebFwd * (Vector3.Distance(trebKnocked, TrebPalm) - 0.6f * S) * 0.8f;
                at = shoved - trebFwd * 1.4f * S * k + trebSide * (i == 0 ? 0.6f : -0.6f) * S * k;
                face = t < TrebFire ? -trebFwd * 0.3f + trebCamSide * 0.2f : trebFwd;
                clip = t < TrebFire ? "SwordGuard" : "Idle";
                part = 0.3f;
            }
            face.y = 0f;
            g.position = new Vector3(at.x, trebGuardY, at.z);
            if (face.sqrMagnitude > 1e-4f) g.rotation = Quaternion.LookRotation(face);
            var c = winner.anim.Clip(clip) ?? winner.anim.Clip("Idle");
            if (c != null) c.SampleAnimation(copy, c.length * part);
        }

        /// Where they fly after the release: up and away over the wall, tumbling, until they're gone.
        private Vector3 TrebFlight(float u)
        {
            const float ahead = 42f, up = 30f, g = 14f; // over the wall and the keep (Castle: wall 84 m off, 13 m tall)
            return trebFlyFrom + trebFwd * ahead * u + Vector3.up * (up * u - 0.5f * g * u * u);
        }

        private void Trebuchet(float t)
        {
            float dt = Mathf.Max(0f, t - lastTrebT); lastTrebT = t;
            if (treb == null) return;
            if (t > TrebEnd) ReleaseTrebSword();
            if (t > TrebProud) // gone on the cut from the sky to him (the machine is out of the sky shot's view by then)
            {
                if (treb.gameObject.activeSelf)
                {
                    treb.gameObject.SetActive(false);
                    foreach (var g in trebGuards) if (g != null) g.gameObject.SetActive(false);
                }
            }

            // Rolls in and stops with a jolt.
            if (t < TrebParked + 0.05f)
            {
                float k = Mathf.Clamp01((t - TrebRollIn) / (TrebParked - TrebRollIn));
                float e = 1f - (1f - k) * (1f - k);
                Vector3 was = treb.position;
                PlaceTrebuchet(Vector3.Lerp(trebFrom, trebBase, e));
                float moved = Vector3.Dot(treb.position - was, trebFwd);
                trebWheelTurn += moved / (0.55f * trebScale) * Mathf.Rad2Deg;
                foreach (var wh in trebWheels) if (wh != null) wh.localRotation = Quaternion.AngleAxis(trebWheelTurn, Vector3.right);
                if (k > 0f && k < 1f && GorillaClock.frame % 3 == 0)
                    GorillaSuperFx.Puff(treb.position + Vector3.up * 0.15f, new Color(0.62f, 0.55f, 0.45f, 0.5f), 0.6f * trebScale, 0.7f);
            }
            if (trebStep == 0 && t > TrebParked)
            {
                trebStep = 1;
                Burst(trebBase + Vector3.up * 0.2f, 40, Dust, new Color(0.45f, 0.4f, 0.33f), 3f, 0.5f, 0.4f, false, 1f);
            }
            PoseTreb(t);
            for (int i = 0; i < 2; i++) PoseTrebGuard(i, t);

            // The knight: faces them, then turns to watch them fly, then to us.
            if (winner != null && winner.body != null)
            {
                Vector3 look = t < TrebOrder ? spot - winner.transform.position : t < TrebFire ? TrebOrderDir : t < TrebProud ? trebFwd : TrebProudCam() - winner.body.position;
                look.y = 0f;
                if (!trebKnightSet) { trebKnightRot = winner.body.rotation; trebKnightSet = true; }
                if (look.sqrMagnitude > 1e-4f) trebKnightRot = Quaternion.Slerp(trebKnightRot, Quaternion.LookRotation(look), 1f - Mathf.Exp(-8f * dt));
            }

            if (trebStep == 1 && t > TrebSlamStart - 0.15f)
            {
                trebStep = 2;
                winner?.FinisherMove(1.1f, "SwordChop", "SwordHeavy", "Hook"); // he points it down at them
            }
            if (trebStep == 2 && t > TrebSlamHit)
            {
                trebStep = 3;
                victim.FallNow();
                victim.anim.Skip(0.7f); // flat on the floor at once
                Burst(spot + Vector3.up * 0.2f, 60, Dust, new Color(0.45f, 0.4f, 0.33f), 5f, 0.7f, 0.4f, false, 1.2f);
                Burst(spot + Vector3.up * 0.4f, 25, Color.white, Dust, 4f, 0.3f, 0f, true, 0.5f);
            }
            if (trebStep == 3 && t > TrebGuardsIn)
            {
                trebStep = 4;
                winner?.FinisherMove(1f, "SwordGuard", "Idle");
                winner?.Announce("GUARDS!");
            }
            if (trebStep == 4 && t > TrebRolled)
            {
                trebStep = 5;
                Burst(TrebPalm + Vector3.up * 0.2f, 20, Dust, new Color(0.45f, 0.4f, 0.33f), 2f, 0.35f, 0.4f, false, 0.7f);
            }
            if (trebStep == 5 && t > TrebOrder)
            {
                trebStep = 6;
                winner?.FinisherMove(1f, "SwordGuard", "Idle");
                winner?.Announce("READY... AIM...");
            }
            if (trebStep == 6 && t > TrebChop)
            {
                trebStep = 7;
                winner?.FinisherMove(1.2f, "SwordChop", "SwordHeavy", "Hook");
                winner?.Announce("FIRE!");
            }
            if (trebStep == 7 && t > TrebFire)
            {
                trebStep = 8;
                // The catch lets go: a crack and a puff where the arm was held down.
                Burst(treb.TransformPoint(new Vector3(0f, 0.9f, -2.6f)), 20, Color.white, Dust, 2f, 0.3f, 0f, true, 0.5f);
            }
            if (trebStep == 8 && t > TrebRelease)
            {
                trebStep = 9;
                GorillaFinisherMusic.Impact(); // the music's slam lands now
                trebFlyFrom = TrebPalm + Vector3.up * 0.3f * S;
                Burst(trebFlyFrom, 25, Color.white, Dust, 3f, 0.3f, 0f, true, 0.5f);
            }
            // A streak of puffs behind them so you can follow them across the sky.
            if (trebStep == 9 && t < TrebTwinkle && GorillaClock.frame % 2 == 0)
            {
                Vector3 at = TrebFlight(t - TrebRelease);
                GorillaSuperFx.Puff(at, new Color(1f, 0.97f, 0.9f, 0.7f), (0.6f + 0.5f * (t - TrebRelease)) * S, 0.9f);
            }
            if (trebStep == 9 && t > TrebTwinkle)
            {
                trebStep = 10;
                Hide();
                TrebSparkle(TrebFlight(TrebTwinkle - TrebRelease));
            }
            if (trebStep == 10 && t > TrebProud)
            {
                trebStep = 11;
                winner?.FinisherMove(0.8f, "SwordGuard", "Idle");
                winner?.Announce("SPECIAL DELIVERY!");
                // Facing us straight away: the cut hides the turn.
                if (winner != null && winner.body != null) { Vector3 to = TrebProudCam() - winner.body.position; to.y = 0f; trebKnightRot = Quaternion.LookRotation(to); }
            }
        }

        /// After everyone is posed: puts them where the blow, the guards and the throw have them, turns the knight,
        /// and films it.
        private void TrebuchetLate(float t)
        {
            if (trebStep >= 3 && trebStep < 10 && treb != null)
            {
                var hips = victim.Bone("Hips"); var head = victim.Bone("Head");
                Vector3 pivot = hips != null ? hips.position : victim.transform.position + Vector3.up * 0.4f * S;
                // Lying across the way they'll roll (head to one side), so they roll like a log.
                float yaw = 0f;
                if (hips != null && head != null)
                {
                    Vector3 len = head.position - hips.position; len.y = 0f;
                    if (len.sqrMagnitude > 0.01f) yaw = Vector3.SignedAngle(len, trebCamSide, Vector3.up);
                }
                Vector3 lie = trebKnocked + Vector3.up * (pivot.y - victim.transform.position.y);
                Vector3 want; float roll = 0f;
                if (t < TrebSlamHit + 0.3f)
                {
                    // Knocked back towards us by the blow.
                    float k = Mathf.Clamp01((t - TrebSlamHit) / 0.3f);
                    want = Vector3.Lerp(new Vector3(spot.x, lie.y, spot.z), lie, 1f - (1f - k) * (1f - k)) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.4f * S;
                }
                else if (t < TrebRoll) want = lie;
                else if (t < TrebFire)
                {
                    // Rolled over and over into the palm.
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - TrebRoll) / (TrebRolled - TrebRoll)));
                    Vector3 palm = TrebPalm + Vector3.up * lie.y;
                    want = Vector3.Lerp(lie, palm, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.25f * S;
                    roll = 360f * k;
                }
                else if (t < TrebRelease)
                {
                    want = TrebPalm + trebHand.up * lie.y;
                    roll = 360f - Mathf.Clamp01((t - TrebFire) / (TrebRelease - TrebFire)) * 150f;
                }
                else
                {
                    float u = t - TrebRelease;
                    want = TrebFlight(u);
                    roll = 210f - 540f * u; // head over heels all the way
                }
                trebMovedPos = victim.transform.position;
                trebMovedRot = victim.transform.rotation;
                trebMoved = true;
                Quaternion q = Quaternion.AngleAxis(roll, trebSide) * Quaternion.AngleAxis(yaw, Vector3.up);
                victim.transform.rotation = q * victim.transform.rotation;
                victim.transform.position = pivot + q * (victim.transform.position - pivot);
                victim.transform.position += want - pivot;
            }

            if (winner != null && winner.body != null && trebKnightSet) winner.body.rotation = trebKnightRot;
            TrebuchetShot(t);
        }

        /// Which way he faces to give the order: towards us, a little to his outer side.
        private Vector3 TrebOrderDir => (-trebFwd - trebCamSide * 0.35f).normalized;

        /// Where the last shot's camera stands.
        private Vector3 TrebProudCam()
        {
            Vector3 k = winner.body != null ? winner.body.position : winner.transform.position; k.y = 0f;
            var head = winner.Bone("Head");
            float top = head != null ? Mathf.Max(0.8f, head.position.y + 0.3f * Mathf.Max(1f, winner.scale)) : 2f;
            // In front of him, the castle behind him (the machine has gone by then).
            return k - trebFwd * top * 2.4f + trebCamSide * top * 0.6f + Vector3.up * top * 0.6f;
        }

        /// The movie's camera: one shot per beat, hard cuts.
        private void TrebuchetShot(float t)
        {
            ShotFov = 0f;
            if (winner == null || treb == null || t > TrebEnd) { HasShot = false; return; }
            Vector3 k = winner.body != null ? winner.body.position : winner.transform.position; k.y = 0f;
            float ks = Mathf.Max(1f, winner.scale);
            float ts = trebScale;
            if (t < TrebSlamStart)
            {
                // Wide from the front, closer in: him, them dazed, the great machine rolling up behind them.
                Vector3 mid = Vector3.Lerp(Vector3.Lerp(k, spot, 0.5f), trebBase, 0.3f);
                ShotFov = 46f;
                ShotPos = mid - trebFwd * 9f * ts + trebCamSide * 2.5f * ts + Vector3.up * 2.2f * ts;
                ShotLook = mid + Vector3.up * 2.4f * ts;
            }
            else if (t < TrebGuardsIn)
            {
                // Low beside them, looking up as the gauntlet comes crashing down.
                ShotFov = 44f;
                ShotPos = spot + trebCamSide * 6.5f * S - trebFwd * 3.5f * S + Vector3.up * 1.0f * S;
                ShotLook = spot + trebFwd * 0.8f * S + Vector3.up * 2.0f * S;
            }
            else if (t < TrebOrder)
            {
                // From the side: the guards run in and roll them into the palm.
                Vector3 mid = Vector3.Lerp(trebKnocked, TrebPalm, 0.5f); mid.y = 0f;
                ShotFov = 40f;
                ShotPos = mid + trebCamSide * 5f * S - trebFwd * 2.2f * S + Vector3.up * 1.5f * S;
                ShotLook = mid + Vector3.up * 0.7f * S;
            }
            else if (t < TrebFire)
            {
                // On him, from the front: sword up, the order given.
                Vector3 front = TrebOrderDir; // he faces the lens, on his outer side: the gauntlet lies on the other
                ShotFov = 30f;
                ShotPos = k + front * 3.6f * ks + Vector3.up * 1.5f * ks;
                ShotLook = k + Vector3.up * 1.35f * ks;
            }
            else if (t < TrebSky)
            {
                // From the side and behind, wide, towards the castle: the weight drops, the arm whips over and lets fly.
                ShotFov = 44f;
                ShotPos = trebBase + trebCamSide * 13f * ts - trebFwd * 10f * ts + Vector3.up * 3.2f * ts;
                ShotLook = trebBase + trebFwd * 1.5f * ts + Vector3.up * Mathf.Lerp(4f, 7f, Mathf.Clamp01((t - TrebRelease) / 0.5f)) * ts;
            }
            else if (t < TrebProud)
            {
                // From low behind the machine, looking up past the arm towards the castle: away they sail, over the
                // wall, and twinkle out.
                ShotFov = 40f;
                ShotPos = trebBase - trebFwd * 7f * ts + trebCamSide * 2.5f * ts + Vector3.up * 1.4f * ts;
                ShotLook = trebBase + trebFwd * 60f + Vector3.up * 28f;
            }
            else
            {
                // He turns to us, sword raised, his guards and the machine behind him.
                var hips = winner.Bone("Hips"); var head = winner.Bone("Head");
                Vector3 hp = hips != null ? hips.position : k; hp.y = 0f;
                float top = head != null ? Mathf.Max(0.8f, head.position.y + 0.3f * ks) : 2f * ks;
                // From beyond him, looking back towards the stands: the machine is behind the camera, so the cut back
                // to the fight (when it goes) is clean.
                ShotFov = 36f;
                ShotPos = TrebProudCam();
                ShotLook = hp + trebFwd * 1.5f + Vector3.up * top * 0.6f;
            }
            HasShot = true;
        }
    }
}
