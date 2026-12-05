namespace PetCore
{
    /// <summary>What a pet does when nobody is giving it orders (SPEC section 3).</summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    enum PetMode
    {
        /// <summary>Walks after its owner.</summary>
        Follow,
        /// <summary>Holds a spot (sits, then lies down).</summary>
        Stay,
        /// <summary>Roams freely near where it was let loose.</summary>
        Wander,
        /// <summary>Lives at its home: potters about and naps there.</summary>
        Home,
    }

    /// <summary>The mode rules: names, wire characters, the hold-command cycle and the effective mode.</summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    static class PetModes
    {
        /// <summary>Canonical lower-case name: follow, stay, wander, home.</summary>
        public static string Name(PetMode m)
        {
            switch (m)
            {
                case PetMode.Stay: return "stay";
                case PetMode.Wander: return "wander";
                case PetMode.Home: return "home";
                default: return "follow";
            }
        }

        /// <summary>
        /// Reads a mode name, case-insensitive and trimmed. Accepts the canonical names, the
        /// "-ing" forms (following, staying, wandering) and the one-letter wire characters.
        /// Anything else gives <paramref name="fallback"/>.
        /// </summary>
        public static PetMode Parse(string text, PetMode fallback)
        {
            switch ((text ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "follow": case "following": case "f": return PetMode.Follow;
                case "stay": case "staying": case "s": return PetMode.Stay;
                case "wander": case "wandering": case "w": return PetMode.Wander;
                case "home": case "h": return PetMode.Home;
                default: return fallback;
            }
        }

        /// <summary>One-letter wire form: f, s, w, h.</summary>
        public static char Char(PetMode m) => Name(m)[0];

        /// <summary>
        /// What holding the interact key on a pet does next: Follow, then Stay, then Home (only when
        /// it has a home), then Follow again. A wandering pet comes back to Follow.
        /// </summary>
        public static PetMode NextHold(PetMode mode, bool hasHome)
        {
            switch (mode)
            {
                case PetMode.Follow: return PetMode.Stay;
                case PetMode.Stay: return hasHome ? PetMode.Home : PetMode.Follow;
                default: return PetMode.Follow;
            }
        }

        /// <summary>The mode the follow controller acts on: Home without a home behaves as Stay.</summary>
        public static PetMode Effective(PetMode mode, bool hasHome) =>
            mode == PetMode.Home && !hasHome ? PetMode.Stay : mode;
    }
}
