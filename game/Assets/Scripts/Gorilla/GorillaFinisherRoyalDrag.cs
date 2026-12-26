using UnityEngine;

namespace Bubba.Gorilla
{
    /// Royal Drag (Sir Aurelius's LIGHTS OUT, Preston's idea): he whistles for his war horse, ropes their feet,
    /// ties the rope to the saddle and sends the horse off at a gallop. It drags them out of the arena and away
    /// out of the picture and away, and he bows. Filmed like a movie: its own shots, hard cuts.
    public partial class GorillaFinisher
    {
        // Beats (game seconds into the finisher).
        private const float DragHorseIn = 0.2f, DragHorseStop = 1.7f, DragThrow = 1.75f, DragTied = 2.15f;
        private const float DragOrder = 2.5f, DragYank = 3.1f, DragWide = 4.4f, DragGone = 4.4f, DragBow = 5.4f, DragEnd = 6.8f;
        private const float DragRope = 2.4f;          // rope length while dragging (metres, times their size)

        private Transform dragHorse;
        private readonly Transform[] dragLegs = new Transform[4];
        private readonly Quaternion[] dragLegRest = new Quaternion[4];
        private LineRenderer dragLine;
        private Vector3 dragDir, dragSide, hitch, horseIn, knightAt, dragCamSide;
        private float dragSpin, dragBeat, lastDragT;
        private int dragStep;
        private Quaternion dragKnightRot;
        private bool dragKnightSet;

        private float HorseScale => winner != null ? Mathf.Max(0.8f, winner.height / 1.95f) : 1f;

        private void BeginRoyalDrag()
        {
            dragStep = 0; dragSpin = 0f; dragBeat = 0f; lastDragT = 0f; dragKnightSet = false;
            knightAt = winner != null ? winner.transform.position : spot - Vector3.right * 2f;
            knightAt.y = 0f;
            // Away from the camera and a little to the side away from him, so the horse runs off into the picture.
            var cam = Camera.main;
            Vector3 fromCam = cam != null ? spot - cam.transform.position : spot - knightAt;
            fromCam.y = 0f;
            fromCam = fromCam.sqrMagnitude > 1e-4f ? fromCam.normalized : Vector3.forward;
            Vector3 fromKnight = spot - knightAt; fromKnight.y = 0f;
            fromKnight = fromKnight.sqrMagnitude > 1e-4f ? fromKnight.normalized : Vector3.right;
            dragDir = (fromCam * 0.8f + fromKnight * 0.45f).normalized;
            dragSide = Vector3.Cross(Vector3.up, dragDir);
            if (Vector3.Dot(dragSide, knightAt - spot) > 0f) dragSide = -dragSide; // the side away from him
            dragCamSide = cam != null && Vector3.Dot(cam.transform.position - spot, dragSide) < 0f ? -dragSide : dragSide;
            hitch = spot + dragDir * (1.6f + 1.2f * HorseScale);
            // It gallops in from far off down the way it will leave (across the wide shot, not away from the lens),
            // stops beyond them and turns round.
            horseIn = hitch + dragDir * 14f;

            dragHorse = new GameObject("Royal war horse").transform;
            made.Add(dragHorse.gameObject);
            var prefab = Resources.Load<GameObject>("SirAurelius/Horse");
            if (prefab != null)
            {
                var m = Instantiate(prefab, dragHorse, false);
                foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);
                string[] names = { "FrontLeft", "FrontRight", "BackLeft", "BackRight" };
                for (int i = 0; i < 4; i++)
                {
                    dragLegs[i] = FindHorsePart(m.transform, names[i]);
                    if (dragLegs[i] != null) dragLegRest[i] = dragLegs[i].localRotation;
                }
            }
            dragHorse.localScale = Vector3.one * HorseScale;
            dragHorse.position = horseIn;
            dragHorse.rotation = Quaternion.LookRotation(hitch - horseIn);
            dragHorse.gameObject.SetActive(false);

            var lineGo = new GameObject("Royal rope");
            made.Add(lineGo);
            dragLine = lineGo.AddComponent<LineRenderer>();
            dragLine.positionCount = 16;
            dragLine.widthMultiplier = 0.035f;
            dragLine.numCapVertices = 2;
            dragLine.sharedMaterial = Mat(new Color(0.55f, 0.42f, 0.26f));
            dragLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dragLine.enabled = false;

