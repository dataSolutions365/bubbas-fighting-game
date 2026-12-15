using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Dragon Form with Preston's fire dragon model (Resources/Finishers/FireDragon, made by
    /// tools/blender/10_fire_dragon.py): its bones are moved here every frame. It rises out of the flames nose-up
    /// with its wings folded, opens them and hangs over the ring with big slow wingbeats, its tail swinging in an S,
    /// curls its neck down at them and breathes fire with its jaw wide open, then folds its wings and dives back in.
    public partial class GorillaFinisher
    {
        private readonly Dictionary<string, Transform> dragonBones = new Dictionary<string, Transform>();
        private readonly Dictionary<Transform, Quaternion> dragonRest = new Dictionary<Transform, Quaternion>();
        private Transform dragonHeadBone, dragonJawBone;
        private Quaternion dragonFix = Quaternion.identity;
        private Vector3 dragonHeadDir, dragonJawDir, dragonMouth;
        private float dragonUnit = 1f, dragonRestScale = 1f;
        private Light dragonRim;

        // In the model's own metres (tools/blender/10_fire_dragon.py): hips to head, the head and jaw bones.
        private const float DragonHipsToHead = 0.6703f, DragonHeadLen = 0.247f, DragonJawLen = 0.137f;

        private static readonly string[] DragonOrder =
        {
            "Hips", "Spine1", "Spine2", "Neck1", "Neck2", "Neck3", "Head", "Jaw",
            "Tail1", "Tail2", "Tail3", "Tail4", "Tail5", "Tail6",
            "WingLShoulder", "WingLArm", "WingLForearm", "WingLFinger1a", "WingLFinger1b", "WingLFinger2a", "WingLFinger2b", "WingLFinger3",
            "WingRShoulder", "WingRArm", "WingRForearm", "WingRFinger1a", "WingRFinger1b", "WingRFinger2a", "WingRFinger2b", "WingRFinger3",
            "ArmL", "HandL", "ArmR", "HandR", "LegL", "FootL", "LegR", "FootR",
        };

        /// Finds its bones and learns which way it faces, at rest (just made: no rotation, its own size).
        private void RigDragon(Transform root)
        {
            dragonBones.Clear(); dragonRest.Clear();
            foreach (var tr in root.GetComponentsInChildren<Transform>())
                if (System.Array.IndexOf(DragonOrder, tr.name) >= 0 && !dragonBones.ContainsKey(tr.name)) { dragonBones[tr.name] = tr; dragonRest[tr] = tr.localRotation; }
            dragonBones.TryGetValue("Head", out dragonHeadBone);
            dragonBones.TryGetValue("Jaw", out dragonJawBone);
            if (!dragonBones.TryGetValue("Hips", out var hips) || dragonHeadBone == null) { dragonHeadBone = null; return; }
            Vector3 fwd = dragonHeadBone.position - hips.position;
            dragonUnit = fwd.magnitude / DragonHipsToHead;
            fwd.y = 0f; fwd.Normalize();
            dragonFix = Quaternion.Inverse(Quaternion.LookRotation(fwd, Vector3.up)) * root.rotation;
            dragonRestScale = Mathf.Max(1e-5f, root.localScale.x);
            // The head and jaw, as made (mouth wide open): from the picture of the model, in its own up/forward.
            dragonHeadDir = Quaternion.Inverse(dragonHeadBone.rotation) * (fwd * 0.24f - Vector3.up * 0.06f).normalized;
            if (dragonJawBone != null) dragonJawDir = Quaternion.Inverse(dragonJawBone.rotation) * (fwd * 0.095f - Vector3.up * 0.10f).normalized;
            var rim = new GameObject("Dragon rim light");
            made.Add(rim);
            dragonRim = rim.AddComponent<Light>();
            dragonRim.type = LightType.Point;
            dragonRim.color = new Color(1f, 0.55f, 0.2f);
            dragonRim.range = 12f;
            dragonRim.intensity = 0f;
        }

        private Transform DB(string n) => dragonBones.TryGetValue(n, out var t) ? t : null;

        private static void Turn(Transform b, Quaternion q) { if (b != null) b.rotation = q * b.rotation; }

        /// Turns a bone so its direction `from` swings toward `to` by `deg` degrees (about their common axis).
        private static void Swing(Transform b, Vector3 from, Vector3 to, float deg)
        {
            if (b == null || Mathf.Abs(deg) < 0.01f) return;
            Vector3 axis = Vector3.Cross(from, to);
            if (axis.sqrMagnitude < 1e-8f) return;
            b.rotation = Quaternion.AngleAxis(deg, axis.normalized) * b.rotation;
        }

        private void PoseDragon(float t, Vector3 face)
        {
            if (dragonModel == null || dragonHeadBone == null) return;
            float big = winner != null ? winner.scale : 1f;
            // Its attitude: nose up as it climbs out of the flames, a little nose-up while it hovers, nose down to dive.
            float climb = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - DragonRise) / (DragonUp - DragonRise)));
            float dive = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - DragonDive) / 0.2f));
            float pitch = Mathf.Lerp(Mathf.Lerp(14f + 4f * Mathf.Sin(t * 2.6f), 55f, climb), -45f, dive);
            Vector3 side = Vector3.Cross(face, Vector3.up).normalized;
            Quaternion attitude = Quaternion.AngleAxis(pitch, side);
            dragonModel.rotation = attitude * Quaternion.LookRotation(face) * dragonFix;
            Vector3 F = attitude * face, U = attitude * Vector3.up;
            foreach (var kv in dragonRest) kv.Key.localRotation = kv.Value;

            // The wings: folded back along its body while it climbs and dives, open in between, beating big and
            // slow (the model has them raised: that's the top of the beat).
            float fold = Mathf.Max(1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - (DragonUp - 0.45f)) / 0.4f)), dive);
            float w = 2f * Mathf.PI * 1.5f * (t - DragonRise);
            float down = (0.5f - 0.5f * Mathf.Cos(w)) * 50f * (1f - fold);
            float lag = Mathf.Sin(w - 0.9f) * 22f * (1f - fold);
            foreach (string s in new[] { "L", "R" })
            {
                var sh = DB("Wing" + s + "Shoulder"); var arm = DB("Wing" + s + "Arm"); var fore = DB("Wing" + s + "Forearm");
                var f1 = DB("Wing" + s + "Finger1a");
                if (sh == null || arm == null || f1 == null) continue;
                Vector3 outDir = Vector3.ProjectOnPlane(f1.position - sh.position, F).normalized;
                Swing(arm, outDir, -U, down);
                Swing(arm, outDir, -F, 75f * fold);
                Swing(arm, outDir, -U, 20f * fold);
                Vector3 out2 = fore != null ? (f1.position - fore.position).normalized : outDir;
                Swing(fore, out2, -U, lag);
                Swing(fore, out2, -F, 55f * fold);
                foreach (var fn in new[] { "Finger1a", "Finger2a", "Finger3" })
                {
                    var fb = DB("Wing" + s + fn);
                    if (fb != null) Swing(fb, out2, -F, 35f * fold);
                }
            }
            // The tail: a slow S running down it, hanging a little.
            for (int i = 0; i < 6; i++)
            {
                var tb = DB("Tail" + (i + 1));
                if (tb == null) continue;
                Turn(tb, Quaternion.AngleAxis((8f + 2.5f * i) * Mathf.Sin(t * 3f - i * 0.8f), U));
                Swing(tb, -F, -U, 4f + 3f * climb);
            }
            // Its legs hang back under it.
            foreach (var n in new[] { "ArmL", "ArmR", "LegL", "LegR" }) Swing(DB(n), -U, -F, 35f);
            foreach (var n in new[] { "HandL", "HandR", "FootL", "FootR" }) Swing(DB(n), -U, -F, 30f);

            // Where it ends up: its head where the finisher wants it.
            dragonModel.position += dragonHead - dragonHeadBone.position;

            // Its neck curls down to look at them, all the way while it breathes.
            float breathe = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - (DragonBreath - 0.35f)) / 0.35f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - DragonBlast) / 0.2f)));
            float look = Mathf.Max(breathe, 0.35f * (1f - climb) * (1f - dive));
            float sNow = dragonModel.localScale.x / dragonRestScale * dragonUnit;
            Vector3 headDir = dragonHeadBone.rotation * dragonHeadDir;
            Vector3 aim = new Vector3(spot.x, 0.6f * S, spot.z) - dragonHeadBone.position;
            if (look > 0.01f && aim.sqrMagnitude > 1e-4f)
            {
                float ang = Mathf.Min(Vector3.Angle(headDir, aim), 75f) * look;
                Vector3 axis = Vector3.Cross(headDir, aim);
                if (axis.sqrMagnitude > 1e-8f)
                {
                    axis.Normalize();
                    // Shared down the neck, so it curves rather than snapping at the head.
                    Turn(DB("Neck1"), Quaternion.AngleAxis(ang * 0.3f, axis));
                    Turn(DB("Neck2"), Quaternion.AngleAxis(ang * 0.25f, axis));
                    Turn(DB("Neck3"), Quaternion.AngleAxis(ang * 0.2f, axis));
                    Turn(dragonHeadBone, Quaternion.AngleAxis(ang * 0.25f, axis));
                }
                dragonModel.position += dragonHead - dragonHeadBone.position;
            }
            // The jaw: the model's mouth is wide open; it's shut most of the way, half open as it roars out of the
            // flames, and wide while it breathes fire.
            float open = Mathf.Max(0.25f + 0.1f * Mathf.Sin(t * 7f), 0.7f * climb * Mathf.Clamp01((t - DragonRise) / 0.2f));
            open = Mathf.Lerp(open, 1f + 0.06f * Mathf.Sin(t * 40f), breathe);
            headDir = dragonHeadBone.rotation * dragonHeadDir;
            if (dragonJawBone != null)
            {
                Vector3 jd = dragonJawBone.rotation * dragonJawDir;
                Swing(dragonJawBone, jd, headDir, (1f - open) * 26f);
                jd = dragonJawBone.rotation * dragonJawDir;
                Vector3 upperTip = dragonHeadBone.position + headDir * DragonHeadLen * sNow;
                Vector3 lowerTip = dragonJawBone.position + jd * DragonJawLen * sNow;
                dragonMouth = Vector3.Lerp(upperTip, lowerTip, 0.5f) + headDir * 0.05f * sNow;
            }
            else dragonMouth = dragonHeadBone.position + headDir * DragonHeadLen * sNow;

            // Light: a warm lamp in front of its face (on it and on them), and a rim light behind and above so its
            // outline shows against the dark.
            float size = DragonSize(t);
            if (dragonLamp != null)
            {
                dragonLamp.transform.position = dragonMouth + face * 1.2f * big + Vector3.up * 0.8f * big;
                dragonLamp.intensity = (2f + 1.5f * breathe) * size;
            }
            if (dragonRim != null)
            {
                dragonRim.transform.position = dragonHead - face * 3.5f * big + Vector3.up * 2.5f * big;
                dragonRim.intensity = 5f * size;
            }
        }
    }
}
