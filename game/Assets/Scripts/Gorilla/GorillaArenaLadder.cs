using System.Linq;
using Bubba.Backend;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Ladder mode (fight every other fighter in a row, the boss last), locked
    /// fighters you buy with points, and the account bar on the select screen.
    public partial class GorillaArena
    {
        [Tooltip("Ladder: fight through the whole roster, one after another, the boss last.")]
        public bool ladderMode;
        /// The ladder's fights from the bottom up: one rival per rung, or two in tag team.
        private int[][] ladderOrder = new int[0][];
        private int ladderRung;

        private GameSession Session => GameSession.Instance;

        /// The first fighter of your team (your fighter, or both in tag team) you haven't bought yet.
        private FighterDef LockedDef => Session == null ? null : PlayerTeam.Select(i => roster[i]).FirstOrDefault(d => !Session.Unlocked(d.fighterId));
        private bool PlayerLocked => LockedDef != null;

        private CatalogAbility UnlockItem(FighterDef def) =>
            Session?.FindAbility(ShopCatalog.FighterItem(def.fighterId)) ?? ShopCatalog.All().FirstOrDefault(a => a.id == ShopCatalog.FighterItem(def.fighterId));

        /// The others in roster order, with the boss saved for last.
        private int[][] LadderFor(int me) =>
            Enumerable.Range(0, roster.Length).Where(i => i != me)
                .OrderBy(i => roster[i].fighterId == "megaton" ? 2 : roster[i].role == "BOSS" ? 1 : 0).ThenBy(i => i).Select(i => new[] { i }).ToArray();

        [Tooltip("Tag team ladder: at most this many teams to beat, however big the roster gets.")]
        public int tagLadderRungs = 6;

        /// The tag team ladder: rival teams from the weakest to the strongest, teams with the boss last.
        /// Every pair of fighters (except your own pair) can be a team. With a big roster it keeps
        /// tagLadderRungs of them, spread from easy to hard, and always ends on the toughest team.
        private int[][] TagLadderFor(int lead, int partner)
        {
            float Score(int i) => roster[i].statPower + roster[i].statSpeed + roster[i].statToughness + roster[i].statReach + roster[i].maxHealth * 0.05f;
            bool Boss(int i) => roster[i].role == "BOSS";
            var teams = new System.Collections.Generic.List<int[]>();
            for (int i = 0; i < roster.Length; i++)
                for (int j = i + 1; j < roster.Length; j++)
                {
                    if ((i == lead && j == partner) || (i == partner && j == lead)) continue;
                    // The weaker one starts, so the bigger name comes in as the partner.
                    teams.Add(Score(i) <= Score(j) ? new[] { i, j } : new[] { j, i });
                }
            var sorted = teams.OrderBy(t => t.Any(Boss) ? 1 : 0).ThenBy(t => Score(t[0]) + Score(t[1])).ThenBy(t => t[0]).ToList();
            int keep = Mathf.Max(1, tagLadderRungs);
            if (sorted.Count <= keep) return sorted.ToArray();
            // Spread the picks from the easiest team to the hardest.
            return Enumerable.Range(0, keep).Select(k => sorted[Mathf.RoundToInt(k * (sorted.Count - 1) / (float)(keep - 1))]).Distinct().ToArray();
        }

        /// The ladder for the team picked on the select screen.
        private int[][] CurrentLadder() => tagMode && roster.Length >= 2 ? TagLadderFor(playerPick, playerPartner) : LadderFor(playerPick);

        private string RungName(int[] rung) => TeamName(rung);

        private bool InLadder => ladderMode && ladderOrder.Length > 0;
        private bool WonThisFight => player != null && rival != null && RivalBeaten && !PlayerBeaten;
        private bool LadderFinished => InLadder && WonThisFight && ladderRung >= ladderOrder.Length - 1;

        /// FIGHT on the select screen: buys a locked fighter first, sets up the ladder if picked.
        private void TryStartFight()
        {
            if (PlayerLocked)
            {
                var item = UnlockItem(LockedDef);
                if (item != null && Session.Ready && !Session.Busy) _ = Session.Buy(item.id);
                return;
            }
            if (tagMode) playerPartner = FixPartner(playerPick, playerPartner);
            if (ladderMode)
            {
                ladderOrder = CurrentLadder();
                ladderRung = 0;
                if (ladderOrder.Length > 0)
                {
                    PickRung(0);
                    selecting = false;
                    ShowTower(-1, 0); // climb onto the first rung, then fight
                    return;
                }
            }
            else ladderOrder = new int[0][];
            if (tagMode) rivalPartner = FixPartner(rivalPick, rivalPartner);
            StartFight();
        }

        /// The rival (and in tag team its partner) on this rung of the ladder.
        private void PickRung(int rung)
        {
            var team = ladderOrder[rung];
            rivalPick = team[0];
            if (team.Length > 1) rivalPartner = team[1];
        }

        /// R / REMATCH after a fight. In the ladder a win moves on to the next fighter.
        private void Rematch()
        {
            if (InLadder && WonThisFight)
            {
                EndSlowMotion();
                if (arenaPick != homeArena) GoToArena(homeArena);
                // Slide up the tower to the next fighter (or to the trophy at the top).
                ShowTower(ladderRung, ladderRung + 1);
                return;
            }
            Restart();
        }

        private string RematchLabel => !InLadder ? "REMATCH" : LadderFinished ? "GET\nTROPHY!" : WonThisFight ? "NEXT\nFIGHT" : "TRY\nAGAIN";

        /// The big words after a knockout.
        private string KnockoutText()
        {
            string key = touch.Active ? "" : "  Press R";
            if (OnlineFight) return MineBeaten ? "K.O.!" : "YOU WIN!";
            if (!InLadder) return (PlayerBeaten ? "K.O.!" + MatchScore : "YOU WIN" + MatchScore + "!") + key;
            if (LadderFinished) return (tagMode ? "TAG TEAM CHAMPIONS!" : "LADDER CHAMPION!") + key;
            if (WonThisFight) return $"YOU WIN!  Next: {RungName(ladderOrder[ladderRung + 1])}" + key;
            return $"K.O.!  Try {RungName(ladderOrder[ladderRung])} again" + key;
        }

        /// " 2-1" after a best of three (empty for a single round).
        private string MatchScore => MultiRound ? $" {playerWins}-{rivalWins}" : "";

        /// "FIGHT!", or which fight of the ladder this is.
        private string FightBanner => InLadder ? $"{(tagMode ? "TAG " : "")}FIGHT {ladderRung + 1} OF {ladderOrder.Length}!" : tagMode ? "TAG TEAM FIGHT!" : "FIGHT!";

        private string FightButtonText()
        {
            if (PlayerLocked)
            {
                var def = LockedDef;
                var item = UnlockItem(def);
                return tagMode ? $"UNLOCK {def.displayName.ToUpper()}: {item?.cost ?? 0}" : $"UNLOCK FOR {item?.cost ?? 0} PTS";
            }
            if (tagMode) return ladderMode ? "START TAG LADDER" : "TAG FIGHT!";
            return ladderMode ? "START LADDER" : "FIGHT!";
        }

        /// A padlock and price on fighters you haven't bought.
        private void LockTag(Rect pic, FighterDef def, float s, GUIStyle name)
        {
            if (Session == null || Session.Unlocked(def.fighterId)) return;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(pic, Texture2D.whiteTexture);
            GUI.color = Color.white;
            var tag = new GUIStyle(name) { fontSize = (int)(13 * s), wordWrap = true };
            tag.normal.textColor = new Color(1f, 0.85f, 0.2f);
            GUI.Label(pic, $"LOCKED\n{UnlockItem(def)?.cost ?? 0} pts", tag);
        }

        /// The ladder's fights as a small tower (boss at the top), in place of the rival picker.
        /// Returns where it ends.
        private float LadderList(Rect area, float s)
        {
            var order = CurrentLadder();
            // Short enough that the arenas and the FIGHT button still fit under it.
            float room = Screen.height - 214 * s - area.y - 58 * s;
            float rungH = Mathf.Max(26 * s, Mathf.Min(78 * s, (Screen.height * 0.5f) / (order.Length + 1), room / (order.Length + 1)));
            var box = new Rect(area.x, area.y, area.width, rungH * (order.Length + 1) + 10 * s);
            DrawTower(box, order, -1, -1, -1f, rungH, s, false);
            var note = new GUIStyle(GUI.skin.label) { fontSize = (int)(15 * s), wordWrap = true, alignment = TextAnchor.UpperCenter };
            GUI.Label(new Rect(area.x, box.yMax + 4 * s, area.width, 44 * s), tagMode ? "Beat each team to climb. Lose and you can try that team again." : "Beat each fighter to climb. Lose and you can try that fighter again.", note);
            return box.yMax + 48 * s;
        }

        // ----- The ladder tower between fights -----

        private const float TowerSeconds = 4f;
        private float towerStart = -1f;
        private int towerFrom, towerTo;
        private bool ShowingTower => towerStart >= 0f;

        /// from/to: rungs (-1 = the ground, ladderOrder.Length = the trophy at the top).
        private void ShowTower(int from, int to)
        {
            towerFrom = from;
            towerTo = to;
            towerStart = GorillaClock.time;
            if (portraits == null) MakePortraits();
        }

        private void FinishTower(bool openTrophyCase = false)
        {
            towerStart = -1f;
            if (towerTo >= ladderOrder.Length)
            {
                // Champion: back to Choose Your Fighter, or to the Trophy Case to see the new trophy.
                ladderOrder = new int[0][];
                selecting = true;
                if (openTrophyCase) OpenTrophyCase();
                return;
            }
            ladderRung = towerTo;
            PickRung(ladderRung);
            StartFight();
        }

        /// Full screen: the tower, your fighter sliding up to the next rung, and who you fight next.
        private void LadderTowerScreen(float s)
        {
            float w = Screen.width, h = Screen.height;
            if (touch.Active) s *= 1.15f;
            GUI.color = new Color(0.02f, 0.02f, 0.05f, 0.88f);
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
            var title = new GUIStyle(GUI.skin.label) { fontSize = (int)(40 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            title.normal.textColor = new Color(1f, 0.85f, 0.2f);
            bool champion = towerTo >= ladderOrder.Length;
            GUI.Label(new Rect(0, 8 * s, w, 50 * s), champion ? (tagMode ? "TAG TEAM CHAMPIONS!" : "LADDER CHAMPION!") : tagMode ? "TAG TEAM LADDER" : "LADDER", title);

            float t = Mathf.Clamp01((GorillaClock.time - towerStart - 0.6f) / 1.4f);
            t = t * t * (3f - 2f * t); // ease in and out
            float at = Mathf.Lerp(towerFrom, towerTo, t);
            float boxH = h - 64 * s - 100 * s;
            // The whole ladder fits on the screen, phones too.
            float rungH = Mathf.Min(boxH / (ladderOrder.Length + 2.2f), 150 * s);
            float towerW = Mathf.Min(560 * s, w * 0.7f);
            var box = new Rect((w - towerW) / 2f, 64 * s, towerW, boxH);
            GUI.BeginGroup(box);
            DrawTower(new Rect(0, 0, box.width, box.height), ladderOrder, towerTo, at, at, rungH, s, true);
            GUI.EndGroup();

            var big = new GUIStyle(GUI.skin.label) { fontSize = (int)(28 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            big.normal.textColor = Color.white;
            string next = champion ? $"You beat them all with {TeamName(PlayerTeam)}!"
                : $"NEXT: {RungName(ladderOrder[towerTo])}   (fight {towerTo + 1} of {ladderOrder.Length})";
            if (champion && GorillaClock.time - towerStart >= TrophyPopAt)
            {
                // The trophy pops up over the tower, with its own buttons.
                TrophyCelebration(s);
                if (ChampionButtons(s, out bool openCase)) FinishTower(openCase);
                return;
            }
            GUI.Label(new Rect(0, h - 92 * s, w, 40 * s), next, big);
            var button = new GUIStyle(GUI.skin.button) { fontSize = (int)(22 * s), fontStyle = FontStyle.Bold };
            GUI.backgroundColor = new Color(0.9f, 0.2f, 0.15f);
            if (GUI.Button(new Rect(w / 2f - 110 * s, h - 50 * s, 220 * s, 44 * s), champion ? "DONE" : (touch.Active ? "FIGHT!" : "FIGHT!  (Enter)"), button)) FinishTower();
            GUI.backgroundColor = Color.white;
        }

        /// Draws the ladder: rails, one rung per fighter from the bottom up, a trophy on top
        /// (big version only), and your fighter's token at rung "token" (fractions slide).
        /// focus: the rung kept in the middle of the area (-1 = fit everything, from the bottom).
        private void DrawTower(Rect area, int[][] order, int next, float focus, float token, float rungH, float s, bool big)
        {
            int rungs = order.Length + (big ? 1 : 0);
            float cx = area.x + area.width / 2f;
            // Where rung i sits on screen (rung 0 lowest).
            // The whole ladder fits: stand it on the floor. Too tall: keep the focus rung in the middle.
            float tall = (rungs + 1) * rungH;
            float baseY = !big || tall <= area.height
                ? area.yMax - rungH * (big ? 1.1f : 0.5f) - 5 * s
                : area.y + area.height * 0.55f + focus * rungH;
            float Y(float i) => baseY - i * rungH;

            // Rails and rungs, so it reads as a ladder.
            var wood = new Color(0.55f, 0.36f, 0.16f, 0.95f);
            float railX = Mathf.Min(area.width * 0.47f, big ? 260 * s : 200 * s);
            float top = Mathf.Max(area.y, Y(rungs - 0.5f)), bottom = Mathf.Min(area.yMax, Y(-0.6f));
            if (bottom > top)
            {
                Fill(new Rect(cx - railX - 4 * s, top, 8 * s, bottom - top), wood);
                Fill(new Rect(cx + railX - 4 * s, top, 8 * s, bottom - top), wood);
            }
            for (int i = -1; i < rungs; i++)
            {
                float y = Y(i + 0.5f);
                if (y > area.y && y < area.yMax) Fill(new Rect(cx - railX, y - 3 * s, railX * 2f, 6 * s), wood);
            }

            float icon = rungH * 0.72f;
            var name = new GUIStyle(GUI.skin.label) { fontSize = (int)(Mathf.Max(11f, rungH * 0.17f)), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Overflow };
            int nameSize = name.fontSize;
            var tag = new GUIStyle(name) { fontSize = (int)(Mathf.Max(9f, rungH * 0.13f)), alignment = TextAnchor.MiddleCenter };
            for (int i = 0; i < rungs; i++)
            {
                float y = Y(i);
                if (y < area.y - rungH || y > area.yMax + rungH) continue;
                var r = new Rect(cx - icon * 0.8f, y - icon / 2f, icon, icon);
                if (i == order.Length)
                {
                    // The trophy at the top, glowing.
                    DrawRays(r.center, icon * 0.9f, 1f);
                    DrawTrophy(new Rect(r.x - icon * 0.1f, r.y - icon * 0.15f, icon * 1.2f, icon * 1.3f));
                    continue;
                }
                var team = order[i];
                bool beaten = next >= 0 && i < next;
                bool isNext = i == next;
                bool boss = team.Any(f => roster[f].role == "BOSS");
                float pulse = isNext ? 0.5f + 0.5f * Mathf.Sin(GorillaClock.time * 6f) : 0f;
                // One picture per fighter; a tag team's two sit side by side, ending where a single one does.
                float each = team.Length > 1 ? icon * 0.82f : icon, gap = 6 * s;
                float left = r.xMax - team.Length * each - (team.Length - 1) * gap;
                for (int k = 0; k < team.Length; k++)
                {
                    int f = team[k];
                    var pic = new Rect(left + k * (each + gap), y - each / 2f, each, each);
                    Fill(new Rect(pic.x - 4 * s, pic.y - 4 * s, pic.width + 8 * s, pic.height + 8 * s),
                        isNext ? Color.Lerp(new Color(1f, 0.6f, 0.1f), new Color(1f, 0.95f, 0.4f), pulse) : roster[f].role == "BOSS" ? new Color(0.75f, 0.1f, 0.08f) : new Color(0.3f, 0.3f, 0.34f));
                    Fill(pic, new Color(0.07f, 0.07f, 0.09f, 1f));
                    var tex = portraits != null && f < portraits.Length ? portraits[f] : null;
                    GUI.color = beaten ? new Color(0.4f, 0.4f, 0.4f, 1f) : Color.white;
                    if (tex != null) GUI.DrawTexture(pic, tex, ScaleMode.ScaleToFit, true);
                    else GUI.Label(pic, roster[f].displayName.Substring(0, 1), new GUIStyle(tag) { fontSize = (int)(each * 0.4f) });
                    GUI.color = Color.white;
                    if (beaten)
                    {
                        var x = new GUIStyle(tag) { fontSize = (int)(each * 0.2f) };
                        x.normal.textColor = new Color(0.3f, 1f, 0.4f);
                        GUI.Label(pic, "BEATEN", x);
                    }
                }
                // Name to the right of the icon.
                name.normal.textColor = isNext ? new Color(1f, 0.88f, 0.3f) : beaten ? Color.gray : Color.white;
                // One line: shrink a long team name until it fits between the picture and the rail.
                float nameW = cx + railX - r.xMax - 14 * s;
                name.fontSize = nameSize;
                float wide = name.CalcSize(new GUIContent(RungName(team))).x;
                if (wide > nameW) name.fontSize = Mathf.Max(7, (int)(nameSize * nameW / wide));
                GUI.Label(new Rect(r.xMax + 10 * s, y - 14 * s, nameW, 28 * s), RungName(team), name);
                if (boss || isNext)
                {
                    var sub = new GUIStyle(tag) { alignment = TextAnchor.MiddleLeft };
                    sub.normal.textColor = boss ? new Color(1f, 0.35f, 0.3f) : new Color(1f, 0.85f, 0.2f);
                    GUI.Label(new Rect(r.xMax + 12 * s, y + 10 * s, area.xMax - r.xMax, 22 * s), isNext ? (boss ? "NEXT · BOSS" : "NEXT") : "BOSS", sub);
                }
            }

            // You: your fighter's picture in a gold frame, left of the rung you're on.
            if (big)
            {
                float ty = Y(token);
                var mine = PlayerTeam;
                float ts = icon * (mine.Length > 1 ? 0.62f : 0.8f);
                float leftmost = order.Length > 0 && order[0].Length > 1 ? cx + icon * 0.2f - 2 * icon * 0.82f - 6 * s : cx - icon * 0.8f;
                float right = leftmost - 22 * s, tokensRight = right;
                Rect tr = default;
                for (int k = mine.Length - 1; k >= 0; k--)
                {
                    tr = new Rect(right - ts, ty - ts / 2f, ts, ts);
                    Fill(new Rect(tr.x - 4 * s, tr.y - 4 * s, tr.width + 8 * s, tr.height + 8 * s), new Color(1f, 0.8f, 0.15f));
                    Fill(tr, new Color(0.1f, 0.08f, 0.02f));
                    var me = portraits != null && mine[k] < portraits.Length ? portraits[mine[k]] : null;
                    if (me != null) GUI.DrawTexture(tr, me, ScaleMode.ScaleToFit, true);
                    right = tr.x - 10 * s;
                }
                var you = new GUIStyle(tag) { alignment = TextAnchor.MiddleCenter };
                you.normal.textColor = new Color(1f, 0.85f, 0.2f);
                GUI.Label(new Rect(tr.x - 10 * s, tr.yMax + 4 * s, tokensRight - tr.x + 20 * s, 20 * s), mine.Length > 1 ? "YOUR TEAM" : "YOU", you);
            }
        }

        /// QUICK FIGHT and LADDER, big, either side of the FIGHT button. The picked one is gold.
        private void ModeButtons(Rect fight, float s)
        {
            var mode = new GUIStyle(GUI.skin.button) { fontSize = (int)(22 * s), fontStyle = FontStyle.Bold };
            float bw = 200 * s;
            for (int i = 0; i < 2; i++)
            {
                bool on = (i == 1) == ladderMode;
                var r = i == 0 ? new Rect(fight.x - bw - 16 * s, fight.y, bw, fight.height) : new Rect(fight.xMax + 16 * s, fight.y, bw, fight.height);
                string text = i == 0 ? (tagMode ? "TAG MATCH" : "QUICK FIGHT") : tagMode ? (touch.Active ? "TAG LADDER" : "TAG LADDER (L)") : (touch.Active ? "LADDER" : "LADDER  (L)");
                if (on)
                {
                    // The picked mode: solid gold with dark letters, easy to read.
                    Fill(r, new Color(1f, 0.82f, 0.2f));
                    var picked = new GUIStyle(mode) { alignment = TextAnchor.MiddleCenter };
                    picked.normal.background = null;
                    picked.normal.textColor = new Color(0.12f, 0.08f, 0f);
                    GUI.Label(r, text, picked);
                    continue;
                }
                GUI.backgroundColor = new Color(0.35f, 0.35f, 0.4f);
                if (GUI.Button(r, text, mode)) ladderMode = i == 1;
            }
            GUI.backgroundColor = Color.white;
        }

        /// Points and the account on the right.
        private void ModeAndAccountBar(float s)
        {
            float w = Screen.width, y = 10 * s, h = 34 * s;
            var button = new GUIStyle(GUI.skin.button) { fontSize = (int)(15 * s), fontStyle = FontStyle.Bold };

            var session = Session;
            if (session == null || session.Profile == null) return;
            var label = new GUIStyle(GUI.skin.label) { fontSize = (int)(16 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
            label.normal.textColor = new Color(1f, 0.85f, 0.2f);
            bool guest = string.IsNullOrEmpty(session.Profile.account);
            float bw = 150 * s;
            string who = guest ? "Guest" : session.Profile.account;
            GUI.Label(new Rect(w - bw - 330 * s, y, 316 * s, h), $"{who}   Points: {session.Profile.fightPoints}", label);
            if (!session.Backend.SupportsAccounts) return;
            GUI.enabled = !session.Busy;
            GUI.backgroundColor = guest ? new Color(0.9f, 0.25f, 0.15f) : Color.gray;
            if (GUI.Button(new Rect(w - bw - 10 * s, y, bw, h), guest ? "SAVE / SIGN IN" : "SIGN OUT", button))
                _ = guest ? session.OpenAccount() : session.SignOut();
            GUI.backgroundColor = Color.white;
            GUI.enabled = true;
            // Shop and account messages ("Bought Dino.", "Signed in as ...").
            var status = new GUIStyle(label) { fontSize = (int)(13 * s), fontStyle = FontStyle.Normal };
            status.normal.textColor = Color.white;
            // "Signed in (Firebase)" is a guest's hidden sign-in: it reads oddly next to "Guest".
            if (!session.Status.StartsWith("Signed in (")) GUI.Label(new Rect(w - 470 * s, y + h, 460 * s, 22 * s), session.Status, status);
        }
    }
}
