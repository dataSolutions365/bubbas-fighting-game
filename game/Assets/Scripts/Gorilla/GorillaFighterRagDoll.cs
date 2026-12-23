using UnityEngine;

namespace Bubba.Gorilla
{
    /// Jacke's Rag Doll Slam: he snatches them by one ankle, yanks their feet out so they drop on his right, then
    /// whips them up over his head and down onto the mat, left, right, left, faster and harder each time, their body
    /// straight and limp, hinged at the ankle in his right hand. After the third he hauls them up and flings them
    /// away across the mat.
    ///
    /// All of it is worked out from one angle around his right shoulder: his hand goes round on an arc (never past
    /// arm's reach, so the arm never stretches) and their body points out from the shoulder through the hand,
    /// trailing it a little like a whip, but never into the mat.
    public partial class GorillaFighter
    {
        private const float RagYank = 0.32f, RagToss = 0.22f;
        private static readonly float[] RagSwing = { 0.5f, 0.4f, 0.32f }; // faster each time (was 0.62, 0.5, 0.4: Preston found it weak)
        private static readonly float[] RagDamage = { 6f, 7f, 8f };
        /// How far past flat the hand goes at the bottom of a swing (so the body comes down onto the mat).
        private const float RagLow = 0.75f;

        private Vector3 ragPivot, ragAnkle0, ragRight, ragFace;
        private float ragReach, ragFwd, ragLen;
        private bool ragTossed;


        private void StartRagDoll()
        {
            var v = opponent;
            v.DropWeapon();
            v.GetHeld(this, lifted: true); // (lifted: their own feet and body pose stay out of it)
            // Limp: the dizzy pose, held still.
            if (v.anim.Has(v.moves.dizzyClip)) v.anim.Play(v.moves.dizzyClip, true, 1f);
            v.anim.Paused = true;
            anim.Play(anim.Has(moves.guardClip) ? moves.guardClip : "Idle", true, 1f);
            if (HammerDrawn) SetHammer(true, false);

            // Square on to the camera, so the slams go left and right across the screen, turned a little if the
            // ropes are too close on one side for them to land flat.
            Vector3 face = ToOpponent;
            if (Camera.main != null)
            {
                Vector3 c = Camera.main.transform.position - transform.position; c.y = 0f;
                if (c.sqrMagnitude > 1f) face = c.normalized;
            }
            if (flat) face = Vector3.back;
            var foot = v.Bone("LeftFoot") ?? v.Bone("LeftLeg");
            var head = v.Bone("Head") ?? v.Bone("Neck");
            ragLen = foot != null && head != null ? Mathf.Max(0.5f, (head.position - foot.position).magnitude + 0.1f * v.scale) : v.height * 0.9f;
            ragAnkle0 = foot != null ? foot.position : v.transform.position + Vector3.up * 0.1f;

            // His shoulder and reach, measured on his body as it stands now and carried round to the new facing.
            var sh = Bone("RightArm");
            var el = Bone("RightForeArm");
            var ha = Bone("RightHand");
            ragReach = sh != null && el != null && ha != null ? (sh.position - el.position).magnitude + (el.position - ha.position).magnitude : height * 0.3f;
            Vector3 shLocal = sh != null && body != null ? body.InverseTransformPoint(sh.position) : new Vector3(0.2f, height * 0.8f, 0f);
            ragFwd = ragReach * 0.35f;
            if (!flat)
            {
                for (int i = 0; i <= 6; i++)
                {
                    float deg = (i % 2 == 1 ? 1f : -1f) * ((i + 1) / 2) * 15f;
                    Vector3 f = Quaternion.AngleAxis(deg, Vector3.up) * face;
                    if (RagRoom(f, shLocal)) { face = f; break; }
                }
            }
            ragFace = face;
            ragRight = Vector3.Cross(Vector3.up, face);
            if (body != null) { body.localPosition = Vector3.zero; body.rotation = Quaternion.LookRotation(face); }
            ragPivot = body != null ? body.TransformPoint(shLocal) : transform.position + Vector3.up * height * 0.8f;
            ragTossed = false;
            wildCount = 0;
            wildDir = face;
            Hitstop(0.06f); // gotcha
        }

        /// True if, facing f, they'd land flat inside the ropes on both sides.
        private bool RagRoom(Vector3 f, Vector3 shLocal)
        {
            Vector3 right = Vector3.Cross(Vector3.up, f);
            Vector3 pivot = transform.position + Quaternion.LookRotation(f) * shLocal;
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 far = pivot + right * s * (ragReach + ragLen) + f * ragFwd;
                far.y = 0f;
                if ((ClampToArena(far) - far).sqrMagnitude > 0.01f) return false;
            }
            return true;
        }

        private float RagRadius => Mathf.Sqrt(Mathf.Max(0.01f, ragReach * ragReach * 0.93f * 0.93f - ragFwd * ragFwd));

