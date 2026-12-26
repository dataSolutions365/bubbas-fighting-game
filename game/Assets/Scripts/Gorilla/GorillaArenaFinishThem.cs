using UnityEngine;

namespace Bubba.Gorilla
{
    /// LIGHTS OUT: when the player lands the last knockout of the fight, the loser is left standing, dazed, for a
    /// few seconds. Press any attack and the winner's finisher plays (Jacke's tommy gun, Metal Zinc's giant stomp...).
    /// Do nothing and they just fall. The computer, when it wins, always finishes (as before).
    public partial class GorillaArena
    {
        private int finishState;     // 0 fighting, 1 waiting for the player, 2 done
        private float finishUntil;
        private const float FinishWindow = 4f;

        private GorillaFighter finishWinner; // who gets to finish (online it can be either player)

        /// Runs before the fighters move. May swallow the player's attack press: that press is the finisher.
        private void FinishThemTick(ref GorillaCommand keys) => FinishThemSide(player, rival, rivalMate, true, ref keys);

        /// One side's chance to finish the other. Playing the computer only the player's side has one.
        private void FinishThemSide(GorillaFighter player, GorillaFighter rival, GorillaFighter rivalMate, bool playerSide, ref GorillaCommand keys)
        {
            if (player == null || rival == null) return;
            if (finishState != 0 && finishWinner != player) return; // the other side's finisher is under way
            var kind = GorillaFinisher.For(player);
            if (finishState == 0)
            {
                bool lastOne = rivalMate == null || rivalMate.IsKO;
                rival.spareAtZero = lastOne && kind != null && !player.IsKO && MatchPoint(playerSide); // only on the match's last knockout
                if (!rival.Spared) return;
                finishState = 1;
                finishWinner = player;
                finishUntil = GorillaClock.time + FinishWindow;
                rival.Daze(FinishWindow + 1f);
                banner = player != Mine ? "LIGHTS OUT!" : touch.Active ? "LIGHTS OUT! TAP PUNCH" : "LIGHTS OUT! PRESS J";
                bannerUntil = finishUntil;
                hitFlashUntil = GorillaClock.time + 0.3f;
                shakeSize = 0.1f;
                if (kind != null) GorillaFinisherFilm.Prepare(player, rival); // load the movie while they wait
            }
            if (finishState != 1) return;
            bool go = keys.AnyAttack && !player.IsKO;
            bool late = GorillaClock.time >= finishUntil || player.IsKO;
            keys = GorillaCommand.None; // no swinging at them while they stand there: the press is the finisher
            if (!go && !late) return;
            finishState = 2;
            bannerUntil = GorillaClock.time;
            // The tommy gun's draw takes a second: they stay on their feet, dazed, until the first shots hit them.
            rival.KnockOut(fall: !(go && (kind == GorillaFinisher.Kind.TommyGun || kind == GorillaFinisher.Kind.HydraulicSlam || kind == GorillaFinisher.Kind.CriticalMass || kind == GorillaFinisher.Kind.RoyalDrag || kind == GorillaFinisher.Kind.Trebuchet || kind == GorillaFinisher.Kind.WorldLap || kind == GorillaFinisher.Kind.StreetToss || kind == GorillaFinisher.Kind.Museum || kind == GorillaFinisher.Kind.Tower || kind == GorillaFinisher.Kind.Volcano || kind == GorillaFinisher.Kind.SeaWitch || kind == GorillaFinisher.Kind.Junkyard)));
            hitFlashUntil = GorillaClock.time + 0.5f;
            shakeSize = 0.16f;
            if (go && kind != null) GorillaFinisherFilm.TryPlay(player, rival); // the movie covers the blackout too
            else GorillaFinisherFilm.Stop();
            if (slowMo != null) StopCoroutine(slowMo);
            slowMo = StartCoroutine(go && kind != null ? LightsOut(rival, player, kind.Value) : KnockoutSlowMotion());
        }

