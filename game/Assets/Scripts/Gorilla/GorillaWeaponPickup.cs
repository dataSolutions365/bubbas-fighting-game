using UnityEngine;

namespace Bubba.Gorilla
{
    /// A hammer knocked out of a gorilla's hand: it flies, spins, lands flat
    /// on the floor, and waits for a gorilla without a weapon to walk over it.
    public class GorillaWeaponPickup : MonoBehaviour
    {
        public float arenaHalfWidth = 7f;
        public bool Landed { get; private set; }

        private Vector3 velocity;
        private float spin;
        private const float Gravity = 14f;
        private const float RestHeight = 0.1f;

        /// awayDir: +1 or -1, the direction it flies along the floor.
        public void Launch(Vector3 from, float awayDir)
        {
            transform.position = from;
            velocity = new Vector3(awayDir * Random.Range(2.5f, 4f), Random.Range(4.5f, 6f), 0f);
            spin = Random.Range(500f, 800f) * -awayDir;
        }

        private void Update()
        {
            if (Landed)
            {
                // Bob gently so it's easy to spot.
                transform.position = new Vector3(transform.position.x, RestHeight + Mathf.Sin(Time.time * 4f) * 0.03f, 0f);
                return;
            }
            velocity.y -= Gravity * Time.deltaTime;
            Vector3 p = transform.position + velocity * Time.deltaTime;
            if (Mathf.Abs(p.x) > arenaHalfWidth)
            {
                p.x = Mathf.Sign(p.x) * arenaHalfWidth;
                velocity.x = -velocity.x * 0.4f; // bounce off the ropes
            }
            transform.position = p;
            transform.Rotate(0f, 0f, spin * Time.deltaTime, Space.World);
            if (p.y <= RestHeight && velocity.y < 0f)
            {
                Landed = true;
                // The handle runs along the model's Y axis; lay it flat on the floor.
                transform.rotation = Quaternion.Euler(0f, Random.Range(-25f, 25f), 90f);
            }
        }
    }
}
