using UnityEngine;

namespace Bubba.Gorilla
{
    /// READY... FIGHT! at the start of every fight: for a moment nobody can move while READY... shows,
    /// then FIGHT! (or FIGHT 2 OF 9!) comes up and the fight is on, so it's clear when it starts.
    public partial class GorillaArena
    {
        private const float ReadyTime = 1.3f, FightTime = 1f;
        private float readyUntil;

        private bool Readying => Time.time < readyUntil;

        private void BeginReady()
        {
            // The test drivers and recorders start fighting at once, as they always have.
            if (testDriver != null) { readyUntil = 0f; return; }
            readyUntil = Time.time + ReadyTime;
            bannerUntil = readyUntil + FightTime;
        }
    }
}
