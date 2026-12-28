using System.Collections;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Filming the supers: the camera leaves the side view, moves in on whoever is pulling one off,
    /// follows the action up into the air and back down, and swings round a little as it goes.
    /// Black bars slide in at the top and bottom like a film, the super's name flies across the
    /// screen while it powers up, and the big slam plays in slow motion.
    public partial class GorillaArena
    {
        private float superBlend;            // 0 = the normal fight camera, 1 = the super's camera
        private Vector3 superCamPos, superLook;
        private Vector3 superForward = Vector3.forward;
        private GorillaFighter superWho;
        private float superStartedAt = -99f;
        private string superTitle = "";
        private Color superTitleColor = Color.white;
        private Coroutine superSlow;

        private void HookSuper(GorillaFighter f)
        {
            f.SuperImpact += (who, at, size, color) =>
            {
                impact.Slam(at);
                impact.Boom();
                impact.DustRing(at, size);
                impact.Crash();
                hitFlashUntil = GorillaClock.time + 0.45f;
                shakeSize = 0.12f * size;
            };
            f.SuperSlowMo += (slow, seconds) =>
            {
                if (slowMo != null) return; // the knockout's slow motion wins
                if (superSlow != null) StopCoroutine(superSlow);
                superSlow = StartCoroutine(SuperSlowMotion(slow, seconds));
            };
            f.UsedSpecial += (who, name) =>
            {
                if (!who.InSuper) return;
                superTitle = name.ToUpper() + "!";
                superTitleColor = who == player ? new Color(1f, 0.82f, 0.2f) : new Color(1f, 0.4f, 0.3f);
                superStartedAt = GorillaClock.unscaledTime;
            };
        }

        private IEnumerator SuperSlowMotion(float slow, float seconds)
        {
            if (normalFixedStep < 0f) normalFixedStep = Time.fixedDeltaTime;
            SetTimeScale(slow);
            yield return GorillaClock.WaitReal(seconds);
            for (float t = 0f; t < 0.2f && slowMo == null; t += GorillaClock.unscaledDeltaTime)
            {
                SetTimeScale(Mathf.Lerp(slow, 1f, t / 0.2f));
                yield return null;
            }
            if (slowMo == null) SetTimeScale(1f);
            superSlow = null;
        }

#if UNITY_EDITOR
        /// Editor clips only: runs after the super camera has moved, so a captured frame shows what the player sees
        /// (a coroutine's frame comes before LateUpdate, which left the super shots looking at the normal camera).
        private System.Action afterCamera;
#endif

        private void LateUpdate()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            CutAwayScene();
            SuperCamera();
            TripMapShot();
#if UNITY_EDITOR
            // The picture is taken last of all, once the bodies have had their late fixes too (sitting, finishers).
            if (afterCamera != null)
            {
                var late = GetComponent<GorillaLateShot>();
                if (late == null) late = gameObject.AddComponent<GorillaLateShot>();
                late.run = afterCamera;
            }
#endif
        }

        /// Runs after the normal camera has been placed, and pulls it over to the super's shot.
        private void SuperCamera()
        {
            if (selecting || player == null || rival == null || cam == null)
            {
                superBlend = 0f;
                superWho = null;
                if (superSlow != null) { StopCoroutine(superSlow); superSlow = null; if (slowMo == null) SetTimeScale(1f); }
                return;
            }
            var who = player.InSuper ? player : rival.InSuper ? rival : player.InMovieShot ? player : rival.InMovieShot ? rival : null;
            bool cut = who != null && !who.InSuper && who.MovieShotId != movieShot;
            if (who != null && !who.InSuper) movieShot = who.MovieShotId;
            // Real time, so slow motion doesn't slow the camera (but never slower than game time).
            float dt = Mathf.Max(GorillaClock.unscaledDeltaTime, Time.deltaTime);
            if (who != null && superWho != who)
            {
                // A new super: start the shot from wherever the camera is now.
                superWho = who;
                superCamPos = cam.transform.position;
                superLook = cam.transform.position + cam.transform.forward * 8f;
                Vector3 f = cam.transform.forward; f.y = 0f;
                superForward = flat || f.sqrMagnitude < 0.01f ? Vector3.forward : f.normalized;
            }
            if (who == null) superWho = null;
            superBlend = Mathf.MoveTowards(superBlend, who != null ? 1f : 0f, dt / (who != null ? 0.3f : 0.6f));
            if (who != null && !who.InSuper) superBlend = 1f; // a movie shot cuts straight in, like a film
            if (superBlend <= 0f) { if (superLens) { cam.fieldOfView = 38f; superLens = false; } return; }

            if (who != null && who.InSuper && who.HasSuperShot)
            {
                // A movie super's own shot: straight there, no gliding.
                superBlend = 1f;
                superCamPos = who.SuperShotPos;
                superLook = who.SuperShotLook;
                cam.transform.position = superCamPos + Shake(cam.transform.right, Vector3.up) * 0.6f;
                cam.transform.rotation = Quaternion.LookRotation(superLook - superCamPos);
                if (who.SuperShotFov > 0f) { cam.fieldOfView = who.SuperShotFov; superLens = true; }
                // A movie super plays out over the whole arena (the joust's horse gallops right across it): the boxing
                // ring's ropes and posts go while it runs (the normal camera puts back the ones it wants next frame).
                if (stage != null) foreach (var r in stage.edges) if (r != null) r.enabled = false;
                return;
            }
            if (superLens) { cam.fieldOfView = 38f; superLens = false; }

            if (who != null)
            {
                Vector3 dir = !who.InSuper && who.MovieDir.sqrMagnitude > 0.01f ? who.MovieDir.normalized : Quaternion.Euler(0f, who.SuperYaw, 0f) * superForward;
                float d = who.SuperDistance * Mathf.Clamp(1.6f / Mathf.Max(0.1f, cam.aspect), 1f, 1.6f);
                Vector3 want = who.SuperFocus - dir * d + Vector3.up * (0.6f + d * 0.08f);
                want.y = Mathf.Max(want.y, 0.6f);
                // Faster while someone is flying up or down, so a fast rise doesn't leave them above the shot.
                bool air = who.SuperAirborne;
                superCamPos = Vector3.Lerp(superCamPos, want, cut ? 1f : 1f - Mathf.Exp(-(air ? 14f : 9f) * dt));
                superLook = Vector3.Lerp(superLook, who.SuperFocus, cut ? 1f : 1f - Mathf.Exp(-(air ? 20f : 14f) * dt));
            }
            float k = Mathf.SmoothStep(0f, 1f, superBlend);
            Vector3 shake = Shake(cam.transform.right, Vector3.up) * 0.6f;
            cam.transform.position = Vector3.Lerp(cam.transform.position, superCamPos + shake, k);
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(superLook - superCamPos), k);
        }

        private int movieShot;
        private bool superLens; // a movie super's shot changed the lens; put it back after
        private GorillaBearCountry country;
        private float cutFlashAt = -99f;

        /// The Polar Bear's trip: the arena gives way to bear country while they're there, with a white flash each way.
        private void CutAwayScene()
        {
            var away = selecting || player == null || rival == null ? null : player.CutAway ? player : rival.CutAway ? rival : null;
            if (away != null && country == null)
            {
                country = GorillaBearCountry.Show(away.CutAwayAt, stage != null ? stage.transform : null);
                cutFlashAt = GorillaClock.unscaledTime;
            }
            else if (away == null && country != null)
            {
                country.Hide();
                country = null;
                cutFlashAt = GorillaClock.unscaledTime;
            }
            if (country != null)
            {
                country.Weather();
                if (cam != null) cam.backgroundColor = country.SkyColor;
            }
            // Megaton's factory (his SUPER!): the same, while he has them there.
            var works = selecting || player == null || rival == null ? null : player.InFactory ? player : rival.InFactory ? rival : null;
            if (works != null && factory == null)
            {
                factory = GorillaFactory.Show(works.FactoryCentre, works.FactoryForward, stage != null ? stage.transform : null);
                cutFlashAt = GorillaClock.unscaledTime;
            }
            else if (works == null && factory != null)
            {
                factory.Hide();
                factory = null;
                cutFlashAt = GorillaClock.unscaledTime;
            }
            if (factory != null)
            {
                factory.Weather();
                if (cam != null) cam.backgroundColor = GorillaFactory.Sky;
            }
            // Jacke's 1920s street (his SUPER!, and his LIGHTS OUT): the same again.
            var mob = selecting || player == null || rival == null ? null : player.InStreet ? player : rival.InStreet ? rival : null;
            bool finisherStreet = !selecting && GorillaFinisher.StreetWanted;
            if ((mob != null || finisherStreet) && street == null)
            {
                street = mob != null ? GorillaStreet.Show(mob.StreetCentre, mob.StreetForward, stage != null ? stage.transform : null)
                                     : GorillaStreet.Show(GorillaFinisher.StreetCentre, GorillaFinisher.StreetForward, stage != null ? stage.transform : null);
                cutFlashAt = GorillaClock.unscaledTime;
            }
            else if (mob == null && !finisherStreet && street != null)
            {
                street.Hide();
                street = null;
                cutFlashAt = GorillaClock.unscaledTime;
            }
            if (street != null)
            {
                street.Weather();
                if (cam != null) cam.backgroundColor = GorillaStreet.Sky;
            }
            // Any other SUPER! movie set (GorillaCutSet: the pinball machine, the rooftop, ...): a flash as it comes and goes.
            var set = GorillaCutSet.Current;
            if (set != lastCutSet) { lastCutSet = set; cutFlashAt = GorillaClock.unscaledTime; }
            if (set != null)
            {
                set.Weather();
                if (cam != null) cam.backgroundColor = set.Sky;
            }
            // The arena's loose snowballs, rocks and bricks lie where the movie set now stands: hide them while it's up
            // (the films showed the Frozen Palace's snowballs lying in the 1920s street and the pinball machine).
            bool setUp = country != null || factory != null || street != null || set != null;
            if (setUp != itemsHidden)
            {
                itemsHidden = setUp;
                foreach (var item in FindObjectsByType<GorillaThrowable>(FindObjectsSortMode.None))
                {
                    if (setUp && !item.Free) continue; // one in a hand goes along
                    foreach (var r in item.GetComponentsInChildren<Renderer>()) r.enabled = !setUp;
                }
            }
        }

        private bool itemsHidden;

        private GorillaFactory factory;
        private GorillaStreet street;
        private GorillaCutSet lastCutSet;

        private GorillaTripMap tripMap;

        /// The quick map on the way there, held in front of the camera once it has moved.
        private void TripMapShot()
        {
            var who = player != null && player.TripMap >= 0f ? player : rival != null && rival.TripMap >= 0f ? rival : null;
            if (who == null || cam == null || selecting) { if (tripMap != null) tripMap.gameObject.SetActive(false); return; }
            if (tripMap == null) tripMap = GorillaTripMap.Make();
            tripMap.gameObject.SetActive(true);
            tripMap.Show(cam, who.TripMap, who.TripMapHome);
        }

        /// Film bars, the dark power-up moment and the super's name.
        private void SuperGui()
        {
            float flash = 1f - (GorillaClock.unscaledTime - cutFlashAt) / 0.35f;
            if (flash > 0f && !selecting)
            {
                GUI.color = new Color(1f, 1f, 1f, flash);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
            if (selecting || superBlend <= 0f) return;
            float w = Screen.width, h = Screen.height;
            float k = Mathf.SmoothStep(0f, 1f, superBlend);
            float bar = h * 0.1f * k;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, w, bar), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0, h - bar, w, bar), Texture2D.whiteTexture);
            if (superWho != null && superWho.SuperPoweringUp)
            {
                GUI.color = new Color(0f, 0f, 0.05f, 0.35f);
                GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            }
            GUI.color = Color.white;
            float t = GorillaClock.unscaledTime - superStartedAt;
            if (t > 1.6f) return;
            // The name flies in from the right, stops in the middle, then flies off left.
            float x = t < 0.25f ? Mathf.Lerp(w, 0f, Mathf.SmoothStep(0f, 1f, t / 0.25f)) : t < 1.25f ? 0f : Mathf.Lerp(0f, -w, (t - 1.25f) / 0.35f);
            float s = Mathf.Max(1f, h / 720f);
            var style = new GUIStyle(GUI.skin.label) { fontSize = (int)(64 * s), fontStyle = FontStyle.BoldAndItalic, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
            var tag = new GUIStyle(style) { fontSize = (int)(22 * s) };
            Rect r = new Rect(x, h * 0.36f, w, 90 * s);
            style.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
            GUI.Label(new Rect(r.x + 4 * s, r.y + 4 * s, r.width, r.height), superTitle, style);
            style.normal.textColor = superTitleColor;
            GUI.Label(r, superTitle, style);
            tag.normal.textColor = Color.white;
            GUI.Label(new Rect(x, r.y - 34 * s, w, 34 * s), superWho != Mine ? "RIVAL SUPER" : "SUPER", tag);
        }

        /// The special meter in three bars, each one lighting up gold when it's full.
        private static void BarMeter(Rect r, GorillaFighter f, bool fromRight)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            float per = f.moves.specialMax / GorillaFighter.MaxBars;
            float gap = 3f, segW = (r.width - 4f - gap * (GorillaFighter.MaxBars - 1)) / GorillaFighter.MaxBars;
            bool full = f.Bars >= GorillaFighter.MaxBars;
            for (int i = 0; i < GorillaFighter.MaxBars; i++)
            {
                float fill = Mathf.Clamp01((f.Special - i * per) / per);
                if (fill <= 0f) continue;
                bool done = fill >= 0.999f;
                bool flash = full && Mathf.Repeat(GorillaClock.time * 3f, 1f) < 0.5f;
                GUI.color = flash ? Color.white : done ? (full ? new Color(1f, 0.35f, 0.9f) : new Color(1f, 0.75f, 0.1f)) : new Color(0.65f, 0.5f, 0.15f);
                float fw = segW * fill;
                float x0 = fromRight ? r.xMax - 2f - (i + 1) * segW - i * gap : r.x + 2f + i * (segW + gap);
                GUI.DrawTexture(new Rect(fromRight ? x0 + segW - fw : x0, r.y + 2, fw, r.height - 4), Texture2D.whiteTexture);
            }
            GUI.color = Color.white;
        }

        /// The special keys you can press now, with what each costs.
        private string SpecialPrompt(GorillaFighter f)
        {
            var parts = new System.Collections.Generic.List<string>();
            if (f.SuperReady) parts.Add($"V = {GorillaFighter.SignatureName(f.superMove).ToUpper()} (SUPER)");
            if (f.CanAfford(2) && f.ultimate != GorillaFighter.Signature.None) parts.Add($"G = {GorillaFighter.SignatureName(f.ultimate).ToUpper()}");
            if (f.signature != GorillaFighter.Signature.None) parts.Add($"Q = {GorillaFighter.SignatureName(f.signature).ToUpper()}");
            for (int i = 0; i < f.specials.Length && i < 2; i++)
                if (f.specials[i] != null && f.CanAfford(GorillaFighter.BarsFor(f.specials[i]))) parts.Add($"{i + 1} = {f.specials[i].displayName.ToUpper()}");
            return string.Join("     ", parts);
        }
    }

#if UNITY_EDITOR
    /// Editor clips only: runs the arena's afterCamera at the very end of the frame's LateUpdates.
    [DefaultExecutionOrder(31000)]
    public class GorillaLateShot : MonoBehaviour
    {
        public System.Action run;
        private void LateUpdate()
        {
            if (GorillaClock.Frozen) return;
            run?.Invoke();
        }
    }
#endif
}
