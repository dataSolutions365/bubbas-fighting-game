using UnityEngine;

namespace Bubba.Gorilla
{
    /// Intaragias's SUPER! "King of the Jaws" (our idea, first version, not yet picked by Preston), filmed like a
    /// movie in the arena: he lunges and snaps them up in his jaws, shakes them side to side like a toy, tosses them
    /// high into the sky, leaps up after them, and stomps them down into a huge crater with a roar.
    /// (It replaced Meteor Stomp, which is still here, unused.)
    public partial class GorillaFighter
    {
        private const float JwLunge = 0.35f, JwBite = 0.7f, JwShakeEnd = 2.3f, JwToss = 2.45f, JwLeap = 3.0f, JwPeak = 3.6f,
            JwStomp = 4.15f, JwRoar = 4.6f, JwEnd = 6.2f;

        private int jwShot = -1;
        private Vector3 jwFwd, jwSide, jwThem;
        private bool jwBit, jwTossed, jwStomped;

        private void RunJawsSuper()
        {
            if (ShowingOff()) { KeepDown(); return; }
            float t = moveElapsed - wildAt;
            var o = opponent;
            if (Fresh2())
            {
                jwThem = o.transform.position; jwThem.y = 0f;
                Vector3 d = jwThem - transform.position; d.y = 0f;
                jwFwd = d.sqrMagnitude > 1e-4f ? d.normalized : Forward;
                jwSide = Vector3.Cross(Vector3.up, jwFwd);
                jwShot = -1; jwBit = jwTossed = jwStomped = false;
                anim.Play(Clip("Roar", "Taunt", "Idle"), false, 1.2f);
                Said?.Invoke(this, "ROOOAR!");
            }
            Vector3 home = superBase;
            float gap = 1.6f * scale + o.height * 0.45f; // snout to them, not inside them (big opponents too)
            Vector3 mouth() { var head = Bone("Head"); return head != null ? head.position + jwFwd * 0.5f * scale : transform.position + jwFwd * 1.4f * scale + Vector3.up * height * 0.85f; }
            if (t < JwBite)
            {
                // The lunge.
                float k = Mathf.Clamp01((t - JwLunge) / (JwBite - JwLunge));
                Vector3 me = Vector3.Lerp(home, jwThem - jwFwd * gap, k * k);
                transform.position = new Vector3(me.x, home.y, me.z);
                if (body != null) body.rotation = Quaternion.LookRotation(jwFwd);
                if (t > JwLunge && anim.CurrentClip != Clip("Bite", "Headbutt", "PowerPunch")) anim.Play(Clip("Bite", "Headbutt", "PowerPunch"), false, 1.3f);
                StPlace(jwThem, Quaternion.LookRotation(-jwFwd));
                JwShot(1, Vector3.Lerp(home, jwThem, 0.5f) - jwSide * 6f + Vector3.up * 1.6f, Vector3.Lerp(home, jwThem, 0.6f) + Vector3.up * 1.4f, 50f);
                return;
            }
            if (!jwBit)
            {
                jwBit = true;
                Vector3 at = mouth();
                WildDamage(3f, at);
                GorillaSuperFx.Flash(at, Color.white, 2.2f, 0.2f);
                SuperImpact?.Invoke(this, at, 1.2f, new Color(0.6f, 1f, 0.4f));
                Hitstop(0.1f);
                o.anim.Play(o.anim.Has("Thrown") ? "Thrown" : "HitHead", false, 0.8f);
                Said?.Invoke(this, "CHOMP!");
            }
            Vector3 stand = jwThem - jwFwd * gap;
            if (t < JwToss)
            {
                // Shaken side to side, held in his jaws.
                transform.position = new Vector3(stand.x, home.y, stand.z);
                float shake = Mathf.Sin((t - JwBite) * 18f);
                if (body != null) body.rotation = Quaternion.LookRotation(jwFwd) * Quaternion.Euler(0f, shake * 25f, shake * 6f);
                if (anim.CurrentClip != Clip("Roar", "Taunt", "Idle")) anim.Play(Clip("Roar", "Taunt", "Idle"), true, 1.6f);
                Vector3 m = mouth();
                StPlace(m - Vector3.up * o.height * 0.55f + jwFwd * o.height * 0.28f + jwSide * shake * 0.5f, Quaternion.LookRotation(jwSide * Mathf.Sign(shake + 0.001f)) * Quaternion.Euler(0f, 0f, 70f * shake));
                if (Mathf.Abs(shake) > 0.98f && Random.value < 0.25f) WildDamage(0.6f, m);
                JwShot(2, stand + jwFwd * 4.5f * scale + jwSide * 1.2f + Vector3.up * height * 0.75f, m, 55f);
                return;
            }
            // Tossed high, he leaps up after them; then the stomp.
            float up = t - JwToss;
            Vector3 v;
            if (!jwTossed) { jwTossed = true; o.anim.Play(o.anim.Has("Thrown") ? "Thrown" : "HitHead", false, 1.1f); Said?.Invoke(this, "UP YOU GO!"); }
            if (t < JwPeak) v = jwThem + Vector3.up * (height + 14f * (1f - (1f - up / (JwPeak - JwToss)) * (1f - up / (JwPeak - JwToss))));
            else if (t < JwStomp) { float k = (t - JwPeak) / (JwStomp - JwPeak); v = jwThem + Vector3.up * Mathf.Lerp(height + 14f, 0f, k * k); }
            else v = jwThem;
            Quaternion vr = Quaternion.LookRotation(-jwFwd) * Quaternion.Euler(t < JwStomp ? -300f * up : -90f, 0f, 0f);
            // Him: crouch, leap, come down on them feet first.
            Vector3 me2 = stand;
            float lift = 0f;
            if (t >= JwLeap && t < JwStomp)
            {
                float k = (t - JwLeap) / (JwStomp - JwLeap);
                me2 = Vector3.Lerp(stand, jwThem - jwFwd * 0.3f, k);
                lift = Mathf.Sin(k * Mathf.PI) * 9f + Mathf.Max(0f, v.y - 9f) * k * 0.5f;
                if (anim.CurrentClip != Clip("Jump", "JumpAttack", "HammerSmash")) anim.Play(Clip("Jump", "JumpAttack", "HammerSmash"), false, 1f);
            }
            else if (t >= JwStomp)
            {
                // Feet on them for the impact, then a hop back off to stand over them and roar.
                float k = Mathf.SmoothStep(0f, 1f, (t - JwStomp - 0.2f) / 0.35f);
                me2 = Vector3.Lerp(jwThem - jwFwd * 0.3f, jwThem - jwFwd * gap, k);
                lift = Mathf.Sin(k * Mathf.PI) * 0.8f + (1f - k) * o.height * 0.12f;
            }
            transform.position = new Vector3(me2.x, home.y, me2.z);
            Lift(lift);
            if (body != null) body.rotation = Quaternion.LookRotation(jwFwd);
            if (t >= JwStomp && !jwStomped)
            {
                jwStomped = true;
                Impact(jwThem, 3.6f);
                WildDamage(6f, jwThem + Vector3.up * 0.5f);
                SuperImpact?.Invoke(this, jwThem, 3.2f, new Color(0.6f, 1f, 0.4f));
                LieFlat(o);
                Said?.Invoke(this, "STOMPED!");
                anim.Play(Clip("Roar", "Taunt", "Idle"), false, 1f);
            }
            if (t >= JwStomp + 1.2f && anim.CurrentClip != Clip("FightIdle", "Idle")) anim.Play(Clip("FightIdle", "Idle"), true, 1f); // feet on the floor for the end
            StPlace(v, t >= JwStomp ? Quaternion.LookRotation(-jwFwd) : vr);
            // Shots: low, looking up as they fly; from above as he comes down; wide on the crater and the roar.
            if (t < JwLeap) JwShot(3, jwThem - jwFwd * 7f + jwSide * 2f + Vector3.up * 0.6f, v, 60f);
            else if (t < JwStomp) JwShot(4, jwThem + jwSide * 9f + Vector3.up * 7f, Vector3.Lerp(v, transform.position + Vector3.up * lift, 0.5f), 60f);
            else JwShot(5, jwThem - jwSide * 8f - jwFwd * 2f + Vector3.up * 2f, jwThem + Vector3.up * height * 0.6f, 52f);
            if (t < JwEnd) return;
            HasSuperShot = false;
            Finish(8f);
            KeepDown();
        }

        private void JwShot(int id, Vector3 pos, Vector3 look, float fov)
        {
            if (id != jwShot) { jwShot = id; MovieShotId++; }
            HasSuperShot = true;
            SuperShotPos = pos; SuperShotLook = look; SuperShotFov = fov;
            SuperFocus = look;
        }
    }
}