        // ----- LIGHTS OUT: the arena goes black, then opens on the finisher like a film -----

        private float lightsOutAt = -1f;
        private Light[] dimmedLights;
        private float[] dimmedFrom;
        private Color ambSky, ambEquator, ambGround;
        private Light finisherSpot, finisherFace;
        /// How much of the arena's own light stays on during LIGHTS OUT, and the face light's strength.
        private const float HouseLights = 0.4f, HouseAmbient = 0.55f, FaceLight = 1.3f;
        private const float BlackIn = 0.12f, BlackHold = 0.4f, BlackOut = 0.55f;

        private System.Collections.IEnumerator LightsOut(GorillaFighter victim, GorillaFighter winner, GorillaFinisher.Kind kind)
        {
            slowMoDone = true;
            lightsOutAt = GorillaClock.unscaledTime;
            GorillaFinisherMusic.Begin(gameObject, kind, BlackIn + BlackHold + FinisherRealSeconds(kind));
            yield return GorillaClock.WaitReal(BlackIn);
            // In the dark: the house lights drop and one hard spotlight comes on over the two of them.
            Dim(winner, victim);
            yield return GorillaClock.WaitReal(BlackHold);
            yield return FinisherSlowMotion(victim, winner, kind);
            Undim();
        }

        /// About how long (wall clock) the finisher takes to reach its music's impact, given FinisherSlowMotion's
        /// slow start: knockoutSlowMotion for 60% of knockoutSlowSeconds, a 0.3 s ease up, then 0.85 speed.
        /// Only a first guess: GorillaFinisherMusic corrects it against the game clock as the finisher plays.
        private float FinisherRealSeconds(GorillaFinisher.Kind kind)
        {
            var cue = GorillaFinisher.MusicFor(kind);
            if (cue == null) return 0f;
            float slow = Mathf.Clamp(knockoutSlowMotion, 0.05f, 1f), slowReal = knockoutSlowSeconds * 0.6f;
            float game = cue.Value.impactGame, real = 0f;
            float g = Mathf.Min(game, slowReal * slow); real += g / slow; game -= g;
            float easeGame = 0.3f * (slow + 0.85f) * 0.5f;
            g = Mathf.Min(game, easeGame); real += g / easeGame * 0.3f; game -= g;
            return real + game / 0.85f;
        }

        private void Dim(GorillaFighter winner, GorillaFighter victim)
        {
            Undim();
#if UNITY_6000_0_OR_NEWER
            dimmedLights = Object.FindObjectsByType<Light>(); // the sort-mode overload is obsolete in Unity 6
#else
            dimmedLights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None); // the CI compile check (older Unity references)
#endif
            dimmedFrom = new float[dimmedLights.Length];
            // The house lights drop, but not so far that the fighters' faces go black (at 20% and 30% they did on phones).
            for (int i = 0; i < dimmedLights.Length; i++) { dimmedFrom[i] = dimmedLights[i].intensity; dimmedLights[i].intensity *= HouseLights; }
            ambSky = RenderSettings.ambientSkyColor; ambEquator = RenderSettings.ambientEquatorColor; ambGround = RenderSettings.ambientGroundColor;
            RenderSettings.ambientSkyColor = ambSky * HouseAmbient;
            RenderSettings.ambientEquatorColor = ambEquator * HouseAmbient;
            RenderSettings.ambientGroundColor = ambGround * HouseAmbient;
            Vector3 mid = (winner.transform.position + victim.transform.position) * 0.5f;
            var go = new GameObject("Finisher spotlight");
            go.transform.position = mid + Vector3.up * 6f * Mathf.Max(1f, winner.scale);
            go.transform.rotation = Quaternion.LookRotation(mid - go.transform.position);
            finisherSpot = go.AddComponent<Light>();
            finisherSpot.type = LightType.Spot;
            finisherSpot.spotAngle = 48f;
            finisherSpot.range = 14f;
            finisherSpot.intensity = 3.2f;
            finisherSpot.color = new Color(1f, 0.93f, 0.82f);
            finisherSpot.shadows = LightShadows.Soft;
            // Phones draw only one light per pixel (the dimmed sun took it), so this spot fell back to rough per-vertex
            // light and barely lit anyone: the finisher played in near darkness. Always drawn per pixel now.
            finisherSpot.renderMode = LightRenderMode.ForcePixel;

