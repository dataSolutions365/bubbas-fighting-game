using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Frozen Second (Speed Zinc's LIGHTS OUT; Preston 12-28: "maybe he can stop time and do something to him in a
    /// cinematic theme"). He snaps his fingers and the world freezes: the colour drains to a cold blue-grey, dust and
    /// sparks hang in the air, the opponent is stuck mid-flinch. Only he moves. He strolls round them, pulls a face, then
    /// moves so fast that a ring of him is left round them, every copy winding up a punch from its own side. He walks
    /// back, snaps again: time restarts, every punch lands at once in one shockwave and they rocket straight up into the
    /// sky until they twinkle out. He blows on his fist. Kid-safe: nobody gets hurt, they just fly away.
    /// Filmed like a movie: its own shots, hard cuts.
    public partial class GorillaFinisher
    {
        // Beats (game seconds into the finisher).
        private const float TsSnap = 0.95f, TsStroll = 1.45f, TsFace = 3.55f, TsRing = 4.35f, TsRingEnd = 5.75f;
        private const float TsBack = 5.8f, TsSnap2 = 6.95f, TsHit = 7.15f, TsTwinkle = 8.75f, TsProud = 9.0f, TsEnd = 10.4f;
        private const int TsCopies = 8; // v1 had 12: they piled up and hid the opponent

        private static readonly Color TsBlue = new Color(0.55f, 0.75f, 1f);

        private class TsGhost { public GameObject go; public Vector3 from; public Vector3 toward; }

        private readonly List<TsGhost> tsGhosts = new List<TsGhost>();
        private readonly List<Mesh> tsMeshes = new List<Mesh>();
        private readonly List<Transform> tsMotes = new List<Transform>();
        private Vector3 tsFwd, tsSide, tsHome, tsUpFrom;
        private float tsReach, tsRadius, tsStartAngle;
        private int tsStep, tsNextGhost, tsNextWalk;
        private bool tsFlinched, tsCold, tsWinnerMoved, tsVictimMoved;
        private Vector3 tsWinnerPos, tsVictimPos;
        private Quaternion tsWinnerRot, tsVictimRot;
        private Bubba.Intro.IntroPost tsGrade;
        private float tsSatWas, tsExpWas, tsConWas;
        private Color tsShadowWas;
        private readonly List<Light> tsLights = new List<Light>();
        private readonly List<Color> tsLightWas = new List<Color>();
        private Light tsGlow;

        private void BeginTimeStop()
        {
            tsStep = 0; tsFlinched = false; tsNextGhost = 0; tsNextWalk = 0; tsCold = false;
            Vector3 me = winner != null ? winner.transform.position : spot - Vector3.right * 2f * S;
            me.y = 0f;
            Vector3 toThem = spot - me;
            tsFwd = toThem.sqrMagnitude > 1e-4f ? toThem.normalized : Vector3.forward; // from him toward them
            tsSide = Vector3.Cross(Vector3.up, tsFwd);
            tsHome = me;
            float wScale = winner != null ? Mathf.Max(0.8f, winner.scale) : 1f;
            tsRadius = Mathf.Max(1.7f * S, victim.Radius + 1.25f * wScale); // room between the copies to see them
            tsReach = victim.Radius + 0.45f * wScale;
            tsStartAngle = Mathf.Atan2(-tsFwd.z, -tsFwd.x); // his side of them

            // A warm glow that follows him: in the frozen blue world only he still has colour and life.
            var g = new GameObject("Zinc glow");
            made.Add(g);
            tsGlow = g.AddComponent<Light>();
            tsGlow.type = LightType.Point; tsGlow.color = new Color(1f, 0.85f, 0.6f);
            tsGlow.range = 3.2f * wScale; tsGlow.intensity = 0f;

            winner?.FinisherMove(1f, "Taunt", "FightIdle", "Idle");
            winner?.Announce("TIME OUT!");
        }

        /// Where he walks during the stroll, 0..1: half way round them and on to their far side, facing the way he goes.
        private Vector3 TsStrollAt(float u)
        {
            float a = tsStartAngle + Mathf.Lerp(0f, Mathf.PI * 1.15f, u);
            float r = Mathf.Lerp(Vector3.Distance(tsHome, spot), tsRadius * 1.25f, Mathf.Clamp01(u * 3f));
            return spot + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
        }

        /// Copy i of the ring round them.
        private Vector3 TsRingAt(int i)
        {
            float a = tsStartAngle + Mathf.PI * 1.15f + i * (Mathf.PI * 2f / TsCopies);
            return spot + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * tsRadius;
        }

        private void TsSetCold(bool on)
        {
            if (on == tsCold) return;
            tsCold = on;
            var cam = Camera.main;
            if (on)
            {
                tsGrade = cam != null ? cam.GetComponent<Bubba.Intro.IntroPost>() : null;
                if (tsGrade != null)
                {
                    tsSatWas = tsGrade.saturation; tsExpWas = tsGrade.exposure; tsConWas = tsGrade.contrast; tsShadowWas = tsGrade.shadowTint;
                    tsGrade.saturation = 0.12f; tsGrade.exposure = tsExpWas * 0.92f; tsGrade.contrast = tsConWas * 1.08f;
                    tsGrade.shadowTint = new Color(0.4f, 0.58f, 0.9f, 0.85f);
                }
                // The lights go cold too (and are the whole effect where there is no colour grade).
                tsLights.Clear(); tsLightWas.Clear();
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (l == tsGlow || l == lamp) continue;
                    tsLights.Add(l); tsLightWas.Add(l.color);
                    float grey = l.color.grayscale;
                    l.color = Color.Lerp(new Color(grey, grey, grey), TsBlue * grey * 1.1f, 0.6f);
                }
            }
            else
            {
                if (tsGrade != null) { tsGrade.saturation = tsSatWas; tsGrade.exposure = tsExpWas; tsGrade.contrast = tsConWas; tsGrade.shadowTint = tsShadowWas; }
                tsGrade = null;
                for (int i = 0; i < tsLights.Count; i++) if (tsLights[i] != null) tsLights[i].color = tsLightWas[i];
                tsLights.Clear(); tsLightWas.Clear();
            }
        }

        /// Dust, sparks and confetti hanging still in the air round them.
        private void TsHangMotes()
        {
            var rnd = new System.Random(28);
            Color[] cols = { new Color(0.75f, 0.7f, 0.62f, 0.85f), new Color(1f, 0.75f, 0.3f, 1f), new Color(0.95f, 0.35f, 0.4f, 1f),
                new Color(0.35f, 0.75f, 1f, 1f), new Color(1f, 0.95f, 0.45f, 1f), new Color(0.6f, 1f, 0.55f, 1f) };
            for (int i = 0; i < 70; i++)
            {
                bool dust = i < 30;
                var m = Shape(dust ? PrimitiveType.Sphere : PrimitiveType.Quad, dust ? "Hanging dust" : "Hanging spark", cols[dust ? 0 : 1 + i % 5]);
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, r = (0.4f + (float)rnd.NextDouble() * 3.2f) * S;
                m.position = spot + new Vector3(Mathf.Cos(a) * r, (0.05f + (float)rnd.NextDouble() * 2.6f) * S, Mathf.Sin(a) * r);
                m.rotation = Quaternion.Euler((float)rnd.NextDouble() * 360f, (float)rnd.NextDouble() * 360f, (float)rnd.NextDouble() * 360f);
                m.localScale = Vector3.one * (dust ? 0.05f + 0.07f * (float)rnd.NextDouble() : 0.05f + 0.05f * (float)rnd.NextDouble()) * S;
                tsMotes.Add(m);
            }
        }

        /// A still copy of him, exactly as he stands this frame (baked from his skin), in his own colours.
        private void TsBakeCopy(Vector3 toward)
        {
            if (winner == null) return;
            var holder = new GameObject("Zinc copy");
            made.Add(holder);
            foreach (var skin in winner.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skin.enabled || !skin.gameObject.activeInHierarchy) continue;
                var mesh = new Mesh();
                skin.BakeMesh(mesh, false);
                tsMeshes.Add(mesh);
                var part = new GameObject("Copy part");
                part.transform.SetParent(holder.transform, false);
                part.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
                part.transform.localScale = skin.transform.lossyScale;
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = part.AddComponent<MeshRenderer>();
                r.sharedMaterials = skin.sharedMaterials;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            tsGhosts.Add(new TsGhost { go = holder, from = winner.transform.position, toward = toward }); // the holder stays at the origin: moving it moves the copy
        }

        /// Everything back (Restore calls this too).
        private void ReleaseTimeStop()
        {
            TsSetCold(false);
            foreach (var m in tsMeshes) if (m != null) Destroy(m);
            tsMeshes.Clear();
            tsGhosts.Clear();
            tsMotes.Clear();
        }

        private void TimeStop(float t)
        {
            if (tsStep == 0 && !tsFlinched && t > TsSnap - 0.3f) { tsFlinched = true; victim.VictimMove(1.1f, "HitHead", "Dizzy"); } // caught mid-flinch by the snap
            if (tsStep == 0 && t > TsSnap)
            {
                tsStep = 1;
                // SNAP. Everything stops.
                victim.HoldPose(true);
                TsSetCold(true);
                TsHangMotes();
                Vector3 hand = winner != null ? winner.transform.position + Vector3.up * winner.height * 0.8f : spot;
                GorillaSuperFx.Flash(hand, Color.white, 0.9f * S, 0.2f);
                GorillaSuperFx.Ring(spot + Vector3.up * 1f * S, TsBlue, 4.5f * S, 0.6f);
                winner?.Announce("FROZEN SECOND!");
            }
            if (tsStep == 1 && t > TsStroll)
            {
                tsStep = 2;
                tsNextWalk = 0;
            }
            if (tsStep == 2)
            {
                // A slow, cocky stroll round the frozen opponent.
                int n = (int)((t - TsStroll) / 0.95f);
                if (n >= tsNextWalk && t < TsFace - 0.2f) { tsNextWalk = n + 1; winner?.FinisherMove(0.9f, "Walk", "Idle"); }
            }
            if (tsStep == 2 && t > TsFace)
            {
                tsStep = 3;
                // A silly face for the frozen crowd.
                winner?.FinisherMove(1.2f, "Taunt", "Flex", "Idle");
            }
            if (tsStep == 3 && t > TsRing)
            {
                tsStep = 4;
                tsNextGhost = 0;
                GorillaSuperFx.Flash(TsRingAt(0) + Vector3.up * 0.9f * S, TsBlue, 1.1f * S, 0.2f);
            }
            if (tsStep == 4)
            {
                // A punch wound up from every side: a new copy every few frames, each a different moment of the swing.
                float per = (TsRingEnd - TsRing) / TsCopies;
                int due = Mathf.Min(TsCopies, (int)((t - TsRing) / per) + 1);
                if (due > tsNextGhost && tsNextGhost % 3 == 0)
                {
                    string[][] swings = { new[] { "Cross", "PowerPunch", "Hook" }, new[] { "Hook", "Cross" }, new[] { "Uppercut", "PowerPunch", "Cross" }, new[] { "PowerPunch", "Hook", "Cross" } };
                    winner?.FinisherMove(1.6f, swings[(tsNextGhost / 3) % swings.Length]);
                }
            }
            if (tsStep == 4 && t > TsBack)
            {
                tsStep = 5;
                tsNextWalk = 0;
            }
            if (tsStep == 5)
            {
                int n = (int)((t - TsBack) / 0.95f);
                if (n >= tsNextWalk && t < TsSnap2 - 0.3f) { tsNextWalk = n + 1; winner?.FinisherMove(0.9f, "Walk", "Idle"); }
            }
            if (tsStep == 5 && t > TsSnap2)
            {
                tsStep = 6;
                // SNAP. Time starts again...
                winner?.FinisherMove(1f, "Taunt", "Idle");
                TsSetCold(false);
                Vector3 hand = winner != null ? winner.transform.position + Vector3.up * winner.height * 0.8f : spot;
                GorillaSuperFx.Flash(hand, Color.white, 0.9f * S, 0.2f);
            }
            if (tsStep == 6 && t > TsHit)
            {
                tsStep = 7;
                // ...and every punch lands at once.
                foreach (var gh in tsGhosts) if (gh.go != null) gh.go.SetActive(false);
                foreach (var m in tsMotes) if (m != null) m.gameObject.SetActive(false);
                Vector3 hit = spot + Vector3.up * victim.height * 0.55f;
                GorillaSuperFx.Flash(hit, Color.white, 3.2f * S, 0.4f);
                GorillaSuperFx.Ring(hit, TsBlue, 3f * S, 0.55f);
                GorillaSuperFx.Ring(spot + Vector3.up * 0.1f, Color.white, 4.2f * S, 0.7f);
                for (int i = 0; i < TsCopies; i++)
                    GorillaSuperFx.Streak(TsRingAt(i) + Vector3.up * victim.height * 0.55f, hit, TsBlue, 0.12f * S, 0.3f);
                Burst(spot + Vector3.up * 0.2f, 80, Dust, new Color(0.45f, 0.4f, 0.33f), 7f, 0.6f, 0.4f, false, 1.2f);
                victim.HoldPose(false);
                victim.VictimMove(1.2f, "Thrown", "HitHead");
                tsUpFrom = victim.transform.position;
                winner?.Announce("TIME'S UP!");
            }
            if (tsStep == 7 && GorillaClock.frame % 2 == 0)
                GorillaSuperFx.Puff(TsUp(t - TsHit), new Color(0.85f, 0.95f, 1f, 0.7f), (0.6f + 0.6f * (t - TsHit)) * S, 0.9f);
            if (tsStep == 7 && t > TsTwinkle)
            {
                tsStep = 8;
                Hide();
                TrebSparkle(TsUp(TsTwinkle - TsHit)); // gone among the stars
            }
            if (tsStep == 8 && t > TsProud)
            {
                tsStep = 9;
                winner?.FinisherMove(1f, "Taunt", "Flex", "Idle"); // blows on his fist
                winner?.Announce("BLINK AND YOU MISS IT.");
            }
        }

        /// Their flight after the punch: straight up, faster and faster.
        private Vector3 TsUp(float u) => tsUpFrom + Vector3.up * (6f * u + 38f * u * u);

        /// After the pose: walks him round, leaves the copies, sends them up, films it.
        private void TimeStopLate(float t)
        {
            if (winner != null && t > TsStroll)
            {
                tsWinnerPos = winner.transform.position; tsWinnerRot = winner.transform.rotation; tsWinnerMoved = true;
                Vector3 at, face;
                if (t < TsFace)
                {
                    float u = Mathf.SmoothStep(0f, 1f, (t - TsStroll) / (TsFace - TsStroll));
                    at = TsStrollAt(u);
                    face = TsStrollAt(Mathf.Min(1f, u + 0.05f)) - at;
                    if (u >= 0.999f) face = TsCamFaceDir(at);
                }
                else if (t < TsRing) { at = TsStrollAt(1f); face = TsCamFaceDir(at); }
                else if (t < TsRingEnd + 0.05f)
                {
                    // Copy to copy round the ring, too fast to see; a copy left at each spot.
                    float per = (TsRingEnd - TsRing) / TsCopies;
                    int i = Mathf.Clamp((int)((t - TsRing) / per), 0, TsCopies - 1);
                    at = TsRingAt(i);
                    face = spot - at;
                    if (i >= tsNextGhost && t - TsRing > (i + 0.7f) * per)
                    {
                        winner.transform.position = new Vector3(at.x, winner.transform.position.y, at.z);
                        if (winner.body != null) { Vector3 f = face; f.y = 0f; if (f.sqrMagnitude > 1e-4f) winner.body.rotation = Quaternion.LookRotation(f.normalized); }
                        TsBakeCopy(spot);
                        tsNextGhost = i + 1;
                        if (GorillaClock.frame % 2 == 0) GorillaSuperFx.Puff(at + Vector3.up * 0.3f * S, new Color(TsBlue.r, TsBlue.g, TsBlue.b, 0.35f), 0.5f * S, 0.3f);
                    }
                }
                else
                {
                    // Back out of the ring to where he started, then he turns round for the snap.
                    float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - TsBack) / (TsSnap2 - TsBack - 0.25f)));
                    Vector3 from = TsRingAt(TsCopies - 1) + (TsRingAt(TsCopies - 1) - spot).normalized * 0.6f * S;
                    Vector3 home = spot - tsFwd * (tsRadius + 1.6f * S);
                    at = Vector3.Lerp(from, home, u);
                    face = u < 0.95f && t < TsSnap2 - 0.2f ? home - from : spot - home;
                }
                winner.transform.position = new Vector3(at.x, winner.transform.position.y, at.z);
                if (winner.body != null) { face.y = 0f; if (face.sqrMagnitude > 1e-4f) winner.body.rotation = Quaternion.LookRotation(face.normalized); }
            }
            if (tsGlow != null && winner != null)
            {
                tsGlow.transform.position = winner.transform.position + Vector3.up * winner.height * 0.7f - tsFwd * 0.4f * S;
                tsGlow.intensity = tsCold ? 1.6f : Mathf.MoveTowards(tsGlow.intensity, 0f, Time.deltaTime * 4f);
            }
            if (t >= TsHit && !hidden)
            {
                // Straight up through the roof and into the sky, tumbling.
                float u = t - TsHit;
                tsVictimPos = victim.transform.position; tsVictimRot = victim.transform.rotation; tsVictimMoved = true;
                Vector3 pivot = victim.transform.position + Vector3.up * victim.height * 0.5f;
                Quaternion q = Quaternion.AngleAxis(-380f * u, tsSide);
                victim.transform.rotation = q * victim.transform.rotation;
                victim.transform.position = pivot + q * (victim.transform.position - pivot);
                victim.transform.position += TsUp(u) - tsUpFrom;
            }
            if (t > TsHit - 0.2f && t < TsHit + 0.05f)
            {
                // Time's back: every copy lunges in at once.
                float k = Mathf.Clamp01((t - (TsHit - 0.2f)) / 0.2f);
                foreach (var gh in tsGhosts)
                {
                    if (gh.go == null) continue;
                    Vector3 d = gh.toward - gh.from; d.y = 0f;
                    float dist = d.magnitude;
                    if (dist < 1e-3f) continue;
                    gh.go.transform.position = d / dist * Mathf.Max(0f, dist - tsReach) * k * k;
                }
            }
            TimeStopShot(t);
        }

        private Vector3 TsCamFaceDir(Vector3 at)
        {
            Vector3 c = TsFaceCam(at) - at; c.y = 0f;
            return c;
        }

        /// Close and in front of him for the silly face: on the far side of them, looking back past them.
        private Vector3 TsFaceCam(Vector3 at)
        {
            float h = winner != null ? winner.height : 1.85f;
            Vector3 out_ = at - spot; out_.y = 0f; out_ = out_.sqrMagnitude > 1e-4f ? out_.normalized : -tsFwd;
            Vector3 side = Vector3.Cross(Vector3.up, out_);
            return at + out_ * h * 1.25f + side * h * 0.35f + Vector3.up * h * 0.82f;
        }

        private void UnmoveTimeStop()
        {
            if (tsWinnerMoved && winner != null) winner.transform.SetPositionAndRotation(tsWinnerPos, tsWinnerRot);
            tsWinnerMoved = false;
            if (tsVictimMoved && victim != null) victim.transform.SetPositionAndRotation(tsVictimPos, tsVictimRot);
            tsVictimMoved = false;
        }

        private void TimeStopShot(float t)
        {
            ShotFov = 0f;
            if (t > TsEnd) { HasShot = false; return; }
            float vh = victim.height, wh = winner != null ? winner.height : 1.85f;
            Vector3 mid = Vector3.Lerp(tsHome, spot, 0.5f);
            if (t < TsSnap)
            {
                // Side on and low: him and them, then the snap.
                ShotFov = 42f;
                ShotPos = mid + tsSide * 5.2f * S + Vector3.up * 1.2f * S;
                ShotLook = mid + Vector3.up * 1.05f * S;
            }
            else if (t < TsStroll)
            {
                // Close on their frozen flinch, the camera drifting round them (the only thing moving is us).
                ShotFov = 36f;
                float a = (t - TsSnap) * 22f;
                Vector3 off = Quaternion.AngleAxis(a, Vector3.up) * (-tsFwd * 0.6f + tsSide).normalized;
                ShotPos = spot + off * 2.3f * S + Vector3.up * vh * 0.78f;
                ShotLook = spot + Vector3.up * vh * 0.7f;
            }
            else if (t < TsFace)
            {
                // Wide and slow round the pair while he strolls: the dust and sparks hang in the air.
                ShotFov = 44f;
                float u = (t - TsStroll) / (TsFace - TsStroll);
                Vector3 off = Quaternion.AngleAxis(Mathf.Lerp(-30f, 40f, u), Vector3.up) * tsSide;
                ShotPos = spot + off * 5.6f * S + Vector3.up * 1.9f * S;
                ShotLook = spot + Vector3.up * 1f * S;
            }
            else if (t < TsRing)
            {
                // His face, close: pulling a face at the frozen crowd.
                ShotFov = 34f;
                Vector3 at = TsStrollAt(1f);
                ShotPos = TsFaceCam(at);
                ShotLook = at + Vector3.up * wh * 0.78f;
            }
            else if (t < TsBack)
            {
                // From high above, turning: the ring of him filling in round them.
                ShotFov = 48f;
                float a = (t - TsRing) * 16f;
                Vector3 off = Quaternion.AngleAxis(a, Vector3.up) * (-tsFwd);
                ShotPos = spot + off * 3.6f * S + Vector3.up * 5.4f * S;
                ShotLook = spot + Vector3.up * 0.6f * S;
            }
            else if (t < TsHit)
            {
                // Low behind him as he walks away, the whole ring frozen mid-swing behind; he turns and snaps.
                ShotFov = 46f;
                Vector3 home = spot - tsFwd * (tsRadius + 1.6f * S);
                ShotPos = home - tsFwd * 2.6f * S + tsSide * 1.4f * S + Vector3.up * 0.75f * S;
                ShotLook = Vector3.Lerp(home, spot, 0.65f) + Vector3.up * 1.05f * S;
            }
            else if (t < TsHit + 0.35f)
            {
                // Every punch at once: right on them.
                ShotFov = 40f;
                ShotPos = spot + tsSide * 3.4f * S + Vector3.up * vh * 0.6f;
                ShotLook = spot + Vector3.up * vh * 0.55f;
            }
            else if (t < TsProud)
            {
                // From the floor looking straight up: away they go.
                ShotFov = 52f;
                ShotPos = spot - tsFwd * 3.2f * S + tsSide * 1.5f * S + Vector3.up * 0.4f * S;
                ShotLook = Vector3.Lerp(spot + Vector3.up * 3f * S, TsUp(Mathf.Min(t, TsTwinkle) - TsHit), 0.85f);
            }
            else
            {
                // Close on him, blowing on his fist, the empty spot behind him.
                ShotFov = 34f;
                Vector3 home = spot - tsFwd * (tsRadius + 1.6f * S);
                ShotPos = home + tsFwd * wh * 1.6f + tsSide * wh * 0.45f + Vector3.up * wh * 0.75f;
                ShotLook = home + Vector3.up * wh * 0.72f;
            }
            HasShot = true;
        }
    }
}
