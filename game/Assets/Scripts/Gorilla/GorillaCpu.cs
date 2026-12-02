using UnityEngine;

namespace Bubba.Gorilla
{
    /// A simple computer opponent: walks in close, swings, sometimes slams or lunges.
    public class GorillaCpu
    {
        public float thinkEvery = 0.9f;
        private float nextThink;

        public GorillaCommand Decide(GorillaFighter me)
        {
            var cmd = new GorillaCommand();
            float dist = me.Distance / Mathf.Max(0.01f, me.scale);
            float reach = me.moves.swing.range;

            if (Time.time >= nextThink)
            {
                nextThink = Time.time + thinkEvery * Random.Range(0.7f, 1.4f);
                float r = Random.value;
                if (dist <= reach)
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
