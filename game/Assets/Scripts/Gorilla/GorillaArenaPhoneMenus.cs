using Bubba.Backend;
using UnityEngine;
using Cards = Bubba.Backend.FighterCards;

namespace Bubba.Gorilla
{
    /// Menus on a phone (or any short screen): the desktop layouts shrink everything to fit a
    /// 720-high design, which leaves words and buttons too small for a finger. These layouts
    /// use fewer, bigger things instead. Computers keep the desktop layouts.
    public partial class GorillaArena
    {
        /// Phones and short screens get the big-button menus.
        private bool PhoneMenus => touch.Active || Screen.height < 520;

        /// One unit of a phone menu: a point of a 420-high screen, never smaller than the desktop scale.
        private static float PhoneUnit(float s) => Mathf.Max(s, Screen.height / 420f);

        /// The HOME button on a phone: a big, bright button in the top left corner.
        private void PhoneHomeButton(float s)
        {
            float u = PhoneUnit(s);
            var style = new GUIStyle(GUI.skin.button) { fontSize = (int)(20 * u), fontStyle = FontStyle.Bold };
            style.normal.textColor = style.hover.textColor = style.active.textColor = Color.white;
            var r = new Rect(4 * u, 4 * u, 118 * u, 44 * u);
            Fill(new Rect(r.x - 2 * u, r.y - 2 * u, r.width + 4 * u, r.height + 4 * u), new Color(1f, 0.85f, 0.3f, 0.9f));
            GUI.backgroundColor = new Color(0.25f, 0.25f, 0.32f);
            if (GUI.Button(r, "HOME", style)) GoHome();
            GUI.backgroundColor = Color.white;
        }

