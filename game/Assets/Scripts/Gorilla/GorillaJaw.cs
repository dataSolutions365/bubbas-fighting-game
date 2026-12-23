using UnityEngine;

namespace Bubba.Gorilla
{
    /// Opens the armored gorilla's mouth when he roars. His model has a Jaw bone (tools/blender/8_gorilla_jaw.py)
    /// that no clip moves, so the mouth is opened here: wide on the roar (his Roar special and his super's
    /// power-up), and whenever the intro asks (Override).
    /// Runs after the hit recoil and the strike lean, which turn the head the jaw hangs from.
    [DefaultExecutionOrder(200)]
    public class GorillaJaw : MonoBehaviour
    {
        /// Degrees the chin drops with the mouth wide open.
        public float wide = 36f;
        /// Which way round the local X axis opens the mouth (set from test pictures).
        public float openSign = 1f;
        /// The victory roar: seconds to open, to hold wide (the length of his roar), to close.
        public const float RoarIn = 0.15f, RoarHold = 1.1f, RoarOut = 0.25f;
        /// 0 to 1 from outside (the intro); below 0 = let the fighter's moves decide.
        [HideInInspector] public float Override = -1f;
        /// Follow Override at once rather than easing toward it (a fast laugh, which the easing would smother).
        [HideInInspector] public bool Snap;

        private GorillaFighter fighter;
        private Transform jaw;
        private Quaternion rest;
        private float open;
        /// How far open the mouth is now (0 shut, 1 wide).
        public float Open => open;
        public Transform JawBone => jaw;

        public static GorillaJaw Add(GorillaFighter f)
        {
            var bone = f.Bone("Jaw");
            if (bone == null) return null;
            var j = f.gameObject.AddComponent<GorillaJaw>();
            j.fighter = f;
            j.jaw = bone;
            j.rest = bone.localRotation;
            return j;
        }

        private float victoryAt = -1f;

        private float Want()
        {
            if (Override >= 0f) return Override;
            var anim = fighter.anim;
            if (anim == null) return 0f;
            string clip = anim.CurrentClip;
            float p = anim.Progress;
            // His victory roar (after Canopy Crash lands, and after a knockout): the mouth eases open, stays wide
            // for the whole roar and then eases shut, on the clock rather than the clip (which plays fast and is
            // cut off when the fight goes on). Preston: "his jaw looks off when he roars and quickly goes back".
            bool victory = clip != null && clip.EndsWith("Victory") && (fighter.InSuper || (fighter.opponent != null && fighter.opponent.IsKO));
            if (!victory) victoryAt = -1f;
            else
            {
                if (victoryAt < 0f) victoryAt = GorillaClock.time;
                float v = GorillaClock.time - victoryAt;
                return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v / RoarIn)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((v - RoarIn - RoarHold) / RoarOut)));
            }
            if (clip != null && clip.EndsWith("RoarMutant"))
                return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.24f, p)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 0.96f, p)));
            if (fighter.InSuper && clip != null && clip.EndsWith("Flex"))
                return 0.8f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.25f, p)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 1f, p)));
            return 0f;
        }

        private void LateUpdate()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            if (jaw == null || fighter == null) return;
            float want = Want();
            // Opens fast, closes a little slower (the victory roar's own ease is gentler than both).
            open = Snap && Override >= 0f ? want : Mathf.MoveTowards(open, want, (want > open ? 8f : 4.5f) * Time.deltaTime);
            jaw.localRotation = rest; // no clip writes this bone, so start from the shut mouth every frame
            if (open < 0.001f) return;
            float flutter = open > 0.6f ? 1f + 0.05f * Mathf.Sin(GorillaClock.time * 2f * Mathf.PI * 7f) : 1f; // the roar shakes it
            // About the jaw's own left-right axis (its local X), so it opens the same way whatever the head is doing.
            jaw.localRotation = rest * Quaternion.AngleAxis(openSign * wide * open * flutter, Vector3.right);
        }
    }
}
