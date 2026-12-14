using UnityEngine;

namespace Bubba.Gorilla
{
    /// FINISH THEM: when the player lands the last knockout of the fight, the loser is left standing, dazed, for a
    /// few seconds. Press any attack and the winner's finisher plays (Jacke's tommy gun, Metal Zinc's giant stomp...).
    /// Do nothing and they just fall. The computer, when it wins, always finishes (as before).
    public partial class GorillaArena
    {
        private int finishState;     // 0 fighting, 1 waiting for the player, 2 done
        private float finishUntil;
        private const float FinishWindow = 4f;

        /// Runs before the fighters move. May swallow the player's attack press: that press is the finisher.
        private void FinishThemTick(ref GorillaCommand keys)
        {
            if (player == null || rival == null) return;
            var kind = GorillaFinisher.For(player);
            if (finishState == 0)
            {
                bool lastOne = rivalMate == null || rivalMate.IsKO;
                rival.spareAtZero = lastOne && kind != null && !player.IsKO;
                if (!rival.Spared) return;
                finishState = 1;
                finishUntil = Time.time + FinishWindow;
                rival.Daze(FinishWindow + 1f);
                banner = touch.Active ? "FINISH THEM! TAP PUNCH" : "FINISH THEM! PRESS J";
                bannerUntil = finishUntil;
                hitFlashUntil = Time.time + 0.3f;
                shakeSize = 0.1f;
            }
            if (finishState != 1) return;
            bool go = keys.AnyAttack && !player.IsKO;
            bool late = Time.time >= finishUntil || player.IsKO;
            keys = GorillaCommand.None; // no swinging at them while they stand there: the press is the finisher
            if (!go && !late) return;
            finishState = 2;
            bannerUntil = Time.time;
            // The tommy gun's draw takes a second: they stay on their feet, dazed, until the first shots hit them.
            rival.KnockOut(fall: !(go && kind == GorillaFinisher.Kind.TommyGun));
            hitFlashUntil = Time.time + 0.5f;
            shakeSize = 0.16f;
            if (slowMo != null) StopCoroutine(slowMo);
            slowMo = StartCoroutine(go && kind != null ? FinisherSlowMotion(rival, player, kind.Value) : KnockoutSlowMotion());
        }

        /// A new round or fight: nobody is waiting to be finished.
        private void ResetFinishThem()
        {
            finishState = 0;
            if (rival != null) rival.spareAtZero = false;
        }
    }
}
