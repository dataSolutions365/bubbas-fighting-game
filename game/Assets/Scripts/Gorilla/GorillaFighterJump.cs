using UnityEngine;

namespace Bubba.Gorilla
{
    /// The flat, side-on fight: everyone stays on one line, left and right, and
    /// the way to get behind somebody is to jump over them. They need a moment
    /// to turn around, so there is time for a hit in the back.
    public partial class GorillaFighter
    {
        [Tooltip("Fight on one line, left and right, instead of all over the floor.")]
        public bool flat;
        [Tooltip("Seconds it takes to notice that somebody jumped over you and turn around.")]
        public float turnDelay = 0.3f;
        [Tooltip("Turns the body a little toward the camera while standing, in degrees.")]
        public float showFront = 30f;
        /// The hooded warrior: smoke when he flips away.
        [System.NonSerialized] public bool ninja;
        /// A person, not an animal: never roars (set by the arena).
        [System.NonSerialized] public bool human;
        /// The model inside the body pivot, and how it was turned to begin with.
        [System.NonSerialized] public Quaternion modelTurn = Quaternion.identity;

        private const float JumpSeconds = 0.78f;
        private static readonly GorillaMove HopMove = new GorillaMove("JumpAttack", 1f) { passThrough = true, airFrom = -1f, airTo = 0.97f };
        private bool flipping; // the body turns over in the air, so it may go above the floor freely
        private bool jumping, jumpOver, airStruck, airHeavy, airDone;
        private float jumpPeak, jumpTo, jumpSide, jumpFrom, airAt;
        // A punch or kick in the air turns the jump into a dive at them: from the top of the jump
        // (or straight away if it's already on the way down) it comes down fast, at them, not over them.
        private const float DiveReach = 4.6f;    // how far away (metres, times size) a dive still goes for them
        private const float DiveQuicker = 0.7f;  // the dive takes this much of the time the jump had left
        private bool diving, diveStarted;
        private float diveK = -1f, diveX, diveH;
        private float turnLockUntil, shown;

        public bool IsJumping => jumping;
        /// Still close enough to the floor for a punch or kick to reach.
        private bool LowJump => jumping && body != null && body.localPosition.y < 0.8f;
        /// On the line, so only left and right count. Wild specials still use the whole floor.
        private bool OnLine => flat && !sigActive && (opponent == null || !opponent.sigActive);
        /// Where this fighter thinks the other one is: for a moment after being jumped over, that's wrong.
        private Vector3 FaceDir => flat && GorillaClock.time < turnLockUntil ? (Forward.x < 0f ? Vector3.left : Vector3.right) : ToOpponent;

        /// Nobody has to be hit to turn around: they do it by themselves after a moment,
        /// and sooner when they walk toward the one who jumped over them.
        private void TurnSooner(Vector3 wish)
        {
            if (!flat || GorillaClock.time >= turnLockUntil || opponent == null || opponent.jumping) return;
            if (wish.x * ToOpponent.x > 0.2f && GorillaClock.time > turnLockUntil - turnDelay + 0.12f) turnLockUntil = 0f;
        }

        /// Straight up, or the way you're holding. Toward somebody close, it goes right over them.
        private void StartJump(Vector3 wish)
        {
            if (GorillaClock.time < ReadyAt(HopMove)) return;
            Vector3 face = FaceDir;
            Begin(HopMove);
            if (Current != HopMove) return;
            if (body != null) body.rotation = Quaternion.LookRotation(face);
            readyAt[HopMove] = GorillaClock.time + JumpSeconds + 0.12f;
            jumping = true;
            airStruck = airDone = diving = diveStarted = false;
            diveK = -1f;
            moveDuration = JumpSeconds;
            jumpFrom = transform.position.x;
            float way = Mathf.Abs(wish.x) < 0.3f ? 0f : Mathf.Sign(wish.x);
            jumpSide = way;
            float reachOver = Gap + 2.6f;
            jumpOver = way != 0f && opponent != null && !opponent.IsKO && way * ToOpponent.x > 0f && Distance < reachOver;
            jumpPeak = jumpOver ? Mathf.Max(1.5f, opponent.height * (opponent.IsDown ? 0.6f : 0.97f)) : 1.35f;
            jumpTo = jumpFrom + way * 2.5f;
            if (jumpOver) opponent.turnLockUntil = GorillaClock.time + JumpSeconds + opponent.turnDelay;
            // Light fighters flip: forward over somebody, a backflip away, a twisting flip in place.
            string flip = way == 0f ? "TwistFlip" : jumpOver || way * ToOpponent.x > 0f ? "FlipOver" : "Backflip";
            flipping = !tough && anim.Has(flip);
            if (flipping) anim.Play(flip, false, anim.Length(flip) / JumpSeconds);
            // The ninja leaves a puff of smoke behind when he flips away.
            if (flipping && ninja && flip == "Backflip") GorillaSlash.Puff(transform.position + Vector3.up * height * 0.5f, height * 0.7f);
            else
            {
                anim.Play("JumpAttack", false, anim.Length("JumpAttack") * 0.42f / JumpSeconds, restart: false);
                anim.Skip(0.14f, keepBlend: true);
            }
        }

