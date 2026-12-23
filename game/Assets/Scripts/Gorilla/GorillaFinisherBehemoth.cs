using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Protocol: Behemoth (Megaton, Preston's design): Critical Mass played by his giant robot form.
    ///   Transformation  The molten glow surges up his arms, steam and sparks blast off him, and out of the burst
    ///                   rises Preston's robot (Resources/Behemoth/Behemoth, his Hyper3D model, rigged with
    ///                   tools/blender/1_humanoid_rig.py), half again his size, furnace stacks roaring.
    ///   Then the whole Critical Mass runs as the robot: the double-fist slam, the claw round the neck and the
    ///   lift, the barrage, and the thruster leap and head-first crater piledriver, stacks firing.
    ///   Cooldown        Thick white steam pours off the armor, and Megaton is back in his tank top, dusting off.
    /// How: Megaton grows (his model is scaled) and is hidden; the robot copies his pose every frame (each bone turned
    /// by how far Megaton's bone has turned from its rest pose, so the two skeletons needn't match their rests), and a
    /// two-bone IK puts the robot's wrists where Megaton's hands are, so the grabs and hits line up.
    /// Off switch: BehemothOn = false, or no model in the build: plain Critical Mass, as before.
    public partial class GorillaFinisher
    {
        public static bool BehemothOn = true;
        private const float BHPre = 1.15f, BHSwap = 0.5f, BHGrow = 1.2f;
        private static readonly Color BHGlow = new Color(1f, 0.42f, 0.08f);
        private static int bhAvailable = -1;

        /// The transformation's head start before Critical Mass's own timeline (0 when there's no robot).
        internal static float BehemothPre
        {
            get
            {
                if (!BehemothOn) return 0f;
                if (bhAvailable < 0) bhAvailable = Resources.Load<GameObject>("Behemoth/Behemoth") != null ? 1 : 0;
                return bhAvailable == 1 ? BHPre : 0f;
            }
        }

        private Transform bhRoot, bhModel;            // the robot, and Megaton's own model root (the one that's grown)
        private Vector3 bhModelScale;
        private Material bhMat;
        private readonly Dictionary<string, Transform> bhBones = new Dictionary<string, Transform>();
        private readonly Dictionary<string, Quaternion> bhRest = new Dictionary<string, Quaternion>(); // robot rest, root space
        private readonly List<Transform> bhOrder = new List<Transform>();
        private readonly Dictionary<Transform, Vector3> bhForeScale = new Dictionary<Transform, Vector3>();
        private readonly List<Renderer> bhHidden = new List<Renderer>();
        private Transform bhSrcRoot;
        private readonly Dictionary<string, Transform> bhSrcBones = new Dictionary<string, Transform>();
        private readonly Dictionary<string, Quaternion> bhSrcRest = new Dictionary<string, Quaternion>();
        private float bhRobotShoulder, bhSrcShoulder, bhRobotHips, bhSrcHips, bhG = 1f, bhUnit = 1f;
        private bool bhOn, bhShown, bhBack, bhBurst;
        private float bhPuff;
        // Checks (editor clip): BUBBA_BEHEMOTH_GHOST=1 keeps Megaton visible and stands the robot 3 m to his side;
        // BUBBA_BEHEMOTH_DEBUG=<file> writes where each arm bone of both is, a few times in the finisher.
        private static readonly bool bhGhost = System.Environment.GetEnvironmentVariable("BUBBA_BEHEMOTH_GHOST") == "1";
        private static readonly string bhDebug = System.Environment.GetEnvironmentVariable("BUBBA_BEHEMOTH_DEBUG");
        private int bhDebugNext;

        /// Critical Mass's own clock, after the transformation's head start.
        private float CMT(float t) => bhOn ? Mathf.Max(0f, t - BHPre) : t;
        /// How much bigger Megaton (and so the robot) is this frame.
        private float BhGrowth => bhOn ? bhG : 1f;

        private void BeginBehemoth()
        {
            bhOn = false;
            if (BehemothPre <= 0f || winner == null) return;
            var src = winner.GetComponentInChildren<Animator>();
            var prefab = Resources.Load<GameObject>("Behemoth/Behemoth");
            if (src == null || prefab == null) return;
            var go = Instantiate(prefab);
            go.name = "Protocol Behemoth";
            made.Add(go);
            bhRoot = go.transform;
            foreach (var a in go.GetComponentsInChildren<Animator>()) a.enabled = false;
            var skins = go.GetComponentsInChildren<SkinnedMeshRenderer>();
            if (skins.Length == 0) { Destroy(go); return; }
            bhMat = BehemothMaterial();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (bhMat != null) r.sharedMaterial = bhMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                if (r is SkinnedMeshRenderer sk) sk.updateWhenOffscreen = true;
            }
            bhRoot.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            bhRoot.localScale = Vector3.one;
            Rests(bhRoot, skins, bhBones, bhRest);
            foreach (var tr in go.GetComponentsInChildren<Transform>()) if (bhBones.ContainsKey(tr.name)) bhOrder.Add(tr);
            if (!bhBones.ContainsKey("Hips") || !bhBones.ContainsKey("RightArm") || !bhBones.ContainsKey("LeftArm")) { Destroy(go); bhBones.Clear(); bhOrder.Clear(); return; }
            bhRobotShoulder = RootPoint(bhRoot, bhBones["RightArm"].position).y;
            bhRobotHips = RootPoint(bhRoot, bhBones["Hips"].position).y;
            bhModel = src.transform;
            bhModelScale = bhModel.localScale;
            UseSource(src.transform);
            bhOn = true; bhShown = false; bhBack = false; bhBurst = false; bhG = 1f;
            SetRobotVisible(false);
            winner.Announce("PROTOCOL: BEHEMOTH.");
        }

        /// Each bone's rest rotation (and where it is), in its model root's space, from the skin's bind poses.
        private static void Rests(Transform root, SkinnedMeshRenderer[] skins, Dictionary<string, Transform> bones, Dictionary<string, Quaternion> rest)
        {
            bones.Clear(); rest.Clear();
            Quaternion inv = Quaternion.Inverse(root.rotation);
            foreach (var sk in skins)
            {
                var bs = sk.bones; var bind = sk.sharedMesh != null ? sk.sharedMesh.bindposes : null;
                if (bs == null || bind == null) continue;
                for (int i = 0; i < bs.Length && i < bind.Length; i++)
                {
                    if (bs[i] == null || bones.ContainsKey(bs[i].name)) continue;
                    Matrix4x4 restWorld = sk.transform.localToWorldMatrix * bind[i].inverse;
                    bones[bs[i].name] = bs[i];
                    rest[bs[i].name] = inv * restWorld.rotation;
                }
            }
        }

        private static Vector3 RootPoint(Transform root, Vector3 world) => Vector3.Scale(Quaternion.Inverse(root.rotation) * (world - root.position), Inv(root.lossyScale));
        private static Vector3 Inv(Vector3 v) => new Vector3(1f / Mathf.Max(1e-5f, v.x), 1f / Mathf.Max(1e-5f, v.y), 1f / Mathf.Max(1e-5f, v.z));

        /// The model the robot copies this frame: Megaton, or his leaping copy.
        private void UseSource(Transform src)
        {
            if (src == bhSrcRoot) return;
            bhSrcRoot = src;
            var skins = src.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            // The bind poses are where the bones were when the mesh was made, which is the same for the copy.
            Rests(src, skins, bhSrcBones, bhSrcRest);
            bhSrcShoulder = bhSrcBones.TryGetValue("RightArm", out var sh) ? BindHeight(src, skins, "RightArm") : 1f;
            bhSrcHips = bhSrcBones.ContainsKey("Hips") ? BindHeight(src, skins, "Hips") : 1f;
        }

        /// A bone's height at rest above the model root's floor, in the model's own units.
        private static float BindHeight(Transform root, SkinnedMeshRenderer[] skins, string bone)
        {
            foreach (var sk in skins)
            {
                var bs = sk.bones; var bind = sk.sharedMesh != null ? sk.sharedMesh.bindposes : null;
                if (bs == null || bind == null) continue;
                for (int i = 0; i < bs.Length && i < bind.Length; i++)
                {
                    if (bs[i] == null || bs[i].name != bone) continue;
                    Matrix4x4 restWorld = sk.transform.localToWorldMatrix * bind[i].inverse;
                    return RootPoint(root, restWorld.GetColumn(3)).y;
                }
            }
            return 1f;
        }

        private Material BehemothMaterial()
        {
            var color = Resources.Load<Texture2D>("Behemoth/Behemoth_Color");
            var normal = Resources.Load<Texture2D>("Behemoth/Behemoth_Normal");
            var glow = Resources.Load<Texture2D>("Behemoth/Behemoth_Emission");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null || UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null) shader = Shader.Find("Standard");
            if (shader == null) return null;
            var mat = new Material(shader) { color = Color.white };
            if (color != null) { mat.mainTexture = color; if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", color); }
            if (normal != null && mat.HasProperty("_BumpMap")) { mat.SetTexture("_BumpMap", normal); mat.EnableKeyword("_NORMALMAP"); }
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.2f); // low: in the dark arenas a mirror-like metal shows only black
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.45f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.45f);
            if (glow != null && mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", glow);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", glow != null ? Color.white * 1.5f : Color.black);
            return mat;
        }

        private void SetRobotVisible(bool on)
        {
            if (bhRoot == null) return;
            foreach (var r in bhRoot.GetComponentsInChildren<Renderer>(true)) r.enabled = on;
        }

        /// Megaton's own meshes (and the leaping copy's) off while the robot stands in for him. Effects stay.
        private void HideMegaton()
        {
            if (winner == null || bhGhost) return;
            foreach (var r in winner.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (bhRoot != null && r.transform.IsChildOf(bhRoot)) continue;
                r.enabled = false;
                if (!bhHidden.Contains(r) && !winnerHidden.Contains(r)) bhHidden.Add(r);
            }
            if (giant != null)
                foreach (var r in giant.GetComponentsInChildren<Renderer>())
                    if (!(r is ParticleSystemRenderer)) r.enabled = false;
            if (cmCopyGlow != null) cmCopyGlow.Visible(false);
        }

        private void ShowMegaton()
        {
            foreach (var r in bhHidden) if (r != null) r.enabled = true;
            bhHidden.Clear();
        }

        // ----- each frame -----

        /// The transformation, the stacks firing, and the change back. t is the finisher's own clock.
        private void RunBehemoth(float t)
        {
            if (!bhOn || winner == null) return;
            float c = t - BHPre; // Critical Mass's clock
            Vector3 floor = WinnerFloor;
            float h = winner.height * BhGrowth;
            if (t < BHSwap)
            {
                // The molten glow surges up his arms and over his chest; steam and sparks build.
                if (cmArms != null && t < 0.05f) { cmArms.Glow(3, 1f, 1.6f); cmArms.Steam(BHSwap, 1.6f); }
                if (Time.time > bhPuff)
                {
                    bhPuff = Time.time + 0.04f;
                    float k = t / BHSwap;
                    foreach (var n in new[] { "LeftForeArm", "RightForeArm", "LeftArm", "RightArm", "Spine2" })
                    {
                        var b = winner.Bone(n);
                        if (b == null || Random.value > 0.3f + 0.7f * k) continue;
                        GorillaSuperFx.Flash(b.position + Random.insideUnitSphere * 0.15f * WS, Color.Lerp(GorillaMegatonArms.Molten, BHGlow, k), (0.25f + 0.4f * k) * WS, 0.12f);
                        GorillaSuperFx.Puff(b.position + Random.insideUnitSphere * 0.2f * WS, CMSteam, (0.3f + 0.5f * k) * WS, 0.6f);
                    }
                }
            }
            else if (!bhShown)
            {
                // The burst: a blinding flash, a wall of steam and a shower of sparks, and out of it, the robot.
                bhShown = true;
                Vector3 mid = floor + Vector3.up * h * 0.5f;
                GorillaSuperFx.Flash(mid, new Color(1f, 0.75f, 0.4f), 3.2f * WS, 0.35f);
                GorillaSuperFx.Ring(floor + Vector3.up * 0.05f, Color.white, 3f * WS, 0.5f);
                Shockwave(floor, 7f * WS);
                for (int i = 0; i < 26; i++)
                    GorillaSuperFx.Puff(floor + Vector3.up * Random.Range(0.1f, h) + Random.insideUnitSphere * 0.7f * WS, CMSteam, Random.Range(0.6f, 1.1f) * WS, Random.Range(0.9f, 1.5f));
                Burst(mid, 90, new Color(1f, 0.9f, 0.5f), BHGlow, 9f, 0.07f, 1.1f, true, 0.9f);
                Burst(floor + Vector3.up * 0.1f, 60, Dust, new Color(0.4f, 0.36f, 0.3f), 6f, 0.5f, 0.15f, false, 1.2f);
                HideMegaton();
                SetRobotVisible(true);
                winner.Announce("PROTOCOL: BEHEMOTH.");
            }
            // He grows inside the cloud, with a little overshoot.
            if (!bhBack)
            {
                float g = Mathf.Clamp01((t - BHSwap) / 0.4f);
                bhG = 1f + (BHGrow - 1f) * (g < 1f ? Mathf.Sin(g * Mathf.PI * 0.5f) * 1.06f : 1f);
            }
            // The furnace stacks: plasma and smoke, hardest at the slam, the roar, the leap and the crater.
            if (bhShown && !bhBack && Time.time > bhPuff)
            {
                bool hard = t < BHPre || (c > CMClap && c < CMCatch) || (c > CMTakeoff - 0.1f && c < CMHit + 0.4f);
                bhPuff = Time.time + (hard ? 0.03f : 0.12f);
                Stacks(hard ? 1f : 0.35f);
            }
            // The change back: steam pours off the armor and he's Megaton again, dusting himself off.
            if (!bhBack && c > CMBrush - 0.25f)
            {
                bhBack = true;
                Vector3 mid = floor + Vector3.up * h * 0.5f;
                for (int i = 0; i < 30; i++)
                    GorillaSuperFx.Puff(floor + Vector3.up * Random.Range(0.1f, h) + Random.insideUnitSphere * 0.8f * WS, CMSteam, Random.Range(0.7f, 1.2f) * WS, Random.Range(1.2f, 2f));
                GorillaSuperFx.Flash(mid, Color.white, 2f * WS, 0.25f);
                SetRobotVisible(false);
                ShowMegaton();
                bhG = 1f;
                if (bhModel != null) bhModel.localScale = bhModelScale;
                if (cmArms != null) cmArms.Steam(1.2f, 1.8f);
            }
            if (!bhBack && bhModel != null) bhModel.localScale = bhModelScale * bhG;
        }

        /// Smoke and orange fire out of the four stacks on his back and shoulders.
        private void Stacks(float power)
        {
            var spine = bhBones.TryGetValue("Spine2", out var s2) ? s2 : null;
            if (spine == null || bhRoot == null) return;
            Vector3 up = bhRoot.up, back = -bhRoot.forward, side = bhRoot.right;
            float u = bhUnit;
            Vector3[] tips =
            {
                spine.position + up * 0.47f * u + back * 0.14f * u + side * 0.2f * u,
                spine.position + up * 0.47f * u + back * 0.14f * u - side * 0.2f * u,
                spine.position + up * 0.3f * u + side * 0.36f * u,
                spine.position + up * 0.3f * u - side * 0.36f * u,
            };
            foreach (var p in tips)
            {
                if (Random.value > 0.4f + 0.6f * power) continue;
                GorillaSuperFx.Flash(p, BHGlow, (0.25f + 0.35f * power) * u, 0.1f);
                GorillaSuperFx.Puff(p + up * 0.2f * u, new Color(0.35f, 0.33f, 0.32f, 0.6f), (0.25f + 0.3f * power) * u, 0.9f);
            }
        }

        /// After Critical Mass has posed him (and the camera): the robot takes his pose, and the picture follows it.
        private void LateBehemoth(float t)
        {
            if (!bhOn || bhRoot == null || winner == null) return;
            if (!bhShown || bhBack) return;
            HideMegaton();
            Transform src = cmCopy && giant != null ? giant : bhModel;
            if (src == null) return;
            UseSource(src);
            // Shoulder to shoulder: the robot is put so its shoulders are as high as his (its legs are shorter).
            float k = bhSrcShoulder / Mathf.Max(0.01f, bhRobotShoulder);
            bhRoot.SetPositionAndRotation(src.position + (bhGhost ? Side * 3f * WS : Vector3.zero), src.rotation);
            bhRoot.localScale = src.lossyScale * k;
            bhUnit = src.lossyScale.y * k; // one robot model unit, in metres
            Quaternion srcInv = Quaternion.Inverse(src.rotation);
            foreach (var rb in bhOrder)
            {
                if (!bhSrcBones.TryGetValue(rb.name, out var sb) || sb == null) continue;
                Quaternion cur = srcInv * sb.rotation;
                Quaternion target = cur * Quaternion.Inverse(bhSrcRest[rb.name]) * bhRest[rb.name];
                rb.rotation = bhRoot.rotation * target;
                if (rb.name == "Hips")
                {
                    // His hips, lowered to the robot's (so the feet stay on the floor).
                    Vector3 hp = RootPoint(src, sb.position);
                    hp *= src.lossyScale.y; // into metres in the source root's frame
                    hp.y *= (bhRobotHips * bhUnit) / Mathf.Max(0.01f, bhSrcHips * src.lossyScale.y);
                    rb.position = src.position + src.rotation * hp + (bhGhost ? Side * 3f * WS : Vector3.zero);
                }
            }
            // The arms by where his are, not by turning: the upper arm points where his upper arm points, the forearm
            // where his forearm points (copying the upper arm's turn could leave it pointing backwards, the "slab" in
            // the first clip), then the wrists go where his hands are, so the grabs, hits and piledriver grip line up.
            foreach (var side in new[] { "Left", "Right" })
            {
                bhSrcBones.TryGetValue(side + "Arm", out var ma); bhSrcBones.TryGetValue(side + "ForeArm", out var mb); bhSrcBones.TryGetValue(side + "Hand", out var mc);
                Transform ra = Bh(side + "Arm"), rfb = Bh(side + "ForeArm"), rc = Bh(side + "Hand");
                if (ma == null || mb == null || mc == null || ra == null || rfb == null || rc == null) continue;
                // Rocket Fist: while his forearm is off on its chain (folded to nothing), the robot's is too, and the
                // flying fist leaves from its elbow. Aiming at a forearm that isn't there folded the arm into a board.
                if (!bhForeScale.ContainsKey(rfb)) bhForeScale[rfb] = rfb.localScale;
                bool rocketOut = mb.lossyScale.x < ma.lossyScale.x * 0.3f;
                rfb.localScale = rocketOut ? bhForeScale[rfb] * 0.001f : bhForeScale[rfb];
                // Each arm piece starts from its rest pose on the piece above it (shoulder on the chest, upper arm on
                // the shoulder, forearm on the upper arm, claw on the forearm) and is then only swung to point where his
                // does. Copying his turns gave the pieces a wrong twist (up to half a turn), so the big gauntlet and
                // shoulder plates stood up behind the back like a slab.
                Transform rs = Bh(side + "Shoulder"), chest = Bh("Spine2");
                if (rs != null && chest != null) RestOn(rs, chest);
                if (rs != null) RestOn(ra, rs);
                RestOn(rfb, ra); RestOn(rc, rfb);
                Aim(ra, rfb.position - ra.position, mb.position - ma.position);
                if (rocketOut) continue;
                RestOn(rfb, ra); RestOn(rc, rfb);
                Aim(rfb, rc.position - rfb.position, mc.position - mb.position);
                RestOn(rc, rfb);
                TwoBone(ra, rfb, rc, mc.position + (bhGhost ? Side * 3f * WS : Vector3.zero));
            }
            if (!string.IsNullOrEmpty(bhDebug)) DebugDump(t, src);
            // The emissive glow throbs, hottest in the big beats.
            if (bhMat != null && bhMat.HasProperty("_EmissionColor"))
            {
                float c = CMT(t);
                float hot = (c > CMClap && c < CMCatch) || (c > CMBarrage && c < CMHit + 0.5f) ? 2.6f : 1.5f;
                bhMat.SetColor("_EmissionColor", Color.white * hot * (0.85f + 0.15f * Mathf.Sin(t * 25f)));
            }
            // The close-up on his face during the roar goes to the robot's face.
            float cc = CMT(t);
            if (HasShot && cc > CMFreeze && cc < CMCatch)
            {
                var mh = winner.Bone("Head"); var rh = Bh("Head");
                if (mh != null && rh != null) { Vector3 d = rh.position - mh.position; ShotPos += d * 1.2f; ShotLook += d; }
            }
        }

        private void DebugDump(float t, Transform src)
        {
            float[] at = { 0.3f, BHPre + 0.1f, BHPre + CMCatch + 0.3f, BHPre + CMBarrage + 0.3f, BHPre + CMTakeoff + 0.2f };
            if (bhDebugNext >= at.Length || t < at[bhDebugNext]) return;
            bhDebugNext++;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"--- t={t:F2} src={src.name} srcScale={src.lossyScale.x:F3} robotScale={bhRoot.lossyScale.x:F3} grow={bhG:F2}");
            foreach (var n in new[] { "Hips", "Spine2", "LeftShoulder", "LeftArm", "LeftForeArm", "LeftHand", "RightShoulder", "RightArm", "RightForeArm", "RightHand", "Head" })
            {
                bhSrcBones.TryGetValue(n, out var sbn); var live = winner.Bone(n); var rb = Bh(n);
                int dupS = 0; foreach (var x in src.GetComponentsInChildren<Transform>(true)) if (x.name == n) dupS++;
                int dupW = 0; foreach (var x in winner.GetComponentsInChildren<Transform>(true)) if (x.name == n) dupW++;
                string path(Transform x) { if (x == null) return "null"; string p = x.name; var q = x.parent; int k = 0; while (q != null && k++ < 12) { p = q.name + "/" + p; q = q.parent; } return p; }
                Vector3 off = bhGhost ? Side * 3f * WS : Vector3.zero;
                sb.AppendLine($"{n}: srcSkinBone={path(sbn)} liveBone={(live == sbn ? "same" : path(live))} dupInSrc={dupS} dupInWinner={dupW} src={(sbn != null ? sbn.position : Vector3.zero)} robot-off={(rb != null ? rb.position - off : Vector3.zero)} srcRot={(sbn != null ? sbn.rotation.eulerAngles : Vector3.zero)} robRot={(rb != null ? rb.rotation.eulerAngles : Vector3.zero)}");
            }
            System.IO.File.AppendAllText(bhDebug, sb.ToString());
        }

        private Transform Bh(string n) => bhBones.TryGetValue(n, out var b) ? b : null;

        /// Turns a bone so the way it points (from) becomes the way it should (to).
        // Puts a robot bone in its rest pose relative to its parent piece (world rotation only).
        private void RestOn(Transform bone, Transform parent)
        {
            if (bone == null || parent == null) return;
            if (!bhRest.TryGetValue(bone.name, out var rb) || !bhRest.TryGetValue(parent.name, out var rp)) return;
            bone.rotation = parent.rotation * (Quaternion.Inverse(rp) * rb);
        }

        private static void Aim(Transform bone, Vector3 from, Vector3 to)
        {
            if (from.sqrMagnitude < 1e-8f || to.sqrMagnitude < 1e-8f) return;
            bone.rotation = Quaternion.FromToRotation(from, to) * bone.rotation;
        }

        /// Turns the upper and lower arm so the wrist reaches the point (or as close as the arm is long).
        private static void TwoBone(Transform a, Transform b, Transform c, Vector3 target)
        {
            if (a == null || b == null || c == null) return;
            Vector3 pa = a.position, pb = b.position, pc = c.position;
            float lab = (pb - pa).magnitude, lcb = (pc - pb).magnitude;
            if (lab < 1e-4f || lcb < 1e-4f) return;
            float lat = Mathf.Clamp((target - pa).magnitude, 0.05f * (lab + lcb), (lab + lcb) * 0.999f);
            Vector3 ac = (pc - pa).normalized, ab = (pb - pa).normalized, ba = (pa - pb).normalized, bc = (pc - pb).normalized, at = (target - pa).normalized;
            float acab0 = Mathf.Acos(Mathf.Clamp(Vector3.Dot(ac, ab), -1f, 1f));
            float babc0 = Mathf.Acos(Mathf.Clamp(Vector3.Dot(ba, bc), -1f, 1f));
            float acat0 = Mathf.Acos(Mathf.Clamp(Vector3.Dot(ac, at), -1f, 1f));
            float acab1 = Mathf.Acos(Mathf.Clamp((lcb * lcb - lab * lab - lat * lat) / (-2f * lab * lat), -1f, 1f));
            float babc1 = Mathf.Acos(Mathf.Clamp((lat * lat - lab * lab - lcb * lcb) / (-2f * lab * lcb), -1f, 1f));
            Vector3 axis0 = Vector3.Cross(pc - pa, pb - pa);
            if (axis0.sqrMagnitude < 1e-8f) axis0 = Vector3.Cross(pc - pa, Vector3.up);
            if (axis0.sqrMagnitude < 1e-8f) return;
            axis0.Normalize();
            Vector3 axis1 = Vector3.Cross(pc - pa, target - pa);
            if (axis1.sqrMagnitude < 1e-8f) axis1 = acat0 > 1f ? axis0 : Vector3.up; // pointing straight away: turn round in the arm's own plane
            Quaternion r2 = Quaternion.AngleAxis(acat0 * Mathf.Rad2Deg, axis1.normalized);
            Quaternion r0 = Quaternion.AngleAxis((acab1 - acab0) * Mathf.Rad2Deg, axis0);
            Quaternion r1 = Quaternion.AngleAxis((babc1 - babc0) * Mathf.Rad2Deg, axis0);
            Quaternion handWas = c.rotation;
            b.rotation = r1 * b.rotation;
            a.rotation = r2 * r0 * a.rotation;
            c.rotation = handWas;
        }

        private void ReleaseBehemoth()
        {
            if (bhModel != null) bhModel.localScale = bhModelScale;
            ShowMegaton();
            SetRobotVisible(false);
            bhOn = false;
            bhBones.Clear(); bhRest.Clear(); bhOrder.Clear(); bhSrcBones.Clear(); bhSrcRest.Clear(); bhForeScale.Clear();
            bhSrcRoot = null;
        }
    }
}
