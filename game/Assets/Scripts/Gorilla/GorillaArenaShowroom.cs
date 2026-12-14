using System.Linq;
using Bubba.Abilities;
using Bubba.Backend;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// The shop from the home screen. First a big picture card for every fighter. Tap one and
    /// it stands in the ring on the left of the screen, turning slowly, with its specials and
    /// weapons on the right. WATCH plays that move on a sparring partner, so you can see what
    /// you are buying before you spend your points on it.
    public partial class GorillaArena
    {
        private bool showroomOpen; // a fighter is on show (false: the picture cards)

        // The fighter on show: its real model in the fight stance, like on the home screen.
        private Transform standHolder;
        private GameObject standModel;
        private AnimationClip standPose;
        private int standFor = -1;

        // The move being shown: real fighters, so it looks exactly like in a fight.
        private GorillaFighter demoStar, demoPartner;
        private CatalogAbility demoItem;
        private float demoStart, demoNextPress;
        private int demoPresses;
        private string showroomNote;

        private const float DemoSeconds = 9f; // the longest a move is shown before the stand comes back

        private bool DemoPlaying => demoItem != null && demoStar != null && demoPartner != null;

        /// Where the list starts: the right half is the shop, the left half shows the fighter.
        private static float ShowroomPanelX(float w) => w * 0.5f;

        private FighterDef ShopDef => roster[Mathf.Clamp(shopPick, 0, roster.Length - 1)];

        private void OpenShowroom(int pick)
        {
            if (pick != shopPick) loadoutTried = null;
            shopPick = pick;
            showroomOpen = true;
            showroomNote = null;
            StopDemo();
        }

        private void CloseShowroom()
        {
            showroomOpen = false;
            StopDemo();
            HideLastFight(false);
        }

        /// The fighters from the last fight are still standing in the ring: out of the way while
        /// a fighter is on show, back afterwards.
        private void HideLastFight(bool hide)
        {
            foreach (var f in new[] { player, rival })
                if (f != null && f.gameObject.activeSelf == hide) f.gameObject.SetActive(!hide);
        }

        // ---------- The 3D side ----------

        /// Each frame while the shop is open: the fighter on show, or the move being shown.
        private void ShowroomScene()
        {
            if (!showroomOpen)
            {
                StopDemo();
                if (standHolder != null && standHolder.gameObject.activeSelf) standHolder.gameObject.SetActive(false);
                OrbitIdleCamera();
                return;
            }
            HideLastFight(true);
            if (DemoPlaying)
            {
                TickDemo();
                return;
            }
            var def = ShopDef;
            if (standFor != shopPick) BuildStand(def);
            if (standHolder == null)
            {
                OrbitIdleCamera();
                return;
            }
            if (!standHolder.gameObject.activeSelf) standHolder.gameObject.SetActive(true);
            // Turning slowly one way and back, like a figure on a stand in a shop window.
            standHolder.rotation = Quaternion.Euler(0f, 180f + modelYaw - 15f + 25f * Mathf.Sin(Time.time * 0.45f), 0f);
            if (standModel != null && standPose != null && standPose.length > 0f) standPose.SampleAnimation(standModel, Time.time % standPose.length);
            ShowroomCamera(standHolder.position, def.height, def.height * 1.2f);
        }

        private void BuildStand(FighterDef def)
        {
            if (standHolder != null) Destroy(standHolder.gameObject);
            standHolder = null;
            standModel = null;
            standPose = null;
            standFor = shopPick; // tried once, so a fighter with no model doesn't retry every frame
            try
            {
                standHolder = new GameObject("Shop: " + def.displayName).transform;
                standHolder.position = Vector3.zero;
                float hold = -1f;
                standModel = StandModel(def, standHolder, "", ref hold, out standPose);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"GorillaArena: couldn't show {def.displayName} in the shop. " + e.Message);
                standModel = null;
            }
            if (standModel == null && standHolder != null)
            {
                Destroy(standHolder.gameObject);
                standHolder = null;
            }
        }

        /// Frames a spot in the left half of the screen (the shop list covers the right half).
        /// tall is how high to fit, span how wide.
        private void ShowroomCamera(Vector3 focus, float tall, float span)
        {
            if (cam == null) return;
            float left = Mathf.Clamp(ShowroomPanelX(Screen.width) / Mathf.Max(1f, Screen.width), 0.3f, 1f);
            float tan = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), aspect = Mathf.Max(0.3f, cam.aspect);
            float away = Mathf.Max(2.4f, tall * 1.5f / (2f * tan), span / (2f * tan * aspect * left));
            float wide = 2f * away * tan * aspect;
            // Move the camera right so the focus sits in the middle of the free left part.
            var target = new Vector3(focus.x + (0.5f - left / 2f) * wide, tall * 0.58f, focus.z - away);
            float k = 1f - Mathf.Exp(-5f * Time.deltaTime);
            cam.transform.position = Vector3.Lerp(cam.transform.position, target, k);
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.identity, k);
            HideNearRopes();
        }

        /// Leaving the shop: put the fighter on show and the sparring pair away.
        private void LeaveShowroom()
        {
            StopDemo();
            showroomOpen = false;
            if (standHolder != null) Destroy(standHolder.gameObject);
            standHolder = null;
            standModel = null;
            standPose = null;
            standFor = -1;
            DestroyDemoPair();
            HideLastFight(false);
            // The camera came close, so some ropes were hidden: put them all back.
            if (stage != null) foreach (var r in stage.edges) if (r != null) r.enabled = true;
        }

        // ---------- Showing a move ----------

        /// Who stands in to take the hits: Jacke Nelson, or Speed Zinc when Jacke Nelson is on show.
        private FighterDef SparringPartner(FighterDef def) =>
            roster.FirstOrDefault(f => f != def && f.fighterId == "gorilla")
            ?? roster.FirstOrDefault(f => f != def && f.fighterId == "hedgehog")
            ?? roster.FirstOrDefault(f => f != def)
            ?? def;

        private void BuildDemoPair(FighterDef def)
        {
            DestroyDemoPair();
            try
            {
                if (stage != null) ringHalfWidth = stage.Half;
                demoStar = BuildGorilla(def, "Shop demo", PlayerStart, Color.white);
                // Greyed a little, so it reads as the sparring partner rather than another fighter on show.
                demoPartner = BuildGorilla(SparringPartner(def), "Sparring partner", RivalStart, new Color(0.6f, 0.6f, 0.65f));
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"GorillaArena: couldn't set up the shop demo for {def.displayName}. " + e.Message);
            }
            if (demoStar == null || demoPartner == null)
            {
                DestroyDemoPair();
                return;
            }
            demoStar.opponent = demoPartner;
            demoPartner.opponent = demoStar;
            foreach (var f in new[] { demoStar, demoPartner })
            {
                f.ledge = false;
                f.slippery = false;
                if (stage != null)
                {
                    f.propAt = stage.PropAt;
                    f.nearestCar = stage.NearestCar;
                }
                // The sparks, dust and shakes of a real fight.
                f.GotHit += (victim, dmg, blocked) =>
                {
                    Vector3 at = victim.Bone("Spine1") != null ? victim.Bone("Spine1").position : victim.transform.position + Vector3.up * victim.height * 0.6f;
                    impact.Hit(at, dmg, blocked);
                };
                f.Swung += (who, m) => impact.Whoosh(m.damage / 5f);
                f.UsedSpecial += (who, name) => { if (name == "Roar" || name == "Quill Burst") Shockwave(who.transform.position); };
                f.WildHit += (at, n) => impact.Hit(at, 6f, false);
                f.Stomped += (who, at, big) => { impact.Slam(at); impact.DustRing(at, big ? 1.6f : 1f); };
                f.Pounded += who => { impact.Slam(who.transform.position); Shockwave(who.transform.position); };
                f.gameObject.SetActive(false);
            }
        }

        private void DestroyDemoPair()
        {
            foreach (var f in new[] { demoStar, demoPartner })
            {
                if (f == null) continue;
                flashMats.Remove(f);
                Destroy(f.gameObject);
            }
            demoStar = demoPartner = null;
            demoItem = null;
        }

        /// Plays this special or weapon on the sparring partner.
        private void StartDemo(FighterDef def, CatalogAbility item)
        {
            AbilityDefinition special = null;
            if (!item.IsWeapon)
            {
                special = abilityLibrary.Find(item.id);
                if (special == null)
                {
                    showroomNote = $"No preview of {item.name} yet.";
                    return;
                }
            }
            // A fresh pair every time: a big hit can leave the partner flung across the arena,
            // or mid-way through a trip to another arena, and nothing should carry over.
            BuildDemoPair(def);
            if (demoStar == null || demoPartner == null)
            {
                showroomNote = $"Couldn't show {item.name}.";
                return;
            }
            if (standHolder != null) standHolder.gameObject.SetActive(false);
            demoPartner.gameObject.SetActive(true);
            demoStar.gameObject.SetActive(true);
            demoPartner.ResetFighter(RivalStart);
            demoStar.ResetFighter(PlayerStart);
            demoPartner.FaceOpponentNow();
            demoStar.gear = item.IsWeapon ? item.gear : "";
            demoStar.gearBoost = item.IsWeapon ? item.boost : 1f;
            if (special != null)
            {
                demoStar.specials = new[] { special, null };
                demoStar.FillSpecial();
            }
            demoItem = item;
            demoStart = Time.time;
            demoNextPress = Time.time + 0.4f; // a moment to see them squared up first
            demoPresses = 0;
            showroomNote = null;
        }

        /// How many presses show this off: a special once (a power-up then a few punches to
        /// show it working), a weapon three strikes with it.
        private int DemoPressCount(CatalogAbility item)
        {
            if (item.IsWeapon) return 3;
            var a = abilityLibrary.Find(item.id);
            bool buff = a != null && a.effect != AbilityEffect.Strike && a.effect != AbilityEffect.Stagger && a.effect != AbilityEffect.Signature;
            return buff ? 4 : 1;
        }

        private GorillaCommand DemoPress(CatalogAbility item, int n)
        {
            var cmd = GorillaCommand.None;
            if (!item.IsWeapon)
            {
                if (n == 0) cmd.special = 0;
                else cmd.swing = true;
                return cmd;
            }
            switch (item.gear)
            {
                case "hammer": cmd.hammer = true; break;
                case "feet": cmd.kick = true; break;
                case "tail": cmd.kick = true; break; // the third kick in a row is the tail smack
                case "jaws": cmd.heavy = true; break;
                default: cmd.swing = true; break; // fists, claws and blades
            }
            return cmd;
        }

        private void TickDemo()
        {
            float t = Time.time - demoStart;
            int presses = DemoPressCount(demoItem);
            var cmd = GorillaCommand.None;
            if (demoPresses < presses && Time.time >= demoNextPress)
            {
                cmd = DemoPress(demoItem, demoPresses);
                // After a power-up, wait for it to finish before the punches that show it working.
                demoNextPress = Time.time + (demoPresses == 0 && !demoItem.IsWeapon ? 1.4f : demoItem.gear == "jaws" ? 2.6f : 0.55f);
                demoPresses++;
            }
            demoStar.Tick(cmd);
            demoPartner.Tick(GorillaCommand.None);

            // Frame both, but when a big hit sends the partner flying, stay with the fighter on show.
            Vector3 a = demoStar.transform.position, b = demoPartner.transform.position;
            float tall = Mathf.Max(demoStar.height, demoPartner.height);
            float half = Mathf.Clamp((b.x - a.x) * 0.5f, -2.5f, 2.5f);
            ShowroomCamera(new Vector3(a.x + half, 0f, 0f), tall, Mathf.Min(Mathf.Abs(a.x - b.x) + 3f, 8f));

            bool finished = demoPresses >= presses && t > 2.5f && demoStar.Current == null && !demoPartner.IsDown;
            if (finished || t > DemoSeconds) StopDemo();
        }

        private void StopDemo()
        {
            demoItem = null;
            if (demoStar != null) demoStar.gameObject.SetActive(false);
            if (demoPartner != null) demoPartner.gameObject.SetActive(false);
        }

        // ---------- The screen ----------

        /// The shop from the home screen: the picture cards, or one fighter up close.
        private void HomeShop(float s)
        {
            if (showroomOpen) ShowroomScreen(s);
            else ShopCards(s);
        }

        /// Big picture cards for every fighter. Tap one to see it up close.
        private void ShopCards(float s)
        {
            float w = Screen.width, h = Screen.height;
            float ts = touch.Active ? s * 1.3f : s; // words big enough to read on a phone
            Fill(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, 0.7f));
            var title = new GUIStyle(GUI.skin.label) { fontSize = (int)(40 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            title.normal.textColor = new Color(1f, 0.85f, 0.2f);
            GUI.Label(new Rect(0, h * 0.02f, w, 50 * s), "SHOP", title);
            var hint = new GUIStyle(GUI.skin.label) { fontSize = (int)(16 * ts), alignment = TextAnchor.MiddleCenter };
            hint.normal.textColor = new Color(0.85f, 0.85f, 0.85f);
            GUI.Label(new Rect(0, h * 0.02f + 46 * s, w, 24 * ts), "Tap a fighter to see them up close and watch their moves", hint);
            HomeButton(s);

            // As big as fits: five to a row, all rows on the screen at once.
            const int perRow = 5;
            int rows = (roster.Length + perRow - 1) / perRow;
            float top = h * 0.02f + 46 * s + 30 * ts, gap = 6 * ts, nameH = 22 * ts; // FighterCards' own gap and name line
            float byHeight = (h - top - 10 * s - (rows - 1) * gap) / rows - nameH;
            float byWidth = (w * 0.94f - (perRow - 1) * gap) / perRow;
            float cardW = Mathf.Max(40 * s, Mathf.Min(byHeight, byWidth));
            float areaW = cardW * perRow + gap * (perRow - 1);
            int clicked = FighterCards(new Rect((w - areaW) / 2f, top, areaW, 0), shopPick, ts, out _, true, perRow);
            if (clicked >= 0) OpenShowroom(clicked);
        }

        /// One fighter up close: the fighter on the left, its specials and weapons on the right.
        private void ShowroomScreen(float s)
        {
            float w = Screen.width, h = Screen.height;
            float ts = touch.Active ? s * 1.3f : s; // words and buttons big enough for a finger
            var def = ShopDef;
            float px = ShowroomPanelX(w), pw = w - px - 12 * s;
            // Dark behind the list only, so the fighter stays bright.
            Fill(new Rect(px - 10 * s, 0, w - px + 10 * s, h), new Color(0.03f, 0.03f, 0.04f, 0.82f));

            HomeButton(s);
            var backStyle = new GUIStyle(GUI.skin.button) { fontSize = (int)(16 * s), fontStyle = FontStyle.Bold };
            GUI.backgroundColor = new Color(0.35f, 0.35f, 0.4f);
            if (GUI.Button(new Rect(20 * s + (touch.Active ? 110 : 150) * s, 10 * s, 180 * s, 34 * s), "< ALL FIGHTERS", backStyle)) CloseShowroom();
            GUI.backgroundColor = Color.white;

            // Under the fighter: what is playing, or how to see a move.
            var caption = new GUIStyle(GUI.skin.label) { fontSize = (int)(17 * ts), fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerCenter, wordWrap = true };
            string say = DemoPlaying ? $"{demoItem.name.ToUpper()}:  {demoItem.description}"
                : showroomNote ?? "Tap WATCH to see a move before you buy it";
            var capRect = new Rect(16 * s, h - 70 * ts, px - 40 * s, 60 * ts);
            caption.normal.textColor = Color.black;
            GUI.Label(new Rect(capRect.x + 2, capRect.y + 2, capRect.width, capRect.height), say, caption);
            caption.normal.textColor = DemoPlaying ? new Color(1f, 0.85f, 0.3f) : Color.white;
            GUI.Label(capRect, say, caption);

            // The list.
            float y = 10 * s;
            var name = new GUIStyle(GUI.skin.label) { fontSize = (int)(30 * ts), fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Clip };
            name.normal.textColor = new Color(1f, 0.85f, 0.2f);
            GUI.Label(new Rect(px, y, pw, 40 * ts), def.displayName.ToUpper(), name);
            y += 40 * ts;

            var label = new GUIStyle(GUI.skin.label) { fontSize = (int)(15 * ts), wordWrap = true };
            var session = Session;
            if (session == null || !session.Ready)
            {
                GUI.Label(new Rect(px, y, pw, 40 * ts), session?.Status ?? "Connecting...", label);
                return;
            }
            bool locked = !session.Unlocked(def.fighterId);
            // Equipping changes this fighter's loadout, so bring that loadout out first (one save).
            bool waiting = !locked && session.Profile.selectedFighter != def.fighterId;
            if (waiting && !switchingLoadout && !session.Busy && loadoutTried != def.fighterId) ShopSwitch(session, def);

            var points = new GUIStyle(label) { fontStyle = FontStyle.Bold, wordWrap = false };
            points.normal.textColor = new Color(0.85f, 0.85f, 0.85f);
            GUI.Label(new Rect(px, y, pw, 24 * ts), $"{(string.IsNullOrEmpty(def.role) ? "" : def.role + "   ·   ")}You have {session.Profile.fightPoints} points", points);
            y += 28 * ts;

            if (locked)
            {
                var item = UnlockItem(def);
                GUI.enabled = !session.Busy && item != null;
                var r = new Rect(px, y, pw, 54 * ts);
                if (BigButton(r, $"UNLOCK FOR {item?.cost ?? 0} PTS", "Then buy and equip its specials", Gold, Gold, new Color(0.1f, 0.07f, 0f), 24, 14, 0f, ts))
                    _ = session.Buy(item.id);
                GUI.enabled = true;
                y += 54 * ts + 8 * s;
            }

            var specials = session.Catalog.Where(a => a.UsableBy(def.fighterId) && def.abilities.Contains(a.id)).ToList();
            var weapons = session.Catalog.Where(a => a.IsWeapon && a.fighterId == def.fighterId).ToList();
            float headH = 24 * ts, statusH = 26 * ts;
            int rowCount = specials.Count + weapons.Count;
            float rowsH = h - y - statusH - 6 * s - (specials.Count > 0 ? headH : 0f) - (weapons.Count > 0 ? headH : 0f);
            float rowH = Mathf.Clamp(rowsH / Mathf.Max(1, rowCount), 30 * ts, 62 * ts);
            var equipped = ShopEquipped(session, def, waiting);
            bool canTap = !session.Busy && !waiting && !locked;
            var head = new GUIStyle(label) { fontStyle = FontStyle.Bold, wordWrap = false };
            head.normal.textColor = new Color(1f, 0.85f, 0.35f);

            if (specials.Count > 0)
            {
                GUI.Label(new Rect(px, y, pw, headH), "SPECIALS   (bring 2 into a fight)", head);
                y += headH;
            }
            foreach (var a in specials)
            {
                int bars = GorillaFighter.BarsFor(abilityLibrary.Find(a.id));
                string sub = $"{GorillaFighter.TierName(bars)}, {bars} bar{(bars > 1 ? "s" : "")}.  {a.description}";
                ShowroomRow(new Rect(px, y, pw, rowH - 4 * s), def, a, sub, equipped.Contains(a.id), canTap, locked, () => session.ToggleEquip(a.id), ts);
                y += rowH;
            }
            if (weapons.Count > 0)
            {
                GUI.Label(new Rect(px, y, pw, headH), "WEAPONS   (carry one at a time)", head);
                y += headH;
            }
            foreach (var a in weapons)
            {
                ShowroomRow(new Rect(px, y, pw, rowH - 4 * s), def, a, a.description, session.Profile.equippedWeapons.Contains(a.id), canTap, locked, () => session.ToggleWeapon(a.id), ts);
                y += rowH;
            }

            string status = waiting && (switchingLoadout || session.Busy) ? $"Getting {def.displayName}'s specials ready..."
                : session.Status.StartsWith("Signed in (") ? "" : session.Status;
            var small = new GUIStyle(label) { fontSize = (int)(13 * ts), wordWrap = false, clipping = TextClipping.Clip };
            small.normal.textColor = new Color(0.8f, 0.8f, 0.8f);
            GUI.Label(new Rect(px, h - statusH - 4 * s, pw, statusH), status, small);
        }

        /// One thing for sale: its name and what it does, WATCH, and Buy or Equip.
        private void ShowroomRow(Rect r, FighterDef def, CatalogAbility a, string sub, bool equipped, bool canTap, bool locked,
            System.Func<System.Threading.Tasks.Task> toggle, float ts)
        {
            var session = Session;
            bool showing = DemoPlaying && demoItem.id == a.id;
            Fill(r, showing ? new Color(1f, 0.78f, 0.15f, 0.9f) : new Color(0.3f, 0.3f, 0.34f, 0.9f));
            float b = 2f;
            Fill(new Rect(r.x + b, r.y + b, r.width - 2 * b, r.height - 2 * b), equipped ? new Color(0.1f, 0.2f, 0.11f, 0.95f) : new Color(0.1f, 0.1f, 0.12f, 0.95f));

            float watchW = 86 * ts, buyW = 104 * ts, pad = 6 * ts;
            var watchRect = new Rect(r.xMax - watchW - pad, r.y + pad, watchW, r.height - 2 * pad);
            var buyRect = new Rect(watchRect.x - buyW - pad, r.y + pad, buyW, r.height - 2 * pad);
            float textW = buyRect.x - r.x - 2 * pad;

            var title = new GUIStyle(GUI.skin.label) { fontSize = (int)(16 * ts), fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Clip };
            title.normal.textColor = Color.white;
            var desc = new GUIStyle(GUI.skin.label) { fontSize = (int)(12 * ts), wordWrap = false, clipping = TextClipping.Clip, alignment = TextAnchor.UpperLeft };
            desc.normal.textColor = new Color(0.78f, 0.78f, 0.78f);
            float titleH = title.CalcHeight(new GUIContent("Ag"), textW), descH = desc.CalcHeight(new GUIContent("Ag"), textW);
            bool twoLines = r.height - 2 * b >= titleH + descH;
            if (!twoLines) title.alignment = TextAnchor.MiddleLeft;
            float ty = twoLines ? r.y + (r.height - titleH - descH) / 2f : r.y;
            GUI.Label(new Rect(r.x + 2 * pad, ty, textW, twoLines ? titleH : r.height), a.name + (equipped ? "   (equipped)" : ""), title);
            if (twoLines) GUI.Label(new Rect(r.x + 2 * pad, ty + titleH, textW, descH), sub, desc);

            var button = new GUIStyle(GUI.skin.button) { fontSize = (int)(15 * ts), fontStyle = FontStyle.Bold, wordWrap = false };
            // WATCH works even before you can buy, so you can see what you would get.
            GUI.backgroundColor = new Color(0.25f, 0.55f, 0.95f);
            if (GUI.Button(watchRect, showing ? "AGAIN" : "WATCH", button)) StartDemo(def, a);
            GUI.backgroundColor = Color.white;

            bool owned = session.Profile.ownedAbilities.Contains(a.id);
            GUI.enabled = canTap;
            string act = locked ? "Locked" : !owned ? $"Buy {a.cost}" : equipped ? "Take off" : "Equip";
            if (!owned && !locked) GUI.backgroundColor = Gold;
            if (GUI.Button(buyRect, act, button))
            {
                if (!owned) _ = session.Buy(a.id);
                else _ = toggle();
            }
            GUI.backgroundColor = Color.white;
            GUI.enabled = true;
        }
    }
}
