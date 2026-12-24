using UnityEngine;

namespace Bubba.Gorilla
{
    /// The Ice Queen's summoned polar bear (Preston's model, Resources/PolarBear): nine feet tall on its hind legs.
    /// It bursts up out of the snow behind her opponent and roars, punches a hole in the ice at its feet and pulls a
    /// huge frozen trout out of it, slaps them with it
    /// left, right, left, winds up and swats them across the arena like a home run, then sinks back into the snow.
    /// The FBX has bones but no animation; this poses them by hand. The fish is a stand-in built from shapes until
    /// a model of one comes (Resources/PolarBear/FrozenTrout, if it's there, is used instead).
    public class GorillaPolarBear : MonoBehaviour
    {
        /// The fur's tint over its texture (the model came out cream; this cools it toward ice white).
        public static Color Tint = new Color(0.9f, 0.95f, 1f);
        public const float Feet9 = 2.74f;

        // Beats, seconds from when it's made.
        public const float Rise = 0.8f, Roar = 0.5f, Draw = 0.9f, Slap = 0.34f, Slaps = 3, Windup = 0.7f, Swat = 0.16f, Hold = 0.6f, Sink = 0.4f;
        public const float FirstSlap = Rise + Roar + Draw;
        public const float WindupAt = FirstSlap + Slap * Slaps;
        public const float SwatAt = WindupAt + Windup;
        public const float Life = SwatAt + Swat + Hold + Sink;
        /// When each blow lands: the three slaps, then the swat.
        public static float HitAt(int i) => i < Slaps ? FirstSlap + Slap * i + Slap * 0.55f : SwatAt + Swat * 0.7f;
        public const int Hits = 4;

        private float born, height;
        private Vector3 at, face;
        private Transform model, chest, head, lArm, rArm, lFore, rFore, rPaw, fish;
        private Quaternion fix;
        private readonly System.Collections.Generic.Dictionary<Transform, Quaternion> rest = new System.Collections.Generic.Dictionary<Transform, Quaternion>();
        private float puff;
        private bool holed;
        // Within the draw: down to the ice (punching through), a moment with its paw in the water, then up with the fish.
        public const float DigDown = 0.3f, DigPull = 0.45f;
        /// The hole in the ice, on the floor just in front of it, out to its right where its paw comes down.
        private Vector3 HoleAt => at + face * height * 0.34f + Vector3.Cross(Vector3.up, face) * height * 0.32f;

        /// A bear `height` metres tall at `at`, facing `face`. Null if the model isn't in the build.
        public static GorillaPolarBear Make(Vector3 at, Vector3 face, float height)
        {
            var prefab = Resources.Load<GameObject>("PolarBear/PolarBear");
            if (prefab == null) return null;
            face.y = 0f;
            if (face.sqrMagnitude < 1e-4f) face = Vector3.forward;
            var root = new GameObject("Polar bear");
            var b = root.AddComponent<GorillaPolarBear>();
            b.at = new Vector3(at.x, 0f, at.z); b.face = face.normalized; b.height = height;
            b.born = GorillaClock.time;
            var go = Instantiate(prefab, root.transform);
            b.model = go.transform;
            b.Dress(go);
            b.Rig();
            b.Pose(0f);
            return b;
        }

