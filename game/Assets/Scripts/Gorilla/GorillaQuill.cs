using UnityEngine;

namespace Bubba.Gorilla
{
    /// One spike flying off the hedgehog in a Quill Burst.
    public class GorillaQuill : MonoBehaviour
    {
        private const float Life = 0.45f;
        private Vector3 velocity;
        private float born;

        public static void Burst(Vector3 from, float size)
        {
            for (int i = 0; i < 44; i++)
            {
                var dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.7f;
                dir.z *= 0.6f;
                dir.Normalize();
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "Quill";
                Destroy(go.GetComponent<Collider>());
                go.transform.SetPositionAndRotation(from + dir * 0.3f * size, Quaternion.LookRotation(dir));
                go.transform.localScale = new Vector3(0.035f, 0.035f, 0.42f) * size;
                go.GetComponent<Renderer>().material.color = i % 3 == 0 ? new Color(0.9f, 0.85f, 0.7f) : new Color(0.2f, 0.75f, 0.3f);
                var q = go.AddComponent<GorillaQuill>();
                q.velocity = dir * Random.Range(7f, 10f) * size;
                q.born = GorillaClock.time;
            }
        }

        private void Update()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            velocity.y -= 9f * Time.deltaTime;
            transform.position += velocity * Time.deltaTime;
            transform.rotation = Quaternion.LookRotation(velocity);
            if (GorillaClock.time > born + Life) Destroy(gameObject);
        }

        private void OnDestroy() => Destroy(GetComponent<Renderer>().material);
    }
}
