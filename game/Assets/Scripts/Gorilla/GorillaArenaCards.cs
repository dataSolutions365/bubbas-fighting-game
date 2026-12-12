using System.Collections.Generic;
using System.Linq;
using Bubba.Backend;
using UnityEngine;
using Cards = Bubba.Backend.FighterCards;

namespace Bubba.Gorilla
{
    /// Fighter cards: each fighter has a card with its level, XP, damage and health.
    /// Fights give XP (both fighters of a tag team), levels make a fighter hit harder
    /// and last longer, and points buy power-ups (up to 5) once a card is high enough.
    /// The Fighter Cards screen opens from the home screen.
    public partial class GorillaArena
    {
        private bool cardsOpen;
        private int cardPick;

        /// After a fight: the XP each of your fighters got, shown on a small panel.
        private class CardReward
        {
            public int roster;
            public long gained, xpBefore, xpAfter;
        }
        private readonly List<CardReward> cardRewards = new List<CardReward>();
        private float cardRewardAt = -99f;

        private static readonly Color CardBlue = new Color(0.35f, 0.7f, 1f);
        private static readonly Color CardRed = new Color(1f, 0.35f, 0.3f);

        private void OpenCards()
        {
            LeaveHomeScene();
            cardPick = playerPick;
            onHome = false;
            shopOpen = false;
            trophyCaseOpen = false;
            cardsOpen = true;
            cardMessage = null;
        }

        private PlayerProfile CardProfile => Session != null && Session.Ready ? Session.Profile : null;

        private int CardLevel(FighterDef def) => Cards.LevelOf(CardProfile, def.fighterId);

        // ----- In the fight -----

        /// Called by StartFight once every fighter is built: your fighters get their
        /// card's level and power-ups; the CPU gets a level close to yours (higher up the ladder).
        private void ApplyCards()
        {
            var profile = CardProfile;
            int you = Mathf.Max(1, CardLevel(PlayerDef));
            int cpu = InLadder ? Mathf.Clamp(you - 1 + ladderRung, 1, Cards.MaxLevel) : you;
            foreach (var f in AllFighters)
            {
                if (f == null) continue;
                bool mine = !cpuVsCpu && (f == player || f == playerMate);
                float mult = mine ? Cards.MultiplierOf(profile, f.fighterId) : Cards.Multiplier(cpuVsCpu ? 1 : cpu, 0);
                f.ApplyCard(mult);
            }
        }

        /// XP for the fighters on your team that fought this match.
        private Dictionary<string, long> FightXp(MatchResult result)
        {
            var xp = new Dictionary<string, long>();
            if (cpuVsCpu) return xp;
            long each = Cards.XpFor(result, InLadder);
            foreach (var f in new[] { player, playerMate })
                if (f != null && !xp.ContainsKey(f.fighterId)) xp[f.fighterId] = each;
            return xp;
        }

        /// Shows the XP panel once the match is saved.
        private void ShowCardRewards(Dictionary<string, long> before, MatchReport report)
        {
            cardRewards.Clear();
            if (report == null) return;
            foreach (var kv in report.xpAwarded)
            {
                int i = System.Array.FindIndex(roster, d => d.fighterId == kv.Key);
                if (i < 0 || kv.Value <= 0) continue;
                long was = before.TryGetValue(kv.Key, out var b) ? b : 0;
                long now = report.xpTotal.TryGetValue(kv.Key, out var t) ? t : was + kv.Value;
                cardRewards.Add(new CardReward { roster = i, gained = kv.Value, xpBefore = was, xpAfter = now });
            }
            cardRewardAt = Time.time;
        }

        /// The XP panel at the bottom of the screen after a fight: each fighter's card,
        /// +XP, and the bar filling up (LEVEL UP! when it goes past the end).
        private bool CardRewardShowing => cardRewards.Count > 0 && FightOver && Time.time - cardRewardAt < CardRewardSeconds;
        private const float CardRewardSeconds = 3.5f;

