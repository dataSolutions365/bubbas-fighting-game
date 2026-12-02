using System.Linq;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Bubba.Gorilla
{
    /// Builds a 3D test arena with two armored gorillas: you against the CPU.
    /// Open Assets/Scenes/GorillaArena.unity and press Play, or add this one
    /// component to an empty GameObject in any scene.
    ///
    /// Keys: A/D walk, J hammer swing, K jump slam, L lunge, R restart.
    /// Damage, reach and speed of every move are under "Moves" in the Inspector.
    public class GorillaArena : MonoBehaviour
    {
        [Tooltip("Folder under Resources that holds the model and its textures.")]
        public string modelFolder = "ArmoredGorilla";
        [Tooltip("Damage, reach, speed and health. Edit here, even while playing.")]
        public GorillaMoveSet moves = new GorillaMoveSet();
        [Tooltip("Extra turn for the model, in degrees. The game already turns it to face its feet forward; use 180 if it still faces the wrong way.")]
        public float modelYaw = 0f;
        public float startDistance = 3f;
        public float gorillaHeight = 1.9f;
        [Tooltip("Height of the model in the file. Move distances (walk, leap...) are measured at this size.")]
        public float sourceHeight = 1.75f;
        public Color rivalTint = new Color(1f, 0.55f, 0.45f);

        private GorillaFighter player;
        private GorillaFighter rival;
        private readonly GorillaCpu cpu = new GorillaCpu();
        private Camera cam;
        private float hitFlashUntil;
        private string banner = "FIGHT!";
        private float bannerUntil;

        private void Awake()
        {
            BuildStage();
            player = BuildGorilla("You", -startDistance / 2f, Color.white);
            rival = BuildGorilla("Rival", startDistance / 2f, rivalTint);
            if (player == null || rival == null) return;
            player.opponent = rival;
            rival.opponent = player;
            player.GotHit += (_, __) => hitFlashUntil = Time.time + 0.12f;
            rival.GotHit += (_, __) => hitFlashUntil = Time.time + 0.12f;
            bannerUntil = Time.time + 1.5f;
        }

        private GorillaFighter BuildGorilla(string label, float x, Color tint)
        {
            var prefab = Resources.Load<GameObject>(modelFolder + "/" + modelFolder);
            var clips = Resources.LoadAll<AnimationClip>(modelFolder)
                .Where(c => !c.name.StartsWith("__preview__")).ToArray();
            if (prefab == null || clips.Length == 0)
            {
                Debug.LogError($"GorillaArena: couldn't find the model or its moves in Resources/{modelFolder}.");
                return null;
            }

            var root = new GameObject(label);
            root.transform.position = new Vector3(x, 0f, 0f);
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            var yaw = new GameObject("ModelYaw").transform;
            yaw.SetParent(body, false);
            yaw.localRotation = Quaternion.Euler(0f, modelYaw, 0f);

            var model = Instantiate(prefab, yaw);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            yaw.localRotation = Quaternion.Euler(0f, FaceForwardYaw(model, clips) + modelYaw, 0f);

            // Same size for every model: scale to gorillaHeight and stand on the floor.
            // Only the gorilla body: the hammer keeps its own materials and is not counted in the height.
            var renderers = model.GetComponentsInChildren<SkinnedMeshRenderer>()
                .Where(r => !r.name.Contains("Hammer")).ToArray<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            float scale = gorillaHeight / Mathf.Max(0.01f, bounds.size.y);
            model.transform.localScale *= scale;
            model.transform.localPosition = new Vector3(0f, -(bounds.min.y - root.transform.position.y) * scale, 0f);

            ApplyMaterial(renderers, tint);
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;

            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.applyRootMotion = false;
            var anim = root.AddComponent<GorillaAnimator>();
            anim.Init(animator, clips);

            var f = root.AddComponent<GorillaFighter>();
            f.moves = moves;
            f.anim = anim;
            f.body = body;
            f.scale = gorillaHeight / sourceHeight;
            f.ResetFighter(x);
            return f;
        }

        /// Degrees to turn the model so its toes point along +Z (the gorilla faces where its feet point).
        private static float FaceForwardYaw(GameObject model, AnimationClip[] clips)
        {
            var idle = clips.FirstOrDefault(c => c.name.EndsWith("Idle"));
            if (idle != null) idle.SampleAnimation(model, 0f);
            Vector3 fwd = Vector3.zero;
            foreach (var side in new[] { "Left", "Right" })
            {
                var foot = FindDeep(model.transform, side + "Foot");
                var toe = FindDeep(model.transform, side + "ToeBase");
                if (foot != null && toe != null) fwd += toe.position - foot.position;
            }
            fwd = model.transform.InverseTransformDirection(fwd);
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-6f) return 0f;
            return -Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
        }

        private static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var hit = FindDeep(c, name);
                if (hit != null) return hit;
            }
            return null;
        }

        private void ApplyMaterial(Renderer[] renderers, Color tint)
        {
            var color = Resources.Load<Texture2D>(modelFolder + "/" + modelFolder + "_Color");
            var normal = Resources.Load<Texture2D>(modelFolder + "/" + modelFolder + "_Normal");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null || UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null) shader = Shader.Find("Standard");
            var mat = new Material(shader) { color = tint };
            if (color != null)
            {
                mat.mainTexture = color;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", color);
            }
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.25f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.25f);
            foreach (var r in renderers) r.sharedMaterial = mat;
        }

        private void BuildStage()
        {
            cam = Camera.main;
            if (cam == null)
            {
                cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
            }
            cam.fieldOfView = 38f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.18f, 0.24f);

            if (RenderSettings.sun == null)
            {
                var sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.intensity = 1.2f;
                sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.5f);

            Block("Ring floor", new Vector3(0f, -0.25f, 0f), new Vector3(17f, 0.5f, 6f), new Color(0.42f, 0.33f, 0.24f));
            Block("Ring edge", new Vector3(0f, -0.2f, 3.1f), new Vector3(17.4f, 0.5f, 0.3f), new Color(0.6f, 0.08f, 0.08f));
            Block("Back wall", new Vector3(0f, 3f, 6f), new Vector3(30f, 7f, 0.5f), new Color(0.22f, 0.26f, 0.2f));
            for (int i = -1; i <= 1; i += 2)
            {
                Block("Post", new Vector3(8.4f * i, 0.8f, 2.8f), new Vector3(0.3f, 2.1f, 0.3f), new Color(0.75f, 0.75f, 0.78f));
                Block("Post", new Vector3(8.4f * i, 0.8f, -2.8f), new Vector3(0.3f, 2.1f, 0.3f), new Color(0.75f, 0.75f, 0.78f));
            }
            for (int h = 0; h < 3; h++)
                Block("Rope", new Vector3(0f, 0.6f + h * 0.5f, 2.8f), new Vector3(16.8f, 0.06f, 0.06f), new Color(0.85f, 0.1f, 0.1f));
        }

        private static void Block(string name, Vector3 pos, Vector3 size, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = size;
            Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().material.color = color;
        }

        private void Update()
        {
            if (player == null || rival == null) return;

            if (Key(KeyCode.R, true)) Restart();

            player.Tick(FixDirection(ReadKeys()));
            if (!player.IsKO) rival.Tick(cpu.Decide(rival));
            else rival.Tick(new GorillaCommand());

            if ((player.IsKO || rival.IsKO) && Time.time > bannerUntil && banner != "K.O.!")
            {
                banner = "K.O.!";
                bannerUntil = Time.time + 999f;
            }

            // Side-on camera that keeps both gorillas in view.
            float mid = (player.transform.position.x + rival.transform.position.x) * 0.5f;
            float dist = Mathf.Clamp(Mathf.Abs(player.transform.position.x - rival.transform.position.x) * 1.1f + 5f, 6.5f, 13f);
            Vector3 target = new Vector3(mid, 1.6f, -dist);
            float shake = Time.time < hitFlashUntil ? 0.05f : 0f;
            cam.transform.position = Vector3.Lerp(cam.transform.position, target, 1f - Mathf.Exp(-6f * Time.deltaTime))
                                     + (Vector3)Random.insideUnitCircle * shake;
            cam.transform.rotation = Quaternion.LookRotation(new Vector3(mid, 1.1f, 0f) - cam.transform.position);
        }

        private void Restart()
        {
            player.ResetFighter(-startDistance / 2f);
            rival.ResetFighter(startDistance / 2f);
            banner = "FIGHT!";
            bannerUntil = Time.time + 1.5f;
        }

        private static GorillaCommand ReadKeys()
        {
            var c = new GorillaCommand();
            if (Key(KeyCode.A, false) || Key(KeyCode.LeftArrow, false)) c.move -= 1f;
            if (Key(KeyCode.D, false) || Key(KeyCode.RightArrow, false)) c.move += 1f;
            c.swing = Key(KeyCode.J, true);
            c.slam = Key(KeyCode.K, true) || Key(KeyCode.W, true) || Key(KeyCode.UpArrow, true);
            c.lunge = Key(KeyCode.L, true);
            return c;
        }

        /// The player is always on the left at the start, so "right" means toward the rival.
        /// After a leap the sides can swap, so flip the walk direction to match.
        private GorillaCommand FixDirection(GorillaCommand c)
        {
            c.move *= player.Facing;
            return c;
        }

        private static bool Key(KeyCode key, bool down)
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k == null) return false;
            var control = key switch
            {
                KeyCode.A => k.aKey, KeyCode.D => k.dKey, KeyCode.W => k.wKey, KeyCode.S => k.sKey,
                KeyCode.J => k.jKey, KeyCode.K => k.kKey, KeyCode.L => k.lKey, KeyCode.R => k.rKey,
                KeyCode.Space => k.spaceKey, KeyCode.Alpha1 => k.digit1Key,
                KeyCode.LeftArrow => k.leftArrowKey, KeyCode.RightArrow => k.rightArrowKey,
                KeyCode.UpArrow => k.upArrowKey, KeyCode.DownArrow => k.downArrowKey,
                _ => null,
            };
            return control != null && (down ? control.wasPressedThisFrame : control.isPressed);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return down ? UnityEngine.Input.GetKeyDown(key) : UnityEngine.Input.GetKey(key);