        private void RunJump(float p, GorillaCommand cmd)
        {
            if (jumpOver)
            {
                // Land just behind them, wherever they have moved to.
                float behind = opponent.transform.position.x + jumpSide * (Gap + 0.3f);
                if (Mathf.Abs(behind) > arenaHalfWidth && p > 0.5f && !opponent.Helpless && !opponent.sigActive)
                {
                    // No room in the corner: they get pushed out of the way.
                    var o = opponent.transform.position;
                    o.x = Mathf.MoveTowards(o.x, jumpSide * (arenaHalfWidth - Gap - 0.1f), 6f * Dt);
                    opponent.transform.position = o;
                }
                jumpTo = behind;
            }
            jumpTo = Mathf.Clamp(jumpTo, -arenaHalfWidth, arenaHalfWidth);
            float k = Mathf.Clamp01(p);

            if (!airStruck && k > 0.08f && k < 0.85f && (cmd.swing || cmd.kick || cmd.heavy || cmd.hammer))
            {
                airStruck = true;
                airHeavy = cmd.heavy || cmd.hammer;
                airAt = k;
                bufferedUntil = 0f;
                bool kick = cmd.kick || (!airHeavy && flipping);
                string clip = kick && anim.Has("FrontKick") ? "FrontKick" : airHeavy && anim.Has("PowerPunch") ? "PowerPunch" : "Cross";
                anim.Play(clip, false, 2.4f);
                anim.Skip(0.12f, keepBlend: true);
                // Close enough to go for them: dive at them instead of sailing on (or over them).
                diving = opponent != null && !opponent.IsKO && Distance < DiveReach * Mathf.Max(1f, scale);
                if (diving)
                {
                    jumpOver = false;
                    opponent.turnLockUntil = Mathf.Min(opponent.turnLockUntil, GorillaClock.time + 0.1f);
                    diveK = Mathf.Max(k, 0.5f); // from the top of the jump, or right now if it's past the top
                }
            }

            var pos = transform.position;
            float lift;
            if (diving && k >= diveK)
            {
                if (!diveStarted) { diveStarted = true; diveX = pos.x; diveH = body != null ? body.localPosition.y : 0f; }
                // Come down at them: land just in front of them, wherever they've got to.
                float side = opponent != null ? Mathf.Sign(pos.x - opponent.transform.position.x) : -jumpSide;
                if (side == 0f) side = -Mathf.Sign(Forward.x);
                float land = opponent != null ? opponent.transform.position.x + side * Gap * 0.9f : jumpTo;
                land = Mathf.Clamp(land, -arenaHalfWidth, arenaHalfWidth);
                float d = Mathf.Clamp01((k - diveK) / Mathf.Max(0.01f, (1f - diveK) * DiveQuicker));
                pos.x = Mathf.Lerp(diveX, land, d);
                lift = diveH * (1f - d * d); // speeds up on the way down
                TurnToward(ToOpponent);
            }
            else
            {
                pos.x = Mathf.Lerp(jumpFrom, jumpTo, k);
                lift = 4f * jumpPeak * k * (1f - k);
                // Turn in the air, so you land facing them.
                if (k > 0.5f || diving) TurnToward(ToOpponent);
            }
            transform.position = pos;
            if (body != null) body.localPosition = Vector3.up * lift;

            if (!airStruck || airDone || k < airAt + 0.08f || opponent == null || opponent.IsKO || opponent.IsDown) return;
            // It lands once the two bodies are side by side, the attacker coming down onto them.
            float high = lift - (opponent.body != null ? opponent.body.localPosition.y : 0f);
            float reach = Gap + (diving ? 0.75f : 0.55f) * Mathf.Max(1f, scale);
            if (Distance > reach || high > opponent.height * (diving ? 0.95f : 0.8f) || (!diving && Vector3.Dot(Forward, ToOpponent) < 0.2f)) return;
            airDone = true;
            bool big = airHeavy || diving || opponent.jumping;
            float hurt = airHeavy ? 12f : diving ? 10f : 8f;
            float dealt = opponent.TakeHit(hurt * Strength * power, big, airHeavy ? 0.35f : 0.1f, transform.position, true, hurt * power);
            if (dealt > 0f && !opponent.lastBlocked) LandedHit();
            GainForHit(opponent, dealt);
            Hitstop(diving ? 0.09f : 0.07f);
            opponent.Hitstop(diving ? 0.09f : 0.07f);
        }