        private void CardRewardPanel(float s)
        {
            if (!CardRewardShowing) return;
            if (portraits == null) MakePortraits();
            float w = Screen.width, h = Screen.height;
            float cw = 300 * s, ch = 96 * s, gap = 14 * s;
            float total = cardRewards.Count * cw + (cardRewards.Count - 1) * gap;
            float x = (w - total) / 2f, y = h * 0.42f;
            float t = Mathf.Clamp01((Time.time - cardRewardAt - 0.3f) / 1.4f);
            foreach (var r in cardRewards)
            {
                var box = new Rect(x, y, cw, ch);
                Fill(box, new Color(0.04f, 0.035f, 0.03f, 0.86f));
                Fill(new Rect(box.x, box.y, box.width, 3 * s), Gold);
                var pic = new Rect(box.x + 8 * s, box.y + 10 * s, ch - 20 * s, ch - 20 * s);
                if (portraits != null && r.roster < portraits.Length && portraits[r.roster] != null) GUI.DrawTexture(pic, portraits[r.roster], ScaleMode.ScaleAndCrop);
                float tx = pic.xMax + 10 * s, tw = box.xMax - tx - 10 * s;
                long xp = (long)Mathf.Lerp(r.xpBefore, r.xpAfter, t);
                int lvl = Cards.Level(xp);
                bool levelled = lvl > Cards.Level(r.xpBefore);
                var name = new GUIStyle(GUI.skin.label) { fontSize = (int)(17 * s), fontStyle = FontStyle.Bold, clipping = TextClipping.Clip };
                name.normal.textColor = Color.white;
                // The name stops before the +XP on the right, shrinking if it has to.
                float nameW = tw - 78 * s, wide = name.CalcSize(new GUIContent(roster[r.roster].displayName.ToUpper())).x;
                if (wide > nameW) name.fontSize = Mathf.Max(8, (int)(name.fontSize * nameW / wide));
                GUI.Label(new Rect(tx, box.y + 8 * s, nameW, 22 * s), roster[r.roster].displayName.ToUpper(), name);
                var plus = new GUIStyle(name) { fontSize = (int)(20 * s), alignment = TextAnchor.MiddleRight };
                plus.normal.textColor = Gold;
                GUI.Label(new Rect(tx, box.y + 6 * s, tw, 26 * s), $"+{r.gained} XP", plus);
                var info = new GUIStyle(name) { fontSize = (int)(14 * s), fontStyle = FontStyle.Normal };
                info.normal.textColor = new Color(0.85f, 0.8f, 0.65f);
                GUI.Label(new Rect(tx, box.y + 34 * s, tw, 20 * s), $"Level {lvl}", info);
                XpBar(new Rect(tx, box.y + 58 * s, tw, 12 * s), xp);
                if (levelled)
                {
                    var up = new GUIStyle(name) { fontSize = (int)(18 * s), alignment = TextAnchor.MiddleRight };
                    float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 8f);
                    up.normal.textColor = new Color(0.4f, 1f, 0.45f, pulse);
                    GUI.Label(new Rect(tx, box.y + 30 * s, tw, 26 * s), "LEVEL UP!", up);
                }
                x += cw + gap;
            }
        }

        private static void XpBar(Rect r, long xp)
        {
            Fill(r, new Color(0f, 0f, 0f, 0.7f));
            float p = Cards.Progress(xp);
            Fill(new Rect(r.x + 1, r.y + 1, (r.width - 2) * p, r.height - 2), new Color(0.55f, 0.4f, 1f));
        }

        // ----- The Fighter Cards screen -----