            // A soft key light from the camera's side, so the faces (under the gorilla's brow too) are never in shadow
            // from the overhead spot. It rides on the camera, so it follows every finisher's camera moves.
            if (cam != null)
            {
                var key = new GameObject("Finisher face light");
                key.transform.SetParent(cam.transform, false);
                key.transform.localPosition = new Vector3(0f, 0.6f, 0f);
                key.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);
                finisherFace = key.AddComponent<Light>();
                finisherFace.type = LightType.Spot;
                finisherFace.spotAngle = 70f;
                finisherFace.range = Vector3.Distance(cam.transform.position, mid) + 10f * Mathf.Max(1f, winner.scale);
                finisherFace.intensity = FaceLight;
                finisherFace.color = new Color(1f, 0.95f, 0.88f);
                finisherFace.shadows = LightShadows.None;
                finisherFace.renderMode = LightRenderMode.ForcePixel;
            }
        }

        private void Undim()
        {
            if (dimmedLights != null)
            {
                for (int i = 0; i < dimmedLights.Length; i++) if (dimmedLights[i] != null) dimmedLights[i].intensity = dimmedFrom[i];
                RenderSettings.ambientSkyColor = ambSky;
                RenderSettings.ambientEquatorColor = ambEquator;
                RenderSettings.ambientGroundColor = ambGround;
            }
            dimmedLights = null;
            if (finisherSpot != null) Destroy(finisherSpot.gameObject);
            finisherSpot = null;
            if (finisherFace != null) Destroy(finisherFace.gameObject);
            finisherFace = null;
        }

        /// How much of the screen each film bar covers right now (0 to 0.11), for the clip recorders, which
        /// film the camera only and miss what DrawLightsOut paints over it.
        public float LightsOutBars()
        {
            if (lightsOutAt < 0f || dimmedLights == null) return 0f;
            return 0.11f * Mathf.Clamp01((GorillaClock.unscaledTime - lightsOutAt - BlackIn) / 0.3f);
        }

        /// The blackout, then film bars top and bottom while the finisher plays.
        private void DrawLightsOut()
        {
            if (lightsOutAt < 0f) return;
            float t = GorillaClock.unscaledTime - lightsOutAt;
            float black = t < BlackIn ? t / BlackIn : t < BlackIn + BlackHold ? 1f : 1f - (t - BlackIn - BlackHold) / BlackOut;
            float bars = dimmedLights != null ? Mathf.Clamp01((t - BlackIn) / 0.3f) : 0f;
            float h = Screen.height * 0.11f * bars;
            GUI.color = Color.black;
            if (h > 0f)
            {
                GUI.DrawTexture(new Rect(0, 0, Screen.width, h), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0, Screen.height - h, Screen.width, h), Texture2D.whiteTexture);
            }
            if (black > 0f)
            {
                GUI.color = new Color(0f, 0f, 0f, Mathf.Clamp01(black));
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            }
            GUI.color = Color.white;
            if (dimmedLights == null && t > BlackIn + BlackHold) lightsOutAt = -1f; // all over
        }

        /// A new round or fight: nobody is waiting to be finished.
        private void ResetFinishThem()
        {
            finishState = 0;
            GorillaFinisherFilm.Stop();
            Undim();
            GorillaFinisherMusic.Stop();
            lightsOutAt = -1f;
            if (rival != null) rival.spareAtZero = false;
        }
    }
}
