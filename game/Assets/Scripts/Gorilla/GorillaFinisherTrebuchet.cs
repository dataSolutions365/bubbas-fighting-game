using UnityEngine;

namespace Bubba.Gorilla
{
    /// Castle Trebuchet (Sir Aurelius's LIGHTS OUT, Preston's pick): his giant siege catapult rolls in behind them,
    /// he flings them into its sling, gives the order with his sword, and it hurls them high over the castle wall
    /// until they're a twinkle in the sky. Then he turns to us. Kid-safe: nobody gets hurt on screen, they just
    /// fly away. Filmed like a movie: its own shots, hard cuts.
    public partial class GorillaFinisher
    {
        // Beats (game seconds into the finisher).
        private const float TrebRollIn = 0.25f, TrebParked = 1.5f, TrebToss = 1.9f, TrebInSling = 2.45f;
        private const float TrebOrder = 2.9f, TrebChop = 3.45f, TrebFire = 3.85f, TrebRelease = 4.4f;
        private const float TrebSky = 5.0f, TrebTwinkle = 6.7f, TrebProud = 7.0f, TrebEnd = 8.6f;

        // The machine, in its own space (metres before scaling): it throws towards +Z.
        private const float TrebPivotY = 4.2f, TrebLong = 6.5f, TrebShort = 1.6f, TrebSling = 1.6f;
        private const float TrebRestAngle = 215f;  // the long arm pointing back and down to the ground
        private const float TrebReleaseAngle = 60f;
        private static readonly Vector3 TrebPouchRest = new Vector3(0f, 0.25f, -3.75f);

        private Transform treb, trebArm, trebWeight, trebPouch;
        private readonly Transform[] trebWheels = new Transform[4];
        private LineRenderer trebRope;
        private Vector3 trebFwd, trebSide, trebCamSide, trebBase, trebFrom, trebTossFrom, trebFlyFrom;
        private float trebScale, trebWheelTurn, lastTrebT;
        private int trebStep;
        private Quaternion trebKnightRot;
        private bool trebKnightSet;
        // Their whole transform is set while they're tossed and thrown; taken back first thing every frame.
        private bool trebMoved;
        private Vector3 trebMovedPos;
        private Quaternion trebMovedRot;

        private static readonly Color TrebWood = new Color(0.52f, 0.36f, 0.22f);
        private static readonly Color TrebDark = new Color(0.32f, 0.22f, 0.14f);
        private static readonly Color TrebIron = new Color(0.25f, 0.25f, 0.27f);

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
            // The sling's pouch lies on the floor just behind them; the machine stands beyond it.
            trebBase = spot + trebFwd * (1.0f * S - TrebPouchRest.z * trebScale);
            trebBase.y = 0f;
            // It rolls in from far off behind them, on its own wheels, towards us.
            trebFrom = trebBase + trebFwd * 18f * trebScale;

            BuildTrebuchet();
            PlaceTrebuchet(trebFrom);
            PoseTrebArm(TrebStowed, TrebPouchAt(0f, TrebStowed));

            var lineGo = new GameObject("Trebuchet sling");
            made.Add(lineGo);
            trebRope = lineGo.AddComponent<LineRenderer>();
            trebRope.positionCount = 2;
            trebRope.widthMultiplier = 0.05f * trebScale;
            trebRope.numCapVertices = 2;
            trebRope.sharedMaterial = Mat(new Color(0.6f, 0.48f, 0.3f));
            trebRope.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            winner?.FinisherMove(1f, "SwordPowerUp", "Taunt", "Flex");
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

