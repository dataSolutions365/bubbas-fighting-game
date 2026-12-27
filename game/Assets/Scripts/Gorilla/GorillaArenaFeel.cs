using System.Collections;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// The camera side of a hit landing: a shake that kicks the way the hit goes and settles
    /// smoothly (instead of random jitter), a small push-in on heavy hits, sparks where the hit
    /// lands, and slow motion on the knockout blow.
    public partial class GorillaArena
    {
        [Header("Hit feel")]
        [Tooltip("1 = normal camera shake. 0 turns it off.")]
        public float shakeStrength = 1f;
        [Tooltip("How slow the knockout blow plays (0.25 = a quarter of normal speed).")]
        [Range(0.05f, 1f)] public float knockoutSlowMotion = 0.25f;
        [Tooltip("Seconds (real time) the knockout slow motion lasts.")]
        public float knockoutSlowSeconds = 0.9f;

        private Vector3 lastShake;
        private float seenFlashUntil, shakeStart, shakeLen = 0.2f, shakeAmp;
        private Vector3 kickDir;
        private float punchAt = -99f, punchSize;
        private Coroutine slowMo;
        private bool slowMoDone;
        private float normalFixedStep = -1f;

        /// Sparks, a camera kick and, on big hits, a push-in. Called for every hit that lands or is blocked.
        private void HitFeel(GorillaFighter victim, Vector3 at, float dmg, bool blocked)
        {
            var foe = victim.opponent;
            Vector3 dir = foe != null ? victim.transform.position - foe.transform.position : victim.Forward * -1f;
            dir.y = 0f;
            impact.Sparks(at, dir, dmg, blocked);
            kickDir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.zero;
            if (!blocked && (dmg >= 9f || victim.IsKO))
            {
                punchAt = GorillaClock.unscaledTime;
                punchSize = victim.IsKO ? 1.6f : Mathf.Clamp(dmg / 14f, 0.6f, 1.2f);
            }
            if (victim.IsKO && !slowMoDone)
            {
                hitFlashUntil = GorillaClock.time + 0.5f;
                shakeSize = 0.16f;
                // Only the knockout that wins the match gets a finisher (not one that just takes a round).
                var finisher = MatchDecided ? GorillaFinisher.For(foe) : null;
                // Every finisher opens with LIGHTS OUT (the blackout, spotlight and movie bars), the computer's too.
                slowMo = StartCoroutine(finisher != null ? LightsOut(victim, foe, finisher.Value) : KnockoutSlowMotion());
            }
        }

        /// The Fire King's and Ice Queen's knockout finishers: a moment of slow motion on the blow,
        /// then the finisher plays at nearly full speed. The K.O. banner waits for it.
        private IEnumerator FinisherSlowMotion(GorillaFighter victim, GorillaFighter winner, GorillaFinisher.Kind kind)
        {
            slowMoDone = true;
            if (normalFixedStep < 0f) normalFixedStep = Time.fixedDeltaTime;
            SetTimeScale(knockoutSlowMotion);
            var f = GorillaFinisher.Play(victim, winner, kind);
            GorillaFinisherMusic.Track(f);
            yield return GorillaClock.WaitReal(knockoutSlowSeconds * 0.6f);
            for (float t = 0f; t < 0.3f; t += GorillaClock.unscaledDeltaTime)
            {
                SetTimeScale(Mathf.Lerp(knockoutSlowMotion, 0.85f, Mathf.SmoothStep(0f, 1f, t / 0.3f)));
                yield return null;
            }
            // Big moments get a shake: the pit opening, the ice bursting.
            float shakeAt = GorillaFinisher.ShakeAt(kind), waited = 0f;
            bool shook = false;
            while (f != null && !f.Done && waited < GorillaFinisher.Length(kind) * 2f + 3f) // (a long one, Big Daddy or the dragon, ran past a flat 6 s)
            {
                // The safety stop counts the game clock with the slow motion taken out (not the wall clock, which a slow
                // frame stretches): a slow device must not cut a long finisher off.
                waited += GorillaClock.timeScale > 0.01f ? Time.deltaTime / GorillaClock.timeScale : GorillaClock.unscaledDeltaTime;
                if (!shook && GorillaClock.time - (f.StartedAt) > shakeAt)
                {
                    shook = true;
                    if (!GorillaFinisher.OwnImpact(kind)) GorillaFinisherMusic.Impact(); // the LIGHTS OUT music's slam
                    hitFlashUntil = GorillaClock.time + 0.45f;
                    shakeSize = 0.12f;
                }
                yield return null;
            }
            SetTimeScale(1f);
            GorillaFinisherMusic.End();
            slowMo = null;
        }

        /// 0 normally; rises fast to about 1 right after a heavy hit, then eases back.
        private float CameraPunch
        {
            get
            {
                float t = GorillaClock.unscaledTime - punchAt;
                if (t < 0f || t > 1.5f) return 0f;
                return (1f - Mathf.Exp(-22f * t)) * Mathf.Exp(-4.5f * t) * punchSize;
            }
        }

        /// This frame's camera shake: smooth noise on the two screen axes, plus a short kick along
        /// the hit. It is strongest the moment the hit lands and fades out.
        private Vector3 Shake(Vector3 right, Vector3 up)
        {
            if (hitFlashUntil > seenFlashUntil + 0.001f)
            {
                // A new shake was asked for (a hit, a slam, a special): start it from the top.
                float len = Mathf.Max(0.08f, hitFlashUntil - GorillaClock.time);
                bool stronger = shakeSize >= CurrentShake();
                if (stronger || GorillaClock.time > shakeStart + shakeLen)
                {
                    shakeStart = GorillaClock.time; shakeLen = len; shakeAmp = shakeSize;
                }
            }
            seenFlashUntil = hitFlashUntil;
            float k = CurrentShake() / Mathf.Max(0.0001f, shakeAmp);
            if (shakeAmp <= 0f || k <= 0f) return Vector3.zero;
            float amp = shakeAmp * shakeStrength * k;
            float t = GorillaClock.unscaledTime * 24f;
            Vector3 noise = right * (Mathf.PerlinNoise(t, 1.7f) * 2f - 1f) + up * (Mathf.PerlinNoise(4.3f, t) * 2f - 1f) * 0.8f;
            // The kick: the camera jolts the way the hit goes for the first instant, then springs back.
            float since = GorillaClock.time - shakeStart;
            Vector3 kick = Vector3.Project(kickDir, right) * Mathf.Exp(-since * 28f) * 1.4f;
            return (noise + kick) * amp;
        }

        /// How strong the running shake is right now (it fades out over its length).
        private float CurrentShake()
        {
            float k = 1f - (GorillaClock.time - shakeStart) / Mathf.Max(0.01f, shakeLen);
            return k <= 0f ? 0f : shakeAmp * k * k;
        }

        private IEnumerator KnockoutSlowMotion()
        {
            slowMoDone = true;
            if (normalFixedStep < 0f) normalFixedStep = Time.fixedDeltaTime;
            SetTimeScale(knockoutSlowMotion);
            yield return GorillaClock.WaitReal(knockoutSlowSeconds);
            // Ease back to full speed.
            for (float t = 0f; t < 0.35f; t += GorillaClock.unscaledDeltaTime)
            {
                SetTimeScale(Mathf.Lerp(knockoutSlowMotion, 1f, Mathf.SmoothStep(0f, 1f, t / 0.35f)));
                yield return null;
            }
            SetTimeScale(1f);
            slowMo = null;
        }

        private void SetTimeScale(float s)
        {
            GorillaClock.timeScale = s;
            if (normalFixedStep > 0f) Time.fixedDeltaTime = normalFixedStep * s;
        }

        /// Back to normal speed (a new round, the select screen).
        private void EndSlowMotion()
        {
            if (slowMo != null) StopCoroutine(slowMo);
            slowMo = null;
            slowMoDone = false;
            ResetFinishThem();
            SetTimeScale(1f);
        }

        private void OnDisable() => SetTimeScale(1f);
    }
}