        /// His hand at angle a around the shoulder (0: straight out to his right, pi: to his left).
        private Vector3 RagHand(float a) =>
            ragPivot + ragFace * ragFwd + (ragRight * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * RagRadius;

        /// Which way their body points (ankle to head) for angle b, kept off the mat when the hand is at hand.
        private Vector3 RagBody(float b, Vector3 hand)
        {
            return OffFloor(ragRight * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b), hand, ragRight);
        }

        private void RunRagDoll(float t)
        {
            var v = opponent;
            if (v == null || v.heldBy != this) { EndWild(); return; }
            v.anim.Paused = true;
            float right = -RagLow, left = Mathf.PI + RagLow;
            Vector3 hand, along;
            float torso; // his chest turns a little after the hand

            if (t < RagYank)
            {
                // Yanked off their feet: the hand pulls the ankle out to his right, the body topples over onto the mat.
                float k = Mathf.SmoothStep(0f, 1f, t / RagYank);
                hand = Vector3.Lerp(ragAnkle0, RagHand(right), k);
                Vector3 to = FloorDir(RagHand(right), 1f);
                along = Vector3.Slerp(Vector3.up, to, k * k);
                along = OffFloor(along, hand, ragRight);
                torso = -12f * k;
            }
            else
            {
                float u = t - RagYank;
                int n = 0;
                while (n < RagSwing.Length && u > RagSwing[n]) { u -= RagSwing[n]; n++; }
                if (n < RagSwing.Length)
                {
                    float from = n % 2 == 0 ? right : left, to = n % 2 == 0 ? left : right;
                    float k = Mathf.Clamp01(u / RagSwing[n]);
                    float e = k * k * (1.6f - 0.6f * k); // slow up, fast down
                    float a = Mathf.Lerp(from, to, e);
                    // The body trails the hand over the top and catches up at the bottom: a whip.
                    float lag = Mathf.Sin(Mathf.PI * Mathf.Min(1f, e * 1.15f)) * 0.45f * Mathf.Sign(to - from);
                    hand = RagHand(a);
                    along = RagBody(a - lag, hand);
                    // Into the mat at the end: head and shoulders down flat on it, legs up in his hand.
                    along = Vector3.Slerp(along, FloorDir(hand, Mathf.Sign(Mathf.Cos(to))), Mathf.SmoothStep(0f, 1f, (e - 0.8f) / 0.2f));
                    torso = Mathf.Cos(a) * -12f;
                }
                else
                {
                    // Lying on his left after the third: hauled up off the mat and flung away, tumbling.
                    float k = Mathf.Clamp01((u - 0.12f) / RagToss);
                    if (k < 1f)
                    {
                        float a = Mathf.Lerp(left, Mathf.PI * 0.7f, k * k);
                        hand = RagHand(a);
                        along = Vector3.Slerp(FloorDir(hand, -1f), RagBody(a + 0.3f * k, hand), Mathf.SmoothStep(0f, 1f, k));
                        torso = 20f;
                    }
                    else
                    {
                        if (!ragTossed)
                        {
                            ragTossed = true;
                            float a = Mathf.PI * 0.7f;
                            ragFlyFrom = RagHand(a);
                            ragFlyAlong = RagBody(a + 0.3f, ragFlyFrom);
                        }
                        float f = Mathf.Clamp01((u - 0.12f - RagToss) / RagFly);
                        Vector3 outward = -ragRight;
                        Vector3 land = new Vector3(ragFlyFrom.x, transform.position.y + 0.12f * v.scale, ragFlyFrom.z) + outward * 1.3f * v.scale;
                        hand = Vector3.Lerp(ragFlyFrom, land, f) + Vector3.up * 0.9f * v.scale * 4f * f * (1f - f);
                        // Head over heels once, landing flat with the head away from him.
                        float ang0 = Mathf.Atan2(ragFlyAlong.y, Vector3.Dot(ragFlyAlong, outward));
                        float ang = Mathf.Lerp(ang0, -2f * Mathf.PI, Mathf.SmoothStep(0f, 1f, f));
                        along = OffFloor(outward * Mathf.Cos(ang) + Vector3.up * Mathf.Sin(ang), hand, outward);
                        torso = 20f * (1f - f);
                        if (pose != null) pose.holdRight = Mathf.Clamp01(1f - f * 6f);
                        if (body != null) body.rotation = Quaternion.LookRotation(Quaternion.AngleAxis(torso, Vector3.up) * ragFace);
                        RagPlace(v, hand, along);
                        if (f >= 1f) RagLand();
                        return;
                    }
                }
                // A slam each time a swing ends.
                while (wildCount < Mathf.Min(n, RagSwing.Length))
                {
                    int i = wildCount;
                    float side = i % 2 == 0 ? left : right;
                    Vector3 headAt = RagHand(side) + FloorDir(RagHand(side), Mathf.Sign(Mathf.Cos(side))) * ragLen;
                    headAt.y = transform.position.y;
                    WildDamage(RagDamage[i], headAt);
                    // A hard stop on each impact, and the mat takes it: a crack, dust, a heavy thud and the camera shaking.
                    v.Hitstop(0.11f + 0.03f * i);
                    Hitstop(0.11f + 0.03f * i);
                    float size = 0.8f + 0.25f * i;
                    GorillaSuperFx.Crater(headAt, size * 0.7f);
                    SuperImpact?.Invoke(this, headAt, size, new Color(0.7f, 0.64f, 0.56f));
                    if (i == RagSwing.Length - 1) Grappled?.Invoke(this, "RAG DOLL SLAM!", headAt + Vector3.up * 0.3f, false);
                }
            }

            // Never past arm's reach from where his shoulder really is (it turns with his chest): the arm never
            // stretches and the ankle is always in the hand.
            var shoulder = Bone("RightArm");
            if (shoulder != null)
            {
                Vector3 off = hand - shoulder.position;
                float most = ragReach * 0.95f;
                if (off.magnitude > most) { hand = shoulder.position + off.normalized * most; along = OffFloor(along, hand, ragRight); }
            }
            // His hand on the ankle (right hand only), elbow out.
            if (body != null) body.rotation = Quaternion.LookRotation(Quaternion.AngleAxis(torso, Vector3.up) * ragFace);
            if (pose != null)
            {
                pose.holding = null;
                pose.swap = 1f;
                pose.rightAt = GorillaBody.Anchor.On(transform, hand);
                pose.holdRight = Mathf.Clamp01(t / 0.12f);
                pose.elbowsOut = ragRight * 0.3f + Vector3.up * 0.2f;
            }
                        // At the grab their ankle comes up off the mat into his hand (he can't reach the floor).
            Vector3 ankle = hand;
            if (t < RagYank * 0.6f)
            {
                ankle = Vector3.Lerp(ragAnkle0, hand, Mathf.SmoothStep(0f, 1f, t / (RagYank * 0.6f)));
                along = OffFloor(along, ankle, ragRight);
            }
            RagPlace(v, ankle, along);
        }