        private void BuildTrebuchet()
        {
            var wood = TrebMat(TrebWood);
            var dark = TrebMat(TrebDark);
            var iron = TrebMat(TrebIron);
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
            TrebPart(PrimitiveType.Cube, "Arm beam", trebArm, new Vector3(0f, 0f, (TrebLong - TrebShort) * 0.5f), new Vector3(0.28f, 0.34f, TrebLong + TrebShort), Quaternion.identity, wood);
            TrebPart(PrimitiveType.Cube, "Arm band", trebArm, new Vector3(0f, 0f, TrebLong * 0.5f), new Vector3(0.32f, 0.38f, 0.14f), Quaternion.identity, iron);
            TrebPart(PrimitiveType.Cube, "Arm band", trebArm, new Vector3(0f, 0f, -TrebShort * 0.6f), new Vector3(0.32f, 0.38f, 0.14f), Quaternion.identity, iron);

            // The counterweight: a big iron-bound crate of stones that hangs straight down from the short end.
            trebWeight = new GameObject("Counterweight").transform;
            trebWeight.SetParent(treb, false);
            TrebPart(PrimitiveType.Cube, "Weight box", trebWeight, new Vector3(0f, -0.95f, 0f), new Vector3(1.5f, 1.3f, 1.3f), Quaternion.identity, dark);
            TrebPart(PrimitiveType.Cube, "Weight band", trebWeight, new Vector3(0f, -0.65f, 0f), new Vector3(1.56f, 0.14f, 1.36f), Quaternion.identity, iron);
            TrebPart(PrimitiveType.Cube, "Weight band", trebWeight, new Vector3(0f, -1.3f, 0f), new Vector3(1.56f, 0.14f, 1.36f), Quaternion.identity, iron);
            TrebBeam("Weight strap", trebWeight, new Vector3(-0.5f, -0.3f, 0f), new Vector3(0f, 0f, 0f), 0.08f, iron);
            TrebBeam("Weight strap", trebWeight, new Vector3(0.5f, -0.3f, 0f), new Vector3(0f, 0f, 0f), 0.08f, iron);

            // The sling's pouch: a leather cradle big enough to hold them.
            trebPouch = new GameObject("Pouch").transform;
            trebPouch.SetParent(treb, false);
            // Sized to whoever goes in it (the machine itself is scaled already).
            float fit = Mathf.Max(1f, victim.height / (1.8f * trebScale));
            TrebPart(PrimitiveType.Sphere, "Pouch leather", trebPouch, Vector3.zero, new Vector3(1.4f, 0.3f, 2.0f) * fit, Quaternion.identity, TrebMat(new Color(0.42f, 0.27f, 0.16f)));
        }

        private void PlaceTrebuchet(Vector3 at)
        {
            treb.SetPositionAndRotation(at, Quaternion.LookRotation(trebFwd));
        }

        /// Where the pouch lies on the floor, loaded, in the world.
        private Vector3 TrebPouchRestWorld() => treb.TransformPoint(TrebPouchRest);

        /// The arm's long end at elevation phi (degrees from straight ahead, up towards the sky), in the machine's space.
        private static Vector3 TrebDir(float phi) => new Vector3(0f, Mathf.Sin(phi * Mathf.Deg2Rad), Mathf.Cos(phi * Mathf.Deg2Rad));

        /// Turns the arm to phi, hangs the counterweight off the short end, puts the pouch where it's told.
        private void PoseTrebArm(float phi, Vector3 pouchWorld)
        {
            Vector3 d = TrebDir(phi);
            trebArm.localRotation = Quaternion.AngleAxis(-phi, Vector3.right); // +Z turned up to the angle
            trebWeight.localPosition = new Vector3(0f, TrebPivotY, 0f) - d * TrebShort;
            trebWeight.localRotation = Quaternion.identity;
            trebPouch.position = pouchWorld;
            Vector3 tip = TrebTip(phi);
            Vector3 pull = tip - pouchWorld;
            // Flat on the floor while it lies there (so they lie in it), hanging off the rope once it's up.
            float floor = Mathf.Clamp01(1f - (pouchWorld.y - 0.25f * trebScale) / (1f * trebScale));
            Vector3 up = pull.sqrMagnitude > 1e-4f ? Vector3.Lerp(pull.normalized, Vector3.up, floor) : Vector3.up;
            trebPouch.rotation = Quaternion.LookRotation(trebFwd, up);
        }

