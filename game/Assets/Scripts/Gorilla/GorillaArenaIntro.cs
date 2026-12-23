using UnityEngine;

namespace Bubba.Gorilla
{
    /// What the intro film (Bubba.Intro.IntroCinematic) borrows from the arena: the stage, the fighters
    /// built exactly as in a fight, and the hit sparks and flashes. The intro turns the arena component
    /// off (no select screen, no HUD, no fight camera) and runs everything itself.
    public partial class GorillaArena
    {
        /// The intro's stage and effects. Valid after Awake.
        public GorillaStage IntroStage => stage;
        public GorillaImpact IntroImpact
        {
            get
            {
                if (impact == null) impact = gameObject.AddComponent<GorillaImpact>();
                return impact;
            }
        }

        /// Swaps to another arena (ring, street, fire...).
        public void IntroArena(ArenaKind kind)
        {
            arenaPick = kind;
            BuildArena();
            foreach (var i in stage.items) if (i != null) Destroy(i.gameObject);
            stage.items.Clear();
        }

        /// Builds one fighter from the roster, the same way a fight does, with the hit effects hooked up.
        /// It can't be knocked out, so the film never ends early.
        public GorillaFighter IntroFighter(int rosterIndex, Vector3 at)
        {
            var def = roster[Mathf.Clamp(rosterIndex, 0, roster.Length - 1)];
            var f = BuildGorilla(def, def.displayName, at, Color.white);
            if (f == null) return null;
            f.moves.maxHealth = 100000f;
            f.arenaHalfWidth = 40f;
            f.GotHit += (victim, dmg, blocked) =>
            {
                var foe = victim.opponent;
                var limb = foe != null && foe.Current != null && foe.Current.limb != "" && foe.Current.weaponReach <= 0f ? foe.Bone(foe.Current.limb) : victim.Bone("Spine1");
                Vector3 hitAt = limb != null ? limb.position : victim.transform.position + Vector3.up;
                Vector3 dir = foe != null ? victim.transform.position - foe.transform.position : -victim.Forward;
                dir.y = 0f;
                impact.Hit(hitAt, dmg, blocked, GorillaImpact.KindOf(foe), victim.SwordOut);
                impact.Sparks(hitAt, dir, dmg, blocked);
                flashUntil[victim] = GorillaClock.time + (blocked ? 0.1f : 0.16f);
                flashPower[victim] = Mathf.Clamp(dmg / 12f, 0.35f, 1f);
                flashBlocked[victim] = blocked;
            };
            f.Swung += (who, m) => impact.Whoosh(m.damage / 5f * (who.impact > 1.5f ? 1.4f : 1f), m.limb == "SwordTip");
            f.SuperImpact += (who, p, size, color) => { impact.Slam(p); impact.Boom(); impact.DustRing(p, size); impact.Crash(); };
            f.Stomped += (who, p, big) => { impact.Slam(p); impact.DustRing(p, big ? 1.6f : 1f); };
            f.Pounded += who => { impact.Slam(who.transform.position); Shockwave(who.transform.position); };
            f.Bit += (who, p) => impact.Bite(p);
            f.WildHit += (p, n) => impact.Hit(p, 6f, false);
            f.Grappled += (who, text, p, slam) => { if (slam) { impact.Slam(p); Shockwave(p); } else impact.Hit(p, 5f, false); };
            f.ResetFighter(at);
            return f;
        }

        /// The white hit flash on the fighters' bodies. Call once a frame.
        public void IntroTick() => UpdateFlashes();
    }
}
