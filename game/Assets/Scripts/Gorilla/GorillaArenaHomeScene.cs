using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// The group shot behind the home screen: every fighter standing together in the street,
    /// breathing in their fight stance, with the camera framing them on the left of the screen.
    public partial class GorillaArena
    {
        private GameObject lineup;
        private readonly List<(GameObject model, AnimationClip idle)> lineupModels = new List<(GameObject, AnimationClip)>();
        private ArenaKind? arenaBeforeHome;

        // The group stands a little back from the middle of the street, so the dumpsters and
        // lit windows are behind them and nothing is between them and the camera.
        private const float LineupZ = 1.5f;
        private const float LineupCenterX = -0.6f;
        private const float LineupWidth = 6.2f;

        /// Where each fighter stands (x, and z from the group's line): the big dino at the back,
        /// the boss and the speedster in front, the warrior on the end.
        private static Vector2 LineupSpot(string fighterId, int i)
        {
            switch (fighterId)
            {
                case "dino": return new Vector2(0.2f, 1.0f);
                case "gorilla": return new Vector2(-1.3f, 0f);
                case "hedgehog": return new Vector2(1.4f, -0.3f);
                case "warrior": return new Vector2(-2.8f, 0.6f);
                default: return new Vector2(-3f + i * 1.6f, 0.4f);
            }
        }

        /// Each frame on the home screen: the street, the group, and the camera on them.
        private void HomeScene()
        {
            if (stage != null && stage.kind != ArenaKind.Street)
            {
                if (arenaBeforeHome == null) arenaBeforeHome = arenaPick;
                arenaPick = ArenaKind.Street;
                BuildArena();
            }
            if (lineup == null) BuildLineup();
            if (lineup != null && !lineup.activeSelf) lineup.SetActive(true);
            foreach (var (model, idle) in lineupModels)
                if (model != null && idle != null && idle.length > 0f) idle.SampleAnimation(model, Time.time % idle.length);
            HomeCamera();
        }

        /// Off the home screen: hide the group and put back the arena picked on the select screen.
        private void LeaveHomeScene()
        {
            if (lineup != null) lineup.SetActive(false);
            if (arenaBeforeHome != null)
            {
                arenaPick = arenaBeforeHome.Value;
                arenaBeforeHome = null;
                BuildArena();
            }
        }

        /// Frames the whole group in the part of the screen the menu leaves free, feet near the bottom.
        private void HomeCamera()
        {
            if (cam == null) return;
            float w = Screen.width, h = Screen.height, s = h / 720f;
            float free = Mathf.Clamp((w - HomePanelWidth(w, s) + 60 * s) / w, 0.3f, 1f);
            float tan = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), aspect = Mathf.Max(0.3f, cam.aspect);
            float away = Mathf.Max(5.8f, LineupWidth / (free * 2f * tan * aspect));
            float half = away * tan, wide = 2f * half * aspect;
            float x = LineupCenterX + (0.5f - free / 2f) * wide + Mathf.Sin(Time.time * 0.3f) * 0.12f; // a slow drift so it feels alive
            cam.transform.position = new Vector3(x, Mathf.Max(1.2f, half - 0.35f), LineupZ - away);
            cam.transform.rotation = Quaternion.identity; // looking down the +Z axis, at the group's faces
        }

        /// Stands every fighter's real model in its fight stance, sized like in a fight.
        private void BuildLineup()
        {
            lineup = new GameObject("Home group shot");
            lineupModels.Clear();
            for (int i = 0; i < roster.Length; i++)
            {
                var def = roster[i];
                try
                {
                    var prefab = Resources.Load<GameObject>(def.folder + "/" + def.folder);
                    if (prefab == null) continue;
                    var spot = LineupSpot(def.fighterId, i);
                    var holder = new GameObject(def.displayName).transform;
                    holder.SetParent(lineup.transform, false);
                    holder.position = new Vector3(spot.x, 0f, LineupZ + spot.y);
                    // Facing the camera, the ones on the ends turned a little toward the middle.
                    holder.rotation = Quaternion.Euler(0f, 180f + modelYaw + (spot.x - LineupCenterX) * 7f, 0f);
                    var model = Instantiate(prefab, holder);
                    model.transform.localPosition = Vector3.zero;

                    var clips = Resources.LoadAll<AnimationClip>(def.folder).Where(c => !c.name.StartsWith("__preview__")).ToArray();
                    var idle = clips.FirstOrDefault(c => c.name.EndsWith(def.hasSword ? "SwordGuard" : "BoxIdle"))
                               ?? clips.FirstOrDefault(c => c.name.EndsWith("Idle"));
                    if (idle != null) idle.SampleAnimation(model, 0f);

                    var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => !r.name.Contains("Hammer")).ToArray<Renderer>();
                    if (skins.Length == 0) continue;
                    ApplyMaterial(def.folder, skins, Color.white);
                    foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;

                    // Size it to the fighter's height and stand it on the road.
                    float low = LowestAndHeight(model, (SkinnedMeshRenderer)skins[0], def.hasSword, out float tall);
                    float scale = def.height / Mathf.Max(0.01f, tall);
                    holder.localScale = Vector3.one * scale;
                    holder.position = new Vector3(holder.position.x, -low * scale, holder.position.z);
                    lineupModels.Add((model, idle));
                }
                catch (System.Exception e)
                {
                    // The menu still works without this fighter in the picture.
                    Debug.LogWarning($"GorillaArena: couldn't stand {def.displayName} in the group shot. " + e.Message);
                }
            }
        }

        /// The lowest point of the posed body and its height, leaving out a sword held up in the hand.
        private static float LowestAndHeight(GameObject model, SkinnedMeshRenderer skin, bool hasSword, out float tall)
        {
            var skip = new HashSet<int>();
            if (hasSword && skin.bones != null)
                for (int b = 0; b < skin.bones.Length; b++)
                    for (var t = skin.bones[b]; t != null && t != model.transform; t = t.parent)
                        if (t.name.EndsWith("RightHand") || t.name.EndsWith("SwordTip")) { skip.Add(b); break; }
            var weights = skip.Count > 0 ? skin.sharedMesh.boneWeights : null;
            var baked = new Mesh();
            skin.BakeMesh(baked, true);
            var verts = baked.vertices;
            float low = float.MaxValue, high = float.MinValue;
            for (int i = 0; i < verts.Length; i++)
            {
                if (weights != null && i < weights.Length && skip.Contains(weights[i].boneIndex0) && weights[i].weight0 > 0.5f) continue;
                float y = skin.transform.TransformPoint(verts[i]).y;
                low = Mathf.Min(low, y);
                high = Mathf.Max(high, y);
            }
            Destroy(baked);
            tall = high - low;
            return low;
        }
    }
}
