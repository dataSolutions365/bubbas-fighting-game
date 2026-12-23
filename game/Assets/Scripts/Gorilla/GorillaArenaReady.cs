using UnityEngine;

namespace Bubba.Gorilla
{
    /// READY... FIGHT! (ROUND 2... FIGHT! in best of three) at the start of every fight and round: for a moment nobody can move while READY... shows,
    /// then FIGHT! (or FIGHT 2 OF 9!) comes up and the fight is on, so it's clear when it starts.
    public partial class GorillaArena
    {
        private const float ReadyTime = 1.3f, FightTime = 1f;
        private float readyUntil;

        private bool Readying => GorillaClock.time < readyUntil;

        /// versus: a new match, so the VERSUS screen shows first (GorillaArenaVersus.cs) and READY waits for it.
        private void BeginReady(bool versus = false)
        {
            // The test drivers and recorders start fighting at once, as they always have.
            if (testDriver != null) readyUntil = 0f;
            else
            {
                // A little longer in best of three: the announcer calls the round, and a fighter
                // who was knocked out last round gets up off the mat.
                float first = versus ? BeginVersus() : 0f;
                readyUntil = GorillaClock.time + first + (MultiRound ? RoundReadyTime : ReadyTime);
                bannerUntil = readyUntil + FightTime;
            }
            // The announcer waits until the versus screen is gone.
            if (Versusing) versusAnnounceDue = true;
            else AnnounceRound();
        }
    }
}
