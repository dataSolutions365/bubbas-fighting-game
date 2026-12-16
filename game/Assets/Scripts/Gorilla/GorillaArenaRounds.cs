using UnityEngine;

namespace Bubba.Gorilla
{
    /// Best of three: the first to win two rounds wins the match. After a round's knockout the
    /// arena fades out, both fighters are back on their marks (the one who was knocked out gets
    /// up off the mat into their stance), the announcer calls "Round two" and then "Fight!".
    /// Points, fighter XP and the shop only come once the whole match is won or lost, and the
    /// LIGHTS OUT finisher only plays on the knockout that wins the match.
    ///
    /// Also here: the announcer's voice ("Round one", "Final round", "Fight!") and the QUIT button
    /// (Esc on a keyboard) that pauses the fight and asks before leaving. Quitting reports nothing,
    /// so a quit fight earns no points.
    public partial class GorillaArena
    {
        [Header("Rounds")]
        [Tooltip("Rounds needed to win a match. 2 = best of three; 1 = a single round, as before.")]
        [Range(1, 3)] public int roundsToWin = 2;

        private int playerWins, rivalWins, roundNo = 1;
        private bool roundCounted, keepMatch;
        private float roundBreakAt = -1f, roundFadeAt = -1f;
        private const float RoundResultTime = 2.4f, RoundFadeTime = 0.35f, RoundReadyTime = 1.9f;

        // Editor clip only: keep best of three on while a test driver runs (the other checks use single rounds).
        private bool roundsUnderTest = false;

        /// The test drivers and recorders were written for single knockouts, so they keep one round.
        private int RoundsToWin => testDriver != null && !roundsUnderTest ? 1 : Mathf.Max(1, roundsToWin);
        private bool MultiRound => RoundsToWin > 1;

        /// This side wins the match if it takes this round.
        private bool MatchPoint(bool playerSide) => (playerSide ? playerWins : rivalWins) + (roundCounted ? 0 : 1) >= RoundsToWin;

        /// The fight is over and that knockout settled the whole match (not just a round).
        private bool MatchDecided => FightOver && MatchPoint(!PlayerBeaten);

        private bool FinalRound => MultiRound && playerWins == RoundsToWin - 1 && rivalWins == RoundsToWin - 1;
        private bool RoundBreak => FightOver && !MatchDecided;

        /// What shows (and what the announcer says) while nobody can move yet.
        private string ReadyText => !MultiRound ? "READY..." : FinalRound ? "FINAL ROUND" : $"ROUND {roundNo}";

        /// A brand-new match (not the next round of this one).
        private void ResetRounds()
        {
            playerWins = rivalWins = 0;
            roundNo = 1;
            roundCounted = false;
            roundBreakAt = roundFadeAt = -1f;
        }

        /// Called every frame of a fight, after the fighters have moved.
        private void RoundsTick()
        {
            if (FightOver && !roundCounted)
            {
                bool playerLost = PlayerBeaten;
                roundCounted = true;
                if (playerLost) rivalWins++; else playerWins++;
            }
            AnnounceFightWhenReady();
            if (!RoundBreak || slowMo != null) return;
            // The knockout's slow motion has played out: who took the round, then fade out and go again.
            if (roundBreakAt < 0f)
            {
                roundBreakAt = Time.time;
                banner = PlayerBeaten ? $"K.O.!  {rival.displayName.ToUpper()} TAKES ROUND {roundNo}" : $"YOU WIN ROUND {roundNo}!";
                bannerUntil = Time.time + RoundResultTime + RoundFadeTime;
            }
            if (roundFadeAt < 0f && Time.time - roundBreakAt > RoundResultTime) roundFadeAt = Time.unscaledTime;
            if (roundFadeAt >= 0f && Time.unscaledTime - roundFadeAt >= RoundFadeTime) NextRound();
        }

        /// Everyone back on their marks for the next round of the same match.
        private void NextRound()
        {
            bool playerLost = PlayerBeaten;
            roundNo++;
            roundCounted = false;
            roundBreakAt = -1f;
            keepMatch = true;
            try { Restart(); }
            finally { keepMatch = false; }
            // The one who was knocked out gets up off the mat into their stance while the round is called.
            var loser = playerLost ? player : rival;
            if (loser != null) loser.StandUp();
        }

