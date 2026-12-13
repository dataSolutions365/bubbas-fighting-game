using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Speed lines and ghostly afterimages behind a fighter that moves very fast.
    public class GorillaSpeedTrail : MonoBehaviour
    {
        private class Ghost { public GameObject go; public Mesh mesh; public Material mat; public float born; }

        public SkinnedMeshRenderer skin;
        public Color color = new Color(0.25f, 1f, 0.45f);
        public float fromSpeed = 4.5f;
        private readonly List<TrailRenderer> lines = new List<TrailRenderer>();
        private readonly List<Ghost> ghosts = new List<Ghost>();
        private Vector3 last;
        private float nextGhost;

        public void Init(float height)
        {
            last = transform.position;
            var shader = Shader.Find("Sprites/Default");
            for (int i = 0; i < 5; i++)
            {
                var go = new GameObject("Speed line");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, height * (0.15f + i * 0.18f), 0f);
                var t = go.AddComponent<TrailRenderer>();
                t.time = 0.22f; t.startWidth = 0.09f; t.endWidth = 0f; t.minVertexDistance = 0.1f;
                t.material = new Material(shader);
                var c = i % 2 == 0 ? color : Color.white;
                t.startColor = new Color(c.r, c.g, c.b, 0.6f); t.endColor = new Color(c.r, c.g, c.b, 0f);
                t.emitting = false;
                lines.Add(t);
            }
        }

        private GorillaFighter me;

        private void LateUpdate()
        {
            float step = Vector3.Distance(transform.position, last), speed = step / Mathf.Max(0.0001f, Time.deltaTime);
            last = transform.position;
            bool jump = step > 8f; // moved to another scene: don't draw a line across the world
            if (me == null) me = GetComponent<GorillaFighter>();
            bool fast = speed > (me != null && me.IsSpeedy ? 1.2f : fromSpeed) && !jump && (me == null || (me.heldBy == null && !me.IsDown && !me.IsGrappling)); // nor riding or wrestling someone // its own speed, not being thrown
            foreach (var l in lines)
            {
                if (jump) l.Clear();
                l.emitting = fast;
            }
            if (fast && skin != null && Time.time >= nextGhost)
            {
                nextGhost = Time.time + 0.035f;
                var m = new Mesh();
                skin.BakeMesh(m, true);
                var go = new GameObject("Afterimage");
                go.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
                go.transform.localScale = skin.transform.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var mat = new Material(Shader.Find("Sprites/Default"));
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                ghosts.Add(new Ghost { go = go, mesh = m, mat = mat, born = Time.time });
            }
            for (int i = ghosts.Count - 1; i >= 0; i--)
            {
                float age = (Time.time - ghosts[i].born) / 0.26f;
                if (age >= 1f || i < ghosts.Count - 9) Drop(i);
                else ghosts[i].mat.color = new Color(color.r, color.g, color.b, 0.1f * (1f - age));
            }
        }

        private void Drop(int i)
        {
            Destroy(ghosts[i].go);
            Destroy(ghosts[i].mesh);
            Destroy(ghosts[i].mat);
            ghosts.RemoveAt(i);
        }

        // Put away with its fighter (back to the menus): the afterimages go too, so none hang in the air.
        private void OnDisable() => OnDestroy();

        private void OnDestroy()
        {
            for (int i = ghosts.Count - 1; i >= 0; i--) Drop(i);
        }
    }
}
