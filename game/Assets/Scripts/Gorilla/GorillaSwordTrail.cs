using UnityEngine;

namespace Bubba.Gorilla
{
    /// A bright streak that follows the point of the sword while it swings.
    public class GorillaSwordTrail : MonoBehaviour
    {
        private GorillaFighter fighter;
        private TrailRenderer trail;

        /// Hangs a trail on the sword's point. tip: the "SwordTip" bone.
        public static void Add(GorillaFighter fighter, Transform tip, float scale, Color? tail = null)
        {
            var go = new GameObject("Sword trail");
            go.transform.SetParent(tip, false);
            var s = go.AddComponent<GorillaSwordTrail>();
            s.fighter = fighter;
            s.trail = go.AddComponent<TrailRenderer>();
            s.trail.time = 0.16f;
            s.trail.minVertexDistance = 0.03f;
            s.trail.widthMultiplier = 0.32f * scale;
            s.trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            s.trail.material = new Material(Shader.Find("Sprites/Default"));
            s.trail.startColor = new Color(1f, 0.95f, 0.95f, 0.7f);
            s.trail.endColor = tail ?? new Color(0.9f, 0.1f, 0.1f, 0f);
            if (tail != null) s.trail.startColor = new Color(1f, 0.85f, 0.5f, 0.8f); // white-hot
            s.trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            s.trail.emitting = false;
        }

        private void LateUpdate()
        {
            bool on = fighter != null && fighter.SwordOut;
            if (on && !trail.emitting) trail.Clear();
            trail.emitting = on;
        }
    }
}