        private void StopJump()
        {
            if (!jumping) return;
            jumping = false;
            diving = diveStarted = false;
            diveK = -1f;
            // If they already got past you, the turn delay starts now.
            if (jumpOver && opponent != null) opponent.turnLockUntil = Mathf.Min(opponent.turnLockUntil, GorillaClock.time + opponent.turnDelay);
            jumpOver = false;
        }

        /// Keeps the fight on its line: drifts back to it after a throw or a special, drops
        /// down if a jump was cut short, and gently pushes apart two fighters in the same spot.
        private void KeepOnLine()
        {
            if (!flat) return;
            if (popSpeed != 0f && body != null)
            {
                // Knocked into the air.
                popSpeed -= 13f * Dt;
                float y = body.localPosition.y + popSpeed * Dt;
                body.localPosition = Vector3.up * Mathf.Max(0f, y);
                if (y <= 0f) popSpeed = 0f;
            }
            else if (!jumping && !sigActive && body != null && body.localPosition.y > 0f)
                body.localPosition = Vector3.up * Mathf.Max(0f, body.localPosition.y - 7f * Dt);
            if (!OnLine) return;
            var p = transform.position;
            p.z = Mathf.MoveTowards(p.z, 0f, (IsDown ? 1.2f : GorillaClock.time < slowLaneUntil ? 0.4f : 3.5f) * Dt);
            if (opponent != null && !jumping && !opponent.jumping && !opponent.Helpless && !opponent.IsGrappling && !IsKO && !opponent.IsKO && !OtherLevel)
            {
                float dx = p.x - opponent.transform.position.x, gap = Gap - 0.02f;
                if (Mathf.Abs(dx) < gap)
                {
                    float side = Mathf.Abs(dx) > 0.02f ? Mathf.Sign(dx) : -Mathf.Sign(Forward.x);
                    p.x += side * Mathf.Min(5f * Dt, gap - Mathf.Abs(dx));
                }
            }
            if (outside && RaisedRing) p = ClampOutside(p); // on the floor beside the raised ring
            else p.x = Mathf.Clamp(p.x, -arenaHalfWidth, arenaHalfWidth);
            transform.position = p;
        }

        /// Walking on the line: you stop against the other fighter instead of sliding around them.
        private void SlideOnLine(Vector3 p)
        {
            if (outside && RaisedRing && !InRingMove)
            {
                p.z = transform.position.z;
                transform.position = ClampOutside(p);
                return;
            }
            bool over = jumping || (opponent != null && opponent.jumping);
            if (opponent != null && !over && !opponent.Helpless && !OtherLevel)
            {
                float was = transform.position.x - opponent.transform.position.x;
                float side = Mathf.Abs(was) > 0.02f ? Mathf.Sign(was) : -Mathf.Sign(Forward.x);
                float now = (p.x - opponent.transform.position.x) * side;
                if (now < Gap) p.x = opponent.transform.position.x + side * Mathf.Max(now, Mathf.Min(Mathf.Abs(was), Gap));
            }
            p.x = Mathf.Clamp(p.x, -arenaHalfWidth, arenaHalfWidth);
            p.y = 0f;
            p.z = transform.position.z;
            transform.position = p;
        }

        /// Standing exactly side-on hides the face, so turn the model a little toward the camera.
        private void ShowFront()
        {
            if (!flat || pose == null || pose.model == null) return;
            bool stand = Current == null && !Helpless && grab == Grab.None && !IsKO && GorillaClock.time >= stunnedUntil;
            shown = Mathf.MoveTowards(shown, stand ? showFront * Mathf.Clamp(Forward.x * 1.5f, -1f, 1f) : 0f, 220f * Dt);
            pose.model.localRotation = Quaternion.Euler(0f, shown, 0f) * modelTurn;
        }
    }
}
