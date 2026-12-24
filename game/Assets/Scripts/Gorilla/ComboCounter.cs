namespace Bubba.Gorilla
{
    /// Counts clean hits one fighter takes in a row without answering back. Hits more than
    /// Gap seconds apart start a new count. Hit() returns true on the hit that reaches MaxHits:
    /// that hit breaks the combo (the fighter is knocked clear and gets a chance to respond).
    /// No Unity types, so it can be tested on its own.
    public sealed class ComboCounter
    {
        public int MaxHits = 5;
        public float Gap = 1.1f;

        /// Hits in the current run (0 right after it breaks).
        public int Count { get; private set; }
        private float lastAt = -99f;

        public bool Hit(float now)
        {
            Count = now - lastAt <= Gap ? Count + 1 : 1;
            lastAt = now;
            if (Count < MaxHits) return false;
            Count = 0;
            return true;
        }

        /// The run is over: they answered back, blocked, or were knocked down.
        public void Reset() => Count = 0;
    }
}
