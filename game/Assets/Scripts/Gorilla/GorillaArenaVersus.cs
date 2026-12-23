using System.Linq;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// The VERSUS screen at the start of every match: both picked fighters big on a stadium-lights
    /// background (you on the left in red, the rival on the right in blue), a fiery VS that slams in,
    /// and their names on plates. Then READY... FIGHT! as before. A tap, click or key skips it.
    /// The fighters' pictures are taken from their own 3D models when the match starts, so every
    /// fighter (and any fighter added later) gets one without a separate picture for each pair.
    public partial class GorillaArena
    {
        private const float VersusTime = 3.2f, VersusSkipAfter = 0.7f, VersusFadeTime = 0.35f;
        private const float VersusSlideIn = 0.35f, VersusSlamAt = 0.4f;
        private const int VersusPicW = 512, VersusPicH = 768;

        private float versusStart = -1f, versusUntil;
        private bool versusPicturesDue, versusAnnounceDue, versusBoomed;
        private RenderTexture versusLeft, versusRight;
        private string versusLeftName, versusRightName, versusLeftSub, versusRightSub, versusArenaName;
        private Texture2D versusBg, versusVs, versusPlateRed, versusPlateBlue, versusTint, versusArenaPic;

        private bool Versusing => versusStart >= 0f && GorillaClock.time < versusUntil;

        /// Starts the versus screen for the fighters just built. Returns how long it holds up READY.
        /// The editor checks and clip recorders (testDriver) skip it, as they skip READY.
        private float BeginVersus()
        {
            if (testDriver != null || player == null || rival == null) return 0f;
            versusBg ??= Resources.Load<Texture2D>("Versus/versus_bg");
            versusVs ??= Resources.Load<Texture2D>("Versus/versus_vs");
            versusPlateRed ??= Resources.Load<Texture2D>("Versus/versus_plate_red");
            versusPlateBlue ??= Resources.Load<Texture2D>("Versus/versus_plate_blue");
            versusTint ??= Resources.Load<Texture2D>("Versus/versus_tint");
            // The arena they're about to fight in, behind them (its painted picture), darkened and tinted
            // red and blue at the sides. Without one, the stadium lights.
            versusArenaPic = (int)arenaPick < GorillaStage.Pictures.Length ? Resources.Load<Texture2D>("Backdrops/" + GorillaStage.Pictures[(int)arenaPick]) : null;

            var me = roster[Mathf.Clamp(playerPick, 0, roster.Length - 1)];
            var them = roster[Mathf.Clamp(rivalPick, 0, roster.Length - 1)];
            versusLeftName = me.displayName.ToUpper();
            versusRightName = them.displayName.ToUpper();
            versusLeftSub = cpuVsCpu ? "CPU" : OnlineFight && !onlineHost ? "RIVAL" : "YOU";
            versusRightSub = OnlineFight ? (onlineHost ? "RIVAL" : "YOU") : InLadder ? $"LADDER  {ladderRung + 1} OF {ladderOrder.Length}" : them.role == "BOSS" ? "BOSS" : "RIVAL CPU";
            if (playerMate != null && playerPartner >= 0 && playerPartner < roster.Length) versusLeftSub += "  +  " + roster[playerPartner].displayName.ToUpper();
            if (rivalMate != null && rivalPartner >= 0 && rivalPartner < roster.Length) versusRightSub += "  +  " + roster[rivalPartner].displayName.ToUpper();
            versusArenaName = GorillaStage.Names[(int)arenaPick].ToUpper();

            versusStart = GorillaClock.time;
            versusUntil = GorillaClock.time + VersusTime;
            versusPicturesDue = true; // taken in Update: FIGHT! is often pressed inside OnGUI, no place to render a camera
            versusBoomed = false;
            return VersusTime;
        }

        /// Runs every frame of a fight, before anything else. Takes the pictures, plays the slam,
        /// and once the screen is gone lets the announcer call the round.
        private void VersusTick()
        {
            if (versusPicturesDue)
            {
                versusPicturesDue = false;
                FreeVersusPictures();
                var me = roster[Mathf.Clamp(playerPick, 0, roster.Length - 1)];
                var them = roster[Mathf.Clamp(rivalPick, 0, roster.Length - 1)];
                // Both pictures are sized against the taller fighter, so a boss towers over a regular fighter
                // as in the ring. A fighter too wide for its picture (a tail, a hammer) steps back a little on
                // its own; past that its tail is cut rather than shrinking it.
                float tallest = Mathf.Max(me.height, them.height);
                var tintR = PlayerTeam.Contains(rivalPick) ? rivalTint : Color.white;
                versusLeft = VersusPicture(me, Color.white, true, out float needL, tallest);
                versusRight = VersusPicture(them, tintR, false, out float needR, tallest);
                if (needL > 1.01f)
                {
                    if (versusLeft != null) { versusLeft.Release(); Destroy(versusLeft); }
                    versusLeft = VersusPicture(me, Color.white, true, out _, tallest, Mathf.Min(1.2f, needL));
                }
                if (needR > 1.01f)
                {
                    if (versusRight != null) { versusRight.Release(); Destroy(versusRight); }
                    versusRight = VersusPicture(them, tintR, false, out _, tallest, Mathf.Min(1.2f, needR));
                }
                // The pictures took a moment: start the clock now, so the slide-in isn't skipped.
                float late = GorillaClock.time - versusStart;
                versusStart += late;
                versusUntil += late;
                readyUntil += late;
                bannerUntil += late;
            }
            if (versusStart < 0f) return;
            if (!versusBoomed && GorillaClock.time - versusStart >= VersusSlamAt)
            {
                versusBoomed = true;
                if (impact != null) impact.Boom();
            }
            if (GorillaClock.time >= versusUntil)
            {
                versusStart = -1f;
                FreeVersusPictures();
                if (versusAnnounceDue)
                {
                    versusAnnounceDue = false;
                    AnnounceRound();
                }
            }
        }

        /// A tap, click or key after the first moment: straight on to READY.
        private void SkipVersus()
        {
            if (!Versusing || GorillaClock.time - versusStart < VersusSkipAfter) return;
            float left = versusUntil - GorillaClock.time - VersusFadeTime;
            if (left <= 0f) return;
            versusUntil -= left;
            readyUntil -= left;
            bannerUntil -= left;
        }

        private void FreeVersusPictures()
        {
            foreach (var rt in new[] { versusLeft, versusRight })
            {
                if (rt == null) continue;
                rt.Release();
                Destroy(rt);
            }
            versusLeft = versusRight = null;
        }

        /// A tall picture of one fighter from the knees up, in its fighting stance, turned toward the
        /// middle of the screen, with a warm (left) or cool (right) rim light to match the background.
        /// Each fighter's pose on the versus screen: a clip (matched by the end of its name) and how far into it,
        /// picked from the review grid (StageShots.VersusShotsFromCommandLine writes poses/*.png).
        /// A fighter not listed stands in FightIdle, or its guard.
        private static readonly System.Collections.Generic.Dictionary<string, (string clip, float at)> VersusPoses = new System.Collections.Generic.Dictionary<string, (string clip, float at)>
        {
            // His saw hands come up in front of his face in the fight stance: near the end of his victory pose
            // he stands tall with the saws down and his face clear.
            { "metalzinc", ("Victory", 0.8f) },
            // Wide-legged (fight stance, idle, taunt) his jeans pull open at the seam, seen head on. The end of his
            // victory pose stands him tall with his feet closer together.
            { "megaton", ("Victory", 0.8f) },
        };

        /// How far each picture turns toward the middle (degrees). Most look best at 26.
        private static readonly System.Collections.Generic.Dictionary<string, float> VersusTurn = new System.Collections.Generic.Dictionary<string, float>
        {
            { "metalzinc", 12f },
            { "megaton", 34f },
        };

        /// Extra room across the picture for a fighter holding something out (Jacke Nelson's hammer).
        private static readonly System.Collections.Generic.Dictionary<string, float> VersusRoom = new System.Collections.Generic.Dictionary<string, float>
        {
            { "gorilla", 1.45f },
        };

        private int versusSpot; // each picture's model stands somewhere new, so none shows up in another's picture

        /// The pose candidates the review grid tries for every fighter.
        private static readonly (string clip, float at)[] VersusPoseTries =
        {
            ("FightIdle", 0f), ("FightIdle", 0.5f), ("BoxIdle", 0f), ("Idle", 0.3f), ("SwordGuard", 0f), ("SwordIdle", 0.3f),
            ("Taunt", 0.3f), ("Taunt", 0.6f), ("Flex", 0.4f), ("Flex", 0.7f), ("Victory", 0.4f), ("Victory", 0.8f),
        };

        /// tallest: the taller fighter's height in metres (both pictures use it, so sizes compare).
        /// zoom: steps the camera back (1 = knees of the taller fighter to just over its head).
        /// need: the zoom this fighter needs to fit across its picture.
        private RenderTexture VersusPicture(FighterDef def, Color tint, bool onLeft, out float need, float tallest, float zoom = 1f, string poseClip = null, float poseAt = 0f)
        {
            need = 1f;
            var prefab = Resources.Load<GameObject>(def.folder + "/" + def.folder);
            if (prefab == null) return null;
            if (cam != null) cam.cullingMask &= ~(1 << PortraitLayer);
            var rig = new GameObject("Versus rig");
            var made = new System.Collections.Generic.List<Object>();
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            try
            {
                var shot = new GameObject("Versus camera").AddComponent<Camera>();
                shot.transform.SetParent(rig.transform, false);
                shot.enabled = false;
                shot.cullingMask = 1 << PortraitLayer;
                shot.clearFlags = CameraClearFlags.SolidColor;
                shot.backgroundColor = new Color(0f, 0f, 0f, 0f);
                shot.fieldOfView = 26f;
                shot.aspect = (float)VersusPicW / VersusPicH;
                shot.nearClipPlane = 0.05f;
                shot.farClipPlane = 200f;

                var spot = new Vector3(onLeft ? -60f : 60f, -400f, 60f + (versusSpot++ % 40) * 25f);
                var model = Instantiate(prefab, spot, Quaternion.identity);
                made.Add(model);
                foreach (var t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = PortraitLayer;
                var clips = Resources.LoadAll<AnimationClip>(def.folder).Where(c => !c.name.StartsWith("__preview__")).ToArray();
                if (poseClip == null && VersusPoses.TryGetValue(def.fighterId, out var pose)) { poseClip = pose.clip; poseAt = pose.at; }
                AnimationClip stance = null;
                if (poseClip != null)
                {
                    stance = clips.FirstOrDefault(c => c.name.EndsWith("|" + poseClip) || c.name == poseClip);
                    if (stance == null) return null; // a review try this fighter has no clip for
                }
                stance ??= clips.FirstOrDefault(c => c.name.EndsWith("FightIdle"))
                           ?? clips.FirstOrDefault(c => c.name.EndsWith(def.hasSword ? "SwordGuard" : "BoxIdle"))
                           ?? clips.FirstOrDefault(c => c.name.EndsWith("Idle"));
                if (stance != null) stance.SampleAnimation(model, stance.length * poseAt);
                var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => !r.name.Contains("Hammer")).ToArray<Renderer>();
                if (skins.Length == 0) return null;
                made.Add(ApplyMaterial(def.folder, skins, tint));
                foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;

                // Measure the posed body, then frame it from about the knees up.
                var baked = new Mesh();
                ((SkinnedMeshRenderer)skins[0]).BakeMesh(baked, true);
                var skin = skins[0].transform;
                var points = baked.vertices.Select(v => skin.TransformPoint(v)).ToArray();
                Destroy(baked);
                float low = points.Min(p => p.y), high = points.Max(p => p.y), tall = high - low;
                var upper = points.Where(p => p.y > low + tall * 0.3f).ToArray();
                // Sized against the taller fighter, "somewhat" to scale: the real height difference is softened
                // (square root), so a regular fighter next to a boss is clearly smaller but still shows from the
                // waist up above the name plate. Both stand on the same line.
                float ratio = Mathf.Clamp01(def.height / Mathf.Max(0.5f, tallest));
                float shown = Mathf.Max(tallest, def.height) * Mathf.Sqrt(ratio);       // metres it is drawn as
                float perMetre = tall / Mathf.Max(0.5f, shown);
                float refTall = Mathf.Max(tallest, def.height) * perMetre;
                float span = refTall * 0.95f * zoom; // the taller fighter's shins (0.15) to a little over its head (1.1)
                var aim = new Vector3((upper.Min(p => p.x) + upper.Max(p => p.x)) / 2f, low + refTall * 0.625f, (upper.Min(p => p.z) + upper.Max(p => p.z)) / 2f);
                // A wide fighter (wings, a tail) still has to fit across. Props aren't measured (some models
                // carry parts parked away from the body); a fighter who holds one out gets extra room instead.
                var chest = points.Where(p => p.y > low + tall * 0.45f).ToArray(); // above a tail
                float across = Mathf.Max(chest.Max(p => p.x) - chest.Min(p => p.x), chest.Max(p => p.z) - chest.Min(p => p.z));
                if (VersusRoom.TryGetValue(def.fighterId, out var room)) across *= room;
                float vHalf = Mathf.Tan(shot.fieldOfView * 0.5f * Mathf.Deg2Rad);
                need = across * 1.3f / shot.aspect / (refTall * 0.95f);
                float away = span / 2f / vHalf;
                // Models face +Z. Seen from a little to one side so they turn toward the middle.
                var dir = Quaternion.Euler(-2f, (onLeft ? 1f : -1f) * (VersusTurn.TryGetValue(def.fighterId, out var turn) ? turn : 26f), 0f) * Vector3.forward;
                shot.transform.position = aim + dir * away;
                shot.transform.rotation = Quaternion.LookRotation(aim - shot.transform.position);

                Light AddLight(Vector3 towards, Color c, float power)
                {
                    var l = new GameObject("Versus light").AddComponent<Light>();
                    l.transform.SetParent(rig.transform, false);
                    l.type = LightType.Directional;
                    l.transform.rotation = Quaternion.LookRotation(towards);
                    l.color = c;
                    l.intensity = power;
                    l.cullingMask = 1 << PortraitLayer;
                    l.shadows = LightShadows.None;
                    return l;
                }
                float side = onLeft ? 1f : -1f;
                AddLight(new Vector3(-side * 0.35f, -0.45f, -1f), new Color(1f, 0.95f, 0.88f), 0.95f);                                       // key, from the camera side
                AddLight(new Vector3(side * 0.6f, -0.1f, -0.5f), new Color(0.55f, 0.6f, 0.85f), 0.3f);                                     // soft fill
                AddLight(new Vector3(side * 0.8f, -0.3f, 0.6f), onLeft ? new Color(1f, 0.55f, 0.2f) : new Color(0.35f, 0.65f, 1f), 1.2f);  // rim from behind, toward the middle
                AddLight(new Vector3(-side * 0.8f, -0.2f, 0.6f), onLeft ? new Color(1f, 0.35f, 0.15f) : new Color(0.25f, 0.45f, 1f), 0.7f); // rim on the outer edge

                var rt = new RenderTexture(VersusPicW, VersusPicH, 24, RenderTextureFormat.ARGB32)
                {
                    name = def.displayName + " versus picture",
                    antiAliasing = Application.isMobilePlatform ? 1 : 4,
                    filterMode = FilterMode.Bilinear,
                };
                // Only this rig's lights: the arena's own lights would wash out white and silver fighters.
                var others = FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.transform.parent != rig.transform).ToArray();
                var masks = others.Select(l => l.cullingMask).ToArray();
                foreach (var l in others) l.cullingMask &= ~(1 << PortraitLayer);
                var ambient = RenderSettings.ambientIntensity;
                RenderSettings.ambientIntensity = ambient * 0.6f;
                try
                {
                    shot.targetTexture = rt;
                    shot.Render();
                    shot.targetTexture = null;
                }
                finally
                {
                    for (int i = 0; i < others.Length; i++) if (others[i] != null) others[i].cullingMask = masks[i];
                    RenderSettings.ambientIntensity = ambient;
                }
                return rt;
            }
            catch (System.Exception e)
            {
                // Without a picture the screen still shows the names.
                Debug.LogWarning("GorillaArena: couldn't take the versus picture of " + def.displayName + ". " + e.Message);
                return null;
            }
            finally
            {
                RenderSettings.fog = fog;
                foreach (var o in made) if (o != null) Destroy(o);
                Destroy(rig);
            }
        }

        /// First thing in OnGUI: while the screen is up a tap, click or key skips it, and never
        /// reaches a button under it.
        private void VersusInput()
        {
            if (!Versusing || selecting || OnlineFight) return; // online it can't be skipped: both devices show it for the same time
            var e = Event.current;
            if (e == null || (e.type != EventType.MouseDown && e.type != EventType.KeyDown)) return;
            SkipVersus();
            e.Use();
        }

        /// Drawn last in OnGUI, over everything (HUD, READY banner, buttons).
        private void DrawVersus()
        {
            if (!Versusing || selecting) return;
            float w = Screen.width, h = Screen.height, t = GorillaClock.time - versusStart;
            float fade = Mathf.Clamp01((versusUntil - GorillaClock.time) / VersusFadeTime);
            var was = GUI.color;

            // Everything fades out together at the end, showing the arena behind.
            Color A(Color c) => new Color(c.r, c.g, c.b, c.a * fade);
            GUI.color = A(Color.black);
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            var back = versusArenaPic != null && versusTint != null ? versusArenaPic : versusBg;
            if (back != null)
            {
                GUI.color = A(Color.white);
                // A slow push in on the arena while it holds.
                float push = 1f + 0.04f * Mathf.Clamp01(t / VersusTime);
                GUI.DrawTexture(new Rect(w / 2f - w * push / 2f, h / 2f - h * push / 2f, w * push, h * push), back, ScaleMode.ScaleAndCrop);
                if (back == versusArenaPic) GUI.DrawTexture(new Rect(0, 0, w, h), versusTint, ScaleMode.StretchToFill, true);
            }

            // The fighters slide in from each side.
            float slide = Ease(Mathf.Clamp01(t / VersusSlideIn));
            float picH = h * 0.95f, picW = picH * VersusPicW / VersusPicH;
            float cxL = Mathf.Min(w * 0.22f, w * 0.5f - picW * 0.4f), cxR = w - cxL;
            var left = new Rect(Mathf.Lerp(-picW, cxL - picW / 2f, slide), h - picH, picW, picH);
            var right = new Rect(Mathf.Lerp(w, cxR - picW / 2f, slide), h - picH, picW, picH);
            // A slow drift toward the middle while it holds, so it doesn't look frozen.
            float drift = Mathf.Clamp01((t - VersusSlideIn) / (VersusTime - VersusSlideIn)) * w * 0.012f;
            left.x += drift; right.x -= drift;
            GUI.color = A(Color.white);
            if (versusLeft != null) GUI.DrawTexture(left, versusLeft, ScaleMode.StretchToFill, true);
            if (versusRight != null) GUI.DrawTexture(right, versusRight, ScaleMode.StretchToFill, true);

            // The arena's name, small, at the top.
            var arenaStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(10, (int)(h * 0.045f)), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
            Outlined(new Rect(0, h * 0.025f, w, h * 0.06f), versusArenaName, arenaStyle, A(new Color(0.95f, 0.95f, 1f)), A(new Color(0f, 0f, 0f, 0.85f)), Mathf.Max(1f, h * 0.002f));

            // The name plates slide in under them.
            float plate = Ease(Mathf.Clamp01((t - 0.25f) / 0.3f));
            float pw = Mathf.Min(w * 0.44f, h * 0.95f), ph = pw * 0.17f, py = h - ph - h * 0.04f;
            var plateL = new Rect(Mathf.Lerp(-pw, w * 0.02f, plate), py, pw, ph);
            var plateR = new Rect(Mathf.Lerp(w, w * 0.98f - pw, plate), py, pw, ph);
            NamePlate(plateL, versusPlateRed, versusLeftName, versusLeftSub, true, A);
            NamePlate(plateR, versusPlateBlue, versusRightName, versusRightSub, false, A);

            // VS slams in from big to its size, with a flash and a shake.
            if (t >= VersusSlamAt - 0.12f && versusVs != null)
            {
                float k = Mathf.Clamp01((t - (VersusSlamAt - 0.12f)) / 0.12f);
                float scale = Mathf.Lerp(2.6f, 1f, k * k);
                float shake = t > VersusSlamAt && t < VersusSlamAt + 0.25f ? (1f - (t - VersusSlamAt) / 0.25f) * h * 0.012f : 0f;
                float vh = h * 0.32f * scale, vw = vh * versusVs.width / versusVs.height;
                float pulse = 1f + 0.025f * Mathf.Sin(Mathf.Max(0f, t - VersusSlamAt) * 7f);
                vh *= pulse; vw *= pulse;
                var vs = new Rect(w / 2f - vw / 2f + Random.Range(-shake, shake), h * 0.5f - vh / 2f + Random.Range(-shake, shake), vw, vh);
                GUI.color = A(new Color(1f, 1f, 1f, k));
                GUI.DrawTexture(vs, versusVs, ScaleMode.ScaleToFit, true);
            }
            if (t >= VersusSlamAt && t < VersusSlamAt + 0.22f)
            {
                GUI.color = A(new Color(1f, 0.95f, 0.8f, 0.55f * (1f - (t - VersusSlamAt) / 0.22f)));
                GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            }

            if (t >= VersusSkipAfter)
            {
                var hint = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(9, (int)(h * 0.022f)), alignment = TextAnchor.MiddleCenter };
                GUI.color = A(new Color(1f, 1f, 1f, 0.55f));
                GUI.Label(new Rect(0, h * 0.955f, w, h * 0.04f), touch.Active ? "tap to skip" : "press any key to skip", hint);
            }
            GUI.color = was;
        }

        private void NamePlate(Rect r, Texture2D plate, string name, string sub, bool onLeft, System.Func<Color, Color> A)
        {
            if (plate != null)
            {
                GUI.color = A(Color.white);
                GUI.DrawTexture(r, plate, ScaleMode.StretchToFill, true);
            }
            float pad = r.width * 0.09f;
            var nameStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(10, (int)(r.height * 0.5f)),
                fontStyle = FontStyle.BoldAndItalic,
                alignment = onLeft ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight,
                wordWrap = false,
                clipping = TextClipping.Overflow,
            };
            var nameRect = new Rect(r.x + pad, r.y + r.height * 0.04f, r.width - 2 * pad, r.height * 0.62f);
            // One line: shrink a long name until it fits the plate.
            float wide = nameStyle.CalcSize(new GUIContent(name)).x;
            if (wide > nameRect.width) nameStyle.fontSize = Mathf.Max(8, (int)(nameStyle.fontSize * nameRect.width / wide));
            Outlined(nameRect, name, nameStyle, A(new Color(1f, 0.86f, 0.3f)), A(new Color(0.12f, 0.03f, 0f, 0.95f)), Mathf.Max(1f, r.height * 0.025f));
            var subStyle = new GUIStyle(nameStyle) { fontSize = Mathf.Max(8, (int)(r.height * 0.2f)), fontStyle = FontStyle.Bold };
            float subWide = subStyle.CalcSize(new GUIContent(sub)).x;
            var subRect = new Rect(r.x + pad, r.y + r.height * 0.62f, r.width - 2 * pad, r.height * 0.3f);
            if (subWide > subRect.width) subStyle.fontSize = Mathf.Max(7, (int)(subStyle.fontSize * subRect.width / subWide));
            Outlined(subRect, sub, subStyle, A(new Color(0.95f, 0.95f, 0.95f)), A(new Color(0f, 0f, 0f, 0.8f)), 1f);
        }

        /// Words with a dark edge all round, so they read over anything.
        private static void Outlined(Rect r, string text, GUIStyle style, Color fill, Color edge, float thick)
        {
            GUI.color = Color.white;
            style.normal.textColor = edge;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (dx != 0 || dy != 0) GUI.Label(new Rect(r.x + dx * thick, r.y + dy * thick, r.width, r.height), text, style);
            GUI.Label(new Rect(r.x + thick * 0.6f, r.y + thick * 1.8f, r.width, r.height), text, style); // drop shadow
            style.normal.textColor = fill;
            GUI.Label(r, text, style);
        }

        private static float Ease(float x) => 1f - (1f - x) * (1f - x) * (1f - x);
    }
}