        private const float RagFly = 0.5f;
        private Vector3 ragFlyFrom, ragFlyAlong;

        /// Straight from the hand down to the mat on one side (1: his right, -1: his left).
        private Vector3 FloorDir(Vector3 hand, float side)
        {
            float y = Mathf.Clamp((transform.position.y + 0.12f * opponent.scale - hand.y) / ragLen, -0.95f, 0.2f);
            return ragRight * side * Mathf.Sqrt(1f - y * y) + Vector3.up * y;
        }

        /// d turned up off the floor, if their head (ragLen from ankle along d) would be under it.
        private Vector3 OffFloor(Vector3 d, Vector3 ankle, Vector3 sideways)
        {
            float lowest = (transform.position.y + 0.1f * opponent.scale - ankle.y) / ragLen;
            if (d.y >= lowest) return d;
            float y = Mathf.Clamp(lowest, -1f, 1f);
            float side = Vector3.Dot(d, sideways) >= 0f ? 1f : -1f;
            return sideways * side * Mathf.Sqrt(1f - y * y) + Vector3.up * y;
        }

        /// Their ankle at ankle, their body (ankle to head, as it really is in their pose) along d, facing the camera.
        private void RagPlace(GorillaFighter v, Vector3 ankle, Vector3 d)
        {
            if (v.body == null) return;
            Vector3 fwd = Vector3.ProjectOnPlane(ragFace, d);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(Vector3.up, d);
            v.body.rotation = Quaternion.LookRotation(fwd.normalized, d);
            var foot = v.Bone("LeftFoot") ?? v.Bone("LeftLeg");
            var head = v.Bone("Head") ?? v.Bone("Neck");
            if (foot != null && head != null)
            {
                // The pose isn't dead straight: turn it so the real ankle-to-head line is the one that points along d.
                Vector3 real = head.position - foot.position;
                if (real.sqrMagnitude > 1e-4f) v.body.rotation = Quaternion.FromToRotation(real, d) * v.body.rotation;
            }
            if (foot != null) v.body.position += ankle - foot.position;
        }

        /// Down on the mat: lying on their back where their body landed, then up again as usual (or out).
        private void RagLand()
        {
            var v = opponent;
            var hips = v.Bone("Hips");
            var head = v.Bone("Head");
            Vector3 hipsWas = hips != null ? hips.position : v.transform.position;
            Vector3 feet = hips != null && head != null ? hips.position - head.position : ragRight;
            feet.y = 0f;
            Quaternion turn = Quaternion.LookRotation(feet.sqrMagnitude > 1e-4f ? feet.normalized : ragRight);
            v.transform.position = ClampToArena(new Vector3(hipsWas.x, 0f, hipsWas.z));
            v.anim.Paused = false;
            v.LieOnBack(0f);
            Settle(v, hipsWas, turn);
            GrabHurt(v, 3f, null, hipsWas, true);
            LeaveLying(v);
            EndWild();
        }
    }
}
