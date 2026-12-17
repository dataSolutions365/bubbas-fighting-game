using UnityEngine;

namespace Bubba.Gorilla
{
    /// Big Daddy (Intaragias): he roars for his dad, and a T. rex three and a half times his size stomps in from
    /// behind him (from off the side of the picture), past him, stops over the one on the mat, roars, lunges down
    /// and swallows them whole ("GULP!", no gore), lifts his head, turns and stomps back out the way he came.
    /// The giant stands on his own feet: he's posed from Intaragias's own clips (sampled onto the copy, always
    /// upright) plus a stomping walk done here, never from whatever pose Intaragias is in (Preston saw him on his
    /// back with his feet in the air when the copied pose was a knocked-down one).
    public partial class GorillaFinisher
    {
        private const float BDAppear = 0.4f, BDStop = 1.75f, BDRoarEnd = 2.25f, BDBite = 2.5f, BDHold = 2.9f, BDGulp = 3.05f,
                            BDTurn = 3.3f, BDOut = 3.5f, BDEnd = 4.9f, BDSize = 3.6f;
        private AnimationClip bdIdle, bdRoar;
        private Transform bdSpine, bdNeck, bdJaw, bdHips;
        private Transform[] bdLegs;
        private Vector3 bdStart, bdStand, bdFace, bdMouth, bdFar;
        private Light bdLamp;
        private float bdStep = -1f, bdBump;

        private void RunBigDaddy(float t)
        {
            if (step == 0 && t > BDAppear)
            {
                step = 1;
                // Preston's T-Rex if it's there (GorillaFinisherTRex.cs), else a giant copy of Intaragias.
                if (MakeTRex()) BeginBigDaddy(trex.gameObject);
                else MakeGiant("Big Daddy", BDSize);
                winner?.Announce("THE GROUND SHAKES...");
            }
            if (step == 1 && t > BDGulp)
            {
                step = 2;
                // Gone down his throat. A puff of dust from his jaws, nothing else.
                Hide();
                Burst(bdMouth, 30, Color.white, Dust, 3f, 0.3f, 0.3f, false, 0.7f);
                winner?.Announce("GULP!");
            }
        }

        private Transform GiantBone(string n)
        {
            if (giant == null) return null;
            foreach (var tr in giant.GetComponentsInChildren<Transform>()) if (tr.name == n) return tr;
            return null;
        }

        /// Called once the copy is made: its clips, its bones, and its path.
        private void BeginBigDaddy(GameObject go)
        {
            var a = winner != null ? winner.anim : null;
            bdIdle = a != null ? (a.Clip("Idle") ?? a.Clip("BoxIdle")) : null;
            bdRoar = a != null ? a.Clip("RoarMutant") : null;
            bdHips = GiantBone("Hips"); bdSpine = GiantBone("Spine"); bdNeck = GiantBone("Neck"); bdJaw = GiantBone("Jaw") ?? GiantBone("Head");
            bdLegs = new[] { GiantBone("LeftUpLeg"), GiantBone("RightUpLeg"), GiantBone("LeftFoot"), GiantBone("RightFoot") };
            // The picture is from the side (BigDaddyShot): he comes in from behind Intaragias, out of the frame,
            // passing on the far side of him, and stops beside and a little behind the one on the mat, facing them.
            Vector3 camSide = CamSide();
            bdFar = -camSide;
            float big = winner != null ? winner.scale : 1f;
            Vector3 from = winner != null ? new Vector3(winner.transform.position.x, 0f, winner.transform.position.z) : spot - away * 3f;
            bdStart = from - away * 15f * big + bdFar * 6f * big;
            float reach = winner != null ? winner.height * BDSize * 0.36f : 4f;
            Vector3 dir = (bdFar - away * 0.45f).normalized;
            bdStand = new Vector3(spot.x, 0f, spot.z) + dir * reach;
            bdFace = -dir;
            bdStep = -1f; bdBump = 0f;
            var lampGo = new GameObject("Big Daddy light");
            made.Add(lampGo);
            bdLamp = lampGo.AddComponent<Light>();
            bdLamp.type = LightType.Point; bdLamp.range = 40f; bdLamp.intensity = 2.2f; bdLamp.color = new Color(1f, 0.9f, 0.8f);
        }

        /// The side of the fight the camera is on (flat, across the line between them).
        private Vector3 CamSide()
        {
            Vector3 side = Vector3.Cross(Vector3.up, away);
            if (Vector3.Dot(side, -behind) < 0f) side = -side;
            return side;
        }

