using System;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// One of Metal Zinc's Frisbee Saws: it leaves his hand, curves out wide (one on each side), cuts
    /// through where they were standing at chest height, and boomerangs back to his hand. It can hit
    /// on the way out and again on the way back. Ducking under it or jumping over it gets out of the way.
    public class GorillaFrisbeeSaw : MonoBehaviour
    {
        private const float Out = 0.5f, Back = 0.55f, Damage = 6f;

        private GorillaFighter thrower;
        private Transform hand, look;
        private Vector3 from, target, bend;
        private float born, size;
        private bool hitOut, hitBack;
        private Action caught;

        public static void Throw(GorillaFighter thrower, Transform hand, Vector3 from, Vector3 target, int side, float size, Action caught)
        {
            var go = new GameObject("Frisbee saw");
            go.transform.position = from;
            var s = go.AddComponent<GorillaFrisbeeSaw>();
            s.thrower = thrower; s.hand = hand; s.from = from; s.target = target; s.size = size; s.caught = caught;
            s.born = GorillaClock.time;
            // Out to the side: on the line fight that's toward or away from the camera, so both are seen.
            Vector3 along = target - from; along.y = 0f;
            Vector3 across = Vector3.Cross(Vector3.up, along.sqrMagnitude > 1e-4f ? along.normalized : Vector3.right);
            s.bend = (across * side * 1.4f + Vector3.up * 0.35f) * Mathf.Max(1f, size);
            s.look = GorillaThrownProp.MakeSaw(go.transform, size);
            var trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.15f;
            trail.widthMultiplier = 0.2f * size;
            trail.material = new Material(Shader.Find("Sprites/Default"));
            trail.startColor = new Color(0.8f, 0.6f, 1f, 0.6f);
            trail.endColor = new Color(1f, 0.6f, 0.2f, 0f);
        }

        private void Update()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            float t = GorillaClock.time - born;
            look.Rotate(0f, 1600f * Time.deltaTime, 0f, Space.Self);
            Vector3 home = hand != null ? hand.position : from;
            bool back = t > Out;
            // Going out it homes in on their chest, wherever they've moved; coming back it starts from there.
            if (!back && thrower != null && thrower.opponent != null && !thrower.opponent.IsKO)
            {
                var o = thrower.opponent;
                float lift = o.body != null ? o.body.localPosition.y : 0f;
                Vector3 chest = o.transform.position + Vector3.up * (lift + o.height * 0.6f);
                target = Vector3.MoveTowards(target, chest, 8f * Time.deltaTime);
            }
            float k = back ? Mathf.Clamp01((t - Out) / Back) : Mathf.Clamp01(t / Out);
            Vector3 a = back ? target : from, b = back ? home : target;
            // A curve: out to one side going, back round the same side coming home.
            Vector3 p = Vector3.Lerp(a, b, back ? k * k : Mathf.Sqrt(k)) + bend * Mathf.Sin(k * Mathf.PI) * (back ? 0.6f : 1f);
            transform.position = p;
            if (UnityEngine.Random.value < 0.4f)
                GorillaSuperFx.Streak(p, p + UnityEngine.Random.insideUnitSphere * 0.25f * size, new Color(1f, 0.75f, 0.3f), 0.025f * size, 0.1f);

            if (thrower != null && thrower.opponent != null && !(back ? hitBack : hitOut))
            {
                var who = thrower.opponent;
                Vector3 root = who.transform.position;
                float lift = who.body != null ? who.body.localPosition.y : 0f;
                float top = root.y + lift + who.height * 0.95f, bottom = root.y + lift + who.height * 0.25f;
                Vector3 gap = p - root; gap.y = 0f;
                if (gap.magnitude < 0.5f * who.scale + 0.2f * size && p.y < top && p.y > bottom && thrower.ThrownPropReached(who, p, true, Damage, big: back))
                {
                    GorillaSuperFx.Flash(p, new Color(1f, 0.8f, 0.4f), 0.6f * size, 0.2f);
                    if (back) hitBack = true; else hitOut = true;
                }
            }
            if (back && k >= 1f)
            {
                GorillaSuperFx.Flash(home, new Color(0.7f, 0.45f, 1f), 0.4f * size, 0.15f);
                caught?.Invoke();
                caught = null;
                Destroy(gameObject);
            }
        }

        private void OnDestroy() => caught?.Invoke();
    }
}
