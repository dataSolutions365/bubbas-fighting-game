using UnityEngine;

namespace Bubba.Gorilla
{
    /// A snowball, rock or brick: lies on the floor, gets picked up, gets thrown.
    public class GorillaThrowable : MonoBehaviour
    {
        /// Big: carried overhead with both hands, and knocks people down.
        public bool heavy;
        public float restHeight = 0.1f;
        public bool Free => holder == null && !flying;
        private GorillaFighter holder, thrower;
        private bool flying;
        private float releaseAt, damage, life;
        private Vector3 velocity;

        public void Hold(GorillaFighter f) => holder = f;

        public void Throw(GorillaFighter f, float power)
        {
            thrower = f;
            damage = power;
            releaseAt = Time.time + 0.14f; // leaves the hand as the arm comes through
        }

        private void Drop()
        {
            if (heavy && holder.pose != null) holder.pose.grip = 0f;
            holder.held = null;
            holder = null;
            transform.position = new Vector3(transform.position.x, restHeight, transform.position.z);
        }

        private void OnDestroy()
        {
            if (heavy && holder != null && holder.pose != null) holder.pose.grip = 0f;
        }

        private void LateUpdate()
        {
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
                if (thrower == null || Time.time < releaseAt) return;
                if (heavy && holder.pose != null) holder.pose.grip = 0f;
                holder = null;
                flying = true;
                var foe = thrower.opponent;
                var chest = foe != null ? foe.Bone("Spine2") : null;
                Vector3 to = (chest != null ? chest.position : transform.position + thrower.Forward * 5f) - transform.position;
                float time = Mathf.Max(0.12f, to.magnitude / 13f);
                velocity = to / time + Vector3.up * 0.5f * 9.8f * time;
            }
            if (!flying) return;
            if (thrower == null) { Destroy(gameObject); return; }
            velocity.y -= 9.8f * Time.deltaTime;
            transform.position += velocity * Time.deltaTime;
            transform.Rotate(500f * Time.deltaTime, 300f * Time.deltaTime, 0f);
            life += Time.deltaTime;
            var target = thrower.opponent;
            var body = target != null ? target.Bone("Spine1") : null;
            if (body != null && !target.IsKO && !target.IsDown && !target.InSpecial && target.heldBy == null
                && Vector3.Distance(body.position, transform.position) < 0.65f * Mathf.Max(1f, target.scale))
            {
                target.TakeHit(damage, heavy, heavy ? 0.6f : 0.2f, transform.position - velocity.normalized, transform.position.y > body.position.y + 0.25f, damage);
                Destroy(gameObject);
            }
            else if (life > 4f || (transform.position.y < 0.05f && target != null && !target.ledge)) Destroy(gameObject);
        }
    }
}
