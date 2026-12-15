using UnityEngine;

namespace Bubba.Gorilla
{
    /// Royal Decree with Preston's golden crest (Resources/Finishers/RoyalCrest, made by
    /// tools/blender/12_finisher_props.py, standing up with its face toward +Z). It comes up out of a pool of light
    /// and lies big and glowing on the mat under them, crown away from the camera; a beam of golden light (not fire)
    /// comes down on them, motes of light drifting up it; the camera pushes in slowly.
    public partial class GorillaFinisher
    {
        private Transform rdCrest;
        private Material rdCrestMat;
        private Transform[] rdBeam;
        private Transform rdPool;
        private Vector3 rdCamFrom, rdCamLook;
        private bool rdCamSet;
        private float rdMote;

        // When: the crest comes up, the beam comes down, the beam goes.
        private const float RDCrest = 0.2f, RDBeam = 0.45f, RDFade = 2.2f;

        /// The crest lying on the floor under them (false: no model).
        private bool MakeCrest()
        {
            var prefab = Resources.Load<GameObject>("Finishers/RoyalCrest");
            if (prefab == null) return false;
            var pivot = new GameObject("Royal crest");
            made.Add(pivot);
            rdCrest = pivot.transform;
            // Laid flat: its face (+Z) turned up, so its crown points along the pivot's -Z.
            var tilt = new GameObject("Laid flat").transform;
            tilt.SetParent(rdCrest, false);
            tilt.localRotation = Quaternion.FromToRotation(Vector3.forward, Vector3.up);
            var go = Instantiate(prefab, tilt, false);
            var src = FinisherMat("RoyalCrest");
            rdCrestMat = src != null ? new Material(src) : null;
            if (rdCrestMat != null) mats.Add(rdCrestMat);
            var rs = go.GetComponentsInChildren<Renderer>();
            foreach (var r in rs)
            {
                if (rdCrestMat != null) r.sharedMaterial = rdCrestMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // Centred on the pivot, its back on the floor, three metres across (for a fighter's size).
            if (rs.Length > 0)
            {
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                tilt.localPosition = -new Vector3(b.center.x, b.min.y, b.center.z);
                float across = Mathf.Max(0.05f, Mathf.Max(b.size.x, b.size.z));
                tilt.localScale = Vector3.one * (3.2f * S / across);
                tilt.localPosition *= 3.2f * S / across;
            }
            // A pool of gold light it rises out of.
            rdPool = SoftDisc("Royal light pool", new Color(RoyalGold.r, RoyalGold.g, RoyalGold.b, 0.8f));
            rdPool.position = new Vector3(spot.x, 0.012f, spot.z);
            return true;
        }

        /// The beam: a bright core inside a wide soft glow, reaching up out of the picture.
        private void MakeBeam()
        {
            rdBeam = new Transform[2];
            rdBeam[0] = Shape(PrimitiveType.Cylinder, "Royal beam glow", new Color(1f, 0.82f, 0.35f, 0.22f));
            rdBeam[1] = Shape(PrimitiveType.Cylinder, "Royal beam core", new Color(1f, 0.95f, 0.75f, 0.5f));
        }

        private void PlaceDecree(float t)
        {
            float big = S;
            float on = Ease(RDBeam, RDBeam + 0.25f, t) * (1f - Ease(RDFade, RDFade + 0.5f, t));
            if (rdBeam != null)
            {
                float flicker = 1f + 0.06f * Mathf.Sin(t * 31f) + 0.04f * Mathf.Sin(t * 17f);
                for (int i = 0; i < rdBeam.Length; i++)
                {
                    if (rdBeam[i] == null) continue;
                    float w = (i == 0 ? 2.1f : 0.9f) * big * on * flicker;
                    rdBeam[i].localScale = new Vector3(w, 9f * big, w);
                    rdBeam[i].position = new Vector3(spot.x, 9f * big, spot.z);
                    var r = rdBeam[i].GetComponent<Renderer>();
                    if (r != null)
                    {
                        var c = r.sharedMaterial.color;
                        c.a = (i == 0 ? 0.12f : 0.38f) * Mathf.Clamp01(on * 1.4f);
                        r.sharedMaterial.color = c;
                    }
                }
                // Motes of light drifting up the beam.
                if (on > 0.3f && t > rdMote)
                {
                    rdMote = t + 0.08f;
                    Vector3 at = new Vector3(spot.x, 0f, spot.z) + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(0f, 0.8f) * big + Vector3.up * Random.Range(0.2f, 3.5f) * big;
                    Burst(at, 5, Color.white, RoyalGold, 0.6f, 0.07f, -0.6f, true, 1.1f);
                }
            }
            if (rdCrest != null)
            {
                // Up out of the light, growing and turning, settling flat on the mat; glowing, pulsing with the beam.
                float k = Ease(RDCrest, RDCrest + 0.6f, t);
                rdCrest.position = new Vector3(spot.x, Mathf.Lerp(-0.25f * big, 0.02f * big, k), spot.z);
                rdCrest.rotation = Quaternion.LookRotation(-behind) * Quaternion.Euler(0f, 160f * (1f - k) * (1f - k), 0f);
                rdCrest.localScale = Vector3.one * Mathf.Lerp(0.3f, 1f, k);
                if (rdCrestMat != null)
                {
                    float glow = 0.12f + 0.38f * k * (0.8f + 0.2f * Mathf.Sin(t * 6f)) * (0.5f + 0.5f * on) * (1f - 0.6f * Ease(RDFade + 0.2f, RDFade + 0.7f, t));
                    rdCrestMat.SetColor("_EmissionColor", RoyalGold * glow);
                }
                if (rdPool != null)
                {
                    float p = Ease(RDCrest - 0.1f, RDCrest + 0.3f, t) * (1f - 0.6f * k) * (1f - Ease(RDFade, RDFade + 0.5f, t)) + 0.35f * on;
                    rdPool.localScale = Vector3.one * 4.2f * big * Mathf.Max(0.02f, p);
                }
            }
        }

        /// The camera where it was, pushing slowly in toward them in the light.
        private void DecreeShot(float t)
        {
            var cam = Camera.main;
            if (cam == null || victim == null) { HasShot = false; return; }
            if (!rdCamSet)
            {
                rdCamSet = true;
                rdCamFrom = cam.transform.position;
                rdCamLook = new Vector3(spot.x, 1.7f * S, spot.z);
            }
            float push = Ease(0.15f, 2.7f, t) * 0.3f;
            ShotLook = rdCamLook;
            ShotPos = Vector3.Lerp(rdCamFrom, rdCamLook, push) + Vector3.up * 0.4f * S * push;
            HasShot = true;
        }
    }
}
