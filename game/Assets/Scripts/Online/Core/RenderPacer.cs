using System;

namespace Bubba.Online
{
    /// An online fight plays one tick per frame, so a device that can't draw a frame in a tick's time
    /// slows the fight down for both players. Drawing is most of a frame's work, so such a device draws
    /// only every second, third... up to every sixth frame: the fight keeps its speed and the picture is a little choppier.
    ///
    /// This decides, frame by frame, whether the next one is drawn. It goes by how long frames really
    /// take: first with every frame drawn, then with some left out. If leaving frames out doesn't make
    /// frames come clearly faster (the work isn't in the drawing), it stops and tries again much later.
    public class RenderPacer
    {
        /// At most this many frames in a row go undrawn.
        public const int MostSkips = 5;

        private const int SettleFrames = 2;    // the first frames after a change still carry the old way's work
        private const int WatchFrames = 20;    // drawn frames watched before any are left out
        private const int JudgeFrames = 45;    // frames at a skip level before it is judged
        private const int RecheckFrames = 900; // then every frame is drawn for a moment, to see if the device got faster
        private const int RecheckLength = 5;
        private const int GiveUpFrames = 600;  // after skipping gained too little, how long before trying again
        private const double EnoughGain = 0.8; // frames must come this much faster, or skipping isn't worth it

        private double alone = -1;   // seconds a frame takes when every frame is drawn
        private double skipping = -1; // seconds a frame takes on average at the present skip level
        private int level, framesAtLevel, sinceDrawn, holdOff;
        private bool rechecking;

        /// Frames left undrawn after each drawn one, at present.
        public int Level => level;
        /// Seconds a frame takes on this device when every frame is drawn (-1: not known yet).
        public double DrawnSeconds => alone;

        /// Call once per frame of the fight with how long the last frame took and the tick length.
        /// True: draw the next frame.
        public bool DrawNext(double lastFrameSeconds, double tickSeconds)
        {
            if (lastFrameSeconds <= 0) return true;
            double dt = Math.Min(lastFrameSeconds, 0.25); // one long hitch says little about the device
            framesAtLevel++;

            if (level == 0)
            {
                // A single long frame counts for no more than twice the usual one, so a hiccup changes little.
                if (framesAtLevel > SettleFrames) alone = alone < 0 ? dt : alone + (Math.Min(dt, alone * 2) - alone) * (rechecking ? 0.3 : 0.1);
                if (holdOff > 0) holdOff--;
                bool decide = rechecking ? framesAtLevel >= RecheckLength : holdOff == 0 && framesAtLevel >= WatchFrames;
                if (decide)
                {
                    rechecking = false;
                    int want = Wanted(tickSeconds);
                    if (want > 0) Enter(want);
                }
                if (level == 0) return true;
                sinceDrawn = 0;
                return true; // the cycle starts with a drawn frame
            }

            if (framesAtLevel > SettleFrames) skipping = skipping < 0 ? dt : skipping + (dt - skipping) * 0.1;
            if (framesAtLevel >= JudgeFrames && skipping > 0)
            {
                if (skipping > alone * EnoughGain)
                {
                    Enter(0);
                    holdOff = GiveUpFrames;
                    return true;
                }
                if (skipping > tickSeconds * 1.05 && level < MostSkips && framesAtLevel == JudgeFrames)
                {
                    Enter(level + 1);
                    return true;
                }
            }
            if (framesAtLevel >= RecheckFrames)
            {
                Enter(0);
                rechecking = true;
                return true;
            }
            if (sinceDrawn >= level) { sinceDrawn = 0; return true; }
            sinceDrawn++;
            return false;
        }

        private void Enter(int newLevel)
        {
            level = newLevel;
            framesAtLevel = 0;
            sinceDrawn = 0;
            skipping = -1;
        }

        /// The fewest skips that should bring frames down to a tick's time, taking an undrawn frame to
        /// last one screen refresh. Whether it really helps is judged afterwards, by the clock.
        private int Wanted(double tickSeconds)
        {
            if (alone < 0 || alone <= tickSeconds * 1.1) return 0;
            for (int k = 1; k <= MostSkips; k++)
                if ((alone + k / 60.0) / (k + 1) <= tickSeconds * 1.05) return k;
            return 1; // out of reach: start with one, and go on only while it keeps gaining
        }
    }
}