        /// The black fade between rounds: out, then (once the next round is set up) back in.
        private void DrawRoundFade()
        {
            if (roundFadeAt < 0f) return;
            float t = Time.unscaledTime - roundFadeAt;
            float a = t < RoundFadeTime ? t / RoundFadeTime : 1f - (t - RoundFadeTime) / 0.45f;
            if (a <= 0f && t > RoundFadeTime) { roundFadeAt = -1f; return; }
            GUI.color = new Color(0f, 0f, 0f, Mathf.Clamp01(a));
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        // ----- Round wins under the health bars -----

        private static Texture2D roundDot;

        private static Texture2D RoundDot()
        {
            if (roundDot != null) return roundDot;
            const int n = 32;
            roundDot = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2(x - n / 2f + 0.5f, y - n / 2f + 0.5f).magnitude;
                    roundDot.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(n / 2f - d)));
                }
            roundDot.Apply();
            return roundDot;
        }

        /// One dot per round needed, at the inside end of each health bar; gold for each round won.
        private void RoundDots(float w, float s)
        {
            if (!MultiRound || player == null || rival == null) return;
            float size = 14 * s, gap = 5 * s, y = 49 * s;
            for (int side = 0; side < 2; side++)
            {
                int won = side == 0 ? playerWins : rivalWins;
                for (int i = 0; i < RoundsToWin; i++)
                {
                    // The first round won sits nearest the middle of the screen.
                    float x = side == 0 ? 20 * s + w * 0.4f - (i + 1) * (size + gap) + gap : w - 20 * s - w * 0.4f + i * (size + gap);
                    var r = new Rect(x, y, size, size);
                    GUI.color = new Color(0f, 0f, 0f, 0.7f);
                    GUI.DrawTexture(r, RoundDot());
                    var inner = new Rect(r.x + 2 * s, r.y + 2 * s, r.width - 4 * s, r.height - 4 * s);
                    GUI.color = i < won ? new Color(1f, 0.8f, 0.15f) : new Color(0.32f, 0.32f, 0.36f, 0.9f);
                    GUI.DrawTexture(inner, RoundDot());
                }
            }
            GUI.color = Color.white;
        }

        // ----- The announcer -----

        private AudioSource announcer;
        private bool fightCallDue;
        /// Set by the clip recorder: each line the announcer says, with the time it was said.
        private System.Action<string> announced = null;

        private void Announce(string line)
        {
            announced?.Invoke(line);
            var clip = Resources.Load<AudioClip>("Sfx/Announcer/" + line);
            if (clip == null) return;
            if (announcer == null)
            {
                announcer = gameObject.AddComponent<AudioSource>();
                announcer.playOnAwake = false;
                announcer.spatialBlend = 0f;
                announcer.ignoreListenerPause = false;
            }
            announcer.Stop();
            announcer.PlayOneShot(clip, 1f);
        }

        /// READY... / ROUND 2: the announcer calls the round now and "Fight!" the moment it starts.
        private void AnnounceRound()
        {
            if (Readying) Announce(!MultiRound ? "ready" : FinalRound ? "final_round" : "round" + Mathf.Clamp(roundNo, 1, 3));
            fightCallDue = true;
            AnnounceFightWhenReady();
        }

        private void AnnounceFightWhenReady()
        {
            if (!fightCallDue || Readying) return;
            fightCallDue = false;
            Announce("fight");
        }

        // ----- QUIT: pause the fight and ask before leaving -----

        private bool quitAsking;
        private float quitTimeScale = 1f;

        /// The QUIT button shows while the fight is on (after it, the REMATCH and MENU buttons take over).
        private bool QuitAllowed => !selecting && !ShowingTower && player != null && rival != null && !FightOver && slowMo == null && superWho == null && lightsOutAt < 0f && roundFadeAt < 0f;

        /// Runs at the top of a fight's Update. True while the quit question is up (the fight is paused).
        private bool QuitTick()
        {
            if (!quitAsking)
            {
                if (QuitAllowed && Key(KeyCode.Escape, true)) AskQuit();
                return quitAsking;
            }
            if (Key(KeyCode.Escape, true)) KeepFighting();
            else if (Key(KeyCode.Return, true)) QuitFight();
            return quitAsking;
        }

        private void AskQuit()
        {
            quitAsking = true;
            quitTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            AudioListener.pause = true;
        }

        private void KeepFighting()
        {
            quitAsking = false;
            Time.timeScale = quitTimeScale;
            AudioListener.pause = false;
        }

        /// Back to the select screen. Nothing is reported, so a quit fight earns no points.
        private void QuitFight()
        {
            KeepFighting();
            ResetRounds();
            fightCallDue = false;
            selecting = true;
            EndSlowMotion();
            if (arenaPick != homeArena) GoToArena(homeArena);
        }

        private void QuitGui(float w, float s)
        {
            var button = new GUIStyle(GUI.skin.button) { fontSize = (int)(15 * s), fontStyle = FontStyle.Bold };
            if (!quitAsking)
            {
                if (!QuitAllowed) return;
                float bw = 84 * s, bh = 30 * s;
                if (GUI.Button(new Rect((w - bw) / 2f, 18 * s, bw, bh), touch.Active ? "QUIT" : "QUIT (Esc)", button)) AskQuit();
                return;
            }
            // The question, over a dimmed, paused fight.
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(0, 0, w, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            float pw = Mathf.Min(460 * s, w * 0.9f), ph = 190 * s;
            var panel = new Rect((w - pw) / 2f, (Screen.height - ph) / 2f, pw, ph);
            GUI.Box(panel, "");
            GUI.Box(panel, "");
            var title = new GUIStyle(GUI.skin.label) { fontSize = (int)(28 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            var note = new GUIStyle(GUI.skin.label) { fontSize = (int)(15 * s), alignment = TextAnchor.MiddleCenter, wordWrap = true };
            GUI.Label(new Rect(panel.x, panel.y + 14 * s, pw, 40 * s), "QUIT THIS FIGHT?", title);
            GUI.Label(new Rect(panel.x + 16 * s, panel.y + 56 * s, pw - 32 * s, 44 * s), "You'll go back to the select screen. A quit fight earns no points.", note);
            var big = new GUIStyle(button) { fontSize = (int)(18 * s) };
            float bw2 = (pw - 48 * s) / 2f, by = panel.yMax - 66 * s;
            if (GUI.Button(new Rect(panel.x + 16 * s, by, bw2, 50 * s), touch.Active ? "KEEP FIGHTING" : "KEEP FIGHTING (Esc)", big)) KeepFighting();
            GUI.color = new Color(1f, 0.55f, 0.5f);
            if (GUI.Button(new Rect(panel.xMax - 16 * s - bw2, by, bw2, 50 * s), touch.Active ? "QUIT" : "QUIT (Enter)", big)) QuitFight();
            GUI.color = Color.white;
        }
    }
}
