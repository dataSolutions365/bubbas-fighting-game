using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Best of three: the first to win two rounds wins the match. After a round's knockout the
    /// arena fades out, both fighters are back on their marks (the one who was knocked out gets
    /// up off the mat into their stance), the announcer calls "Round two" and then "Fight!".
    /// Points, fighter XP and the shop only come once the whole match is won or lost, and the
    /// LIGHTS OUT finisher only plays on the knockout that wins the match.
    ///
    /// Also here: the announcer's voice ("Round one", "Final round", "Fight!") and the PAUSE button
    /// (Esc on a keyboard): Resume, Moves (the fighter's moves list) and Quit, which asks before leaving. Quitting reports nothing,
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
                roundBreakAt = GorillaClock.time;
                banner = MineBeaten ? $"K.O.!  {Mine.opponent.displayName.ToUpper()} TAKES ROUND {roundNo}" : $"YOU WIN ROUND {roundNo}!";
                bannerUntil = GorillaClock.time + RoundResultTime + RoundFadeTime;
            }
            if (roundFadeAt < 0f && GorillaClock.time - roundBreakAt > RoundResultTime) roundFadeAt = GorillaClock.unscaledTime;
            if (roundFadeAt >= 0f && GorillaClock.unscaledTime - roundFadeAt >= RoundFadeTime) NextRound();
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

        /// Each fighter's power meter as the round ends, by side and fighter (tag team rebuilds the fighters).
        private List<(bool playerSide, string id, float special)> MetersNow()
        {
            var list = new List<(bool, string, float)>();
            void Add(GorillaFighter f, bool side) { if (f != null) list.Add((side, f.fighterId, f.Special)); }
            Add(player, true); Add(playerMate, true); Add(rival, false); Add(rivalMate, false);
            return list;
        }

        /// Puts the meters from MetersNow back on the fighters of the next round.
        private void GiveMetersBack(List<(bool playerSide, string id, float special)> meters)
        {
            if (meters == null) return;
            void Give(GorillaFighter f, bool side)
            {
                if (f == null) return;
                foreach (var m in meters)
                    if (m.playerSide == side && m.id == f.fighterId) { f.KeepSpecial(m.special); return; }
            }
            Give(player, true); Give(playerMate, true); Give(rival, false); Give(rivalMate, false);
        }

        /// The black fade between rounds: out, then (once the next round is set up) back in.
        private void DrawRoundFade()
        {
            if (roundFadeAt < 0f) return;
            float t = GorillaClock.unscaledTime - roundFadeAt;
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

        // ----- PAUSE: Resume, Moves (what your fighter can do), Quit (asks first) -----

        private bool quitAsking;              // the pause menu is up (the fight is frozen)
        private int pausePage;                // 0 the menu, 1 the moves list, 2 "quit this fight?"
        private float quitTimeScale = 1f;
        private Vector2 movesScroll;

        /// The PAUSE button shows while the fight is on (after it, the REMATCH and MENU buttons take over).
        private bool QuitAllowed => !selecting && !demoing && !OnlineFight && !Versusing && !ShowingTower && player != null && rival != null && !FightOver && slowMo == null && superWho == null && lightsOutAt < 0f && roundFadeAt < 0f;

        /// Runs at the top of a fight's Update. True while the pause menu is up.
        private bool QuitTick()
        {
            if (!quitAsking)
            {
                if (QuitAllowed && (Key(KeyCode.Escape, true) || Key(KeyCode.Backspace, true))) AskQuit();
                return quitAsking;
            }
            if (Key(KeyCode.Escape, true) || Key(KeyCode.Backspace, true)) { if (pausePage == 0) KeepFighting(); else pausePage = 0; }
            else if (pausePage == 0 && Key(KeyCode.J, true)) pausePage = 1;
            else if (pausePage == 0 && Key(KeyCode.Q, true)) pausePage = 2;
            else if (pausePage == 2 && Key(KeyCode.Return, true)) QuitFight();
            return quitAsking;
        }

        /// Pauses the fight and opens the menu.
        private void AskQuit()
        {
            quitAsking = true;
            pausePage = 0;
            movesScroll = Vector2.zero;
            quitTimeScale = GorillaClock.timeScale;
            GorillaClock.timeScale = 0f;
            AudioListener.pause = true;
        }

        private void ShowMoves() => pausePage = 1;
        private void ConfirmQuit() => pausePage = 2;

        /// Back to the fight.
        private void KeepFighting()
        {
            quitAsking = false;
            pausePage = 0;
            GorillaClock.timeScale = quitTimeScale;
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

        /// The fighter's own moves, for the pause menu: (what to press, what it does).
        private System.Collections.Generic.List<(string, string)> MovesList(GorillaFighter f)
        {
            bool phone = touch.Active;
            var list = new System.Collections.Generic.List<(string, string)>();
            string N(GorillaFighter.Signature sig) => GorillaFighter.SignatureName(sig);
            if (phone)
            {
                list.Add(("JOYSTICK", "Left thumb: walk. Up jumps (up-left / up-right jumps that way, even over them)"));
                list.Add(("JOYSTICK DOWN", "Duck under high punches and kicks"));
                list.Add(("HOLD AWAY", "Hold the joystick away from them to block"));
                list.Add(("PUNCH", "Tap again for a combo: jab, cross, hook"));
                list.Add(("KICK", "Tap again for a combo"));
                list.Add(("POWER", "Big punch; after two punches it's an uppercut"));
                list.Add(("GRAB", "Goes through a block. Then THROW, or joystick + THROW to fling them"));
                if (f.weapon != null) list.Add(("HAMMER", "Swing your weapon"));
                list.Add(("ITEM", "Shows when something is in reach: pick it up, tap again to throw"));
                list.Add(("GRABBED?", "Tap PUNCH fast to break free"));
            }
            else
            {
                list.Add(("A / D", "Walk.  W jumps (W + A/D jumps that way, even over them)"));
                list.Add(("hold S", "Duck under high punches and kicks"));
                list.Add(("hold back", "Block (or Shift)"));
                list.Add(("J", "Punch. Keep tapping: jab, cross, hook"));
                list.Add(("K", "Kick. Keep tapping for a combo"));
                list.Add(("U", "Power punch; after two punches it's an uppercut"));
                list.Add(("F + J / F + K", "Body punch / low kick, then F+K again for a sweep"));
                list.Add(("O", "Grab (goes through a block). Then O throw, A/D + O fling, J ground punches"));
                if (f.weapon != null) list.Add(("H", "Swing your weapon"));
                list.Add(("L / I", "Charge in and punch / flip kick"));
                list.Add(("E", "Pick up a hammer, brick, rock or snowball; E again throws it"));
                list.Add(("GRABBED?", "Mash J to break free"));
            }
            list.Add(("", "SPECIALS  (fill the gold meter by landing hits)"));
            if (f.signature != GorillaFighter.Signature.None) list.Add((phone ? N(f.signature).ToUpper() : "Q", N(f.signature) + " (1 bar)"));
            if (f.ultimate != GorillaFighter.Signature.None) list.Add((phone ? N(f.ultimate).ToUpper() : "G", N(f.ultimate) + " (2 bars)"));
            for (int i = 0; i < f.specials.Length && i < 2; i++)
                if (f.specials[i] != null)
                {
                    int bars = GorillaFighter.BarsFor(f.specials[i]);
                    list.Add((phone ? f.specials[i].displayName.ToUpper() : (i + 1).ToString(), $"{f.specials[i].displayName} ({bars} bar{(bars > 1 ? "s" : "")})"));
                }
            if (f.superMove != GorillaFighter.Signature.None) list.Add((phone ? "SUPER!" : "V", N(f.superMove) + " (full meter)"));
            if (GorillaFinisher.For(f) != null)
                list.Add(("LIGHTS OUT", phone ? "Win the last round: they stand there dazed. Tap PUNCH fast for your finisher"
                                               : "Win the last round: they stand there dazed. Press J fast for your finisher"));
            list.Add(("", "Special buttons light up once the meter has enough bars."));
            return list;
        }

        private void QuitGui(float w, float s)
        {
            var button = new GUIStyle(GUI.skin.button) { fontSize = (int)(15 * s), fontStyle = FontStyle.Bold };
            if (!quitAsking)
            {
                if (!QuitAllowed) return;
                float bw = (touch.Active ? 92 : 110) * s, bh = 30 * s;
                if (GUI.Button(new Rect((w - bw) / 2f, 18 * s, bw, bh), touch.Active ? "II  PAUSE" : "II  PAUSE (Esc)", button)) AskQuit();
                return;
            }
            float h = Screen.height;
            // A dimmed, frozen fight behind the menu.
            GUI.color = new Color(0f, 0f, 0f, 0.65f);
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
            var title = new GUIStyle(GUI.skin.label) { fontSize = (int)(28 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            var note = new GUIStyle(GUI.skin.label) { fontSize = (int)(15 * s), alignment = TextAnchor.MiddleCenter, wordWrap = true };
            var big = new GUIStyle(button) { fontSize = (int)(18 * s), wordWrap = false, clipping = TextClipping.Overflow };

            if (pausePage == 1)
            {
                // The moves list: scrolls if it's taller than the screen.
                float pw = Mathf.Min(720 * s, w * 0.94f), ph = h * 0.9f;
                var panel = new Rect((w - pw) / 2f, (h - ph) / 2f, pw, ph);
                GUI.Box(panel, ""); GUI.Box(panel, "");
                GUI.Label(new Rect(panel.x, panel.y + 6 * s, pw, 36 * s), $"{player.displayName.ToUpper()}'S MOVES", title);
                var moves = MovesList(player);
                float rowH = 24 * s, keyW = Mathf.Min(170 * s, pw * 0.32f);
                var keyStyle = new GUIStyle(GUI.skin.label) { fontSize = (int)(14 * s), fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Clip };
                keyStyle.normal.textColor = new Color(1f, 0.82f, 0.2f);
                var what = new GUIStyle(GUI.skin.label) { fontSize = (int)(14 * s), wordWrap = false, clipping = TextClipping.Clip };
                var head = new GUIStyle(what) { fontStyle = FontStyle.Bold };
                var view = new Rect(panel.x + 10 * s, panel.y + 46 * s, pw - 20 * s, ph - 46 * s - 62 * s);
                var content = new Rect(0, 0, view.width - 20 * s, rowH * moves.Count);
                movesScroll = GUI.BeginScrollView(view, movesScroll, content);
                for (int i = 0; i < moves.Count; i++)
                {
                    var (key, desc) = moves[i];
                    if (key == "") { GUI.Label(new Rect(4 * s, i * rowH, content.width, rowH), desc, head); continue; }
                    GUI.Label(new Rect(4 * s, i * rowH, keyW, rowH), key, keyStyle);
                    GUI.Label(new Rect(keyW + 8 * s, i * rowH, content.width - keyW - 8 * s, rowH), desc, what);
                }
                GUI.EndScrollView();
                float bw = Mathf.Min(260 * s, pw - 32 * s);
                if (GUI.Button(new Rect(panel.x + (pw - bw) / 2f, panel.yMax - 56 * s, bw, 46 * s), touch.Active ? "BACK" : "BACK (Esc)", big)) pausePage = 0;
                return;
            }

            if (pausePage == 2)
            {
                float pw = Mathf.Min(520 * s, w * 0.9f), ph = 190 * s;
                var panel = new Rect((w - pw) / 2f, (h - ph) / 2f, pw, ph);
                GUI.Box(panel, ""); GUI.Box(panel, "");
                GUI.Label(new Rect(panel.x, panel.y + 14 * s, pw, 40 * s), "QUIT THIS FIGHT?", title);
                GUI.Label(new Rect(panel.x + 16 * s, panel.y + 56 * s, pw - 32 * s, 44 * s), "You'll go back to the select screen. A quit fight earns no points.", note);
                float bw2 = (pw - 48 * s) / 2f, by = panel.yMax - 66 * s;
                if (GUI.Button(new Rect(panel.x + 16 * s, by, bw2, 50 * s), touch.Active ? "BACK" : "BACK (Esc)", big)) pausePage = 0;
                GUI.color = new Color(1f, 0.55f, 0.5f);
                if (GUI.Button(new Rect(panel.xMax - 16 * s - bw2, by, bw2, 50 * s), touch.Active ? "QUIT" : "QUIT (Enter)", big)) QuitFight();
                GUI.color = Color.white;
                return;
            }

            // The menu.
            {
                float pw = Mathf.Min(380 * s, w * 0.9f), bh = 52 * s, gap = 12 * s, ph = 70 * s + 3 * (bh + gap) + 8 * s;
                var panel = new Rect((w - pw) / 2f, (h - ph) / 2f, pw, ph);
                GUI.Box(panel, ""); GUI.Box(panel, "");
                GUI.Label(new Rect(panel.x, panel.y + 12 * s, pw, 40 * s), "PAUSED", title);
                float bx = panel.x + 24 * s, bw = pw - 48 * s, y = panel.y + 66 * s;
                if (GUI.Button(new Rect(bx, y, bw, bh), touch.Active ? "RESUME" : "RESUME (Esc)", big)) KeepFighting();
                y += bh + gap;
                if (GUI.Button(new Rect(bx, y, bw, bh), touch.Active ? "MOVES" : "MOVES (J)", big)) ShowMoves();
                y += bh + gap;
                GUI.color = new Color(1f, 0.55f, 0.5f);
                if (GUI.Button(new Rect(bx, y, bw, bh), touch.Active ? "QUIT FIGHT" : "QUIT FIGHT (Q)", big)) ConfirmQuit();
                GUI.color = Color.white;
            }
        }
    }
}