        /// Every fighter's card in a row: picture, level, power-ups, damage, health and XP.
        /// Under the picked card: how to level up and the POWER UP button.
        private void CardsScreen(float s)
        {
            float w = Screen.width, h = Screen.height;
            Fill(new Rect(0, 0, w, h), new Color(0.04f, 0.035f, 0.05f, 0.95f));
            var title = new GUIStyle(GUI.skin.label) { fontSize = (int)(42 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            title.normal.textColor = Gold;
            GUI.Label(new Rect(0, 10 * s, w, 54 * s), "FIGHTER CARDS", title);
            HomeButton(s);
            if (portraits == null) MakePortraits();
            var profile = CardProfile;
            var points = new GUIStyle(GUI.skin.label) { fontSize = (int)(20 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
            points.normal.textColor = Gold;
            GUI.Label(new Rect(w - 300 * s, 14 * s, 286 * s, 30 * s), profile != null ? $"{profile.fightPoints} pts" : "Connecting...", points);

            // The cards, as big as the screen allows.
            int n = roster.Length;
            float gap = 16 * s;
            float cw = Mathf.Min(230 * s, (w - 40 * s - gap * (n - 1)) / n), ch = cw * 1.5f;
            ch = Mathf.Min(ch, h * 0.56f);
            float x = (w - (cw * n + gap * (n - 1))) / 2f, y = 72 * s;
            cardPick = Mathf.Clamp(cardPick, 0, n - 1);
            for (int i = 0; i < n; i++)
            {
                var r = new Rect(x + i * (cw + gap), y, cw, ch);
                if (DrawCard(r, i, profile, i == cardPick, s)) cardPick = i;
            }

            // Under the cards: the picked fighter's next power-up.
            var def = roster[cardPick];
            float py = y + ch + 18 * s, pw = Mathf.Min(760 * s, w - 40 * s), px = (w - pw) / 2f;
            var line = new GUIStyle(GUI.skin.label) { fontSize = (int)(17 * s), alignment = TextAnchor.MiddleCenter, wordWrap = true };
            line.normal.textColor = new Color(0.85f, 0.85f, 0.85f);
            if (profile == null) return;
            bool owned = Session.Unlocked(def.fighterId);
            int lvl = Cards.LevelOf(profile, def.fighterId), stars = Cards.StarsOf(profile, def.fighterId);
            string how = $"Win fights to level up: +{Cards.XpWin} XP a win, +{Cards.XpLoss} for a loss, +{Cards.XpLadderBonus} more on the Campaign ladder. Every level adds 3% damage and health.";
            GUI.Label(new Rect(px, py, pw, 46 * s), how, line);
            py += 52 * s;
            float bw = Mathf.Min(460 * s, pw), bh = 64 * s;
            var button = new Rect((w - bw) / 2f, py, bw, bh);
            if (!owned)
            {
                GUI.Label(new Rect(px, py, pw, bh), $"{def.displayName} is locked. Unlock this card in the Shop.", line);
                return;
            }
            if (stars >= Cards.MaxStars)
            {
                GUI.Label(new Rect(px, py, pw, bh), $"{def.displayName} is fully powered up!", line);
                return;
            }
            int next = stars + 1;
            long cost = Cards.PromoteCost(next);
            int needLevel = Cards.PromoteLevel(next);
            bool levelOk = lvl >= needLevel, pointsOk = profile.fightPoints >= cost;
            GUI.enabled = levelOk && pointsOk && !Session.Busy;
            string sub = !levelOk ? $"Reach level {needLevel} first" : !pointsOk ? $"Needs {cost} points" : $"+6% damage and health for {cost} points";
            if (BigButton(button, $"POWER UP  {next}/{Cards.MaxStars}", sub, new Color(0.45f, 0.25f, 0.85f), new Color(0.75f, 0.6f, 1f), Color.white, 26, 15, 3f, s))
                PowerUp(def.fighterId);
            GUI.enabled = true;
            if (!string.IsNullOrEmpty(cardMessage))
                GUI.Label(new Rect(px, button.yMax + 6 * s, pw, 26 * s), cardMessage, line);
        }

        private string cardMessage;

        private async void PowerUp(string fighterId)
        {
            cardMessage = "Powering up...";
            await Session.Promote(fighterId);
            cardMessage = Session.Status;
        }

        /// One card. Returns true when tapped.
        private bool DrawCard(Rect r, int i, PlayerProfile profile, bool picked, float s)
        {
            var def = roster[i];
            bool owned = Session == null || Session.Unlocked(def.fighterId);
            int lvl = Cards.LevelOf(profile, def.fighterId), stars = Cards.StarsOf(profile, def.fighterId);
            long xp = Cards.XpOf(profile, def.fighterId);
            float mult = Cards.Multiplier(lvl, stars);

            // Frame: gold when picked, bronze otherwise.
            var edge = picked ? Gold : new Color(0.55f, 0.38f, 0.2f);
            Fill(new Rect(r.x - 3 * s, r.y - 3 * s, r.width + 6 * s, r.height + 6 * s), edge);
            Fill(r, new Color(0.08f, 0.07f, 0.09f));

            // The picture fills the top, with the name over its bottom edge.
            float infoH = 92 * s;
            var pic = new Rect(r.x, r.y, r.width, r.height - infoH);
            if (portraits != null && i < portraits.Length && portraits[i] != null)
            {
                GUI.color = owned ? Color.white : new Color(0.3f, 0.3f, 0.3f);
                GUI.DrawTexture(pic, portraits[i], ScaleMode.ScaleAndCrop);
                GUI.color = Color.white;
            }
            Fill(new Rect(pic.x, pic.yMax - 34 * s, pic.width, 34 * s), new Color(0f, 0f, 0f, 0.55f));
            var name = new GUIStyle(GUI.skin.label) { fontSize = (int)(18 * s), fontStyle = FontStyle.Bold, clipping = TextClipping.Clip, wordWrap = false };
            float nameW = name.CalcSize(new GUIContent(def.displayName.ToUpper())).x;
            if (nameW > r.width - 14 * s) name.fontSize = Mathf.Max(8, (int)(name.fontSize * (r.width - 14 * s) / nameW));
            Outlined(new Rect(pic.x + 7 * s, pic.yMax - 32 * s, pic.width - 10 * s, 30 * s), def.displayName.ToUpper(), name, Color.white, 1.5f * s);

            // Level badge, top right.
            var badge = new Rect(r.xMax - 52 * s, r.y + 6 * s, 46 * s, 40 * s);
            Fill(badge, new Color(0f, 0f, 0f, 0.7f));
            Fill(new Rect(badge.x, badge.yMax - 3 * s, badge.width, 3 * s), Gold);
            var lv = new GUIStyle(GUI.skin.label) { fontSize = (int)(11 * s), alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold, padding = new RectOffset(0, 0, 0, 0), clipping = TextClipping.Overflow };
            lv.normal.textColor = new Color(0.85f, 0.8f, 0.65f);
            GUI.Label(new Rect(badge.x, badge.y + 3 * s, badge.width, 14 * s), "LEVEL", lv);
            var lvNum = new GUIStyle(lv) { fontSize = (int)(22 * s), alignment = TextAnchor.LowerCenter };
            lvNum.normal.textColor = Color.white;
            GUI.Label(new Rect(badge.x, badge.y, badge.width, badge.height - 2 * s), lvl.ToString(), lvNum);

            // Power-ups: five diamonds down the left edge, lit for each one bought.
            for (int k = 0; k < Cards.MaxStars; k++)
                Diamond(new Vector2(r.x + 14 * s, r.y + 16 * s + k * 20 * s), 7 * s, k < stars ? new Color(0.75f, 0.6f, 1f) : new Color(1f, 1f, 1f, 0.18f));

            if (!owned)
            {
                var lockStyle = new GUIStyle(GUI.skin.label) { fontSize = (int)(22 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                Outlined(new Rect(pic.x, pic.y, pic.width, pic.height - 34 * s), "LOCKED", lockStyle, Gold, 2f * s);
            }

            // Damage and health, then the XP bar.
            var stat = new GUIStyle(GUI.skin.label) { fontSize = (int)(20 * s), fontStyle = FontStyle.Bold, padding = new RectOffset(0, 0, 0, 0), clipping = TextClipping.Overflow };
            float sy = pic.yMax + 6 * s, half = (r.width - 16 * s) / 2f;
            var small = new GUIStyle(stat) { fontSize = (int)(11 * s) };
            small.normal.textColor = new Color(0.7f, 0.7f, 0.7f);
            GUI.Label(new Rect(r.x + 8 * s, sy, half, 16 * s), "DAMAGE", small);
            GUI.Label(new Rect(r.x + 8 * s + half, sy, half, 16 * s), "HEALTH", small);
            stat.normal.textColor = CardBlue;
            GUI.Label(new Rect(r.x + 8 * s, sy + 15 * s, half, 26 * s), Cards.CardDamage(def.power, mult).ToString(), stat);
            stat.normal.textColor = CardRed;
            GUI.Label(new Rect(r.x + 8 * s + half, sy + 15 * s, half, 26 * s), Cards.CardHealth(def.maxHealth, mult).ToString(), stat);
            XpBar(new Rect(r.x + 8 * s, sy + 46 * s, r.width - 16 * s, 12 * s), xp);
            var xpText = new GUIStyle(small) { alignment = TextAnchor.UpperCenter };
            string toNext = lvl >= Cards.MaxLevel ? "MAX LEVEL" : $"{xp - Cards.XpForLevel(lvl)} / {Cards.XpToNext(lvl)} XP";
            GUI.Label(new Rect(r.x, sy + 62 * s, r.width, 16 * s), toNext, xpText);

            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        private static void Diamond(Vector2 at, float size, Color c)
        {
            var was = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, at);
            Fill(new Rect(at.x - size / 2f, at.y - size / 2f, size, size), c);
            GUI.matrix = was;
        }
    }
}
