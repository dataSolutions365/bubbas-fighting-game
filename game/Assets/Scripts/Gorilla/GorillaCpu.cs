using UnityEngine;

namespace Bubba.Gorilla
{
    /// The computer opponent. It mixes things up: hammer and kick combos,
    /// jump attacks and flip kicks that can carry it over you, lunges,
    /// circling around you, backing off, blocking, specials when its meter is
    /// full, and going after a dropped hammer.
    public class GorillaCpu
    {
        /// Editor recordings only: when set, this decides instead (a scripted fighter).
        public System.Func<GorillaFighter, GorillaCommand> script;

        public float thinkEvery = 0.95f;
        [Range(0f, 1f)] public float blockChance = 0.25f;
        [Tooltip("Seconds it pauses after its own attack before it picks the next thing to do (a real fighter breathes).")]
        public float breatherMin = 0.3f, breatherMax = 0.75f;
        [Tooltip("Chance that it hops right over you instead of stepping back (on the flat line).")]
        [Range(0f, 1f)] public float hopOverChance = 0.1f;

        private float holdUntil;
        private GorillaMove breathedFor;

        private float nextThink;
        private float blockUntil;
        private float retreatUntil;
        private float circleUntil;
        private float circleSign = 1f;
        private bool comboPending;
        private bool sawSpecial;
        private bool sawJump;
        private int airPlan;
        private float airAt;
        private bool comboKick;
        private GorillaMove pressedFor;
        private int ending;
        private int lastChoice = -1;
        private bool wasHeld;
        private float mash;
        private bool sawDown, chaseDown;
        private float lastHealth = -1f, hurtAt = -99f, counterReadyAt;

