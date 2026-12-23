using System.Linq;
using Bubba.Backend;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Trophies: beat the Ladder with a fighter (or the Tag Team Ladder with a pair) to win one.
    /// A gold trophy pops up on the champion screen, is saved to the player's account, and sits in
    /// the Trophy Case, opened from the home screen.
    public partial class GorillaArena
    {
        private static Texture2D trophyTex;
        private bool trophyCaseOpen;
        /// The trophy won at the end of this ladder, and whether the player already had it.
        private string trophyWon;
        private bool trophyAgain;
        /// Glows in the Trophy Case until the player goes home.
        private string trophyNew;

        private static string LadderTrophy(string fighterId) => "ladder-" + fighterId;
        private static string TagTrophy(string a, string b) => "tag-" + string.Join("+", new[] { a, b }.OrderBy(x => x, System.StringComparer.Ordinal));

        /// The trophy for the ladder being climbed now.
        private string CurrentTrophy() => tagMode
            ? TagTrophy(roster[playerPick].fighterId, roster[playerPartner].fighterId)
            : LadderTrophy(roster[playerPick].fighterId);

        private string[] Trophies => Session?.Profile?.trophies?.ToArray() ?? new string[0];

        /// Called once the last fight of a ladder is won: saves the trophy right away,
        /// so it's kept even if the player leaves before the champion screen.
        private async void AwardTrophy()
        {
            trophyWon = CurrentTrophy();
            trophyNew = trophyWon;
            var session = Session;
            trophyAgain = session != null && session.HasTrophy(trophyWon);
            if (session == null || trophyAgain) return;
            await session.AwardTrophy(trophyWon);
        }

        // ----- The trophy picture -----

        /// A gold cup with two handles, a star, a stem and a dark base with a gold plate.
        /// Drawn once in code (no image file), smooth at any size up to 256 x 320.
        private static Texture2D TrophyTexture()
        {
            if (trophyTex != null) return trophyTex;
            const int W = 256, H = 320, SS = 3;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[W * H];
            for (int j = 0; j < H; j++)
                for (int i = 0; i < W; i++)
                {
                    float r = 0, g = 0, b = 0, a = 0;
                    for (int sj = 0; sj < SS; sj++)
                        for (int si = 0; si < SS; si++)
                        {
                            // Texture rows go bottom up; the drawing is top down.
                            if (!TrophyPixel((i + (si + 0.5f) / SS) / W, (H - j - (sj + 0.5f) / SS) / H, out var c)) continue;
                            r += c.r; g += c.g; b += c.b; a += 1;
                        }
                    px[j * W + i] = a > 0 ? new Color(r / a, g / a, b / a, a / (SS * SS)) : Color.clear;
                }
            t.SetPixels(px);
            t.Apply();
            trophyTex = t;
            return t;
        }

        private static Color GoldRamp(float t)
        {
            t = Mathf.Clamp01(t);
            if (t < 0.45f) return Color.Lerp(new Color(0.35f, 0.2f, 0.02f), new Color(0.85f, 0.58f, 0.08f), t / 0.45f);
            if (t < 0.75f) return Color.Lerp(new Color(0.85f, 0.58f, 0.08f), new Color(1f, 0.82f, 0.25f), (t - 0.45f) / 0.3f);
            if (t < 0.92f) return Color.Lerp(new Color(1f, 0.82f, 0.25f), new Color(1f, 0.96f, 0.7f), (t - 0.75f) / 0.17f);
            return Color.Lerp(new Color(1f, 0.96f, 0.7f), new Color(1f, 1f, 0.92f), (t - 0.92f) / 0.08f);
        }

        /// Shiny gold across a round surface: n runs -1 (left edge) to 1 (right edge), lit from the upper left.
        private static Color GoldShade(float n, float lift = 0f)
        {
            float c = Mathf.Sqrt(Mathf.Max(0f, 1f - n * n));
            float k = (n + 0.45f) / 0.12f;
            return GoldRamp(0.25f + 0.55f * c - 0.25f * n + lift + 0.35f * Mathf.Exp(-k * k));
        }

        private static bool InStar(float x, float y, float cx, float cy, float size)
        {
            float dx = x - cx, dy = y - cy;
            float ang = Mathf.Atan2(dx, -dy), d = Mathf.Sqrt(dx * dx + dy * dy);
            float seg = 2f * Mathf.PI / 5f;
            float k = Mathf.Abs(Mathf.Repeat(ang, seg) / seg - 0.5f) * 2f; // 1 at a point, 0 between
            return d < Mathf.Lerp(size * 0.45f, size, Mathf.Pow(k, 1.5f));
        }

        /// One point of the trophy (x, y from 0 to 1, y down). False where it's see-through.
        private static bool TrophyPixel(float x, float y, out Color c)
        {
            c = Color.clear;
            float dx = x - 0.5f;
            // Handles: rings either side of the cup.
            for (int side = -1; side <= 1; side += 2)
            {
                float hx = x - (0.5f + side * 0.3f), hy = (y - 0.25f) / 1.15f;
                float d = Mathf.Sqrt(hx * hx + hy * hy);
                if (Mathf.Abs(d - 0.105f) < 0.028f && side * dx > 0.27f)
                {
                    c = GoldShade((d - 0.105f) / 0.028f * 0.9f, -0.05f);
                    return true;
                }
            }
            if (y >= 0.05f && y < 0.10f && Mathf.Abs(dx) < 0.355f)
            {
                c = GoldShade(dx / 0.355f, y < 0.075f ? 0.08f : -0.08f); // the rim
                return true;
            }
            if (y >= 0.10f && y < 0.53f)
            {
                float hw = 0.33f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((y - 0.10f) / 0.43f, 2.2f)));
                if (Mathf.Abs(dx) < hw)
                {
                    float n = dx / Mathf.Max(hw, 0.001f);
                    c = InStar(x, y, 0.5f, 0.26f, 0.1f) ? GoldShade(n * 0.6f, 0.2f) : GoldShade(n);
                    return true;
                }
            }
            if (y >= 0.52f && y < 0.71f)
            {
                float knob = (y - 0.6f) / 0.022f, foot = Mathf.Clamp01((y - 0.65f) / 0.06f);
                float hw = 0.045f + 0.04f * Mathf.Exp(-knob * knob) + 0.05f * foot * foot;
                if (Mathf.Abs(dx) < hw) { c = GoldShade(dx / hw); return true; }
            }
            if (y >= 0.70f && y < 0.76f && Mathf.Abs(dx) < 0.19f)
            {
                c = GoldShade(dx / 0.19f, 0.05f);
                return true;
            }
            if (y >= 0.76f && y < 0.95f && Mathf.Abs(dx) < 0.27f)
            {
                float n = dx / 0.27f;
                if (y > 0.8f && y < 0.91f && Mathf.Abs(dx) < 0.19f) c = GoldShade(n * 0.3f, -0.05f); // the plate
                else
                {
                    float k = 0.18f + 0.1f * Mathf.Sqrt(Mathf.Max(0f, 1f - n * n)) - 0.05f * n;
                    c = new Color(k * 0.9f, k * 0.55f, k * 0.35f); // dark wood
                }
                return true;
            }
            return false;
        }

        /// Draws the trophy to fit r (keeping its shape). won = false: a dark, empty outline.
        private static void DrawTrophy(Rect r, bool won = true, float alpha = 1f)
        {
            var tex = TrophyTexture();
            float k = Mathf.Min(r.width / tex.width, r.height / tex.height);
            var fit = new Rect(r.center.x - tex.width * k / 2f, r.center.y - tex.height * k / 2f, tex.width * k, tex.height * k);
            var was = GUI.color;
            GUI.color = won ? new Color(1f, 1f, 1f, alpha) : new Color(0.16f, 0.16f, 0.2f, 0.9f * alpha);
            GUI.DrawTexture(fit, tex, ScaleMode.StretchToFill, true);
            GUI.color = was;
        }

        /// Gold rays turning slowly behind something, for a winning moment.
        private static void DrawRays(Vector2 c, float radius, float alpha)
        {
            var was = GUI.matrix;
            for (int i = 0; i < 12; i++)
            {
                GUIUtility.RotateAroundPivot(GorillaClock.time * 12f + i * 30f, c);
                Fill(new Rect(c.x - radius * 0.06f, c.y - radius, radius * 0.12f, radius), new Color(1f, 0.85f, 0.3f, 0.13f * alpha));
                GUI.matrix = was;
            }
        }

        // ----- The champion moment, on top of the ladder tower -----

        /// Seconds into the champion screen when the trophy pops up (after the climb to the top).
        private const float TrophyPopAt = 2.1f;

        private bool ChampionTower => ShowingTower && towerTo >= ladderOrder.Length;

        /// The big trophy, rays and sparkles, "TROPHY WON!", and what was saved.
        private void TrophyCelebration(float s)
        {
            float age = GorillaClock.time - towerStart - TrophyPopAt;
            if (age < 0f) return;
            float w = Screen.width, h = Screen.height;
            float fade = Mathf.Clamp01(age / 0.35f);
            Fill(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, 0.72f * fade));

            // Pop in with a little overshoot, then bob gently.
            float pop = age < 0.5f ? Mathf.Sin(Mathf.Clamp01(age / 0.5f) * Mathf.PI * 0.6f) / Mathf.Sin(Mathf.PI * 0.6f) * 1.12f
                : Mathf.Lerp(1.12f, 1f, Mathf.Clamp01((age - 0.5f) / 0.25f));
            float th = Mathf.Min(h * 0.46f, w * 0.45f) * pop, tw = th * 0.8f;
            var c = new Vector2(w / 2f, h * 0.4f + Mathf.Sin(GorillaClock.time * 2f) * 4f * s);
            DrawRays(c, th * 0.95f, fade);
            DrawTrophy(new Rect(c.x - tw / 2f, c.y - th / 2f, tw, th), true, fade);

            // The champion's face on the trophy's plate.
            var team = PlayerTeam;
            float plate = th * 0.1f, ph = plate * 0.95f;
            float total = team.Length * ph + (team.Length - 1) * 4f * s;
            for (int k = 0; k < team.Length; k++)
            {
                var tex = portraits != null && team[k] < portraits.Length ? portraits[team[k]] : null;
                if (tex == null) continue;
                var pr = new Rect(c.x - total / 2f + k * (ph + 4f * s), c.y - th / 2f + th * 0.855f - ph / 2f, ph, ph);
                GUI.color = new Color(1f, 1f, 1f, fade);
                GUI.DrawTexture(pr, tex, ScaleMode.ScaleToFit, true);
                GUI.color = Color.white;
            }

            // Sparkles twinkling around it.
            for (int i = 0; i < 14; i++)
            {
                float a = i * 2.39996f, d = th * (0.55f + 0.18f * Mathf.Sin(i * 1.7f));
                float tw2 = Mathf.Max(0f, Mathf.Sin(GorillaClock.time * 3f + i * 1.3f));
                float sz = (6f + 6f * tw2) * s;
                var sp = new Vector2(c.x + Mathf.Cos(a) * d, c.y + Mathf.Sin(a) * d * 0.8f);
                Fill(new Rect(sp.x - sz / 2f, sp.y - sz * 0.12f, sz, sz * 0.24f), new Color(1f, 0.95f, 0.6f, tw2 * fade));
                Fill(new Rect(sp.x - sz * 0.12f, sp.y - sz / 2f, sz * 0.24f, sz), new Color(1f, 0.95f, 0.6f, tw2 * fade));
            }

            var title = new GUIStyle(GUI.skin.label) { fontSize = (int)(54 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
            float titleY = c.y + th / 2f + 6 * s;
            Outlined(new Rect(0, titleY, w, 64 * s), trophyAgain ? "CHAMPION AGAIN!" : "TROPHY WON!", title, new Color(1f, 0.85f, 0.2f), 3f * s);
            var line = new GUIStyle(GUI.skin.label) { fontSize = (int)(24 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            line.normal.textColor = Color.white;
            GUI.Label(new Rect(0, titleY + 60 * s, w, 32 * s), $"{(tagMode ? "Tag Team Ladder" : "Campaign")} Champion: {TeamName(team)}", line);
            var note = new GUIStyle(line) { fontSize = (int)(18 * s), fontStyle = FontStyle.Normal };
            note.normal.textColor = new Color(0.85f, 0.85f, 0.85f);
            GUI.Label(new Rect(0, titleY + 92 * s, w, 26 * s), TrophySavedNote(), note);
        }

        private string TrophySavedNote()
        {
            var session = Session;
            if (trophyAgain) return "You already have this trophy. Try again with another fighter!";
            if (session == null || session.Profile == null) return "";
            if (session.Busy) return "Saving your trophy...";
            if (!session.HasTrophy(trophyWon)) return session.Status;
            if (!session.Backend.SupportsAccounts) return "Saved in your Trophy Case on this device.";
            return string.IsNullOrEmpty(session.Profile.account)
                ? "Saved in your Trophy Case. Sign in on the home screen to keep it on every device."
                : $"Saved to {session.Profile.account}'s Trophy Case.";
        }

        /// The buttons under the trophy: MY TROPHIES (opens the case) and DONE (back to Choose Your Fighter).
        /// Returns true once the champion screen should close.
        private bool ChampionButtons(float s, out bool openCase)
        {
            openCase = false;
            if (GorillaClock.time - towerStart < TrophyPopAt + 0.6f) return false;
            float w = Screen.width, h = Screen.height, bw = 240 * s, bh = 50 * s, gap = 20 * s, y = h - bh - 14 * s;
            if (BigButton(new Rect(w / 2f - bw - gap / 2f, y, bw, bh), "MY TROPHIES", "", Gold, Gold, new Color(0.1f, 0.07f, 0f), 24, 1, 0f, s))
                openCase = true;
            if (BigButton(new Rect(w / 2f + gap / 2f, y, bw, bh), touch.Active ? "DONE" : "DONE  (Enter)", "", new Color(0.85f, 0.2f, 0.12f), new Color(0.85f, 0.2f, 0.12f), Color.white, 24, 1, 0f, s))
                return true;
            return openCase;
        }

        // ----- The Trophy Case (from the home screen) -----

        private void OpenTrophyCase()
        {
            LeaveHomeScene();
            onHome = false;
            shopOpen = false;
            trophyCaseOpen = true;
        }

        /// A shelf with a spot for every fighter's Ladder trophy (dark until won), then the Tag Team trophies.
        private void TrophyCase(float s)
        {
            float w = Screen.width, h = Screen.height;
            Fill(new Rect(0, 0, w, h), new Color(0.04f, 0.035f, 0.05f, 0.94f));
            var title = new GUIStyle(GUI.skin.label) { fontSize = (int)(44 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            title.normal.textColor = new Color(1f, 0.85f, 0.2f);
            GUI.Label(new Rect(0, 12 * s, w, 56 * s), "TROPHY CASE", title);
            HomeButton(s);
            if (portraits == null) MakePortraits();

            var won = Trophies;
            var tags = won.Where(t => t.StartsWith("tag-")).ToArray();
            var label = new GUIStyle(GUI.skin.label) { fontSize = (int)(17 * s), alignment = TextAnchor.MiddleCenter, wordWrap = true };
            label.normal.textColor = new Color(0.85f, 0.85f, 0.85f);
            int ladderWon = roster.Count(d => won.Contains(LadderTrophy(d.fighterId)));
            GUI.Label(new Rect(0, 64 * s, w, 26 * s), $"{won.Length} {(won.Length == 1 ? "trophy" : "trophies")} won.   Win the Campaign with every fighter to fill the shelf.", label);

            // Shelf one: a Ladder trophy for each fighter.
            float shelfW = Mathf.Min(w - 40 * s, 1100 * s);
            float slot = shelfW / Mathf.Max(1, roster.Length);
            float th = Mathf.Min(slot * 1.0f, h * 0.3f), x0 = (w - shelfW) / 2f, top = 100 * s;
            Shelf(new Rect(x0, top, shelfW, th + 70 * s), s, "CAMPAIGN");
            for (int i = 0; i < roster.Length; i++)
            {
                string id = LadderTrophy(roster[i].fighterId);
                bool has = won.Contains(id);
                var cell = new Rect(x0 + i * slot, top + 8 * s, slot, th);
                TrophySpot(cell, has, id == trophyNew, s);
                FaceAndName(new Rect(cell.x, cell.yMax - 4 * s, cell.width, 56 * s), new[] { i }, has, s);
            }

            // Shelf two: Tag Team trophies won (one per pair).
            float top2 = top + th + 92 * s;
            float th2 = Mathf.Min(th * 0.8f, h - top2 - 150 * s);
            if (th2 > 40 * s)
            {
                Shelf(new Rect(x0, top2, shelfW, th2 + 70 * s), s, "TAG TEAM");
                int show = Mathf.Max(1, Mathf.Min(tags.Length, 6));
                float slot2 = shelfW / Mathf.Max(roster.Length, show);
                float start = x0 + (shelfW - slot2 * show) / 2f;
                if (tags.Length == 0)
                {
                    var cell = new Rect(start, top2 + 8 * s, slot2, th2);
                    TrophySpot(cell, false, false, s);
                    var hint = new GUIStyle(label) { fontSize = (int)(15 * s) };
                    GUI.Label(new Rect(x0, cell.yMax, shelfW, 50 * s), "Win the Tag Team Ladder to put a trophy here.", hint);
                }
                for (int k = 0; k < show && k < tags.Length; k++)
                {
                    var cell = new Rect(start + k * slot2, top2 + 8 * s, slot2, th2);
                    TrophySpot(cell, true, tags[k] == trophyNew, s);
                    FaceAndName(new Rect(cell.x, cell.yMax - 4 * s, cell.width, 56 * s), TagTeamOf(tags[k]), true, s);
                }
            }

            // Guests: their trophies are only on this device until they sign in.
            var session = Session;
            if (session != null && session.Profile != null && session.Backend.SupportsAccounts && string.IsNullOrEmpty(session.Profile.account))
            {
                var r = new Rect(w / 2f - 240 * s, h - 70 * s, 480 * s, 56 * s);
                GUI.enabled = !session.Busy;
                if (BigButton(r, "SIGN IN TO KEEP YOUR TROPHIES", "So they're on every device you play on", Gold, Gold, new Color(0.1f, 0.07f, 0f), 22, 14, 0f, s))
                    _ = session.OpenAccount();
                GUI.enabled = true;
            }
            else if (ladderWon == roster.Length && roster.Length > 0)
            {
                GUI.Label(new Rect(0, h - 56 * s, w, 30 * s), "Every Campaign trophy won. You're a Champion of the Realm!", label);
            }
        }

        /// The fighters (roster indexes) a "tag-a+b" trophy was won with.
        private int[] TagTeamOf(string trophyId) =>
            trophyId.Substring(4).Split('+').Select(id => System.Array.FindIndex(roster, d => d.fighterId == id)).Where(i => i >= 0).ToArray();

        /// A dark wooden shelf with a small sign on the left.
        private static void Shelf(Rect r, float s, string sign)
        {
            Fill(r, new Color(0.11f, 0.08f, 0.06f, 0.9f));
            Fill(new Rect(r.x, r.yMax - 62 * s, r.width, 10 * s), new Color(0.45f, 0.29f, 0.13f));
            Fill(new Rect(r.x, r.yMax - 52 * s, r.width, 4 * s), new Color(0.2f, 0.12f, 0.05f));
            var tag = new GUIStyle(GUI.skin.label) { fontSize = (int)(14 * s), fontStyle = FontStyle.Bold };
            tag.normal.textColor = new Color(1f, 0.85f, 0.2f, 0.8f);
            GUI.Label(new Rect(r.x + 10 * s, r.y + 4 * s, 200 * s, 22 * s), sign, tag);
        }

        /// One trophy on the shelf: gold if won (a new one glows), a dark shape if not.
        private static void TrophySpot(Rect cell, bool won, bool isNew, float s)
        {
            var r = new Rect(cell.x + cell.width * 0.15f, cell.y + 10 * s, cell.width * 0.7f, cell.height - 14 * s);
            if (isNew)
            {
                float glow = 0.5f + 0.5f * Mathf.Sin(GorillaClock.time * 4f);
                DrawRays(r.center, r.height * 0.6f, 0.6f + 0.4f * glow);
            }
            DrawTrophy(r, won);
            if (!won)
            {
                var q = new GUIStyle(GUI.skin.label) { fontSize = (int)(r.height * 0.22f), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                q.normal.textColor = new Color(0.5f, 0.5f, 0.55f, 0.8f);
                GUI.Label(new Rect(r.x, r.y, r.width, r.height * 0.6f), "?", q);
            }
        }

        /// Small pictures of who won it, and their names, under a trophy.
        private void FaceAndName(Rect r, int[] team, bool won, float s)
        {
            float face = 30 * s, gap = 4 * s;
            float total = team.Length * face + (team.Length - 1) * gap;
            for (int k = 0; k < team.Length; k++)
            {
                var tex = portraits != null && team[k] < portraits.Length ? portraits[team[k]] : null;
                if (tex == null) continue;
                GUI.color = won ? Color.white : new Color(0.45f, 0.45f, 0.45f, 1f);
                GUI.DrawTexture(new Rect(r.center.x - total / 2f + k * (face + gap), r.y, face, face), tex, ScaleMode.ScaleToFit, true);
                GUI.color = Color.white;
            }
            var name = new GUIStyle(GUI.skin.label) { fontSize = (int)(14 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter, wordWrap = false, clipping = TextClipping.Overflow };
            name.normal.textColor = won ? new Color(1f, 0.88f, 0.4f) : new Color(0.55f, 0.55f, 0.6f);
            string text = TeamName(team);
            float wide = name.CalcSize(new GUIContent(text)).x;
            if (wide > r.width - 6 * s) name.fontSize = Mathf.Max(7, (int)(name.fontSize * (r.width - 6 * s) / wide));
            GUI.Label(new Rect(r.x, r.y + face + 2 * s, r.width, 22 * s), text, name);
        }
    }
}
