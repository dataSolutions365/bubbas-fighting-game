using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Bubba.Gorilla
{
    /// Plays the gorilla's animation clips straight from the model file, with
    /// a short blend between moves. No Animator Controller asset is needed:
    /// the clips are found by name (Idle, Walk, Punch...) inside the FBX.
    public class GorillaAnimator : MonoBehaviour
    {
        public float blendTime = 0.12f;

        private readonly Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
        private PlayableGraph graph;
        private AnimationMixerPlayable mixer;
        private AnimationClipPlayable current;
        private AnimationClipPlayable previous;
        private float fade = 1f;
        private float time;
        private bool loop;

        public string CurrentClip { get; private set; }
        public float Speed { get; set; } = 1f;
        /// Less than 1 in slow motion.
        public float Rate { get; set; } = 1f;
        /// While true the pose holds still (used for the short freeze when a hit lands).
        public bool Paused { get; set; }
        /// 0 at the start of the current move, 1 at its end (keeps counting past 1 for loops).
        public float Progress => current.IsValid() && Length(CurrentClip) > 0f ? time / Length(CurrentClip) : 0f;

        public void Init(Animator animator, IEnumerable<AnimationClip> allClips)
        {
            foreach (var clip in allClips)
            {
                // Blender names clips like "Armature|Armature|Punch"; keep the last part.
                string name = clip.name;
                int bar = name.LastIndexOf('|');
                if (bar >= 0) name = name.Substring(bar + 1);
                clips[name] = clip;
            }

            graph = PlayableGraph.Create(name + " animation");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationMixerPlayable.Create(graph, 2);
            var output = AnimationPlayableOutput.Create(graph, "out", animator);
            output.SetSourcePlayable(mixer);
            graph.Play();
        }

        public bool Has(string clipName) => clips.ContainsKey(clipName);

        public float Length(string clipName) =>
            clipName != null && clips.TryGetValue(clipName, out var c) ? c.length : 0f;

        /// Seconds the move takes at the given speed.
        public float Duration(string clipName, float speed) => Length(clipName) / Mathf.Max(0.01f, Mathf.Abs(speed));

        public void Play(string clipName, bool shouldLoop, float speed = 1f, bool restart = true)
        {
            if (!clips.TryGetValue(clipName, out var clip)) return;
            Speed = speed;
            if (!restart && clipName == CurrentClip) return;

            if (previous.IsValid())
            {
                graph.Disconnect(mixer, 1);
                previous.Destroy();
            }
            if (current.IsValid())
            {
                graph.Disconnect(mixer, 0);
                previous = current;
                graph.Connect(previous, 0, mixer, 1);
            }
            current = AnimationClipPlayable.Create(graph, clip);
            current.SetApplyFootIK(false);
            graph.Connect(current, 0, mixer, 0);
            CurrentClip = clipName;
            loop = shouldLoop;
            time = speed < 0f ? clip.length : 0f;
            fade = previous.IsValid() ? 0f : 1f;
            Apply();
        }

        /// Jumps to a point in the current move (0 to 1).
        public void Skip(float part, bool keepBlend = false)
        {
            time = Length(CurrentClip) * part;
            if (!keepBlend || blendTime <= 0f) fade = 1f;
            Apply();
        }

        private void Update()
        {
            if (!graph.IsValid() || !current.IsValid()) return;
            float len = Length(CurrentClip);
            if (!Paused) time += Time.deltaTime * Speed * Rate;
            if (loop && len > 0f) time = Mathf.Repeat(time, len);
            else time = Mathf.Clamp(time, 0f, len);
            fade = blendTime <= 0f ? 1f : Mathf.Min(1f, fade + Time.deltaTime / blendTime);
            Apply();
            graph.Evaluate(0f);
        }

        private void Apply()
        {
            current.SetTime(time);
            mixer.SetInputWeight(0, fade);
            mixer.SetInputWeight(1, previous.IsValid() ? 1f - fade : 0f);
        }

        private void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }
    }
}
