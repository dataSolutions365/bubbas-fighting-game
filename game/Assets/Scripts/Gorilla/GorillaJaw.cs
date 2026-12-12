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
        /// 0 to 1 from outside (the intro); below 0 = let the fighter's moves decide.
        [HideInInspector] public float Override = -1f;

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

        private float Want()
        {
            if (Override >= 0f) return Override;
            var anim = fighter.anim;
            if (anim == null) return 0f;
            string clip = anim.CurrentClip;
            float p = anim.Progress;
            if (clip != null && clip.EndsWith("RoarMutant"))
                return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.24f, p)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 0.96f, p)));
            if (fighter.InSuper && clip != null && clip.EndsWith("Flex"))
                return 0.8f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.25f, p)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 1f, p)));
            return 0f;
        }

        private void LateUpdate()
        {
            if (jaw == null || fighter == null) return;
            float want = Want();
            // Snaps open fast, closes a little slower.
            open = Mathf.MoveTowards(open, want, (want > open ? 7f : 4f) * Time.deltaTime);
            jaw.localRotation = rest; // no clip writes this bone, so start from the shut mouth every frame
            if (open < 0.001f) return;
            float flutter = open > 0.6f ? 1f + 0.05f * Mathf.Sin(Time.time * 2f * Mathf.PI * 7f) : 1f; // the roar shakes it
            // About the jaw's own left-right axis (its local X), so it opens the same way whatever the head is doing.
            jaw.localRotation = rest * Quaternion.AngleAxis(openSign * wide * open * flutter, Vector3.right);
        }
    }
}
