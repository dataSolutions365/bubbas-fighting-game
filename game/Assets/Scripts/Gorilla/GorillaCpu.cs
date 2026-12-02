using UnityEngine;

namespace Bubba.Gorilla
{
    /// A simple computer opponent: walks in, swings, sometimes backs off or rolls.
    public class GorillaCpu
    {
        public float thinkEvery = 0.9f;
        private float nextThink;
        private GorillaCommand plan;

        public GorillaCommand Decide(GorillaFighter me)
        {
            var cmd = new GorillaCommand();
            float dist = me.Distance / Mathf.Max(0.01f, me.scale);

            if (Time.time >= nextThink)
            {
                nextThink = Time.time + thinkEvery * Random.Range(0.7f, 1.4f);
                plan = new GorillaCommand();
                float r = Random.value;
                if (dist < 2.2f)
                {
                    if (r < 0.35f) plan.punch = true;
                    else if (r < 0.6f) plan.smash = true;
                    else if (r < 0.72f) plan.stepBack = true;
                    else if (r < 0.8f) plan.roll = true;
                }
                else if (dist < 4f && r < 0.12f && me.LeapReadyIn <= 0f) plan.leap = true;
                else if (dist < 3f && r < 0.08f) plan.jump = true;
                cmd = plan;
                plan = new GorillaCommand();
            }

            if (dist > 1.8f) cmd.move = 1f;
            return cmd;
        }
    }
}
