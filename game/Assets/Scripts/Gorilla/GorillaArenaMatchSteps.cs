using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Starting a match takes three screens, one job each, so no button ever sits on another:
    ///   1. MATCH: Quick Fight, Ladder, Tag Team or Tag Ladder.
    ///   2. FIGHTER: your fighter (and the CPU rival, or both teams in tag team).
    ///   3. ARENA (Quick Fight and Tag Team) or the LADDER (Ladder and Tag Ladder), then FIGHT!
    /// Every screen has the same bar along the bottom: BACK on the left, the next step on the right.
    public partial class GorillaArena
    {
        private enum SelectStep { Match, Fighter, Arena, Ladder }

        private SelectStep selectStep = SelectStep.Match;
        private float selectStepAt;
        private int matchCursor; // the match tile the keyboard is on

        private static readonly string[] MatchNames = { "QUICK FIGHT", "LADDER", "TAG TEAM", "TAG LADDER" };
        private static readonly string[] MatchLines =
        {
            "You against one CPU fighter.\nYou pick the arena.",
            "Beat every fighter in a row, the boss last.\nWin a trophy.",
            "Two fighters a side. Tag in and out.\nYou pick the arena.",
            "Your team against every team.\nWin a trophy.",
        };

        /// Which match tile the current mode is.
        private int MatchIndex => (tagMode ? 2 : 0) + (ladderMode ? 1 : 0);

        private void GoToStep(SelectStep step)
        {
            selectStep = step;
            selectStepAt = Time.unscaledTime;
        }

        /// Sets the mode from a match tile and moves on to picking fighters.
        private void PickMatch(int i)
        {
            matchCursor = i;
            ladderMode = i == 1 || i == 3;
            tagMode = (i == 2 || i == 3) && roster.Length >= 2;
            if (tagMode)
            {
                playerPartner = FixPartner(playerPick, playerPartner);
                rivalPartner = FixPartner(rivalPick, rivalPartner);
            }
            GoToStep(SelectStep.Fighter);
        }

        /// NEXT on the fighter screen: buys a locked fighter first, otherwise on to the arenas or the ladder.
        private void FighterNext()
        {
            if (PlayerLocked)
            {
                var item = UnlockItem(LockedDef);
                if (item != null && Session.Ready && !Session.Busy) _ = Session.Buy(item.id);
                return;
            }
            if (tagMode)
            {
                playerPartner = FixPartner(playerPick, playerPartner);
                rivalPartner = FixPartner(rivalPick, rivalPartner);
            }
            GoToStep(ladderMode ? SelectStep.Ladder : SelectStep.Arena);
        }

        private void StepBack()
        {
            switch (selectStep)
            {
                case SelectStep.Match: GoHome(); break;
                case SelectStep.Fighter: GoToStep(SelectStep.Match); break;
                default: GoToStep(SelectStep.Fighter); break;
            }
        }

        /// Keys on the three screens. Esc (handled with the home keys) goes back one screen.
        private void SelectStepKeys()
        {
            HideArenaProps();
            bool go = Key(KeyCode.Return, true) || Key(KeyCode.Space, true);
            if (Key(KeyCode.Backspace, true)) { StepBack(); return; }
            switch (selectStep)
            {
                case SelectStep.Match:
                    if (Key(KeyCode.A, true) || Key(KeyCode.LeftArrow, true)) matchCursor = (matchCursor + 3) % 4;
                    if (Key(KeyCode.D, true) || Key(KeyCode.RightArrow, true)) matchCursor = (matchCursor + 1) % 4;
                    if (Key(KeyCode.W, true) || Key(KeyCode.UpArrow, true) || Key(KeyCode.S, true) || Key(KeyCode.DownArrow, true)) matchCursor = (matchCursor + 2) % 4;
                    for (int i = 0; i < 4; i++)
                        if (Key(KeyCode.Alpha1 + i, true)) { PickMatch(i); return; }
                    if (Key(KeyCode.L, true)) { PickMatch(1); return; }
                    if (Key(KeyCode.T, true)) { PickMatch(2); return; }
                    if (go) PickMatch(matchCursor);
                    break;
                case SelectStep.Fighter:
                    if (Key(KeyCode.A, true) || Key(KeyCode.LeftArrow, true)) playerPick = StepPick(playerPick, playerPartner, -1);
                    if (Key(KeyCode.D, true) || Key(KeyCode.RightArrow, true)) playerPick = StepPick(playerPick, playerPartner, 1);
                    if (!ladderMode)
                    {
                        if (Key(KeyCode.W, true) || Key(KeyCode.UpArrow, true)) rivalPick = StepPick(rivalPick, rivalPartner, -1);
                        if (Key(KeyCode.S, true) || Key(KeyCode.DownArrow, true)) rivalPick = StepPick(rivalPick, rivalPartner, 1);
                    }
                    if (go) FighterNext();
                    break;
                case SelectStep.Arena:
                    if (Key(KeyCode.Q, true) || Key(KeyCode.A, true) || Key(KeyCode.LeftArrow, true)) PickArena(-1);
                    if (Key(KeyCode.E, true) || Key(KeyCode.D, true) || Key(KeyCode.RightArrow, true)) PickArena(1);
                    if (go) TryStartFight();
                    break;
                case SelectStep.Ladder:
                    if (Key(KeyCode.Q, true)) PickArena(-1);
                    if (Key(KeyCode.E, true)) PickArena(1);
                    if (go) TryStartFight();
                    break;
            }
        }

        /// Draws whichever of the three screens is up.
        private void SelectScreen(float s)
        {
            // A tap that changed the screen must not also press whatever sits in the same spot
            // on the new one, so taps are ignored for a moment after each change.
            var e = Event.current;
            if (Time.unscaledTime - selectStepAt < 0.3f && (e.type == EventType.MouseDown || e.type == EventType.MouseUp))
                e.Use();
            switch (selectStep)
            {
                case SelectStep.Match: MatchScreen(s); break;
                case SelectStep.Fighter: FighterScreen(s); break;
                case SelectStep.Arena: ArenaScreen(s); break;
                default: LadderScreen(s); break;
            }
        }

        // ----- Shared pieces -----

        private float BarHeight(float s) => (touch.Active ? 78f : 60f) * s;
        /// Where the bottom bar starts: everything else on a step screen stays above this.
        private float BarTop(float s) => Screen.height - BarHeight(s) - 12 * s;

        /// The dark backdrop, the title, HOME, points and the account.
        private void StepHeader(string text, float s, float dark = 0.55f)
        {
            float w = Screen.width, h = Screen.height;
            Fill(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, dark));
            var title = new GUIStyle(GUI.skin.label) { fontSize = (int)(40 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
            title.normal.textColor = new Color(1f, 0.85f, 0.2f);
            // Clear of HOME on the left and the points on the right.
            float room = w - 2 * 330 * s;
            float wide = title.CalcSize(new GUIContent(text)).x;
            if (room > 0 && wide > room) title.fontSize = Mathf.Max(12, (int)(title.fontSize * Mathf.Max(room, w * 0.4f) / wide));
            GUI.Label(new Rect(0, h * 0.04f, w, 56 * s), text, title);
            ModeAndAccountBar(s);
            HomeButton(s);
        }

        /// The bottom bar: BACK on the left, the big next step on the right, and the three steps in the middle.
        /// Returns true when the next-step button is pressed.
        private bool StepBar(string next, Color fill, Color text, float s, out bool back)
        {
            float w = Screen.width, bh = BarHeight(s), y = BarTop(s);
            float backW = Mathf.Min(210 * s, w * 0.22f), nextW = Mathf.Min(360 * s, w * 0.36f);
            var backRect = new Rect(16 * s, y, backW, bh);
            var nextRect = new Rect(w - 16 * s - nextW, y, nextW, bh);
            back = FlatButton(backRect, touch.Active ? "BACK" : "BACK (Esc)", new Color(0.3f, 0.3f, 0.35f, 0.95f), Color.white, 24, s);
            bool go = FlatButton(nextRect, next, fill, text, 28, s);

            // Where you are: MATCH > FIGHTER > ARENA (or LADDER).
            float midX = backRect.xMax + 12 * s, midW = nextRect.x - 12 * s - midX;
            if (midW > 120 * s)
            {
                string[] steps = { "MATCH", "FIGHTER", ladderMode ? "LADDER" : "ARENA" };
                int at = selectStep == SelectStep.Match ? 0 : selectStep == SelectStep.Fighter ? 1 : 2;
                var dot = new GUIStyle(GUI.skin.label) { fontSize = (int)(15 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
                float each = midW / 3f;
                for (int i = 0; i < 3; i++)
                {
                    var r = new Rect(midX + i * each, y + bh / 2f - 14 * s, each, 28 * s);
                    dot.normal.textColor = i == at ? new Color(1f, 0.85f, 0.2f) : i < at ? new Color(0.8f, 0.8f, 0.8f) : new Color(0.55f, 0.55f, 0.55f);
                    string label = $"{i + 1} {steps[i]}";
                    float wide = dot.CalcSize(new GUIContent(label)).x;
                    var style = wide > each - 4 * s ? new GUIStyle(dot) { fontSize = Mathf.Max(8, (int)(dot.fontSize * (each - 4 * s) / wide)) } : dot;
                    if (i == at) Fill(new Rect(r.x + 6 * s, r.yMax, r.width - 12 * s, 3 * s), new Color(1f, 0.85f, 0.2f));
                    GUI.Label(r, label, style);
                }
            }
            return go;
        }

        /// A flat, solid button with big words that shrink to fit. Returns true when tapped.
        private static bool FlatButton(Rect r, string text, Color fill, Color textColor, int size, float s)
        {
            var was = GUI.color;
            if (!GUI.enabled) GUI.color = new Color(1f, 1f, 1f, 0.5f);
            Fill(r, new Color(0f, 0f, 0f, 0.6f));
            Fill(new Rect(r.x + 2 * s, r.y + 2 * s, r.width - 4 * s, r.height - 4 * s), fill);
            var style = new GUIStyle(GUI.skin.label) { fontSize = (int)(size * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
            style.normal.textColor = textColor;
            float wide = style.CalcSize(new GUIContent(text)).x;
            if (wide > r.width - 16 * s) style.fontSize = Mathf.Max(9, (int)(style.fontSize * (r.width - 16 * s) / wide));
            GUI.Label(r, text, style);
            GUI.color = was;
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        private Texture PortraitOf(int i) => portraits != null && i >= 0 && i < portraits.Length ? portraits[i] : null;

        // ----- 1. MATCH -----

        private void MatchScreen(float s)
        {
            float w = Screen.width, h = Screen.height;
            StepHeader("CHOOSE YOUR MATCH", s);
            float top = h * 0.04f + 64 * s, bottom = BarTop(s) - 12 * s, gap = 14 * s;
            float tileW = Mathf.Min(440 * s, (w - 48 * s - gap) / 2f);
            float tileH = Mathf.Min(240 * s, (bottom - top - gap) / 2f);
            float x0 = w / 2f - tileW - gap / 2f;
            int picked = -1;
            for (int i = 0; i < 4; i++)
            {
                var r = new Rect(x0 + (i % 2) * (tileW + gap), top + (i / 2) * (tileH + gap), tileW, tileH);
                if (MatchTile(r, i, i == matchCursor && !touch.Active, s)) picked = i;
            }
            if (StepBar(touch.Active ? "NEXT" : "NEXT (Enter)", new Color(1f, 0.8f, 0.2f), new Color(0.12f, 0.08f, 0f), s, out bool back) && picked < 0) picked = matchCursor;
            if (back) StepBack();
            else if (picked >= 0) PickMatch(picked);
        }

        /// One big match tile: name, two lines about it, and a little picture of who fights.
        private bool MatchTile(Rect r, int i, bool lit, float s)
        {
            bool ladder = i == 1 || i == 3, tag = i >= 2;
            var gold = new Color(1f, 0.8f, 0.2f);
            Fill(r, lit ? gold : new Color(0.45f, 0.42f, 0.35f, 0.95f));
            float b = (lit ? 4f : 2f) * s;
            var inner = new Rect(r.x + b, r.y + b, r.width - 2 * b, r.height - 2 * b);
            Fill(inner, new Color(0.07f, 0.06f, 0.05f, 0.92f));
            Fill(new Rect(inner.x, inner.y, 6 * s, inner.height), gold);

            // The picture on the right: who you'd be fighting.
            float pic = Mathf.Min(inner.height * 0.62f, inner.width * 0.2f);
            float px = inner.xMax - 12 * s, py = inner.y + (inner.height - pic) / 2f;
            if (ladder)
            {
                DrawTrophy(new Rect(px - pic, py - pic * 0.08f, pic, pic * 1.15f));
                px -= pic + 8 * s;
            }
            int[] faces = tag ? new[] { rivalPick, rivalPartner, playerPartner, playerPick } : new[] { rivalPick, playerPick };
            if (ladder) faces = tag ? new[] { playerPartner, playerPick } : new[] { playerPick };
            float each = tag && !ladder ? pic * 0.62f : pic * 0.8f;
            for (int k = 0; k < faces.Length; k++)
            {
                var face = new Rect(px - each, py + (pic - each) / 2f, each, each);
                Fill(new Rect(face.x - 2 * s, face.y - 2 * s, face.width + 4 * s, face.height + 4 * s), new Color(0.3f, 0.3f, 0.34f));
                Fill(face, new Color(0.12f, 0.12f, 0.14f));
                var tex = PortraitOf(faces[k]);
                if (tex != null) GUI.DrawTexture(face, tex, ScaleMode.ScaleToFit, true);
                px = face.x - 6 * s;
                if (!ladder && k == faces.Length / 2 - 1)
                {
                    var vs = new GUIStyle(GUI.skin.label) { fontSize = (int)(16 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                    vs.normal.textColor = gold;
                    GUI.Label(new Rect(px - 28 * s, py, 28 * s, pic), "VS", vs);
                    px -= 32 * s;
                }
            }

            float tx = inner.x + 22 * s, tw = px - tx - 6 * s;
            var name = new GUIStyle(GUI.skin.label) { fontSize = (int)(34 * s), fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
            name.normal.textColor = Color.white;
            float wide = name.CalcSize(new GUIContent(MatchNames[i])).x;
            if (wide > tw) name.fontSize = Mathf.Max(10, (int)(name.fontSize * tw / wide));
            var line = new GUIStyle(GUI.skin.label) { fontSize = (int)((touch.Active ? 17 : 15) * s), wordWrap = true };
            line.normal.textColor = new Color(0.85f, 0.8f, 0.65f);
            float nameH = name.fontSize * 1.3f, lineH = line.CalcHeight(new GUIContent(MatchLines[i]), Mathf.Max(10f, tw));
            float ty = inner.y + Mathf.Max(4 * s, (inner.height - nameH - lineH - 4 * s) / 2f);
            GUI.Label(new Rect(tx, ty, tw, nameH), MatchNames[i], name);
            GUI.Label(new Rect(tx, ty + nameH + 4 * s, tw, lineH), MatchLines[i], line);
            if (!touch.Active)
            {
                var key = new GUIStyle(GUI.skin.label) { fontSize = (int)(13 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight };
                key.normal.textColor = new Color(0.6f, 0.6f, 0.6f);
                GUI.Label(new Rect(inner.xMax - 40 * s, inner.y + 4 * s, 34 * s, 20 * s), (i + 1).ToString(), key);
            }
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        // ----- 2. FIGHTER -----

        private void FighterScreen(float s)
        {
            float w = Screen.width, h = Screen.height;
            StepHeader(tagMode ? "CHOOSE YOUR TAG TEAM" : "CHOOSE YOUR FIGHTER", s);
            var label = new GUIStyle(GUI.skin.label) { fontSize = (int)(18 * s), alignment = TextAnchor.MiddleCenter, wordWrap = true };
            var head = new GUIStyle(label) { fontSize = (int)(22 * s), fontStyle = FontStyle.Bold };
            float colW = Mathf.Min(440 * s, w * 0.44f);

            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? w * 0.26f - colW / 2f : w * 0.74f - colW / 2f;
                float y = h * 0.04f + 58 * s;
                if (side == 1 && ladderMode)
                {
                    // Ladder: no rival to pick (the ladder is the next screen), so your fighter's info goes here.
                    GUI.Label(new Rect(x, y, colW, 30 * s), tagMode ? "YOUR LEAD FIGHTER" : "YOUR FIGHTER", head);
                    FighterBio(new Rect(x, y + 32 * s, colW, 0), roster[playerPick], s);
                    continue;
                }
                string heading = tagMode
                    ? (side == 0 ? "YOUR TEAM: TAP TWO" : "RIVAL CPU TEAM: TAP TWO")
                    : side == 0 ? (touch.Active ? "YOU" : "YOU  (A / D)") : touch.Active ? "RIVAL CPU" : "RIVAL CPU  (W / S)";
                GUI.Label(new Rect(x, y, colW, 30 * s), heading, head);
                y += 32 * s;
                int pick = side == 0 ? playerPick : rivalPick;
                int second = !tagMode ? -1 : side == 0 ? playerPartner : rivalPartner;
                int clicked = FighterCards(new Rect(x, y, colW, 0), pick, s, out float cardsH, side == 0, second);
                if (clicked >= 0)
                {
                    if (!tagMode) { if (side == 0) playerPick = clicked; else rivalPick = clicked; }
                    else if (side == 0) TeamTap(ref playerPick, ref playerPartner, clicked);
                    else TeamTap(ref rivalPick, ref rivalPartner, clicked);
                    pick = side == 0 ? playerPick : rivalPick;
                    second = !tagMode ? -1 : side == 0 ? playerPartner : rivalPartner;
                }
                y += cardsH + 6 * s;
                if (second >= 0 && !touch.Active) // phones: the 1 and 2 badges on the cards say it, and the room is needed
                {
                    // Tag team: who starts and who waits to be tagged in.
                    var team = new GUIStyle(label) { fontSize = (int)(16 * s), fontStyle = FontStyle.Bold };
                    team.normal.textColor = new Color(1f, 0.85f, 0.3f);
                    GUI.Label(new Rect(x, y, colW, 24 * s), $"1 {roster[pick].displayName}  starts     2 {roster[second].displayName}  tags in", team);
                    y += 26 * s;
                }
                if (!(side == 0 && ladderMode)) FighterBio(new Rect(x, y, colW, 0), roster[pick], s);
            }

            string next;
            if (PlayerLocked)
            {
                var def = LockedDef;
                long cost = UnlockItem(def)?.cost ?? 0;
                next = tagMode ? $"UNLOCK {def.displayName.ToUpper()}: {cost}" : $"UNLOCK FOR {cost} PTS";
            }
            else next = (ladderMode ? "NEXT: LADDER" : "NEXT: ARENA") + (touch.Active ? "" : " (Enter)");
            GUI.enabled = !(PlayerLocked && (Session == null || Session.Busy));
            bool go = StepBar(next, PlayerLocked ? new Color(1f, 0.8f, 0.2f) : new Color(0.85f, 0.2f, 0.15f), PlayerLocked ? new Color(0.12f, 0.08f, 0f) : Color.white, s, out bool back);
            GUI.enabled = true;
            if (back) StepBack();
            else if (go) FighterNext();
        }

        // ----- 3a. ARENA -----

        private Dictionary<int, Texture> arenaThumbs;

        /// Small pictures of each arena for its tile, made once from the arena paintings.
        /// Only the small copies are kept, so phones don't hold every big painting in memory.
        private void MakeArenaThumbs()
        {
            arenaThumbs = new Dictionary<int, Texture>();
            for (int i = 0; i < GorillaStage.Names.Length; i++)
            {
                if (!GorillaStage.Ready((ArenaKind)i)) continue;
                try
                {
                    var big = Resources.Load<Texture2D>("Backdrops/" + GorillaStage.Pictures[i]);
                    if (big == null) continue;
                    var rt = new RenderTexture(320, 180, 0, RenderTextureFormat.ARGB32) { name = GorillaStage.Names[i] + " tile", filterMode = FilterMode.Bilinear };
                    Graphics.Blit(big, rt);
                    // Blit leaves the copy as the place everything draws to; put the screen back.
                    RenderTexture.active = null;
                    arenaThumbs[i] = rt;
                }
                catch (System.Exception ex)
                {
                    // Without a picture the tile still shows the arena's name.
                    Debug.LogWarning("GorillaArena: no tile picture for " + GorillaStage.Names[i] + ". " + ex.Message);
                }
            }
            RenderTexture.active = null;
            Resources.UnloadUnusedAssets();
        }

        /// Back to the menus after a fight: the fighters are put away (the next fight makes new ones),
        /// so they don't stand behind the fighter and ladder screens.
        private void HideLastFight()
        {
            foreach (var f in AllFighters) f.gameObject.SetActive(false);
            HideArenaProps();
        }

        /// Trash cans, bricks and rocks lying about the arena don't show behind the menus.
        /// The next fight clears them and starts fresh.
        private void HideArenaProps()
        {
            if (stage == null) return;
            foreach (var item in stage.items) if (item != null && item.gameObject.activeSelf) item.gameObject.SetActive(false);
        }

        private void ArenaScreen(float s)
        {
            float w = Screen.width, h = Screen.height;
            StepHeader("CHOOSE YOUR ARENA", s, 0.6f);
            if (arenaThumbs == null && Event.current.type == EventType.Repaint) MakeArenaThumbs();

            // Who is fighting, under the title.
            var matchup = new GUIStyle(GUI.skin.label) { fontSize = (int)(20 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
            matchup.normal.textColor = Color.white;
            string vs = $"{TeamName(PlayerTeam)}   VS   {TeamName(tagMode ? new[] { rivalPick, rivalPartner } : new[] { rivalPick })}";
            float top = h * 0.04f + 56 * s;
            GUI.Label(new Rect(0, top, w, 28 * s), vs, matchup);
            top += 34 * s;

            // The picked arena's line and whose home it is, just above the bar.
            var blurbStyle = new GUIStyle(GUI.skin.label) { fontSize = (int)(16 * s), alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
            var homeStyle = new GUIStyle(blurbStyle) { fontStyle = FontStyle.Bold };
            homeStyle.normal.textColor = new Color(1f, 0.78f, 0.2f);
            string owner = ArenaOwnerLine(arenaPick);
            float infoH = 48 * s; // room for the home line always, so the tiles don't jump when it appears
            float infoY = BarTop(s) - 8 * s - infoH;

            // Tiles: as big as they can be in the space left, in whichever number of columns fits best.
            var shown = new List<int>();
            for (int i = 0; i < GorillaStage.Names.Length; i++) if (GorillaStage.Ready((ArenaKind)i)) shown.Add(i);
            int n = shown.Count;
            float gap = 10 * s, nameH = 24 * s, areaW = w - 40 * s, areaH = infoY - 8 * s - top;
            int cols = 3;
            float tileW = 0f;
            for (int c = 3; c <= 6; c++)
            {
                int rows = (n + c - 1) / c;
                float byW = (areaW - gap * (c - 1)) / c;
                float byH = ((areaH - gap * (rows - 1)) / rows - nameH) * 16f / 9f;
                float tw = Mathf.Min(byW, byH, 300 * s);
                if (tw > tileW) { tileW = tw; cols = c; }
            }
            int rowCount = (n + cols - 1) / cols;
            float picH = tileW * 9f / 16f, tileH = picH + nameH;
            float gridH = rowCount * tileH + (rowCount - 1) * gap;
            float gy = top + Mathf.Max(0f, (areaH - gridH) / 2f);
            var nameStyle = new GUIStyle(GUI.skin.label) { fontSize = (int)(16 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
            float widest = shown.Max(i => nameStyle.CalcSize(new GUIContent(GorillaStage.Names[i])).x);
            if (widest > tileW - 8 * s) nameStyle.fontSize = Mathf.Max(8, (int)(nameStyle.fontSize * (tileW - 8 * s) / widest));
            for (int k = 0; k < n; k++)
            {
                int row = k / cols, inRow = Mathf.Min(cols, n - row * cols);
                float rowW = inRow * tileW + (inRow - 1) * gap;
                var r = new Rect(w / 2f - rowW / 2f + (k % cols) * (tileW + gap), gy + row * (tileH + gap), tileW, tileH);
                ArenaTile(r, shown[k], picH, nameStyle, s);
            }

            Fill(new Rect(w * 0.1f, infoY, w * 0.8f, infoH), new Color(0f, 0f, 0f, 0.6f));
            GUI.Label(new Rect(0, infoY, w, 26 * s), GorillaStage.Blurbs[(int)arenaPick], blurbStyle);
            if (owner != null) GUI.Label(new Rect(0, infoY + 24 * s, w, 22 * s), owner, homeStyle);

            string fight = PlayerLocked ? FightButtonText() : (tagMode ? "TAG FIGHT!" : "FIGHT!") + (touch.Active ? "" : " (Enter)");
            bool go = StepBar(fight, new Color(0.85f, 0.2f, 0.15f), Color.white, s, out bool back);
            if (back) StepBack();
            else if (go) TryStartFight();
        }

        /// One arena: its picture, its name, gold when picked, and a HOME tag if it's one of the
        /// fighters in this match's home (that fighter gets a level up there).
        private void ArenaTile(Rect r, int i, float picH, GUIStyle nameStyle, float s)
        {
            bool picked = (int)arenaPick == i;
            var gold = new Color(1f, 0.78f, 0.15f);
            Fill(r, picked ? gold : new Color(0.35f, 0.35f, 0.38f, 0.95f));
            float b = (picked ? 4f : 1.5f) * s;
            var inner = new Rect(r.x + b, r.y + b, r.width - 2 * b, r.height - 2 * b);
            Fill(inner, new Color(0.08f, 0.08f, 0.1f, 0.95f));
            var pic = new Rect(inner.x, inner.y, inner.width, picH - b);
            if (arenaThumbs != null && arenaThumbs.TryGetValue(i, out var tex) && tex != null)
            {
                GUI.color = picked ? Color.white : new Color(0.7f, 0.7f, 0.7f, 1f);
                GUI.DrawTexture(pic, tex, ScaleMode.ScaleAndCrop, false);
                GUI.color = Color.white;
            }
            nameStyle.normal.textColor = picked ? new Color(1f, 0.88f, 0.35f) : new Color(0.9f, 0.9f, 0.9f);
            GUI.Label(new Rect(inner.x, pic.yMax, inner.width, r.yMax - b - pic.yMax), GorillaStage.Names[i], nameStyle);

            // Whose home this is, if they're in this match: a gold tag with their name.
            var team = PlayerTeam.Concat(tagMode ? new[] { rivalPick, rivalPartner } : ladderMode ? new int[0] : new[] { rivalPick });
            string home = string.Join(" & ", team.Distinct().Where(f => IsHome(roster[f].fighterId, (ArenaKind)i)).Select(f => roster[f].displayName.ToUpper()));
            if (home.Length > 0)
            {
                var tagStyle = new GUIStyle(nameStyle) { fontSize = (int)((touch.Active ? 14 : 11) * s) };
                tagStyle.normal.textColor = new Color(0.15f, 0.08f, 0f);
                string text = "HOME: " + home;
                float tw = Mathf.Min(pic.width - 6 * s, tagStyle.CalcSize(new GUIContent(text)).x + 10 * s);
                float th = (touch.Active ? 20 : 16) * s;
                var tag = new Rect(pic.x + 3 * s, pic.yMax - th - 3 * s, tw, th);
                Fill(tag, new Color(1f, 0.75f, 0.12f, 0.95f));
                GUI.Label(tag, text, tagStyle);
            }
            else if (HomeOwnerOf((ArenaKind)i) != null)
                Fill(new Rect(pic.xMax - 10 * s, pic.y + 4 * s, 6 * s, 6 * s), gold); // someone else's home

            if (GUI.Button(r, GUIContent.none, GUIStyle.none) && !picked) PickArena(i - (int)arenaPick);
        }

        // ----- 3b. LADDER -----

        private void LadderScreen(float s)
        {
            float w = Screen.width, h = Screen.height;
            StepHeader(tagMode ? "TAG TEAM LADDER" : "THE LADDER", s, 0.75f);
            var order = CurrentLadder();
            var note = new GUIStyle(GUI.skin.label) { fontSize = (int)(16 * s), alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
            note.normal.textColor = new Color(0.9f, 0.9f, 0.9f);
            float top = h * 0.04f + 56 * s;
            GUI.Label(new Rect(0, top, w, 24 * s), tagMode ? "Beat every team to climb to the trophy. Lose and you can try that team again." : "Beat every fighter to climb to the trophy. Lose and you can try that fighter again.", note);
            top += 28 * s;

            // The arena the ladder is fought in, with arrows to change it.
            float arenaH = 34 * s, arenaY = BarTop(s) - 8 * s - arenaH;
            float boxH = arenaY - 6 * s - top;
            float rungH = Mathf.Min(boxH / (order.Length + 2.8f), 110 * s); // room under the tower for your picture
            float towerW = Mathf.Min(560 * s, w * 0.6f);
            var box = new Rect((w - towerW) / 2f, top, towerW, boxH);
            GUI.BeginGroup(box);
            // Stand the tower a little up from the bottom, so your picture and YOU fit under it.
            DrawTower(new Rect(0, 0, box.width, box.height - rungH * 0.7f), order, 0, 0f, -1f, rungH, s, true);
            GUI.EndGroup();

            var arenaStyle = new GUIStyle(GUI.skin.label) { fontSize = (int)(18 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
            arenaStyle.normal.textColor = new Color(1f, 0.85f, 0.3f);
            float aw = Mathf.Min(420 * s, w * 0.5f), ax = w / 2f - aw / 2f;
            Fill(new Rect(ax, arenaY, aw, arenaH), new Color(0f, 0f, 0f, 0.6f));
            GUI.Label(new Rect(ax + arenaH, arenaY, aw - 2 * arenaH, arenaH), "ARENA: " + GorillaStage.Names[(int)arenaPick].ToUpper(), arenaStyle);
            if (FlatButton(new Rect(ax, arenaY, arenaH * 1.2f, arenaH), "<", new Color(0.3f, 0.3f, 0.35f), Color.white, 20, s)) PickArena(-1);
            if (FlatButton(new Rect(ax + aw - arenaH * 1.2f, arenaY, arenaH * 1.2f, arenaH), ">", new Color(0.3f, 0.3f, 0.35f), Color.white, 20, s)) PickArena(1);

            string start = PlayerLocked ? FightButtonText() : (tagMode ? "START TAG LADDER" : "START LADDER") + (touch.Active ? "" : " (Enter)");
            bool go = StepBar(start, new Color(0.85f, 0.2f, 0.15f), Color.white, s, out bool back);
            if (back) StepBack();
            else if (go) TryStartFight();
        }
    }
}
