using UnityEngine;

namespace Bubba.Gorilla
{
    /// Hit sounds, fighters' voices, whooshes and a puff of dust or sweat when hits land. Recorded
    /// sounds come from Resources/Sfx; the smack made in code below is the fallback if a file is missing.
    public class GorillaImpact : MonoBehaviour
    {
        private AudioSource source;
        private AudioClip smack, crack, clack, whoosh;
        private ParticleSystem puff;
        private ParticleSystem sparks;

        /// The one in the arena (for the finishers, which have no arena to ask).
        public static GorillaImpact Current;

        private void Awake()
        {
            Current = this;
            source = gameObject.AddComponent<AudioSource>();
            source.spatialBlend = 0f;

            var go = new GameObject("Impact puff");
            go.transform.SetParent(transform, false);
            puff = go.AddComponent<ParticleSystem>();
            puff.Stop();
            var main = puff.main;
            main.playOnAwake = false; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.045f);
            main.startColor = new Color(0.95f, 0.95f, 0.9f, 0.45f);
            main.gravityModifier = 1.2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = puff.emission; em.enabled = false;
            var shape = puff.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.08f;
            var shader = Shader.Find("Sprites/Default");
            if (shader != null) go.GetComponent<ParticleSystemRenderer>().material = new Material(shader) { mainTexture = GorillaStage.Soft() };

            // The slap of skin and the crack of a big hit are layered on top of the thud.
            smack = Smack("smack", 0.09f, 2600f, 70f);
            crack = Smack("crack", 0.16f, 5200f, 38f);
            clack = Clack();
            whoosh = Whoosh();
            sparks = MakeSparks(transform);
            LoadRecorded();
        }

