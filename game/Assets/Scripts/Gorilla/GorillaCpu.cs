using UnityEngine;

namespace Bubba.Gorilla
{
    /// The computer opponent. It mixes things up: hammer smashes and two-hit
    /// combos, jump slams, lunges from a distance, backing off, blocking
    /// incoming attacks, specials when its meter is full, and going after a
    /// dropped hammer.
    public class GorillaCpu
    {
        public float thinkEvery = 0.75f;
        [Range(0f, 1f)] public float blockChance = 0.35f;

        private float nextThink;
        private float blockUntil;
        private float retreatUntil;
        private bool comboPending;
        private int lastChoice = -1;

        /// pickupX: where a dropped hammer lies, or null.
        public GorillaCommand Decide(GorillaFighter me, float? pickupX)
        {
            var cmd = GorillaCommand.None;
            var foe = me.opponent;
            float dist = me.Distance / Mathf.Max(0.01f, me.scale);
            float reach = me.moves.swing.range;

            // Finish a combo: keep pressing swing while the smash plays.
            if (comboPending && me.Current == me.moves.swing)
            {
                cmd.swing = true;
                return cmd;
            }
            if (me.Current == null) comboPending = false;

            // Put the guard up against an incoming attack (sometimes).
            if (foe != null && foe.IsAttacking && dist < 2.5f && Time.time >= blockUntil && Random.value < blockChance * Time.deltaTime * 8f)
                blockUntil = Time.time + Random.Range(0.4f, 0.9f);
            if (Time.time < blockUntil)
            {
                cmd.block = true;
                return cmd;
            }

            // No hammer and it's lying on the floor: go get it.
            if (!me.HasWeapon && pickupX.HasValue)
            {
                cmd.move = Mathf.Sign(pickupX.Value - me.transform.position.x) * me.Facing;
                return cmd;
            }

            if (Time.time < retreatUntil)
            {
                cmd.move = -1f;
                return cmd;
            }

            if (Time.time >= nextThink)
            {
                nextThink = Time.time + thinkEvery * Random.Range(0.6f, 1.5f);
                if (me.SpecialReady && dist < 3f)
                {
                    cmd.special = Random.value < 0.5f ? 0 : 1;
                    return cmd;
                }

                int choice = Pick(dist <= reach
                    ? new[] { 0, 0, 1, 1, 2, 4 }   // close: smash, combo, slam, back off
                    : new[] { 3, 5, 5, 5 });       // far: lunge or walk in
                lastChoice = choice;
                switch (choice)
                {
                    case 0: cmd.swing = true; break;
                    case 1: cmd.swing = true; comboPending = true; break;
                    case 2: cmd.slam = true; break;
                    case 3: if (dist < 3.2f && me.LungeReadyIn <= 0f) cmd.lunge = true; break;
                    case 4: retreatUntil = Time.time + Random.Range(0.4f, 0.8f); break;
                }
            }

            // Walk in until just inside swinging range.
            if (dist > reach * 0.8f) cmd.move = 1f;
            return cmd;
        }

        /// Random choice that avoids doing the same thing twice in a row when it can.
        private int Pick(int[] options)
        {
            int c = options[Random.Range(0, options.Length)];
            if (c == lastChoice) c = options[Random.Range(0, options.Length)];
            return c;
        }
    }
}
