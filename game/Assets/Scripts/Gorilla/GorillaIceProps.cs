using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// The Ice Queen's props, all made of the same glossy crystals as GorillaIce (no outside models):
    ///   Scepter, Dagger, Spear   formed in her hand, they melt away when she's done with them
    ///   Slick                    a streak of ice shooting along the floor (Frozen Floor)
    ///   Icicle, Chandelier       fall from above onto a spot
    ///   Snowman                  a giant snowman made of packed snow, with icicle arms (Snowstorm Snowman)
    ///   Throne, Chains           Winter's Throne
    /// Every prop removes itself when its time is up; ClearAll removes them all (a new round).
    /// Random is only used for looks, never for anything that changes the fight.
    public class GorillaIceProp : MonoBehaviour
    {
        private static readonly List<GorillaIceProp> all = new List<GorillaIceProp>();

        public float born, grow = 0.15f, life = 1f, melt = 0.3f;
        public Vector3 full = Vector3.one;
        public Transform follow;          // stays on this bone (a prop in her hand)
        public Vector3 followOffset;
        public Quaternion followTurn = Quaternion.identity;
        public bool fromBelow;            // grows up out of the floor instead of swelling from the middle

        // Falling (icicles, the chandelier): from start to land, arriving at born + fall.
        public bool falling;
        public Vector3 fallFrom, fallTo;
        public float fall;
        public System.Action landed;
        private bool hasLanded;

        private void OnEnable() => all.Add(this);
        private void OnDisable() => all.Remove(this);

        /// Gone in this many seconds from now (melting first).
        public void EndIn(float seconds) => life = Mathf.Min(life, GorillaClock.time - born + Mathf.Max(seconds, melt));

        public static void ClearAll()
        {
            foreach (var p in all.ToArray()) if (p != null) Destroy(p.gameObject);
            all.Clear();
        }

        public static bool Any(string name)
        {
            foreach (var p in all) if (p != null && p.gameObject.name == name) return true;
            return false;
        }

        private void LateUpdate()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            float t = GorillaClock.time - born;
            if (follow != null)
            {
                transform.position = follow.TransformPoint(followOffset);
                transform.rotation = follow.rotation * followTurn;
            }
            if (falling)
            {
                float k = Mathf.Clamp01(fall > 0f ? t / fall : 1f);
                transform.position = Vector3.Lerp(fallFrom, fallTo, k * k); // speeding up as it drops
                if (k >= 1f && !hasLanded)
                {
                    hasLanded = true;
                    landed?.Invoke();
                }
            }
            float g = grow > 0f ? Mathf.Clamp01(t / grow) : 1f;
            g = 1f - (1f - g) * (1f - g);
            float m = melt > 0f ? Mathf.Clamp01((t - (life - melt)) / melt) : 0f;
            float s = Mathf.Max(0.01f, g * (1f - m));
            transform.localScale = fromBelow ? new Vector3(full.x, full.y * s, full.z) : full * s;
            if (t >= life) Destroy(gameObject);
        }
    }

    public static class GorillaIceProps
    {
        private static Material snow, coal;

        private static Material Snow()
        {
            if (snow == null)
            {
                var shader = Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
                snow = new Material(shader) { name = "Packed snow", color = new Color(0.93f, 0.96f, 1f) };
                if (snow.HasProperty("_Glossiness")) snow.SetFloat("_Glossiness", 0.15f);
                if (snow.HasProperty("_EmissionColor")) { snow.EnableKeyword("_EMISSION"); snow.SetColor("_EmissionColor", new Color(0.12f, 0.15f, 0.2f)); }
            }
            return snow;
        }

        private static Material Coal()
        {
            if (coal == null)
            {
                var shader = Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
                coal = new Material(shader) { name = "Coal", color = new Color(0.05f, 0.05f, 0.06f) };
                if (coal.HasProperty("_Glossiness")) coal.SetFloat("_Glossiness", 0.5f);
            }
            return coal;
        }

        private static GorillaIceProp Root(string name, Vector3 at, float life, float grow = 0.15f, float melt = 0.3f)
        {
            var go = new GameObject(name);
            go.transform.position = at;
            var p = go.AddComponent<GorillaIceProp>();
            p.born = GorillaClock.time; p.life = life; p.grow = grow; p.melt = melt;
            return p;
        }

        private static Transform Ball(Transform parent, Vector3 localAt, float size, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(g.GetComponent<Collider>());
            g.name = "Snow";
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localAt;
            g.transform.localScale = Vector3.one * size;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g.transform;
        }

        private static Transform Crystal(Transform parent, Vector3 localAt, Quaternion localRot, Vector3 size)
        {
            var c = GorillaIce.Shard(parent, Vector3.zero, Quaternion.identity, size);
            c.localPosition = localAt;
            c.localRotation = localRot;
            return c;
        }

        // ----- in her hand -----

        /// A thing she holds: it follows the hand bone, pointing along the forearm.
        private static GorillaIceProp InHand(string name, Transform hand, float life)
        {
            var p = Root(name, hand.position, life, 0.12f, 0.25f);
            p.follow = hand;
            return p;
        }

        /// An ice scepter: a long thin crystal shaft with a crown of points at the top.
        public static GorillaIceProp Scepter(Transform hand, float scale, float life)
        {
            if (hand == null) return null;
            var p = InHand("Ice scepter", hand, life);
            float s = Mathf.Max(0.8f, scale);
            Crystal(p.transform, new Vector3(0f, -0.25f, 0f) * s, Quaternion.identity, new Vector3(0.05f, 1.05f, 0.05f) * s);
            for (int i = 0; i < 5; i++)
            {
                var dir = Quaternion.Euler(0f, i * 72f, 0f) * (Vector3.up + Vector3.forward * 0.45f);
                Crystal(p.transform, new Vector3(0f, 0.72f, 0f) * s, Quaternion.FromToRotation(Vector3.up, dir), new Vector3(0.06f, 0.2f, 0.06f) * s);
            }
            Crystal(p.transform, new Vector3(0f, 0.7f, 0f) * s, Quaternion.identity, new Vector3(0.1f, 0.32f, 0.1f) * s);
            GorillaIce.Mist(hand.position, 0.4f * s, 2);
            return p;
        }

        /// An ice dagger: a short sharp blade, point out past her fist.
        public static GorillaIceProp Dagger(Transform hand, float scale, float life)
        {
            if (hand == null) return null;
            var p = InHand("Ice dagger", hand, life);
            float s = Mathf.Max(0.8f, scale);
            Crystal(p.transform, new Vector3(0f, 0.05f, 0f) * s, Quaternion.identity, new Vector3(0.07f, 0.38f, 0.07f) * s);
            GorillaIce.Mist(hand.position, 0.3f * s, 2);
            return p;
        }

        /// A spear of ice forming in her hand (thrown with Bolt).
        public static GorillaIceProp Spear(Transform hand, float scale, float life)
        {
            if (hand == null) return null;
            var p = InHand("Ice spear", hand, life);
            float s = Mathf.Max(0.8f, scale);
            Crystal(p.transform, new Vector3(0f, -0.5f, 0f) * s, Quaternion.identity, new Vector3(0.06f, 1.4f, 0.06f) * s);
            p.grow = 0.4f; // it grows in her hand while she winds up
            return p;
        }

        // ----- on the floor and from above -----

        /// A streak of ice shooting along the floor from `from`, `length` metres long.
        public static void Slick(Vector3 from, Vector3 dir, float length, float scale)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) return;
            dir.Normalize();
            from.y = 0.02f;
            int n = Mathf.Max(4, Mathf.RoundToInt(length / 0.35f));
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)(n - 1);
                Vector3 at = from + dir * length * k;
                GorillaSuperFx.Patch(at, new Color(0.78f, 0.93f, 1f, 0.7f), 0.45f * scale, 1.3f);
                // Low flat crystals lying along the streak: the ice catches the light.
                var p = Root("Ice slick", at, 1.4f, 0.06f + k * 0.12f, 0.4f);
                p.fromBelow = true;
                Crystal(p.transform, Vector3.zero, Quaternion.LookRotation(Vector3.up, dir) * Quaternion.Euler(0f, 0f, Random.Range(-20f, 20f)),
                    new Vector3(0.22f, 0.12f, 0.08f) * scale);
            }
            GorillaIce.Mist(from + dir * length * 0.5f, 0.5f * scale, 3);
        }

        /// A huge icicle drops from above onto `to`, arriving `fall` seconds from now. `landed` runs as it hits.
        public static GorillaIceProp Icicle(Vector3 to, float scale, float fall, System.Action landed = null)
        {
            float s = Mathf.Max(1f, scale);
            var p = Root("Icicle", to + Vector3.up * 5f * s, fall + 0.25f, 0.05f, 0.2f);
            p.falling = true; p.fallFrom = to + Vector3.up * 5f * s; p.fallTo = to; p.fall = fall;
            Crystal(p.transform, Vector3.zero, Quaternion.Euler(180f, 0f, 0f), new Vector3(0.3f, 1.6f, 0.3f) * s); // point down
            for (int i = 0; i < 4; i++)
                Crystal(p.transform, Quaternion.Euler(0f, i * 90f, 0f) * new Vector3(0.12f, 0.6f, 0f) * s, Quaternion.Euler(180f, 0f, 0f), new Vector3(0.12f, 0.7f, 0.12f) * s);
            p.landed = () =>
            {
                GorillaIce.Shatter(to + Vector3.up * 0.4f * s, 1.6f * s, 16);
                GorillaSuperFx.Flash(to + Vector3.up * 0.6f * s, new Color(0.8f, 0.94f, 1f), 0.9f * s, 0.25f);
                landed?.Invoke();
            };
            return p;
        }

        // ----- Snowstorm Snowman -----

        public class SnowmanParts
        {
            public GorillaIceProp root;
            public Transform leftArm, rightArm; // pivots at the shoulders: rotate about their local x to swing
            public float height;
        }

        /// A giant snowman, `height` metres tall, standing at `at` and facing `facing`. It grows up out of the
        /// floor over `build` seconds and lives `life` seconds before crumbling.
        public static SnowmanParts Snowman(Vector3 at, Vector3 facing, float height, float build, float life)
        {
            facing.y = 0f;
            if (facing.sqrMagnitude < 1e-4f) facing = Vector3.forward;
            at.y = 0f;
            var p = Root("Snowman", at, life, build, 0.5f);
            p.fromBelow = true;
            p.transform.rotation = Quaternion.LookRotation(facing);
            float h = height;
            var snowM = Snow();
            // Three packed snowballs, smallest on top.
            Ball(p.transform, new Vector3(0f, 0.22f * h, 0f), 0.46f * h, snowM);
            Ball(p.transform, new Vector3(0f, 0.55f * h, 0f), 0.34f * h, snowM);
            var head = Ball(p.transform, new Vector3(0f, 0.82f * h, 0f), 0.24f * h, snowM);
            // Coal eyes and buttons, and an icicle nose.
            Ball(head, new Vector3(-0.18f, 0.12f, 0.45f), 0.11f, Coal());
            Ball(head, new Vector3(0.18f, 0.12f, 0.45f), 0.11f, Coal());
            for (int i = 0; i < 3; i++) Ball(p.transform, new Vector3(0f, (0.48f + i * 0.07f) * h, 0.165f * h), 0.035f * h, Coal());
            Crystal(head, new Vector3(0f, 0f, 0.48f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.12f, 0.5f, 0.12f));
            // A crown of ice on his head: he's the queen's.
            for (int i = 0; i < 6; i++)
                Crystal(head, Quaternion.Euler(0f, i * 60f, 0f) * new Vector3(0f, 0.42f, 0.3f), Quaternion.Euler(-12f, i * 60f, 0f), new Vector3(0.08f, 0.3f, 0.08f));
            // Icicle arms on shoulder pivots, held down at the sides to start with.
            Transform Arm(float side)
            {
                var pivot = new GameObject(side < 0 ? "Snowman left arm" : "Snowman right arm").transform;
                pivot.SetParent(p.transform, false);
                pivot.localPosition = new Vector3(side * 0.17f * h, 0.62f * h, 0f);
                Crystal(pivot, new Vector3(side * 0.05f * h, -0.02f * h, 0f), Quaternion.Euler(0f, 0f, side * 110f), new Vector3(0.06f, 0.38f, 0.06f) * h);
                var fist = Ball(pivot, new Vector3(side * 0.36f * h, -0.14f * h, 0f), 0.13f * h, snowM);
                fist.name = "Snowman fist";
                return pivot;
            }
            var parts = new SnowmanParts { root = p, leftArm = Arm(-1f), rightArm = Arm(1f), height = h };
            GorillaIce.Mist(at + Vector3.up * 0.5f * h, 0.6f * h, 6);
            return parts;
        }

        /// Snow whipping round a spot: call every frame while the storm blows.
        public static void Snowstorm(Vector3 at, float radius, float scale)
        {
            for (int i = 0; i < 3; i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f), y = Random.Range(0.1f, 2.4f) * scale;
                Vector3 p = at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius * Random.Range(0.4f, 1f) + Vector3.up * y;
                Vector3 round = Vector3.Cross(Vector3.up, p - at).normalized;
                GorillaSuperFx.Streak(p, p + round * Random.Range(0.5f, 1.2f) * scale + Vector3.down * 0.1f, new Color(0.95f, 0.97f, 1f, 0.85f), 0.03f * scale, 0.2f);
            }
            if (Random.value < 0.25f) GorillaIce.Mist(at + Vector3.up * Random.Range(0.3f, 1.6f) * scale, radius * 0.5f, 1);
        }

        /// The snowman falls apart into snow.
        public static void Crumble(SnowmanParts s)
        {
            if (s == null || s.root == null) return;
            Vector3 at = s.root.transform.position;
            for (int i = 0; i < 4; i++) GorillaIce.Mist(at + Vector3.up * s.height * (0.2f + i * 0.2f), s.height * 0.4f, 3);
            GorillaSuperFx.Patch(at, new Color(0.95f, 0.97f, 1f, 0.8f), s.height * 0.5f, 1.5f);
            s.root.EndIn(0.5f);
        }

        // ----- Winter's Throne -----

        /// A throne of ice crystals behind `at`, its back to `facing`'s opposite (she stands in front of it).
        public static GorillaIceProp Throne(Vector3 at, Vector3 facing, float scale, float life, float seatTop = 0.7f)
        {
            facing.y = 0f;
            if (facing.sqrMagnitude < 1e-4f) facing = Vector3.forward;
            at.y = 0f;
            float s = Mathf.Max(1f, scale);
            var p = Root("Ice throne", at, life, 0.9f, 0.6f);
            p.fromBelow = true;
            p.transform.rotation = Quaternion.LookRotation(facing);
            // The dais (a wide flat crystal step), the back (tall crystals fanned out), and the arms.
            Crystal(p.transform, new Vector3(0f, 0f, 0f), Quaternion.identity, new Vector3(2.2f, 0.25f, 2.2f) * s);
            for (int i = 0; i < 9; i++)
            {
                float k = (i - 4) / 4f;
                float h = Mathf.Lerp(3.4f, 2f, Mathf.Abs(k));
                Crystal(p.transform, new Vector3(k * 0.9f, 0.1f, -0.8f) * s, Quaternion.Euler(-8f, 0f, -k * 14f), new Vector3(0.32f, h, 0.32f) * s);
            }
            foreach (float side in new[] { -1f, 1f })
                Crystal(p.transform, new Vector3(side * 0.85f, 0.1f, -0.2f) * s, Quaternion.Euler(0f, 0f, side * 6f), new Vector3(0.3f, 1.2f, 0.3f) * s);
            // The seat: a flat block of clear ice between the arms, its top where her hips come to rest.
            var seat = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(seat.GetComponent<Collider>());
            seat.name = "Ice seat";
            seat.transform.SetParent(p.transform, false);
            float top = Mathf.Max(0.35f, seatTop);
            seat.transform.localScale = new Vector3(1.25f * s, top, 0.75f * s);
            seat.transform.localPosition = new Vector3(0f, top * 0.5f, -0.4f * s);
            seat.GetComponent<MeshRenderer>().sharedMaterial = GorillaIce.Ice();
            GorillaIce.Mist(at + Vector3.up * 1.2f * s, 1.4f * s, 8);
            return p;
        }

        /// Chains of ice binding a fighter: rings of crystals round their chest, waist and legs.
        public static GorillaIceProp Chains(Transform body, float height, float radius, float life)
        {
            var p = Root("Ice chains", body.position, life, 0.25f, 0.2f);
            p.follow = body;
            foreach (float k in new[] { 0.25f, 0.5f, 0.68f })
            {
                const int links = 10;
                for (int i = 0; i < links; i++)
                {
                    float a = i * 360f / links;
                    Vector3 at = Quaternion.Euler(0f, a, 0f) * Vector3.forward * radius * 1.15f + Vector3.up * height * k;
                    Crystal(p.transform, at, Quaternion.Euler(0f, a + 90f, 90f), new Vector3(0.07f, radius * 0.7f, 0.07f));
                }
            }
            return p;
        }

        /// A huge chandelier of icicles drops from above onto `to`, arriving `fall` seconds from now.
        public static GorillaIceProp Chandelier(Vector3 to, float scale, float fall, System.Action landed = null)
        {
            float s = Mathf.Max(1f, scale);
            Vector3 top = to + Vector3.up * 4.5f * s; // (from 7: it fell from above the shot and showed for only 3 frames)
            var p = Root("Ice chandelier", top, fall + 0.3f, 0.3f, 0.25f);
            p.falling = true; p.fallFrom = top; p.fallTo = to + Vector3.up * 0.3f * s; p.fall = fall;
            // The real chandelier from her hall (the same model that hangs over the Palace arena), on a short chain.
            // Only if it's missing does it fall back to the crystal cluster below (which read as a clump of icicles).
            var model = GorillaGlb.Place(p.transform, "ice-chandelier", Vector3.zero, 2.6f * s);
            if (model != null)
            {
                // Its own crystal look (the solid ice material turned it plastic blue in v16), lit from inside so it
                // glints as it falls. After it lands it lies there crushed, a pile on the floor, and melts into a frost
                // puddle over 2 s instead of vanishing (v15) or standing upright in mid-air (v16).
                var glowGo = new GameObject("Chandelier glow");
                glowGo.transform.SetParent(p.transform, false);
                glowGo.transform.localPosition = Vector3.up * 1.0f * s;
                var glow = glowGo.AddComponent<Light>();
                glow.type = LightType.Point; glow.color = new Color(0.75f, 0.92f, 1f); glow.range = 3.5f * s; glow.intensity = 1.6f;
                p.life = fall + 2.2f; p.melt = 0.8f;
                p.landed = () =>
                {
                    p.fallTo = to; p.fromBelow = true; // the pile sits on the floor and melts down into it
                    if (model != null) model.localScale = Vector3.Scale(model.localScale, new Vector3(1.25f, 0.35f, 1.25f));
                    if (glow != null) glow.intensity = 0.8f;
                    GorillaSuperFx.Patch(to, new Color(0.8f, 0.94f, 1f, 0.7f), 1.6f * s, 2.6f);
                    for (int i = 0; i < 4; i++) GorillaIce.Shatter(to + Vector3.up * (0.3f + i * 0.3f) * s, 2f * s, 14);
                    GorillaSuperFx.Flash(to + Vector3.up * 0.8f * s, Color.white, 1.8f * s, 0.35f);
                    landed?.Invoke();
                };
                return p;
            }
            Crystal(p.transform, Vector3.zero, Quaternion.Euler(180f, 0f, 0f), new Vector3(0.35f, 1.8f, 0.35f) * s);
            for (int ring = 0; ring < 2; ring++)
            {
                int n = ring == 0 ? 8 : 12;
                float r = ring == 0 ? 0.6f : 1.1f;
                for (int i = 0; i < n; i++)
                {
                    Vector3 at = Quaternion.Euler(0f, i * 360f / n, 0f) * Vector3.forward * r * s + Vector3.up * 0.4f * s;
                    Crystal(p.transform, at, Quaternion.Euler(180f, 0f, 0f), new Vector3(0.14f, ring == 0 ? 1.1f : 0.8f, 0.14f) * s);
                }
            }
            p.landed = () =>
            {
                for (int i = 0; i < 4; i++) GorillaIce.Shatter(to + Vector3.up * (0.3f + i * 0.3f) * s, 2f * s, 14);
                GorillaSuperFx.Flash(to + Vector3.up * 0.8f * s, Color.white, 1.8f * s, 0.35f);
                landed?.Invoke();
            };
            return p;
        }
    }
}