        /// Fighter Cards on a phone: one big card with arrows to flip through the fighters,
        /// and beside it what the card means and the POWER UP button.
        private void CardsScreenPhone(float s)
        {
            float w = Screen.width, h = Screen.height, u = PhoneUnit(s);
            Fill(new Rect(0, 0, w, h), new Color(0.04f, 0.035f, 0.05f, 0.97f));
            var title = new GUIStyle(GUI.skin.label) { fontSize = (int)(30 * u), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            title.normal.textColor = Gold;
            GUI.Label(new Rect(0, 4 * u, w, 44 * u), "FIGHTER CARDS", title);
            PhoneHomeButton(s);
            if (portraits == null) MakePortraits();
            var profile = CardProfile;
            var points = new GUIStyle(GUI.skin.label) { fontSize = (int)(20 * u), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
            points.normal.textColor = Gold;
            GUI.Label(new Rect(w - 220 * u, 4 * u, 208 * u, 44 * u), profile != null ? $"{profile.fightPoints} pts" : "Connecting...", points);

            var help = new GUIStyle(GUI.skin.label) { fontSize = (int)(16 * u), alignment = TextAnchor.MiddleCenter, wordWrap = true };
            help.normal.textColor = new Color(0.9f, 0.9f, 0.9f);
            GUI.Label(new Rect(12 * u, 50 * u, w - 24 * u, 26 * u), "Your fighters get stronger as they win. Tap the arrows to see each card.", help);

            int n = roster.Length;
            if (n == 0) return;
            cardPick = (cardPick % n + n) % n;

            // Left: the arrows and the big card.
            float top = 84 * u, bottom = h - 10 * u, arrowW = 52 * u, gap = 8 * u;
            float ch = bottom - top - 26 * u, cw = Mathf.Min(ch / 1.45f, w * 0.34f);
            ch = Mathf.Min(ch, cw * 1.6f);
            float lx = 10 * u;
            var arrow = new GUIStyle(GUI.skin.button) { fontSize = (int)(34 * u), fontStyle = FontStyle.Bold };
            arrow.normal.textColor = arrow.hover.textColor = arrow.active.textColor = Gold;
            float ay = top + ch / 2f - 50 * u;
            if (GUI.Button(new Rect(lx, ay, arrowW, 100 * u), "<", arrow)) cardPick = (cardPick - 1 + n) % n;
            var card = new Rect(lx + arrowW + gap + 3 * u, top + 3 * u, cw, ch);
            DrawCard(card, cardPick, profile, true, cw / 230f);
            float rx = card.xMax + 3 * u + gap;
            if (GUI.Button(new Rect(rx, ay, arrowW, 100 * u), ">", arrow)) cardPick = (cardPick + 1) % n;
            var count = new GUIStyle(GUI.skin.label) { fontSize = (int)(16 * u), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            count.normal.textColor = new Color(0.8f, 0.8f, 0.8f);
            GUI.Label(new Rect(card.x, card.yMax + 4 * u, card.width, 22 * u), $"{cardPick + 1} of {n}", count);

            // Right: what this card means and what to do next.
            float px = rx + arrowW + 16 * u, pw = w - px - 12 * u, py = top;
            var def = roster[cardPick];
            var name = new GUIStyle(GUI.skin.label) { fontSize = (int)(26 * u), fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Clip };
            name.normal.textColor = Color.white;
            float nw = name.CalcSize(new GUIContent(def.displayName.ToUpper())).x;
            if (nw > pw) name.fontSize = Mathf.Max(12, (int)(name.fontSize * pw / nw));
            GUI.Label(new Rect(px, py, pw, 34 * u), def.displayName.ToUpper(), name);
            py += 36 * u;
            if (profile == null) return;
            var line = new GUIStyle(GUI.skin.label) { fontSize = (int)(17 * u), wordWrap = true };
            line.normal.textColor = new Color(0.9f, 0.9f, 0.9f);
            bool owned = Session.Unlocked(def.fighterId);
            int lvl = Cards.LevelOf(profile, def.fighterId), stars = Cards.StarsOf(profile, def.fighterId);
            long xp = Cards.XpOf(profile, def.fighterId);
            string toNext = lvl >= Cards.MaxLevel ? "Top level reached!" : $"Level {lvl}.  {xp - Cards.XpForLevel(lvl)} of {Cards.XpToNext(lvl)} XP to level {lvl + 1}.";
            GUI.Label(new Rect(px, py, pw, 26 * u), toNext, line);
            py += 28 * u;
            XpBar(new Rect(px, py, pw, 14 * u), xp);
            py += 22 * u;
            var how = new GUIStyle(line) { fontSize = (int)(15 * u) };
            how.normal.textColor = new Color(0.8f, 0.78f, 0.7f);
            string howText = $"Win a fight: +{Cards.XpWin} XP.  Lose: +{Cards.XpLoss} XP.  Each level adds 3% damage and health.";
            float howH = how.CalcHeight(new GUIContent(howText), pw);
            GUI.Label(new Rect(px, py, pw, howH), howText, how);
            py += howH + 10 * u;

            float bh = 64 * u, by = Mathf.Min(py, bottom - bh - 30 * u);
            var button = new Rect(px, by, pw, bh);
            if (!owned)
            {
                PhoneLockedButton(button, "CARD LOCKED", "Unlock this fighter in the Shop", u);
                return;
            }
            if (stars >= Cards.MaxStars)
            {
                PhoneLockedButton(button, "FULLY POWERED UP!", "This card is as strong as it gets", u);
                return;
            }
            int next = stars + 1;
            long cost = Cards.PromoteCost(next);
            int needLevel = Cards.PromoteLevel(next);
            bool levelOk = lvl >= needLevel, pointsOk = profile.fightPoints >= cost;
            if (!levelOk) PhoneLockedButton(button, $"POWER UP: LOCKED", $"Opens at level {needLevel}. Win fights to get there.", u);
            else if (!pointsOk) PhoneLockedButton(button, $"POWER UP: {cost} PTS", $"You need {cost - profile.fightPoints} more points", u);
            else
            {
                GUI.enabled = !Session.Busy;
                if (BigButton(button, $"POWER UP  {next}/{Cards.MaxStars}", $"+6% damage and health for {cost} points", new Color(0.45f, 0.25f, 0.85f), new Color(0.75f, 0.6f, 1f), Color.white, 24, 15, 3f, u))
                    PowerUp(def.fighterId);
                GUI.enabled = true;
            }
            if (!string.IsNullOrEmpty(cardMessage))
                GUI.Label(new Rect(px, button.yMax + 4 * u, pw, 26 * u), cardMessage, line);
        }

        /// A grey box that looks like a button you can't press yet, with big readable words.
        private static void PhoneLockedButton(Rect r, string title, string sub, float u)
        {
            Fill(r, new Color(0.45f, 0.45f, 0.5f));
            Fill(new Rect(r.x + 2 * u, r.y + 2 * u, r.width - 4 * u, r.height - 4 * u), new Color(0.16f, 0.16f, 0.2f));
            var big = new GUIStyle(GUI.skin.label) { fontSize = (int)(22 * u), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Clip };
            big.normal.textColor = new Color(0.85f, 0.85f, 0.88f);
            float tw = big.CalcSize(new GUIContent(title)).x;
            if (tw > r.width - 12 * u) big.fontSize = Mathf.Max(10, (int)(big.fontSize * (r.width - 12 * u) / tw));
            GUI.Label(new Rect(r.x, r.y + 4 * u, r.width, r.height * 0.55f), title, big);
            var small = new GUIStyle(big) { fontSize = (int)(15 * u), fontStyle = FontStyle.Normal, wordWrap = true };
            small.normal.textColor = Gold;
            GUI.Label(new Rect(r.x + 6 * u, r.y + r.height * 0.5f, r.width - 12 * u, r.height * 0.48f), sub, small);
        }

        /// Where the shop starts on a phone (to the right of the fighters), or below 0 for the desktop layout.
        private float shopLeft = -1f;

        /// The home screen's shop on a phone: one tall row for each special and weapon, the name on
        /// top, what it does under it, and a big BUY / EQUIP button on the right.
        private void ShopPhone(GameSession session, float s, FighterDef def, float top,
            System.Collections.Generic.List<CatalogAbility> list, System.Collections.Generic.List<CatalogAbility> weapons)
        {
            float u = PhoneUnit(s), w = Screen.width, h = Screen.height;
            var box = new Rect(shopLeft, top, w - shopLeft - 8 * u, h - top - 6 * u);
            Fill(box, new Color(0.06f, 0.055f, 0.07f, 0.92f));
            Fill(new Rect(box.x, box.y, box.width, 3 * u), Gold);
            float x = box.x + 10 * u, iw = box.width - 20 * u;
            var head = new GUIStyle(GUI.skin.label) { fontSize = (int)(19 * u), fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Clip };
            head.normal.textColor = Gold;
            string header = $"{def.displayName.ToUpper()}   {session.Profile.fightPoints} pts";
            float hw = head.CalcSize(new GUIContent(header)).x;
            if (hw > iw) head.fontSize = Mathf.Max(10, (int)(head.fontSize * iw / hw));
            GUI.Label(new Rect(x, box.y + 6 * u, iw, 26 * u), header, head);
            var hint = new GUIStyle(GUI.skin.label) { fontSize = (int)(14 * u), wordWrap = false, clipping = TextClipping.Clip };
            hint.normal.textColor = new Color(0.85f, 0.85f, 0.85f);
            GUI.Label(new Rect(x, box.y + 30 * u, iw, 20 * u), "Bring 2 specials and 1 weapon into a fight.", hint);

            int rows = list.Count + weapons.Count + (weapons.Count > 0 ? 1 : 0);
            float y = box.y + 54 * u, room = box.yMax - y - (session.Status.StartsWith("Signed in (") ? 4 * u : 22 * u);
            float rowH = Mathf.Clamp(room / Mathf.Max(1, rows), 26 * u, 52 * u);
            // A section heading is shorter than a row.
            float headH = Mathf.Min(rowH, 24 * u);
            if (weapons.Count > 0) rowH = Mathf.Clamp((room - headH) / Mathf.Max(1, rows - 1), 26 * u, 52 * u);
            GUI.enabled = !session.Busy;
            foreach (var a in list)
            {
                int bars = GorillaFighter.BarsFor(abilityLibrary.Find(a.id));
                string sub = $"{GorillaFighter.TierName(bars)}, {bars} bar{(bars > 1 ? "s" : "")}.  {a.description}";
                PhoneShopRow(session, a, a.name, sub, new Rect(x, y, iw, rowH), u, session.Profile.equippedAbilities.Contains(a.id), () => session.ToggleEquip(a.id));
                y += rowH;
            }
            if (weapons.Count > 0)
            {
                GUI.enabled = true;
                var wh = new GUIStyle(head) { fontSize = (int)(16 * u) };
                GUI.Label(new Rect(x, y, iw, headH), "WEAPONS  (carry one)", wh);
                y += headH;
                GUI.enabled = !session.Busy;
                foreach (var a in weapons)
                {
                    PhoneShopRow(session, a, a.name, a.description, new Rect(x, y, iw, rowH), u, session.Profile.equippedWeapons.Contains(a.id), () => session.ToggleWeapon(a.id));
                    y += rowH;
                }
            }
            GUI.enabled = true;
            if (!session.Status.StartsWith("Signed in (")) GUI.Label(new Rect(x, box.yMax - 22 * u, iw, 20 * u), session.Status, hint);
        }

        private static void PhoneShopRow(GameSession session, CatalogAbility a, string title, string sub, Rect r, float u, bool equipped, System.Func<System.Threading.Tasks.Task> toggle)
        {
            bool owned = session.Profile.ownedAbilities.Contains(a.id);
            float bw = 112 * u, bh = Mathf.Min(r.height - 6 * u, 44 * u);
            // A thin line between rows.
            Fill(new Rect(r.x, r.yMax - 1, r.width, 1), new Color(1f, 1f, 1f, 0.08f));
            float tw = r.width - bw - 10 * u;
            bool twoLines = r.height >= 38 * u;
            var name = new GUIStyle(GUI.skin.label) { fontSize = (int)((twoLines ? 17 : 15) * u), fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Clip, padding = new RectOffset(0, 0, 0, 0) };
            name.normal.textColor = equipped ? new Color(0.55f, 1f, 0.55f) : Color.white;
            var desc = new GUIStyle(GUI.skin.label) { fontSize = (int)(13 * u), wordWrap = false, clipping = TextClipping.Clip, padding = new RectOffset(0, 0, 0, 0) };
            desc.normal.textColor = new Color(0.78f, 0.78f, 0.78f);
            if (twoLines)
            {
                GUI.Label(new Rect(r.x, r.y + 3 * u, tw, r.height * 0.5f), title, name);
                GUI.Label(new Rect(r.x, r.y + r.height * 0.5f, tw, r.height * 0.5f - 2 * u), sub, desc);
            }
            else GUI.Label(new Rect(r.x, r.y, tw, r.height), title, new GUIStyle(name) { alignment = TextAnchor.MiddleLeft });

            var b = new Rect(r.xMax - bw, r.y + (r.height - bh) / 2f, bw, bh);
            var style = new GUIStyle(GUI.skin.button) { fontSize = (int)(17 * u), fontStyle = FontStyle.Bold };
            style.normal.textColor = style.hover.textColor = style.active.textColor = Color.white;
            GUI.backgroundColor = !owned ? new Color(1f, 0.75f, 0.15f) : equipped ? new Color(0.2f, 0.8f, 0.3f) : new Color(0.35f, 0.45f, 0.9f);
            if (!owned)
            {
                if (GUI.Button(b, $"BUY {a.cost}", style)) _ = session.Buy(a.id);
            }
            else if (GUI.Button(b, equipped ? "EQUIPPED" : "EQUIP", style)) _ = toggle();
            GUI.backgroundColor = Color.white;
        }
    }
}
