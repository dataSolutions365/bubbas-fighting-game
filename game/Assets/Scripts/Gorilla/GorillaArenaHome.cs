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
            OnlineClose(); // leaving PLAY ONLINE's screens leaves the room
            onHome = true;
            shopOpen = false;
            trophyCaseOpen = false;
            cardsOpen = false;
            learnOpen = false;
            trophyNew = null;
        }

        /// Keys for the home screen and the shop. Returns true when the select screen's keys should wait.
        private bool HomeKeys()
        {
            if (onHome && onTitle) return true; // the title screen takes any key itself (in OnGUI)
            if (onHome)
            {
                if (Key(KeyCode.Return, true) || Key(KeyCode.Space, true)) OpenSelect(false);
                else if (Key(KeyCode.L, true)) OpenSelect(true);
                else if (Key(KeyCode.T, true)) OpenSelect(false, true);
                else if (Key(KeyCode.Y, true)) OpenTrophyCase();
                else if (Key(KeyCode.F, true)) OpenCards();
                else if (Key(KeyCode.M, true)) OpenLearn();
                return true;
            }
            if (Key(KeyCode.Escape, true))
            {
                GoHome();
                return true;
            }
            return shopOpen || trophyCaseOpen || cardsOpen || learnOpen;
        }

        // Champions of the Realm art (1920 x 1080). Unity may resize the files to a square on
        // import, so their 16:9 shape is kept here and they are cropped, never stretched.
        private Texture2D homeArt, titleArt;
        private const float ArtAspect = 16f / 9f;
        private bool onTitle = true; // the title screen comes first, once, when the game opens

        /// Fills the screen with the art like a photo: cropped, never stretched. When the screen
        /// is wider than the art (a phone on its side), the sky is cut and the feet stay in.
        private static void DrawCover(Texture tex, float keepBottom)
        {
            float w = Screen.width, h = Screen.height, a = w / Mathf.Max(1f, h);
            Rect uv = a >= ArtAspect
                ? new Rect(0f, (1f - ArtAspect / a) * keepBottom, 1f, ArtAspect / a)
                : new Rect((1f - a / ArtAspect) / 2f, 0f, a / ArtAspect, 1f);
            GUI.DrawTextureWithTexCoords(new Rect(0, 0, w, h), tex, uv);
        }

        /// Bubba's occasion: one chosen day in Chicago (UTC-6 all December, no
        /// daylight saving). That day the game is "Champions of the Realm"; every other
        /// day it is the normal name, so it changes back on its own. The web page makes the
        /// same check in game/Web/bubba-occasion.js.
        public static bool IsOccasion(System.DateTime utcNow)
        {
            var chicago = utcNow.AddHours(-6);
            return false;
        }

        /// Only Bubba's private copy has his name (Preston, 22 Dec 2026): the public
        /// game is always plain "Champions of the Realm". The private build adds BUBBA_PRIVATE to the
        /// scripting defines (Player Settings > Scripting Define Symbols, WebGL).
#if BUBBA_PRIVATE
        public const bool OccasionEdition = true;
#else
        public const bool OccasionEdition = false;