        /// pickup: where a dropped hammer lies, or null.
        public GorillaCommand Decide(GorillaFighter me, Vector3? pickup)
        {
            if (script != null) return script(me);
            var cmd = GorillaCommand.None;
            var foe = me.opponent;
            float dist = me.Distance / Mathf.Max(0.01f, me.scale);
            float reach = 1.9f;
            Vector3 to = me.ToOpponent;
            // Somebody is flying at it: sometimes hop back out of the way.
            if (me.flat && foe != null && foe.IsJumping && !sawJump)
            {
                sawJump = true;
                if (Random.value < 0.15f && dist < 2.4f) { cmd.slam = true; cmd.worldMove = -to; return cmd; }
            }
            if (foe == null || !foe.IsJumping) sawJump = false;
            // In the air: hit on the way down.
            if (me.IsJumping)
            {
                if (airPlan > 0 && Time.time > airAt) { cmd.kick = airPlan == 1; cmd.heavy = airPlan == 2; airPlan = 0; }
                return cmd;
            }
            Vector3 side = Vector3.Cross(Vector3.up, to);

            // Grabbed: fight to get out, some times harder than others.
            if (me.CanEscape)
            {
                if (!wasHeld) { wasHeld = true; mash = Random.value < 0.25f ? 10f : 2f; }
                cmd.swing = Random.value < mash * Time.deltaTime;
                return cmd;
            }
            wasHeld = false;
            // Got hold of them: pick a throw.
            if (me.IsHolding)
            {
                float r = Random.value;
                if (r < 0.3f) cmd.grab = true;
                else if (r < 0.55f) { cmd.grab = true; cmd.worldMove = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward; }
                else if (r < 0.8f) cmd.swing = true;
                else cmd.heavy = true;
                return cmd;
            }
            // Knocked them down: often go in and keep hitting them on the floor.
            bool down = foe != null && foe.LyingOpen;
            if (down && !sawDown) chaseDown = Random.value < 0.6f;
            sawDown = down;
            if (down && chaseDown && me.Current == null)
            {
                if (me.CanHitDowned) { cmd.swing = Random.value < 6f * Time.deltaTime; return cmd; }
                if (dist < 4f) { cmd.worldMove = to; return cmd; }
            }

            // A fighter hiding behind its guard can be grabbed.
            if (foe != null && foe.IsBlocking && me.Current == null && dist < 1.7f && Random.value < 1.2f * Time.deltaTime)
            {
                cmd.grab = true;
                return cmd;
            }

            // Finish a combo: press again once the first hit has landed.
            if (comboPending && me.Current != null && !me.IsAttacking && me.Current.damage > 0f)
            {
                var m = me.Current;
                if (m != pressedFor)
                {
                    pressedFor = m;
                    // Mix up how the combo ends: another punch, a power punch or uppercut, or a kick.
                    float r = Random.value;
                    ending = comboKick ? 2 : m == me.moves.jab ? (r < 0.7f ? 0 : 1) : r < 0.35f ? 0 : r < 0.75f ? 1 : 2;
                }
                cmd.swing = ending == 0; cmd.heavy = ending == 1; cmd.kick = ending == 2;
                return cmd;
            }
            if (me.Current == null) { comboPending = false; pressedFor = null; }

            // Being hit: fight back the moment it can move again, instead of waiting for its next think.
            // Without this a fighter that kept getting punched just flinched, stepped in and got punched again
            // (Preston, Dec 23: the computer Megaton walked up and never did anything while he kept hitting him).
            // Bosses (tough) mostly punch straight back: their attacks power through light hits. Others put the
            // guard up about half the time.
            if (lastHealth >= 0f && me.Health < lastHealth - 0.01f) hurtAt = Time.time;
            lastHealth = me.Health;
            if (Time.time - hurtAt < 1.2f && me.Current == null && !me.IsBlocking && Time.time >= counterReadyAt && foe != null && !foe.IsDown && dist <= reach)
            {
                counterReadyAt = Time.time + 0.35f;
                if (!me.tough && !me.GuardBroken && Random.value < 0.45f) { blockUntil = Time.time + Random.Range(0.35f, 0.7f); cmd.block = true; return cmd; }
                float r = Random.value;
                if (foe.IsBlocking && r < 0.5f) cmd.grab = true;
                else if (r < 0.4f) { cmd.swing = true; comboPending = true; comboKick = false; }
                else if (r < 0.7f) cmd.heavy = true;
                else if (r < 0.85f) { cmd.kick = true; comboPending = true; comboKick = true; }
                else cmd.grab = true;
                blockUntil = 0f;
                nextThink = Mathf.Max(nextThink, Time.time + 0.4f);
                return cmd;
            }

            // Put the guard up against an incoming attack (sometimes).
            // It sees specials coming about half the time.
            if (foe != null && foe.InSpecial != sawSpecial)
            {
                sawSpecial = foe.InSpecial;
                if (sawSpecial && !me.GuardBroken && Random.value < 0.5f) blockUntil = Time.time + 2.2f;
                else if (!sawSpecial) blockUntil = Mathf.Min(blockUntil, Time.time + 0.1f);
            }
            if (foe != null && foe.IsAttacking && dist < 2.5f && Time.time >= blockUntil && Random.value < blockChance * Time.deltaTime * 5f)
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
                if (me.flat) d.z = 0f;
                cmd.worldMove = d.normalized;
                return cmd;
            }

            if (Time.time < retreatUntil)
            {
                cmd.worldMove = -to;
                return cmd;
            }
            // After each of its attacks it takes a breath before choosing again, so fights have rhythm.
            if (me.Current != null && me.Current.damage > 0f && me.Current != breathedFor)
            {
                breathedFor = me.Current;
                nextThink = Mathf.Max(nextThink, Time.time + Random.Range(breatherMin, breatherMax));
            }
            if (me.Current == null) breathedFor = null;
            // Sizing them up: stand its ground in its guard for a moment.
            if (Time.time < holdUntil) return cmd;
            if (Time.time < circleUntil)
            {
                cmd.worldMove = (side * circleSign + to * (dist > reach ? 0.4f : 0f)).normalized;
                return cmd;
            }