        /// Bright streaks that fly out of the spot where a hit lands. They stretch along the way
        /// they fly, so they read as sparks and not as dots.
        private static ParticleSystem MakeSparks(Transform parent)
        {
            var go = new GameObject("Hit sparks");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop();
            var main = ps.main;
            main.playOnAwake = false; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            main.startSpeed = 0f;
            main.startSize = 0.05f;
            main.gravityModifier = 0.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600;
            // Sparks keep flying through the hit freeze.
            main.useUnscaledTime = true;
            var em = ps.emission; em.enabled = false;
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.035f;
            r.lengthScale = 2f;
            var shader = Shader.Find("Legacy Shaders/Particles/Additive");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader != null) r.material = new Material(shader) { mainTexture = GorillaStage.Soft() };
            return ps;
        }

        /// A hit landing at `at`, pushing along dir (flat): a burst of sparks thrown out mostly
        /// the way the hit goes, and a quick flash. Blocks spark blue-white and smaller.
        public void Sparks(Vector3 at, Vector3 dir, float damage, bool blocked)
        {
            dir.y = 0f;
            dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.right;
            var cam = Camera.main;
            // Pull it toward the camera a little so the body doesn't hide it.
            if (cam != null) at += (cam.transform.position - at).normalized * 0.35f;
            float k = blocked ? 0.45f : Mathf.Clamp(damage / 12f, 0.35f, 1.4f);
            int n = Mathf.RoundToInt((blocked ? 14 : 18) + 26 * k);
            Color hot = blocked ? new Color(0.65f, 0.85f, 1f) : new Color(1f, 0.85f, 0.45f);
            for (int i = 0; i < n; i++)
            {
                // A cone around the hit direction, with some flying every which way.
                Vector3 v = Vector3.Slerp(dir, Random.onUnitSphere, Random.value < 0.75f ? Random.Range(0.25f, 0.7f) : 1f).normalized;
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = at + Random.insideUnitSphere * 0.04f,
                    velocity = v * Random.Range(4f, 10f) * Mathf.Lerp(0.8f, 1.25f, k),
                    startSize = Random.Range(0.06f, 0.12f) * Mathf.Lerp(0.8f, 1.3f, k),
                    startLifetime = Random.Range(0.15f, 0.32f) * Mathf.Lerp(0.8f, 1.3f, k),
                    startColor = Color.Lerp(hot, Color.white, Random.value * 0.6f),
                }, 1);
            }
            // A few bigger, slower embers for heavy hits.
            if (!blocked && damage >= 9f)
            {
                for (int i = 0; i < 8; i++)
                {
                    sparks.Emit(new ParticleSystem.EmitParams
                    {
                        position = at,
                        velocity = (dir + Random.insideUnitSphere * 0.8f).normalized * Random.Range(1.5f, 3.5f),
                        startSize = Random.Range(0.12f, 0.2f),
                        startLifetime = Random.Range(0.25f, 0.45f),
                        startColor = new Color(1f, 0.6f, 0.25f, 0.9f),
                    }, 1);
                }
            }
            // A tight, bright core where it lands (sparks, not a flash ball, so nothing grey hangs in the air).
            for (int i = 0; i < 6; i++)
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = at,
                    velocity = Random.insideUnitSphere * 0.6f,
                    startSize = Random.Range(0.18f, 0.28f) * Mathf.Lerp(0.7f, 1.2f, Mathf.Min(1f, k)),
                    startLifetime = Random.Range(0.06f, 0.1f),
                    startColor = Color.Lerp(hot, Color.white, 0.7f),
                }, 1);
        }

        // Recorded sounds (Resources/Sfx, see CREDITS.md there). Each kind has a few takes, picked at
        // random and played at a slightly different pitch and level, so repeats never sound the same.
        // Smacks cut from the dullest punch recordings, low-passed with short tails, so a fist on a body
        // never rings like metal (the old punch_plain, punch_03 and punch_impact_hit did).
        // Preston's punch and kick hits, made crisp (tools/audio/crisp_hits.py: the bass thump filtered out,
        // the slap lifted, a short crack on the front), since the plain cuts sounded like thuds to him.
        private static readonly string[] JabNames = { "Preston/crisp_hit_00", "Preston/crisp_hit_01", "Preston/crisp_hit_02", "Preston/crisp_hit_03", "Preston/crisp_hit_04", "Preston/crisp_hit_05", "Preston/crisp_hit_06", "Preston/crisp_hit_07" };
        private static readonly string[] PunchNames = { "Preston/crisp_heavy_00", "Preston/crisp_heavy_01", "Preston/crisp_hit_03", "Preston/crisp_hit_07" };
        private AudioClip[] blocks, bonks, bodies, jabs, punches, swishes, bigSwishes, slashes, clangs, slams, booms, falls, charges, zaps;
        private AudioSource[] pool;
        private int poolNext;

        private static AudioClip[] Load(params string[] names)
        {
            var list = new System.Collections.Generic.List<AudioClip>();
            foreach (var n in names) { var c = Resources.Load<AudioClip>("Sfx/" + n); if (c != null) list.Add(c); }
            Ready(list);
            return list.ToArray();
        }

        /// Loads the sound data now, while nothing is happening, so the first hit doesn't wait for it.
        /// (On the web a clip that isn't loaded yet plays late, or not at all, the first time.)
        private static void Ready(System.Collections.Generic.IEnumerable<AudioClip> clips)
        {
            foreach (var c in clips) if (c != null && c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData();
        }

        private void LoadRecorded()
        {
            jabs = Load(JabNames);
            punches = Load(PunchNames);
            swishes = Load("whoosh_simple", "whoosh_effect");
            bigSwishes = Load("whoosh_big"); // the rush of whoosh_epic without its slow build-up, so it peaks on the hit (tools/audio/tight_whoosh.py)
            slashes = Load("Preston/sword_slash_combined"); // Preston's two sword sounds layered
            clangs = Load("sword_clashhit", "clang_metal", "clang_metallic", "sword_clash");
            slams = Load("Preston/ground_impact", "slam_ground", "impact_hard_heavy");
            booms = Load("boom_cinematic05");
            falls = Load("Preston/body_fall", "bodyfall_fast");
            charges = Load("charge_energy4", "charge_scifi");
            bodies = Load("body_thump_00", "body_thump_01", "body_thump_02");
            blocks = Load("block_knock_00", "block_knock_01", "block_knock_02");
            bonks = Load("hammer_bonk_00", "hammer_bonk_01");
            zaps = Load("magic_whoosh03", "magic_teleport");
            pool = new AudioSource[8];
            for (int i = 0; i < pool.Length; i++) { pool[i] = gameObject.AddComponent<AudioSource>(); pool[i].spatialBlend = 0f; pool[i].playOnAwake = false; }
        }

        /// Plays one take of a kind at its own pitch (each voice has its own source, so the pitch
        /// of one sound never bends another that is still ringing). False if there are no takes.
        private bool Play(AudioClip[] takes, float volume, float pitch = 1f, float spread = 0.08f)
        {
            if (takes == null || takes.Length == 0 || pool == null) return false;
            var s = pool[poolNext]; poolNext = (poolNext + 1) % pool.Length;
            s.pitch = pitch * Random.Range(1f - spread, 1f + spread);
            var clip = takes[Random.Range(0, takes.Length)];
            s.PlayOneShot(clip, volume * Random.Range(0.88f, 1f));
            lastClips += " " + clip.name;
            return true;
        }

        private readonly System.Collections.Generic.Dictionary<string, AudioClip[]> movieSfx = new System.Collections.Generic.Dictionary<string, AudioClip[]>();

        /// A sound of the SUPER! and LIGHTS OUT movies (Resources/Sfx/Movie/<name>, or <name>_00, _01... for takes).
        /// Silent if the sound isn't there yet.
        public void PlayMovie(string name, float volume, float pitch = 1f)
        {
            if (!movieSfx.TryGetValue(name, out var takes))
            {
                var one = Resources.Load<AudioClip>("Sfx/Movie/" + name);
                var list = new System.Collections.Generic.List<AudioClip>();
                if (one != null) list.Add(one);
                for (int i = 0; i < 8; i++) { var c = Resources.Load<AudioClip>($"Sfx/Movie/{name}_{i:00}"); if (c != null) list.Add(c); }
                Ready(list);
                movieSfx[name] = takes = list.ToArray();
            }
            Play(takes, volume, pitch, 0.03f);
        }

        /// The swish of an arm or leg cutting the air when an attack starts.
        /// weight: about 1 for a jab, 2 or more for a big swing. blade: a sword swing.
        /// kick: a leg, which sweeps more air than an arm, so it swishes lower.
        public void Whoosh(float weight, bool blade = false, bool kick = false)
        {
            float big = Mathf.InverseLerp(1f, 3f, weight);
            if (blade && Play(slashes, Mathf.Lerp(0.35f, 0.55f, big), 1.05f)) return;
            if (Play(big > 0.6f ? bigSwishes : swishes, Mathf.Lerp(0.18f, 0.34f, big), Mathf.Lerp(1.15f, 0.85f, big) * (kick ? 0.85f : 1f))) return;
            source.pitch = Random.Range(1.05f, 1.2f) / Mathf.Lerp(1f, 1.5f, big);
            source.PlayOneShot(whoosh, Mathf.Clamp(0.12f + 0.08f * weight, 0.12f, 0.4f));
        }

        /// What the attacker is hitting with: 0 fist or foot, 1 sword, 2 hammer or club.
        public static int KindOf(GorillaFighter foe)
        {
            var m = foe != null ? foe.Current : null;
            if (m == null) return 0;
            if (m.limb == "SwordTip") return 1;
            return m.weaponReach > 0f ? 2 : 0;
        }

        /// The clips the last hit played, for the feel check's log.
        public static System.Text.StringBuilder HitLog;
        private string lastClips = "";

        /// kind: 0 fist or foot, 1 sword, 2 hammer or club. steel: the one blocking holds a blade,
        /// so a blocked sword rings blade on blade. Steel only ever rings for blade on blade:
        /// fists, feet, hammers and swords landing on bodies, arms or armour all sound dull.
        /// What kind of blow a move is, so each one sounds like what you see.
        public enum Blow { Jab, Punch, Heavy, Kick, Body, Special }

        public static Blow BlowOf(GorillaMove m, float damage)
        {
            if (m == null) return damage >= 9f ? Blow.Heavy : damage >= 5f ? Blow.Punch : Blow.Jab;
            if (m.special) return Blow.Special;
            string c = m.clip ?? "";
            bool kick = m.limb.EndsWith("Foot") || m.limb.EndsWith("Leg") || c.Contains("Kick") || c.Contains("Knee") || c.Contains("Sweep") || c.Contains("Stomp");
            // Jumps, flips, dives and slams: the whole body lands.
            if (m.limb == "" && (c.Contains("Jump") || c.Contains("Flip") || c.Contains("Slam") || c.Contains("Dive") || c.Contains("Pound") || c.Contains("DropKick"))) return Blow.Body;
            if (kick) return Blow.Kick;
            return damage >= 9f || m.bigHit ? Blow.Heavy : damage >= 5f ? Blow.Punch : Blow.Jab;
        }

        /// move: the attacker's move, so a kick, a jump or a special each sound like what they are.
        public void Hit(Vector3 at, float damage, bool blocked, int kind = 0, bool steel = false, GorillaMove move = null)
        {
            var blow = BlowOf(move, damage);
            float heavyness = Mathf.InverseLerp(4f, 14f, damage);
            bool played;
            lastClips = "";
            if (blocked && kind == 1 && steel) played = Play(clangs, 0.5f, 1.05f);
            else if (blocked)
            {
                // A dull knock on an arm, deeper for a hammer.
                played = Play(kind == 2 ? bonks : blocks, kind == 2 ? 0.75f : 0.55f, kind == 2 ? 0.95f : 1.05f);
                Play(bodies, 0.2f, 1.1f, 0.06f);
            }
            else if (kind == 2)
            {
                // The hammer: a heavy, dull bonk with the body thump under it.
                played = Play(bonks, Mathf.Lerp(0.7f, 1f, heavyness), 1f);
                Play(bodies, Mathf.Lerp(0.3f, 0.5f, heavyness), 0.9f, 0.06f);
            }
            else if (kind == 1)
            {
                // A blade landing on a body: the slash already swished, so a sharp smack and the thump.
                played = Play(jabs, Mathf.Lerp(0.6f, 0.9f, heavyness), 1.1f);
                Play(bodies, Mathf.Lerp(0.18f, 0.35f, heavyness), 1.05f, 0.06f);
            }
            else if (blow == Blow.Kick)
            {
                // A shin or foot: a deeper, meatier smack than a fist, with a little of the body under it.
                played = Play(damage >= 6f ? punches : jabs, Mathf.Lerp(0.8f, 1f, heavyness), Mathf.Lerp(0.92f, 0.84f, heavyness), 0.05f);
                Play(bodies, Mathf.Lerp(0.22f, 0.4f, heavyness), 0.92f, 0.05f);
            }
            else if (blow == Blow.Body || blow == Blow.Special)
            {
                // The whole fighter (or a special's power) lands: the heavy smack, a real thump, and a low boom on the big ones.
                played = Play(punches, 1f, blow == Blow.Body ? 0.86f : 0.92f, 0.04f);
                Play(bodies, 0.5f, 0.85f, 0.05f);
                if (damage >= 10f) Play(booms, 0.3f, 1.1f, 0.05f);
            }
            else
            {
                // Fists: a crisp smack and the fighter's grunt carry the hit. No body thump under jabs and
                // punches: it made them sound like thuds (Preston). Light jabs snap high, heavy hands land lower.
                float pitch = blow == Blow.Jab ? 1.12f : blow == Blow.Punch ? 1.02f : 0.95f;
                played = Play(blow == Blow.Heavy ? punches : jabs, Mathf.Lerp(0.7f, 1f, heavyness), pitch, 0.05f);
                if (blow == Blow.Heavy) Play(bodies, 0.15f, 1f, 0.06f);
            }
            HitLog?.AppendLine($"{GorillaClock.time,6:0.00}  hit dmg={damage,4:0.0} {(blocked ? "BLOCKED" : "landed ")} {blow,-7} move={(move != null ? move.clip : "-"),-12} kind={(kind == 1 ? "sword " : kind == 2 ? "hammer" : "fist  ")} steel={(steel ? 1 : 0)}  clips:{lastClips}");
            if (!played)
            {
                source.pitch = Random.Range(0.9f, 1.1f);
                if (blocked) source.PlayOneShot(clack, 0.55f);
                else source.PlayOneShot(damage >= 9f ? crack : smack, Mathf.Clamp(0.35f + damage * 0.04f, 0.35f, 0.85f));
            }
            puff.transform.position = at;
            puff.Emit(blocked ? 4 : Mathf.Clamp(Mathf.RoundToInt(damage * 2.5f), 6, 40));
        }

        public void Slam(Vector3 at)
        {
            Play(slams, 1f, 0.95f);
            Play(falls, 0.5f);
            puff.transform.position = at;
            puff.Emit(50);
        }

        /// A big boom for supers and arena smashes, on top of the slam.
        public void Boom() => Play(booms, 0.9f, 1f, 0.05f);

        /// A fighter's roar: the dino and the gorilla have their own recordings.
        private AudioClip[] dinoRoars, gorillaRoars;

        public void Roar(string fighterId)
        {
            if (dinoRoars == null) { dinoRoars = Load("Preston/dino_roar"); gorillaRoars = Load("Preston/gorilla_roar_cut"); } // the roars Preston picked
            var takes = fighterId == "dino" ? dinoRoars : fighterId == "gorilla" ? gorillaRoars : null;
            Play(takes, 1f, 1f, 0.04f);
        }

        /// The sound of a special move starting.
        public void Special(string fighterId, string name, bool super)
        {
            if (name == "Roar") { Roar(fighterId); return; }
            if (super) { Play(charges, 0.7f, 1f, 0.03f); if (fighterId == "dino" || fighterId == "gorilla") Roar(fighterId); return; }
            Play(zaps, 0.6f);
        }

        // Voices: each fighter grunts when it throws a big move, and grunts, groans and yells when it
        // gets hit, knocked down or knocked out, in its own voice (Resources/Sfx/Voice/<fighterId>,
        // see CREDITS.md there). Each fighter has one mouth: a new sound stops the last one, a small
        // one never cuts into a bigger one, and a pause after each keeps fast combos from piling up.
        public enum Voice { Effort, Light, Heavy, Down, KO, Win }
        private static readonly string[] VoiceNames = { "effort", "light", "heavy", "down", "ko", "win" };
        private static readonly float[] VoiceLevel = { 0.45f, 0.6f, 0.85f, 0.95f, 1f, 0.9f };
        /// Preston's own voices, added to each fighter's set: KO yells and what the winner says.
        private static string[] PrestonVoices(string fighterId, Voice kind)
        {
            if (kind == Voice.KO) return fighterId == "warrior" ? new[] { "ko_scream" } : fighterId == "gorilla" ? new[] { "ko_monster" } : fighterId == "dino" ? new[] { "ko_dragon" } : new string[0];
            if (kind == Voice.Win) return fighterId == "warrior" ? new[] { "win_victory", "win_laugh_deep" } : fighterId == "gorilla" ? new[] { "win_laugh_deep" }
                : fighterId == "dino" ? new[] { "ko_dragon" } : new[] { "win_laugh_evil" };
            return new string[0];
        }
        private readonly System.Collections.Generic.Dictionary<string, AudioClip[][]> voices = new System.Collections.Generic.Dictionary<string, AudioClip[][]>();
        private class Mouth { public AudioSource source; public float quietUntil; public Voice last; public AudioClip lastClip; public bool wasDown, wasKO; public float winAt = -1f; }
        private readonly System.Collections.Generic.Dictionary<GorillaFighter, Mouth> mouths = new System.Collections.Generic.Dictionary<GorillaFighter, Mouth>();

        private AudioClip[][] VoiceSet(string fighterId)
        {
            if (voices.TryGetValue(fighterId ?? "", out var set)) return set;
            var all = Resources.LoadAll<AudioClip>("Sfx/Voice/" + fighterId);
            set = new AudioClip[VoiceNames.Length][];
            for (int k = 0; k < VoiceNames.Length; k++)
            {
                var mine = Load(System.Array.ConvertAll(PrestonVoices(fighterId, (Voice)k), n => "Preston/" + n));
                var found = System.Array.FindAll(all, c => c.name.StartsWith(VoiceNames[k] + "_"));
                // Preston's KO yell is the one used most of the time.
                set[k] = mine.Length > 0 && k == (int)Voice.KO ? Concat(mine, mine, found) : Concat(mine, found);
            }
            foreach (var takes in set) Ready(takes);
            voices[fighterId ?? ""] = set;
            return set;
        }

        private static AudioClip[] Concat(params AudioClip[][] parts)
        {
            var list = new System.Collections.Generic.List<AudioClip>();
            foreach (var p in parts) list.AddRange(p);
            return list.ToArray();
        }

        private Mouth MouthOf(GorillaFighter who)
        {
            if (!mouths.TryGetValue(who, out var m))
            {
                m = new Mouth { source = gameObject.AddComponent<AudioSource>(), quietUntil = -1f };
                m.source.spatialBlend = 0f; m.source.playOnAwake = false;
                mouths[who] = m;
            }
            return m;
        }

        /// The fighter says something: a grunt, an "oof", a groan or a yell.
        public void Say(GorillaFighter who, Voice kind)
        {
            if (who == null) return;
            var takes = VoiceSet(who.fighterId)[(int)kind];
            if (takes.Length == 0) return;
            var m = MouthOf(who);
            float now = GorillaClock.unscaledTime;
            if (now < m.quietUntil && kind <= m.last) return; // only a bigger sound cuts in
            if (kind == Voice.Effort && Random.value > 0.55f) return; // not on every swing
            // Not an "oof" on every jab either: in a fast combo they pile up and bury the smacks.
            if (kind == Voice.Light && Random.value > 0.6f) return;
            var clip = takes[Random.Range(0, takes.Length)];
            if (clip == m.lastClip && takes.Length > 1) clip = takes[(System.Array.IndexOf(takes, clip) + 1) % takes.Length];
            m.source.Stop();
            m.source.clip = clip;
            m.source.pitch = Random.Range(0.95f, 1.05f);
            m.source.volume = VoiceLevel[(int)kind] * Random.Range(0.85f, 1f);
            m.source.Play();
            float hold = kind == Voice.Light ? 0.45f : kind == Voice.Effort ? 0.6f : clip.length;
            m.quietUntil = now + Mathf.Min(clip.length, hold) / m.source.pitch;
            m.last = kind; m.lastClip = clip;
            VoiceLog?.AppendLine($"{GorillaClock.time,6:0.00}  {who.fighterId,-8} {kind,-6} {clip.name}");
        }

        /// Set by the feel check to list every voice line it records.
        public static System.Text.StringBuilder VoiceLog;

        /// Listen for this fighter going down or out, so it yells as it falls.
        /// Their voice is loaded now too, so the first grunt isn't late.
        public void Watch(GorillaFighter who) { if (who != null) { MouthOf(who); VoiceSet(who.fighterId); } }

        private void Update()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            foreach (var pair in mouths)
            {
                var f = pair.Key; var m = pair.Value;
                if (f == null) continue;
                bool down = f.IsDown, ko = f.IsKO;
                if (ko && !m.wasKO)
                {
                    Say(f, Voice.KO);
                    // The winner has something to say once the loser hits the floor.
                    if (f.opponent != null && !f.opponent.IsKO && mouths.TryGetValue(f.opponent, out var w)) w.winAt = GorillaClock.unscaledTime + 1.8f;
                }
                else if (down && !m.wasDown) Say(f, Voice.Down);
                if (m.winAt > 0f && GorillaClock.unscaledTime >= m.winAt) { m.winAt = -1f; if (!f.IsKO) { m.quietUntil = 0f; Say(f, Voice.Win); } }
                m.wasDown = down; m.wasKO = ko;
            }
        }

        /// size: 1 = normal, bigger for the dino's stomps (more dust, thicker, flies further).
        public void DustRing(Vector3 at, float size = 1f)
        {
            int n = Mathf.RoundToInt(90 * size);
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f + Random.Range(-0.05f, 0.05f);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                puff.Emit(new ParticleSystem.EmitParams
                {
                    position = at + dir * 0.4f,
                    velocity = dir * Random.Range(2.5f, 5f) * size + Vector3.up * Random.Range(0.4f, 1.6f) * size,
                    startSize = Random.Range(0.12f, 0.4f) * size,
                    startLifetime = Random.Range(0.3f, 0.7f),
                    startColor = new Color(0.6f, 0.58f, 0.54f, Mathf.Min(0.6f, 0.35f * size)),
                }, 1);
            }
        }

        private AudioClip snap;
        private Material flashMat;

        /// Jaws snapping shut: a sharp crack, a white flash where the teeth meet, and white sparks
        /// thrown out in two arcs (the top and bottom row of teeth).
        public void Bite(Vector3 at)
        {
            if (snap == null) snap = Snap();
            source.pitch = Random.Range(0.95f, 1.05f);
            source.PlayOneShot(snap, 1f);
            Play(punches, 0.7f, 0.9f);
            var cam = Camera.main;
            Vector3 right = cam != null ? cam.transform.right : Vector3.right;
            // The teeth meet on the near side of the other fighter's body: pull it out toward the camera
            // so their body doesn't hide it.
            if (cam != null) at += (cam.transform.position - at).normalized * 1f;
            Vector3 up = Vector3.up;
            for (int row = -1; row <= 1; row += 2)
            {
                for (int i = 0; i < 9; i++)
                {
                    float a = Mathf.Lerp(-1f, 1f, i / 8f);
                    // each tooth mark flies out from its place on the arc
                    Vector3 dir = (right * a * 1.2f + up * row * (1.2f - a * a * 0.6f)).normalized;
                    puff.Emit(new ParticleSystem.EmitParams
                    {
                        position = at + up * row * 0.06f + right * a * 0.12f,
                        velocity = dir * Random.Range(3.5f, 5.5f),
                        startSize = Random.Range(0.05f, 0.09f),
                        startLifetime = Random.Range(0.18f, 0.3f),
                        startColor = new Color(1f, 1f, 0.96f, 0.95f),
                    }, 1);
                }
            }
            puff.transform.position = at;
            puff.Emit(14);
            StartCoroutine(Flash(at, Color.white, 1f, 0.2f));
        }

        /// A bright ball that pops out and fades. size: 1 = the bite's flash.
        private System.Collections.IEnumerator Flash(Vector3 at, Color color, float size, float life)
        {
            if (flashMat == null) flashMat = new Material(Shader.Find("Sprites/Default"));
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Hit flash";
            Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.material = flashMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.position = at;
            // Gone for sure even if this coroutine is stopped part way (its object switched off during a movie): the
            // films showed a white ball left lying in the street and the arena (12-28).
            Destroy(go, life * 3f + 1f);
            // real time, so it still shows during the hit freeze and slow motion
            for (float t = 0f; t < life; t += GorillaClock.unscaledDeltaTime)
            {
                float k = t / life;
                go.transform.localScale = Vector3.one * Mathf.Lerp(0.5f, 1.6f, Mathf.Sqrt(k)) * size;
                r.material.color = new Color(color.r, color.g, color.b, 0.9f * (1f - k) * (1f - k));
                yield return null;
                if (go == null) yield break;
            }
            Destroy(go);
        }

        /// A sharp crack: a click of noise with a high ring that dies away fast.
        private static AudioClip Snap()
        {
            const int rate = 44100;
            var data = new float[rate * 18 / 100];
            var rng = new System.Random(11);
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float noise = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 90f);
                float ring = Mathf.Sin(2f * Mathf.PI * 1900f * t) * Mathf.Exp(-t * 60f) + Mathf.Sin(2f * Mathf.PI * 620f * t) * Mathf.Exp(-t * 35f) * 0.6f;
                data[i] = Mathf.Clamp(noise * 0.9f + ring * 0.45f, -1f, 1f) * Mathf.Clamp01((data.Length - i) / 300f);
            }
            var c = AudioClip.Create("bite snap", data.Length, 1, rate, false);
            c.SetData(data, 0);
            return c;
        }

        private AudioClip robotLaugh;

        /// Metal Zinc's laugh: a metallic, bit-crushed "HA-HA-HA-HA-HA", each HA a little lower, made here
        /// (no recording): a buzzing voice at about 150 Hz shaped into an "ah", ring-modulated so it rings like a machine.
        public void RobotLaugh()
        {
            if (robotLaugh == null)
            {
                var data = RobotLaughSamples();
                robotLaugh = AudioClip.Create("robot laugh", data.Length, 1, LaughRate, false);
                robotLaugh.SetData(data, 0);
            }
            source.pitch = 1f;
            source.PlayOneShot(robotLaugh, 0.9f);
        }

        public const int LaughRate = 44100;

        /// The laugh's samples (mono, LaughRate a second): the review clip writes them into its sound track too.
        public static float[] RobotLaughSamples()
        {
            {
                const int rate = LaughRate;
                const int has = 5;
                const float on = 0.13f, gap = 0.06f;
                var data = new float[(int)(rate * (has * (on + gap) + 0.1f))];
                for (int h = 0; h < has; h++)
                {
                    float f0 = 165f - h * 9f;
                    int start = (int)(rate * h * (on + gap));
                    float phase = 0f;
                    for (int i = 0; i < (int)(rate * on); i++)
                    {
                        float t = i / (float)rate;
                        phase += f0 / rate;
                        float inPeriod = phase - Mathf.Floor(phase);
                        // Each buzz of the voice rings the "ah" (formants about 750 and 1200 Hz) and dies away.
                        float pulse = Mathf.Exp(-inPeriod * 9f);
                        float vowel = Mathf.Sin(2f * Mathf.PI * 750f * inPeriod / f0) * 1f + Mathf.Sin(2f * Mathf.PI * 1200f * inPeriod / f0) * 0.55f;
                        float v = pulse * vowel;
                        v *= 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 55f * t); // ring modulation: metal
                        float env = Mathf.Clamp01(t / 0.012f) * Mathf.Clamp01((on - t) / 0.04f);
                        v = Mathf.Round(v * env * 12f) / 12f; // bit-crushed
                        data[start + i] += v * 0.7f;
                    }
                }
                return data;
            }
        }

        private AudioClip crash;

        /// Crunching metal.
        public void Crash()
        {
            if (crash == null)
            {
                const int rate = 44100;
                var data = new float[rate * 6 / 10];
                var rng = new System.Random(5);
                for (int i = 0; i < data.Length; i++)
                {
                    float t = i / (float)rate, ring = 0f;
                    foreach (float f in new[] { 310f, 523f, 870f, 1430f, 2210f }) ring += Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * (5f + f * 0.006f));
                    data[i] = Mathf.Clamp((ring * 0.13f + ((float)rng.NextDouble() * 2f - 1f) * 0.45f * Mathf.Exp(-t * 14f)) * Mathf.Clamp01((data.Length - i) / 900f), -1f, 1f);
                }
                crash = AudioClip.Create("crash", data.Length, 1, rate, false);
                crash.SetData(data, 0);
            }
            source.PlayOneShot(crash, 0.6f);
        }

        /// Two-tone car alarm.
        public static AudioClip Horn()
        {
            const int rate = 22050;
            var data = new float[rate * 8 / 10];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                data[i] = t % 0.4f < 0.28f ? Mathf.Sign(Mathf.Sin(2f * Mathf.PI * (t < 0.4f ? 440f : 554f) * t)) * 0.4f : 0f;
            }
            var c = AudioClip.Create("car alarm", data.Length, 1, rate, false);
            c.SetData(data, 0);
            return c;
        }

        /// A sharp slap: bright noise that hits instantly and dies within a few hundredths of a second.
        /// tone: how bright (Hz, roughly), fade: how fast it dies.
        private static AudioClip Smack(string name, float seconds, float tone, float fade)
        {
            const int rate = 44100;
            var data = new float[(int)(seconds * rate)];
            var rng = new System.Random(name.GetHashCode());
            float lp = 0f, prev = 0f;
            float a = Mathf.Clamp01(2f * Mathf.PI * tone / rate);
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float n = (float)rng.NextDouble() * 2f - 1f;
                lp += (n - lp) * a;               // soften the hiss
                float hp = lp - prev; prev = lp;  // and take out the rumble, so it snaps
                float body = Mathf.Sin(2f * Mathf.PI * 180f * t) * Mathf.Exp(-t * fade * 0.8f) * 0.35f;
                float attack = Mathf.Clamp01(i / 30f);
                float end = Mathf.Clamp01((data.Length - i) / 300f);
                data[i] = Mathf.Clamp((hp * 3.5f + lp * 0.7f) * Mathf.Exp(-t * fade) + body, -1f, 1f) * attack * end;
            }
            var clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// A hard, hollow knock: fists or claws hitting a raised guard.
        private static AudioClip Clack()
        {
            const int rate = 44100;
            var data = new float[rate * 12 / 100];
            var rng = new System.Random(3);
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float ring = Mathf.Sin(2f * Mathf.PI * 740f * t) * Mathf.Exp(-t * 55f) + Mathf.Sin(2f * Mathf.PI * 1210f * t) * Mathf.Exp(-t * 80f) * 0.5f;
                float knock = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 160f);
                data[i] = Mathf.Clamp(ring * 0.5f + knock * 0.6f, -1f, 1f) * Mathf.Clamp01((data.Length - i) / 300f);
            }
            var c = AudioClip.Create("guard clack", data.Length, 1, rate, false);
            c.SetData(data, 0);
            return c;
        }

        /// Air rushing past: noise that swells and fades, sweeping from low to high.
        private static AudioClip Whoosh()
        {
            const int rate = 44100;
            const float seconds = 0.22f;
            var data = new float[(int)(seconds * rate)];
            var rng = new System.Random(9);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate, k = t / seconds;
                float cutoff = Mathf.Lerp(500f, 2400f, k);
                float a = Mathf.Clamp01(2f * Mathf.PI * cutoff / rate);
                float n = (float)rng.NextDouble() * 2f - 1f;
                lp += (n - lp) * a;
                lp2 += (lp - lp2) * a;
                float swell = Mathf.Sin(Mathf.PI * Mathf.Pow(k, 0.7f)); // rises fast, fades out
                data[i] = Mathf.Clamp(((lp - lp2) * 2.5f + lp2) * swell, -1f, 1f);
            }
            var c = AudioClip.Create("whoosh", data.Length, 1, rate, false);
            c.SetData(data, 0);
            return c;
        }
    }
}
