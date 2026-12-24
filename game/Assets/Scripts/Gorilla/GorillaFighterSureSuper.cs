using UnityEngine;

namespace Bubba.Gorilla
{
    /// A super (V, a full meter) can't be blocked, dodged or stopped once it's pressed: whatever the other
    /// fighter was doing stops, they stand frozen while it powers up, and the super pulls them into reach and
    /// always lands. Every other special can still be blocked.
    public partial class GorillaFighter
    {
        /// How long the rush runs before the other fighter is pulled the rest of the way in.
        private const float SuperPullFrom = 0.3f, SuperSnapAt = 0.9f, SuperPullSpeed = 12f;

        /// A super was started on this fighter: drop everything and stand still until it has hold of us.
        private void CaughtBySuper(float freeze)
        {
            if (IsKO) return;
            if (sigActive)
            {
                if (IsWild(activeSig)) EndWild();
                else { sigActive = false; Uncurl(); if (body != null) body.localPosition = Vector3.zero; }
            }
            if (clamping) ReleaseClamp(false);
            IsBlocking = false;
            charging = roarPending = false;
            queuedNext = null; hasLater = false;
            wishUntil = bufferedUntil = 0f;
            specialSafeUntil = 0f;
            if (!IsDown && heldBy == null)
            {
                StopJump();
                if (body != null) body.localPosition = Vector3.zero;
                Current = null;
                PlayIdle();
            }
            Hitstop(freeze);
        }

        /// The rush of a super: run in, and draw the other fighter in too, so it always gets hold of them.
        /// True once it has them.
        private bool SuperReaches(float t)
        {
            opponent.Hitstop(0.12f); // they stay frozen until caught
            opponent.IsBlocking = false;
            Slide(ToOpponent * Mathf.Min(14f * Dt, Mathf.Max(0f, Distance - Gap)));
            if (opponent.Helpless && opponent.heldBy != this) { if (t > 1.6f) Missed(); return false; } // off the edge or on a car
            if (Distance > Gap + 0.35f && t > SuperPullFrom)
                opponent.Slide(-ToOpponent * Mathf.Min(SuperPullSpeed * Dt, Mathf.Max(0f, Distance - Gap)));
            if (Distance > Gap + 0.35f && t > SuperSnapAt)
            {
                var p = ClampToArena(transform.position + ToOpponent * Gap);
                p.y = opponent.transform.position.y;
                opponent.transform.position = p;
            }
            if (Distance > Gap + 0.35f) return false;
            opponent.hitstopUntil = 0f;
            return true;
        }
    }
}
