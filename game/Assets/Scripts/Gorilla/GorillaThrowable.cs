using UnityEngine;

namespace Bubba.Gorilla
{
    /// A snowball, rock or brick: lies on the floor, gets picked up, gets thrown.
    public class GorillaThrowable : MonoBehaviour
    {
        /// Big: carried overhead with both hands, and knocks people down.
        public bool heavy;
        public float restHeight = 0.1f;
        /// Height of its middle when it lies on its side (a can that has been thrown). 0 = same as standing.
        public float lieHeight;
        public bool Free => holder == null && !flying;
        private GorillaFighter holder, thrower;
        private bool flying, spent, resting;
        private float releaseAt, damage, life, restedAt;
        private Vector3 velocity, spinAxis;
        private float spin;

        public void Hold(GorillaFighter f) => holder = f;

        public void Throw(GorillaFighter f, float power)
        {
            thrower = f;
            damage = power;
            releaseAt = GorillaClock.time + 0.14f; // leaves the hand as the arm comes through
        }

        private void Drop()
        {
            if (heavy && holder.pose != null) holder.pose.grip = 0f;
            holder.held = null;
            holder = null;
            transform.position = new Vector3(transform.position.x, restHeight, transform.position.z);
        }

        /// Comes to rest on the street: a can on its side, a brick flat.
        private void Settle(float ground)
        {
            resting = true;
            restedAt = GorillaClock.time;
            Vector3 along = new Vector3(velocity.x, 0f, velocity.z);
            if (along.sqrMagnitude < 0.01f) along = Vector3.right;
            Vector3 pos = transform.position + along.normalized * 0.15f;
            transform.position = new Vector3(pos.x, ground, pos.z);
            if (lieHeight > 0f) transform.rotation = Quaternion.LookRotation(Vector3.up, Vector3.Cross(Vector3.up, along).normalized);
            else transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        }

        private void OnDestroy()
        {
            if (heavy && holder != null && holder.pose != null) holder.pose.grip = 0f;
        }

        private void LateUpdate()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            if (holder != null)
            {
                var hand = holder.Bone("RightHand");
                if (heavy && thrower == null && holder.Current != null)
                {
                    Drop(); // got hit, or used both hands for something else
                    return;
                }
                if (heavy)
                {
                    transform.position = holder.transform.position + holder.Forward * 0.22f * holder.scale + Vector3.up * (holder.height + 0.3f);
                    transform.rotation = Quaternion.LookRotation(holder.Forward);
                    if (holder.pose != null) { holder.pose.grip = 1f; holder.pose.gripAt = transform.position + Vector3.down * 0.22f; }
                }
                else if (hand != null) transform.position = hand.position + holder.Forward * 0.08f * holder.scale;
                if (thrower == null && holder.IsKO)
                {
                    Drop();
                    return;
                }
                if (thrower == null || GorillaClock.time < releaseAt) return;
                if (heavy && holder.pose != null) holder.pose.grip = 0f;
                holder = null;
                flying = true;
                var foe = thrower.opponent;
                var chest = foe != null ? foe.Bone("Spine2") : null;
                Vector3 to = (chest != null ? chest.position : transform.position + thrower.Forward * 5f) - transform.position;
                float time = Mathf.Max(0.12f, to.magnitude / 13f);
                velocity = to / time + Vector3.up * 0.5f * 9.8f * time;
                // Turns end over end, the way a thrown can or brick really does.
                spinAxis = Vector3.Cross(Vector3.up, velocity).normalized;
                if (spinAxis.sqrMagnitude < 0.5f) spinAxis = Vector3.right;
                spin = heavy ? 420f : 600f;
            }
            if (!flying) return;
            if (thrower == null) { Destroy(gameObject); return; }
            life += Time.deltaTime;
            if (resting)
            {
                // Lies there a while, then sinks out of sight.
                if (GorillaClock.time > restedAt + 5f) transform.position += Vector3.down * 0.25f * Time.deltaTime;
                if (GorillaClock.time > restedAt + 7f) Destroy(gameObject);
                return;
            }
            velocity.y -= 9.8f * Time.deltaTime;
            transform.position += velocity * Time.deltaTime;
            transform.Rotate(spinAxis, spin * Time.deltaTime, Space.World);
            var target = thrower.opponent;
            var body = target != null ? target.Bone("Spine1") : null;
            if (!spent && body != null && !target.IsKO && !target.IsDown && !target.InSpecial && target.heldBy == null
                && Vector3.Distance(body.position, transform.position) < 0.65f * Mathf.Max(1f, target.scale))
            {
                target.TakeHit(damage, heavy, heavy ? 0.6f : 0.2f, transform.position - velocity.normalized, transform.position.y > body.position.y + 0.25f, damage);
                // Bounces off them and clatters to the ground, instead of vanishing in mid-air.
                spent = true;
                velocity = new Vector3(-velocity.x * 0.25f, 2.2f, -velocity.z * 0.25f);
                spin *= -0.6f;
            }
            float ground = lieHeight > 0f ? lieHeight : restHeight;
            if (target != null && target.ledge) ground = -100f; // off the cliff: let it fall
            if (transform.position.y < ground && velocity.y < 0f)
            {
                if (velocity.y > -1.6f) Settle(ground);
                else
                {
                    // Bounce: lose most of the speed and spin each time it hits the ground.
                    transform.position = new Vector3(transform.position.x, ground, transform.position.z);
                    velocity = new Vector3(velocity.x * 0.45f, -velocity.y * 0.3f, velocity.z * 0.45f);
                    spin *= 0.5f;
                    spent = true;
                }
            }
            if (life > 6f || transform.position.y < -20f) Destroy(gameObject);
        }
    }
}
