using System.Linq;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// The Choose Your Fighter screen: a picture card for every fighter, and a bio with
    /// stat bars and specials for the one each side has picked.
    public partial class GorillaArena
    {
        // A layer nothing else uses, so the picture camera only sees the fighter it is taking.
        private const int PortraitLayer = 31;
        private const int PortraitSize = 256;
        private Texture[] portraits;

        /// Takes a head-and-shoulders picture of each fighter's real 3D model, once,
        /// far below the arena where the main camera never looks.
        private void MakePortraits()
        {
            portraits = new Texture[roster.Length];
            if (cam != null) cam.cullingMask &= ~(1 << PortraitLayer);

            var rig = new GameObject("Portrait rig");
            var shot = new GameObject("Portrait camera").AddComponent<Camera>();
            shot.transform.SetParent(rig.transform, false);
            shot.enabled = false;
            shot.cullingMask = 1 << PortraitLayer;
            shot.clearFlags = CameraClearFlags.SolidColor;
            shot.backgroundColor = new Color(0f, 0f, 0f, 0f);
            shot.fieldOfView = 28f;
            shot.nearClipPlane = 0.05f;
            shot.farClipPlane = 200f;
            Light AddLight(Vector3 euler, Color c, float power)
            {
                var l = new GameObject("Portrait light").AddComponent<Light>();
                l.transform.SetParent(rig.transform, false);
                l.type = LightType.Directional;
                l.transform.rotation = Quaternion.Euler(euler);
                l.color = c;
                l.intensity = power;
                l.cullingMask = 1 << PortraitLayer;
                l.shadows = LightShadows.None;
                return l;
            }
            AddLight(new Vector3(25f, 205f, 0f), new Color(1f, 0.95f, 0.88f), 1.25f); // key, from the front left
            AddLight(new Vector3(10f, 120f, 0f), new Color(0.55f, 0.65f, 1f), 0.55f); // cool fill
            AddLight(new Vector3(20f, 20f, 0f), new Color(1f, 0.8f, 0.5f), 0.9f);     // rim from behind

            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            var made = new System.Collections.Generic.List<Object>();
            try
            {
                for (int i = 0; i < roster.Length; i++)
                {
                    var def = roster[i];
                    var prefab = Resources.Load<GameObject>(def.folder + "/" + def.folder);
                    if (prefab == null) continue;
                    var spot = new Vector3(i * 40f, -400f, 0f);
                    var model = Instantiate(prefab, spot, Quaternion.identity);
                    made.Add(model);
                    foreach (var t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = PortraitLayer;

                    // Stand it in its fighting pose.
                    var clips = Resources.LoadAll<AnimationClip>(def.folder).Where(c => !c.name.StartsWith("__preview__")).ToArray();
                    var stance = clips.FirstOrDefault(c => c.name.EndsWith(def.hasSword ? "SwordGuard" : "BoxIdle"))
                                 ?? clips.FirstOrDefault(c => c.name.EndsWith("Idle"));
                    if (stance != null) stance.SampleAnimation(model, 0f);

                    var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => !r.name.Contains("Hammer")).ToArray<Renderer>();
                    if (skins.Length == 0) continue;
                    made.Add(ApplyMaterial(def.folder, skins, Color.white));
                    foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;

                    // Measure the posed body, then frame its top part (head, shoulders and arms).
                    var baked = new Mesh();
                    ((SkinnedMeshRenderer)skins[0]).BakeMesh(baked, true);
                    var skin = skins[0].transform;
                    var points = baked.vertices.Select(v => skin.TransformPoint(v)).ToArray();
                    Destroy(baked);
                    float low = points.Min(p => p.y), high = points.Max(p => p.y), tall = high - low;
                    var top = points.Where(p => p.y > low + tall * 0.5f).ToArray();
                    var aim = new Vector3((top.Min(p => p.x) + top.Max(p => p.x)) / 2f, low + tall * 0.72f, (top.Min(p => p.z) + top.Max(p => p.z)) / 2f);
                    float span = tall * 0.62f;
                    float away = span / 2f / Mathf.Tan(shot.fieldOfView * 0.5f * Mathf.Deg2Rad);
                    // Models face +Z. Look from the front, a little to one side, slightly above.
                    var dir = Quaternion.Euler(8f, 28f, 0f) * Vector3.forward;
                    shot.transform.position = aim + dir * away;
                    shot.transform.rotation = Quaternion.LookRotation(aim - shot.transform.position);

                    var rt = new RenderTexture(PortraitSize, PortraitSize, 24, RenderTextureFormat.ARGB32)
                    {
                        name = def.displayName + " portrait",
                        antiAliasing = Application.isMobilePlatform ? 1 : 4,
                        filterMode = FilterMode.Bilinear,
                    };
                    shot.targetTexture = rt;
                    shot.Render();
                    shot.targetTexture = null;
                    portraits[i] = rt;
                    // Out of the next fighter's picture right away.
                    model.SetActive(false);
                }
            }
            catch (System.Exception e)
            {
                // Without pictures the cards still show each fighter's name.
                Debug.LogWarning("GorillaArena: couldn't take the fighter pictures. " + e.Message);
            }
            finally
            {
                RenderSettings.fog = fog;
                foreach (var o in made) if (o != null) Destroy(o);
                Destroy(rig);
            }
        }

        /// A row of picture cards, one per fighter. Returns the one tapped, or -1.
        /// pick2: tag team partner, marked 2 (the pick is marked 1). -1 outside tag team.
        private int FighterCards(Rect area, int pick, float s, out float height, bool showLocks = false, int pick2 = -1)
        {
            // Two rows at most (up to 12 fighters), so the info box and the buttons below still fit on a phone.
            int perRow = Mathf.Clamp(Mathf.Max(4, (roster.Length + 1) / 2), 1, 6);
            float gap = 6 * s, cardW = (area.width - gap * (perRow - 1)) / perRow;
            float picH = cardW, nameH = 22 * s, cardH = picH + nameH;
            int rows = (roster.Length + perRow - 1) / perRow;
            height = rows * cardH + (rows - 1) * gap;
            var name = new GUIStyle(GUI.skin.label) { fontSize = (int)(14 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
            // Badges (BOSS, HOME, LOCKED, 1 / 2) keep their own size, whatever the names shrink to.
            var badgeBase = new GUIStyle(name);
            bool twoLines = touch.Active;
            if (twoLines)
            {
                // Phones: the name may take two lines ("Phantom / Warrior"), on a dark strip over the
                // bottom of the picture, sized so the longest single word fits the card.
                name.wordWrap = true;
                name.alignment = TextAnchor.LowerCenter;
                int longestWord = roster.Max(f => f.displayName.Split(' ').Max(word => word.Length));
                name.fontSize = Mathf.Max(8, Mathf.Min(name.fontSize, (int)((cardW - 8 * s) / (longestWord * 0.62f))));
            }
            else
            {
                // One line under every card: shrink the type until the longest name fits.
                float widest = roster.Max(f => name.CalcSize(new GUIContent(f.displayName)).x);
                if (widest > cardW - 8 * s) name.fontSize = Mathf.Max(8, (int)(name.fontSize * (cardW - 8 * s) / widest * 0.92f));
            }
            int clicked = -1;
            for (int i = 0; i < roster.Length; i++)
            {
                bool picked = i == pick || i == pick2;
                var r = new Rect(area.x + (i % perRow) * (cardW + gap), area.y + (i / perRow) * (cardH + gap), cardW, cardH);
                // Frame: gold around the picked one.
                Fill(r, picked ? new Color(1f, 0.78f, 0.15f) : new Color(0.35f, 0.35f, 0.38f, 0.9f));
                float b = (picked ? 3f : 1.5f) * s;
                var inner = new Rect(r.x + b, r.y + b, r.width - 2 * b, r.height - 2 * b);
                Fill(inner, picked ? new Color(0.22f, 0.16f, 0.08f, 0.95f) : new Color(0.08f, 0.08f, 0.1f, 0.9f));
                var pic = new Rect(inner.x, inner.y, inner.width, picH - b);
                var tex = portraits != null && i < portraits.Length ? portraits[i] : null;
                if (tex != null)
                {
                    GUI.color = picked ? Color.white : new Color(0.62f, 0.62f, 0.62f, 1f);
                    GUI.DrawTexture(pic, tex, ScaleMode.ScaleToFit, true);
                    GUI.color = Color.white;
                }
                else
                {
                    var letter = new GUIStyle(name) { fontSize = (int)(cardW * 0.4f) };
                    GUI.Label(pic, roster[i].displayName.Substring(0, 1), letter);
                }
                if (roster[i].role == "BOSS")
                {
                    var tag = twoLines ? new Rect(pic.x + 3 * s, pic.y + 3 * s, 46 * s, 18 * s) : new Rect(pic.x + 3 * s, pic.y + 3 * s, 40 * s, 16 * s);
                    Fill(tag, new Color(0.8f, 0.1f, 0.08f, 0.95f));
                    GUI.Label(tag, "BOSS", new GUIStyle(badgeBase) { fontSize = (int)((twoLines ? 13 : 11) * s) });
                }
                bool locked = showLocks && Session != null && !Session.Unlocked(roster[i].fighterId);
                if (IsHome(roster[i].fighterId, arenaPick) && !(locked && twoLines)) // phones: a locked card's LOCKED text needs the room
                {
                    // This arena is its home: it fights a level up here.
                    // Phones: under the BOSS badge, clear of the two-line name at the bottom.
                    var tag = twoLines ? new Rect(pic.x + 3 * s, pic.y + 24 * s, 50 * s, 18 * s) : new Rect(pic.x + 3 * s, pic.yMax - 19 * s, 44 * s, 16 * s);
                    Fill(tag, new Color(1f, 0.75f, 0.12f, 0.95f));
                    var dark = new GUIStyle(badgeBase) { fontSize = (int)((twoLines ? 13 : 11) * s) };
                    dark.normal.textColor = new Color(0.15f, 0.08f, 0f);
                    GUI.Label(tag, "HOME", dark);
                }
                if (showLocks) LockTag(pic, roster[i], s, badgeBase);
                if (pick2 >= 0 && picked)
                {
                    // 1 = starts the fight, 2 = the partner.
                    var badge = new Rect(pic.xMax - 24 * s, pic.y + 3 * s, 21 * s, 21 * s);
                    Fill(badge, i == pick ? new Color(1f, 0.78f, 0.15f) : new Color(0.25f, 0.6f, 1f));
                    var num = new GUIStyle(badgeBase) { fontSize = (int)(15 * s) };
                    num.normal.textColor = new Color(0.1f, 0.07f, 0f);
                    GUI.Label(badge, i == pick ? "1" : "2", num);
                }
                name.normal.textColor = picked ? new Color(1f, 0.88f, 0.35f) : new Color(0.85f, 0.85f, 0.85f);
                if (twoLines)
                {
                    var strip = new Rect(inner.x, r.yMax - b - nameH * 1.9f, inner.width, nameH * 1.9f);
                    Fill(new Rect(strip.x, strip.y, strip.width, strip.height - nameH), new Color(0f, 0f, 0f, 0.65f));
                    GUI.Label(new Rect(strip.x + 2 * s, strip.y, strip.width - 4 * s, strip.height - 2 * s), roster[i].displayName, name);
                }
                else GUI.Label(new Rect(inner.x - 4 * s, r.yMax - nameH - b, inner.width + 8 * s, nameH), roster[i].displayName, name);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) clicked = i;
            }
            return clicked;
        }

        /// Name, a short bio, stat bars and specials for one fighter. Returns where it ends.
        private float FighterBio(Rect area, FighterDef def, float s)
        {
            float pad = 8 * s, x = area.x + pad, w = area.width - 2 * pad, y = area.y + pad;
            var nameStyle = new GUIStyle(GUI.skin.label) { fontSize = (int)(22 * s), fontStyle = FontStyle.Bold, clipping = TextClipping.Overflow }; // Overflow: on a short phone screen the text is taller than its box
            nameStyle.normal.textColor = Color.white;
            var roleStyle = new GUIStyle(GUI.skin.label) { fontSize = (int)(13 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight, clipping = TextClipping.Overflow };
            roleStyle.normal.textColor = new Color(1f, 0.8f, 0.2f);
            var text = new GUIStyle(GUI.skin.label) { fontSize = (int)(15 * s), wordWrap = true };
            text.normal.textColor = new Color(0.9f, 0.9f, 0.9f);
            var small = new GUIStyle(GUI.skin.label) { fontSize = (int)(12 * s), fontStyle = FontStyle.Bold, clipping = TextClipping.Overflow };
            small.normal.textColor = new Color(0.8f, 0.8f, 0.8f);

            // Work out the height first so the dark panel can go behind everything.
            string specials = SpecialsLine(def);
            float blurbH = text.CalcHeight(new GUIContent(def.blurb), w);
            var gold = new GUIStyle(text) { fontSize = (int)(14 * s) };
            gold.normal.textColor = new Color(1f, 0.85f, 0.35f);
            float specialsH = gold.CalcHeight(new GUIContent(specials), w);
            float barRowH = 20 * s;
            float total = pad + 30 * s + 22 * s + blurbH + 6 * s + barRowH * 2 + 6 * s + specialsH + pad;
            Fill(new Rect(area.x, area.y, area.width, total), new Color(0f, 0f, 0f, 0.55f));

            GUI.Label(new Rect(x, y, w, 28 * s), def.displayName.ToUpper(), nameStyle);
            if (!string.IsNullOrEmpty(def.role)) GUI.Label(new Rect(x, y + 4 * s, w, 24 * s), def.role, roleStyle);
            y += 32 * s;
            GUI.Label(new Rect(x, y, w, 18 * s), $"Fights with: {def.weapons}   ·   Health {def.maxHealth:0}", small);
            y += 20 * s;
            GUI.Label(new Rect(x, y, w, blurbH), def.blurb, text);
            y += blurbH + 6 * s;

            // Stat bars, two to a row.
            float half = (w - 12 * s) / 2f;
            // In its home arena a fighter gets +1 Power, Speed and Tough, shown in gold.
            int up = IsHome(def.fighterId, arenaPick) ? HomeStatBonus : 0;
            StatBar(new Rect(x, y, half, barRowH), "POWER", def.statPower, new Color(0.95f, 0.35f, 0.15f), small, s, up);
            StatBar(new Rect(x + half + 12 * s, y, half, barRowH), "SPEED", def.statSpeed, new Color(0.25f, 0.85f, 0.35f), small, s, up);
            y += barRowH;
            StatBar(new Rect(x, y, half, barRowH), "TOUGH", def.statToughness, new Color(0.3f, 0.6f, 1f), small, s, up);
            StatBar(new Rect(x + half + 12 * s, y, half, barRowH), "REACH", def.statReach, new Color(0.75f, 0.45f, 1f), small, s);
            y += barRowH + 6 * s;

            GUI.Label(new Rect(x, y, w, specialsH), specials, gold);
            return area.y + total;
        }

        /// The specials this fighter starts with, and how many more the shop has for it.
        private string SpecialsLine(FighterDef def)
        {
            string Name(string id) => abilityLibrary?.Find(id)?.displayName ?? id;
            var parts = new System.Collections.Generic.List<string>
            {
                "Q " + GorillaFighter.SignatureName(def.signature),
                "G " + GorillaFighter.SignatureName(def.ultimate),
                "V SUPER " + GorillaFighter.SignatureName(def.superMove),
            };
            for (int i = 0; i < Mathf.Min(2, def.abilities.Length); i++) parts.Add($"{i + 1} {Name(def.abilities[i])}");
            int more = def.abilities.Length - 2;
            return "Specials: " + string.Join("  ·  ", parts) + (more > 0 ? $"   (+{more} more in the shop)" : "");
        }

        /// bonus: the home arena's extra segments, in gold (past 10 they spill into an 11th).
        private static void StatBar(Rect r, string name, int value, Color c, GUIStyle small, float s, int bonus = 0)
        {
            float labelW = 52 * s;
            GUI.Label(new Rect(r.x, r.y, labelW, r.height), name, small);
            float plusW = bonus > 0 ? 24 * s : 0f;
            int slots = Mathf.Max(10, value + bonus);
            float bx = r.x + labelW, bw = r.width - labelW - plusW, seg = 2 * s;
            float each = (bw - seg * (slots - 1)) / slots, bh = r.height * 0.5f, by = r.y + (r.height - bh) / 2f;
            var gold = new Color(1f, 0.8f, 0.15f);
            for (int i = 0; i < slots; i++)
                Fill(new Rect(bx + i * (each + seg), by, each, bh), i < value ? c : i < value + bonus ? gold : new Color(1f, 1f, 1f, 0.12f));
            if (bonus > 0)
            {
                var plus = new GUIStyle(small) { alignment = TextAnchor.MiddleRight };
                plus.normal.textColor = gold;
                GUI.Label(new Rect(r.xMax - plusW, r.y, plusW, r.height), "+" + bonus, plus);
            }
        }

        private static void Fill(Rect r, Color c)
        {
            var was = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = was;
        }
    }
}
