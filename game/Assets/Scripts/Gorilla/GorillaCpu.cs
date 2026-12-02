using UnityEngine;

namespace Bubba.Gorilla
{
    /// The computer opponent. It mixes things up: hammer and kick combos,
    /// jump attacks and flip kicks that can carry it over you, lunges,
    /// circling around you, backing off, blocking, specials when its meter is
    /// full, and going after a dropped hammer.
    public class GorillaCpu
    {
        public float thinkEvery = 0.75f;
        [Range(0f, 1f)] public float blockChance = 0.35f;

        private float nextThink;
        private float blockUntil;
        private float retreatUntil;
        private float circleUntil;
        private float circleSign = 1f;
        private bool comboPending;
        private bool comboKick;
        private int lastChoice = -1;

        /// pickup: where a dropped hammer lies, or null.
        public GorillaCommand Decide(GorillaFighter me, Vector3? pickup)
        {
            var cmd = GorillaCommand.None;
            var foe = me.opponent;
            float dist = me.Distance / Mathf.Max(0.01f, me.scale);
            float reach = me.moves.swing.range;
            Vector3 to = me.ToOpponent;
            Vector3 side = Vector3.Cross(Vector3.up, to);

            // Finish a combo: press again once the first hit has landed.
            if (comboPending && me.Current != null && !me.IsAttacking &&
                (me.Current == me.moves.swing || me.Current == me.moves.punch || me.Current == me.moves.kick1 || me.Current == me.moves.kick2))
            {
                if (comboKick) cmd.kick = true; else cmd.swing = true;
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
            if (!me.HasWeapon && pickup.HasValue)
            {
                Vector3 d = pickup.Value - me.transform.position; d.y = 0f;
                if (d.magnitude < 1f * me.scale) cmd.pickUp = true;
                cmd.worldMove = d.normalized;
                return cmd;
            }

            if (Time.time < retreatUntil)
            {
                cmd.worldMove = -to;
                return cmd;
            }
            if (Time.time < circleUntil)
            {
                cmd.worldMove = (side * circleSign + to * (dist > reach ? 0.4f : 0f)).normalized;
                return cmd;
            }

            if (Time.time >= nextThink)
            {
                nextThink = Time.time + thinkEvery * Random.Range(0.6f, 1.5f);
                if (me.SpecialReady && dist < 3f)
                {
                    float roll = Random.value;
                    if (roll < 0.5f && me.signature != GorillaFighter.Signature.None) cmd.signature = true;
                    else cmd.special = roll < 0.75f ? 0 : 1;
                    return cmd;
                }

                int choice = Pick(dist <= reach
                    ? new[] { 0, 1, 1, 6, 7, 7, 8, 2, 4, 9 }   // close: swing, combos, kicks, flip kick, jump attack, back off, circle
                    : new[] { 3, 5, 5, 9, 2 });             // far: lunge, walk in, circle, jump attack
                lastChoice = choice;
                switch (choice)
                {
                    case 0: cmd.swing = true; break;
                    case 1: cmd.swing = true; comboPending = true; comboKick = false; break;
                    case 2: if (dist < 2.5f) cmd.slam = true; break;
                    case 3: if (dist < 3.2f && me.LungeReadyIn <= 0f) cmd.lunge = true; break;
                    case 4: retreatUntil = Time.time + Random.Range(0.4f, 0.8f); break;
                    case 6: cmd.kick = true; break;
                    case 7: cmd.kick = true; comboPending = true; comboKick = true; break;
                    case 8: cmd.flipKick = true; break;
                    case 9: circleUntil = Time.time + Random.Range(0.6f, 1.4f); circleSign = Random.value < 0.5f ? -1f : 1f; break;
                }
            }

            // Walk in until just inside swinging range.
            if (dist > reach * 0.8f && cmd.worldMove == Vector3.zero) cmd.worldMove = to;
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
