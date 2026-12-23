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
        /// The blend this fighter normally uses (moves that change blendTime for a moment put this back).
        public float DefaultBlend { get; set; } = 0.12f;
        /// Moves still fading out under the current one (frozen where they were), and how much of the
        /// faded-out pose each one makes up. Starting a move halfway through a blend keeps them all,
        /// so nothing snaps.
        private readonly List<AnimationClipPlayable> olds = new List<AnimationClipPlayable>();
        private readonly List<float> oldShare = new List<float>();
        private const int MaxOld = 3;

        private readonly Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
        private PlayableGraph graph;
        private AnimationMixerPlayable mixer;
        private AnimationClipPlayable current;
        private float fade = 1f;
        /// The blend used by the move now fading in (blendTime unless Play was given its own).
        private float activeBlend = 0.12f;
        private float time;
        private bool loop;

        public string CurrentClip { get; private set; }
        public float Speed { get; set; } = 1f;
        /// Less than 1 in slow motion.
        public float Rate { get; set; } = 1f;
        /// While true the pose holds still (used for the short freeze when a hit lands).
        public bool Paused { get; set; }
        /// The fighter sets where the current move is (DrivenPart, 0 to 1) instead of it playing at an even speed.
        /// Used to re-time strikes into wind-up, snap and follow-through. Starting a new move turns it off.
        public bool Driven { get; set; }
        public float DrivenPart { get; set; }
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
            mixer = AnimationMixerPlayable.Create(graph, 1 + MaxOld);
            var output = AnimationPlayableOutput.Create(graph, "out", animator);
            output.SetSourcePlayable(mixer);
            graph.Play();
        }

        public bool Has(string clipName) => clips.ContainsKey(clipName);

        /// The clip itself (to pose a copy of this fighter by hand), or null.
        public AnimationClip Clip(string clipName) => clipName != null && clips.TryGetValue(clipName, out var c) ? c : null;

        public float Length(string clipName) =>
            clipName != null && clips.TryGetValue(clipName, out var c) ? c.length : 0f;

        /// Seconds the move takes at the given speed.
        public float Duration(string clipName, float speed) => Length(clipName) / Mathf.Max(0.01f, Mathf.Abs(speed));

        /// blend: seconds to fade into this move; leave it out to use blendTime. Hit reactions snap in
        /// fast, recoveries back to the stance ease in slowly.
        public void Play(string clipName, bool shouldLoop, float speed = 1f, bool restart = true, float blend = -1f)
        {
            if (!clips.TryGetValue(clipName, out var clip)) return;
            Speed = speed;
            if (!restart && clipName == CurrentClip) return;
            activeBlend = blend >= 0f ? blend : blendTime;

            if (current.IsValid())
            {
                // What was on screen = fade x current + (1 - fade) x the older ones: keep it as the new "old" mix.
                float w = Smooth(fade);
                for (int i = 0; i < oldShare.Count; i++) oldShare[i] *= 1f - w;
                olds.Add(current);
                oldShare.Add(w);
                // Drop the ones that hardly show any more, and keep at most MaxOld.
                while (olds.Count > MaxOld || (olds.Count > 0 && Min(oldShare) < 0.03f))
                {
                    int k = oldShare.IndexOf(Min(oldShare));
                    olds[k].Destroy();
                    olds.RemoveAt(k); oldShare.RemoveAt(k);
                }
                float sum = 0f;
                foreach (var x in oldShare) sum += x;
                for (int i = 0; i < oldShare.Count; i++) oldShare[i] = sum > 0f ? oldShare[i] / sum : 1f / oldShare.Count;
            }
            for (int i = 0; i <= MaxOld; i++) if (mixer.GetInput(i).IsValid()) graph.Disconnect(mixer, i);
            for (int i = 0; i < olds.Count; i++) graph.Connect(olds[i], 0, mixer, i + 1);
            current = AnimationClipPlayable.Create(graph, clip);
            current.SetApplyFootIK(false);
            graph.Connect(current, 0, mixer, 0);
            CurrentClip = clipName;
            Driven = false;
            loop = shouldLoop;
            time = speed < 0f ? clip.length : 0f;
            fade = olds.Count > 0 && activeBlend > 0f ? 0f : 1f;
            Apply();
        }

        /// Jumps to a point in the current move (0 to 1).
        public void Skip(float part, bool keepBlend = false)
        {
            time = Length(CurrentClip) * part;
            if (!keepBlend || activeBlend <= 0f) fade = 1f;
            Apply();
        }

        private void Update()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            if (!graph.IsValid() || !current.IsValid()) return;
            float len = Length(CurrentClip);
            if (Driven) time = len * Mathf.Clamp01(DrivenPart);
            else if (!Paused) time += Time.deltaTime * Speed * Rate;
            if (loop && len > 0f) time = Mathf.Repeat(time, len);
            else time = Mathf.Clamp(time, 0f, len);
            fade = activeBlend <= 0f ? 1f : Mathf.Min(1f, fade + Time.deltaTime * Mathf.Max(0.2f, Rate) / activeBlend);
            if (fade >= 1f && olds.Count > 0)
            {
                for (int i = 0; i < olds.Count; i++)
                {
                    if (mixer.GetInput(i + 1).IsValid()) graph.Disconnect(mixer, i + 1);
                    olds[i].Destroy();
                }
                olds.Clear(); oldShare.Clear();
            }
            Apply();
            graph.Evaluate(0f);
        }

        private void Apply()
        {
            current.SetTime(time);
            float w = olds.Count > 0 ? Smooth(fade) : 1f;
            mixer.SetInputWeight(0, w);
            for (int i = 0; i < MaxOld; i++)
                mixer.SetInputWeight(i + 1, i < olds.Count ? (1f - w) * oldShare[i] : 0f);
        }

        /// Eases the blend in and out, so a move fades in without a sudden start or stop.
        private static float Smooth(float t) => t * t * (3f - 2f * t);

        /// How far the fade into the current move has got (0: still the old pose, 1: all the new move).
        public float BlendWeight => olds.Count > 0 ? Smooth(fade) : 1f;

        private static float Min(List<float> xs)
        {
            float m = float.MaxValue;
            foreach (var x in xs) m = Mathf.Min(m, x);
            return m;
        }

        private void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }
    }
}
