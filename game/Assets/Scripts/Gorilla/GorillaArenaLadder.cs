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
        private int[] ladderOrder = new int[0];
        private int ladderRung;

        private GameSession Session => GameSession.Instance;

        private bool PlayerLocked => Session != null && !Session.Unlocked(PlayerDef.fighterId);

        private CatalogAbility UnlockItem(FighterDef def) =>
            Session?.FindAbility(ShopCatalog.FighterItem(def.fighterId)) ?? ShopCatalog.All().FirstOrDefault(a => a.id == ShopCatalog.FighterItem(def.fighterId));

        /// The others in roster order, with the boss saved for last.
        private int[] LadderFor(int me) =>
            Enumerable.Range(0, roster.Length).Where(i => i != me)
                .OrderBy(i => roster[i].role == "BOSS" ? 1 : 0).ThenBy(i => i).ToArray();

        private bool InLadder => ladderMode && ladderOrder.Length > 0;
        private bool WonThisFight => player != null && rival != null && rival.IsKO && !player.IsKO;
        private bool LadderFinished => InLadder && WonThisFight && ladderRung >= ladderOrder.Length - 1;

        /// FIGHT on the select screen: buys a locked fighter first, sets up the ladder if picked.
        private void TryStartFight()
        {
            if (PlayerLocked)
            {
                var item = UnlockItem(PlayerDef);
                if (item != null && Session.Ready && !Session.Busy) _ = Session.Buy(item.id);
                return;
            }
            if (ladderMode)
            {
                ladderOrder = LadderFor(playerPick);
                ladderRung = 0;
                if (ladderOrder.Length > 0) rivalPick = ladderOrder[0];
            }
            else ladderOrder = new int[0];
            StartFight();
        }

        /// R / REMATCH after a fight. In the ladder a win moves on to the next fighter.
        private void Rematch()
        {
            if (InLadder && WonThisFight)
            {
                if (LadderFinished)
                {
                    ladderOrder = new int[0];
                    selecting = true;
                    EndSlowMotion();
                    if (arenaPick != homeArena) GoToArena(homeArena);
                    return;
                }
                ladderRung++;
                rivalPick = ladderOrder[ladderRung];
                EndSlowMotion();
                if (arenaPick != homeArena) GoToArena(homeArena);
                StartFight();
                return;
            }
            Restart();
        }

        private string RematchLabel => !InLadder ? "REMATCH" : LadderFinished ? "DONE" : WonThisFight ? "NEXT\nFIGHT" : "TRY\nAGAIN";

        /// The big words after a knockout.
        private string KnockoutText()
        {
            string key = touch.Active ? "" : "  Press R";
            if (!InLadder) return (player.IsKO ? "K.O.!" : "YOU WIN!") + key;
            if (LadderFinished) return "LADDER CHAMPION!" + key;
            if (WonThisFight) return $"YOU WIN!  Next: {roster[ladderOrder[ladderRung + 1]].displayName}" + key;
            return $"K.O.!  Try {roster[rivalPick].displayName} again" + key;
        }

        /// "FIGHT!", or which fight of the ladder this is.
        private string FightBanner => InLadder ? $"FIGHT {ladderRung + 1} OF {ladderOrder.Length}!" : "FIGHT!";

        private string FightButtonText()
        {
            if (PlayerLocked)
            {
                var item = UnlockItem(PlayerDef);
                return $"UNLOCK FOR {item?.cost ?? 0} PTS";
            }
            string go = ladderMode ? "START LADDER" : "FIGHT!";
            return touch.Active ? go : go + "  (Enter)";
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

        /// The ladder's fights in order, in place of the rival picker. Returns where it ends.
        private float LadderList(Rect area, float s)
        {
            var row = new GUIStyle(GUI.skin.label) { fontSize = (int)(18 * s), alignment = TextAnchor.MiddleLeft };
            var order = LadderFor(playerPick);
            float y = area.y;
            for (int i = 0; i < order.Length; i++)
            {
                var r = new Rect(area.x, y, area.width, 34 * s);
                Fill(r, new Color(0.08f, 0.08f, 0.1f, 0.85f));
                var def = roster[order[i]];
                if (portraits != null && order[i] < portraits.Length && portraits[order[i]] != null)
                    GUI.DrawTexture(new Rect(r.x + 4 * s, r.y + 2 * s, 30 * s, 30 * s), portraits[order[i]], ScaleMode.ScaleToFit, true);
                GUI.Label(new Rect(r.x + 42 * s, r.y, r.width - 46 * s, r.height), $"{i + 1}.  {def.displayName}{(def.role == "BOSS" ? "   (BOSS)" : "")}", row);
                y += 38 * s;
            }
            var note = new GUIStyle(row) { fontSize = (int)(15 * s), wordWrap = true, alignment = TextAnchor.UpperLeft };
            GUI.Label(new Rect(area.x, y, area.width, 44 * s), "Win to move up. Lose and you can try that fighter again. Every win earns points.", note);
            return y + 46 * s;
        }

        /// Quick fight or ladder on the left; points and the account on the right.
        private void ModeAndAccountBar(float s)
        {
            float w = Screen.width, y = 10 * s, h = 34 * s;
            var button = new GUIStyle(GUI.skin.button) { fontSize = (int)(15 * s), fontStyle = FontStyle.Bold };
            for (int i = 0; i < 2; i++)
            {
                bool on = (i == 1) == ladderMode;
                GUI.backgroundColor = on ? new Color(1f, 0.8f, 0.2f) : Color.gray;
                if (GUI.Button(new Rect(10 * s + i * 136 * s, y, 130 * s, h), i == 0 ? "QUICK FIGHT" : (touch.Active ? "LADDER" : "LADDER (L)"), button)) ladderMode = i == 1;
            }
            GUI.backgroundColor = Color.white;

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
            GUI.Label(new Rect(w - 470 * s, y + h, 460 * s, 22 * s), session.Status, status);
        }
    }
}