            winner?.FinisherMove(1f, "Taunt", "Flex");
            winner?.Announce("TO ME, MY STEED!");
        }

        private static Transform FindHorsePart(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++) { var f = FindHorsePart(t.GetChild(i), name); if (f != null) return f; }
            return null;
        }

        /// Where the horse is and how fast it's going (metres a second), at time t.
        private Vector3 HorseAt(float t, out float speed)
        {
            if (t < DragHorseStop)
            {
                // Gallops in from the side and slows to a stop at the hitching spot.
                float k = Mathf.Clamp01((t - DragHorseIn) / (DragHorseStop - DragHorseIn));
                float e = 1f - (1f - k) * (1f - k);
                speed = 2f * (1f - k) * Vector3.Distance(horseIn, hitch) / (DragHorseStop - DragHorseIn);
                return Vector3.Lerp(horseIn, hitch, e);
            }
            if (t < DragYank) { speed = 0f; return hitch; }
            // Off at a gallop: accelerating hard, then flat out.
            float u = t - DragYank;
            const float accel = 14f, top = 15f;
            float tTop = top / accel;
            float d = u < tTop ? 0.5f * accel * u * u : 0.5f * accel * tTop * tTop + top * (u - tTop);
            speed = Mathf.Min(top, accel * u);
            return hitch + dragDir * d;
        }

        private Vector3 HorseRump => dragHorse.position - dragHorse.forward * 1.05f * HorseScale + Vector3.up * 1.25f * HorseScale;
        private Vector3 KnightHand
        {
            get
            {
                var h = winner != null ? winner.Bone("RightHand") : null;
                return h != null ? h.position : knightAt + Vector3.up * 1.3f;
            }
        }

        private void RoyalDrag(float t)
        {
            float dt = Mathf.Max(0f, t - lastDragT); lastDragT = t;
            if (dragHorse == null) return;
            if (t > DragHorseIn && t < DragGone && !dragHorse.gameObject.activeSelf) dragHorse.gameObject.SetActive(true);

            // The horse: where it is, which way it faces, its legs at a gallop (or still when it stands).
            Vector3 p = HorseAt(t, out float speed);
            dragBeat += dt * Mathf.PI * 2f * Mathf.Lerp(0f, 2.6f, Mathf.Clamp01(speed / 6f));
            p.y = Mathf.Abs(Mathf.Sin(dragBeat)) * 0.08f * HorseScale * Mathf.Clamp01(speed / 4f);
            dragHorse.position = p;
            float about = t < DragHorseStop ? 0f : Mathf.SmoothStep(0f, 1f, (t - DragHorseStop - 0.1f) / 0.7f) * 180f;
            Quaternion face = Quaternion.AngleAxis(about, Vector3.up) * Quaternion.LookRotation(-dragDir);
            // It rears up as he gives the order, then bolts.
            float rear = Mathf.Sin(Mathf.Clamp01((t - (DragYank - 0.45f)) / 0.5f) * Mathf.PI) * 22f;
            dragHorse.rotation = face * Quaternion.Euler(-rear, 0f, 0f);
            float[] lag = { 0f, 0.18f, 0.5f, 0.68f };
            float swing = 32f * Mathf.Clamp01(speed / 4f);
            for (int i = 0; i < 4; i++)
                if (dragLegs[i] != null) dragLegs[i].localRotation = dragLegRest[i] * Quaternion.Euler(Mathf.Sin(dragBeat + lag[i] * Mathf.PI * 2f) * swing + (i < 2 ? rear * 1.5f : 0f), 0f, 0f);
            if (speed > 2f && GorillaClock.frame % 3 == 0)
                GorillaSuperFx.Puff(new Vector3(p.x, 0.1f, p.z) - dragHorse.forward * 0.9f * HorseScale, new Color(0.62f, 0.55f, 0.45f, 0.55f), 0.35f * HorseScale, 0.7f);

            // The knight: faces them, then watches the horse go, then turns to us and bows.
            // Turned here, set in RoyalDragLate: his own Update keeps turning him back to face them.
            if (winner != null && winner.body != null)
            {
                Vector3 look = t < DragYank ? spot - winner.transform.position : t < DragBow ? dragDir : -dragDir;
                look.y = 0f;
                if (!dragKnightSet) { dragKnightRot = winner.body.rotation; dragKnightSet = true; }
                if (look.sqrMagnitude > 1e-4f) dragKnightRot = Quaternion.Slerp(dragKnightRot, Quaternion.LookRotation(look), 1f - Mathf.Exp(-8f * dt));
            }

            if (dragStep == 0 && t > DragThrow) { dragStep = 1; winner?.FinisherMove(1.1f, "ThrowA", "Fling", "Hook"); }
            if (dragStep == 1 && t > DragTied)
            {
                dragStep = 2;
                GorillaSuperFx.Puff(spot + Vector3.up * 0.15f, new Color(0.9f, 0.85f, 0.7f, 0.7f), 0.3f * S, 0.4f);
            }
            if (dragStep == 2 && t > DragOrder)
            {
                dragStep = 3;
                winner?.FinisherMove(1f, "SwordPowerUp", "Flex");
                winner?.Announce("BEGONE FROM MY KINGDOM!");
            }
            if (dragStep == 3 && t > DragYank)
            {
                dragStep = 4;
                victim.FallNow(); // the rope snaps tight and takes their feet
                victim.anim.Skip(0.7f); // straight to the floor: the whole fall took 1.7 s, so they slid along standing up
                Burst(spot + Vector3.up * 0.2f, 40, Dust, new Color(0.45f, 0.4f, 0.33f), 3f, 0.4f, 0.4f, false, 1f);
            }
            if (dragStep == 4 && t > DragGone)
            {
                dragStep = 5;
                // Off out of the picture: a trail of dust hangs where they went.
                for (int i = 0; i < 6; i++)
                    GorillaSuperFx.Puff(spot + dragDir * (1.5f + i * 1.6f) + Vector3.up * 0.3f, new Color(0.62f, 0.55f, 0.45f, 0.45f), 0.9f, 1.6f);
                Hide();
                dragHorse.gameObject.SetActive(false);
                dragLine.enabled = false;
            }
            if (dragStep == 5 && t > DragBow) { dragStep = 6; winner?.FinisherMove(0.6f, "Idle", "BoxIdle"); winner?.Announce("JUSTICE IS SERVED."); }
            // Dust off them as they're dragged.
            if (dragStep == 4 && speed > 1f && GorillaClock.frame % 2 == 0)
                GorillaSuperFx.Puff(victim.transform.position + Vector3.up * 0.15f, new Color(0.62f, 0.55f, 0.45f, 0.5f), 0.45f * S, 0.8f);
        }

        /// After everyone is posed: drags them behind the horse, draws the rope, bows him, and films it.
        private void RoyalDragLate(float t)
        {
            // Dragged by the feet: the root (at their feet) follows the rope's end; the body turns so the head trails.
            if (dragStep >= 4 && dragHorse != null)
            {
                Vector3 end = HorseRump - dragHorse.forward * DragRope * Mathf.Max(1f, S); end.y = 0f;
                Vector3 root = victim.transform.position;
                shift = new Vector3(end.x - root.x, 0f, end.z - root.z);
                var head = victim.Bone("Head");
                if (head != null)
                {
                    Vector3 d = head.position - root; d.y = 0f;
                    if (d.sqrMagnitude > 0.04f)
                    {
                        float want = Vector3.SignedAngle(d, -dragDir, Vector3.up);
                        dragSpin = Mathf.LerpAngle(dragSpin, want, Mathf.Clamp01((t - DragYank) / 0.35f));
                        spin = dragSpin;
                    }
                }
                if (spin != 0f) victim.transform.rotation *= Quaternion.Euler(0f, spin, 0f);
                victim.transform.position += shift;
            }

            // The rope: thrown in an arc, lying slack while it's tied on, then tight behind the horse.
            if (dragLine != null && dragHorse != null && dragStep >= 1 && dragStep < 5)
            {
                dragLine.enabled = true;
                Vector3 feet = victim.transform.position + Vector3.up * 0.15f * S;
                Vector3 a, b; float sag;
                if (t < DragTied)
                {
                    float k = Mathf.Clamp01((t - DragThrow) / (DragTied - DragThrow));
                    a = KnightHand; b = Vector3.Lerp(a, feet, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.8f;
                    sag = -0.3f;
                }
                else
                {
                    a = feet; b = HorseRump;
                    sag = t < DragYank ? Mathf.Lerp(0.5f, 0f, Mathf.Clamp01((t - (DragYank - 0.4f)) / 0.4f)) : 0f;
                }
                for (int i = 0; i < 16; i++)
                {
                    float u = i / 15f;
                    dragLine.SetPosition(i, Vector3.Lerp(a, b, u) - Vector3.up * sag * 4f * u * (1f - u));
                }
            }

            if (winner != null && winner.body != null && dragKnightSet) winner.body.rotation = dragKnightRot;

            // His bow: the spine bends forward over half a second, holds, and straightens a little.
            if (winner != null && t > DragBow + 0.15f)
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - DragBow - 0.15f) / 0.5f)) * (1f - 0.4f * Mathf.Clamp01((t - DragEnd + 0.4f) / 0.4f));
                Vector3 axis = winner.body != null ? winner.body.right : Vector3.right;
                // A deep court bow: most of it from the waist, the head dipping last (the first take read as a crouch).
                foreach (var (n, deg) in new[] { ("Spine", 24f), ("Spine1", 18f), ("Spine2", 12f), ("Neck", 10f), ("Head", 8f) })
                {
                    var bone = winner.Bone(n);
                    if (bone != null) bone.rotation = Quaternion.AngleAxis(deg * k, axis) * bone.rotation;
                }
            }

            RoyalDragShot(t);
        }

        /// The movie's camera: one shot per beat, hard cuts.
        private void RoyalDragShot(float t)
        {
            ShotFov = 0f;
            if (winner == null || dragHorse == null || t > DragEnd) { HasShot = false; return; }
            Vector3 k = winner.body != null ? winner.body.position : winner.transform.position; k.y = 0f; // the body: the root stays where the round began
            float ks = Mathf.Max(1f, winner.scale);
            Vector3 v = victim.transform.position; v.y = 0f;
            if (t < DragThrow)
            {
                // Wide from the side: him, them dazed, the horse thundering in.
                Vector3 mid = Vector3.Lerp(k, hitch, 0.45f);
                ShotPos = mid + dragCamSide * 8.5f * S - dragDir * 1.5f + Vector3.up * 1.7f * S;
                ShotLook = mid + Vector3.up * 1f * S;
            }
            else if (t < DragOrder)
            {
                // Low, by their feet: the rope flying in and landing round their ankles.
                ShotPos = v + dragCamSide * 2.4f * S - dragDir * 0.8f * S + Vector3.up * 0.55f * S;
                ShotLook = Vector3.Lerp(KnightHand, v + Vector3.up * 0.3f, 0.65f);
            }
            else if (t < DragYank + 0.1f)
            {
                // On him, from the front: sword up, the order given.
                Vector3 toCam = (spot - k); toCam.y = 0f; toCam = toCam.sqrMagnitude > 1e-4f ? toCam.normalized : dragDir;
                // From the side he faces them on, a little in front: (toCam + side) put the camera behind them.
                Vector3 across = Vector3.Cross(Vector3.up, toCam);
                if (Vector3.Dot(across, dragCamSide) < 0f) across = -across;
                Vector3 front = (across + toCam * 0.6f).normalized;
                ShotFov = 30f;
                ShotPos = k + front * 3.6f * ks + Vector3.up * 1.5f * ks;
                ShotLook = k + Vector3.up * 1.35f * ks;
            }
            else if (t < DragWide)
            {
                // Low and still beside where they fell: yanked off their feet and hauled out of the picture.
                ShotPos = spot + dragCamSide * 3.2f * S - dragDir * 0.8f * S + Vector3.up * 0.7f * S;
                ShotLook = spot + dragDir * 1.5f + Vector3.up * 0.5f * S;
            }
            else if (t < DragBow)
            {
                // From behind him, still: the dust settling where they went.
                ShotPos = k - dragDir * 3.2f * ks + dragCamSide * 0.9f * ks + Vector3.up * 1.9f * ks;
                ShotLook = k + dragDir * 10f + Vector3.up * 0.6f;
            }
            else
            {
                // He turns to us and bows.
                // Framed on where his body really is (hips) and how tall he stands (head), head to feet.
                var hips = winner.Bone("Hips"); var head = winner.Bone("Head");
                Vector3 hp = hips != null ? hips.position : k; hp.y = 0f;
                float top = head != null ? Mathf.Max(0.8f, head.position.y + 0.3f * ks) : 2f * ks;
                ShotFov = 34f;
                ShotPos = hp - dragDir * top * 2.1f + Vector3.up * top * 0.55f;
                ShotLook = hp + Vector3.up * top * 0.48f;
            }
            HasShot = true;
        }
    }
}
