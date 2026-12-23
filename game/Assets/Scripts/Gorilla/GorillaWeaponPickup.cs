using UnityEngine;

namespace Bubba.Gorilla
{
    /// A hammer knocked out of a gorilla's hand: it flies, spins, lands flat
    /// on the floor, and waits for a gorilla without a weapon to pick it up.
    public class GorillaWeaponPickup : MonoBehaviour
    {
        public float arenaHalfWidth = 6.3f;
        public bool Landed { get; private set; }

        private Vector3 velocity;
        private Vector3 spinAxis = Vector3.forward;
        private float spin;
        private const float Gravity = 14f;
        private const float RestHeight = 0.1f;

        /// away: the flat direction it flies.
        public void Launch(Vector3 from, Vector3 away)
        {
            away.y = 0f;
            if (away.sqrMagnitude < 1e-6f) away = Vector3.right;
            away.Normalize();
            transform.position = from;
            velocity = away * Random.Range(2.5f, 4f) + Vector3.up * Random.Range(4.5f, 6f);
            spinAxis = Vector3.Cross(Vector3.up, away);
            spin = Random.Range(500f, 800f);
        }

        private void Update()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            if (Landed)
            {
                // Bob gently so it's easy to spot.
                var p0 = transform.position;
                transform.position = new Vector3(p0.x, RestHeight + Mathf.Sin(GorillaClock.time * 4f) * 0.03f, p0.z);
                return;
            }
            velocity.y -= Gravity * Time.deltaTime;
            Vector3 p = transform.position + velocity * Time.deltaTime;
            // Bounce off the ropes.
            if (Mathf.Abs(p.x) > arenaHalfWidth) { p.x = Mathf.Sign(p.x) * arenaHalfWidth; velocity.x = -velocity.x * 0.4f; }
            if (Mathf.Abs(p.z) > arenaHalfWidth) { p.z = Mathf.Sign(p.z) * arenaHalfWidth; velocity.z = -velocity.z * 0.4f; }
            transform.position = p;
            transform.Rotate(spinAxis, spin * Time.deltaTime, Space.World);
            if (p.y <= RestHeight && velocity.y < 0f)
            {
                Landed = true;
                // The handle runs along the model's Y axis; lay it flat on the floor.
                transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 90f);
            }
        }
    }
}
