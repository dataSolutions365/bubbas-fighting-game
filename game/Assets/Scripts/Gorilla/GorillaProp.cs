using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// A car or dumpster at the edge of the street. Fighters get smashed into
    /// it (or onto it). It dents, and a car's alarm goes off.
    public class GorillaProp : MonoBehaviour
    {
        public bool car;
        /// Closes off an end of the street (left or right), rather than standing along the side.
        public bool atEnd;
        /// Half the size of its footprint.
        public Vector2 half;
        public float top;
        /// The part that gets crushed (roof or lid).
        public Transform soft;
        public readonly List<Renderer> lights = new List<Renderer>();
        private float alarmUntil;
        private AudioSource horn;
        private int dents;
        private bool shown = true;

        /// Would a fighter pushed to this point run into it?
        public bool Touches(Vector3 p, float radius)
        {
            Vector3 d = p - transform.position;
            return Mathf.Abs(d.x) < half.x + radius && Mathf.Abs(d.z) < half.y + radius;
        }

        /// Is it in the way when looking from one point to the other?
        public bool Blocks(Vector3 from, Vector3 to)
        {
            for (float k = 0f; k < 0.9f; k += 0.03f)
            {
                Vector3 p = Vector3.Lerp(from, to, k);
                if (p.y < top + 0.1f && Touches(p, 0f) && !Touches(to, 0.1f)) return true;
            }
            return false;
        }

        public void Show(bool on)
        {
            if (shown == on) return;
            shown = on;
            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = on;
        }

        public void Smash(Vector3 push)
        {
            dents++;
            push.y = 0f;
            if (soft != null && dents <= 3)
            {
                var s = soft.localScale;
                soft.localScale = new Vector3(s.x * 1.03f, s.y * 0.78f, s.z * 1.02f);
                soft.localPosition += Vector3.down * s.y * 0.11f;
                soft.Rotate(Random.Range(-4f, 4f), 0f, Random.Range(-5f, 5f));
                if (car) top -= s.y * 0.2f;
            }
            if (push.sqrMagnitude > 0.01f && dents <= 3) transform.position += push.normalized * 0.06f;
            if (!car) return;
            alarmUntil = GorillaClock.time + 4f;
            if (horn == null)
            {
                horn = gameObject.AddComponent<AudioSource>();
                horn.clip = GorillaImpact.Horn();
                horn.loop = true;
                horn.volume = 0.12f;
            }
            horn.Play();
        }

        private void Update()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            bool alarm = GorillaClock.time < alarmUntil;
            if (!alarm && horn != null && horn.isPlaying) horn.Stop();
            bool on = alarm && Mathf.Repeat(GorillaClock.time * 2.5f, 1f) < 0.5f;
            foreach (var l in lights)
            {
                if (l != null && l.material.HasProperty("_EmissionColor")) l.material.SetColor("_EmissionColor", on ? new Color(2f, 1.1f, 0.2f) : new Color(0.05f, 0.04f, 0.03f));
            }
        }
    }
}