#else
            return false;
#endif
        }

        private void OnGUI()
        {
            if (player == null || rival == null) return;
            float w = Screen.width, s = Mathf.Max(1f, Screen.height / 720f);
            var big = new GUIStyle(GUI.skin.label) { fontSize = (int)(22 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            var small = new GUIStyle(GUI.skin.label) { fontSize = (int)(15 * s) };

            Bar(new Rect(20 * s, 20 * s, w * 0.4f, 26 * s), player.Health / player.moves.maxHealth, false);
            Bar(new Rect(w - 20 * s - w * 0.4f, 20 * s, w * 0.4f, 26 * s), rival.Health / rival.moves.maxHealth, true);
            GUI.Label(new Rect(20 * s, 48 * s, 300 * s, 30 * s), "YOU  Armored Gorilla", small);
            var right = new GUIStyle(small) { alignment = TextAnchor.UpperRight };
            GUI.Label(new Rect(w - 320 * s, 48 * s, 300 * s, 30 * s), "Rival Gorilla  CPU", right);

            string lunge = player.LungeReadyIn > 0f ? $"(ready in {player.LungeReadyIn:0.0}s)" : "(ready!)";
            GUI.Label(new Rect(20 * s, Screen.height - 34 * s, w - 40 * s, 30 * s),
                $"A/D walk    J hammer swing    K jump slam    L lunge {lunge}    R restart", small);

            if (Time.time < bannerUntil)
                GUI.Label(new Rect(0, Screen.height * 0.3f, w, 80 * s), banner == "K.O.!" ? (player.IsKO ? "K.O.!  Press R" : "YOU WIN!  Press R") : banner,
                    new GUIStyle(big) { fontSize = (int)(54 * s) });
        }

        private static void Bar(Rect r, float t, bool fromRight)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.Lerp(new Color(0.9f, 0.15f, 0.1f), new Color(0.2f, 0.85f, 0.25f), t);
            float fw = (r.width - 4) * Mathf.Clamp01(t);
            GUI.DrawTexture(new Rect(fromRight ? r.xMax - 2 - fw : r.x + 2, r.y + 2, fw, r.height - 4), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }
}