        private static Material Lit(Color c, Texture2D tex, Texture2D normal, float smooth)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null || UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null) shader = Shader.Find("Standard");
            var mat = new Material(shader) { color = c };
            if (tex != null) { mat.mainTexture = tex; if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex); }
            if (normal != null && mat.HasProperty("_BumpMap")) { mat.SetTexture("_BumpMap", normal); mat.EnableKeyword("_NORMALMAP"); }
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smooth);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smooth);
            return mat;
        }

        private void Dress(GameObject go)
        {
            var mat = Lit(Tint, Resources.Load<Texture2D>("PolarBear/PolarBear_Color"), Resources.Load<Texture2D>("PolarBear/PolarBear_Normal"), 0.2f);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = mat;
                if (r is SkinnedMeshRenderer sk) sk.updateWhenOffscreen = true;
            }
        }

        private Transform Bone(string n)
        {
            foreach (var t in model.GetComponentsInChildren<Transform>()) if (t.name == n) return t;
            return null;
        }

        /// Finds the bones, which way the model faces and how big it was made, and puts the fish in its paw.
        private void Rig()
        {
            chest = Bone("Chest"); head = Bone("Head");
            lArm = Bone("LeftArm"); rArm = Bone("RightArm"); lFore = Bone("LeftForeArm"); rFore = Bone("RightForeArm"); rPaw = Bone("RightPaw");
            foreach (var t in new[] { chest, head, lArm, rArm, lFore, rFore }) if (t != null) rest[t] = t.localRotation;
            var spine = Bone("Spine");
            Vector3 fwd = Vector3.forward;
            if (spine != null && lFore != null && rFore != null) { fwd = (lFore.position + rFore.position) * 0.5f - spine.position; fwd.y = 0f; }
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            fix = Quaternion.Inverse(Quaternion.LookRotation(fwd)) * model.rotation;
            var rs = model.GetComponentsInChildren<Renderer>();
            float tall = 1.9f;
            if (rs.Length > 0) { var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds); tall = Mathf.Max(0.1f, bb.size.y); }
            model.localScale *= height / tall;
        }

        /// A huge frozen trout, held by the tail in its right paw (made when it pulls it out).
        private void MakeFish()
        {
            if (fish != null || rPaw == null || rFore == null) return;
            float len = height * 0.5f;
            var root = new GameObject("Frozen trout").transform;
            var model3d = Resources.Load<GameObject>("PolarBear/FrozenTrout");
            if (model3d != null)
            {
                var m = Instantiate(model3d, root).transform;
                var rs = m.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0) { var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds); m.localScale *= len / Mathf.Max(0.05f, Mathf.Max(bb.size.x, bb.size.z)); }
                m.localPosition = Vector3.forward * len * 0.5f;
                // Its own colours under a cold, glossy skin of ice.
                var skinMat = Lit(new Color(0.85f, 0.93f, 1f), Resources.Load<Texture2D>("PolarBear/FrozenTrout_Color"), Resources.Load<Texture2D>("PolarBear/FrozenTrout_Normal"), 0.75f);
                foreach (var r in rs) r.sharedMaterial = skinMat;
                for (int i = 0; i < 5; i++)
                    GorillaIce.Shard(root, new Vector3(Random.Range(-0.05f, 0.05f) * len, len * 0.08f, Random.Range(0.25f, 0.85f) * len),
                        Quaternion.Euler(Random.Range(-40f, 40f), Random.Range(0f, 360f), Random.Range(-40f, 40f)), new Vector3(0.04f, 0.1f, 0.04f) * len);
            }
            else
            {
                // Silver-blue scales under a skin of ice; a tail fin at the paw, the head out at the far end.
                var skin = Lit(new Color(0.62f, 0.78f, 0.9f), null, null, 0.85f);
                var dark = Lit(new Color(0.08f, 0.1f, 0.14f), null, null, 0.9f);
                var fin = Lit(new Color(0.5f, 0.66f, 0.82f), null, null, 0.7f);
                Part(PrimitiveType.Sphere, root, skin, new Vector3(0f, 0f, len * 0.55f), Quaternion.identity, new Vector3(len * 0.2f, len * 0.26f, len * 0.9f));
                Part(PrimitiveType.Cube, root, fin, new Vector3(0f, 0f, len * 0.08f), Quaternion.Euler(0f, 0f, 45f), new Vector3(len * 0.03f, len * 0.22f, len * 0.22f));
                Part(PrimitiveType.Cube, root, fin, new Vector3(0f, len * 0.14f, len * 0.55f), Quaternion.Euler(-20f, 0f, 0f), new Vector3(len * 0.02f, len * 0.12f, len * 0.25f));
                foreach (float sx in new[] { -1f, 1f })
                    Part(PrimitiveType.Sphere, root, dark, new Vector3(sx * len * 0.075f, len * 0.04f, len * 0.9f), Quaternion.identity, Vector3.one * len * 0.045f);
                // Frost crystals stuck to it.
                for (int i = 0; i < 5; i++)
                    GorillaIce.Shard(root, root.TransformPoint(new Vector3(Random.Range(-0.08f, 0.08f) * len, len * 0.1f, Random.Range(0.3f, 0.85f) * len)),
                        Quaternion.Euler(Random.Range(-40f, 40f), Random.Range(0f, 360f), Random.Range(-40f, 40f)), new Vector3(0.05f, 0.14f, 0.05f) * len);
            }
            Vector3 dir = (rPaw.position - rFore.position).normalized;
            root.SetPositionAndRotation(rPaw.position - dir * len * 0.06f, Quaternion.LookRotation(dir, Vector3.up));
            root.SetParent(rPaw, true);
            fish = root;
            GorillaSuperFx.Flash(rPaw.position, new Color(0.8f, 0.95f, 1f), height * 0.15f, 0.3f);
            GorillaIce.Mist(rPaw.position, height * 0.15f, 3);
        }

        private GameObject holeObj;

        /// The hole itself: black water in a ring of packed white ice, with broken slabs tipped up round the edge.
        /// (Its own little models: the floor-patch effect is far too big for it and laid a dark sheet over the snow.)
        private void MakeHole(Vector3 hole)
        {
            holeObj = new GameObject("Ice hole");
            holeObj.transform.position = new Vector3(hole.x, 0f, hole.z);
            float r = height * 0.24f;
            var shader = Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            var water = new Material(shader) { name = "Hole water", color = new Color(0.01f, 0.03f, 0.07f) };
            if (water.HasProperty("_Glossiness")) water.SetFloat("_Glossiness", 0.95f);
            var rim = new Material(shader) { name = "Hole rim", color = new Color(0.86f, 0.93f, 1f) };
            var slab = new Material(shader) { name = "Ice slab", color = new Color(0.7f, 0.86f, 1f) };
            if (slab.HasProperty("_Glossiness")) slab.SetFloat("_Glossiness", 0.8f);
            Part(PrimitiveType.Cylinder, holeObj.transform, rim, Vector3.up * 0.015f, Quaternion.identity, new Vector3(r * 2.7f, 0.015f, r * 2.7f));
            Part(PrimitiveType.Cylinder, holeObj.transform, water, Vector3.up * 0.03f, Quaternion.identity, new Vector3(r * 2f, 0.01f, r * 2f));
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f + 0.3f * Mathf.Sin(i * 2.3f);
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float w = r * (0.55f + 0.25f * Mathf.Abs(Mathf.Sin(i * 1.7f)));
                // Tipped up and outward, as if punched through from above.
                var rot = Quaternion.LookRotation(dir) * Quaternion.Euler(-35f - 15f * Mathf.Abs(Mathf.Cos(i * 1.3f)), 0f, 10f * Mathf.Sin(i * 3.1f));
                Part(PrimitiveType.Cube, holeObj.transform, slab, dir * r * 1.12f + Vector3.up * w * 0.2f, rot, new Vector3(w, w * 0.12f, w * 0.7f));
            }
        }

        private void OnDestroy()
        {
            if (holeObj != null) Destroy(holeObj);
        }

        private static void Part(PrimitiveType type, Transform parent, Material m, Vector3 at, Quaternion rot, Vector3 size)
        {
            var g = GameObject.CreatePrimitive(type);
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = at; g.transform.localRotation = rot; g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = m;
        }

        /// Where the fish is now (its middle), for the hits' sparkles.
        public Vector3 At => at;
        public Vector3 Face => face;
        public float Height => height;
        public Vector3 Hole => HoleAt;
        public Vector3 FishAt => fish != null ? fish.position + fish.forward * height * 0.25f : at + Vector3.up * height * 0.5f;

        private void Update()
        {
            if (GorillaClock.Frozen) return;
            float t = GorillaClock.time - born;
            if (t > Life + 0.05f) { Destroy(gameObject); return; }
            // The ice hole: punched open as it bends down, the fish yanked out of it with a splash.
            if (!holed && t >= Rise + Roar + DigDown)
            {
                holed = true;
                Vector3 hole = HoleAt;
                // A dark round hole with a broken white rim and chunks of ice thrown up round it.
                MakeHole(hole);
                GorillaIce.Shatter(hole + Vector3.up * 0.1f, height * 0.18f, 10);
                GorillaSuperFx.Ring(hole + Vector3.up * 0.05f, new Color(0.9f, 0.97f, 1f), height * 0.3f, 0.4f);
            }
            if (t >= Rise + Roar + DigPull && fish == null && t < Life - Sink)
            {
                MakeFish();
                GorillaIce.Mist(HoleAt + Vector3.up * 0.2f, height * 0.12f, 4);
                GorillaIce.Shatter(HoleAt + Vector3.up * 0.2f, height * 0.1f, 5);
            }
            if (fish != null && fish.gameObject.activeSelf && t >= Life - Sink - 0.1f)
            {
                // The fish shatters into ice before the bear goes back under (it would be left lying on the floor).
                GorillaIce.Shatter(FishAt, height * 0.2f, 6);
                fish.gameObject.SetActive(false);
            }
            Pose(t);
            // Snow pouring off it as it comes up out of the floor and as it goes back down.
            if ((t < Rise || t > Life - Sink) && GorillaClock.time > puff)
            {
                puff = GorillaClock.time + 0.08f;
                GorillaIce.Mist(at + Vector3.up * Random.Range(0.1f, 0.6f) * height, height * 0.25f, 1);
            }
        }

        private static float S(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }

        private void Pose(float t)
        {
            float up = S(t / Rise);
            float down = S((t - (Life - Sink)) / Sink);
            float roar = S((t - Rise) / (Roar * 0.6f)) * (1f - S((t - Rise - Roar * 0.6f) / (Roar * 0.4f + Draw)));
            float hold = S((t - Rise - Roar - DigPull) / (Draw - DigPull)) * (1f - S((t - (Life - Sink - 0.3f)) / 0.3f)); // fish up, ready
            // Right arm's swing round (degrees about straight up; + out to its right, - across to its left).
            float yaw = 0f;
            if (t >= FirstSlap && t < WindupAt)
            {
                int i = Mathf.Min((int)Slaps - 1, (int)((t - FirstSlap) / Slap));
                float k = S((t - FirstSlap - i * Slap) / Slap * 1.3f);
                float from = i % 2 == 0 ? 80f : -70f, to = i % 2 == 0 ? -70f : 80f;
                yaw = Mathf.Lerp(from, to, k);
            }
            // The home run: it rears back with the fish cocked over its shoulder like a bat, holds a beat at the top,
            // then rips it round flat and fast and follows right through.
            else if (t >= WindupAt && t < SwatAt) yaw = Mathf.Lerp(70f, 155f, S((t - WindupAt) / (Windup * 0.82f)));
            else if (t >= SwatAt) { float k = Mathf.Clamp01((t - SwatAt) / Swat); yaw = Mathf.Lerp(155f, -130f, k * k * (3f - 2f * k)); }
            else if (t >= Rise + Roar + DigPull) yaw = Mathf.Lerp(0f, 70f, S((t - Rise - Roar - DigPull) / (Draw - DigPull)));
            yaw *= hold;
            // The swat is a big overhead swing: the fish goes up high on the wind-up and comes down and across.
            float load = t >= WindupAt ? S((t - WindupAt) / (Windup * 0.82f)) : 0f;           // reared back
            float through = t >= SwatAt ? S((t - SwatAt) / Swat) * (1f - S((t - SwatAt - Swat - Hold * 0.5f) / (Hold * 0.5f))) : 0f; // followed through
            float overhead = load * 0.55f * (1f - Mathf.Clamp01((t - SwatAt) / Swat)); // bat up at the shoulder, swung level
            overhead *= hold;
            // The whole body turns into it: away on the load, round past them on the follow-through.
            float bodyYaw = (40f * load * (1f - Mathf.Clamp01((t - SwatAt) / Swat)) - 50f * through) * hold;
            // Bending down to the ice hole and up again with the fish.
            float dig = S((t - Rise - Roar) / DigDown) * (1f - S((t - Rise - Roar - DigPull) / (Draw - DigPull)));
            float twist = yaw * 0.45f;
            Vector3 right = Vector3.Cross(Vector3.up, face);
            float lean = -10f * roar + 8f * hold + 38f * dig - 14f * load * (1f - through) + 12f * through; // bends to the ice; leans back to load, into the swing
            transform.position = at + Vector3.down * height * ((1f - up) * 0.95f + down * 0.95f);
            transform.rotation = Quaternion.AngleAxis(bodyYaw, Vector3.up) * Quaternion.AngleAxis(lean, right) * Quaternion.LookRotation(face);
            model.localRotation = fix;
            model.localPosition = Vector3.zero;
            foreach (var kv in rest) kv.Key.localRotation = kv.Value;
            // Roar: head and chest thrown back, arms up. Holding the fish: right arm down to their height and swinging.
            Turn(chest, -14f * roar + 42f * dig, right);
            if (chest != null) chest.rotation = Quaternion.AngleAxis(twist, Vector3.up) * chest.rotation;
            Turn(head, -26f * roar + 6f * hold + 15f * dig, right);
            Turn(lArm, -45f * roar + 25f * hold - 50f * overhead, right);
            // The other paw comes across too, as if both are on the bat.
            if (lArm != null) lArm.rotation = Quaternion.AngleAxis(yaw * 0.6f * (load + through) * 0.5f, Vector3.up) * lArm.rotation;
            Turn(lFore, -25f * roar, right);
            // Out level for the slaps, so the fish sweeps a wide flat arc out in front of them.
            Turn(rArm, -45f * roar + 38f * hold - 100f * overhead + 85f * dig, right); // fish at their chest
            if (rArm != null) rArm.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * rArm.rotation;
            Turn(rFore, -25f * roar + 10f * hold, right);
        }

        /// Pitches a bone about the bear's sideways axis: positive tips it forward and down.
        private static void Turn(Transform b, float degrees, Vector3 right)
        {
            if (b == null || Mathf.Abs(degrees) < 0.01f) return;
            b.rotation = Quaternion.AngleAxis(degrees, right) * b.rotation;
        }

        /// Gone at once (the fight has cut back to the arena).
        public void Vanish()
        {
            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
            if (holeObj != null) Destroy(holeObj);
            SinkNow();
        }

        public void SinkNow()
        {
            float t = GorillaClock.time - born;
            if (t < Life - Sink) born -= (Life - Sink) - t;
        }
    }
}
