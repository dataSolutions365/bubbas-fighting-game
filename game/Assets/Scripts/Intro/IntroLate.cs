using System;
using UnityEngine;

namespace Bubba.Intro
{
    /// Runs after the fighters' own pose touch-ups (GorillaBody runs at 100), so the intro can bend
    /// bones on top of the animation: the dino's jaw, the sword twirl, the gorilla's chest beat.
    [DefaultExecutionOrder(200)]
    public class IntroLate : MonoBehaviour
    {
        public Action late;
        private void LateUpdate() => late?.Invoke();
    }

    /// One bone the intro bends after the animation. If the animation didn't write the bone this frame
    /// (a freeze frame), it puts back the animated rotation first, so the bend never adds up frame after frame.
    public class BoneFix
    {
        public readonly Transform bone;
        private Quaternion animated, wrote;
        private bool touched;

        public BoneFix(Transform t) { bone = t; }

        /// Call once a frame before bending.
        public void Begin()
        {
            if (bone == null) return;
            if (touched && bone.localRotation == wrote) bone.localRotation = animated;
            animated = bone.localRotation;
            touched = false;
        }

        /// Call after bending (any number of changes to bone.rotation).
        public void End()
        {
            if (bone == null) return;
            wrote = bone.localRotation;
            touched = true;
        }
    }
}