#endif

        private static bool OccasionToday => OccasionEdition && IsOccasion(System.DateTime.UtcNow);

        /// CHAMPIONS / OF THE / REALM in gold letters with a black outline. On Bubba's occasion
        /// BUBBA'S goes on top, and the letters shrink so the logo stays the same height.
        private static float RealmLogo(Rect area, float size, TextAnchor align, float s)
        {
            bool occasion = OccasionToday;
            if (occasion) size *= 0.81f;
            var big = new GUIStyle(GUI.skin.label) { fontSize = (int)(size * s), fontStyle = FontStyle.Bold, alignment = align, wordWrap = false, clipping = TextClipping.Overflow };
            float wide = big.CalcSize(new GUIContent("CHAMPIONS")).x;
            if (wide > area.width) big.fontSize = Mathf.Max(10, (int)(big.fontSize * area.width / wide));
            var mid = new GUIStyle(big) { fontSize = Mathf.Max(8, (int)(big.fontSize * 0.42f)) };
            var gold = new Color(1f, 0.8f, 0.36f);
            float y = area.y, bigH = big.fontSize * 1.1f, midH = mid.fontSize * 1.3f;
            if (occasion)
            {
                var bubba = new GUIStyle(big) { fontSize = Mathf.Max(8, (int)(big.fontSize * 0.6f)) };
                float bubbaH = bubba.fontSize * 1.1f;
                Outlined(new Rect(area.x, y, area.width, bubbaH), "", bubba, gold, 2.5f * s);
                y += bubbaH * 0.92f;
            }
            Outlined(new Rect(area.x, y, area.width, bigH), "CHAMPIONS", big, gold, 3f * s);
            y += bigH * 0.92f;
            Outlined(new Rect(area.x, y, area.width, midH), "~ OF THE ~", mid, gold, 2f * s);
            y += midH * 0.9f;
            Outlined(new Rect(area.x, y, area.width, bigH), "REALM", big, gold, 3f * s);
            return y + bigH;
        }

        /// The first screen: the three giants and the name, then a tap (or any key) opens the menu.
        private void TitleScreen(float s)
        {
            float w = Screen.width, h = Screen.height;
            Fill(new Rect(0, 0, w, h), Color.black);
            if (titleArt == null) titleArt = Resources.Load<Texture2D>("Home/title");
            if (titleArt != null) DrawCover(titleArt, 0.75f); // keep the sky for the name
            // A little darker at the bottom so the words read over the rocks.
            Fill(new Rect(0, h - 110 * s, w, 110 * s), new Color(0f, 0f, 0f, 0.4f));

            // Top left, over the smoke, clear of the three faces.
            RealmLogo(new Rect(24 * s, 12 * s, Mathf.Min(360 * s, w * 0.3f), 0), 64, TextAnchor.MiddleCenter, s);

            var tap = new GUIStyle(GUI.skin.label) { fontSize = (int)(34 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            if (OccasionToday)
            {
                var hbd = new GUIStyle(tap) { fontSize = (int)(30 * s) };
                Outlined(new Rect(0, h - 140 * s, w, 46 * s), "", hbd, new Color(1f, 0.8f, 0.36f), 2f * s);
            }
            float pulse = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(GorillaClock.time * 2.2f));
            var c = new Color(1f, 1f, 1f, pulse);
            var was = GUI.color;
            GUI.color = c;
            Outlined(new Rect(0, h - 92 * s, w, 60 * s), touch.Active ? "TAP TO START" : "CLICK OR PRESS ANY KEY", tap, Color.white, 2f * s);
            GUI.color = was;

            var e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode != KeyCode.None) { onTitle = false; e.Use(); }
            if (GUI.Button(new Rect(0, 0, w, h), GUIContent.none, GUIStyle.none)) onTitle = false;
        }

        private void HomeScreen(float uiScale)
        {
            float w = Screen.width, h = Screen.height, s = h / 720f;
            if (onTitle)
            {
                TitleScreen(s);
                return;
            }
            Fill(new Rect(0, 0, w, h), Color.black);
            if (homeArt == null) homeArt = Resources.Load<Texture2D>("Home/home");
            if (homeArt != null) DrawCover(homeArt, 0.6f);

            // A darker band down the left for the menu, fading into the art.
            if (homeFade == null) homeFade = MakeFade();
            float colX = 30 * s, colW = Mathf.Min(340 * s, w * 0.34f), band = colX + colW + 30 * s;
            Fill(new Rect(0, 0, band, h), new Color(0f, 0f, 0f, 0.62f));
            GUIUtility.RotateAroundPivot(180f, new Vector2(band + 80 * s, h / 2f));
            GUI.color = new Color(0f, 0f, 0f, 0.62f);
            GUI.DrawTexture(new Rect(band, 0, 160 * s, h), homeFade); // turned around: dark on the menu side
            GUI.color = Color.white;
            GUI.matrix = Matrix4x4.identity;

            float y = RealmLogo(new Rect(colX, 14 * s, colW, 0), 58, TextAnchor.MiddleCenter, s) + 10 * s;

            // The player card: who you are, your points, and a big gold sign-in for guests.
            var session = Session;
            bool ready = session != null && session.Profile != null;
            bool guest = !ready || string.IsNullOrEmpty(session.Profile.account);
            bool accounts = ready && session.Backend.SupportsAccounts;
            var who = new GUIStyle(GUI.skin.label) { fontSize = (int)(20 * s), fontStyle = FontStyle.Bold, richText = true, wordWrap = false, clipping = TextClipping.Overflow };
            who.normal.textColor = new Color(0.9f, 0.9f, 0.9f);
            string name = !ready ? "Connecting..." : guest ? "Guest" : session.Profile.account;
            string points = ready ? $"   <color=#ffd84a>{session.Profile.fightPoints} pts</color>" : "";
            GUI.Label(new Rect(colX, y, colW, 30 * s), name + points, who);
            y += 32 * s;
            GUI.enabled = !(session?.Busy ?? false);
            if (accounts && guest)
            {
                var r = new Rect(colX, y, colW, 82 * s);
                for (int i = 2; i >= 1; i--)
                    Fill(new Rect(r.x - i * 4 * s, r.y - i * 4 * s, r.width + i * 8 * s, r.height + i * 8 * s), new Color(0.3f, 0.6f, 1f, 0.12f));
                // Bright blue, so it stands out but BATTLE stays the main gold button.
                if (BigButton(r, "SIGN IN / CREATE ACCOUNT", "Save your points on any device", new Color(0.13f, 0.45f, 0.9f), new Color(0.55f, 0.8f, 1f), Color.white, 24, touch.Active ? 17 : 14, 3f, s))
                    _ = session.OpenAccount();
                y += 82 * s + 18 * s;
            }
            else if (accounts)
            {
                var out_ = new GUIStyle(GUI.skin.button) { fontSize = (int)(15 * s), fontStyle = FontStyle.Bold };
                GUI.backgroundColor = Color.gray;
                if (GUI.Button(new Rect(colX, y, 120 * s, 30 * s), "Sign out", out_)) _ = session.SignOut();
                GUI.backgroundColor = Color.white;
                y += 30 * s + 18 * s;
            }
            GUI.enabled = true;

            // The menu: only modes that work today.
            if (MenuRow(new Rect(colX, y, colW, 60 * s), "CAMPAIGN", "Beat every fighter, the boss last", s, touch.Active)) OpenSelect(true);
            y += 70 * s;
            if (MenuRow(new Rect(colX, y, colW, 60 * s), "TAG TEAM", "Two fighters a side, tag in and out", s, touch.Active)) OpenSelect(false, true);
            y += 70 * s;
            // Only in a build that has the online relay in it.
            if (Bubba.Online.OnlineTransports.Available)
            {
                if (MenuRow(new Rect(colX, y, colW, 60 * s), "PLAY ONLINE", "Fight someone on their own device", s, touch.Active)) OpenOnline();
                y += 70 * s;
            }
            if (MenuRow(new Rect(colX, y, colW, 60 * s), "FIGHTER CARDS", "Level up and power up your fighters", s, touch.Active)) OpenCards();
            y += 70 * s;
            if (MenuRow(new Rect(colX, y, colW, 60 * s), "SHOP", "Specials, weapons and fighters", s, touch.Active)) OpenShop();
            y += 70 * s;
            // The Trophy Case, with how many are won and a little gold trophy on the bar.
            int won = ready ? session.Profile.trophies.Count : 0;
            var trophyRow = new Rect(colX, y, colW, 60 * s);
            if (MenuRow(trophyRow, "TROPHIES", won == 0 ? "Win the Campaign to earn one" : $"{won} won. See your Trophy Case", s, touch.Active)) OpenTrophyCase();
            DrawTrophy(new Rect(trophyRow.xMax - 46 * s, trophyRow.y + 8 * s, 36 * s, 44 * s), won > 0);
            y += 70 * s;
            if (MenuRow(new Rect(colX, y, colW, 60 * s), "LEARN MOVES", "Watch every fighter's moves", s, touch.Active)) OpenLearn();
            y += 70 * s;

            // The big gold battle button, bottom middle, under the fighters' feet.
            float bw = Mathf.Min(400 * s, w * 0.4f), bh = 88 * s;
            float bx = Mathf.Max(band + 10 * s, (w - bw) / 2f);
            var battle = new Rect(bx, h - bh - 22 * s, bw, bh);
            Fill(new Rect(battle.x - 6 * s, battle.y - 6 * s, battle.width + 12 * s, battle.height + 12 * s), new Color(0f, 0f, 0f, 0.45f));
            if (BigButton(battle, "BATTLE", "Pick your fighter and fight", Gold, new Color(1f, 0.95f, 0.69f), new Color(0.1f, 0.07f, 0f), 40, touch.Active ? 18 : 16, 3f, s))
                OpenSelect(false);

            var note = new GUIStyle(GUI.skin.label) { fontSize = (int)(14 * s), wordWrap = true };
            note.normal.textColor = new Color(0.8f, 0.8f, 0.8f);
            // "Signed in (Firebase)" is the guest's hidden sign-in, which reads oddly next to "Guest".
            string status = ready && !session.Status.StartsWith("Signed in (") ? session.Status : "";
            if (!touch.Active) status = (string.IsNullOrEmpty(status) ? "" : status + "\n") + "Enter Battle  L Campaign  T Tag  F Cards  Y Trophies";
            GUI.Label(new Rect(colX, Mathf.Max(y, h - 60 * s), colW, 50 * s), status, note);
        }

        /// One menu line like the art's: a dark bar with a gold edge, a big name and a short line under it.
        private static bool MenuRow(Rect r, string title, string sub, float s, bool phone)
        {
            Fill(r, new Color(0.05f, 0.04f, 0.03f, 0.72f));
            Fill(new Rect(r.x, r.y, 5 * s, r.height), Gold);
            Fill(new Rect(r.x, r.yMax - 1.5f * s, r.width, 1.5f * s), new Color(1f, 0.82f, 0.23f, 0.35f));
            var big = new GUIStyle(GUI.skin.label) { fontSize = (int)(26 * s), fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
            big.normal.textColor = Color.white;
            var small = new GUIStyle(big) { fontSize = (int)((phone ? 16 : 13) * s), fontStyle = FontStyle.Normal }; // phones: big enough to read
            small.normal.textColor = new Color(0.85f, 0.8f, 0.65f);
            GUI.Label(new Rect(r.x + 18 * s, r.y + (phone ? 1 : 4) * s, r.width - 24 * s, 32 * s), title, big);
            GUI.Label(new Rect(r.x + 18 * s, r.y + (phone ? 33 : 35) * s, r.width - 24 * s, 24 * s), sub, small);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        private static float HomePanelWidth(float w, float s) => Mathf.Max(w * 0.46f, 600 * s);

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
            if (PhoneMenus) { PhoneHomeButton(s); return; }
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

            bool phone = PhoneMenus;
            float u = PhoneUnit(s);
            float cardsW = phone ? w * 0.36f : Mathf.Min(520 * s, w * 0.6f);
            var cardsArea = phone ? new Rect(8 * u, 56 * u, cardsW, 0) : new Rect((w - cardsW) / 2f, h * 0.03f + 58 * s, cardsW, 0);
            int clicked = FighterCards(cardsArea, shopPick, phone ? Mathf.Max(s, cardsW / 520f) : s, out float cardsH, true, -1, phone ? 4 : 0);
            if (clicked >= 0 && clicked != shopPick)
            {
                shopPick = clicked;
                loadoutTried = null;
            }
            float top = cardsArea.y + cardsH + 10 * s;
            if (phone)
            {
                // On a phone the shop sits to the right of the fighters, from just under the title.
                shopLeft = cardsArea.xMax + 10 * u;
                top = 56 * u;
            }
            else shopLeft = -1f;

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