        private static float Ease(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - a) / Mathf.Max(0.001f, b - a)));

        private void PlaceBigDaddy(float t)
        {
            if (giant == null || winner == null) return;
            float giantH = winner.height * BDSize;
            // Where he is and which way he faces: walking in, standing over them, turning, walking out.
            Vector3 pos, face;
            float walk;     // stride phase while walking (radians), or -1 standing
            if (t < BDStop)
            {
                float k = Mathf.Clamp01((t - BDAppear) / (BDStop - BDAppear));
                float e = Mathf.Lerp(k, 1f - (1f - k) * (1f - k), 0.4f); // steady, slowing a little at the end
                pos = Vector3.Lerp(bdStart, bdStand, e);
                Vector3 path = (bdStand - bdStart).normalized;
                face = Vector3.Slerp(path, bdFace, Ease(BDStop - 0.35f, BDStop, t)).normalized;
                walk = (t - BDAppear) * 2f * Mathf.PI * 1.5f; // three steps a second
            }
            else if (t < BDTurn)
            {
                pos = bdStand; face = bdFace; walk = -1f;
            }
            else
            {
                Vector3 back = (bdStart - bdStand).normalized;
                face = Vector3.Slerp(bdFace, back, Ease(BDTurn, BDOut, t)).normalized;
                float k = Mathf.Clamp01((t - BDOut) / (BDEnd - BDOut));
                pos = Vector3.Lerp(bdStand, bdStart, k * k * 0.4f + k * 0.6f);
                walk = t > BDOut - 0.1f ? (t - BDOut + 0.1f) * 2f * Mathf.PI * 1.5f : -1f;
            }
            pos.y = 0f;
            giant.rotation = Quaternion.LookRotation(face);
            giant.position = pos;

            // His pose: standing, roaring (mouth wide) from the clip, holding it wide as he lunges, then shut.
            var go = giant.gameObject;
            if (t > BDStop - 0.1f && t < BDRoarEnd && bdRoar != null)
            {
                float k = Mathf.Clamp01((t - (BDStop - 0.1f)) / (BDRoarEnd - BDStop + 0.1f));
                bdRoar.SampleAnimation(go, bdRoar.length * Mathf.Lerp(0.05f, 0.5f, k));
            }
            else
            {
                // The lunge starts from his plain stance (the roar clip throws him back), with the mouth still wide
                // from the roar until it snaps shut on them.
                Quaternion jawOpen = Quaternion.identity;
                bool holdJaw = t >= BDRoarEnd && t < BDBite && bdRoar != null && bdJaw != null;
                if (holdJaw) { bdRoar.SampleAnimation(go, bdRoar.length * 0.5f); jawOpen = bdJaw.localRotation; }
                if (bdIdle != null) bdIdle.SampleAnimation(go, (t * 0.8f) % Mathf.Max(0.01f, bdIdle.length));
                if (holdJaw) bdJaw.localRotation = jawOpen;
            }
            giant.rotation = Quaternion.LookRotation(face);
            giant.position = pos;

            Vector3 right = Vector3.Cross(Vector3.up, face);
            // The stomp: legs swinging, body rising and dropping, dust and a jolt on each footfall.

            if (walk >= 0f)
            {
                float s = Mathf.Sin(walk);
                if (bdLegs[0] != null) bdLegs[0].rotation = Quaternion.AngleAxis(26f * s, right) * bdLegs[0].rotation;
                if (bdLegs[1] != null) bdLegs[1].rotation = Quaternion.AngleAxis(-26f * s, right) * bdLegs[1].rotation;
                if (bdSpine != null) bdSpine.rotation = Quaternion.AngleAxis(4f * Mathf.Sin(walk * 2f), right) * Quaternion.AngleAxis(5f * s, Vector3.up) * bdSpine.rotation;
                int stepNo = Mathf.FloorToInt(walk / Mathf.PI + 0.5f);
                if (stepNo != (int)bdStep)
                {
                    bdStep = stepNo;
                    var foot = bdLegs[2 + (stepNo & 1)];
                    Vector3 at = foot != null ? new Vector3(foot.position.x, 0.05f, foot.position.z) : pos;
                    GorillaSuperFx.Ring(at, Dust, 1.6f, 0.45f);
                    Burst(at + Vector3.up * 0.2f, 14, Dust, new Color(0.4f, 0.36f, 0.3f), 2.5f, 0.35f, 0.2f, false, 0.8f);
                    bdBump = 1f;
                }
            }
            bdBump = Mathf.MoveTowards(bdBump, 0f, Time.deltaTime * 5f);
            // Standing on the floor: the lower foot on the mat (the clip's own hips height varies, and the copy's
            // origin isn't at his soles), so he never floats or sinks.
            float lowest = float.MaxValue;
            for (int i = 2; i < 4; i++) if (bdLegs[i] != null) lowest = Mathf.Min(lowest, bdLegs[i].position.y);
            foreach (var n in new[] { "LeftToeBase", "RightToeBase" }) { var toe = GiantBone(n); if (toe != null) lowest = Mathf.Min(lowest, toe.position.y); }
            if (lowest < float.MaxValue) giant.position += Vector3.up * (0.025f * giantH - lowest);

            // The lunge: his body tips forward from the hips and his head comes down onto them; then back up,
            // with a gulp of the neck.
            float lunge = Ease(BDRoarEnd, BDBite, t) * (1f - Ease(BDGulp + 0.05f, BDTurn, t));
            if (lunge > 0f)
            {
                // Bending forward: a turn round his right side (from his stance, not the roar, which leans him back).
                if (bdSpine != null) bdSpine.rotation = Quaternion.AngleAxis(45f * lunge, right) * bdSpine.rotation;
                var sp1 = GiantBone("Spine1"); if (sp1 != null) sp1.rotation = Quaternion.AngleAxis(25f * lunge, right) * sp1.rotation;
                if (bdNeck != null) bdNeck.rotation = Quaternion.AngleAxis(15f * lunge, right) * bdNeck.rotation;
            }
            if (bdNeck != null && t > BDGulp && t < BDTurn + 0.1f)
                bdNeck.rotation = Quaternion.AngleAxis(-10f * Mathf.Sin((t - BDGulp) * 18f) * (1f - Ease(BDGulp, BDTurn + 0.1f, t)), right) * bdNeck.rotation;
            bdMouth = bdJaw != null ? bdJaw.position + face * 0.13f * giantH : pos + face * 0.4f * giantH + Vector3.up * 0.6f * giantH;
            // Reach the rest of the way to them with the whole body (only while lunging, so he stands on the floor otherwise).
            Vector3 target = new Vector3(spot.x, victim != null ? victim.height * 0.45f * S : 0.8f, spot.z);
            if (lunge > 0f && t < BDGulp + 0.1f)
            {
                Vector3 fix = (target - bdMouth) * lunge;
                fix.y = Mathf.Max(fix.y, -0.08f * giantH);
                giant.position += fix;
                bdMouth += fix;
            }
            if (bdLamp != null) bdLamp.transform.position = giant.position + CamSide() * 0.6f * giantH + Vector3.up * 0.8f * giantH + face * 0.2f * giantH;
        }

        /// The one on the mat: lifted up into his jaws as they close.
        private Vector3 BigDaddyLift(float t)
        {
            if (t < BDBite - 0.1f || t > BDGulp + 0.05f || (giant == null && trex == null)) return Vector3.zero;
            // Caught by the middle in its jaws (just on the camera's side of them, so they stay in sight), then
            // held up in the air as it lifts its head, until the gulp.
            float k = Ease(BDBite - 0.1f, BDBite, t);
            // With the T-Rex: hung from the front of its snout on the camera's side, not inside its head.
            Vector3 held = trex != null ? Vector3.Lerp(HeadTip(), JawTip(), 0.6f) + CamSide() * 0.35f * S - Vector3.up * 0.3f * S : bdMouth;
            return (held - Chest) * k;
        }

        /// A wide shot from the side, low, the whole giant and them in it: he comes in from one side, stands over
        /// them, and leaves the way he came. Each footfall jolts it.
        private void BigDaddyShot(float t)
        {
            if (winner == null || t < BDAppear || t > BDEnd) { HasShot = false; return; }
            Vector3 side = CamSide();
            var cam = Camera.main;
            float half = cam != null ? Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) : Mathf.Tan(19f * Mathf.Deg2Rad);
            float narrow = cam != null ? Mathf.Clamp(1.6f / Mathf.Max(0.1f, cam.aspect), 1f, 1.8f) : 1f;
            float giantH = winner.height * BDSize * 1.05f;
            Vector3 floor = new Vector3(spot.x, 0f, spot.z);
            Vector3 mid = Vector3.Lerp(floor, bdStand, 0.45f) - away * 1f * winner.scale;
            // While it holds them up in its jaws: higher and a little wider, so its head and them stay in the picture.
            float hold = trex != null ? Ease(BDBite, BDHold, t) * (1f - Ease(BDGulp, BDTurn, t)) : 0f;
            float dist = giantH * 0.58f / half * narrow * (1f + 0.18f * hold);
            ShotPos = mid + side * dist + Vector3.up * (1.4f + bdBump * 0.25f + giantH * 0.12f * hold);
            ShotLook = mid + Vector3.up * (giantH * (0.42f + 0.14f * hold) + bdBump * 0.15f);
            HasShot = true;
        }
    }
}
