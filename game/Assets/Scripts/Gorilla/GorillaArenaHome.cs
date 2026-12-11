using Bubba.Backend;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// The home screen the game opens on: a group shot of every fighter standing together in
    /// the street, a big SIGN IN / CREATE ACCOUNT button, and the main menu (Quick Fight, Ladder, Shop). Also the Shop you can open
    /// from it, without having to finish a fight first.
    public partial class GorillaArena
    {
        private bool onHome = true;
        private bool shopOpen;
        private int shopPick;
        private bool switchingLoadout;
        private string loadoutTried; // tried once for this fighter, so a failure doesn't retry every frame
        private Texture2D homeFade;

        private static readonly Color HomeBack = new Color(0.043f, 0.043f, 0.055f, 1f);
        private static readonly Color Gold = new Color(1f, 0.82f, 0.23f);

        private void OpenSelect(bool ladder, bool tag = false)
        {
            LeaveHomeScene();
            ladderMode = ladder;
            tagMode = tag && roster.Length >= 2;
            if (tagMode)
            {
                playerPartner = FixPartner(playerPick, playerPartner);
                rivalPartner = FixPartner(rivalPick, rivalPartner);
            }
            onHome = false;
            shopOpen = false;
        }

        private void OpenShop()
        {
            LeaveHomeScene();
            shopPick = playerPick;
            loadoutTried = null;
            onHome = false;
            shopOpen = true;
        }

        private void GoHome()
        {
            onHome = true;
            shopOpen = false;
            trophyCaseOpen = false;
            trophyNew = null;
        }

        /// Keys for the home screen and the shop. Returns true when the select screen's keys should wait.
        private bool HomeKeys()
        {
            if (onHome)
            {
                if (Key(KeyCode.Return, true) || Key(KeyCode.Space, true)) OpenSelect(false);
                else if (Key(KeyCode.L, true)) OpenSelect(true);
                else if (Key(KeyCode.T, true)) OpenSelect(false, true);
                else if (Key(KeyCode.Y, true)) OpenTrophyCase();
                return true;
            }
            if (Key(KeyCode.Escape, true))
            {
                GoHome();
                return true;
            }
            return shopOpen || trophyCaseOpen;
        }

        private void HomeScreen(float uiScale)
        {
            float w = Screen.width, h = Screen.height, s = h / 720f;
            float pw = HomePanelWidth(w, s);

            // The group shot shows on the left (see HomeScene). The menu side fades to dark.
            if (homeFade == null) homeFade = MakeFade();
            float fadeW = 220 * s, fadeX = w - pw - 140 * s;
            GUI.color = new Color(HomeBack.r, HomeBack.g, HomeBack.b, 0.88f);
            GUI.DrawTexture(new Rect(fadeX, 0, fadeW, h), homeFade);
            GUI.DrawTexture(new Rect(fadeX + fadeW, 0, w - fadeX - fadeW, h), Texture2D.whiteTexture);
            GUI.color = Color.white;

            HomeTitle(new Rect(0, 8 * s, w - pw + 40 * s, 150 * s), s);

            // The menu on the right.
            float px = w - pw + 36 * s, iw = pw - 72 * s, gap = 14 * s;
            var session = Session;
            bool ready = session != null && session.Profile != null;
            bool guest = !ready || string.IsNullOrEmpty(session.Profile.account);
            bool accounts = ready && session.Backend.SupportsAccounts;
            float accountH = !accounts ? 0f : guest ? 118 * s : 60 * s;
            float total = 30 * s + gap + (accountH > 0 ? accountH + gap : 0f) + 104 * s + gap + 84 * s + gap + 84 * s + 8 * s + 26 * s;
            float y = Mathf.Max(8 * s, (h - total) / 2f + 55 * s);

            var who = new GUIStyle(GUI.skin.label) { fontSize = (int)(24 * s), fontStyle = FontStyle.Bold, richText = true, wordWrap = false };
            who.normal.textColor = new Color(0.8f, 0.8f, 0.8f);
            string name = !ready ? "Connecting..." : guest ? "Playing as Guest" : session.Profile.account;
            string points = ready ? $"   ·   <color=#ffd84a>{session.Profile.fightPoints} pts</color>" : "";
            GUI.Label(new Rect(px, y - 4 * s, iw, 38 * s), name + points, who);
            y += 30 * s + gap;

            GUI.enabled = !(session?.Busy ?? false);
            if (accounts && guest)
            {
                // Big and gold, with a soft glow, so nobody misses it.
                var r = new Rect(px, y, iw, accountH);
                for (int i = 3; i >= 1; i--)
                    Fill(new Rect(r.x - i * 5 * s, r.y - i * 5 * s, r.width + i * 10 * s, r.height + i * 10 * s), new Color(1f, 0.82f, 0.23f, 0.08f));
                if (BigButton(r, "SIGN IN / CREATE ACCOUNT", "Save your points and fighters on any device", Gold, new Color(1f, 0.95f, 0.69f),
                        new Color(0.1f, 0.07f, 0f), 36, 19, 4f, s))
                    _ = session.OpenAccount();
                y += accountH + gap;
            }
            else if (accounts)
            {
                var r = new Rect(px, y, iw, accountH);
                Fill(r, new Color(0.25f, 0.63f, 0.29f));
                Fill(new Rect(r.x + 2 * s, r.y + 2 * s, r.width - 4 * s, r.height - 4 * s), new Color(0.11f, 0.16f, 0.11f));
                var line = new GUIStyle(who) { alignment = TextAnchor.MiddleLeft };
                line.normal.textColor = Color.white;
                GUI.Label(new Rect(r.x + 18 * s, r.y, r.width - 160 * s, r.height), "Signed in as " + session.Profile.account, line);
                var out_ = new GUIStyle(GUI.skin.button) { fontSize = (int)(18 * s), fontStyle = FontStyle.Bold };
                GUI.backgroundColor = Color.gray;
                if (GUI.Button(new Rect(r.xMax - 130 * s, r.y + 12 * s, 116 * s, r.height - 24 * s), "Sign out", out_)) _ = session.SignOut();
                GUI.backgroundColor = Color.white;
                y += accountH + gap;
            }
            GUI.enabled = true;

            if (BigButton(new Rect(px, y, iw, 104 * s), "QUICK FIGHT", "Pick fighters and go", new Color(0.85f, 0.2f, 0.12f), new Color(0.85f, 0.2f, 0.12f), Color.white, 42, 18, 0f, s))
                OpenSelect(false);
            y += 104 * s + gap;
            // Tag team: two fighters a side, tag in and out, with its own ladder.
            if (BigButton(new Rect(px, y, iw, 84 * s), "TAG TEAM", "Pick two fighters, tag in and out, climb the tag ladder", new Color(0.12f, 0.36f, 0.7f), new Color(0.3f, 0.6f, 1f), Color.white, 32, 16, 2f, s))
                OpenSelect(false, true);
            y += 84 * s + gap;
            float third = (iw - 2 * gap) / 3f;
            var grey = new Color(0.23f, 0.23f, 0.27f);
            var edge = new Color(0.33f, 0.33f, 0.37f);
            if (BigButton(new Rect(px, y, third, 84 * s), "LADDER", "Win trophies", grey, edge, Color.white, 28, 16, 2f, s))
                OpenSelect(true);
            if (BigButton(new Rect(px + third + gap, y, third, 84 * s), "SHOP", "Specials, weapons", grey, edge, Color.white, 28, 16, 2f, s))
                OpenShop();
            // The Trophy Case: gold edge, a little trophy, and how many are won.
            var tr = new Rect(px + 2 * (third + gap), y, third, 84 * s);
            int won = ready ? session.Profile.trophies.Count : 0;
            if (BigButton(tr, "TROPHIES", won == 0 ? "None yet" : $"{won} won", new Color(0.2f, 0.16f, 0.06f), Gold, Gold, 28, 16, 2f, s))
                OpenTrophyCase();
            DrawTrophy(new Rect(tr.x + 6 * s, tr.y + 6 * s, 20 * s, 25 * s), won > 0); // top left corner, clear of the title
            y += 84 * s + 8 * s;

            var note = new GUIStyle(GUI.skin.label) { fontSize = (int)(15 * s), alignment = TextAnchor.MiddleCenter, wordWrap = false };
            note.normal.textColor = new Color(0.75f, 0.75f, 0.75f);
            // "Signed in (Firebase)" is the guest's hidden sign-in, which reads oddly next to "Playing as Guest".
            string status = ready && !session.Status.StartsWith("Signed in (") ? session.Status : "";
            if (!touch.Active) status = (string.IsNullOrEmpty(status) ? "" : status + "     ") + "Enter: Quick Fight   T: Tag Team   L: Ladder   Y: Trophies";
            GUI.Label(new Rect(px, y, iw, 26 * s), status, note);
        }

        private static float HomePanelWidth(float w, float s) => Mathf.Max(w * 0.46f, 600 * s);

        /// The game's name in big letters with a black outline, over the group shot.
        private static void HomeTitle(Rect area, float s)
        {
            var top = new GUIStyle(GUI.skin.label) { fontSize = (int)(46 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
            var big = new GUIStyle(top) { fontSize = (int)(80 * s) };
            float wide = big.CalcSize(new GUIContent("STREET FIGHT")).x;
            if (wide > area.width - 24 * s)
            {
                float k = (area.width - 24 * s) / wide;
                big.fontSize = Mathf.Max(10, (int)(big.fontSize * k));
                top.fontSize = Mathf.Max(8, (int)(top.fontSize * k));
            }
            float topH = top.fontSize * 1.15f, bigH = big.fontSize * 1.15f;
            Outlined(new Rect(area.x, area.y, area.width, topH), "BUBBA'S", top, Color.white, 3f * s);
            Outlined(new Rect(area.x, area.y + topH * 0.85f, area.width, bigH), "STREET FIGHT", big, new Color(1f, 0.58f, 0.12f), 4f * s);
        }

        private static void Outlined(Rect r, string text, GUIStyle style, Color color, float edge)
        {
            style.normal.textColor = Color.black;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                GUI.Label(new Rect(r.x + Mathf.Cos(a) * edge, r.y + Mathf.Sin(a) * edge, r.width, r.height), text, style);
            }
            style.normal.textColor = color;
            GUI.Label(r, text, style);
        }

        /// A flat button with a border, a big title and a small line under it. Returns true when tapped.
        private static bool BigButton(Rect r, string title, string sub, Color fill, Color border, Color text, int titleSize, int subSize, float borderWidth, float s)
        {
            float b = borderWidth * s;
            var was = GUI.color;
            if (!GUI.enabled) GUI.color = new Color(1f, 1f, 1f, 0.6f);
            Fill(r, border);
            Fill(new Rect(r.x + b, r.y + b, r.width - 2 * b, r.height - 2 * b), fill);
            float titleH = titleSize * 1.25f * s, subH = subSize * 1.35f * s, top = r.y + (r.height - titleH - subH) / 2f;
            var big = new GUIStyle(GUI.skin.label) { fontSize = (int)(titleSize * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
            big.normal.textColor = text;
            // Shrink the title if a narrow screen can't fit it on one line.
            float wide = big.CalcSize(new GUIContent(title)).x;
            if (wide > r.width - 16 * s) big.fontSize = Mathf.Max(8, (int)(big.fontSize * (r.width - 16 * s) / wide));
            GUI.Label(new Rect(r.x, top, r.width, titleH), title, big);
            var small = new GUIStyle(big) { fontSize = (int)(subSize * s), fontStyle = FontStyle.Normal };
            small.normal.textColor = new Color(text.r, text.g, text.b, 0.85f);
            GUI.Label(new Rect(r.x, top + titleH, r.width, subH), sub, small);
            GUI.color = was;
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        /// See-through on the left, solid on the right. Tinted with GUI.color when drawn.
        private static Texture2D MakeFade()
        {
            var t = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int i = 0; i < 64; i++) t.SetPixel(i, 0, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, i / 63f)));
            t.Apply();
            return t;
        }

        /// The small HOME button in the top left of the select screen and the shop.
        private void HomeButton(float s)
        {
            var style = new GUIStyle(GUI.skin.button) { fontSize = (int)(16 * s), fontStyle = FontStyle.Bold };
            GUI.backgroundColor = new Color(0.35f, 0.35f, 0.4f);
            if (GUI.Button(new Rect(10 * s, 10 * s, (touch.Active ? 110 : 150) * s, 34 * s), touch.Active ? "HOME" : "HOME  (Esc)", style)) GoHome();
            GUI.backgroundColor = Color.white;
        }

        /// The shop from the home screen: pick a fighter, then buy and equip its specials and weapons.
        private void HomeShop(float s)
        {
            float w = Screen.width, h = Screen.height;
            Fill(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, 0.7f));
            var title = new GUIStyle(GUI.skin.label) { fontSize = (int)(40 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            title.normal.textColor = new Color(1f, 0.85f, 0.2f);
            GUI.Label(new Rect(0, h * 0.03f, w, 56 * s), "SHOP", title);
            HomeButton(s);

            float cardsW = Mathf.Min(520 * s, w * 0.6f);
            var cardsArea = new Rect((w - cardsW) / 2f, h * 0.03f + 58 * s, cardsW, 0);
            int clicked = FighterCards(cardsArea, shopPick, s, out float cardsH, true);
            if (clicked >= 0 && clicked != shopPick)
            {
                shopPick = clicked;
                loadoutTried = null;
            }
            float top = cardsArea.y + cardsH + 10 * s;

            var session = Session;
            var label = new GUIStyle(GUI.skin.label) { fontSize = (int)(18 * s), alignment = TextAnchor.MiddleCenter, wordWrap = true };
            if (session == null || !session.Ready)
            {
                GUI.Label(new Rect(0, top, w, 40 * s), session?.Status ?? "Connecting...", label);
                return;
            }
            var def = roster[shopPick];
            if (!session.Unlocked(def.fighterId))
            {
                // Locked fighters: unlock them here first.
                var item = UnlockItem(def);
                GUI.Label(new Rect(0, top + 10 * s, w, 30 * s), $"{def.displayName} is locked.   You have {session.Profile.fightPoints} points.", label);
                GUI.enabled = !session.Busy && item != null;
                var r = new Rect(w / 2f - 170 * s, top + 50 * s, 340 * s, 64 * s);
                if (BigButton(r, $"UNLOCK FOR {item?.cost ?? 0} PTS", "Then shop for its specials", Gold, Gold, new Color(0.1f, 0.07f, 0f), 26, 15, 0f, s))
                    _ = session.Buy(item.id);
                GUI.enabled = true;
                GUI.Label(new Rect(0, r.yMax + 8 * s, w, 26 * s), session.Status, new GUIStyle(label) { fontSize = (int)(15 * s) });
                return;
            }
            // Equipping changes the picked fighter's loadout, so bring that fighter's loadout out first.
            if (session.Profile.selectedFighter != def.fighterId)
            {
                if (!switchingLoadout && !session.Busy && loadoutTried != def.fighterId) ShopSwitch(session, def);
                GUI.Label(new Rect(0, top + 10 * s, w, 30 * s), loadoutTried == def.fighterId && !switchingLoadout ? session.Status : "Loading...", label);
                return;
            }
            Shop(session, s, def, top);
        }

        private async void ShopSwitch(GameSession session, FighterDef def)
        {
            switchingLoadout = true;
            loadoutTried = def.fighterId;
            try { await SwitchLoadout(session, def); }
            finally { switchingLoadout = false; }
        }
    }
}
