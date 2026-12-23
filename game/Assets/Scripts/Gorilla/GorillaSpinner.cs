using UnityEngine;

namespace Bubba.Gorilla
{
    /// Spins an object around the up axis (the dizzy stars).
    public class GorillaSpinner : MonoBehaviour
    {
        public float speed = 360f;

        private void Update() { if (GorillaClock.Frozen) return; transform.Rotate(0f, speed * Time.deltaTime, 0f, Space.Self); }
    }
}
