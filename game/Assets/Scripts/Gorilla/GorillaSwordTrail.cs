using UnityEngine;

namespace Bubba.Gorilla
{
    /// A bright streak that follows the point of the sword while it swings.
    public class GorillaSwordTrail : MonoBehaviour
    {
        private GorillaFighter fighter;
        private TrailRenderer trail;
        private GorillaHeldSword held;

        /// Hangs a trail on the sword's point. tip: the "SwordTip" bone.
        public static void Add(GorillaFighter fighter, Transform tip, float scale, Color? tail = null)
        {
            var go = new GameObject("Sword trail");
            go.transform.SetParent(tip, false);
            var s = go.AddComponent<GorillaSwordTrail>();
            s.fighter = fighter;
            s.trail = go.AddComponent<TrailRenderer>();
            // Thin and quick, like light off a blade (it was a 35 cm ribbon that read as a highlighter stroke).
            s.trail.time = 0.1f;
            s.trail.minVertexDistance = 0.03f;
            s.trail.widthMultiplier = 0.12f * scale;
            s.trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            s.trail.material = new Material(Shader.Find("Sprites/Default"));
            s.trail.startColor = new Color(1f, 0.98f, 0.95f, 0.75f);
            s.trail.endColor = tail ?? new Color(0.9f, 0.1f, 0.1f, 0f);
            if (tail != null) s.trail.startColor = new Color(1f, 0.93f, 0.78f, 0.85f); // white-hot
            s.trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            s.trail.emitting = false;
        }

        private void LateUpdate()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            if (held == null && fighter != null) held = fighter.GetComponentInChildren<GorillaHeldSword>();
            // No streak while the sword is made to stay on his back (the tip bone still swings with his arm).
            bool on = fighter != null && fighter.SwordOut && (held == null || held.force != 0);
            if (on && !trail.emitting) trail.Clear();
            trail.emitting = on;
        }
    }
}
