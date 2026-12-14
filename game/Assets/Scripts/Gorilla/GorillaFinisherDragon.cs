using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Dragon Form (Fire King): he bursts into flame and a fire dragon rises out of it, spiralling up to hang
    /// over the ring. It breathes a stream of fire down on the one on the mat until they go up in a pillar of
    /// flame, then dives back into him and he's standing there again. Nothing gory: fire, smoke and light.
    /// The dragon is a model if one is in Resources/Finishers/FireDragon; until then, a serpent of living flame.
    public partial class GorillaFinisher
    {
        private const float DragonRise = 0.3f, DragonUp = 1.2f, DragonBreath = 1.35f, DragonBlast = 2.3f,
                            DragonDive = 2.45f, DragonHome = 2.95f, DragonLength = 3.2f;
        private const int DragonBones = 18;
        private static readonly Color DragonFire = new Color(1f, 0.45f, 0.06f);
        private Vector3 dragonFrom, dragonHead, dragonFace;
        private readonly List<Transform> dragonBody = new List<Transform>();
        private Transform dragonModel, dragonEyes;
        private Vector3 dragonModelBase = Vector3.one;
        private ParticleSystem dragonFlames, victimFlames;
        private Light dragonLamp;
        private float dragonPuff;
        private bool dragonHidKing;

        private void BeginDragon()
        {
            if (winner == null) return;
            winner.FinisherMove(1f, "SwordPowerUp", "Flex", "Taunt");
            winner.Announce("RISE, DRAGON!");
            dragonFrom = new Vector3(winner.transform.position.x, 0f, winner.transform.position.z);
            dragonFace = away;
            GorillaSuperFx.Plume(dragonFrom, 3f * winner.scale, 1.2f * winner.scale, 0.8f);
            var prefab = Resources.Load<GameObject>("Finishers/FireDragon");
            if (prefab != null)
            {
                var go = Instantiate(prefab);
                go.name = "Fire dragon";
                made.Add(go);
                dragonModel = go.transform;
                // About three and a half metres tall, whatever size it was made at.
                var rs = go.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    var b = rs[0].bounds;
                    foreach (var r in rs) { b.Encapsulate(r.bounds); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
                    float k = 3.5f / Mathf.Max(0.1f, b.size.y);
                    dragonModelBase = go.transform.localScale * k;
                }
                go.transform.localScale = Vector3.zero;
            }
            else
            {
                // The stand-in: a serpent of soft flame, hot white-yellow at the head, deep red at the tail.
                for (int i = 0; i < DragonBones; i++)
                {
                    float k = i / (float)(DragonBones - 1);
                    Color c = Color.Lerp(new Color(1f, 0.85f, 0.45f, 0.95f), new Color(0.85f, 0.15f, 0.03f, 0.7f), k);
                    var q = Shape(PrimitiveType.Quad, "Dragon flame", c);
                    q.GetComponent<Renderer>().sharedMaterial.mainTexture = GorillaStage.Soft();
                    q.localScale = Vector3.zero;
                    dragonBody.Add(q);
                }
                dragonEyes = Shape(PrimitiveType.Quad, "Dragon eyes", new Color(1f, 1f, 0.75f, 1f)).transform;
                dragonEyes.GetComponent<Renderer>().sharedMaterial.mainTexture = GorillaStage.Soft();
            }
            // Flames pouring off it the whole time.
            dragonFlames = GorillaStage.Flames(null, dragonFrom, new Vector3(0.6f, 0.4f, 0.6f), 0f, 0.7f);
            made.Add(dragonFlames.gameObject);
            var lightGo = new GameObject("Dragon light");
            made.Add(lightGo);
            dragonLamp = lightGo.AddComponent<Light>();
            dragonLamp.type = LightType.Point;
            dragonLamp.color = DragonFire;
            dragonLamp.range = 10f;
            dragonLamp.intensity = 0f;
        }

        /// The flat direction from the dragon toward the one on the mat.
        private Vector3 ToVictim()
        {
            Vector3 d = new Vector3(spot.x, 0f, spot.z) - new Vector3(dragonHead.x, 0f, dragonHead.z);
            return d.sqrMagnitude > 1e-4f ? d.normalized : dragonFace;
        }

        /// Where the dragon's head is: rising out of him in a spiral, hanging high over him, diving back in.
        private Vector3 DragonHeadAt(float t)
        {
            float big = winner != null ? winner.scale : 1f;
            Vector3 side = Vector3.Cross(Vector3.up, dragonFace);
            Vector3 hover = dragonFrom - dragonFace * 0.6f * big + Vector3.up * 3.6f * big;
            Vector3 low = dragonFrom + Vector3.up * 0.8f * big;
            if (t < DragonUp)
            {
                float k = Mathf.Clamp01((t - DragonRise) / (DragonUp - DragonRise));
                float a = k * 540f * Mathf.Deg2Rad;
                Vector3 circle = (side * Mathf.Cos(a) + dragonFace * Mathf.Sin(a)) * 1.3f * big * Mathf.Sin(k * Mathf.PI);
                return Vector3.Lerp(low, hover, Mathf.SmoothStep(0f, 1f, k)) + circle;
            }
            Vector3 sway = side * Mathf.Sin(t * 2.6f) * 0.5f * big + Vector3.up * Mathf.Sin(t * 5f) * 0.2f * big;
            if (t < DragonDive) return hover + sway;
            float d = Mathf.Clamp01((t - DragonDive) / (DragonHome - DragonDive));
            return Vector3.Lerp(hover + sway, low, d * d);
        }

        /// How big the dragon is: grows out of the flames, shrinks back into him.
        private float DragonSize(float t) =>
            Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - DragonRise) / 0.5f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - DragonDive - 0.25f) / 0.25f)));

        private void PlaceDragon(float t)
        {
            if (winner == null) return;
            float big = winner.scale;
            float size = DragonSize(t);
            dragonHead = DragonHeadAt(t);
            // He's gone into the flames while the dragon is out; back when it dives into him.
            if (!dragonHidKing && t > DragonRise - 0.05f && t < DragonHome)
            {
                dragonHidKing = true;
                foreach (var r in winner.GetComponentsInChildren<Renderer>())
                    if (r.enabled && !made.Contains(r.gameObject)) { r.enabled = false; winnerHidden.Add(r); }
            }
            if (dragonHidKing && t >= DragonHome)
            {
                dragonHidKing = false;
                foreach (var r in winnerHidden) if (r != null) r.enabled = true;
                winnerHidden.Clear();
                GorillaSuperFx.Flash(dragonFrom + Vector3.up * winner.height * 0.5f, DragonFire, 1.8f * big, 0.35f);
            }
            Vector3 face = ToVictim();
            var cam = Camera.main;
            Quaternion billboard = cam != null ? cam.transform.rotation : Quaternion.identity;
            if (dragonModel != null)
            {
                dragonModel.localScale = dragonModelBase * size;
                dragonModel.position = dragonHead - Vector3.up * 2.2f * size * big;
                dragonModel.rotation = Quaternion.LookRotation(face);
            }
            else if (dragonBody.Count > 0)
            {
                // The body trails back from the head: hanging down while it rises, then streaming out behind,
                // with a wave running down it.
                float up = Mathf.Clamp01((t - DragonRise) / (DragonUp - DragonRise));
                Vector3 back = Vector3.Slerp(Vector3.down, (-face + Vector3.down * 0.5f).normalized, up);
                Vector3 side = Vector3.Cross(Vector3.up, face);
                float spacing = 0.28f * big * Mathf.Max(0.2f, size);
                for (int i = 0; i < dragonBody.Count; i++)
                {
                    float k = i / (float)(dragonBody.Count - 1);
                    var q = dragonBody[i];
                    q.position = dragonHead + back * i * spacing
                               + side * Mathf.Sin(t * 7f - i * 0.55f) * 0.35f * big * k
                               + Vector3.up * Mathf.Sin(t * 5f - i * 0.45f) * 0.25f * big * k;
                    q.rotation = billboard;
                    float w = Mathf.Lerp(1.05f, 0.25f, k) * big * size * (1f + 0.08f * Mathf.Sin(t * 20f + i));
                    q.localScale = new Vector3(w, w, 1f);
                }
                if (dragonEyes != null)
                {
                    dragonEyes.position = dragonHead + face * 0.25f * big + Vector3.up * 0.15f * big;
                    dragonEyes.rotation = billboard;
                    dragonEyes.localScale = new Vector3(0.45f, 0.14f, 1f) * big * size;
                }
            }
            if (dragonFlames != null)
            {
                dragonFlames.transform.position = dragonHead;
                var em = dragonFlames.emission; em.rateOverTime = 180f * size;
            }
            if (dragonLamp != null)
            {
                dragonLamp.transform.position = dragonHead;
                dragonLamp.intensity = 5f * size;
            }
        }

        private Vector3 DragonMouth() => dragonHead + ToVictim() * 0.45f * (winner != null ? winner.scale : 1f);

        private void RunDragon(float t)
        {
            if (step == 0 && t > DragonBreath)
            {
                step = 1;
                winner?.Announce("DRAGON'S BREATH!");
                // They catch fire from head to toe.
                victimFlames = GorillaStage.Flames(victim.transform, Vector3.up * 0.3f * victim.height, new Vector3(0.7f, victim.height * 0.4f, 0.7f), 160f, 0.7f * S);
                made.Add(victimFlames.gameObject);
            }
            // A roaring stream of fire from its mouth down onto them.
            if (step == 1 && t < DragonBlast && Time.time > dragonPuff)
            {
                dragonPuff = Time.time + 0.02f;
                Vector3 a = DragonMouth(), b = new Vector3(spot.x, 0.3f * S, spot.z);
                for (int i = 0; i < 3; i++)
                {
                    float k = Random.value;
                    Vector3 p = Vector3.Lerp(a, b, k) + Random.insideUnitSphere * 0.15f * (0.3f + k);
                    Color c = Color.Lerp(new Color(1f, 0.92f, 0.6f, 0.85f), new Color(1f, 0.35f, 0.05f, 0.75f), k);
                    GorillaSuperFx.Puff(p, c, Mathf.Lerp(0.25f, 0.8f, k) * S, 0.25f);
                }
                GorillaSuperFx.Flash(a, new Color(1f, 0.8f, 0.4f), 0.5f * S, 0.12f);
                if (Random.value < 0.25f) GorillaSuperFx.Patch(b, new Color(1f, 0.45f, 0.08f, 0.6f), 1.2f * S, 0.6f);
            }
            if (step == 1 && t > DragonBlast)
            {
                step = 2;
                Vector3 at = new Vector3(spot.x, 0f, spot.z);
                Hide();
                if (victimFlames != null) victimFlames.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                GorillaSuperFx.Plume(at, 4.5f * S, 1.6f * S, 1f);
                GorillaSuperFx.Flash(at + Vector3.up * 0.8f, new Color(1f, 0.6f, 0.2f), 3f * S, 0.4f);
                GorillaSuperFx.Ring(at + Vector3.up * 0.05f, DragonFire, 2f * S, 0.6f);
                Dent(at, 1.4f * S);
                Burst(at + Vector3.up * 0.5f, 50, new Color(0.3f, 0.27f, 0.25f), new Color(0.1f, 0.09f, 0.08f), 2f, 0.8f, -0.2f, false, 1.4f); // smoke
                Burst(at + Vector3.up * 0.3f, 50, new Color(1f, 0.9f, 0.5f), new Color(1f, 0.4f, 0.1f), 7f, 0.07f, 0.8f, true, 0.8f); // embers
                winner?.Announce("BURNED OUT!");
            }
        }

        /// A wide shot from the side: the dragon high over him, and them on the mat.
        private void DragonShot(float t)
        {
            if (winner == null || t > DragonHome + 0.1f) { HasShot = false; return; }
            Vector3 side = Vector3.Cross(Vector3.up, away);
            if (Vector3.Dot(side, -behind) < 0f) side = -side;
            var cam = Camera.main;
            float narrow = cam != null ? Mathf.Clamp(1.6f / Mathf.Max(0.1f, cam.aspect), 1f, 1.8f) : 1f;
            float big = winner.scale;
            Vector3 floor = new Vector3(spot.x, 0f, spot.z);
            Vector3 mid = Vector3.Lerp(dragonFrom, floor, 0.5f);
            float tall = Mathf.Lerp(1.2f, 2f, DragonSize(t));
            ShotPos = mid + side * 8.5f * narrow * big + Vector3.up * 1.6f;
            ShotLook = mid + Vector3.up * tall * big;
            HasShot = true;
        }
    }
}
