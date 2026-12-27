using UnityEngine;

namespace Bubba.Gorilla
{
    /// A sword that is its own model, not part of the fighter's skin (Fire King, Phantom Mask).
    /// It hangs across the back while the fighter uses fists and feet, and jumps to the right hand
    /// for sword moves. The blade points from the hand toward the SwordTip bone when the skeleton has one.
    /// With lava on, the blade glows orange, flickers, and burns brighter while it's out.
    [DefaultExecutionOrder(200)] // after GorillaBody has fixed the pose
    public class GorillaHeldSword : MonoBehaviour
    {
        public GorillaFighter fighter;
        public Transform sword;      // the sword model (child of this object)
        public Transform hand, tip, back;
        [Tooltip("Glowing orange lava blade (Fire King).")]
        public bool lava;
        [Tooltip("Hold it out of the hand even during sword moves (for the select screen).")]
        public bool alwaysOnBack;
        /// For the intro, which plays clips straight on the model: 1 = in the hand, 0 = on the back,
        /// -1 = as the fight says (in the hand for sword moves).
        [System.NonSerialized] public int force = -1;
        /// True while the weapon itself has been thrown (Sir Aurelius's javelin): hidden until the move is over.
        [System.NonSerialized] public bool thrown;

        private Vector3 gripLocal, pointLocal; // in the sword model's own space: the middle of the grip, and the blade tip
        private float length;
        private Material[] glowMats = new Material[0];
        private Light glowLight;
        private ParticleSystem embers;
        private float drawn; // 0 on the back, 1 in the hand (blends so it doesn't pop)
        private bool handleLow;
        private Renderer body;          // the fighter's skin: when a special hides it (Shadow Step's smoke), the sword goes too
        private Renderer[] swordRenderers = new Renderer[0];

        /// For the specials check: how drawn it is, which end it thinks is the handle, and which way the blade points
        /// (up, forward and side: 1 = straight along that way).
        public string Report()
        {
            if (sword == null || fighter == null) return "-";
            Vector3 blade = (sword.TransformPoint(pointLocal) - sword.TransformPoint(gripLocal)).normalized;
            Vector3 fwd = fighter.Forward, side = Vector3.Cross(Vector3.up, fwd).normalized;
            return $"drawn={drawn:0.0} handleLow={handleLow} blade up={blade.y:0.00} fwd={Vector3.Dot(blade, fwd):0.00} side={Vector3.Dot(blade, side):0.00}";
        }

        /// Builds the sword from its model under Resources and hangs it on the fighter.
        public static GorillaHeldSword Add(GorillaFighter f, GameObject prefab, Transform model, float scale, bool lava)
        {
            if (prefab == null || model == null) return null;
            var holder = new GameObject("Held sword");
            holder.transform.SetParent(f.transform, false);
            var s = holder.AddComponent<GorillaHeldSword>();
            s.fighter = f;
            s.lava = lava;
            s.hand = Find(model, "RightHand");
            s.tip = Find(model, "SwordTip");
            s.back = Find(model, "Spine2");
            var m = Instantiate(prefab, holder.transform);
            m.name = "Sword";
            s.sword = m.transform;
            s.swordRenderers = m.GetComponentsInChildren<Renderer>();
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (s.body == null || r.sharedMesh != null && s.body is SkinnedMeshRenderer sb && sb.sharedMesh != null && r.sharedMesh.vertexCount > sb.sharedMesh.vertexCount) s.body = r;
            foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);
            s.Measure(scale);
            if (lava) s.MakeLava(scale);
            return s;
        }

        /// Finds the long axis of the sword and which end is the handle.
        /// The crossguard makes the handle end the wider of the two.
        private void Measure(float scale)
        {
            var filters = sword.GetComponentsInChildren<MeshFilter>();
            var skins = sword.GetComponentsInChildren<SkinnedMeshRenderer>();
            var pts = new System.Collections.Generic.List<Vector3>();
            foreach (var mf in filters)
                if (mf.sharedMesh != null && mf.sharedMesh.isReadable)
                    foreach (var v in mf.sharedMesh.vertices) pts.Add(sword.InverseTransformPoint(mf.transform.TransformPoint(v)));
            foreach (var sk in skins)
                if (sk.sharedMesh != null && sk.sharedMesh.isReadable)
                    foreach (var v in sk.sharedMesh.vertices) pts.Add(sword.InverseTransformPoint(sk.transform.TransformPoint(v)));
            if (pts.Count == 0)
            {
                // No readable mesh: trust the renderer bounds, handle at the bottom.
                var r = sword.GetComponentInChildren<Renderer>();
                var b = r != null ? r.bounds : new Bounds(sword.position, Vector3.one);
                gripLocal = sword.InverseTransformPoint(b.center - Vector3.up * b.extents.y * 0.8f);
                pointLocal = sword.InverseTransformPoint(b.center + Vector3.up * b.extents.y);
            }
            else
            {
                Vector3 min = pts[0], max = pts[0];
                foreach (var p in pts) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
                Vector3 size = max - min;
                int axis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
                float lo = min[axis], hi = max[axis], span = Mathf.Max(1e-4f, hi - lo);
                // How wide each end is (the last third at each end: the Phantom Mask sword's guard sits 27% in).
                float wLo = 0f, wHi = 0f;
                Vector3 c = (min + max) * 0.5f;
                foreach (var p in pts)
                {
                    float k = (p[axis] - lo) / span;
                    Vector3 off = p - c; off[axis] = 0f;
                    if (k < 0.35f) wLo = Mathf.Max(wLo, off.magnitude);
                    else if (k > 0.65f) wHi = Mathf.Max(wHi, off.magnitude);
                }
                handleLow = wLo >= wHi;
                Vector3 g = c, t = c;
                // The grip is about a tenth of the way in from the pommel; the point is the far end.
                g[axis] = handleLow ? lo + span * 0.09f : hi - span * 0.09f;
                t[axis] = handleLow ? hi : lo;
                gripLocal = g; pointLocal = t;
                length = span;
            }
            // Fire King's sword is about 1.2 m long next to a 1.85 m king: size it to the fighter.
            float want = 1.15f * Mathf.Max(0.5f, (fighter != null ? fighter.height : 1.85f) / 1.85f);
            float have = Mathf.Max(1e-3f, (pointLocal - gripLocal).magnitude * 1.1f);
            sword.localScale = Vector3.one * (want / have);
        }