        private Vector3 TrebTip(float phi) => treb.TransformPoint(new Vector3(0f, TrebPivotY, 0f) + TrebDir(phi) * TrebLong);

        /// The arm's angle at time t: still while loaded, swung over by the falling weight, then rocking to rest.
        private const float TrebStowed = 100f; // upright while it rolls in, so the arm never sweeps through them
        private static float TrebArmAngle(float t)
        {
            if (t < TrebToss - 0.1f)
                return Mathf.Lerp(TrebStowed, TrebRestAngle, Mathf.SmoothStep(0f, 1f, (t - TrebParked) / (TrebToss - 0.1f - TrebParked)));
            if (t < TrebFire) return TrebRestAngle;
            if (t < TrebRelease)
            {
                float k = (t - TrebFire) / (TrebRelease - TrebFire);
                return TrebRestAngle - (TrebRestAngle - TrebReleaseAngle) * k * k; // faster and faster as the weight drops
            }
            float u = t - TrebRelease;
            // Swings on past upright and rocks back and forth, settling straight up (matches the speed at release).
            return 90f - 30f * Mathf.Exp(-4f * u) * (Mathf.Cos(5f * u) + 4.55f * Mathf.Sin(5f * u)); // one big swing, then still
        }

        /// Where the pouch is at time t: on the floor, then whipped round behind the arm, straight out at the release.
        private Vector3 TrebPouchAt(float t, float phi)
        {
            Vector3 rest = TrebPouchRestWorld();
            if (t < TrebToss - 0.1f)
            {
                // Hanging from the raised arm, then laid on the floor as the arm comes down.
                Vector3 hang = TrebTip(phi) + Vector3.down * TrebSling * trebScale;
                if (hang.y < 0.25f * trebScale) hang.y = 0.25f * trebScale;
                float lay = Mathf.SmoothStep(0f, 1f, (t - TrebParked) / (TrebToss - 0.1f - TrebParked));
                return Vector3.Lerp(hang, rest, lay * lay);
            }
            if (t < TrebFire) return rest;
            Vector3 tip = TrebTip(phi);
            Vector3 restDir = treb.InverseTransformDirection(rest - TrebTip(TrebRestAngle)).normalized;
            float psi0 = Mathf.Atan2(restDir.y, restDir.z) * Mathf.Rad2Deg - TrebRestAngle;
            while (psi0 < 0f) psi0 += 360f;
            float k = Mathf.Clamp01((t - TrebFire) / (TrebRelease - TrebFire));
            float psi = t < TrebRelease ? psi0 * (1f - k * k * k) : 0f;
            Vector3 p = tip + treb.TransformDirection(TrebDir(phi + psi)) * TrebSling * trebScale;
            if (p.y < 0.25f * trebScale) p.y = 0.25f * trebScale; // dragged along the floor at first
            return p;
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
            if (t > TrebEnd) { if (treb.gameObject.activeSelf) { treb.gameObject.SetActive(false); if (trebRope != null) trebRope.enabled = false; } return; }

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
            float phi = TrebArmAngle(t);
            PoseTrebArm(phi, TrebPouchAt(t, phi));

            // The knight: faces them, then turns to watch them fly, then to us.
            if (winner != null && winner.body != null)
            {
                Vector3 look = t < TrebFire ? spot - winner.transform.position : t < TrebProud ? trebFwd : -trebFwd;
                look.y = 0f;
                if (!trebKnightSet) { trebKnightRot = winner.body.rotation; trebKnightSet = true; }
                if (look.sqrMagnitude > 1e-4f) trebKnightRot = Quaternion.Slerp(trebKnightRot, Quaternion.LookRotation(look), 1f - Mathf.Exp(-8f * dt));
            }

            if (trebStep == 1 && t > TrebToss - 0.25f) { trebStep = 2; winner?.FinisherMove(1.2f, "ThrowA", "Fling", "Hook"); }
            if (trebStep == 2 && t > TrebToss)
            {
                trebStep = 3;
                victim.FallNow();
                victim.anim.Skip(0.7f); // lying down already as they sail into the sling
                var hips = victim.Bone("Hips");
                trebTossFrom = hips != null ? hips.position : spot + Vector3.up * 0.9f * S;
                Burst(spot + Vector3.up * 0.2f, 25, Dust, new Color(0.45f, 0.4f, 0.33f), 2f, 0.35f, 0.4f, false, 0.8f);
            }
            if (trebStep == 3 && t > TrebInSling)
            {
                trebStep = 4;
                Burst(TrebPouchRestWorld() + Vector3.up * 0.2f, 30, Dust, new Color(0.45f, 0.4f, 0.33f), 2.5f, 0.4f, 0.4f, false, 0.8f);
            }
            if (trebStep == 4 && t > TrebOrder)
            {
                trebStep = 5;
                winner?.FinisherMove(1f, "SwordPowerUp", "Flex");
                winner?.Announce("READY... AIM...");
            }
            if (trebStep == 5 && t > TrebChop)
            {
                trebStep = 6;
                winner?.FinisherMove(1.2f, "SwordChop", "SwordHeavy", "Hook");
                winner?.Announce("FIRE!");
            }
            if (trebStep == 6 && t > TrebFire)
            {
                trebStep = 7;
                // The catch lets go: a crack and a puff where the arm was held down.
                Burst(treb.TransformPoint(new Vector3(0f, 0.9f, -2.6f)), 20, Color.white, Dust, 2f, 0.3f, 0f, true, 0.5f);
            }
            if (trebStep == 7 && t > TrebRelease)
            {
                trebStep = 8;
                trebFlyFrom = TrebPouchAt(TrebRelease, TrebArmAngle(TrebRelease));
                Burst(trebFlyFrom, 25, Color.white, Dust, 3f, 0.3f, 0f, true, 0.5f);
            }
            // A streak of puffs behind them so you can follow them across the sky.
            if (trebStep == 8 && t < TrebTwinkle && GorillaClock.frame % 2 == 0)
            {
                Vector3 at = TrebFlight(t - TrebRelease);
                GorillaSuperFx.Puff(at, new Color(1f, 0.97f, 0.9f, 0.7f), (0.6f + 0.5f * (t - TrebRelease)) * S, 0.9f);
            }
            if (trebStep == 8 && t > TrebTwinkle)
            {
                trebStep = 9;
                Hide();
                TrebSparkle(TrebFlight(TrebTwinkle - TrebRelease));
            }
            if (trebStep == 9 && t > TrebProud)
            {
                trebStep = 10;
                winner?.FinisherMove(0.9f, "Victory", "Taunt", "Flex");
                winner?.Announce("SPECIAL DELIVERY!");
            }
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

        /// After everyone is posed: puts them where the throw has them, turns the knight, and films it.
        private void TrebuchetLate(float t)
        {
            if (trebStep >= 3 && trebStep < 9 && treb != null)
            {
                var hips = victim.Bone("Hips");
                Vector3 pivot = hips != null ? hips.position : victim.transform.position + Vector3.up * 0.4f * S;
                Vector3 want; float tumble;
                Vector3 pouch = trebPouch.position + Vector3.up * 0.12f * S; // down in the leather
                if (t < TrebInSling)
                {
                    // Flung in a short arc into the pouch, turning over once.
                    float k = Mathf.Clamp01((t - TrebToss) / (TrebInSling - TrebToss));
                    want = Vector3.Lerp(trebTossFrom, pouch, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 1.6f * S;
                    tumble = -360f * Mathf.SmoothStep(0f, 1f, k);
                }
                else if (t < TrebRelease)
                {
                    want = pouch;
                    // Lying in the pouch, they turn with it as it whips round.
                    tumble = -Mathf.Clamp01((t - TrebFire) / (TrebRelease - TrebFire)) * 150f;
                }
                else
                {
                    float u = t - TrebRelease;
                    want = TrebFlight(u);
                    tumble = -150f - 540f * u; // head over heels all the way
                }
                trebMovedPos = victim.transform.position;
                trebMovedRot = victim.transform.rotation;
                trebMoved = true;
                Quaternion q = Quaternion.AngleAxis(tumble, trebSide);
                victim.transform.rotation = q * victim.transform.rotation;
                victim.transform.position = pivot + q * (victim.transform.position - pivot);
                victim.transform.position += want - pivot;
            }

            // The sling ropes from the arm's tip to the pouch.
            if (trebRope != null && treb != null)
            {
                trebRope.enabled = t > TrebParked - 0.4f && t < TrebRelease + 0.6f;
                trebRope.SetPosition(0, TrebTip(TrebArmAngle(t)));
                trebRope.SetPosition(1, trebPouch.position);
            }

            if (winner != null && winner.body != null && trebKnightSet) winner.body.rotation = trebKnightRot;
            TrebuchetShot(t);
        }

        /// Taken back first thing every frame, so the fighter's own code sees them where they really are.
        private void UnmoveTrebVictim()
        {
            if (!trebMoved || victim == null) return;
            trebMoved = false;
            victim.transform.SetPositionAndRotation(trebMovedPos, trebMovedRot);
        }

        /// The movie's camera: one shot per beat, hard cuts.
        private void TrebuchetShot(float t)
        {
            ShotFov = 0f;
            if (winner == null || treb == null || t > TrebEnd) { HasShot = false; return; }
            Vector3 k = winner.body != null ? winner.body.position : winner.transform.position; k.y = 0f;
            float ks = Mathf.Max(1f, winner.scale);
            float ts = trebScale;
            if (t < TrebToss)
            {
                // Wide from the front: him, them dazed, the great machine rolling in behind them.
                Vector3 mid = Vector3.Lerp(Vector3.Lerp(k, spot, 0.5f), trebBase, 0.35f);
                ShotFov = 40f;
                ShotPos = mid - trebFwd * 13f * ts + trebCamSide * 2f * ts + Vector3.up * 2.6f * ts;
                ShotLook = mid + Vector3.up * 2.2f * ts;
            }
            else if (t < TrebOrder)
            {
                // From the side, low: flung through the air and into the sling.
                Vector3 p = TrebPouchRestWorld(); p.y = 0f;
                Vector3 mid = Vector3.Lerp(spot, p, 0.5f);
                ShotFov = 38f;
                ShotPos = mid + trebCamSide * 6.5f * S - trebFwd * 1.5f * S + Vector3.up * 1.3f * S;
                ShotLook = mid + Vector3.up * 1.0f * S;
            }
            else if (t < TrebFire)
            {
                // On him, from the front: sword up, the order given.
                Vector3 toCam = -trebFwd;
                Vector3 front = (toCam + trebCamSide * 0.5f).normalized;
                ShotFov = 30f;
                ShotPos = k + front * 3.6f * ks + Vector3.up * 1.5f * ks;
                ShotLook = k + Vector3.up * 1.35f * ks;
            }
            else if (t < TrebSky)
            {
                // Square on from the side, wide: the weight drops, the arm whips over and lets fly.
                ShotFov = 42f;
                ShotPos = trebBase + trebCamSide * 13f * ts - trebFwd * 10f * ts + Vector3.up * 3.2f * ts;
                ShotLook = trebBase + trebFwd * 1.5f * ts + Vector3.up * 5f * ts;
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
                // He turns to us, pleased with himself, the arm still rocking behind him.
                var hips = winner.Bone("Hips"); var head = winner.Bone("Head");
                Vector3 hp = hips != null ? hips.position : k; hp.y = 0f;
                float top = head != null ? Mathf.Max(0.8f, head.position.y + 0.3f * ks) : 2f * ks;
                ShotFov = 34f;
                ShotPos = hp - trebFwd * top * 2.3f + trebCamSide * top * 0.6f + Vector3.up * top * 0.6f;
                ShotLook = hp + trebFwd * 1.5f + Vector3.up * top * 0.6f;
            }
            HasShot = true;
        }
    }
}
