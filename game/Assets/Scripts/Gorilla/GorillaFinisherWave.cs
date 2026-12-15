using UnityEngine;

namespace Bubba.Gorilla
{
    /// Mind Tide with Preston's chrome wave (Resources/Finishers/ChromeWave, made by tools/blender/12_finisher_props.py).
    /// The model is one breaking wave seen side-on: it curls toward its own +Z, its crest runs along X, its base sits
    /// on the floor. Here it is stretched into a long wall that rises up behind the one she's holding in the air,
    /// rolls toward them as its lip curls over, crashes down on them as she slams them into it, then sinks away into
    /// the mat. Polished chrome (smoothness 0.9) with a reflection probe so it mirrors the arena and its lights.
    public partial class GorillaFinisher
    {
        private Transform mtWave;
        private Vector3 mtWaveSize, mtWaveModel = Vector3.one;
        private Light mtWaveLight;

        // When: rising, its lip over them (the slam), gone.
        private const float WaveRise = 0.55f, WaveCrash = 1.75f, WaveGone = 2.75f;

        /// The wave, if the model is there (false: the chrome spray alone, as before).
        private bool MakeWave()
        {
            var prefab = Resources.Load<GameObject>("Finishers/ChromeWave");
            if (prefab == null) return false;
            // Under a pivot of its own, so the model keeps the turn it was imported with and is stretched along the
            // world's axes: X along the crest, Y up, Z from its back to its lip.
            var pivot = new GameObject("Chrome wave");
            made.Add(pivot);
            mtWave = pivot.transform;
            var go = Instantiate(prefab, mtWave, false);
            var mat = FinisherMat("ChromeWave");
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (mat != null) r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.BlendProbesAndSkybox;
            }
            // About eight metres along the crest, five tall, seven from back to lip (for a fighter's size).
            float big = victim != null ? victim.scale : 1f;
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                go.transform.localPosition = -new Vector3(b.center.x, b.min.y, b.center.z);
                mtWaveModel = Vector3.Max(b.size, Vector3.one * 0.01f);
            }
            mtWaveSize = new Vector3(8.5f, 5.2f, 7f) * big;
            PlaceWave(WaveRise);
            // A mirror of the arena for the chrome to reflect, taken once it's standing, and a cold light on its face.
            var probeGo = new GameObject("Chrome wave reflections");
            made.Add(probeGo);
            probeGo.transform.position = spot + Vector3.up * 3f * big;
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.EveryFrame;
            probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.size = new Vector3(40f, 20f, 40f);
            probe.resolution = 128;
            probe.intensity = 1.4f;
            probe.boxProjection = false;
            var lampGo = new GameObject("Chrome wave light");
            made.Add(lampGo);
            mtWaveLight = lampGo.AddComponent<Light>();
            mtWaveLight.type = LightType.Point;
            mtWaveLight.color = new Color(0.8f, 0.95f, 1f);
            mtWaveLight.range = 18f * big;
            mtWaveLight.intensity = 0f;
            return true;
        }

        /// A wide shot from the side: her, them in the air, and the whole wave rising behind them and crashing.
        private void WaveShot(float t)
        {
            if (mtWave == null || winner == null) { HasShot = false; return; }
            float big = victim != null ? victim.scale : 1f;
            SideShot(new Vector3(spot.x, 0f, spot.z) + away * 3f * big, 3.6f * big, 2.2f * big, Ease(WaveRise, WaveCrash, t) * 0.08f);
        }

        /// From the side of the fight the camera is on, wide enough for the winner and everything out to `far`, and
        /// `halfHigh` above and below `high`; `push` brings it that much closer.
        private void SideShot(Vector3 far, float halfHigh, float high, float push)
        {
            var cam = Camera.main;
            float half = cam != null ? Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) : Mathf.Tan(19f * Mathf.Deg2Rad);
            float aspect = cam != null ? Mathf.Max(0.5f, cam.aspect) : 1.78f;
            float big = victim != null ? victim.scale : 1f;
            Vector3 from = new Vector3(winner.transform.position.x, 0f, winner.transform.position.z);
            Vector3 mid = Vector3.Lerp(from, far, 0.5f);
            float width = (far - from).magnitude + 3f * big;
            float dist = Mathf.Max(width * 0.5f / (half * aspect), halfHigh / half);
            ShotPos = mid + CamSide() * dist * (1f - push) + Vector3.up * high;
            ShotLook = mid + Vector3.up * high;
            HasShot = true;
        }

        /// Where the wave is and how tall at time t.
        private void PlaceWave(float t)
        {
            if (mtWave == null) return;
            float big = victim != null ? victim.scale : 1f;
            float rise = Ease(WaveRise, WaveRise + 0.75f, t);
            float sink = Ease(WaveCrash + 0.15f, WaveGone, t);
            // From well behind them, rolling in until its lip is over them at the crash, then on through and down.
            float depth = mtWaveSize.z;
            float back = Mathf.Lerp(depth * 0.5f + 2.5f * big, depth * 0.5f - 2.2f * big, Ease(WaveRise, WaveCrash, t)) - 1.5f * big * sink;
            Vector3 at = new Vector3(spot.x, 0f, spot.z) + away * back;
            at.y = -mtWaveSize.y * 0.9f * sink;
            mtWave.SetPositionAndRotation(at, Quaternion.LookRotation(-away));
            // Rising up out of the floor, a slight swell as it curls over, flattening as it sinks.
            float h = Mathf.Max(0.001f, rise * (1f + 0.08f * Mathf.Sin(Mathf.Clamp01((t - WaveRise) / (WaveCrash - WaveRise)) * Mathf.PI)) * (1f - 0.5f * sink));
            mtWave.localScale = Vector3.Scale(new Vector3(mtWaveSize.x * (1f - 0.15f * sink), mtWaveSize.y * h, mtWaveSize.z), new Vector3(1f / mtWaveModel.x, 1f / mtWaveModel.y, 1f / mtWaveModel.z));
            if (mtWaveLight != null)
            {
                mtWaveLight.transform.position = at - away * (depth * 0.9f) + Vector3.up * 3.5f * big - behind * 2f * big;
                mtWaveLight.intensity = 3.2f * rise * (1f - sink);
            }
        }
    }
}