        private void MakeLava(float scale)
        {
            var rs = sword.GetComponentsInChildren<Renderer>();
            glowMats = new Material[rs.Length];
            for (int i = 0; i < rs.Length; i++)
            {
                var mat = rs[i].material; // its own copy
                mat.EnableKeyword("_EMISSION");
                // Glow through the blade's own picture, so the hilt and the blade's detail still show (not one flat colour).
                if (mat.HasProperty("_EmissionMap") && mat.mainTexture != null) mat.SetTexture("_EmissionMap", mat.mainTexture);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                glowMats[i] = mat;
            }
            var lightGo = new GameObject("Lava glow");
            lightGo.transform.SetParent(transform, false);
            glowLight = lightGo.AddComponent<Light>();
            glowLight.type = LightType.Point;
            glowLight.color = new Color(1f, 0.45f, 0.1f);
            glowLight.range = 2.2f;
            glowLight.shadows = LightShadows.None;
            embers = GorillaStage.Flames(lightGo.transform, Vector3.zero, new Vector3(0.08f, 0.6f, 0.08f), 18f, 0.25f);
        }

        /// Straight onto his back this frame (no swing across through whatever is beside him).
        public void SnapAway() { drawn = 0f; }

        private void LateUpdate()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            if (fighter == null || sword == null) return;
            // Hidden with the fighter (vanishing into smoke), shown again with him.
            bool show = (body == null || body.enabled) && !thrown;
            foreach (var r in swordRenderers) if (r != null && r.enabled != show) r.enabled = show;
            if (glowLight != null) glowLight.enabled = show;
            if (embers != null) { var em = embers.emission; em.enabled = show; }
            bool want = !alwaysOnBack && hand != null && (force >= 0 ? force == 1 : fighter.SwordOut);
            drawn = Mathf.MoveTowards(drawn, want ? 1f : 0f, Time.deltaTime * 9f);

            float size = sword.localScale.x;
            Vector3 gripOffset = gripLocal * size, along = (pointLocal - gripLocal) * size;

            // On the back: diagonal, handle up over the left shoulder.
            Quaternion onBack = Quaternion.identity; Vector3 backGrip = Vector3.zero;
            if (back != null)
            {
                Vector3 fwd = fighter.Forward, right = Vector3.Cross(Vector3.up, fwd).normalized;
                Vector3 bladeDir = (-Vector3.up * 0.85f + right * 0.5f).normalized; // point down to the right hip
                backGrip = back.position - fwd * 0.2f * fighter.height / 1.85f + Vector3.up * 0.28f * fighter.height / 1.85f - right * 0.18f;
                onBack = Quaternion.FromToRotation(along.normalized, bladeDir);
            }
            // In the hand: grip in the fist, blade toward the SwordTip bone (or along the forearm).
            Quaternion inHand = onBack; Vector3 handGrip = backGrip;
            if (hand != null)
            {
                Vector3 dir = tip != null ? (tip.position - hand.position) : hand.position - hand.parent.position;
                if (dir.sqrMagnitude < 1e-6f) dir = fighter.Forward;
                inHand = Quaternion.FromToRotation(along.normalized, dir.normalized);
                handGrip = hand.position + dir.normalized * 0.06f * fighter.height / 1.85f;
            }
            Quaternion rot = Quaternion.Slerp(onBack, inHand, drawn);
            Vector3 grip = Vector3.Lerp(backGrip, handGrip, drawn);
            sword.rotation = rot;
            sword.position = grip - rot * gripOffset;
            if (back == null && hand == null) sword.gameObject.SetActive(false);

            if (!lava) return;
            // Lava: a slow flicker, brighter while he's swinging it. The glow goes through the blade's picture,
            // in a deep orange (the old bright yellow-orange washed out to flat yellow on screen).
            float flicker = 0.8f + 0.2f * Mathf.PerlinNoise(GorillaClock.time * 3.1f, 0.3f);
            float heat = Mathf.Lerp(0.9f, 2f, drawn) * flicker;
            var c = new Color(1f, 0.27f, 0.02f) * heat;
            foreach (var m in glowMats) if (m != null && m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c);
            if (glowLight != null)
            {
                glowLight.transform.position = sword.position + rot * (gripOffset + along * 0.55f);
                glowLight.transform.rotation = rot * Quaternion.FromToRotation(Vector3.up, along.normalized);
                glowLight.intensity = 0.6f + 1.6f * drawn * flicker;
            }
            if (embers != null)
            {
                var e = embers.emission;
                e.rateOverTime = 4f + 30f * drawn;
            }
        }

        private static Transform Find(Transform root, string name)
        {
            if (root.name == name || root.name.EndsWith(":" + name)) return root;
            foreach (Transform c in root)
            {
                var hit = Find(c, name);
                if (hit != null) return hit;
            }
            return null;
        }
    }
}
