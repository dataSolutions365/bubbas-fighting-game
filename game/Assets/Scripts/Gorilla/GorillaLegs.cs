using UnityEngine;

namespace Bubba.Gorilla
{
    /// Makes a fighter's legs longer by stretching both thighs after the
    /// animation has posed them each frame (the shins and feet follow).
    public class GorillaLegs : MonoBehaviour
    {
        public Transform[] thighs;
        [Tooltip("1 = normal. 1.2 = legs 20% longer.")]
        public float stretch = 1.2f;

        private void LateUpdate()
        {
            if (thighs == null) return;
            foreach (var t in thighs)
            {
                if (t != null) t.localScale = Vector3.one * stretch;
            }
        }
    }
}
