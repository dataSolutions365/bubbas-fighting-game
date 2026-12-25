using Bubba.Online;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// The screens of PLAY ONLINE: start or join, the code, picking fighters, and the few
    /// things an online fight shows on top of the usual fight screen.
    public partial class GorillaArena
    {
        private double onlineLeaveAskedAt = -10.0;

        private static GUIStyle OnlineText(float size, TextAnchor at, Color color, bool bold = true)
        {
            var st = new GUIStyle(GUI.skin.label) { fontSize = (int)size, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal, alignment = at, wordWrap = true };
            st.normal.textColor = color;
            return st;
        }

        private bool OnlineButton(Rect r, string title, string sub, bool gold, float u, bool enabled = true)
        {
            var old = GUI.color;
            if (!enabled) GUI.color = new Color(1f, 1f, 1f, 0.4f);
            bool hit = gold
                ? BigButton(r, title, sub, Gold, new Color(1f, 0.95f, 0.69f), new Color(0.1f, 0.07f, 0f), 26, 14, 3f, u)
                : BigButton(r, title, sub, new Color(0.16f, 0.17f, 0.22f), new Color(0.55f, 0.58f, 0.7f), Color.white, 26, 14, 2f, u);
            GUI.color = old;
            return hit && enabled;
        }

        private void OnlineScreen(float s)
        {
            float w = Screen.width, h = Screen.height, u = PhoneMenus ? PhoneUnit(s) : s;
            Fill(new Rect(0, 0, w, h), new Color(0.03f, 0.03f, 0.06f, 0.88f));
            GUI.Label(new Rect(0, 8 * u, w, 44 * u), "PLAY ONLINE", OnlineText(34 * u, TextAnchor.MiddleCenter, Gold));
            HomeButton(s);
            var white = OnlineText(18 * u, TextAnchor.MiddleCenter, Color.white, false);
            var noteStyle = OnlineText(17 * u, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.4f));
            float cx = w / 2f;

            if (onlineStage == OnlineStage.Menu && !onlineTyping)
            {
                float bw = Mathf.Min(420 * u, w * 0.42f), bh = 84 * u, gap = 20 * u, y = h * (OnlineSearchAllowed ? 0.2f : 0.34f);
                if (OnlineSearchAllowed)
                {
                    // Anyone: the main button. A friend, with a code: the two below.
                    if (OnlineButton(new Rect(cx - bw / 2f, y, bw, bh), "FIND A MATCH", "Fight whoever else is looking", true, u)) OnlineSearch();
                    y += bh + 30 * u;
                    GUI.Label(new Rect(0, y - 26 * u, w, 22 * u), "OR PLAY A FRIEND", OnlineText(14 * u, TextAnchor.MiddleCenter, new Color(0.85f, 0.8f, 0.65f)));
                }
                if (OnlineButton(new Rect(cx - bw - gap / 2f, y, bw, bh), "START A FIGHT", "Get a code to share", !OnlineSearchAllowed, u)) OnlineCreate();
                if (OnlineButton(new Rect(cx + gap / 2f, y, bw, bh), "JOIN A FIGHT", "Type the code you were given", false, u)) { onlineTyping = true; onlineTyped = ""; onlineNote = ""; }
                GUI.Label(new Rect(w * 0.1f, y + bh + 18 * u, w * 0.8f, 56 * u), OnlineSearchAllowed
                    ? "Each of you plays on your own device. No chat and no names, ever.\nWith a code, only the person you give it to can join."
                    : "Each of you plays on your own device.\nOnly someone you give your code to can join. No chat, no strangers.", white);
                GUI.Label(new Rect(w * 0.1f, y + bh + 82 * u, w * 0.8f, 50 * u), onlineNote, noteStyle);
                return;
            }
            if (onlineStage == OnlineStage.Menu)
            {
                OnlineCodePad(w, h, u, white, noteStyle);
                return;
            }
            if (onlineStage == OnlineStage.Joining)
            {
                GUI.Label(new Rect(0, h * 0.36f, w, 40 * u), onlineQuick
                    ? "Looking for another player" + new string('.', 1 + (int)(Now * 2.0) % 3)
                    : $"Looking for fight {OnlineSpaced(onlineCode)} ...", OnlineText(26 * u, TextAnchor.MiddleCenter, Color.white));
                if (onlineQuick) GUI.Label(new Rect(w * 0.1f, h * 0.36f + 44 * u, w * 0.8f, 30 * u), "The fight starts as soon as someone else taps FIND A MATCH.", white);
                if (OnlineButton(new Rect(cx - 110 * u, h * 0.52f, 220 * u, 60 * u), "CANCEL", "", false, u)) OnlineStop("");
                return;
            }
            if (onlineQuick && (net == null || !net.HasPeer || !peerHello))
            {
                GUI.Label(new Rect(0, h * 0.36f, w, 40 * u), "Found a player! Joining...", OnlineText(26 * u, TextAnchor.MiddleCenter, Color.white));
                return;
            }
            if (net == null || !net.HasPeer || !peerHello)
            {
                // The room is open and empty: show the code, big.
                GUI.Label(new Rect(0, h * 0.2f, w, 30 * u), "YOUR CODE", OnlineText(20 * u, TextAnchor.MiddleCenter, new Color(0.85f, 0.8f, 0.65f)));
                GUI.Label(new Rect(0, h * 0.2f + 30 * u, w, 110 * u), OnlineSpaced(onlineCode), OnlineText(96 * u, TextAnchor.MiddleCenter, Color.white));
                GUI.Label(new Rect(w * 0.1f, h * 0.2f + 150 * u, w * 0.8f, 60 * u), onlineHost
                    ? "Tell the other player this code.\nThey tap PLAY ONLINE, then JOIN A FIGHT."
                    : "Joining...", white);
                GUI.Label(new Rect(0, h * 0.2f + 216 * u, w, 30 * u), onlineHost ? "Waiting for them" + new string('.', 1 + (int)(Now * 2.0) % 3) : "", noteStyle);
                return;
            }
            OnlineRoom(w, h, u, white, noteStyle);
        }

        private static string OnlineSpaced(string code) => string.Join(" ", (code ?? "").ToCharArray());

        /// Typing a code with big letter buttons (a phone's own keyboard doesn't open for a game's text box).
        private void OnlineCodePad(float w, float h, float u, GUIStyle white, GUIStyle noteStyle)
        {
            float cx = w / 2f, box = 64 * u, y = 60 * u;
            for (int i = 0; i < RoomCode.Length; i++)
            {
                var r = new Rect(cx - (RoomCode.Length * (box + 10 * u) - 10 * u) / 2f + i * (box + 10 * u), y, box, box);
                Fill(r, new Color(0.1f, 0.1f, 0.14f, 0.95f));
                Fill(new Rect(r.x, r.yMax - 3 * u, r.width, 3 * u), Gold);
                if (i < onlineTyped.Length) GUI.Label(r, onlineTyped[i].ToString(), OnlineText(44 * u, TextAnchor.MiddleCenter, Color.white));
            }
            // Twenty letters, two rows of ten.
            int perRow = 10;
            float key = Mathf.Min(58 * u, (w * 0.92f) / perRow - 6 * u), keysW = perRow * (key + 6 * u) - 6 * u, ky = y + box + 20 * u;
            var keyStyle = new GUIStyle(GUI.skin.button) { fontSize = (int)(26 * u), fontStyle = FontStyle.Bold };
            for (int i = 0; i < RoomCode.Alphabet.Length; i++)
            {
                var r = new Rect(cx - keysW / 2f + (i % perRow) * (key + 6 * u), ky + (i / perRow) * (key + 6 * u), key, key);
                if (GUI.Button(r, RoomCode.Alphabet[i].ToString(), keyStyle) && onlineTyped.Length < RoomCode.Length) { onlineTyped += RoomCode.Alphabet[i]; onlineNote = ""; }
            }
            float by = ky + 2 * (key + 6 * u) + 12 * u, bw = 190 * u, bh = 58 * u;
            if (OnlineButton(new Rect(cx - bw * 1.5f - 12 * u, by, bw, bh), "BACK", "", false, u)) { onlineTyping = false; onlineNote = ""; }
            if (OnlineButton(new Rect(cx - bw / 2f, by, bw, bh), "ERASE", "", false, u, onlineTyped.Length > 0)) onlineTyped = onlineTyped.Substring(0, onlineTyped.Length - 1);
            if (OnlineButton(new Rect(cx + bw / 2f + 12 * u, by, bw, bh), "JOIN", "", true, u, onlineTyped.Length == RoomCode.Length)) OnlineJoin();
            GUI.Label(new Rect(w * 0.1f, by + bh + 6 * u, w * 0.8f, 40 * u), onlineNote, noteStyle);
        }

        /// Both players are in: each picks a fighter and presses READY; the one who opened the room picks the arena and starts.
        private void OnlineRoom(float w, float h, float u, GUIStyle white, GUIStyle noteStyle)
        {
            float cx = w / 2f, cardW = Mathf.Min(300 * u, w * 0.3f), cardH = Mathf.Min(h * 0.52f, cardW * 1.25f), top = 58 * u;
            var mineAt = new Rect(cx - cardW - 70 * u, top, cardW, cardH);
            var theirsAt = new Rect(cx + 70 * u, top, cardW, cardH);
            OnlineCard(mineAt, myOnlinePick, "YOU", myReady, u);
            OnlineCard(theirsAt, peerPick, "THEM", peerReady, u);
            GUI.Label(new Rect(cx - 60 * u, top + cardH / 2f - 30 * u, 120 * u, 60 * u), "VS", OnlineText(44 * u, TextAnchor.MiddleCenter, Gold));
            // Small print along the bottom edge, clear of the title and the buttons.
            GUI.Label(new Rect(cx - 200 * u, h - 20 * u, 400 * u, 18 * u), (onlineQuick ? "Found match" : "Code " + OnlineSpaced(onlineCode)) + (pingMs < 0 ? "" : pingMs < 120 ? "   Connection: good" : pingMs < 250 ? "   Connection: okay" : "   Connection: slow"),
                OnlineText(12 * u, TextAnchor.MiddleCenter, new Color(0.8f, 0.8f, 0.85f), false));

            // Arrows to change your fighter, until you say you're ready.
            var arrow = new GUIStyle(GUI.skin.button) { fontSize = (int)(30 * u), fontStyle = FontStyle.Bold };
            if (!myReady)
            {
                if (GUI.Button(new Rect(mineAt.x - 58 * u, mineAt.center.y - 32 * u, 52 * u, 64 * u), "<", arrow)) { myOnlinePick = OnlineStepPick(myOnlinePick, -1); OnlineSendPick(); }
                if (GUI.Button(new Rect(mineAt.xMax + 6 * u, mineAt.center.y - 32 * u, 52 * u, 64 * u), ">", arrow)) { myOnlinePick = OnlineStepPick(myOnlinePick, 1); OnlineSendPick(); }
            }

            float y = top + cardH + 12 * u, bw = 240 * u, bh = 62 * u;
            if (OnlineButton(new Rect(mineAt.center.x - bw / 2f, y, bw, bh), myReady ? "CHANGE FIGHTER" : "READY", myReady ? "You're ready" : "Lock in this fighter", !myReady, u))
            {
                myReady = !myReady;
                onlineNote = "";
                OnlineSendPick();
            }
            // The fight starts by itself a moment after both have pressed READY: one press each, nothing more.
            bool both = myReady && peerReady && onlineStage == OnlineStage.Lobby;
            if (!both) onlineGoAt = 0.0;
            else if (onlineGoAt <= 0.0) onlineGoAt = Now + 2.0;
            float ax = theirsAt.center.x - bw / 2f;
            if (onlineHost)
            {
                // Whoever opened the room chooses where they fight.
                var small = new GUIStyle(GUI.skin.button) { fontSize = (int)(20 * u), fontStyle = FontStyle.Bold };
                GUI.Label(new Rect(ax, y, bw, 20 * u), "ARENA", OnlineText(12 * u, TextAnchor.MiddleCenter, new Color(0.85f, 0.8f, 0.65f), false));
                if (!both)
                {
                    if (GUI.Button(new Rect(ax - 46 * u, y + 20 * u, 40 * u, 32 * u), "<", small)) PickArena(-1);
                    if (GUI.Button(new Rect(ax + bw + 6 * u, y + 20 * u, 40 * u, 32 * u), ">", small)) PickArena(1);
                }
                GUI.Label(new Rect(ax, y + 20 * u, bw, 32 * u), GorillaStage.Names[(int)arenaPick].ToUpper(), OnlineText(18 * u, TextAnchor.MiddleCenter, Color.white));
                if (both && Event.current.type == EventType.Repaint && Now >= onlineGoAt) { onlineGoAt = 0.0; OnlineHostStart(); return; }
            }
            GUI.Label(new Rect(cx - 220 * u, y + bh + 4 * u, 440 * u, 26 * u),
                both ? "Both ready! Starting..." : myReady ? "Waiting for the other player to press READY." : "The fight starts when you have both pressed READY.",
                both ? OnlineText(20 * u, TextAnchor.MiddleCenter, Gold) : white);
            GUI.Label(new Rect(w * 0.1f, h - 44 * u, w * 0.8f, 24 * u), onlineNote, noteStyle);
        }

        private void OnlineCard(Rect r, int pick, string who, bool ready, float u)
        {
            Fill(r, new Color(0.08f, 0.08f, 0.11f, 0.95f));
            Fill(new Rect(r.x, r.y, r.width, 3 * u), ready ? new Color(0.35f, 0.9f, 0.45f) : Gold);
            GUI.Label(new Rect(r.x, r.y + 4 * u, r.width, 24 * u), who + (ready ? "  -  READY" : ""), OnlineText(15 * u, TextAnchor.MiddleCenter, ready ? new Color(0.5f, 1f, 0.6f) : new Color(0.85f, 0.8f, 0.65f)));
            var pic = new Rect(r.x + 8 * u, r.y + 30 * u, r.width - 16 * u, r.height - 72 * u);
            if (pick < 0 || pick >= roster.Length)
            {
                GUI.Label(pic, "Picking...", OnlineText(20 * u, TextAnchor.MiddleCenter, Color.gray, false));
                return;
            }
            if (portraits != null && pick < portraits.Length && portraits[pick] != null) GUI.DrawTexture(pic, portraits[pick], ScaleMode.ScaleAndCrop);
            GUI.Label(new Rect(r.x, r.yMax - 40 * u, r.width, 36 * u), roster[pick].displayName.ToUpper(), OnlineText(20 * u, TextAnchor.MiddleCenter, Color.white));
        }

        /// On top of the fight screen, online only: "waiting", and REMATCH / LEAVE once the match is won.
        private void OnlineHud(float s)
        {
            if (!OnlineFight) return;
            float w = Screen.width, h = Screen.height, u = touch.Active ? PhoneUnit(s) : s, cx = w / 2f;
            if (OnlineWaiting)
            {
                Fill(new Rect(cx - 230 * u, h * 0.42f, 460 * u, 46 * u), new Color(0f, 0f, 0f, 0.7f));
                GUI.Label(new Rect(cx - 230 * u, h * 0.42f, 460 * u, 46 * u), "WAITING FOR THE OTHER PLAYER...", OnlineText(20 * u, TextAnchor.MiddleCenter, Color.white));
            }
            bool over = MatchDecided && slowMo == null;
            if (over)
            {
                OnlineRematchTick();
                float bw = 250 * u, bh = 64 * u, y = h * 0.62f;
                string title = onlineRematchMine ? "WAITING..." : "REMATCH";
                string sub = onlineRematchMine ? "for the other player" : onlineRematchTheirs ? "They want a rematch!" : "Same fighters, again";
                if (OnlineButton(new Rect(cx - bw - 10 * u, y, bw, bh), title, sub, true, u, !onlineRematchMine)) OnlineAskRematch();
                if (OnlineButton(new Rect(cx + 10 * u, y, bw, bh), "LEAVE", "Back to the home screen", false, u)) { OnlineClose(); GoHome(); }
                return;
            }
            // How the connection is doing, small in the corner: a slow fight can be told from a slow phone.
            int skips = onlinePacer != null ? onlinePacer.Level : 0;
            string doing = $"Speed {Mathf.RoundToInt(Mathf.Clamp01(onlineSpeed) * 100f)}%" + (skips > 0 ? $"  Drawing 1 in {skips + 1}" : "") + (pingMs >= 0 ? $"  Ping {pingMs}" : "");
            GUI.Label(new Rect(6 * u, h - 18 * u, 300 * u, 16 * u), doing, OnlineText(10 * u, TextAnchor.LowerLeft, new Color(1f, 1f, 1f, 0.45f), false));
            // Mid-fight: a small LEAVE that needs a second tap.
            bool asked = Now - onlineLeaveAskedAt < 3.0;
            var st = new GUIStyle(GUI.skin.button) { fontSize = (int)(12 * u), fontStyle = FontStyle.Bold };
            if (GUI.Button(new Rect(cx - 70 * u, 2 * u, 140 * u, 20 * u), asked ? "TAP AGAIN TO LEAVE" : "LEAVE", st))
            {
                if (asked) { OnlineClose(); GoHome(); }
                else onlineLeaveAskedAt = Now;
            }
        }
    }
}
