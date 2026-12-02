using UnityEngine;

namespace Bubba.Gorilla
{
    /// A simple computer opponent: walks in close, swings, blocks some
    /// attacks, uses its special when the meter is full, and goes after a
    /// dropped hammer.
    public class GorillaCpu
    {
        public float thinkEvery = 0.9f;
        [Range(0f, 1f)] public float blockChance = 0.35f;

        private float nextThink;
        private float blockUntil;

        /// pickupX: where a dropped hammer lies, or null.
        public GorillaCommand Decide(GorillaFighter me, float? pickupX)
        {
            var cmd = GorillaCommand.None;
            var foe = me.opponent;
            float dist = me.Distance / Mathf.Max(0.01f, me.scale);
            float reach = me.moves.swing.range;

            // React to an incoming attack by putting the guard up (sometimes).
            if (foe != null && foe.IsAttacking && dist < 2.5f && Time.time >= blockUntil && Random.value < blockChance * Time.deltaTime * 8f)
                blockUntil = Time.time + 0.7f;
            if (Time.time < blockUntil)
            {
                cmd.block = true;
                return cmd;
            }

            // No hammer and it's lying on the floor: go get it.
            if (!me.HasWeapon && pickupX.HasValue)
            {
                float dir = Mathf.Sign(pickupX.Value - me.transform.position.x);
                cmd.move = dir * me.Facing;
                return cmd;
            }

            if (Time.time >= nextThink)
            {
                nextThink = Time.time + thinkEvery * Random.Range(0.7f, 1.4f);
                float r = Random.value;
                if (me.SpecialReady && dist < 3f) cmd.special = Random.value < 0.5f ? 0 : 1;
                else if (dist <= reach)
                {
                    if (r < 0.55f) cmd.swing = true;
                    else if (r < 0.7f) cmd.slam = true;
                }
                else if (dist < 3f && r < 0.15f && me.LungeReadyIn <= 0f) cmd.lunge = true;
            }

            // Walk in until just inside swinging range.
            if (dist > reach * 0.8f) cmd.move = 1f;
            return cmd;
        }
    }
}
