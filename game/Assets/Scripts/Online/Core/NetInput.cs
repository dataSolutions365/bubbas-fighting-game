namespace Bubba.Online
{
    /// One player's buttons for one tick of an online fight, small enough to send 60 times a second.
    /// Bit order of `buttons` is the order of the bools in GorillaCommand:
    /// swing, heavy, hammer, low, kick, flipKick, slam, lunge, taunt, signature, ultimate, super,
    /// grab, block, duck, backBlocks, pickUp.
    public struct NetInput
    {
        public const int ButtonCount = 17;
        public const uint AllButtons = (1u << ButtonCount) - 1u;

        /// -1 left, 0 still, +1 right (online fights are always side-on).
        public sbyte move;
        public uint buttons;
        /// -1 none, 0 or 1 = which equipped special.
        public sbyte special;

        public static NetInput None => new NetInput { special = -1 };

        public uint Pack()
        {
            uint m = move > 0 ? 1u : move < 0 ? 2u : 0u;
            uint s = special < 0 ? 0u : special == 0 ? 1u : 2u;
            return (buttons & AllButtons) | (m << 20) | (s << 22);
        }

        public static NetInput Unpack(uint packed)
        {
            uint m = (packed >> 20) & 3u, s = (packed >> 22) & 3u;
            return new NetInput
            {
                buttons = packed & AllButtons,
                move = (sbyte)(m == 1u ? 1 : m == 2u ? -1 : 0),
                special = (sbyte)(s == 1u ? 0 : s == 2u ? 1 : -1),
            };
        }
    }
}
