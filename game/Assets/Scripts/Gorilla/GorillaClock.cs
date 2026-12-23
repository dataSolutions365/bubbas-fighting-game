using System.Collections;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// The fight's clock. Fight scripts read time here, not from UnityEngine.Time.
    ///
    /// Playing the computer, every value is just Unity's own.
    ///
    /// In an online fight both devices must count time the very same way, or a stun that ends on
    /// one screen a frame before the other sends the two fights different ways. So online the clock
    /// counts ticks from a start both devices agreed on: every frame that plays is one tick, and a
    /// frame spent waiting for the other player's buttons is "frozen" (no time passes at all).
    public static class GorillaClock
    {
        private static float offset, unscaledOffset;
        private static double onlineTime, onlineUnscaled;
        private static float tick;
        private static float scale = 1f;
        private static int onlineFrame;
        private static bool nextFrozen;

        /// An online fight is running.
        public static bool Online { get; private set; }
        /// Online only: this frame is a wait, not a tick. Nothing in the fight may move.
        public static bool Frozen { get; private set; }

        /// Use instead of Time.time.
        public static float time => Online ? (float)onlineTime : Time.time + offset;
        /// Use instead of Time.unscaledTime.
        public static float unscaledTime => Online ? (float)onlineUnscaled : Time.unscaledTime + unscaledOffset;
        /// Use instead of Time.unscaledDeltaTime.
        public static float unscaledDeltaTime => Online ? (Frozen ? 0f : tick) : Time.unscaledDeltaTime;
        /// Use instead of Time.frameCount for "every third frame" effects: online it counts ticks.
        public static int frame => Online ? onlineFrame : Time.frameCount;

        /// Use instead of Time.timeScale (slow motion). Online, a frozen frame overrides it until the fight moves again.
        public static float timeScale
        {
            get => Online ? scale : Time.timeScale;
            set
            {
                scale = value;
                Time.timeScale = Online && nextFrozen ? 0f : value;
            }
        }

        /// Use instead of `new WaitForSecondsRealtime(seconds)`: yield return GorillaClock.WaitReal(seconds).
        /// Online it counts ticks, so both devices wait exactly as long.
        public static IEnumerator WaitReal(float seconds)
        {
            if (!Online)
            {
                yield return new WaitForSecondsRealtime(seconds);
                yield break;
            }
            for (float t = 0f; t < seconds; t += unscaledDeltaTime) yield return null;
        }

        /// The online fight starts: the clock jumps to `baseSeconds` (the same on both devices, and
        /// later than either one's own clock) and stands still until the first tick is played.
        public static void BeginOnline(int baseSeconds, float tickSeconds)
        {
            Online = true;
            Frozen = true;
            nextFrozen = true;
            tick = tickSeconds;
            onlineTime = onlineUnscaled = baseSeconds;
            onlineFrame = 0;
            scale = 1f;
            Time.captureDeltaTime = tickSeconds;
            Time.timeScale = 0f;
        }

        /// Once at the very start of every frame of an online fight (before any fight script runs):
        /// does this frame play a tick? Must be what PlanNext was told last frame, because Unity
        /// has already moved (or not moved) its own clock for this frame by then.
        public static void StepOnline(bool thisFramePlays)
        {
            if (!Online) return;
            Frozen = !thisFramePlays;
            if (!thisFramePlays) return;
            onlineTime += Time.deltaTime; // one tick, times the slow motion
            onlineUnscaled += tick;
            onlineFrame++;
        }

        /// Later in the same frame: will the next frame play a tick? If not, time stands still for it.
        public static void PlanNext(bool nextFramePlays)
        {
            if (!Online) return;
            nextFrozen = !nextFramePlays;
            Time.timeScale = nextFrozen ? 0f : scale;
        }

        /// Back to Unity's clock, carrying on from where the fight's clock got to (never backwards).
        public static void EndOnline()
        {
            if (!Online) return;
            Online = false;
            Frozen = false;
            nextFrozen = false;
            offset = Mathf.Max(offset, (float)onlineTime - Time.time);
            unscaledOffset = Mathf.Max(unscaledOffset, (float)onlineUnscaled - Time.unscaledTime);
            Time.captureDeltaTime = 0f;
            scale = 1f;
            Time.timeScale = 1f;
        }
    }
}
