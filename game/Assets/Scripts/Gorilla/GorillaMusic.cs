using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Bubba.Gorilla
{
    public partial class GorillaArena
    {
        /// True on the home screen, in the shop and on the Choose Your Fighter screen (not in a fight).
        public bool InMenus => onHome || shopOpen || selecting;
        /// On the screens with a HOME button the music button sits next to it, clear of BACK at the bottom.
        public bool MusicNextToHome => selecting && !onHome;
    }

    /// The game's theme music (Resources/Music/theme_epic.mp3, see CREDITS.md there). It loops all the time:
    /// full on the home and select screens, turned down under a fight, easing between the two. It starts
    /// after the first tap, click or key (browsers don't allow sound before that). N or the small button
    /// in the corner of the menus turns it off and on, and the game remembers.
    public class GorillaMusic : MonoBehaviour
    {
        private const float MenuVolume = 0.55f, FightVolume = 0.2f, Ease = 0.6f; // volume change per second
        private const string MuteKey = "bubba_music_off";

        private GorillaArena arena;
        private AudioSource source;
        private bool started, muted;
        private float level; // 0 to 1: fades in at the start and when turned back on

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Attach()
        {
            if (Application.isBatchMode) return; // recordings and screenshots run in batch mode: no music there
            var arena = FindAnyObjectByType<GorillaArena>();
            if (arena == null || arena.GetComponent<GorillaMusic>() != null) return;
            arena.gameObject.AddComponent<GorillaMusic>().arena = arena;
        }

        private void Start()
        {
            var clip = Resources.Load<AudioClip>("Music/theme_epic");
            if (clip == null) { Debug.LogWarning("GorillaMusic: no Music/theme_epic in Resources"); enabled = false; return; }
            source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0f;
            muted = PlayerPrefs.GetInt(MuteKey, 0) == 1;
        }

        private void Update()
        {
            if (source == null) return;
            if (MuteKeyPressed() && GUIUtility.keyboardControl == 0) Toggle(); // not while typing in a box
            if (!started && AnyInput())
            {
                started = true;
            }
            if (started && !muted && !source.isPlaying) { if (source.time > 0f) source.UnPause(); else source.Play(); }

            level = Mathf.MoveTowards(level, muted || !started ? 0f : 1f, Time.unscaledDeltaTime / 1.5f);
            float target = (arena != null && !arena.InMenus ? FightVolume : MenuVolume) * level;
            source.volume = Mathf.MoveTowards(source.volume, target, Ease * Time.unscaledDeltaTime);
            if (muted && source.isPlaying && source.volume <= 0.001f) source.Pause();
        }

        private void Toggle()
        {
            muted = !muted;
            PlayerPrefs.SetInt(MuteKey, muted ? 1 : 0);
            PlayerPrefs.Save();
        }

        private void OnGUI()
        {
            if (source == null || arena == null || !arena.InMenus) return; // in a fight the corner is busy: N still works
            GUI.depth = -10;
            float s = Mathf.Max(0.6f, Screen.height / 720f);
            var r = arena.MusicNextToHome
                ? new Rect(170f * s, 12f * s, 132f * s, 30f * s)
                : new Rect(10f * s, Screen.height - 40f * s, 132f * s, 30f * s);
            var style = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(14f * s), fontStyle = FontStyle.Bold };
            if (GUI.Button(r, muted ? "MUSIC: OFF (N)" : "MUSIC: ON (N)", style))
            {
                started = true; // the click counts as the first tap
                Toggle();
            }
        }

        private static bool MuteKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.nKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return UnityEngine.Input.GetKeyDown(KeyCode.N);
#else
            return false;
#endif
        }

        private static bool AnyInput()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) return true;
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame) return true;
            return false;
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (UnityEngine.Input.anyKeyDown) return true;
            for (int i = 0; i < UnityEngine.Input.touchCount; i++) if (UnityEngine.Input.GetTouch(i).phase == TouchPhase.Began) return true;
            return false;
#else
            return false;
#endif
        }
    }
}