            if (Time.time >= nextThink)
            {
                nextThink = Time.time + thinkEvery * Random.Range(0.6f, 1.5f);
                if ((me.Bars >= GorillaFighter.MaxBars || (me.SpecialReady && Random.value < 0.12f)) && dist < 3f && (foe == null || (!foe.InSpecial && !foe.IsDizzy && !foe.IsDown)))
                {
                    float roll = Random.value;
                    // Bigger specials when there's more meter: a full meter usually goes on the super.
                    if (me.SuperReady && roll < 0.65f) cmd.super = true;
                    else if (me.Bars >= 2 && roll < 0.8f && me.ultimate != GorillaFighter.Signature.None) cmd.ultimate = true;
                    else if (me.signature != GorillaFighter.Signature.None && roll < 0.55f) cmd.signature = true;
                    else
                    {
                        int pick = Random.value < 0.5f ? 0 : 1;
                        if (pick < me.specials.Length && me.specials[pick] != null && me.CanAfford(GorillaFighter.BarsFor(me.specials[pick]))) cmd.special = pick;
                        else cmd.signature = true;
                    }
                    return cmd;
                }

                int choice = Pick(dist <= reach
                    ? new[] { 0, 1, 1, 1, 1, 10, 11, 12, 6, 7, 7, 8, 4, 9, 13, 13, 13, 14 }   // close: jab, punch combos, power, body, hammer, kicks, flip kick, back off, circle, lock up (often), size them up
                    : new[] { 3, 5, 5, 5, 9, 2 });             // far: lunge, walk in, circle, jump attack
                lastChoice = choice;
                switch (choice)
                {
                    case 0: cmd.swing = true; break;
                    case 1: cmd.swing = true; comboPending = true; comboKick = false; break;
                    case 2:
                        if (me.flat)
                        {
                            // A jump attack from out of reach lands in front of them; from close it would sail right over.
                            float clear = me.Distance - me.Radius - (foe != null ? foe.Radius : 0f);
                            if (clear < 2.7f || clear > 4.2f) break;
                            cmd.slam = true;
                            Hop(ref cmd, to);
                        }
                        else if (dist <= 2.5f) cmd.slam = true;
                        break;
                    case 14: holdUntil = Time.time + Random.Range(0.3f, 0.7f); break;
                    case 3: if (dist < 3.2f && me.LungeReadyIn <= 0f) cmd.lunge = true; break;
                    case 10: cmd.heavy = true; break;
                    case 13: cmd.grab = true; break;
                    case 11: cmd.swing = cmd.low = true; comboPending = true; comboKick = false; break;
                    case 12: if (me.HasWeapon) cmd.hammer = true; else cmd.heavy = true; break;
                    case 4: retreatUntil = Time.time + Random.Range(0.4f, 0.8f); break;
                    case 6: cmd.kick = true; break;
                    case 7: cmd.kick = true; cmd.low = Random.value < 0.5f; comboPending = true; comboKick = true; break;
                    case 8: cmd.flipKick = true; break;
                    case 9 when me.flat:
                        // No circling on a line: hop over them now and then, or step back.
                        if (Random.value < hopOverChance && dist < 2.6f) { cmd.slam = true; Hop(ref cmd, to); }
                        else retreatUntil = Time.time + Random.Range(0.25f, 0.6f);
                        break;
                    case 9: circleUntil = Time.time + Random.Range(0.6f, 1.4f); circleSign = Random.value < 0.5f ? -1f : 1f; break;
                }
            }

            // Walk in until they're right up in each other's face (about an arm's length between the bodies),
            // not standing off at the edge of swinging range.
            float closeIn = foe != null ? (me.Radius + foe.Radius) / Mathf.Max(0.01f, me.scale) + 0.4f : reach * 0.8f;
            if (dist > Mathf.Min(reach * 0.8f, closeIn) && cmd.worldMove == Vector3.zero) cmd.worldMove = to;
            return cmd;
        }

        private void Hop(ref GorillaCommand cmd, Vector3 to)
        {
            cmd.worldMove = to;
            airPlan = Random.Range(0, 3);
            airAt = Time.time + Random.Range(0.4f, 0.55f);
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
