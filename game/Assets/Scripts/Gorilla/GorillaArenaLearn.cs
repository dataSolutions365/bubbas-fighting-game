using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// LEARN MOVES (home screen): tap a fighter to see every move they have, with its button and what it does,
    /// pick who to try it on, and tap a move to watch that fighter do it to the opponent in the ring.
    /// The demo is a real fight driven by the same hook as the editor checks (testDriver), so it skips the
    /// VERSUS screen and READY, the opponent just stands there, health is topped up, and nothing is saved:
    /// StartRound returns before it touches the backend, and no match is opened or reported.
    public partial class GorillaArena
    {
        /// What each move does, by the name the game shows for it. Missing names just show no description.
        /// Fighters added outside this file (or this repository) can add their own lines at runtime.
        /// LIGHTS OUT lines use the key "LIGHTS OUT " + fighterId.
        public static readonly Dictionary<string, string> MoveTips = new Dictionary<string, string>
        {
            // Jacke Nelson
            { "Sky Pound", "Leaps up and pounds the floor. The shockwave knocks them off their feet." },
            { "Rag Doll Slam", "Snatches them by the ankle and slams them down on both sides like a rag doll." },
            { "Street Justice", "Punches them through a wall onto a 1920s street, bats them with a lamp post and drops a car on them." },
            { "Pinball Wizard", "The floor flips and they land in a giant pinball machine, with him as the ball." },
            { "Lava River", "The floor melts: they ride a rock down a lava river while he hits them, then a geyser blasts them home." },
            { "Sunken Throne", "A whirlpool pulls them down to her sunken throne room; tentacles toss them, lightning blasts them home." },
            { "Night Train", "He saws a hole in the floor: they drop onto a speeding freight train and get knocked car to car." },
            { "King of the Jaws", "Snaps them up in his jaws, shakes them, tosses them sky high and stomps them into a crater." },
            { "Canopy Crash", "Roars, then comes crashing down on them from above with everything he has." },
            { "Roar", "A huge roar up close that staggers them." },
            { "Arena Smash", "Smashes them so hard they fly through the wall into another arena." },
            // Speed Zinc
            { "Dizzy Dash", "Races round them so fast they get dizzy and can be hit for free." },
            { "Around the World", "Grabs them and runs them all the way around the world." },
            { "Twister Ride", "Spins up a twister and rides it straight through them." },
            { "Punch Flurry", "A blur of punches too fast to count." },
            { "Speed Kick", "A flying kick so fast it sends them into another arena." },
            // Intaragias
            { "Horn Charge", "Charges horn first. The black widow venom in his horn stuns them." },
            { "Horn Beam", "Fires a beam from his horn across the ring." },
            { "Meteor Stomp", "Stomps so hard a meteor comes down on them." },
            { "Quake Slam", "Slams the floor and the quake knocks them down." },
            { "Tail Whirl", "Spins round and smacks them away with his tail." },
            // Phantom Warrior
            { "Shadow Step", "Vanishes in smoke and comes out behind them with a cut. Hits from behind hurt more." },
            { "Blade Storm", "A storm of sword cuts, one after another." },
            { "Hundred Shadows", "A smoke bomb, a moonlit rooftop, and his shadow crew strikes from every side." },
            { "Shuriken", "Throws a ninja star across the ring." },
            { "Hurricane Kick", "A spinning hurricane of kicks." },
            // Fire King
            { "Fireball", "Throws a fireball across the ring." },
            { "Eruption", "Drives his sword into the floor and a line of lava geysers races at them." },
            { "Volcano Crown", "A rising cut throws them up over erupting lava, then he leaps and brings the blade down." },
            { "Flame Wave", "Sends a wave of fire rolling across the floor at them." },
            { "Fire Tornado", "Spins up a tornado of fire that pulls them in and burns them." },
            { "Magma Lunge", "Lunges in with his lava sword." },
            // Chrome Sea
            { "Tide Dash", "Skims through them low and fast, two hits on the way past." },
            { "Riptide", "A whirlpool of liquid chrome drags them in, batters them, then flings them out." },
            { "Chrome Tsunami", "Traps them in a spinning chrome orb, then a wave carries them into the wall." },
            { "Chrome Whip", "Lashes them from far away with a whip of liquid chrome." },
            { "Mercury Geyser", "A geyser of liquid metal bursts up under them." },
            // Megaton
            { "Spark Plug", "A sparking steel punch that jolts them." },
            { "Rocket Fist", "Fires his forearm on a chain from across the ring." },
            { "Factory Floor", "Off to his factory: the conveyor belt, three stamps of the giant press, an ankle-grab slam, and down through the floor." },
            { "Piston Punch", "A punch that drives in like a steel piston." },
            { "Megaton Drop", "Jumps high and drops his whole weight on them." },
            // Ice Queen
            { "Frost Bolt", "An ice bolt from her hand that freezes them in a block of ice." },
            { "Frost Spear", "A spear of ice forms in her hand and she throws it like a javelin. It freezes them solid." },
            { "Polar Bear", "She blasts them out of the arena all the way to snowy Alaska, where a nine-foot polar bear is waiting. It punches a hole in the ice, pulls out a giant frozen trout, slaps them left, right, left, and swats them all the way back like a home run. Her SUPER!: it can't be blocked." },
            { "Chandelier Drop", "She points up and a chandelier of icicles drops from high above onto them. A frost mark shows where it will land: step away or block." },
            { "Winter's Throne", "The arena freezes, her throne rises and she sits on it, they're chained in ice, and a chandelier of icicles falls on them." },
            { "Frost Palms", "Left palm, right palm, then a two-handed blast of frost that blows them back." },
            { "Ice Dagger", "A dagger of ice forms in her hand for one heavy stab." },
            { "Scepter Strikes", "An ice scepter forms in her hand: a swing, a backhand, then a smash that cracks the ice." },
            { "Frozen Floor", "A slick of ice shoots along the floor and their feet go out from under them." },
            { "Icicle Drop", "She points up and a huge icicle falls on them, from up to 4 m away." },
            { "Glide Strike", "She skates in on a sheet of ice and drives both palms into them." },
            { "Frostbite Throw", "Frost climbs up their arm, then she spins them and flings them across the ice." },
            { "Rising Palm", "Two palms, then a rising palm strike that lifts them off their feet." },
            { "Glacier Spikes", "Ice spikes burst out of the floor in a line toward them." },
            { "Absolute Zero", "Frozen in the air, spiked from below, then shattered." },
            { "Frost Nova", "A blast of frost all around her, for anyone too close." },
            { "Blizzard", "Calls up a blizzard that chills and slows them." },
            // Metal Zinc
            { "Saw Dash", "Rips straight through them, saws first." },
            { "Buzz Saw", "Throws a spinning saw blade." },
            { "Saw Storm", "A whirling combo of saw blades." },
            { "Saw Frenzy", "His saw hands spin up and shred at close range." },
            { "Frisbee Saws", "Throws his saw blades like frisbees." },
            // Sir Aurelius
            { "Javelin Throw", "Hurls a javelin across the ring." },
            { "Golden Lance", "Charges in with a golden lance thrust." },
            { "Royal Joust", "His armoured war horse gallops through them, then he cuts them down." },
            { "Knight's Riposte", "Goes on guard. If they swing at him, he blocks and strikes back." },
            { "Javelin Rain", "Javelins rain down from the sky." },
            // Shop specials anyone may bring
            { "Thick Hide", "Takes less damage for a few seconds." },
            { "Frenzy", "Moves and attacks faster for a few seconds." },
            { "Chest Beat", "Beats his chest: hits harder for a few seconds." },
            { "Charge", "Charges in with a big hit." },
            { "Pounce", "Leaps in with a big hit." },
            { "Maul", "A brutal close-up attack." },
            { "Whirlwind", "Spins with his sword like a whirlwind." },
            { "Sky Cutter", "Leaps up and cuts down from the sky." },
            { "Spiky Ball", "Curls into a spiky ball and rolls through them." },
            { "Quill Burst", "Fires his quills out all around him." },
            { "Gatling Arms", "Sprays bullets from his arms." },
            { "Magnet Pull", "Pulls them in with a magnet." },
            { "Rocket Stomp", "Rockets up and stomps down on them." },
            // LIGHTS OUT finishers
            { "LIGHTS OUT gorilla", "Pulls a tommy gun from inside his suit jacket and lets rip." },
            { "LIGHTS OUT hedgehog", "An F5 tornado lifts them up with flying junk and throws them away." },
            { "LIGHTS OUT dino", "He roars for his dad: a gigantic T. rex rises up behind the ring." },
            { "LIGHTS OUT warrior", "The lights go out, a cold light catches them in the dark, and his blade slashes." },
            { "LIGHTS OUT fireking", "He turns into a dragon." },
            { "LIGHTS OUT chromesea", "She lifts them into the air with her mind and a towering wave of chrome rises." },
            { "LIGHTS OUT megaton", "Critical Mass: his steel arms power up until they blow." },
            { "LIGHTS OUT icequeen", "A movie scene: she glides back, a snowstorm swirls round them until they're an ice statue, and from far off she closes her hand: it shatters." },
            { "LIGHTS OUT metalzinc", "He grows into a giant." },
            { "LIGHTS OUT siraurelius", "A royal decree." },
        };

        private delegate void Press(ref GorillaCommand c);

        /// One line on the LEARN MOVES list.
        private class LearnMove
        {
            public string key, phoneKey, name, tip;
            public float gap = 1.2f;                // how far apart to start (metres at their size)
            public (float at, Press press)[] presses = new (float, Press)[0];
            public bool fullMeter;                  // fills the meter first (the specials)
            public float foeSwingAt = -1f;          // the opponent swings this long after the move starts (Knight's Riposte)
            public bool watch = true;               // false: listed only
            public bool finisher;                   // LIGHTS OUT: knock them out with a punch, then the finisher plays
        }

        private bool learnOpen;
        private int learnPick, learnFoe = -1;
        private Vector2 learnScroll;
        private float learnDrag;
        private bool demoing, demoNext;
        private LearnMove demoMove;
        private int demoStep, demoPress;
        private float demoAt, demoPressAt = -99f, demoFinishAt = -99f;
        private int demoSavedPlayer, demoSavedRival;
        private ArenaKind demoSavedArena;

        private void OpenLearn()
        {
            LeaveHomeScene();
            learnPick = Mathf.Clamp(playerPick, 0, roster.Length - 1);
            if (learnFoe < 0 || learnFoe >= roster.Length || learnFoe == learnPick) learnFoe = (learnPick + 1) % roster.Length;
            learnScroll = Vector2.zero;
            onHome = false;
            shopOpen = false;
            trophyCaseOpen = false;
            cardsOpen = false;
            learnOpen = true;
        }

        private static float MoveGap(string name) => name switch
        {
            "Frost Nova" => 1.8f, "Knight's Riposte" => 1.6f, "Spark Plug" => 1.5f, "Saw Frenzy" => 1.6f, "Roar" => 1.8f, "Quill Burst" => 1.8f,
            "Fireball" => 4.5f, "Flame Wave" => 4.5f, "Chrome Whip" => 4.5f, "Rocket Fist" => 5f, "Horn Beam" => 4.5f,
            "Shuriken" => 4.5f, "Javelin Throw" => 4.5f, "Buzz Saw" => 4.5f, "Frost Bolt" => 4.5f, "Frost Spear" => 4.5f, "Icicle Drop" => 3f, "Frisbee Saws" => 4.5f,
            _ => 3f,
        };

        private static string TipFor(string name) => name != null && MoveTips.TryGetValue(name, out var t) ? t : "";

        /// Every move the fighter has, in the order a player learns them.
        private List<LearnMove> LearnMoves(FighterDef def)
        {
            var list = new List<LearnMove>();
            LearnMove Basic(string key, string phone, string name, string tip, params (float, Press)[] presses)
            {
                var m = new LearnMove { key = key, phoneKey = phone, name = name, tip = tip, presses = presses };
                list.Add(m);
                return m;
            }
            Basic("J J J", "PUNCH x3", "Punch combo", "Keep tapping: jab, cross, hook.",
                (0f, (ref GorillaCommand c) => c.swing = true), (0.35f, (ref GorillaCommand c) => c.swing = true), (0.7f, (ref GorillaCommand c) => c.swing = true));
            Basic("K K", "KICK x2", "Kick combo", "Tap again for a second kick.",
                (0f, (ref GorillaCommand c) => c.kick = true), (0.45f, (ref GorillaCommand c) => c.kick = true));
            Basic("U", "POWER", "Power punch", "A big punch. After two punches it's an uppercut.",
                (0f, (ref GorillaCommand c) => c.heavy = true));
            Basic("J J U", "PUNCH PUNCH POWER", "Uppercut", "Two punches, then power for an uppercut.",
                (0f, (ref GorillaCommand c) => c.swing = true), (0.35f, (ref GorillaCommand c) => c.swing = true), (0.75f, (ref GorillaCommand c) => c.heavy = true));
            Basic("F + K, F + K", "", "Low kick and sweep", "Low kick, then again for a sweep that knocks them down.",
                (0f, (ref GorillaCommand c) => { c.low = true; c.kick = true; }), (0.5f, (ref GorillaCommand c) => { c.low = true; c.kick = true; }));
            Basic("O, then O", "GRAB, THROW", "Grab and throw", "A grab goes straight through a block. Press again to throw them.",
                (0f, (ref GorillaCommand c) => c.grab = true), (0.8f, (ref GorillaCommand c) => c.grab = true));
            Basic("L", "", "Charge punch", "Charges in and punches.", (0f, (ref GorillaCommand c) => c.lunge = true)).gap = 3f;
            Basic("I", "", "Flip kick", "A flipping kick.", (0f, (ref GorillaCommand c) => c.flipKick = true));
            if (def.hasHammer || def.hasSword || !string.IsNullOrEmpty(def.swordProp))
                Basic("H", "HAMMER", def.hasHammer ? "Hammer swing" : "Sword swing", "Swing your weapon.", (0f, (ref GorillaCommand c) => c.hammer = true));

            void Special(string key, string name, string cost, float gap, Press press)
            {
                if (string.IsNullOrEmpty(name)) return;
                var m = new LearnMove { key = key, phoneKey = name.ToUpper(), name = name, tip = (TipFor(name) + " " + cost).Trim(), gap = gap, fullMeter = true, presses = new[] { (0f, press) } };
                if (name == "Knight's Riposte") m.foeSwingAt = 0.3f;
                list.Add(m);
            }
            if (def.fighterId == "icequeen") QueenBasics(list);
            string N(GorillaFighter.Signature sig) => GorillaFighter.SignatureName(sig);
            if (def.signature != GorillaFighter.Signature.None) Special("Q", N(def.signature), "(1 bar)", MoveGap(N(def.signature)), (ref GorillaCommand c) => c.signature = true);
            if (def.ultimate != GorillaFighter.Signature.None) Special("G", N(def.ultimate), "(2 bars)", MoveGap(N(def.ultimate)), (ref GorillaCommand c) => c.ultimate = true);
            var abilities = def.abilities.Take(2).Select(id => abilityLibrary != null ? abilityLibrary.Find(id) : null).ToArray();
            for (int i = 0; i < abilities.Length; i++)
            {
                if (abilities[i] == null) continue;
                int slot = i, bars = GorillaFighter.BarsFor(abilities[i]);
                Special((i + 1).ToString(), abilities[i].displayName, $"({bars} bar{(bars > 1 ? "s" : "")})", MoveGap(abilities[i].displayName), (ref GorillaCommand c) => c.special = slot);
            }
            if (def.superMove != GorillaFighter.Signature.None)
            {
                string sup = N(def.superMove);
                Special("V", sup, "(full meter). SUPER! can't be blocked.", 3f, (ref GorillaCommand c) => c.super = true);
                list[list.Count - 1].phoneKey = "SUPER!";
            }
            list.Add(new LearnMove
            {
                key = "LIGHTS OUT", phoneKey = "LIGHTS OUT", name = "LIGHTS OUT", finisher = true, gap = 1.1f,
                tip = (TipFor("LIGHTS OUT " + def.fighterId) + " Win the last round: they stand there dazed. Press J (or tap PUNCH) fast.").Trim(),
            });
            return list;
        }

        /// The Ice Queen's basic moves have their own names (and three scepter strikes, not two kicks).
        private static void QueenBasics(List<LearnMove> list)
        {
            foreach (var m in list)
            {
                string name = m.name switch
                {
                    "Punch combo" => "Frost Palms", "Kick combo" => "Scepter Strikes", "Power punch" => "Ice Dagger", "Uppercut" => "Rising Palm",
                    "Low kick and sweep" => "Frozen Floor", "Grab and throw" => "Frostbite Throw", "Charge punch" => "Glide Strike", "Flip kick" => "Icicle Drop",
                    _ => m.name,
                };
                if (name == m.name) continue;
                m.name = name;
                m.tip = TipFor(name);
                if (name == "Scepter Strikes")
                {
                    m.key = "K K K"; m.phoneKey = "KICK x3";
                    m.presses = new (float, Press)[] { (0f, (ref GorillaCommand c) => c.kick = true), (0.45f, (ref GorillaCommand c) => c.kick = true), (0.9f, (ref GorillaCommand c) => c.kick = true) };
                }
                if (name == "Icicle Drop") m.gap = 3f;
            }
        }

        // ----- The screen -----

        private void LearnScreen(float s)
        {
            float w = Screen.width, h = Screen.height;
            bool phone = touch.Active;
            Fill(new Rect(0, 0, w, h), new Color(0.04f, 0.035f, 0.05f, 0.96f));
            var title = new GUIStyle(GUI.skin.label) { fontSize = (int)(36 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            title.normal.textColor = Gold;
            GUI.Label(new Rect(0, 8 * s, w, 50 * s), "LEARN THE MOVES", title);
            HomeButton(s);
            if (portraits == null) MakePortraits();
            int n = roster.Length;
            if (n == 0) return;
            learnPick = Mathf.Clamp(learnPick, 0, n - 1);
            learnFoe = Mathf.Clamp(learnFoe, 0, n - 1);

            // Left: every fighter's picture. Tap one to see their moves.
            float top = PhoneMenus ? Mathf.Max(64 * s, 54 * PhoneUnit(s)) : 64 * s, leftW = Mathf.Min(w * 0.42f, 520 * s), pad = 16 * s;
            int cols = n <= 6 ? 3 : 4, rows = Mathf.CeilToInt(n / (float)cols);
            float gap = 8 * s, oppH = 96 * s;
            float tile = Mathf.Min((leftW - gap * (cols - 1)) / cols, (h - top - oppH - pad * 2 - gap * (rows - 1)) / rows / 1.2f);
            float gridW = tile * cols + gap * (cols - 1), gx = pad + (leftW - gridW) / 2f;
            var name = new GUIStyle(GUI.skin.label) { fontSize = (int)Mathf.Max(9, 13 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Clip };
            for (int i = 0; i < n; i++)
            {
                var r = new Rect(gx + (i % cols) * (tile + gap), top + (i / cols) * (tile * 1.2f + gap), tile, tile * 1.2f);
                bool picked = i == learnPick;
                Fill(new Rect(r.x - 2 * s, r.y - 2 * s, r.width + 4 * s, r.height + 4 * s), picked ? Gold : new Color(0.35f, 0.27f, 0.18f));
                Fill(r, new Color(0.09f, 0.08f, 0.1f));
                var pic = new Rect(r.x, r.y, r.width, r.height - 22 * s);
                if (portraits != null && i < portraits.Length && portraits[i] != null) GUI.DrawTexture(pic, portraits[i], ScaleMode.ScaleAndCrop);
                string label0 = roster[i].displayName.ToUpper();
                var fit = new GUIStyle(name);
                float nw = fit.CalcSize(new GUIContent(label0)).x;
                if (nw > r.width - 6 * s) fit.fontSize = Mathf.Max(7, (int)(fit.fontSize * (r.width - 6 * s) / nw));
                GUI.Label(new Rect(r.x, r.yMax - 22 * s, r.width, 22 * s), label0, fit);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none) && learnPick != i)
                {
                    learnPick = i;
                    learnScroll = Vector2.zero;
                    if (learnFoe == i) learnFoe = (i + 1) % n;
                }
            }

            // Under the pictures: who to try the moves on.
            float oy = top + rows * (tile * 1.2f + gap) + 4 * s;
            var label = new GUIStyle(GUI.skin.label) { fontSize = (int)(15 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            label.normal.textColor = new Color(0.8f, 0.8f, 0.8f);
            GUI.Label(new Rect(pad, oy, leftW, 24 * s), "TRY IT ON", label);
            var arrow = new GUIStyle(GUI.skin.button) { fontSize = (int)(24 * s), fontStyle = FontStyle.Bold };
            float ab = 56 * s, ay = oy + 26 * s;
            if (GUI.Button(new Rect(pad, ay, ab, 56 * s), "<", arrow)) learnFoe = (learnFoe + n - 1) % n;
            if (GUI.Button(new Rect(pad + leftW - ab, ay, ab, 56 * s), ">", arrow)) learnFoe = (learnFoe + 1) % n;
            var foeName = new GUIStyle(GUI.skin.label) { fontSize = (int)(22 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Clip };
            foeName.normal.textColor = CardRed;
            GUI.Label(new Rect(pad + ab, ay, leftW - 2 * ab, 56 * s), roster[learnFoe].displayName.ToUpper(), foeName);

            // Right: the picked fighter's moves. Tap one to watch it.
            var def = roster[learnPick];
            float px = pad + leftW + 20 * s, pw = w - px - pad;
            var head = new GUIStyle(title) { fontSize = (int)(26 * s), alignment = TextAnchor.MiddleLeft };
            GUI.Label(new Rect(px, top - 6 * s, pw, 36 * s), $"{def.displayName.ToUpper()}'S MOVES", head);
            var hint = new GUIStyle(GUI.skin.label) { fontSize = (int)(14 * s), wordWrap = true };
            hint.normal.textColor = new Color(0.75f, 0.75f, 0.75f);
            GUI.Label(new Rect(px, top + 28 * s, pw, 22 * s), phone ? "Tap a move to watch it." : "Click a move to watch it.", hint);

            var moves = LearnMoves(def);
            float rowH = 72 * s, listTop = top + 54 * s;
            var view = new Rect(px, listTop, pw, h - listTop - pad);
            var content = new Rect(0, 0, view.width - 18 * s, rowH * moves.Count);

            // Drag to scroll (fingers can't use the scroll bar well). A drag isn't a tap.
            var e = Event.current;
            if (e.type == EventType.MouseDown && view.Contains(e.mousePosition)) learnDrag = 0f;
            if (e.type == EventType.MouseDrag && view.Contains(e.mousePosition))
            {
                learnScroll.y = Mathf.Clamp(learnScroll.y - e.delta.y, 0f, Mathf.Max(0f, content.height - view.height));
                learnDrag += Mathf.Abs(e.delta.y);
            }

            var keyStyle = new GUIStyle(GUI.skin.label) { fontSize = (int)(15 * s), fontStyle = FontStyle.Bold, wordWrap = true, alignment = TextAnchor.MiddleLeft };
            keyStyle.normal.textColor = Gold;
            var moveName = new GUIStyle(GUI.skin.label) { fontSize = (int)(16 * s), fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Clip };
            var tipStyle = new GUIStyle(GUI.skin.label) { fontSize = (int)(12.5f * s), wordWrap = true, clipping = TextClipping.Clip };
            tipStyle.normal.textColor = new Color(0.82f, 0.82f, 0.82f);
            var play = new GUIStyle(GUI.skin.label) { fontSize = (int)(14 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight, wordWrap = false, clipping = TextClipping.Overflow };
            play.normal.textColor = Gold;
            float keyW = Mathf.Min(150 * s, pw * 0.28f);
            learnScroll = GUI.BeginScrollView(view, learnScroll, content, false, content.height > view.height);
            for (int i = 0; i < moves.Count; i++)
            {
                var m = moves[i];
                var r = new Rect(0, i * rowH, content.width, rowH - 4 * s);
                Fill(r, i % 2 == 0 ? new Color(1f, 1f, 1f, 0.06f) : new Color(1f, 1f, 1f, 0.03f));
                string key = phone && !string.IsNullOrEmpty(m.phoneKey) ? m.phoneKey : m.key;
                GUI.Label(new Rect(r.x + 8 * s, r.y, keyW - 8 * s, r.height), key, keyStyle);
                float tx = r.x + keyW + 6 * s, tw = r.width - keyW - 6 * s - 80 * s;
                GUI.Label(new Rect(tx, r.y + 3 * s, tw, 22 * s), m.name, moveName);
                GUI.Label(new Rect(tx, r.y + 23 * s, tw, r.height - 24 * s), m.tip, tipStyle);
                GUI.Label(new Rect(r.xMax - 80 * s, r.y, 72 * s, r.height), m.watch ? "WATCH" : "", play);
                if (m.watch && GUI.Button(r, GUIContent.none, GUIStyle.none) && learnDrag < 12f * s) StartDemo(m);
            }
            GUI.EndScrollView();
        }

        // ----- Watching a move -----

        /// Starts a fight that plays the move on the picked opponent.
        private void StartDemo(LearnMove m)
        {
            demoSavedPlayer = playerPick;
            demoSavedRival = rivalPick;
            demoSavedArena = arenaPick;
            playerPick = learnPick;
            rivalPick = learnFoe;
            ladderMode = false;
            tagMode = false;
            if (arenaPick == ArenaKind.Cliff) arenaPick = ArenaKind.BoxingRing; // nobody falls off while learning
#if UNITY_EDITOR
            // A film recording can pick its set (BUBBA_LEARN_ARENA=FrozenPalace).
            string set = System.Environment.GetEnvironmentVariable("BUBBA_LEARN_ARENA");
            if (!string.IsNullOrEmpty(set) && System.Enum.TryParse<ArenaKind>(set, out var setKind)) arenaPick = setKind;
#endif
            demoMove = m;
            demoStep = 0;
            demoPress = 0;
            demoPressAt = -99f;
            demoFinishAt = -99f;
            demoAt = GorillaClock.time;
            testRivalDriver = DemoFoe;
            testDriver = DemoDrive;
            demoNext = true;
            StartFight();
        }

        /// Called first thing in StartFight: a demo starts, or a fight that isn't one leaves demo mode.
        private void DemoBeforeFight()
        {
            if (demoNext) { demoNext = false; demoing = true; return; }
            if (demoing) StopDemo();
        }

        /// Leaves demo mode (the editor checks set testDriver themselves, so it is cleared only for a demo).
        private void StopDemo()
        {
            if (!demoing) return;
            demoing = false;
            demoMove = null;
            testDriver = null;
            testRivalDriver = null;
            playerPick = demoSavedPlayer;
            rivalPick = demoSavedRival;
            arenaPick = demoSavedArena;
        }

        /// Back to the moves list.
        private void EndDemo()
        {
            var now = arenaPick; // a Speed Kick or Arena Smash may have sent them to another arena
            StopDemo();
            ResetRounds();
            EndSlowMotion();
            selecting = true;
            onHome = false;
            learnOpen = true;
            if (arenaPick != now) GoToArena(arenaPick);
        }

        private void ReplayDemo()
        {
            var m = demoMove;
            if (m == null) return;
            int sp = demoSavedPlayer, sr = demoSavedRival;
            var sa = demoSavedArena;
            demoing = false; // StartDemo saves the picks again: keep the ones from before the first demo
            testDriver = testRivalDriver = null;
            arenaPick = homeArena; // the arena the move started in, even if it sent them to another one
            StartDemo(m);
            demoSavedPlayer = sp; demoSavedRival = sr; demoSavedArena = sa;
        }

        /// Keys while a move plays: Enter or Space again, Esc or Backspace back. True when the demo was left.
        private bool DemoKeys()
        {
            if (!demoing) return false;
            // Nobody gets knocked out while learning.
            if (player != null && !player.IsKO) player.DemoRefill(-1f);
            if (rival != null && !rival.IsKO && !(demoMove != null && demoMove.finisher)) rival.DemoRefill(-1f);
            if (DemoFinisherPlaying) return false; // wait for the finisher to end before BACK or REPLAY
            if (Key(KeyCode.Escape, true) || Key(KeyCode.Backspace, true)) { EndDemo(); return true; }
            if (Key(KeyCode.Return, true) || Key(KeyCode.Space, true)) ReplayDemo();
            return false;
        }

        /// LIGHTS OUT is on screen (BACK and REPLAY wait for it, but never longer than 30 s).
        /// (LIGHTS OUT's film bars go when the finisher is over; the slowMo handle stays set after its coroutine ends.)
        private bool DemoFinisherPlaying => demoMove != null && demoMove.finisher && demoStep == 2 && finishState == 2
                                            && (lightsOutAt >= 0f || GorillaClock.time - demoFinishAt < 1.5f) && GorillaClock.time - demoAt < 30f;

        private GorillaCommand DemoDrive(GorillaFighter f)
        {
            var c = GorillaCommand.None;
            var m = demoMove;
            if (m == null || f.opponent == null) return c;
            float t = GorillaClock.time - demoAt;
            Vector3 to = f.opponent.transform.position - f.transform.position;
            to.y = 0f;
            to = to.sqrMagnitude > 0.0001f ? to.normalized : Vector3.right;
            switch (demoStep)
            {
                case 0:
                    f.DemoRefill(m.fullMeter ? GorillaFighter.MaxBars : 0f);
                    f.opponent.DemoRefill(0f);
                    demoStep = 1;
                    demoAt = GorillaClock.time;
                    return c;
                case 1:
                {
                    // Walk to the right distance for this move, then let the stance settle.
                    float gap = f.Distance / Mathf.Max(0.01f, f.scale);
                    if (t < 4f && gap > m.gap + 0.35f) { c.worldMove = to; return c; }
                    if (t < 4f && gap < m.gap - 0.35f) { c.worldMove = -to; return c; }
                    if (t < 0.6f || f.Busy || f.opponent.IsDown) return c;
                    if (m.fullMeter) f.DemoRefill(GorillaFighter.MaxBars);
                    if (m.finisher) f.opponent.DemoRefill(-1f, 1f); // one punch knocks them out (and leaves them dazed)
                    demoStep = 2;
                    demoPress = 0;
                    demoAt = GorillaClock.time;
                    return c;
                }
                case 2 when m.finisher:
                    // Punch until they're dazed (LIGHTS OUT!), punch once more for the finisher, then wait for it to end.
                    if (finishState == 0 && t < 5f && !f.Busy && GorillaClock.time - demoPressAt > 0.6f) { c.swing = true; demoPressAt = GorillaClock.time; }
                    else if (finishState == 1 && GorillaClock.time - demoPressAt > 0.5f) { c.swing = true; demoPressAt = GorillaClock.time; demoFinishAt = GorillaClock.time; }
                    if ((finishState == 2 && lightsOutAt < 0f && GorillaClock.time - demoFinishAt > 1.5f) || (finishState == 0 && f.opponent.IsKO && t > 3f) || t > 30f)
                    {
                        demoStep = 3;
                        demoAt = GorillaClock.time;
                    }
                    return c;
                case 2:
                    while (demoPress < m.presses.Length && t >= m.presses[demoPress].at)
                    {
                        m.presses[demoPress].press(ref c);
                        demoPress++;
                    }
                    float last = m.presses.Length > 0 ? m.presses[m.presses.Length - 1].at : 0f;
                    if ((demoPress >= m.presses.Length && t > last + 0.6f && !f.Busy && !f.InSpecial && !f.InSuper) || t > 15f)
                    {
                        demoStep = 3;
                        demoAt = GorillaClock.time;
                    }
                    return c;
                default:
                    return c;
            }
        }

        /// The opponent stands there, except to swing into a Knight's Riposte.
        private GorillaCommand DemoFoe(GorillaFighter f)
        {
            var c = GorillaCommand.None;
            if (demoMove != null && demoMove.foeSwingAt >= 0f && demoStep == 2)
            {
                float t = GorillaClock.time - demoAt;
                if (t > demoMove.foeSwingAt && t < demoMove.foeSwingAt + 0.15f) c.swing = true;
            }
            return c;
        }

        /// While a move plays: what it is, and REPLAY / BACK.
        private void DemoGui(float s)
        {
            float w = Screen.width, h = Screen.height;
            var m = demoMove;
            if (m == null || player == null || rival == null) return;
            bool phone = touch.Active;
            float pw = Mathf.Min(760 * s, w - 20 * s);
            var panel = new Rect((w - pw) / 2f, 12 * s, pw, 92 * s);
            Fill(panel, new Color(0f, 0f, 0f, 0.6f));
            var who = new GUIStyle(GUI.skin.label) { fontSize = (int)(15 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            who.normal.textColor = new Color(0.85f, 0.85f, 0.85f);
            GUI.Label(new Rect(panel.x, panel.y + 4 * s, pw, 20 * s), $"{player.displayName.ToUpper()}  vs  {rival.displayName.ToUpper()}", who);
            var big = new GUIStyle(GUI.skin.label) { fontSize = (int)(26 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
            big.normal.textColor = Gold;
            string key = phone && !string.IsNullOrEmpty(m.phoneKey) ? m.phoneKey : m.key;
            GUI.Label(new Rect(panel.x, panel.y + 24 * s, pw, 34 * s), $"{m.name.ToUpper()}   [{key}]", big);
            var tip = new GUIStyle(GUI.skin.label) { fontSize = (int)(14 * s), alignment = TextAnchor.MiddleCenter, wordWrap = true };
            GUI.Label(new Rect(panel.x + 10 * s, panel.y + 58 * s, pw - 20 * s, 32 * s), m.tip, tip);

            if (DemoFinisherPlaying) return; // the finisher has the screen; BACK and REPLAY come back after it
            var button = new GUIStyle(GUI.skin.button) { fontSize = (int)(20 * s), fontStyle = FontStyle.Bold };
            float bw = Mathf.Min(220 * s, (w - 60 * s) / 2f), bh = 58 * s, by = h - bh - 18 * s;
            if (GUI.Button(new Rect(w / 2f - bw - 10 * s, by, bw, bh), phone ? "BACK" : "BACK (Esc)", button)) { EndDemo(); return; }
            GUI.backgroundColor = Gold;
            if (GUI.Button(new Rect(w / 2f + 10 * s, by, bw, bh), phone ? "REPLAY" : "REPLAY (Enter)", button)) ReplayDemo();
            GUI.backgroundColor = Color.white;
        }
    }

    public partial class GorillaFighter
    {
        /// LEARN MOVES only: full health (or the health given), and the meter set in bars (negative keeps it as it is).
        public void DemoRefill(float bars, float health = -1f)
        {
            Health = health > 0f ? health : moves.maxHealth;
            if (bars >= 0f) Special = Mathf.Clamp(bars, 0f, MaxBars) * (moves.specialMax / MaxBars);
        }
    }
}
