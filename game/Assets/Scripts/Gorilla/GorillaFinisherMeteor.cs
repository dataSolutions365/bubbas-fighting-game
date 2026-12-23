using UnityEngine;

namespace Bubba.Gorilla
{
    /// Meteor Drop (Megaton): he crouches and leaps straight up out of the picture. A red glow grows in the
    /// sky, and he comes back down like a meteor, on fire, onto the one lying on the mat: a crater, a ring of
    /// fire and a shockwave. He stands on them and flexes, then hops back to where he took off.
    /// It's a copy of him that flies (the real one is hidden and keeps animating so the copy can follow his
    /// pose), so nothing about the real fighter moves.
    public partial class GorillaFinisher
    {
        private const float MeteorLaunch = 0.45f, MeteorTop = 0.85f, MeteorDive = 1.35f, MeteorHit = 1.75f,
                            MeteorHop = 2.75f, MeteorHome = 3.2f, MeteorLength = 3.35f;
        private const float MeteorSky = 16f;
        private static readonly Color MeteorRed = new Color(1f, 0.32f, 0.06f);
        private Vector3 meteorFrom, meteorLand, meteorFace;
        private Light meteorLamp;
        private float meteorTrail;

        private void BeginMeteor()
        {
            if (winner == null) return;
            winner.FinisherMove(1f, "JumpSlam", "Jump", "Flex");
            winner.Announce("INCOMING!");
            meteorFrom = new Vector3(winner.transform.position.x, 0f, winner.transform.position.z);
            meteorFace = away;
            MakeGiant("Meteor Megaton", 1f);
            if (giant == null) return;
            foreach (var r in winner.GetComponentsInChildren<Renderer>())
                if (r.enabled && !r.transform.IsChildOf(giant)) { r.enabled = false; winnerHidden.Add(r); }
            // With his renderers off his Animator would stop moving his bones, and the copy copies those bones.
            zincAnimator = winner.GetComponentInChildren<Animator>();
            if (zincAnimator != null) { zincCull = zincAnimator.cullingMode; zincAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
            var lightGo = new GameObject("Meteor light");
            made.Add(lightGo);
            meteorLamp = lightGo.AddComponent<Light>();
            meteorLamp.type = LightType.Point;
            meteorLamp.color = MeteorRed;
            meteorLamp.range = 9f;
            meteorLamp.intensity = 0f;
            PlaceMeteor(0f);
        }

        private void RunMeteor(float t)
        {
            float big = winner != null ? winner.scale : 1f;
            if (step == 0 && t > MeteorLaunch)
            {
                step = 1;
                // Takes off: a burst of dust and a ring on the floor where he stood.
                Burst(meteorFrom + Vector3.up * 0.1f, 50, Dust, new Color(0.4f, 0.36f, 0.3f), 4f, 0.55f, 0.2f, false, 1.1f);
                GorillaSuperFx.Ring(meteorFrom + Vector3.up * 0.05f, Color.white, 1.2f * big);
            }
            if (step == 1 && t > MeteorDive)
            {
                step = 2;
                // Where he comes down: right on them, his feet a little back from their middle.
                meteorLand = new Vector3(spot.x, 0f, spot.z) - away * 0.15f * S;
                winner?.FinisherMove(1f, "JumpSlam", "Stomp", "FootStomp");
                winner?.Announce("METEOR DROP!");
            }
            if (step == 2 && t > MeteorHit)
            {
                step = 3;
                Vector3 at = new Vector3(spot.x, 0f, spot.z);
                Dent(at, 2f * S);
                Shockwave(at, 9f * S);
                GorillaSuperFx.Ring(at + Vector3.up * 0.05f, MeteorRed, 2.2f * S, 0.6f);
                GorillaSuperFx.Patch(at, new Color(1f, 0.45f, 0.08f, 0.8f), 2.2f * S, 1.4f);
                GorillaSuperFx.Flash(at + Vector3.up * 0.6f, new Color(1f, 0.6f, 0.2f), 3f * S, 0.4f);
                for (int i = 0; i < 6; i++)
                {
                    // A ring of fire bursts up round the crater.
                    Vector3 o = Quaternion.Euler(0f, i * 60f + Random.Range(-10f, 10f), 0f) * Vector3.forward * 1.3f * S;
                    GorillaSuperFx.Plume(at + o, 2.2f * S, 0.9f * S, 0.8f);
                }
                Burst(at + Vector3.up * 0.1f, 80, Dust, new Color(0.35f, 0.3f, 0.25f), 6f, 0.7f, 0.25f, false, 1.5f);
                Burst(at + Vector3.up * 0.3f, 60, new Color(1f, 0.9f, 0.5f), new Color(1f, 0.4f, 0.1f), 9f, 0.08f, 1.2f, true, 0.8f);
                winner?.Announce("IMPACT!");
            }
            if (step == 3 && t > MeteorHit + 0.45f) { step = 4; winner?.FinisherMove(0.9f, "Flex", "Victory", "Taunt"); }
            if (step == 4 && t > MeteorHop) { step = 5; Burst(meteorLand + Vector3.up * 0.1f, 25, Dust, new Color(0.4f, 0.36f, 0.3f), 2.5f, 0.4f, 0.2f, false, 0.8f); }
        }

        /// Where the copy of him is this frame: crouched, rocketing up, gone, diving back down, on them, hopping home.
        private Vector3 MeteorAt(float t)
        {
            float big = winner != null ? winner.scale : 1f;
            // High up behind them (beyond where he took off), so the low shot from in front sees him coming.
            Vector3 sky = new Vector3(spot.x, 0f, spot.z) - away * 9f * big + Vector3.up * 8f;
            sky += Vector3.up * 0.6f * Mathf.Clamp01((t - MeteorTop) / (MeteorDive - MeteorTop)); // hanging there a beat
            if (t < MeteorLaunch) return meteorFrom;
            if (t < MeteorTop)
            {
                float k = (t - MeteorLaunch) / (MeteorTop - MeteorLaunch);
                return meteorFrom + Vector3.up * MeteorSky * k * k;
            }
            if (t < MeteorDive) return sky;
            Vector3 land = meteorLand + Vector3.up * 0.22f * S; // standing on top of them
            if (t < MeteorHit)
            {
                float k = (t - MeteorDive) / (MeteorHit - MeteorDive);
                return Vector3.Lerp(sky, land, k * k);
            }
            if (t < MeteorHop) return land;
            float h = Mathf.Clamp01((t - MeteorHop) / (MeteorHome - MeteorHop));
            return Vector3.Lerp(land, meteorFrom, Mathf.SmoothStep(0f, 1f, h)) + Vector3.up * Mathf.Sin(h * Mathf.PI) * 1.4f * big;
        }

        private bool Flying(float t) => t > MeteorDive && t < MeteorHit;

        private void PlaceMeteor(float t)
        {
            if (giant == null) return;
            if (t > MeteorHome)
            {
                // Home again: the real Megaton comes back where he took off.
                Destroy(giant.gameObject);
                giant = null;
                RestoreZincAnimator();
                foreach (var r in winnerHidden) if (r != null) r.enabled = true;
                winnerHidden.Clear();
                if (meteorLamp != null) meteorLamp.intensity = 0f;
                return;
            }
            Pose(t);
            giant.position = MeteorAt(t);
            // Leaning into the dive, face first; upright again once he lands.
            float lean = Flying(t) ? 25f : 0f;
            Vector3 face = t < MeteorHop ? meteorFace : -meteorFace;
            giant.rotation = Quaternion.LookRotation(face) * Quaternion.Euler(lean, 0f, 0f);
            float big = winner != null ? winner.scale : 1f;
            Vector3 core = giant.position + Vector3.up * (winner != null ? winner.height : 2f) * 0.5f;
            if (meteorLamp != null)
            {
                meteorLamp.transform.position = core;
                float glow = t < MeteorTop ? 0f : t < MeteorHit ? Mathf.Clamp01((t - MeteorTop) / 0.4f) : Mathf.Clamp01(1f - (t - MeteorHit) / 0.9f);
                meteorLamp.intensity = 6f * glow;
            }
            // On fire on the way down: a fiery glow round him and a trail of flame and smoke behind.
            if (Flying(t) || (t > MeteorTop && t < MeteorDive))
            {
                if (GorillaClock.time > meteorTrail)
                {
                    meteorTrail = GorillaClock.time + 0.025f;
                    float size = (Flying(t) ? 1.6f : 2.6f) * big; // a big red star while he hangs up there
                    GorillaSuperFx.Flash(core, MeteorRed, size, 0.18f);
                    if (Flying(t))
                    {
                        GorillaSuperFx.Puff(core + Vector3.up * 0.6f * big, new Color(1f, 0.55f, 0.15f, 0.8f), 0.9f * big, 0.35f);
                        GorillaSuperFx.Puff(core + Vector3.up * 1.6f * big, new Color(0.18f, 0.15f, 0.14f, 0.6f), 1.2f * big, 0.7f);
                    }
                }
            }
        }

        /// The one on the mat is driven down into the crater when he lands, and stays there.
        private Vector3 MeteorPush(float t) =>
            Vector3.down * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - MeteorHit) / 0.08f)) * 0.18f * S;

        /// Three shots from the side: him crouching and taking off, a low shot from the mat looking up at the
        /// sky as he comes down onto them, then a wide one for the impact and his flex.
        private void MeteorShot(float t)
        {
            if (winner == null || giant == null || t > MeteorHome) { HasShot = false; return; }
            Vector3 side = Vector3.Cross(Vector3.up, away);
            if (Vector3.Dot(side, -behind) < 0f) side = -side; // stay on the side the camera was already on
            var cam = Camera.main;
            float narrow = cam != null ? Mathf.Clamp(1.6f / Mathf.Max(0.1f, cam.aspect), 1f, 1.8f) : 1f;
            float big = winner.scale;
            Vector3 floor = new Vector3(spot.x, 0f, spot.z);
            Vector3 mid = Vector3.Lerp(meteorFrom, floor, 0.5f);
            if (t < MeteorTop)
            {
                // Watching him crouch, then tilting up after him as he goes.
                ShotPos = mid + side * 5.5f * narrow * big + Vector3.up * 1.2f;
                float follow = Mathf.Min(giant.position.y, 4f);
                ShotLook = Vector3.Lerp(mid, meteorFrom, 0.5f) + Vector3.up * (winner.height * 0.5f + follow);
            }
            else if (t < MeteorHit)
            {
                // Low on the mat in front of them and off to one side, so the one standing dazed is at the edge of
                // the picture, not in front of the sky; looking up at the red glow where he hangs, then following
                // him down onto them.
                ShotPos = floor + away * 3.5f * narrow * big + side * 2.6f * big + Vector3.up * 0.35f;
                Vector3 up = giant.position + Vector3.up * winner.height * 0.5f;
                Vector3 down = floor + Vector3.up * 0.8f;
                float k = Mathf.Clamp01((t - MeteorDive) / (MeteorHit - MeteorDive));
                ShotLook = Vector3.Lerp(up, down, k * k * 0.8f);
            }
            else
            {
                ShotPos = floor + side * 8f * narrow * big + Vector3.up * 2.4f;
                ShotLook = Vector3.Lerp(floor, giant.position, 0.4f) + Vector3.up * 1f;
            }
            HasShot = true;
        }
    }
}
